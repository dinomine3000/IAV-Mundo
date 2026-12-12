using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEditor.ShaderGraph.Internal;
using UnityEngine;
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Chunk : MonoBehaviour
{

    public const int chunkSize = 16;
    public int chunkHeight = 16;
    public Block[,,] chunkData;
    public int waterLevel = 35;
    public int mountainHeight = 25;
    public int baseTerrainHeight = 7;
    public int beachBreakHeight = 5;
    private int maxSolidHeight = 12;
    public float vegetationThreshold = 0.3f;
    public Material chunkMaterial;
    public Material chunkTransparentMaterial;
    [Header("Cave Config")]
    public float caveScale = 0.1f;
    public float caveMinThreshold = 0.65f;
    public float caveMaxThreshold = 0.35f;
    public int caveSurfaceProtectionMargin = 4;
    private float scale = 0.05f;

    private int octaves = 1;

    private float persistence = 0.5f;

    public WorldManager worldManager;

    public bool isDrawn = false;

    private Dictionary<Vector3Int, BlockType> savedData = null;

    public Vector2Int worldOffset; // coordenada do chunk no mundo (em chunks)
    public void Initialize(Vector2Int offset, WorldManager manager, bool doPlacedFeatures = true)
    {
        worldOffset = offset;
        chunkMaterial = manager.chunkMaterial;
        chunkTransparentMaterial = manager.chunkTransparentMaterial;
        worldManager = manager;
        InitializeChunk(); // usa worldOffset para coordenadas globais
        if(doPlacedFeatures) PlacedFeatures.ApplyAllToChunk(this);
        LoadData();
        //DrawChunk();

    }

    public void SetSavedData(Dictionary<Vector3Int, BlockType> data)
    {
        savedData = data;
    }

    public Dictionary<Vector3Int, BlockType> GetSavedData()
    {
        return savedData;
    }

    public void ChangeBlock(Vector3Int coord, BlockType type)
    {
        if(savedData == null) savedData = new();
        chunkData[coord.x, coord.y, coord.z].type = type;
        savedData[coord] = type;
    }

    public void Setup(float scale, int octaves, float persistence, 
    int maxSolidHeight, int chunkHeight, int waterLevel, int mountainHeight, int baseTerrainHeight, int beachBreakHeight)
    {
        this.octaves = octaves;
        this.scale = scale;
        this.persistence = persistence;
        this.maxSolidHeight = maxSolidHeight;
        this.chunkHeight = chunkHeight;
        this.waterLevel = waterLevel;
        this.mountainHeight = mountainHeight;
        this.baseTerrainHeight = baseTerrainHeight;
        this.beachBreakHeight = beachBreakHeight;
    }

    //returns a map with the world-space coordinates of each placed feature. 
    // uses perlin noise to dynamically generate a map of placed features. 
    // should also filter features based on their minimum distance allowed
    /*public Dictionary<Vector2, PlacedFeature> getPlacedFeatures()
    {
        
    }*/

    public struct ColumnGenerationParams
    {
        public int chunkHeight;
        public int waterLevel;
        public int mountainHeight;
        public int baseTerrainHeight;
        public int beachBreakHeight;
        public int maxSolidHeight;
        public float vegetationThreshold;
        public float caveScale;
        public float caveMinThreshold;
        public float caveMaxThreshold;
        public int caveSurfaceProtectionMargin;
        public float scale;
        public int octaves;
        public float persistence;
    }

    public ColumnGenerationParams GetColumnParams()
    {
        return new ColumnGenerationParams
        {
            chunkHeight = chunkHeight,
            waterLevel = waterLevel,
            mountainHeight = mountainHeight,
            baseTerrainHeight = baseTerrainHeight,
            beachBreakHeight = beachBreakHeight,
            maxSolidHeight = maxSolidHeight,
            vegetationThreshold = vegetationThreshold,
            caveScale = caveScale,
            caveMinThreshold = caveMinThreshold,
            caveMaxThreshold = caveMaxThreshold,
            caveSurfaceProtectionMargin = caveSurfaceProtectionMargin,
            scale = scale,
            octaves = octaves,
            persistence = persistence
        };
    }

    // Generates a simulated column at world (blockX, blockZ) without touching any Chunk
    public static BlockType[] GenerateColumn(int blockX, int blockZ, ColumnGenerationParams p)
    {
        BlockType[] column = new BlockType[p.chunkHeight];
        for (int i = 0; i < p.chunkHeight; i++)
            column[i] = BlockTypes.AIR;

        float poplarNoise = Mathf.Pow(NoiseUtil.FBm(blockX + 6163, blockZ - 3200, 2, 0.005f), 0.5f);
        float heightNoise = NoiseUtil.FBm(blockX, blockZ, p.octaves, p.scale, p.persistence);
        float caveOpeningNoise = Mathf.Pow(NoiseUtil.FBm(blockX, blockZ, 2, 0.1f), 1.2f);
        float oceanNoise = Mathf.Pow(NoiseUtil.FBm(blockX, blockZ, 2, 0.005f), 0.5f);
        float mountainNoise = Mathf.Pow(NoiseUtil.FBm(blockX + 525, blockZ - 240, 2, 0.005f), 0.5f);
        float vegetationNoise = NoiseUtil.FBm(blockX, blockZ, 2, 0.5f);

        oceanNoise = (float)math.atan((oceanNoise - 0.65) / 0.02f) * (1 / math.PI + 0.01f) + 0.5f;
        oceanNoise = math.clamp(oceanNoise, 0, 1);
        mountainNoise = (float)math.atan((mountainNoise - 0.7) / 0.01f) * (1 / math.PI + 0f) + 0.5f;
        mountainNoise = math.clamp(mountainNoise, 0, 1);

        float terrainHeight = p.maxSolidHeight
            + oceanNoise * (p.baseTerrainHeight * heightNoise + (p.mountainHeight - p.baseTerrainHeight) * heightNoise * mountainNoise)
            + (p.waterLevel - p.maxSolidHeight + p.beachBreakHeight) * oceanNoise;

        int surfaceBlockCount = 0;
        for (int y = p.chunkHeight - 1; y >= 0; y--)
        {
            bool solid = y < terrainHeight;

            if (solid && y > 1 && surfaceBlockCount >= math.floor(p.caveSurfaceProtectionMargin * (1 - caveOpeningNoise)))
            {
                float cx = blockX * p.caveScale;
                float cy = y * p.caveScale;
                float cz = blockZ * p.caveScale;

                float caveNoise = NoiseUtil.Perlin3D(cx, cy, cz);
                if (caveNoise > p.caveMinThreshold && caveNoise < p.caveMaxThreshold)
                {
                    solid = false;
                }
            }

            BlockType type = BlockTypes.AIR;
            if (surfaceBlockCount > 0) surfaceBlockCount++;

            if (solid)
            {
                type = BlockTypes.STONE;

                if (surfaceBlockCount == 0)
                {
                    if (oceanNoise < 0.8 && y < p.waterLevel + 5)
                    {
                        type = BlockTypes.SAND;
                    }
                    else if (y < p.waterLevel + 25 - vegetationNoise * 4)
                    {
                        if (poplarNoise > 0.75)
                        {
                            type = BlockTypes.POPLAR_GRASS;
                        }
                        else
                        {
                            type = BlockTypes.GRASS;
                            if (vegetationNoise > p.vegetationThreshold
                                && y < p.chunkHeight - 1
                                && y < p.waterLevel + 10
                                && column[y + 1].IsSameBlock(BlockTypes.AIR))
                            {
                                column[y + 1] = BlockTypes.TALL_GRASS;
                            }
                        }
                    }
                    else
                    {
                        if (y > p.waterLevel + 30 || vegetationNoise < 0.45) type = BlockTypes.SNOW;
                        else type = BlockTypes.STONE;
                    }
                }
                surfaceBlockCount++;

                if (y < p.waterLevel + 15)
                {
                    if (y < p.chunkHeight - 1 && column[y + 1] == BlockTypes.GRASS)
                        type = BlockTypes.DIRT;
                    if (y < p.chunkHeight - 2 && column[y + 2] == BlockTypes.GRASS)
                        type = BlockTypes.DIRT;

                    if (y < p.chunkHeight - 1 && column[y + 1] == BlockTypes.SAND)
                        type = BlockTypes.SANDSTONE;
                    if (y < p.chunkHeight - 2 && column[y + 2] == BlockTypes.SAND)
                        type = BlockTypes.SANDSTONE;
                }

                if (surfaceBlockCount > 16 || y < 3) type = BlockTypes.DEEPSLATE;
            }
            else if (surfaceBlockCount == 0 && y <= p.waterLevel && oceanNoise < 0.75)
            {
                type = BlockTypes.WATER;
                if (y < p.chunkHeight - 1 && (column[y + 1].IsSameBlock(BlockTypes.WATER) || column[y + 1].IsSameBlock(BlockTypes.FULL_WATER)))
                    type = BlockTypes.FULL_WATER;
            }

            if (y == 0) type = BlockTypes.BEDROCK;
            column[y] = type;
        }

        return column;
    }

    void InitializeChunk()
    {
        chunkData = new Block[chunkSize, chunkHeight, chunkSize];
        ColumnGenerationParams colParams = GetColumnParams();

        for (int x = 0; x < chunkSize; x++)
        for (int z = 0; z < chunkSize; z++)
        {
            int blockX = x + worldOffset.x * chunkSize;
            int blockZ = z + worldOffset.y * chunkSize;

            BlockType[] column = GenerateColumn(blockX, blockZ, colParams);
            for (int y = 0; y < chunkHeight; y++)
            {
                chunkData[x, y, z] = new Block(column[y], new Vector3Int(x, y, z));
            }
        }
    }
    private void LoadData()
    {
        if(savedData == null) return;
        foreach(Vector3Int blockPos in savedData.Keys)
        {
            chunkData[blockPos.x, blockPos.y, blockPos.z].type = savedData[blockPos];
        }
    }

    public void DrawChunk(bool noVisuals = false)
    {
        List<Vector3> vertices = noVisuals ? null : new();
        List<int> triangles = noVisuals ? null : new();
        List<Vector2> uvs = noVisuals ? null : new();

        List<Vector3> colliderVertices = new();
        List<int> colliderTriangles = new();
        List<Vector2> colliderUvs = new();

        for(int x = 0; x < chunkSize; x++)
        for(int y = 0; y < chunkHeight; y++)
        for(int z = 0; z < chunkSize; z++)
        {
            Block block = chunkData[x, y, z];
            bool includeInCollider = block.isSolid();

            if(!block.isSolid() && !block.IsWater())
            {
                if(!noVisuals) block.AddNonSolidFaceToMesh(vertices, triangles, uvs);
                continue;
            }

            if(!HasSolidNeighbour(x, y, z + 1, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Front, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Front, colliderVertices, colliderTriangles, colliderUvs);
            }

            if(!HasSolidNeighbour(x, y, z - 1, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Back, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Back, colliderVertices, colliderTriangles, colliderUvs);
            }

            if(!HasSolidNeighbour(x, y + 1, z, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Top, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Top, colliderVertices, colliderTriangles, colliderUvs);
            }

            if(!HasSolidNeighbour(x, y - 1, z, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Bottom, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Bottom, colliderVertices, colliderTriangles, colliderUvs);
            }

            if(!HasSolidNeighbour(x - 1, y, z, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Left, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Left, colliderVertices, colliderTriangles, colliderUvs);
            }

            if(!HasSolidNeighbour(x + 1, y, z, block.IsWater()))
            {
                if(!noVisuals) block.AddSolidFaceToMesh(Block.CubeFace.Right, vertices, triangles, uvs);
                if(includeInCollider) block.AddSolidFaceToMesh(Block.CubeFace.Right, colliderVertices, colliderTriangles, colliderUvs);
            }
        }

        if(!noVisuals)
        {
            Mesh mesh = new Mesh
            {
                vertices = vertices.ToArray(),
                triangles = triangles.ToArray(),
                uv = uvs.ToArray()
            };

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            gameObject.GetOrAddComponent<MeshFilter>().mesh = mesh;
            MeshRenderer renderer = gameObject.GetOrAddComponent<MeshRenderer>();
            renderer.material = chunkMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else if(TryGetComponent<MeshRenderer>(out MeshRenderer existingRenderer))
        {
            existingRenderer.enabled = false;
        }

        Mesh colliderMesh = new Mesh
        {
            vertices = colliderVertices.ToArray(),
            triangles = colliderTriangles.ToArray(),
            uv = colliderUvs.ToArray()
        };

        colliderMesh.RecalculateNormals();
        colliderMesh.RecalculateBounds();

        gameObject.GetOrAddComponent<MeshCollider>().sharedMesh = colliderMesh;

        isDrawn = true;
    }


    /*
    public void DrawChunk()
    {
        // 1 - criar listas partilhadas
        List<Vector3> vertices = new();
        List<int> triangles = new();
        List<Vector2> uvs = new();
        
        List<Vector3> transparentVertices = new();
        List<int> transparentTriangles = new();
        List<Vector2> transparentUvs = new();

        // 2 - para cada bloco, adicionar todas as faces
        for(int x = 0; x < chunkSize; x++)
        for(int y = 0; y < chunkHeight; y++)
        for(int z = 0; z < chunkSize; z++)
        {
            Block block = chunkData[x, y, z];
            if(!block.isSolid() && !block.IsWater())
                {
                    if(block.IsFaceTransparent(Block.CubeFace.ALL)) block.AddNonSolidFaceToMesh(transparentVertices, transparentTriangles, transparentUvs);
                    else block.AddNonSolidFaceToMesh(vertices, triangles, uvs);
                    continue;   
                }
            
            if(!HasSolidNeighbour(x, y, z + 1, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Front)) block.AddSolidFaceToMesh(Block.CubeFace.Front, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Front, vertices, triangles, uvs);
            }
            if(!HasSolidNeighbour(x, y, z - 1, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Back)) block.AddSolidFaceToMesh(Block.CubeFace.Back, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Back, vertices, triangles, uvs);
            }
            if(!HasSolidNeighbour(x, y + 1, z, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Top)) block.AddSolidFaceToMesh(Block.CubeFace.Top, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Top, vertices, triangles, uvs);
            }
            if(!HasSolidNeighbour(x, y - 1, z, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Bottom)) block.AddSolidFaceToMesh(Block.CubeFace.Bottom, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Bottom, vertices, triangles, uvs);
            }
            if(!HasSolidNeighbour(x - 1, y, z, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Left)) block.AddSolidFaceToMesh(Block.CubeFace.Left, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Left, vertices, triangles, uvs);
            }
            if(!HasSolidNeighbour(x + 1, y, z, block.IsWater()))
            {
                if(block.IsFaceTransparent(Block.CubeFace.Right)) block.AddSolidFaceToMesh(Block.CubeFace.Right, transparentVertices, transparentTriangles, transparentUvs);       
                else block.AddSolidFaceToMesh(Block.CubeFace.Right, vertices, triangles, uvs);
            }
        }   

        // 3 - criar mesh e atribuir arrays
        Mesh mesh = new()
        {
            vertices = vertices.ToArray(),
            triangles = triangles.ToArray(),
            uv = uvs.ToArray()
        };
        Mesh transparentMesh = new()
        {
            vertices = transparentVertices.ToArray(),
            triangles = transparentTriangles.ToArray(),
            uv = transparentUvs.ToArray()
        };

        // 4 - recalcular normals e bounds
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        transparentMesh.RecalculateNormals();
        transparentMesh.RecalculateBounds();

        // 5 - atribuir ao mesh filter e renderer
        gameObject.GetOrAddComponent<MeshFilter>().mesh = mesh;
        gameObject.GetOrAddComponent<MeshRenderer>().material = chunkMaterial;
        gameObject.GetOrAddComponent<MeshCollider>().sharedMesh = mesh;
        gameObject.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject childMesh;
        if(transform.childCount == 0)
        {
            
            childMesh = new GameObject("TransparentMesh");
            childMesh.transform.SetParent(transform);
            //reset local transform to align with the parent
            childMesh.transform.localPosition = Vector3.zero;
            childMesh.transform.localRotation = Quaternion.identity;
        } else
        {
            childMesh = transform.Find("TransparentMesh").gameObject;
        }
        childMesh.GetOrAddComponent<MeshFilter>().mesh = transparentMesh;
        childMesh.GetOrAddComponent<MeshRenderer>().material = chunkTransparentMaterial;

        isDrawn = true;
    }*/
    
    bool HasSolidNeighbour(int x, int y, int z, bool isWaterCalling)
    {
        if(y > chunkHeight - 1 || y < 0 ) return false;
        Vector2Int offset = Vector2Int.zero;
        if(x > chunkSize - 1) offset = new Vector2Int(1, 0);
        if(x < 0) offset = new Vector2Int(-1, 0);
        if(z > chunkSize - 1) offset = new Vector2Int(0, 1);
        if(z < 0) offset = new Vector2Int(0, -1);
        if(Vector2Int.zero == offset) return chunkData[x, y, z].ObstructsFace(isWaterCalling);

        Chunk neighborChunk = worldManager.GetChunk(worldOffset + offset);
        if(null == neighborChunk) return false;
        int newX = (x + chunkSize) % chunkSize;
        int newZ = (z + chunkSize) % chunkSize;
        return neighborChunk.chunkData[newX, y, newZ].ObstructsFace(isWaterCalling);
    }
}