using System.Collections.Generic;
using UnityEngine;

public class ArenaGenerator : MonoBehaviour
{
    public const int ArenaChunks = 5;
    private const string AgentName = "Agent";
    private const string TargetName = "Target";

    [Header("World & Chunk References")]
    public WorldManager worldManager;
    public Chunk chunkPrefab;
    public GameObject agent;
    public GameObject target;

    [Header("Arena Placement & Noise Offset")]
    public Vector2Int noiseCoordinateOffset = new Vector2Int(500, 500);
    public bool randomizeNoiseOffsetOnGenerate = true;
    public Vector2Int randomNoiseRangeMin = new Vector2Int(-10000, -10000);
    public Vector2Int randomNoiseRangeMax = new Vector2Int(10000, 10000);

    [Header("Ravine & Markers")]
    public PlacedFeature ravineFeature;
    public PlacedFeature treeFeature;
    public bool generateTrees = true;
    public bool applyPlacedFeatures = false;
    public bool noVisuals = true;
    public Vector2Int ravinePos = new(0, 0);
    [Header("Diagnostics")]
    public bool verboseRavineLogs = true;

    private readonly Dictionary<Vector2Int, Chunk> spawnedChunks = new();

    private void Start()
    {
    }

    [ContextMenu("Generate 5x5 Arena")]
    public void GenerateArena(bool doRavines = false)
    {
        ClearArena();

        if (chunkPrefab == null)
        {
            Debug.LogError("[ArenaGenerator] chunkPrefab is not assigned.");
            return;
        }

        if (randomizeNoiseOffsetOnGenerate)
        {
            noiseCoordinateOffset = new Vector2Int(
                Random.Range(randomNoiseRangeMin.x, randomNoiseRangeMax.x),
                Random.Range(randomNoiseRangeMin.y, randomNoiseRangeMax.y));
        }

        if (ravineFeature == null)
        {
            bool found = PlacedFeatures.TryGet("ravine", out ravineFeature);
            LogDiag($"Lookup 'ravine' in PlacedFeatures: found={found}, ravineFeature={(ravineFeature != null ? ravineFeature.FeatureId : "NULL")}");
        }
        if (generateTrees && treeFeature == null)
        {
            bool foundTree = PlacedFeatures.TryGet(PlacedFeatures.TREE_ID, out treeFeature);
            LogDiag($"Lookup 'tree' in PlacedFeatures: found={foundTree}, treeFeature={(treeFeature != null ? treeFeature.FeatureId : "NULL")}");
        }

        int half = ArenaChunks / 2;
        for (int vx = -half; vx <= half; vx++)
        for (int vz = -half; vz <= half; vz++)
        {
            Vector2Int visualChunkCoord = new Vector2Int(vx, vz);
            Vector2Int noiseChunkCoord = visualChunkCoord + noiseCoordinateOffset;

            Chunk chunk = Instantiate(chunkPrefab, transform);
            chunk.name = $"ArenaChunk_{vx}_{vz}";
            chunk.transform.localPosition = new Vector3(
                vx * Chunk.chunkSize,
                0f,
                vz * Chunk.chunkSize);

            chunk.worldOffset = noiseChunkCoord;
            chunk.worldManager = worldManager;

            if (worldManager != null)
            {
                chunk.Setup(
                    worldManager.scale,
                    worldManager.octaves,
                    worldManager.persistence,
                    worldManager.maxSolidHeight,
                    worldManager.chunkHeight,
                    worldManager.waterLevel,
                    worldManager.mountainHeight,
                    worldManager.baseTerrainHeight,
                    worldManager.beachBreakHeight);
            }

            chunk.Initialize(
                noiseChunkCoord,
                worldManager,
                doPlacedFeatures: false);
            worldManager.AddChunk(noiseChunkCoord, chunk.gameObject);

            spawnedChunks[visualChunkCoord] = chunk;
        }

        int minArenaCoord = -half * Chunk.chunkSize; // -32 for 5x16
        int maxArenaCoord = (half + 1) * Chunk.chunkSize - 1; // 47 for 5x16

        Vector2Int agentWorldXZ = Vector2Int.zero + new Vector2Int(7, 7);
        Vector2Int targetWorldXZ = PickRandomEdgeCoordinate(minArenaCoord, maxArenaCoord);
        int agentTopY = FindHighestSolidY(agentWorldXZ.x, agentWorldXZ.y, "Agent");
        int targetTopY = FindHighestSolidY(targetWorldXZ.x, targetWorldXZ.y, "Target");

        PlacePOI(AgentName, new Vector3(agentWorldXZ.x, agentTopY + 1f, agentWorldXZ.y));
        PlacePOI(TargetName, new Vector3(targetWorldXZ.x, targetTopY + 1f, targetWorldXZ.y));

        if (generateTrees) GenerateTreesInArena();
        if(doRavines) CarveRavineAcrossBeeLine(agentWorldXZ, agentTopY, targetWorldXZ, targetTopY);

        foreach (Chunk chunk in spawnedChunks.Values)
        {
            chunk.DrawChunk(noVisuals: noVisuals);
        }
    }

