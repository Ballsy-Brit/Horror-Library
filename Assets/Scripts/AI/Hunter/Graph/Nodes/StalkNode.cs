using System;
using UnityEngine;

namespace MyGame.AI.Graph
{
    public class StalkNode : BehaviorNode
    {
        [Header("Stalk Speed")]
        [SerializeField, Range(0.5f, 8f), Tooltip("How fast the enemy stalks the player from behind.")]
        public float stalkSpeed = 3f;

        [Header("Stalk Logic")]
        [SerializeField, Range(5f, 50f), Tooltip("How far behind the player the AI should attempt to stay.")]
        public float optimalStalkDistance = 15f;

        [SerializeField, Range(0.5f, 10f), Tooltip("How often in seconds to update the position to stay behind the player.")]
        public float positionUpdateRate = 2f;

        [SerializeField, Range(0f, 100f), Tooltip("Tension level at which stalking becomes likely (0-100).")]
        public float tensionThreshold = 60f;

        public override Type StateToExecute => typeof(StalkState);

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            float tension = blackboard.GetData<float>("Tension", 0f);
            bool sawPlayer = blackboard.GetData<bool>("SawPlayer", false);

            // Stalk when tense but not actively seeing the player
            if (tension > tensionThreshold && !sawPlayer)
                return baseWeight + (tension / 2f);

            return 0f;
        }
    }
}
