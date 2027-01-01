using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class StalkState : EnemyState
    {
        private NavMeshAgent agent;
        private Transform playerTarget;
        private float updateTimer = 0f;

        private float currentStalkSpeed = 3f;
        private float currentOptimalStalkDistance = 15f;
        private float currentPositionUpdateRate = 2f;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            // Get stalk parameters from the active StalkNode
            var stalkNode = controller.GetCurrentActiveNode() as AI.Graph.StalkNode;
            if (stalkNode != null)
            {
                currentStalkSpeed = stalkNode.stalkSpeed;
                currentOptimalStalkDistance = stalkNode.optimalStalkDistance;
                currentPositionUpdateRate = stalkNode.positionUpdateRate;
            }

            agent.speed = currentStalkSpeed;
            updateTimer = currentPositionUpdateRate; // Trigger immediately

            controller.SetMovementMode(EnemyController.MovementMode.Patrol, currentStalkSpeed, true);
        }

        public override void UpdateState()
        {
            if (playerTarget == null)
            {
                controller.SetMovementMode(EnemyController.MovementMode.Idle, 0f, false);
                return;
            }

            updateTimer += Time.deltaTime;

            if (updateTimer >= currentPositionUpdateRate)
            {
                updateTimer = 0f;

                // Find a spot behind the player at the optimal stalk distance
                Vector3 awayFromPlayer = -playerTarget.forward;
                Vector3 targetStalkPos = playerTarget.position + (awayFromPlayer * currentOptimalStalkDistance);

                if (NavMesh.SamplePosition(targetStalkPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                }
            }

            controller.SetMovementMode(EnemyController.MovementMode.Patrol, currentStalkSpeed, agent.velocity.sqrMagnitude > 0.01f);

            // Look at player if we reached the spot to "watch" them
            if (!agent.pathPending && agent.remainingDistance < 1f)
            {
                Vector3 lookDir = playerTarget.position - transform.position;
                lookDir.y = 0;
                if (lookDir.sqrMagnitude > 0.1f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 5f);
            }
        }

        public override void Exit()
        {
            if (agent.isActiveAndEnabled)
            {
                agent.ResetPath();
            }
        }
    }
}