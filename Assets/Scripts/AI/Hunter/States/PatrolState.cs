using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class PatrolState : EnemyState
    {
        private NavMeshAgent agent;
        private int currentPointIndex = 0;
        private float waitTimer = 0f;
        private bool isWaiting = false;
        private bool patrolStopPlayed = false;

        private float currentPatrolSpeed = 2f;
        private float currentWaitTime = 2f;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();
        }

        public override void Enter()
        {
            if (controller.patrolPoints == null || controller.patrolPoints.Length == 0) return;

            var patrolNode = controller.GetCurrentActiveNode() as AI.Graph.PatrolNode;
            if (patrolNode != null)
            {
                currentPatrolSpeed = patrolNode.patrolSpeed;
                currentWaitTime = patrolNode.waitTimeAtPoint;
            }

            agent.speed = currentPatrolSpeed;
            isWaiting = false;
            patrolStopPlayed = false;

            // Make sure agent is moving when we enter
            UnlockAgent();
            GoToNextPoint();
            controller.SetMovementMode(EnemyController.MovementMode.Patrol, -1f, true);
        }

        public override void UpdateState()
        {
            if (controller.patrolPoints == null || controller.patrolPoints.Length == 0)
            {
                controller.SetMovementMode(EnemyController.MovementMode.Idle, -1f, false);
                return;
            }

            if (isWaiting)
            {
                // Play the stop one-shot exactly once on arrival
                if (!patrolStopPlayed)
                {
                    controller.TriggerPatrolStop();
                    patrolStopPlayed = true;
                }

                // Agent stays locked the entire wait duration — animation plays cleanly
                waitTimer += Time.deltaTime;
                if (waitTimer >= currentWaitTime)
                {
                    isWaiting = false;
                    patrolStopPlayed = false;
                    currentPointIndex = (currentPointIndex + 1) % controller.patrolPoints.Length;

                    // Unlock BEFORE setting destination so agent starts immediately
                    UnlockAgent();
                    GoToNextPoint();
                    controller.SetMovementMode(EnemyController.MovementMode.Patrol, -1f, true);
                }
            }
            else
            {
                controller.SetMovementMode(
                    EnemyController.MovementMode.Patrol,
                    -1f,
                    agent.velocity.sqrMagnitude > 0.01f
                );

                if (!agent.pathPending && agent.remainingDistance < 0.5f)
                {
                    isWaiting = true;
                    waitTimer = 0f;
                    // FIX: lock agent the moment it arrives so it cannot slide
                    // toward the next point while the stop animation is playing
                    LockAgent();
                }
            }
        }

        public override void Exit()
        {
            // Always release on exit so other states don't inherit a frozen agent
            UnlockAgent();
            if (agent.isActiveAndEnabled)
                agent.ResetPath();
        }

        private void GoToNextPoint()
        {
            if (controller.patrolPoints.Length == 0) return;
            agent.SetDestination(controller.patrolPoints[currentPointIndex].position);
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