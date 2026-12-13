using System.Collections.Generic;
using UnityEngine;

// Estrutura:
//
//                 ####.........
//                 .####........
//                 ..##########.
//                 ...#########.
//                 ....########.
//                 =============
public class MineBuilder : MonoBehaviour
{
    [Header("Profundidade")]
    public int depth = 5;

    [Header("Forma")]
    public int holeWidth = 3;
    public int holeLength = 4;
    public int roomWidth = 3;
    public int roomLength = 4;
    public int roomHeight = 3;
    public int entranceOffset = 2;
    public int minFloorY = 2;

    private WorldManager world;

    public void Setup(WorldManager worldManager) { world = worldManager; }

    public bool TryBuild(Vector3 origin, Vector3 preferredDirection)
    {
        Vector3Int o = VoxelWorldQuery.WorldToBlock(origin);

        // Tenta a primeiro direção, se não der, as outras 3
        foreach (Vector3Int d in CandidateDirections(preferredDirection))
        {
            Vector3Int start = o + d * entranceOffset;
            if (!CanBuild(start, d, depth, out int topY)) continue;

            Carve(start, d, depth, topY);
            Debug.Log($"[Mina] Mina criada: {depth} camadas a partir de y={topY}, entrada em {start}, direção {d}.");
            return true;
        }

        Debug.LogWarning("[Mina] Não há terreno adequado aqui perto (água, pouco fundo ou chunks por carregar).");
        return false;
    }

    private IEnumerable<Vector3Int> CandidateDirections(Vector3 preferred)
    {
        preferred.y = 0f;
        if (preferred.sqrMagnitude < 0.0001f) preferred = Vector3.forward;

        Vector3Int d = Mathf.Abs(preferred.x) > Mathf.Abs(preferred.z)
            ? new Vector3Int(preferred.x > 0 ? 1 : -1, 0, 0)
            : new Vector3Int(0, 0, preferred.z > 0 ? 1 : -1);
        Vector3Int side = new Vector3Int(-d.z, 0, d.x);

        yield return d;
        yield return side;
        yield return -side;
        yield return -d;
    }

    private bool CanBuild(Vector3Int start, Vector3Int d, int depth, out int topY)
    {
        topY = VoxelWorldQuery.GetTopSolidY(world, start.x, start.z);
        if (topY < 0) return false;

        // Nao começar debaixo de agua
        if (VoxelWorldQuery.TryGetBlock(world, start.x, topY + 1, start.z, out Block above) && above.IsWater())
            return false;

        // O chao do fundo nao pode chegar a bedrock
        if (topY - depth < minFloorY) return false;

        // Todas as colunas tocadas tem de estar em chunks carregados
        Vector3Int side = new Vector3Int(-d.z, 0, d.x);
        int totalLength = depth - 1 + holeLength + roomLength;
        int halfW = Mathf.Max(holeWidth, roomWidth) / 2;
        for (int f = 0; f < totalLength; f++)
            for (int w = -halfW; w <= halfW; w++)
            {
                Vector3Int c = start + d * f + side * w;
                if (!VoxelWorldQuery.IsColumnLoaded(world, c.x, c.z)) return false;
            }
        return true;
    }

    private void Carve(Vector3Int start, Vector3Int d, int depth, int topY)
    {
        var dirty = new HashSet<Vector2Int>();
        Vector3Int side = new Vector3Int(-d.z, 0, d.x);

        var lowestOpen = new Dictionary<Vector2Int, int>();

        int roomStart = depth - 1 + holeLength;
        int roomEnd = roomStart + roomLength - 1;

        for (int k = 0; k < depth; k++)
        {
            int y = topY - k;
            bool roomLayer = k >= depth - roomHeight;
            int stairEnd = k + holeLength - 1;

            for (int f = k; f <= stairEnd; f++)
                ClearRow(start + d * f, side, holeWidth, y, y, dirty, lowestOpen);

            if (roomLayer)
                for (int f = stairEnd + 1; f <= roomEnd; f++)
                    ClearRow(start + d * f, side, roomWidth, y, y, dirty, lowestOpen);
        }

        foreach (var kvp in lowestOpen)
            EnsureSolid(kvp.Key.x, kvp.Value - 1, kvp.Key.y, dirty);

        VoxelWorldQuery.RedrawChunks(world, dirty);
    }

    private void ClearRow(Vector3Int center, Vector3Int side, int width, int yMin, int yMax,
        HashSet<Vector2Int> dirty, Dictionary<Vector2Int, int> lowestOpen)
    {
        int half = width / 2;
        for (int w = -half; w < width - half; w++)
        {
            Vector3Int c = center + side * w;
            for (int y = yMin; y <= yMax; y++)
                VoxelWorldQuery.SetBlock(world, c.x, y, c.z, BlockTypes.AIR, dirty);

            var key = new Vector2Int(c.x, c.z);
            if (!lowestOpen.TryGetValue(key, out int low) || yMin < low) lowestOpen[key] = yMin;
        }
    }

    private void EnsureSolid(int wx, int wy, int wz, HashSet<Vector2Int> dirty)
    {
        if (VoxelWorldQuery.TryGetBlock(world, wx, wy, wz, out Block b) && (!b.isSolid() || b.IsWater()))
            VoxelWorldQuery.SetBlock(world, wx, wy, wz, BlockTypes.STONE, dirty);
    }
}