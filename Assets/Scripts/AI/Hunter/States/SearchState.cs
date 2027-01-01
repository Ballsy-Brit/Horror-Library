using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class SearchState : EnemyState
    {
        private NavMeshAgent agent;
        private float wanderTimer;
        private float overallTimer;
        private Vector3 searchCenter;

        private float currentSearchSpeed = 2.5f;
        private float currentSearchRadius = 10f;
        private float currentTimeBetweenWanders = 3f;
        private float currentTotalSearchTime = 15f;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();
        }

        public override void Enter()
        {
            var searchNode = controller.GetCurrentActiveNode() as AI.Graph.SearchNode;
            if (searchNode != null)
            {
                currentSearchSpeed = searchNode.searchSpeed;
                currentSearchRadius = searchNode.searchRadius;
                currentTimeBetweenWanders = searchNode.timeBetweenWanders;
                currentTotalSearchTime = searchNode.totalSearchTime;
            }

            agent.speed = currentSearchSpeed;
            overallTimer = 0f;
            wanderTimer = currentTimeBetweenWanders;
            searchCenter = blackboard.GetData("LastKnownPlayerPosition", transform.position);

            // -1 = driver uses its own inspector speed for animation
            controller.SetMovementMode(EnemyController.MovementMode.Search, -1f, true);

            // BGM is now handled centrally by EnemyController.HandleStateBGM()
        }

        public override void UpdateState()
        {
            overallTimer += Time.deltaTime;
            wanderTimer += Time.deltaTime;

            if (overallTimer >= currentTotalSearchTime)
            {
                blackboard.SetData("Suspicion", 0f);
                controller.SetMovementMode(EnemyController.MovementMode.Idle, -1f, false);
                return;
            }

            if (wanderTimer >= currentTimeBetweenWanders)
            {
                wanderTimer = 0f;
                Vector3 randomPoint = searchCenter + Random.insideUnitSphere * currentSearchRadius;
                if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, currentSearchRadius, NavMesh.AllAreas))
                    agent.SetDestination(hit.position);
            }

            controller.SetMovementMode(EnemyController.MovementMode.Search, -1f, agent.velocity.sqrMagnitude > 0.01f);
        }

        public override void Exit()
        {
            if (agent.isActiveAndEnabled) agent.ResetPath();
        }
    }
}