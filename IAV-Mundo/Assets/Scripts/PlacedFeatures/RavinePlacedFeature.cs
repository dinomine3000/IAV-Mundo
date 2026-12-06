using System.Collections.Generic;
using UnityEngine;

public class RavinePlacedFeature : PlacedFeature
{
    private readonly float noiseScale;
    private readonly float noiseThreshold;
    private readonly int sampleStep;

    private readonly float maxLength;
    private readonly float stepSize;
    private readonly float turnNoiseScale;
    private readonly float maxTurnRadiansPerStep;

    private readonly float baseHalfWidth;
    private readonly float maxDepth;
    private readonly float minCarveDepth; // Hard cutoff so it ends as a drop, not a ramp

    public RavinePlacedFeature(
        string featureId = "ravine",
        int chunkSearchRadius = 2,
        float sameTypeSpacing = 36f,
        float anyFeatureSpacing = 12f,
        float noiseScale = 0.04f,
        float noiseThreshold = 0.78f,
        int sampleStep = 8,
        float maxLength = 36f,
        float stepSize = 1f,
        float turnNoiseScale = 0.06f,
        float maxTurnRadiansPerStep = 0.14f,
        float baseHalfWidth = 2.5f,
        float maxDepth = 18f,
        float minCarveDepth = 3f)
        : base(featureId, chunkSearchRadius, sameTypeSpacing, anyFeatureSpacing)
    {
        this.noiseScale = noiseScale;
        this.noiseThreshold = noiseThreshold;
        this.sampleStep = Mathf.Max(1, sampleStep);

        this.maxLength = Mathf.Max(4f, maxLength);
        this.stepSize = Mathf.Max(0.25f, stepSize);
        this.turnNoiseScale = turnNoiseScale;
        this.maxTurnRadiansPerStep = maxTurnRadiansPerStep;

        this.baseHalfWidth = Mathf.Max(1f, baseHalfWidth);
        this.maxDepth = Mathf.Max(2f, maxDepth);
        this.minCarveDepth = Mathf.Max(1f, minCarveDepth);
    }

    public override void CollectInstancesInArea(
        Vector2Int centerChunk,
        Chunk.ColumnGenerationParams colParams,
        List<PlacedFeatureInstance> output)
    {
        for (int cx = centerChunk.x - ChunkSearchRadius; cx <= centerChunk.x + ChunkSearchRadius; cx++)
        for (int cz = centerChunk.y - ChunkSearchRadius; cz <= centerChunk.y + ChunkSearchRadius; cz++)
        {
            int startX = cx * Chunk.chunkSize;
            int startZ = cz * Chunk.chunkSize;

            for (int lx = 0; lx < Chunk.chunkSize; lx += sampleStep)
            for (int lz = 0; lz < Chunk.chunkSize; lz += sampleStep)
            {
                int wx = startX + lx;
                int wz = startZ + lz;

                float n = NoiseUtil.FBm(wx + 9187, wz - 4721, 2, noiseScale);
                if (n < noiseThreshold) continue;

                BlockType[] column = SimulateColumn(wx, wz, colParams);
                int topY = FindTopBlockY(column);

                // Require enough vertical ground and avoid starting in deep ocean
                if (topY <= minCarveDepth + 2 || topY >= colParams.chunkHeight) continue;
                if (column[topY].IsSameBlock(BlockTypes.WATER) || column[topY].IsSameBlock(BlockTypes.FULL_WATER))continue;

                Vector3Int candidatePos = new Vector3Int(wx, topY, wz);
                if (!RespectsSpacing(candidatePos, this, output)) continue;

                output.Add(new PlacedFeatureInstance(this, candidatePos));
            }
        }
    }

    private struct ColumnCarvePlan
    {
        public int maxDepth;
        public float minT;
    }

    public override void ApplyToChunk(
        PlacedFeatureInstance instance,
        Chunk targetChunk,
        Vector2Int chunkPos)
    {
        float initialAngle = NoiseUtil.FBm(instance.position.x + 1301, instance.position.z + 7717, 1, 0.05f) * Mathf.PI * 2f;
        GenerateWithAngle(instance, targetChunk, chunkPos, initialAngle);
    }

