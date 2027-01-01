using System.Collections.Generic;
using UnityEngine;
using MyGame.AI.Graph;

namespace MyGame.AI
{
    /// <summary>
    /// Evaluates all nodes in the BehaviorGraph and selects the highest scoring action.
    /// </summary>
    public class UtilitySelector : MonoBehaviour
    {
        /// <summary>
        /// Evaluates all nodes and returns the type of state the FSM should enter and the active node.
        /// </summary>
        public System.Type GetBestState(EnemyBlackboard blackboard, EnemyController controller, out BehaviorNode activeNode)
        {
            float bestScore = -1f;
            System.Type bestState = null;
            activeNode = null;

            if (controller.behaviorGraph == null || controller.behaviorGraph.nodes == null) return null;

            foreach (var node in controller.behaviorGraph.nodes)
            {
                if (node == null) continue;

                float score = node.CalculateUtility(blackboard, controller);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestState = node.StateToExecute;
                    activeNode = node;
                }
            }

            return bestState;
        }
    }
}