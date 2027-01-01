using System;

namespace MyGame.AI.Graph
{
    public class RetreatNode : BehaviorNode
    {
        public override Type StateToExecute => null; // Implemented later

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            return 0f;
        }
    }
}
