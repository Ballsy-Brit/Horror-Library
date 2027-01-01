using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class PretendIgnoranceState : EnemyState
    {
        private NavMeshAgent agent;
        private Transform playerTarget;
        
        [SerializeField, Tooltip("How many seconds to ignore the player before resuming normal logic.")]
        private float ignoranceDuration = 4f;
        
        private float timer;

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

            if (playerTarget != null)
            {
                // Force look directly at player for 1 second...
                Vector3 lookDir = playerTarget.position - transform.position;
                lookDir.y = 0;
                transform.rotation = Quaternion.LookRotation(lookDir);

                // Then pick a random spot tangential to them and start walking away slowly
                Vector3 tangentialDir = Vector3.Cross(lookDir.normalized, Vector3.up);
                agent.speed = 1.5f; // Slow walk

                if (NavMesh.SamplePosition(transform.position + (tangentialDir * 15f), out NavMeshHit hit, 10f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                }

                // Stop natural vision processing from re-aggroing them during this event
                blackboard.SetData("SawPlayer", false);
            }
        }

        public override void UpdateState()
        {
            timer += Time.deltaTime;
            if (timer >= ignoranceDuration)
            {
                agent.speed = 3.5f; // Reset default speed
                // Allow standard utility loops to resume
            }
        }
    }
}