using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
public class WorldManager : MonoBehaviour
{
    [Header("Referências")]
    public Transform player;
    public GameObject chunkPrefab;
    public Material chunkMaterial;
    public Material chunkTransparentMaterial;
    [Header("Configuração")]
    public int renderDistance = 3;
    public float renderDistanceRemoveMultiplier = 2.5f;
    public int chunksGeneratedPerFrame = 2;
    public int chunksRenderedPerFrame = 5;

    [Header("Configuração de geração de Chunks")]
    public int octaves = 6;
    public float persistence = 0.3f;
    public float scale = 0.05f;
    public float densityScale = 0.2f;
    public float densityThreshold = 0.1f;
    public int initialGridSize = 5;

    [Header("Customização da geração de Chunks")]
    public int chunkHeight = 32;
    public int maxSolidHeight = 12;
    public int waterLevel = 35;
    public int beachBreakHeight = 5;
    public int baseTerrainHeight = 7;
    public int mountainHeight = 25;
    private Coroutine buildRoutine;
    private Coroutine renderRoutine;
    private Dictionary<Vector2Int, GameObject> activeChunks = new();
    private Dictionary<Vector2Int, Dictionary<Vector3Int, BlockType>> chunkSavedData = new(); 
    private Vector2Int lastPlayerChunk = new Vector2Int(int.MinValue, int.MinValue);

    void Start()
    {
        Vector2Int? lastPlayerChunkOpt = GetPlayerChunk();
        if(!lastPlayerChunkOpt.HasValue) return;
        lastPlayerChunk = lastPlayerChunkOpt.Value;
        float diff = (initialGridSize - 1)/2f;
        int min = -Mathf.FloorToInt(diff);
        int max = Mathf.CeilToInt(diff);

        for (int cx = min; cx < max; cx++)
        for (int cz = min; cz < max; cz++)
        {
            Vector2Int coord = new(lastPlayerChunk.x + cx, lastPlayerChunk.y + cz);
            SpawnChunk(coord);
            GenerateNeighborChunks(coord);
        }
        for (int cx = min; cx < max; cx++)
        for (int cz = min; cz < max; cz++)
        {
            Chunk chunk = GetChunk(new(lastPlayerChunk.x + cx, lastPlayerChunk.y + cz));
            if(chunk == null) continue;
            chunk.DrawChunk();
        }

        if(min == 0 && max == 0)
        {
            Vector2Int coord = new(lastPlayerChunk.x, lastPlayerChunk.y);
            SpawnChunk(coord);
            GenerateNeighborChunks(coord);
            Chunk chunk = GetChunk(new(lastPlayerChunk.x, lastPlayerChunk.y));
            if(chunk == null) return;
            chunk.DrawChunk();
        }
    }
    void Update()
    {
        Vector2Int? currentOpt = GetPlayerChunk();
        if(!currentOpt.HasValue) return;
        Vector2Int current = currentOpt.Value;
        if(current != lastPlayerChunk)
        {
            lastPlayerChunk = current;
            //UpdateChunks();
            if(buildRoutine != null)
                StopCoroutine(buildRoutine);
            if(renderRoutine != null)
                StopCoroutine(renderRoutine);

            RemoveDistantChunks(current);
            List<Vector2Int> needed = GetNeededChunksNearestFirst(current);

            buildRoutine = StartCoroutine(BuildChunks(needed));
            //BuildAllChunks(needed);
            renderRoutine = StartCoroutine(RenderChunks(needed));   
        }
    }
    Vector2Int? GetPlayerChunk()
    {
        if(player == null) return null;
        Vector3 pos = player.position;
        return new Vector2Int(
            Mathf.FloorToInt(pos.x / Chunk.chunkSize),
            Mathf.FloorToInt(pos.z / Chunk.chunkSize));
    }
    List<Vector2Int> GetNeededChunksNearestFirst(Vector2Int currentCenterChunk)
    {
        List<Vector2Int> needed = new();
        Vector2Int center = currentCenterChunk;
        for(int i = 0; i <= renderDistance; i++)
        {
            for(int x = center.x - i; x <= center.x + i; x++)
            for(int z = center.y - i; z <= center.y + i; z++)
            {
                Vector2Int vec = new(x, z);
                if(!needed.Contains(vec))
                    needed.Add(vec);
            } 
        }  
        return needed;
    }
    void RemoveDistantChunks(Vector2Int currentCenterChunk)
    {
        
        HashSet<Vector2Int> toRemove = new HashSet<Vector2Int>();
        foreach(Vector2Int vec in activeChunks.Keys)
        {
            if(Math.Abs(vec.x - currentCenterChunk.x) > renderDistance*renderDistanceRemoveMultiplier
                || Math.Abs(vec.y - currentCenterChunk.y) > renderDistance*renderDistanceRemoveMultiplier ){
                toRemove.Add(vec);
            }
        }
        foreach(Vector2Int vec in toRemove)
        {
            if(GetChunk(vec).GetSavedData() != null)
                chunkSavedData[vec] = GetChunk(vec).GetSavedData();
            Destroy(activeChunks[vec]);
            activeChunks.Remove(vec);
        }   
    }

    public void removeChunk(Vector2Int chunkCoords)
    {
        activeChunks.Remove(chunkCoords);
    }
    
