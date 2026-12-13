using System.Collections.Generic;
using UnityEngine;

public static class VoxelWorldQuery
{
    public static Vector3Int WorldToBlock(Vector3 p)
    {
        return new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
    }

    public static Vector2Int BlockToChunk(int wx, int wz)
    {
        return new Vector2Int(
            Mathf.FloorToInt(wx / (float)Chunk.chunkSize),
            Mathf.FloorToInt(wz / (float)Chunk.chunkSize));
    }

    public static bool TryGetChunk(WorldManager world, int wx, int wz,
        out Chunk chunk, out int lx, out int lz, out Vector2Int chunkCoord)
    {
        chunkCoord = BlockToChunk(wx, wz);
        lx = wx - chunkCoord.x * Chunk.chunkSize;
        lz = wz - chunkCoord.y * Chunk.chunkSize;
        chunk = world != null ? world.GetChunk(chunkCoord) : null;
        return chunk != null && chunk.chunkData != null;
    }

    public static bool IsColumnLoaded(WorldManager world, int wx, int wz)
    {
        return TryGetChunk(world, wx, wz, out _, out _, out _, out _);
    }

    public static bool TryGetBlock(WorldManager world, int wx, int wy, int wz, out Block block)
    {
        block = null;
        if (!TryGetChunk(world, wx, wz, out Chunk chunk, out int lx, out int lz, out _)) return false;
        if (wy < 0 || wy >= chunk.chunkHeight) return false;
        block = chunk.chunkData[lx, wy, lz];
        return block != null;
    }

    public static int GetTopSolidY(WorldManager world, int wx, int wz)
    {
        if (!TryGetChunk(world, wx, wz, out Chunk chunk, out int lx, out int lz, out _)) return -1;
        for (int y = chunk.chunkHeight - 1; y >= 0; y--)
            if (chunk.chunkData[lx, y, lz].isSolid()) return y;
        return -1;
    }

    public static bool SetBlock(WorldManager world, int wx, int wy, int wz, BlockType type,
        HashSet<Vector2Int> dirtyChunks)
    {
        if (!TryGetChunk(world, wx, wz, out Chunk chunk, out int lx, out int lz, out Vector2Int coord)) return false;
        if (wy < 1 || wy >= chunk.chunkHeight) return false;

        chunk.ChangeBlock(new Vector3Int(lx, wy, lz), type);
        dirtyChunks?.Add(coord);
        return true;
    }

    public static void RedrawChunks(WorldManager world, HashSet<Vector2Int> dirtyChunks)
    {
        var toDraw = new HashSet<Vector2Int>();
        foreach (Vector2Int c in dirtyChunks)
        {
            toDraw.Add(c);
            toDraw.Add(c + Vector2Int.left);
            toDraw.Add(c + Vector2Int.right);
            toDraw.Add(c + Vector2Int.up);
            toDraw.Add(c + Vector2Int.down);
        }

        foreach (Vector2Int c in toDraw)
        {
            Chunk chunk = world.GetChunk(c);
            if (chunk != null) chunk.DrawChunk();
        }
    }
}
