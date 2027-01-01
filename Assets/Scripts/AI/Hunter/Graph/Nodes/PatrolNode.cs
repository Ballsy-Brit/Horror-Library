using System;
using UnityEngine;

namespace MyGame.AI.Graph
{
    public class PatrolNode : BehaviorNode
    {
        [Header("Patrol Speed & Timing")]
        [SerializeField, Range(0.5f, 10f)]
        public float patrolSpeed = 2f;

        [SerializeField, Range(0f, 10f)]
        public float waitTimeAtPoint = 2f;

        public override Type StateToExecute => typeof(PatrolState);

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            bool heardNoise = blackboard.GetData<bool>("HeardNoise", false);
            bool inMainVision = blackboard.GetData<bool>("InMainVision", false);
            bool inPeripheral = blackboard.GetData<bool>("InPeripheralVision", false);
            float suspicion = blackboard.GetData<float>("Suspicion", 0f);

            // Main vision active — Chase should win, not patrol
            if (inMainVision) return 0f;

            // If we're currently committed to an Investigate (walking toward last-known), do not override with Patrol
            bool investigatingActive = blackboard.GetData<bool>("InvestigatingActive", false);
            if (investigatingActive) return 0f;

            // Peripheral or hearing elevated — Investigate should win
            if (heardNoise || inPeripheral || suspicion > 0f)
                return baseWeight * 0.1f;

            // Default fallback — nothing is happening
            return baseWeight;
        }
    }
}