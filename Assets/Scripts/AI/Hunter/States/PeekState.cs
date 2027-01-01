using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class PeekState : EnemyState
    {
        private NavMeshAgent agent;
        private Transform playerTarget;
        
        [SerializeField, Tooltip("How many seconds to stare at the player before disappearing.")]
        private float peekDuration = 4f;
        
        private float timer;
        private bool hasArrived;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            timer = 0f;
            hasArrived = false;

            if (playerTarget != null)
            {
                // We want to find a corner.
                // Simple prototype: sample a navmesh position safely away from player
                // but raycast to intentionally obscure exactly half of the body.
                // For this implementation, we will move them out of direct sight 
                // but keep them looking at the player.

                Vector3 offsetLoc = playerTarget.position + ((playerTarget.right + playerTarget.forward).normalized * 15f);
                if (NavMesh.SamplePosition(offsetLoc, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                }
            }
        }

        public override void UpdateState()
        {
            if (!hasArrived)
            {
                if (!agent.pathPending && agent.remainingDistance < 0.5f)
                {
                    hasArrived = true;
                }
            }
            else
            {
                // Peek
                if (playerTarget != null)
                {
                    Vector3 lookDir = playerTarget.position - transform.position;
                    lookDir.y = 0;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 5f);
                }

                timer += Time.deltaTime;
                if (timer >= peekDuration)
                {
                    // Relocate completely or disappear
                    gameObject.SetActive(false); 
                }
            }
        }
    }
}