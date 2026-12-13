using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine.InputSystem;
using System;

[RequireComponent(typeof(CharacterController))]
public class RavineAgent : Agent
{
    public Transform targetTransform;
    public MeshRenderer feedbackRenderer;
    public Material winMaterial;
    public Material loseMaterial;
    public ArenaGenerator arenaGenerator;

    [Header("Movimento")]
    public float moveSpeed = 4f;
    public float gravity = 20f;
    public float jumpThreshold = 0.2f;
    public float minJumpVelocity = 6f;
    public float maxJumpVelocity = 18f;
    public float safeJumpDist = 5;

    private bool isJumping;

    [Header("Recompensa")]
    public float jumpCost = 0.01f;
    public float progressRewardScale = 0.05f;
    private CharacterController controller;
    private Vector3 velocity;
    private float smallestDist;
    public float maxObsDistance = 40;
    public int defaultDifficulty = 0;
    public float timePenalty = 0.5f;

    [Header("Ravine Fall Detection")]
    public float ravineFallDropThreshold = 3f;
    public float ravineFallPenalty = 2f;

    private bool notJumpedOverRavine = true; 
    private float episodeStartTime;
    private bool hasActiveEpisode;
    private float referenceGroundY;
    [Header("Stuck Detection")]
    public float stuckRadius = 1.5f;
    public int maxStepsInSameSpot = 30;
    public float stuckPenaltyPerStep = 0.01f;

    private Vector3 stuckAnchorPos;
    private int stepsInSameSpot;
    public override void Initialize()
    {
        controller = GetComponent<CharacterController>();
    }

    public override void OnEpisodeBegin()
    {
        notJumpedOverRavine = true;
        episodeStartTime = Time.time;
        hasActiveEpisode = true;

        int d = Mathf.RoundToInt(Academy.Instance.EnvironmentParameters
                    .GetWithDefault("difficulty", defaultDifficulty));
        BuildCourse(d);

        controller.enabled = false;
        transform.localRotation = Quaternion.identity;
        controller.enabled = true;
        velocity = Vector3.zero;
        smallestDist = GetHorizontalTargetDistance();
        referenceGroundY = transform.localPosition.y;
        stuckAnchorPos = transform.localPosition;
        stepsInSameSpot = 0;
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        Vector3 toTarget = targetTransform.localPosition - transform.localPosition;
        Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);

        if (flatDir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
            transform.localRotation = targetRot;
        }

        sensor.AddObservation(toTarget.normalized);
        sensor.AddObservation(Mathf.Clamp01(toTarget.magnitude / maxObsDistance)); 
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        if(timePenalty != 0f) AddReward(-timePenalty / MaxStep); // time penalty total approx -0.5 se nada acontecer

        float moveX = Mathf.Clamp(actions.ContinuousActions[0], -1f, 1f);
        float moveZ = Mathf.Clamp(actions.ContinuousActions[1], -1f, 1f);
        Vector3 horizontal = transform.localRotation * new Vector3(moveX, 0f, moveZ) * moveSpeed;
    
        bool grounded = controller.isGrounded;
        if (grounded && velocity.y < 0f)
        {
            velocity.y = -2f;
            isJumping = false;
        }

        if (actions.DiscreteActions[0] == 1 && grounded && !isJumping)
        {
            // Map [-1, 1] or [0, 1] action cleanly to [0, 1]; if policy already outputs [0, 1], Clamp01 keeps it in range
            float jumpInput = 1f;
            if (jumpInput > jumpThreshold)
            {
                float t = Mathf.InverseLerp(jumpThreshold, 1f, jumpInput);
                velocity.y = Mathf.Lerp(minJumpVelocity, maxJumpVelocity, t);
                isJumping = true;
                if (arenaGenerator.IsAgentWithinRavineDistance(safeJumpDist))
                {
                    if (notJumpedOverRavine)
                    {
                        notJumpedOverRavine = false;
                        //AddReward(jumpCost*2);   
                    }
                }
                else AddReward(-jumpCost);
            }
        }
        
        velocity.y -= gravity * Time.deltaTime;
        controller.Move((horizontal + Vector3.up * velocity.y) * Time.deltaTime);

        // stale position check.
        Vector3 flatPos = new Vector3(transform.localPosition.x, 0f, transform.localPosition.z);
        Vector3 flatAnchor = new Vector3(stuckAnchorPos.x, 0f, stuckAnchorPos.z);

        if (Vector3.Distance(flatPos, flatAnchor) <= stuckRadius)
        {
            stepsInSameSpot++;
            if (stepsInSameSpot > maxStepsInSameSpot && stuckPenaltyPerStep != 0f)
            {
                AddReward(-stuckPenaltyPerStep);
            }
        }
        else
        {
            stuckAnchorPos = transform.localPosition;
            stepsInSameSpot = 0;
        }

        bool nearRavine = arenaGenerator != null && arenaGenerator.IsAgentWithinRavineDistance(safeJumpDist);
        float currentY = transform.localPosition.y;

        if (controller.isGrounded) referenceGroundY = currentY;

        if (nearRavine)
        {
            float dropAmount = referenceGroundY - currentY;
            if (dropAmount >= ravineFallDropThreshold)
            {
                AddReward(-ravineFallPenalty);
                Finish(false);
                return;
            }
        }

        float currentTargetDistance = GetHorizontalTargetDistance();
        float deltaDistance = smallestDist - currentTargetDistance;
        if (deltaDistance > 0) AddReward(deltaDistance * progressRewardScale);
        smallestDist = Math.Min(currentTargetDistance, smallestDist);

        if (hasActiveEpisode && MaxStep > 0 && StepCount >= MaxStep - 1)
        {
            Finish(false);
        }
        if(transform.position.y < 0)
        {
            AddReward(-50f);
            Finish(false);
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var ca = actionsOut.ContinuousActions;
        var da = actionsOut.DiscreteActions;
        var keyboard = Keyboard.current;

        if (keyboard == null) return;

        float horizontal = 0;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal = 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal = -1f;

        float vertical = 0;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical = 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical = -1f;
        if (keyboard.spaceKey.isPressed) da[0] = 1;


        ca[0] = horizontal;
        ca[1] = vertical;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Target"))
        {
            AddReward(+2f);
            Finish(true);
        }
    }

    private void Finish(bool success)
    {
        RecordEpisodeStats(success);
        hasActiveEpisode = false;

        if (feedbackRenderer != null)
            feedbackRenderer.material = success ? winMaterial : loseMaterial;
        EndEpisode();
    }
    
    private void RecordEpisodeStats(bool success)
    {
        float timeTaken = Time.time - episodeStartTime;
        var stats = Academy.Instance.StatsRecorder;
        stats.Add("SuccessRate", success ? 1f : 0f, StatAggregationMethod.Average);
        stats.Add("TimeTaken", timeTaken, StatAggregationMethod.Average);
    }

    private void BuildCourse(int d)
    {
        arenaGenerator.GenerateArena(d > 0);
    }

    private float GetHorizontalTargetDistance()
    {
        if (targetTransform == null) return 0f;
        Vector3 diff = targetTransform.localPosition - transform.localPosition;
        diff.y = 0f;
        return diff.magnitude;
    }

}