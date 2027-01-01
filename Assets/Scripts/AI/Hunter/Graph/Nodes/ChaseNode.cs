using System;
using UnityEngine;

namespace MyGame.AI.Graph
{
    public class ChaseNode : BehaviorNode
    {
        [Header("Chase Speed")]
        [SerializeField, Range(1f, 15f)]
        public float chaseSpeed = 6f;

        [Header("Chase Logic")]
        [Tooltip("Distance at which the enemy gives up chasing and moves to Search.")]
        public float loseInterestDistance = 25f;

        [Tooltip("Seconds to keep chasing last known position after losing ALL vision " +
                 "before handing off to Search. 0 = immediate handoff.")]
        public float gracePeriodAfterLosingVision = 0f;

        private float timeSinceLastVision = 0f;

        public override Type StateToExecute => typeof(ChaseState);

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            bool inMainVision = blackboard.GetData<bool>("InMainVision", false);
            bool inPeripheral = blackboard.GetData<bool>("InPeripheralVision", false);
            bool sawPlayer = blackboard.GetData<bool>("SawPlayer", false);

            // CRITICAL: Chase ONLY enters from main vision (SawPlayer) or while already chasing.
            // Hearing alone (HeardNoise) and peripheral vision alone NEVER initiate Chase.
            // Peripheral vision is only used as a continuation tracker while already chasing.

            Vector3 lastKnown = blackboard.GetData<Vector3>("LastKnownPlayerPosition", Vector3.zero);
            float distToLastKnown = Vector3.Distance(controller.transform.position, lastKnown);

            // Hard exit: too far from last known position
            if (distToLastKnown > loseInterestDistance)
            {
                timeSinceLastVision = 0f;
                blackboard.SetData("SawPlayer", false);
                return 0f;
            }

            // If in Investigate state, do not promote Chase from peripheral or hearing alone.
            // Only main vision (sawPlayer) can promote to chase.
            bool inInvestigate = blackboard.GetData<bool>("InInvestigate", false);
            if (inInvestigate && !sawPlayer)
            {
                timeSinceLastVision = 0f;
                return 0f;
            }

            // TIER 1: Player actively in main vision — highest priority, always chase
            if (inMainVision)
            {
                timeSinceLastVision = 0f;
                return baseWeight + 100f;
            }

            // TIER 2: Fully spotted via main vision previously (SawPlayer flag set)
            if (sawPlayer)
            {
                timeSinceLastVision = 0f;
                return baseWeight + 95f;
            }

            // TIER 3: Currently chasing and player still in peripheral vision
            // Peripheral acts as a secondary tracker ONLY while already chasing
            bool currentlyChasing = controller.CurrentMovementMode == EnemyController.MovementMode.Chase;
            if (currentlyChasing && inPeripheral)
            {
                timeSinceLastVision = 0f;
                return baseWeight + 90f;
            }

            // TIER 4: Grace period after losing all vision while already chasing
            if (currentlyChasing)
            {
                timeSinceLastVision += Time.deltaTime;
                if (timeSinceLastVision <= gracePeriodAfterLosingVision)
                    return baseWeight + 70f;

                // Grace expired — hand off to Search
                timeSinceLastVision = 0f;
                return 0f;
            }

            // Never start chase from hearing or peripheral vision alone — vision only
            timeSinceLastVision = 0f;
            return 0f;
        }
    }
}