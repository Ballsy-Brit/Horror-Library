using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class InvestigateState : EnemyState
    {
        [SerializeField] private float initialPauseDuration = 1.5f;
        [SerializeField] private float searchDuration = 5f;
        [SerializeField] private float targetUpdateThreshold = 1f;

        [Header("Rotation")]
        [SerializeField, Range(0.01f, 0.5f)] private float rotationSpeed = 0.15f;
        [SerializeField, Range(0.1f, 10f)] private float rotationThreshold = 2f;

        private NavMeshAgent agent;
        private float searchTimer;
        private bool reachedTarget;
        private Vector3 currentTarget;
        private float currentInvestigateSpeed = 3.5f;
        private bool wasHeardNoiseLastFrame = false;
        private bool isInitialPause = false;
        private float initialPauseTimer = 0f;

        // Tracks whether we've already looked at the investigation target during this Investigate state
        private bool hasLookedAtTarget = false;
        private float lookRotationTimer = 0f;
        private const float MAX_LOOK_DURATION = 3f; // Max time spent trying to complete look

        // FIX: tracks whether we are in the locked pause where the agent must not move
        private bool agentLockedForAnimation = false;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();
        }

        public override void Enter()
        {
            reachedTarget = false;
            searchTimer = 0f;
            wasHeardNoiseLastFrame = false;
            initialPauseTimer = 0f;

            var investigateNode = controller.GetCurrentActiveNode() as AI.Graph.InvestigateNode;
            if (investigateNode != null)
                currentInvestigateSpeed = investigateNode.investigateSpeed;

            agent.speed = currentInvestigateSpeed;
            currentTarget = blackboard.GetData("LastKnownPlayerPosition", transform.position);
            blackboard.SetData("ReachedInvestigationPoint", false);

            // Mark on the blackboard that we are currently investigating so other systems can respect this mode
            if (blackboard != null) {
                blackboard.SetData("InInvestigate", true);
                blackboard.SetData("InvestigatingActive", true);
            }

            // Reset the one-time lookup flag for this Investigate event
            hasLookedAtTarget = false;

            // Determine whether this Investigate Enter corresponds to a new event (new last-known position)
            float lastKnownTs = blackboard.GetData<float>("LastKnownPositionTimestamp", 0f);
            float lastInvestigateStopTs = blackboard.GetData<float>("InvestigateStopPlayedTimestamp", 0f);

            // If this is a new investigation (timestamp newer), perform the stop animation/lock once and record it.
            if (lastKnownTs > 0f && lastKnownTs > lastInvestigateStopTs)
            {
                // Record that we've performed the investigate stop for this event
                blackboard.SetData("InvestigateStopPlayedTimestamp", lastKnownTs);

                // Play the one-time stop animation by locking the agent during the initial pause
                isInitialPause = true;
                LockAgent();
            }
            else
            {
                // No new event: skip the initial pause and allow the agent to move immediately towards the current target
                isInitialPause = false;
                UnlockAgent();
                if (agent.isActiveAndEnabled)
                    agent.SetDestination(currentTarget);
            }

            controller.SetMovementMode(EnemyController.MovementMode.Investigate, -1f, false);
        }

        public override void UpdateState()
        {
            if (isInitialPause)
            {
                controller.SetMovementMode(EnemyController.MovementMode.Investigate, -1f, false);

                // Rotate toward target while standing still (smooth, one-time)
                if (!hasLookedAtTarget)
                {
                    lookRotationTimer += Time.deltaTime;
                    bool rotationComplete = RotationHelper.SmoothLookAt(transform, currentTarget, rotationSpeed, rotationThreshold);

                    // Mark complete when rotation reaches target OR timeout reached
                    if (rotationComplete || lookRotationTimer >= MAX_LOOK_DURATION)
                    {
                        hasLookedAtTarget = true;
                        lookRotationTimer = 0f;
                    }
                }

                initialPauseTimer += Time.deltaTime;
                if (initialPauseTimer >= initialPauseDuration)
                {
                    isInitialPause = false;
                    // FIX: only release the agent and set destination AFTER the pause finishes
                    UnlockAgent();
                    if (agent.isActiveAndEnabled)
                        agent.SetDestination(currentTarget);
                }
                return;
            }

            bool currentHeardNoise = blackboard.GetData<bool>("HeardNoise", false);
            bool newNoiseDetected = currentHeardNoise && !wasHeardNoiseLastFrame;
            wasHeardNoiseLastFrame = currentHeardNoise;

            Vector3 latestPos = blackboard.GetData("LastKnownPlayerPosition", transform.position);
            if (Vector3.Distance(latestPos, currentTarget) > targetUpdateThreshold)
            {
                currentTarget = latestPos;

                // Only update the agent's destination silently if we've already looked at the target once
                // If we haven't yet looked at it for this Investigate event, do not force another look
                if (agent.isActiveAndEnabled)
                    agent.SetDestination(currentTarget);

                reachedTarget = false;
                searchTimer = 0f;
                blackboard.SetData("ReachedInvestigationPoint", false);
            }

            if (!reachedTarget)
            {
                bool moving = agent.velocity.sqrMagnitude > 0.01f;
                controller.SetMovementMode(EnemyController.MovementMode.Investigate, -1f, moving);

                // Robust arrival detection: only mark reached when path is ready and agent is effectively stopped near the destination
                if (!agent.pathPending)
                {
                    float stopping = agent.stoppingDistance > 0f ? agent.stoppingDistance : 0.5f;
                    if ((agent.hasPath && agent.remainingDistance <= stopping + 0.5f) || (!agent.hasPath && agent.velocity.sqrMagnitude < 0.01f && agent.remainingDistance <= 1.5f))
                    {
                        reachedTarget = true;
                        blackboard.SetData("ReachedInvestigationPoint", true);
                    }
                }
            }
            else
            {
                controller.SetMovementMode(EnemyController.MovementMode.Investigate, -1f, false);
                searchTimer += Time.deltaTime;

                if (newNoiseDetected)
                {
                    searchTimer = 0f;
                    Vector3 newTarget = blackboard.GetData("LastKnownPlayerPosition", transform.position);

                    // On new noise while already investigating:
                    // - Update the internal target silently (agent will move to it)
                    // - Do NOT cause another full rotation look (hasLookedAtTarget stays true)
                    // This preserves the "look once" behavior per investigate event
                    if (Vector3.Distance(newTarget, currentTarget) > targetUpdateThreshold)
                    {
                        currentTarget = newTarget;
                        reachedTarget = false;
                        blackboard.SetData("ReachedInvestigationPoint", false);

                        // Update agent destination but don't trigger another look rotation
                        if (agent.isActiveAndEnabled)
                            agent.SetDestination(currentTarget);
                    }
                }

                if (searchTimer >= searchDuration)
                {
                    blackboard.SetData("HeardNoise", false);
                    controller.SetMovementMode(EnemyController.MovementMode.Idle, -1f, false);
                }
            }
        }

        public override void Exit()
        {
            // Always release agent lock on exit so other states aren't blocked
            UnlockAgent();
            if (agent.isActiveAndEnabled)
                agent.ResetPath();

            if (blackboard != null) {
                blackboard.SetData("InInvestigate", false);
                blackboard.SetData("InvestigatingActive", false);
            }
        }

        // ── Agent lock helpers ────────────────────────────────────────────

        private void LockAgent()
        {
            if (agent == null || !agent.isActiveAndEnabled) return;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.isStopped = true;
            agentLockedForAnimation = true;
        }

        private void UnlockAgent()
        {
            if (agent == null || !agent.isActiveAndEnabled) return;
            agent.isStopped = false;
            agentLockedForAnimation = false;
        }
    }
}