    IEnumerator BuildChunks(List<Vector2Int> chunksNeeded)
    {
        int count = 0;
        bool check = false;
        foreach (var coord in chunksNeeded)
        {
         
            
            if (SpawnChunk(coord)) check = true;
            if(GenerateNeighborChunks(coord)) check = true;
            if (check)
            {
                check = false;
                if(++count >= chunksGeneratedPerFrame)
                {
                    count = 0;
                    yield return null; //pausa ate o prox frame
                }
            }
        }
    }

    bool GenerateNeighborChunks(Vector2Int coord)
    {
        bool check = false;      
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0) continue;
                if (x != 0 && y != 0) continue;

                Vector2Int adjCoord = new(coord.x + x, coord.y + y);

                // Check if this specific neighbor is needed and not already active
                if (SpawnChunk(adjCoord))
                    check = true;
            }
        }
        return check;
    }
    
    IEnumerator RenderChunks(List<Vector2Int> chunksNeeded)
    {
        int count = 0;
        foreach (var coord in chunksNeeded)
        {
            Chunk chunk = GetChunk(coord);
            count++;
            if(chunk != null && !chunk.isDrawn)
                chunk.DrawChunk();
            
            if(count >= chunksRenderedPerFrame)
            {
                count = 0;
                yield return null; //pausa ate o prox frame
            }
        }
    }

    void BuildAllChunks(List<Vector2Int> chunksNeeded)
    {
        foreach (var coord in chunksNeeded)
        {
            SpawnChunk(coord);   
        }
    }

    //returns true if it generated the chunk, false otherwise
    bool SpawnChunk(Vector2Int coord)
    {
        if(activeChunks.ContainsKey(coord)) return false;
        Vector2Int chunkPos = coord * Chunk.chunkSize;
        GameObject chunkObj = Instantiate(chunkPrefab);
        chunkObj.transform.position = new Vector3(chunkPos.x, 0, chunkPos.y);
        
        Chunk chunk = chunkObj.GetComponent<Chunk>();
        
        chunk.Setup(scale, octaves, persistence, maxSolidHeight, chunkHeight, waterLevel, mountainHeight, baseTerrainHeight, beachBreakHeight);
        if(chunkSavedData.ContainsKey(coord))
            chunk.SetSavedData(chunkSavedData[coord]);
        chunk.Initialize(new(coord.x, coord.y), this);
        activeChunks.Add(coord, chunkObj);
        return true;
    }

    public void AddChunk(Vector2Int coord, GameObject chunkObj)
    {
        activeChunks.Add(coord, chunkObj);
    }

    public Chunk GetChunk(Vector2Int chunkPos)
    {
        if(activeChunks.TryGetValue(chunkPos, out GameObject go))
        {
            return go.GetComponent<Chunk>();
        }
        return null;
    }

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

    public bool TryGetChunkAt(int wx, int wz, out Chunk chunk, out int lx, out int lz, out Vector2Int chunkCoord)
    {
        chunkCoord = BlockToChunk(wx, wz);
        lx = wx - chunkCoord.x * Chunk.chunkSize;
        lz = wz - chunkCoord.y * Chunk.chunkSize;
        chunk = GetChunk(chunkCoord);
        return chunk != null && chunk.chunkData != null;
    }

    public bool IsColumnLoaded(int wx, int wz)
    {
        return TryGetChunkAt(wx, wz, out _, out _, out _, out _);
    }

    public bool TryGetBlock(int wx, int wy, int wz, out Block block)
    {
        block = null;
        if (!TryGetChunkAt(wx, wz, out Chunk chunk, out int lx, out int lz, out _)) return false;
        if (wy < 0 || wy >= chunk.chunkHeight) return false;
        block = chunk.chunkData[lx, wy, lz];
        return block != null;
    }

    public int GetTopSolidY(int wx, int wz)
    {
        if (!TryGetChunkAt(wx, wz, out Chunk chunk, out int lx, out int lz, out _)) return -1;
        for (int y = chunk.chunkHeight - 1; y >= 0; y--)
            if (chunk.chunkData[lx, y, lz].isSolid()) return y;
        return -1;
    }

    public bool SetBlock(int wx, int wy, int wz, BlockType type, HashSet<Vector2Int> dirtyChunks)
    {
        if (!TryGetChunkAt(wx, wz, out Chunk chunk, out int lx, out int lz, out Vector2Int coord)) return false;
        if (wy < 1 || wy >= chunk.chunkHeight) return false;

        chunk.ChangeBlock(new Vector3Int(lx, wy, lz), type);

        if (dirtyChunks != null)
        {
            dirtyChunks.Add(coord);
            if (lx == 0) dirtyChunks.Add(coord + Vector2Int.left);
            if (lx == Chunk.chunkSize - 1) dirtyChunks.Add(coord + Vector2Int.right);
            if (lz == 0) dirtyChunks.Add(coord + Vector2Int.down);
            if (lz == Chunk.chunkSize - 1) dirtyChunks.Add(coord + Vector2Int.up);
        }
        return true;
    }

    public void RedrawChunks(HashSet<Vector2Int> dirtyChunks)
    {
        foreach (Vector2Int c in dirtyChunks)
        {
            Chunk chunk = GetChunk(c);
            if (chunk != null) chunk.DrawChunk();
        }
    }
}