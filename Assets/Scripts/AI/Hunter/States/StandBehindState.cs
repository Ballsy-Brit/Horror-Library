using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class StandBehindState : EnemyState
    {
        private NavMeshAgent agent;
        private Transform playerTarget;
        private float watchTimer;
        
        [SerializeField, Tooltip("How many seconds to remain standing behind the player before despawning.")]
        private float duration = 5f;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            watchTimer = 0f;

            if (playerTarget != null)
            {
                // Teleport safely directly behind player
                Vector3 behindPos = playerTarget.position - (playerTarget.forward * 2f);

                if (NavMesh.SamplePosition(behindPos, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                    transform.rotation = Quaternion.LookRotation(playerTarget.forward);
                }
            }
        }

        public override void UpdateState()
        {
            watchTimer += Time.deltaTime;

            // If the player turns around and sees us within the 5 seconds, 
            // the core Vision script will trigger SawPlayer, which breaks this state instantly via Utility Selector.
            if (watchTimer >= duration)
            {
                // Finished perfectly, despawn or drop tension
                blackboard.SetData("Tension", 0f); 
                gameObject.SetActive(false); // Mock disappearance 
            }
        }
    }
}