    public void ClearArena()
    {
        foreach (Chunk chunk in spawnedChunks.Values)
        {
            if (chunk != null)
            {
                worldManager.removeChunk(chunk.worldOffset);
                Destroy(chunk.gameObject);
            }
        }
        spawnedChunks.Clear();
        ravinePos = new(0, 0);
    }

    public bool IsAgentWithinRavineDistance(float maxDistance)
    {
        if (agent == null || maxDistance < 0f || (ravinePos.x == 0 && ravinePos.y == 0)) return false;

        if (maxDistance < 0f) return false;

        Vector2 agentXZ = new Vector2(agent.transform.localPosition.x, agent.transform.localPosition.z);
        Vector2 ravineXZ = new Vector2(ravinePos.x, ravinePos.y);
        float maxSqrDist = maxDistance * maxDistance;

        return (agentXZ - ravineXZ).sqrMagnitude <= maxSqrDist;
    }
    private void CarveRavineAcrossBeeLine(
        Vector2Int agentXZ,
        int agentY,
        Vector2Int targetXZ,
        int targetY)
    {
        if (ravineFeature == null)
        {
            Debug.LogError("[ArenaGenerator][Stage 3 - Ravine Feature] ravineFeature is NULL. Assign one in Inspector or register 'ravine' in PlacedFeatures.");
            return;
        }

        if (ravineFeature is not RavinePlacedFeature typedRavine)
        {
            Debug.LogError($"[ArenaGenerator][Stage 3 - Ravine Feature] ravineFeature is {ravineFeature.GetType().Name}, expected RavinePlacedFeature.");
            return;
        }

        Vector2 start = new Vector2(agentXZ.x, agentXZ.y);
        Vector2 end = new Vector2(targetXZ.x, targetXZ.y);
        Vector2 beeLine = end - start;

        // Stage 1: Midpoint calculation
        Vector2 mid = Vector2.Lerp(start, end, 0.5f);
        int midX = Mathf.RoundToInt(mid.x);
        int midZ = Mathf.RoundToInt(mid.y);
        ravinePos = new(midX, midZ);
        LogDiag($"[Stage 1 - Midpoint] agent={agentXZ} (y={agentY}), target={targetXZ} (y={targetY}), beeLine={beeLine}, rawMid={mid}, roundedMid=({midX}, {midZ}), sqrMag={beeLine.sqrMagnitude:F2}");

        if (beeLine.sqrMagnitude < 0.001f)
        {
            Debug.LogWarning("[ArenaGenerator][Stage 1 - Midpoint] beeLine sqrMagnitude too small; aborting ravine.");
            return;
        }

        // Stage 2: Y-level lookup at midpoint
        int midY = FindHighestSolidY(midX, midZ, "Midpoint");
        LogDiag($"[Stage 2 - Y Level] midY={midY}, passedAnchorY={Mathf.Max(1, agentY)}");

        Vector2 perp = new Vector2(-beeLine.y, beeLine.x).normalized;
        float cutAngle = Mathf.Atan2(perp.y, perp.x);

        PlacedFeatureInstance ravineInstance = new PlacedFeatureInstance(
            ravineFeature,
            new Vector3Int(midX, Mathf.Max(1, midY), midZ));

        // Stage 3 & 4: Ravine instance + chunk bounds check
        // Note: Midpoint/agent/target are in visual arena coords (visualCoord), while chunk.worldOffset has noiseCoordinateOffset added.
        int nonEmptyChunks = 0;
        foreach (var kvp in spawnedChunks)
        {
            Vector2Int visualCoord = kvp.Key;
            Chunk chunk = kvp.Value;
            if (chunk == null || chunk.chunkData == null) continue;

            int beforeAir = CountAirInChunk(chunk);
            typedRavine.GenerateWithAngle(ravineInstance, chunk, visualCoord, cutAngle);
            int afterAir = CountAirInChunk(chunk);
            int deltaAir = afterAir - beforeAir;

            if (deltaAir > 0) nonEmptyChunks++;
            LogDiag($"[Stage 4 - Carve Chunk] visualCoord={visualCoord}, worldOffset={chunk.worldOffset}, airDelta={deltaAir}");
        }

        if (nonEmptyChunks == 0)
        {
            Debug.LogWarning($"[ArenaGenerator][Result] 0 chunks modified by ravine! Check searchPad/maxLength vs ravineInstance.position={ravineInstance.position} and chunk bounds.");
        }
    }

