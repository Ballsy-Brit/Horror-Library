using System;

namespace MyGame.AI.Graph
{
    public class RareEventNode : BehaviorNode
    {
        public override Type StateToExecute => null; // Implemented later

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            return 0f;
        }
    }
}
