using System;
using UnityEngine;

namespace MyGame.AI.Graph
{
    public class SearchNode : BehaviorNode
    {
        [Header("Search Speed")]
        [SerializeField, Range(0.5f, 10f), Tooltip("How fast the enemy searches around the last known position.")]
        public float searchSpeed = 2.5f;

        [Header("Search Logic")]
        [SerializeField, Range(1f, 30f), Tooltip("How wide the search radius is around the last known position.")]
        public float searchRadius = 10f;

        [SerializeField, Range(0.1f, 10f), Tooltip("Time in seconds before picking a new random spot in the radius.")]
        public float timeBetweenWanders = 3f;

        [SerializeField, Range(5f, 60f), Tooltip("Total time in seconds to spend searching before giving up.")]
        public float totalSearchTime = 15f;

        [SerializeField, Tooltip("Suspicion level required to start searching (0-100).")]
        public float suspicionThreshold = 30f;

        public override Type StateToExecute => typeof(SearchState);

        public override float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller)
        {
            bool heardNoise = blackboard.GetData<bool>("HeardNoise", false);
            float suspicion = blackboard.GetData<float>("Suspicion", 0f);
            Vector3 lastKnownPlayerPosition = blackboard.GetData<Vector3>("LastKnownPlayerPosition", Vector3.zero);

            // Only search if we've actually reached the investigation point (prevents premature searching)
            bool reachedPoint = blackboard.GetData<bool>("ReachedInvestigationPoint", false);
            if (!reachedPoint) return 0f;

            // Only search if we're suspicious or heard noise
            if (!heardNoise && suspicion < suspicionThreshold)
                return 0f;

            float dist = Vector3.Distance(controller.transform.position, lastKnownPlayerPosition);

            // If player is too far, don't bother searching
            if (dist > searchRadius * 2)
                return 0f;

            // Return score based on suspicion level
            return baseWeight + Mathf.Clamp(suspicion, 0f, 30f);
        }
    }
}
