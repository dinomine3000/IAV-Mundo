using System.Collections.Generic;
using UnityEngine;

public enum BlockOverwriteRule
{
    Always,
    OnlyIfNonSolid,
    OnlyIfAir
}

public struct TreeBlockEntry
{
    public Vector3Int relativeOffset;
    public BlockType blockType;
    public BlockOverwriteRule overwriteRule;

    public TreeBlockEntry(Vector3Int relativeOffset, BlockType blockType, BlockOverwriteRule overwriteRule)
    {
        this.relativeOffset = relativeOffset;
        this.blockType = blockType;
        this.overwriteRule = overwriteRule;
    }
}

public static class TreeBlockLayouts
{
    public static List<TreeBlockEntry> CreateStandardTree(
        BlockType logType,
        BlockType leafType,
        int trunkHeight = 5,
        int crownRadius = 2)
    {
        var entries = new List<TreeBlockEntry>();

        for (int y = 0; y < trunkHeight; y++)
        {
            entries.Add(new TreeBlockEntry(
                new Vector3Int(0, y, 0),
                logType,
                BlockOverwriteRule.Always));
        }

        int leafStartY = trunkHeight - 2;
        int leafTopY = trunkHeight + 1;

        for (int y = leafStartY; y <= leafTopY; y++)
        {
            int layerRadius = (y == leafTopY) ? Mathf.Max(1, crownRadius - 1) : crownRadius;

            for (int dx = -layerRadius; dx <= layerRadius; dx++)
            for (int dz = -layerRadius; dz <= layerRadius; dz++)
            {
                if (dx == 0 && dz == 0 && y < trunkHeight)
                    continue;

                if (Mathf.Abs(dx) == layerRadius && Mathf.Abs(dz) == layerRadius && y != leafStartY)
                    continue;

                entries.Add(new TreeBlockEntry(
                    new Vector3Int(dx, y, dz),
                    leafType,
                    BlockOverwriteRule.OnlyIfNonSolid));
            }
        }

        return entries;
    }
}

public class TreePlacedFeature : PlacedFeature
{
    private readonly List<TreeBlockEntry> layout;
    private readonly BlockType requiredSurfaceBlock;
    private readonly float noiseScale;
    private readonly float noiseThreshold;
    private readonly int sampleStep;

    public TreePlacedFeature(
        string featureId,
        List<TreeBlockEntry> layout,
        BlockType requiredSurfaceBlock,
        int chunkSearchRadius = 1,
        float sameTypeSpacing = 5f,
        float anyFeatureSpacing = 3f,
        float noiseScale = 0.25f,
        float noiseThreshold = 0.72f,
        int sampleStep = 3)
        : base(featureId, chunkSearchRadius, sameTypeSpacing, anyFeatureSpacing)
    {
        this.layout = layout;
        this.requiredSurfaceBlock = requiredSurfaceBlock;
        this.noiseScale = noiseScale;
        this.noiseThreshold = noiseThreshold;
        this.sampleStep = Mathf.Max(1, sampleStep);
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

                float n = NoiseUtil.FBm(wx + 4127, wz - 1931, 2, noiseScale);
                if (n < noiseThreshold) continue;

                BlockType[] column = SimulateColumn(wx, wz, colParams);
                int topY = FindTopBlockY(column);

                // Must have a valid top block within chunk height, leaving room for at least the base log
                if (topY < 0 || topY >= colParams.chunkHeight - 1) continue;

                // Validate surface block type
                if (!column[topY].IsSameBlock(requiredSurfaceBlock)) continue;

                Vector3Int candidatePos = new Vector3Int(wx, topY + 1, wz);

                if (!RespectsSpacing(candidatePos, this, output)) continue;

                output.Add(new PlacedFeatureInstance(this, candidatePos));
            }
        }
    }

    public override void ApplyToChunk(
        PlacedFeatureInstance instance,
        Chunk targetChunk,
        Vector2Int chunkPos)
    {
        if (layout == null || targetChunk == null || targetChunk.chunkData == null) return;

        int minX = chunkPos.x * Chunk.chunkSize;
        int minZ = chunkPos.y * Chunk.chunkSize;

        for (int i = 0; i < layout.Count; i++)
        {
            TreeBlockEntry entry = layout[i];
            int wx = instance.position.x + entry.relativeOffset.x;
            int wy = instance.position.y + entry.relativeOffset.y;
            int wz = instance.position.z + entry.relativeOffset.z;

            if (!IsWithinChunkBounds(wx, wy, wz, targetChunk, chunkPos)) continue;

            int lx = wx - minX;
            int lz = wz - minZ;
            Block existing = targetChunk.chunkData[lx, wy, lz];

            if (!CanOverwrite(existing, entry.overwriteRule)) continue;

            targetChunk.chunkData[lx, wy, lz].type = entry.blockType;
        }
    }

    private static bool CanOverwrite(Block existing, BlockOverwriteRule rule)
    {
        switch (rule)
        {
            case BlockOverwriteRule.Always:
                return true;
            case BlockOverwriteRule.OnlyIfNonSolid:
                return !existing.isSolid();
            case BlockOverwriteRule.OnlyIfAir:
                return existing.type.IsSameBlock(BlockTypes.AIR);
            default:
                return false;
        }
    }
}