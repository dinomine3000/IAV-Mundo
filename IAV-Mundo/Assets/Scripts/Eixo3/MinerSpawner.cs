using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Faz aparecer o mineiro e o cão em terra firme num dos chunks iniciais
// (perto do jogador) e liga todas as referências entre NPC, cão, mundo e UI.
public class MinerSpawner : MonoBehaviour
{
    [Header("Referencias da cena")]
    public WorldManager worldManager;
    public Transform player;

    [Header("Prefabs")]
    public GameObject minerPrefab;
    public GameObject dogPrefab;

    [Header("Mineiro Localizacao")]
    public Vector2Int preferredChunkOffset = new Vector2Int(1, 0);
    public float waitTimeout = 15f;

    private static readonly Vector2Int[] FallbackOffsets =
    {
        new Vector2Int(0, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1),
    };

    private IEnumerator Start()
    {
        Vector2Int playerChunk = VoxelWorldQuery.BlockToChunk(
            Mathf.FloorToInt(player.position.x), Mathf.FloorToInt(player.position.z));

        var candidates = new List<Vector2Int> { playerChunk + preferredChunkOffset };
        foreach (Vector2Int o in FallbackOffsets) candidates.Add(playerChunk + o);

        float t = 0f;
        while (worldManager.GetChunk(candidates[0]) == null && t < waitTimeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        foreach (Vector2Int chunk in candidates)
        {
            if (worldManager.GetChunk(chunk) == null) continue;
            if (!TryFindSpotInChunk(chunk, out Vector3Int minerBlock)) continue;

            Spawn(minerBlock);
            yield break;
        }
    }

    private void Spawn(Vector3Int minerBlock)
    {
        Vector3 minerPos = new Vector3(minerBlock.x, minerBlock.y + 0.5f, minerBlock.z);
        Vector3 toPlayer = player.position - minerPos;
        toPlayer.y = 0f;
        Quaternion rot = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

        GameObject miner = Instantiate(minerPrefab, minerPos, rot);
        miner.name = "Miner_Marco";

        RavineAgentInference2 dog = null;
        if (dogPrefab != null)
        {
            Vector3Int dogBlock = TryFindSpotNear(minerBlock, 3, out Vector3Int found) ? found : minerBlock;
            Vector3 dogPos = new Vector3(dogBlock.x, dogBlock.y + 1f, dogBlock.z);
            GameObject dogObj = Instantiate(dogPrefab, dogPos, rot);
            dogObj.name = "Cao_Martim";

            dog = dogObj.GetComponent<RavineAgentInference2>();
        }

        MinerActions actions = miner.GetComponent<MinerActions>();
        if (actions != null) actions.Setup(worldManager, player, dog);

        MinerDialogueUI ui = miner.GetComponentInChildren<MinerDialogueUI>(true);
        ui.SetPlayer(player);
    }

    // Procura uma zona da chunk.
    private bool TryFindSpotInChunk(Vector2Int chunk, out Vector3Int spot)
    {
        int baseX = chunk.x * Chunk.chunkSize;
        int baseZ = chunk.y * Chunk.chunkSize;
        int c = Chunk.chunkSize / 2;

        for (int r = 0; r < c; r++)
        for (int dx = -r; dx <= r; dx++)
        for (int dz = -r; dz <= r; dz++)
        {
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
            if (IsValidSpot(baseX + c + dx, baseZ + c + dz, out spot)) return true;
        }
        spot = default;
        return false;
    }

    // Procura um sítio válido à volta do mineiro.
    private bool TryFindSpotNear(Vector3Int center, int radius, out Vector3Int spot)
    {
        for (int r = 1; r <= radius; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue; // só o anel atual
                    if (IsValidSpot(center.x + dx, center.z + dz, out spot)) return true;
                }
        spot = default;
        return false;
    }

    private bool IsValidSpot(int wx, int wz, out Vector3Int spot)
    {
        spot = default;
        int top = VoxelWorldQuery.GetTopSolidY(worldManager, wx, wz);
        if (top < 1) return false;

        if (!VoxelWorldQuery.TryGetBlock(worldManager, wx, top, wz, out Block ground)) return false;
        if (ground.type.IsSameBlock(BlockTypes.LEAVES) || ground.type.IsSameBlock(BlockTypes.LOG)) return false;

        for (int y = top + 1; y <= top + 2; y++)
        {
            if (!VoxelWorldQuery.TryGetBlock(worldManager, wx, y, wz, out Block b)) return false;
            if (b.isSolid() || b.IsWater()) return false;
        }

        spot = new Vector3Int(wx, top, wz);
        return true;
    }
}
