using UnityEngine;
using UnityEngine.AI;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class FakeDisappearanceState : EnemyState
    {
        private NavMeshAgent agent;
        private Transform playerTarget;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTarget = player.transform;
        }

        public override void Enter()
        {
            if (playerTarget == null) return;

            // Pick a point 10 meters away, strictly OUT of the player's FOV
            Vector3 behindPlayerDir = -playerTarget.forward;
            Vector3 targetRelocate = playerTarget.position + (behindPlayerDir * 10f);

            if (NavMesh.SamplePosition(targetRelocate, out NavMeshHit hit, 15f, NavMesh.AllAreas))
            {
                // Instantly warp to location, faking a disappearance.
                // Ensures they are still technically nearby to build dread.
                agent.Warp(hit.position);

                // Immediately drop state aggro flags so standard idle/stalk logic kicks back in
                blackboard.SetData("SawPlayer", false); 
            }
        }
    }
}