using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class RavineAgentInference : Agent
{
    public Transform targetTransform;

    [Header("Movement")]
    public float moveSpeed = 4f;
    public float gravity = 20f;
    public float jumpThreshold = 0.2f;
    public float maxJump = 25f;
    public float maxObsDistance = 40f;

    private CharacterController controller;
    private Vector3 velocity;
    private bool isJumping;

    public override void Initialize()
    {
        controller = GetComponent<CharacterController>();
    }

    public override void OnEpisodeBegin()
    {
        controller.enabled = false;
        transform.localRotation = Quaternion.identity;
        controller.enabled = true;
        velocity = Vector3.zero;
        isJumping = false;
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        if (targetTransform == null)
        {
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(0f);
            return;
        }

        Vector3 toTarget = targetTransform.localPosition - transform.localPosition;
        Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);

        if (flatDir.sqrMagnitude > 0.0001f)
        {
            transform.localRotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
        }

        sensor.AddObservation(toTarget.normalized);
        sensor.AddObservation(Mathf.Clamp01(toTarget.magnitude / maxObsDistance));
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        float moveX = actions.ContinuousActions.Length > 0 ? Mathf.Clamp(actions.ContinuousActions[0], -1f, 1f) : 0f;
        float moveZ = actions.ContinuousActions.Length > 1 ? Mathf.Clamp(actions.ContinuousActions[1], -1f, 1f) : 0f;
        Vector3 horizontal = transform.localRotation * new Vector3(moveX, 0f, moveZ) * moveSpeed;

        bool grounded = controller.isGrounded;
        if (grounded && velocity.y < 0f)
        {
            velocity.y = -2f;
            isJumping = false;
        }

        if (actions.DiscreteActions.Length > 0 && actions.DiscreteActions[0] == 1 && grounded && !isJumping)
        {
            float jumpInput = actions.ContinuousActions.Length > 2
                ? Mathf.Clamp01(actions.ContinuousActions[2])
                : 1f;

            if (jumpInput > jumpThreshold)
            {
                velocity.y = maxJump;
                isJumping = true;
            }
        }

        velocity.y -= gravity * Time.deltaTime;
        controller.Move((horizontal + Vector3.up * velocity.y) * Time.deltaTime);
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var ca = actionsOut.ContinuousActions;
        var da = actionsOut.DiscreteActions;
        var keyboard = Keyboard.current;

        if (keyboard == null) return;

        float horizontal = 0f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal = 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal = -1f;

        float vertical = 0f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical = 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical = -1f;

        float jumpLevel = 0f;
        if (keyboard.digit1Key.isPressed) jumpLevel = 0.1f;
        else if (keyboard.digit2Key.isPressed) jumpLevel = 0.2f;
        else if (keyboard.digit3Key.isPressed) jumpLevel = 0.3f;
        else if (keyboard.digit4Key.isPressed) jumpLevel = 0.4f;
        else if (keyboard.digit5Key.isPressed) jumpLevel = 0.5f;
        else if (keyboard.digit6Key.isPressed) jumpLevel = 0.6f;
        else if (keyboard.digit7Key.isPressed) jumpLevel = 0.7f;
        else if (keyboard.digit8Key.isPressed) jumpLevel = 0.8f;
        else if (keyboard.digit9Key.isPressed) jumpLevel = 0.9f;
        else if (keyboard.digit0Key.isPressed) jumpLevel = 1f;

        if (ca.Length > 0) ca[0] = horizontal;
        if (ca.Length > 1) ca[1] = vertical;
        if (ca.Length > 2) ca[2] = jumpLevel;
        if (da.Length > 0) da[0] = jumpLevel > 0f ? 1 : 0;
    }
}