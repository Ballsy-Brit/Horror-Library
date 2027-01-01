using System;
using UnityEngine;

namespace MyGame.AI.Graph
{
    public class InvestigateNode : BehaviorNode
    {
        [Header("Investigate Speed")]
        [SerializeField, Range(0.5f, 10f)]
        public float investigateSpeed = 3.5f;

        [Header("Investigate Logic")]
        [Tooltip("Distance at which the enemy stops investigating and returns to patrol.")]
        public float loseInterestDistance = 15f;

        [SerializeField, Range(0f, 20f)]
        [Tooltip("Suspicion threshold below which the enemy loses interest and returns to patrol.")]
        public float minSuspicionToInvestigate = 5f;

        public override Type StateToExecute => typeof(InvestigateState);

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            bool heardNoise = blackboard.GetData<bool>("HeardNoise", false);
            bool inMainVision = blackboard.GetData<bool>("InMainVision", false);
            bool inPeripheral = blackboard.GetData<bool>("InPeripheralVision", false);
            float suspicion = blackboard.GetData<float>("Suspicion", 0f);
            Vector3 lastKnown = blackboard.GetData<Vector3>("LastKnownPlayerPosition", Vector3.zero);

            // If we are already in an active Investigate and haven't reached the point yet,
            // keep Investigate as the highest priority so the agent completes the movement.
            bool inInvestigate = blackboard.GetData<bool>("InInvestigate", false);
            bool reachedPoint = blackboard.GetData<bool>("ReachedInvestigationPoint", false);
            if (inInvestigate && !reachedPoint)
            {
                return baseWeight + 100f; // ensure Investigate stays active
            }

            // Main vision always triggers Chase, not Investigate — never score here for it
            if (inMainVision) return 0f;

            // Below minimum suspicion — no interest
            if (suspicion < minSuspicionToInvestigate) return 0f;

            float dist = Vector3.Distance(controller.transform.position, lastKnown);
            if (dist > loseInterestDistance) return 0f;

            // ── TIER 1: Actively hearing noise or peripheral detection ────────────
            if (heardNoise || inPeripheral)
                return baseWeight + 90f;

            // ── TIER 2: High suspicion from recent peripheral/hearing ────────────
            if (suspicion >= 75f)
                return baseWeight + 85f;

            // ── TIER 3: Moderate suspicion building ──────────────────────────────
            if (suspicion > 50f)
                return baseWeight + Mathf.Clamp(suspicion, 0f, 40f);

            return 0f;
        }
    }
}