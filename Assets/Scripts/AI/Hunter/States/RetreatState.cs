using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class RetreatState : EnemyState
    {
        [SerializeField, Tooltip("How far away to run from the player.")]
        private float retreatDistance = 30f;

        [SerializeField, Tooltip("How many seconds to hide/retreat before dropping aggro completely.")]
        private float hideTime = 5f;
        
        private NavMeshAgent agent;
        private Transform playerTarget;
        private float retreatTimer = 0f;
        private bool isHidden = false;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            isHidden = false;
            retreatTimer = 0f;

            if (playerTarget != null)
            {
                // Run in the opposite direction
                Vector3 runAwayDir = (transform.position - playerTarget.position).normalized;
                Vector3 targetPos = transform.position + (runAwayDir * retreatDistance);

                if (NavMesh.SamplePosition(targetPos, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                }
            }
        }

        public override void UpdateState()
        {
            if (!isHidden)
            {
                if (!agent.pathPending && agent.remainingDistance < 1f)
                {
                    isHidden = true;
                }
            }
            else
            {
                retreatTimer += Time.deltaTime;
                if (retreatTimer >= hideTime)
                {
                    // Tension dissipated
                    blackboard.SetData("Tension", 0f);
                    blackboard.SetData("SawPlayer", false);
                    blackboard.SetData("Suspicion", 0f);
                }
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