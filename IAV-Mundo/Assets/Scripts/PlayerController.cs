using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public float speed = 2f;

    public Transform playerCamera;
    public float mouseSensitivity = 100f;

    [Header("Spawn Ravine Prefab (G Key)")]
    public GameObject ravineAgentPrefab;
    public float spawnRadius = 10f;
    public float highSpawnY = 50f;

    private float xRotation = 0f;
    private GameObject ravineAgent;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        Movement();
        Rotation();
        HandleSpawnToggle();
    }

    void HandleSpawnToggle()
    {
        if (Keyboard.current == null || !Keyboard.current.gKey.wasPressedThisFrame)
            return;

        if (ravineAgent != null)
        {
            Destroy(ravineAgent);
            ravineAgent = null;
            return;
        }

        if (ravineAgentPrefab == null) return;

        Vector2 randomCircle = Random.insideUnitCircle * spawnRadius;
        Vector3 spawnPos = new Vector3(
            transform.position.x + randomCircle.x,
            transform.position.y + highSpawnY,
            transform.position.z + randomCircle.y);

        ravineAgent = Instantiate(ravineAgentPrefab, spawnPos, Quaternion.identity);
        RavineAgentInference inference1;
        if(ravineAgent.TryGetComponent(out inference1))
        {
            inference1.targetTransform = transform;
        }


        RavineAgentInference2 inference2;
        if (ravineAgent.TryGetComponent(out inference2))
        {
            inference2.targetTransform = transform;
        }
    }

    void Movement()
    {
        Vector3 input = Vector3.zero;
        if (Keyboard.current.aKey.isPressed) input += Vector3.left;
        if (Keyboard.current.dKey.isPressed) input += Vector3.right;
        if (Keyboard.current.wKey.isPressed) input += Vector3.forward;
        if (Keyboard.current.sKey.isPressed) input += Vector3.back;
        if (Keyboard.current.spaceKey.isPressed) input += Vector3.up;
        if (Keyboard.current.shiftKey.isPressed) input += Vector3.down;
        transform.Translate(input * Time.deltaTime * speed);
    }

    void Rotation()
    {
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float mouseX = mouseDelta.x * mouseSensitivity * 0.03f;
        float mouseY = mouseDelta.y * mouseSensitivity * 0.03f;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);
        playerCamera.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        transform.Rotate(Vector3.up * mouseX);
    }
}