using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace MyGame.AI
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class MimicPathState : EnemyState
    {
        private NavMeshAgent agent;
        private List<Vector3> pathToFollow;
        private int currentPathIndex;

        public override void Initialize(EnemyController controller, EnemyBlackboard blackboard, EnemyStateMachine stateMachine)
        {
            base.Initialize(controller, blackboard, stateMachine);
            agent = GetComponent<NavMeshAgent>();
        }

        public override void Enter()
        {
            currentPathIndex = 0;

            DirectorAI director = FindObjectOfType<DirectorAI>();
            if (director != null)
            {
                pathToFollow = director.globalBlackboard.GetData<List<Vector3>>("PlayerPathHistory");
            }

            if (pathToFollow == null || pathToFollow.Count == 0) return;

            // Start at the earliest known node in history
            agent.Warp(pathToFollow[0]); 
        }

        public override void UpdateState()
        {
            if (pathToFollow == null || currentPathIndex >= pathToFollow.Count)
            {
                // Finished mimicking
                blackboard.SetData("Tension", 0f);
                return;
            }

            if (!agent.pathPending && agent.remainingDistance < 1f)
            {
                currentPathIndex++;
                if (currentPathIndex < pathToFollow.Count)
                {
                    agent.SetDestination(pathToFollow[currentPathIndex]);
                }
            }
        }
    }
}