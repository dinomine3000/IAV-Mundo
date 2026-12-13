using System.Collections.Generic;
using UnityEngine;

public static class PlacedFeatures
{
    private static readonly Dictionary<string, PlacedFeature> Registry = new();
    private static readonly List<PlacedFeature> OrderedFeatures = new();

    static PlacedFeatures()
    {
        RegisterDefaults();
    }

    public static void Register(PlacedFeature feature)
    {
        if (feature == null || string.IsNullOrWhiteSpace(feature.FeatureId)) return;

        if (Registry.TryGetValue(feature.FeatureId, out PlacedFeature existing))
        {
            int idx = OrderedFeatures.IndexOf(existing);
            if (idx >= 0) OrderedFeatures[idx] = feature;
            Registry[feature.FeatureId] = feature;
            return;
        }

        Registry.Add(feature.FeatureId, feature);
        OrderedFeatures.Add(feature);
    }

    public static bool TryGet(string featureId, out PlacedFeature feature)
    {
        return Registry.TryGetValue(featureId, out feature);
    }

    public static List<PlacedFeatureInstance> GetInstancesForChunk(
        Vector2Int targetChunk,
        Chunk.ColumnGenerationParams colParams)
    {
        var instances = new List<PlacedFeatureInstance>();

        for (int i = 0; i < OrderedFeatures.Count; i++)
        {
            OrderedFeatures[i].CollectInstancesInArea(targetChunk, colParams, instances);
        }

        return instances;
    }

    public static void ApplyAllToChunk(Chunk targetChunk)
    {
        if (targetChunk == null || targetChunk.chunkData == null) return;

        Chunk.ColumnGenerationParams colParams = targetChunk.GetColumnParams();
        Vector2Int chunkPos = targetChunk.worldOffset;

        for (int i = 0; i < OrderedFeatures.Count; i++)
        {
            PlacedFeature feature = OrderedFeatures[i];
            var featureInstances = new List<PlacedFeatureInstance>();
            feature.CollectInstancesInArea(chunkPos, colParams, featureInstances);

            for (int j = 0; j < featureInstances.Count; j++)
            {
                feature.ApplyToChunk(featureInstances[j], targetChunk, chunkPos);
            }
        }
    }

    public const string TREE_ID = "poplar_tree";
    private static void RegisterDefaults()
    {
        Register(new RavinePlacedFeature(
            featureId: "ravine",
            chunkSearchRadius: 3,
            sameTypeSpacing: 90f,
            anyFeatureSpacing: 12f,
            noiseScale: 0.5f,
            noiseThreshold: 0.78f,
            sampleStep: 8,
            maxLength: 45f,
            stepSize: 1f,
            turnNoiseScale: 0.06f,
            maxTurnRadiansPerStep: 0.14f,
            baseHalfWidth: 2.5f,
            maxDepth: 18f,
            minCarveDepth: 3f));

        var poplarTestTreeLayout = TreeBlockLayouts.CreateStandardTree(
            logType: BlockTypes.LOG,
            leafType: BlockTypes.LEAVES,
            trunkHeight: 5,
            crownRadius: 2);

        Register(new TreePlacedFeature(
            featureId: TREE_ID,
            layout: poplarTestTreeLayout,
            requiredSurfaceBlock: BlockTypes.POPLAR_GRASS,
            chunkSearchRadius: 1,
            sameTypeSpacing: 4f,
            anyFeatureSpacing: 3f,
            noiseScale: 0.25f,
            noiseThreshold: 0.6f,
            sampleStep: 2));
    }
}