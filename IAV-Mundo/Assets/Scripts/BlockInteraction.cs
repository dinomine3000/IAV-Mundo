using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.Windows;

public class BlockInteraction : MonoBehaviour
{
    public WorldManager worldManager;
    public float maxDistance = 6f;

    public BlockType placeType = BlockTypes.STONE;

    private int layerMask;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }
    
    void Awake()
    {
        layerMask = LayerMask.GetMask("ChunkBlocks");
    }

    // Update is called once per frame
    void Update()
    {
        Debug.DrawRay(Camera.main.transform.position, Camera.main.transform.forward * maxDistance, Color.green);
        if (Mouse.current.leftButton.wasPressedThisFrame)
            BreakBlock();
        if (Mouse.current.rightButton.wasPressedThisFrame)
            PlaceBlock();
    }

    void BreakBlock()
    {
        Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, layerMask))
        {
            ModifyBlock(hit.point - hit.normal * 0.5f, BlockTypes.AIR);
        } else
        {
            ModifyBlock(Camera.main.transform.position, BlockTypes.AIR);
        }
    }

    void PlaceBlock()
    {
        Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, layerMask))
        {
            ModifyBlock(hit.point + hit.normal * 0.5f, placeType);
        }
    }

    void ModifyBlock(Vector3 worldPos, BlockType type)
    {
        Vector3Int b = WorldManager.WorldToBlock(worldPos);
        if (!worldManager.TryGetBlock(b.x, b.y, b.z, out Block block)) return;
        if (type.IsSameBlock(BlockTypes.AIR) && type.IsSameBlock(block.type)) return;

        var dirty = new HashSet<Vector2Int>();
        if (!worldManager.SetBlock(b.x, b.y, b.z, type, dirty)) return;
        worldManager.RedrawChunks(dirty);
    }

    public void changePlaceType(BlockType blockType)
    {
        placeType = blockType;
    }
}
