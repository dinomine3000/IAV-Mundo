using System.Collections.Generic;
using UnityEngine;

public struct PlacedFeatureInstance
{
    public PlacedFeature definition;
    public Vector3Int position;

    public PlacedFeatureInstance(PlacedFeature definition, Vector3Int position)
    {
        this.definition = definition;
        this.position = position;
    }
}

public abstract class PlacedFeature
{
    public string FeatureId { get; }
    public int ChunkSearchRadius { get; }

    // Minimum distance (in blocks) to another instance of the SAME feature type
    public float SameTypeSpacing { get; }

    // Minimum distance (in blocks) to ANY other feature instance (same or different type)
    public float AnyFeatureSpacing { get; }

    protected PlacedFeature(
        string featureId,
        int chunkSearchRadius = 1,
        float sameTypeSpacing = 0f,
        float anyFeatureSpacing = 0f)
    {
        FeatureId = featureId;
        ChunkSearchRadius = Mathf.Max(0, chunkSearchRadius);
        SameTypeSpacing = Mathf.Max(0f, sameTypeSpacing);
        AnyFeatureSpacing = Mathf.Max(0f, anyFeatureSpacing);
    }

    public abstract void CollectInstancesInArea(
        Vector2Int centerChunk,
        Chunk.ColumnGenerationParams colParams,
        List<PlacedFeatureInstance> output);

    public abstract void ApplyToChunk(
        PlacedFeatureInstance instance,
        Chunk targetChunk,
        Vector2Int chunkPos);

    // Helper: simulates column at (wx, wz) without modifying any chunk
    protected static BlockType[] SimulateColumn(int wx, int wz, Chunk.ColumnGenerationParams colParams)
    {
        return Chunk.GenerateColumn(wx, wz, colParams);
    }

    // Helper: finds highest non-air block y in a simulated column, or -1 if none
    protected static int FindTopBlockY(BlockType[] column)
    {
        for (int y = column.Length - 1; y >= 0; y--)
        {
            if (!column[y].IsSameBlock(BlockTypes.AIR))
                return y;
        }
        return -1;
    }

    // Helper: checks if world (wx, wy, wz) is inside targetChunk and within [0, chunkHeight)
    protected static bool IsWithinChunkBounds(
        int wx,
        int wy,
        int wz,
        Chunk targetChunk,
        Vector2Int chunkPos)
    {
        if (targetChunk == null || targetChunk.chunkData == null) return false;
        if (wy < 0 || wy >= targetChunk.chunkHeight) return false;

        int minX = chunkPos.x * Chunk.chunkSize;
        int maxX = minX + Chunk.chunkSize - 1;
        int minZ = chunkPos.y * Chunk.chunkSize;
        int maxZ = minZ + Chunk.chunkSize - 1;

        return wx >= minX && wx <= maxX && wz >= minZ && wz <= maxZ;
    }

    // Helper: writes block at world (wx, wy, wz) if inside chunk bounds
    protected static bool TrySetBlockWorld(
        Chunk targetChunk,
        Vector2Int chunkPos,
        int wx,
        int wy,
        int wz,
        BlockType type)
    {
        if (!IsWithinChunkBounds(wx, wy, wz, targetChunk, chunkPos)) return false;

        int lx = wx - chunkPos.x * Chunk.chunkSize;
        int lz = wz - chunkPos.y * Chunk.chunkSize;
        targetChunk.chunkData[lx, wy, lz].type = type;
        return true;
    }

    // Helper: validates candidate position against existing instances using same-type and any-feature spacing
    protected static bool RespectsSpacing(
        Vector3Int candidatePos,
        PlacedFeature candidateDefinition,
        IReadOnlyList<PlacedFeatureInstance> existingInstances)
    {
        if (candidateDefinition == null || existingInstances == null) return true;

        float sameSq = candidateDefinition.SameTypeSpacing * candidateDefinition.SameTypeSpacing;
        float anySq = candidateDefinition.AnyFeatureSpacing * candidateDefinition.AnyFeatureSpacing;

        for (int i = 0; i < existingInstances.Count; i++)
        {
            PlacedFeatureInstance other = existingInstances[i];
            if (other.definition == null) continue;

            float dx = candidatePos.x - other.position.x;
            float dy = candidatePos.y - other.position.y;
            float dz = candidatePos.z - other.position.z;
            float distSq = dx * dx + dy * dy + dz * dz;

            if (other.definition == candidateDefinition || other.definition.FeatureId == candidateDefinition.FeatureId)
            {
                if (sameSq > 0f && distSq < sameSq)
                    return false;

                float otherSameSq = other.definition.SameTypeSpacing * other.definition.SameTypeSpacing;
                if (otherSameSq > 0f && distSq < otherSameSq)
                    return false;
            }

            if (anySq > 0f && distSq < anySq)
                return false;

            float otherAnySq = other.definition.AnyFeatureSpacing * other.definition.AnyFeatureSpacing;
            if (otherAnySq > 0f && distSq < otherAnySq)
                return false;
        }

        return true;
    }
}