    public void GenerateWithAngle(
        PlacedFeatureInstance instance,
        Chunk targetChunk,
        Vector2Int chunkPos,
        float angle)
    {
        if (targetChunk == null || targetChunk.chunkData == null) return;

        int minX = chunkPos.x * Chunk.chunkSize;
        int maxX = minX + Chunk.chunkSize - 1;
        int minZ = chunkPos.y * Chunk.chunkSize;
        int maxZ = minZ + Chunk.chunkSize - 1;

        float searchPad = maxLength + baseHalfWidth + 4f;
        if (instance.position.x + searchPad < minX || instance.position.x - searchPad > maxX ||
            instance.position.z + searchPad < minZ || instance.position.z - searchPad > maxZ)
        {
            return;
        }

        var plans = new Dictionary<Vector2Int, ColumnCarvePlan>();

        AccumulatePathPlans(targetChunk, chunkPos, instance.position.x, instance.position.z, angle, +1f, plans);
        AccumulatePathPlans(targetChunk, chunkPos, instance.position.x, instance.position.z, angle + Mathf.PI, -1f, plans);

        foreach (var kvp in plans)
        {
            int lx = kvp.Key.x;
            int lz = kvp.Key.y;
            int carveDepth = kvp.Value.maxDepth;

            int topY = FindTopSolidOrGroundY(targetChunk, lx, lz);
            if (topY <= 1) continue;

            if (topY + 1 < targetChunk.chunkHeight &&
                targetChunk.chunkData[lx, topY + 1, lz].type == BlockTypes.TALL_GRASS)
            {
                targetChunk.chunkData[lx, topY + 1, lz].type = BlockTypes.AIR;
            }

            int bottomY = Mathf.Max(1, topY - carveDepth);
            for (int wy = topY; wy >= bottomY; wy--)
            {
                targetChunk.chunkData[lx, wy, lz].type = BlockTypes.AIR;
            }
        }
    }

    private void AccumulatePathPlans(
        Chunk targetChunk,
        Vector2Int chunkPos,
        float originX,
        float originZ,
        float startAngle,
        float directionSign,
        Dictionary<Vector2Int, ColumnCarvePlan> plans)
    {
        float px = originX;
        float pz = originZ;
        float angle = startAngle;
        float halfMaxDist = maxLength * 0.5f;

        for (float dist = 0f; dist <= halfMaxDist; dist += stepSize)
        {
            float t = Mathf.Clamp01(dist / halfMaxDist);
            float stepDepth = maxDepth * (1f - t);

            int carveDepth = Mathf.Max(1, Mathf.RoundToInt(stepDepth));
            float width = baseHalfWidth * Mathf.Lerp(1f, 0.5f, t);
            int rInt = Mathf.CeilToInt(width);
            int centerX = Mathf.RoundToInt(px);
            int centerZ = Mathf.RoundToInt(pz);

            for (int dx = -rInt; dx <= rInt; dx++)
            for (int dz = -rInt; dz <= rInt; dz++)
            {
                if (dx * dx + dz * dz > width * width) continue;

                int wx = centerX + dx;
                int wz = centerZ + dz;

                if (!IsWithinChunkBounds(wx, 1, wz, targetChunk, chunkPos)) continue;

                int lx = wx - chunkPos.x * Chunk.chunkSize;
                int lz = wz - chunkPos.y * Chunk.chunkSize;
                Vector2Int localCoord = new Vector2Int(lx, lz);

                if (plans.TryGetValue(localCoord, out ColumnCarvePlan existing))
                {
                    if (carveDepth > existing.maxDepth)
                        plans[localCoord] = new ColumnCarvePlan { maxDepth = carveDepth, minT = t };
                }
                else
                {
                    plans[localCoord] = new ColumnCarvePlan { maxDepth = carveDepth, minT = t };
                }
            }

            float turnNoise = NoiseUtil.FBm(px * turnNoiseScale + directionSign * 500f, pz * turnNoiseScale - directionSign * 500f, 1, 1f) * 2f - 1f;
            angle += turnNoise * maxTurnRadiansPerStep;

            px += Mathf.Cos(angle) * stepSize;
            pz += Mathf.Sin(angle) * stepSize;
        }
    }

    private static int FindTopSolidOrGroundY(Chunk chunk, int lx, int lz)
    {
        for (int y = chunk.chunkHeight - 1; y >= 0; y--)
        {
            BlockType t = chunk.chunkData[lx, y, lz].type;
            if (t.isSolid) return y;
        }
        return -1;
    }

}