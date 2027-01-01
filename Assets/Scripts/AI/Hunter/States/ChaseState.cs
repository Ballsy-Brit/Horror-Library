using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class ChaseState : EnemyState
    {
        [Header("Humanoid Movement Tuning")]
        [SerializeField] private float angularSpeed = 400f;
        [SerializeField] private float acceleration = 12f;
        [SerializeField, Tooltip("Keep at 0 to prevent stop-start braking while player is moving away. " +
                                  "Only raise this if you want the enemy to stop at melee range.")]
        private float stoppingDistance = 0f;

        [Header("Pre-Chase Look")]
        [SerializeField, Tooltip("Seconds to lock the agent and look at the player before chasing.")]
        private float preChaseStopDuration = 0.8f;
        [SerializeField, Range(0.01f, 0.5f)]
        private float lookRotationSpeed = 0.2f;
        [SerializeField, Range(0.1f, 10f)]
        private float lookRotationThreshold = 3f;

        [Header("Turn Around")]
        [SerializeField] private float turnAroundAngleThreshold = 90f;
        [SerializeField] private float turnAroundRotateSpeed = 360f;
        [SerializeField] private float turnAroundHoldDuration = 0.3f;
        [SerializeField] private float turnAroundMinSpeed = 0.5f;

        [SerializeField, Tooltip("No turn-around when the player is closer than this. The enemy steers instead of stopping.")]
        private float turnAroundMinDistance = 3f;
        [SerializeField, Tooltip("Minimum seconds between two turn-arounds, so circling the enemy cannot keep stopping it.")]
        private float turnAroundCooldown = 4f;

        [Header("Tracking Memory")]
        [SerializeField, Tooltip("Seconds the enemy keeps following your real position after losing sight of you. 0 = off. Keep below the No-Vision Escape timeout.")]
        private float trackingMemory = 1.5f;

        [Header("No-Vision Escape")]
        [SerializeField, Tooltip("Seconds with no vision before forcing a re-evaluation to Search.")]
        private float noVisionEscapeTimeout = 2f;

        private NavMeshAgent agent;
        private Transform playerTarget;
        private float currentChaseSpeed = 6f;

        // Pre-chase
        private bool preChaseStopPlaying = false;
        private float preChaseStopTimer = 0f;
        private bool wasAlreadyChasing = false;
        private bool preChaseRotationComplete = false;

        // Turn-around
        private bool isTurningAround = false;
        private float turnAroundTimer = 0f;
        private bool turnAroundComplete = false;

        // No-vision
        private float noVisionTimer = 0f;
        private float timeUnseen = 0f;
        private float nextTurnAroundTime = 0f;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            var chaseNode = controller.GetCurrentActiveNode() as AI.Graph.ChaseNode;
            if (chaseNode != null)
                currentChaseSpeed = chaseNode.chaseSpeed;

            agent.angularSpeed = angularSpeed;
            agent.acceleration = acceleration;
            agent.stoppingDistance = stoppingDistance; // 0 = never brakes early
            agent.autoBraking = false;            // never slow before destination
            agent.speed = currentChaseSpeed;

            noVisionTimer = 0f;
            timeUnseen = 0f;
            isTurningAround = false;
            turnAroundComplete = false;

            wasAlreadyChasing = blackboard.GetData<bool>("WasAlreadyChasing", false);
            blackboard.SetData("WasAlreadyChasing", true);

            if (!wasAlreadyChasing && preChaseStopDuration > 0f)
            {
                LockAgent();
                preChaseStopPlaying = true;
                preChaseStopTimer = 0f;
                preChaseRotationComplete = false;
                controller.SetMovementMode(EnemyController.MovementMode.Chase, -1f, false);
            }
            else
            {
                preChaseStopPlaying = false;
                // Path immediately on re-entry so there is no single-frame pause
                PathToLastKnown();
                controller.SetMovementMode(EnemyController.MovementMode.Chase, -1f, true);
            }
        }

        public override void UpdateState()
        {
            // ── Pre-chase look ────────────────────────────────────────────
            if (preChaseStopPlaying)
            {
                preChaseStopTimer += Time.deltaTime;

                if (playerTarget != null)
                {
                    preChaseRotationComplete = RotationHelper.SmoothLookAt(
                        transform, playerTarget.position,
                        lookRotationSpeed, lookRotationThreshold);
                }

                if (preChaseStopTimer >= preChaseStopDuration)
                {
                    preChaseStopPlaying = false;
                    UnlockAgent();
                    PathToLastKnown();
                    controller.SetMovementMode(EnemyController.MovementMode.Chase, -1f, true);
                }
                return;
            }

            // ── Turn-around ───────────────────────────────────────────────
            if (isTurningAround)
            {
                UpdateTurnAround();
                return;
            }

            // ── Active chase ──────────────────────────────────────────────
            if (playerTarget == null)
            {
                controller.SetMovementMode(EnemyController.MovementMode.Idle, -1f, false);
                return;
            }

            bool inMainVision = blackboard.GetData<bool>("InMainVision", false);
            bool inPeripheral = blackboard.GetData<bool>("InPeripheralVision", false);
            bool hasAnyVision = inMainVision || inPeripheral;

            // No-vision escape
            if (!hasAnyVision)
            {
                noVisionTimer += Time.deltaTime;
                timeUnseen += Time.deltaTime;
                if (noVisionTimer >= noVisionEscapeTimeout)
                {
                    noVisionTimer = 0f;
                    controller.ForceDecision();
                }
            }
            else
            {
                noVisionTimer = 0f;
                timeUnseen = 0f;
            }

            // Turn-around check
            if (ShouldTurnAround())
            {
                StartTurnAround();
                return;
            }

            // FIX: update destination every frame while player is visible so the
            // agent always points at the current player position — no coast-and-stop
            // between timer ticks. Fall back to last known position when out of vision.
            if (hasAnyVision || timeUnseen <= trackingMemory)
            {
                // Keep LastKnownPlayerPosition fresh while visible or still remembered
                blackboard.SetData("LastKnownPlayerPosition", playerTarget.position);
                agent.SetDestination(playerTarget.position);
            }
            else
            {
                // Out of vision — path to last known, only update occasionally
                // to avoid thrashing the navmesh when the position isn't changing
                PathToLastKnown();
            }

            controller.SetMovementMode(
                EnemyController.MovementMode.Chase,
                -1f,
                agent.velocity.sqrMagnitude > 0.01f
            );
        }

        public override void Exit()
        {
            UnlockAgent();
            if (agent.isActiveAndEnabled)
                agent.ResetPath();

            if (controller.CurrentStateType != typeof(ChaseState))
                blackboard.SetData("WasAlreadyChasing", false);
        }

        // ─── Turn-Around ──────────────────────────────────────────────────

        private bool ShouldTurnAround()
        {
            if (agent.velocity.sqrMagnitude < turnAroundMinSpeed * turnAroundMinSpeed)
                return false;
            if (playerTarget == null) return false;
            if (Time.time < nextTurnAroundTime) return false;

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < turnAroundMinDistance * turnAroundMinDistance) return false;

            return Vector3.Angle(transform.forward, toPlayer.normalized) > turnAroundAngleThreshold;
        }

        private void StartTurnAround()
        {
            LockAgent();
            isTurningAround = true;
            turnAroundTimer = 0f;
            turnAroundComplete = false;
            controller.TriggerTurnAround();
            controller.SetMovementMode(EnemyController.MovementMode.Chase, -1f, false);
        }

        private void UpdateTurnAround()
        {
            if (playerTarget == null) { FinishTurnAround(); return; }

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;

            if (toPlayer.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    Quaternion.LookRotation(toPlayer.normalized),
                    turnAroundRotateSpeed * Time.deltaTime);

                if (Quaternion.Angle(transform.rotation, Quaternion.LookRotation(toPlayer.normalized)) < 10f)
                    turnAroundComplete = true;
            }
            else
            {
                turnAroundComplete = true;
            }

            if (turnAroundComplete)
            {
                turnAroundTimer += Time.deltaTime;
                if (turnAroundTimer >= turnAroundHoldDuration)
                    FinishTurnAround();
            }
        }

        private void FinishTurnAround()
        {
            isTurningAround = false;
            nextTurnAroundTime = Time.time + turnAroundCooldown;
            UnlockAgent();
            PathToLastKnown();
            controller.SetMovementMode(EnemyController.MovementMode.Chase, -1f, true);
        }

        // ─── Helpers ──────────────────────────────────────────────────────

        private void PathToLastKnown()
        {
            if (!agent.isActiveAndEnabled) return;
            Vector3 target = blackboard.GetData<Vector3>("LastKnownPlayerPosition",
                playerTarget != null ? playerTarget.position : transform.position);
            agent.SetDestination(target);
        }

        private void LockAgent()
        {
            if (agent == null || !agent.isActiveAndEnabled) return;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.isStopped = true;
        }

        private void UnlockAgent()
        {
            if (agent == null || !agent.isActiveAndEnabled) return;
            agent.isStopped = false;
        }
    }
}