    private int CountAirInChunk(Chunk chunk)
    {
        int count = 0;
        for (int x = 0; x < Chunk.chunkSize; x++)
        for (int y = 0; y < chunk.chunkHeight; y++)
        for (int z = 0; z < Chunk.chunkSize; z++)
        {
            if (chunk.chunkData[x, y, z].type.IsSameBlock(BlockTypes.AIR))
                count++;
        }
        return count;
    }

    private void LogDiag(string msg)
    {
        if (verboseRavineLogs)
            Debug.Log(msg);
    }

    private static Vector2Int PickRandomEdgeCoordinate(int minCoord, int maxCoord)
    {
        int side = Random.Range(0, 4);
        int along = Random.Range(minCoord, maxCoord + 1);

        return side switch
        {
            0 => new Vector2Int(along, maxCoord),
            1 => new Vector2Int(along, minCoord),
            2 => new Vector2Int(maxCoord, along),
            _ => new Vector2Int(minCoord, along),
        };
    }
    private int FindHighestSolidY(int worldX, int worldZ, string label)
    {
        bool ok = TryGetChunkAndLocal(worldX, worldZ, out Chunk chunk, out int lx, out int lz);
        if (!ok)
        {
            Debug.LogWarning($"[ArenaGenerator][Stage 2 - Y Level] {label} ({worldX}, {worldZ}) outside arena chunk bounds; defaulting Y=1.");
            return 1;
        }

        for (int y = chunk.chunkHeight - 1; y >= 0; y--)
        {
            if (chunk.chunkData[lx, y, lz].isSolid())
            {
                LogDiag($"[Stage 2 - Y Level] {label} ({worldX}, {worldZ}) -> chunk={chunk.name}, local=({lx}, {lz}), topSolidY={y}");
                return y;
            }
        }

        Debug.LogWarning($"[ArenaGenerator][Stage 2 - Y Level] {label} ({worldX}, {worldZ}) -> chunk={chunk.name}, local=({lx}, {lz}) had NO solid block; defaulting Y=1.");
        return 1;
    }

    private bool TryGetChunkAndLocal(int worldX, int worldZ, out Chunk chunk, out int lx, out int lz)
    {
        int half = ArenaChunks / 2;
        int minCoord = -half * Chunk.chunkSize;
        int maxCoord = (half + 1) * Chunk.chunkSize - 1;

        if (worldX < minCoord || worldX > maxCoord || worldZ < minCoord || worldZ > maxCoord)
        {
            chunk = null;
            lx = 0;
            lz = 0;
            return false;
        }

        int relX = worldX - minCoord;
        int relZ = worldZ - minCoord;

        int vx = relX / Chunk.chunkSize - half;
        int vz = relZ / Chunk.chunkSize - half;
        Vector2Int visualCoord = new Vector2Int(vx, vz);

        if (!spawnedChunks.TryGetValue(visualCoord, out chunk) || chunk == null || chunk.chunkData == null)
        {
            lx = 0;
            lz = 0;
            return false;
        }

        lx = relX % Chunk.chunkSize;
        lz = relZ % Chunk.chunkSize;
        return true;
    }

    private void PlacePOI(string markerName, Vector3 localPos)
    {
        if(string.Equals(markerName, AgentName))
        {
            agent.transform.localPosition = localPos;
        }
        else
        {
            target.transform.localPosition = localPos;
        }
    }
    private void GenerateTreesInArena()
    {
        if (treeFeature == null)
        {
            Debug.LogWarning("[ArenaGenerator] treeFeature is NULL. Assign one in Inspector or register 'tree' in PlacedFeatures.");
            return;
        }

        foreach (var kvp in spawnedChunks)
        {
            Chunk chunk = kvp.Value;
            if (chunk == null || chunk.chunkData == null) continue;

            Chunk.ColumnGenerationParams colParams = chunk.GetColumnParams();
            Vector2Int chunkPos = chunk.worldOffset;

            var featureInstances = new List<PlacedFeatureInstance>();
            treeFeature.CollectInstancesInArea(chunkPos, colParams, featureInstances);

            for (int j = 0; j < featureInstances.Count; j++)
            {
                treeFeature.ApplyToChunk(featureInstances[j], chunk, chunkPos);
            }
        }
    }
}