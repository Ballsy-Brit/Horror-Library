using UnityEngine;
using System.Collections.Generic;

namespace MyGame.AI
{
    /// <summary>
    /// Tracks the player's path history and idle status, pushing them to the global blackboard 
    /// so the AI can use them for rare behavioral events (like Stand Behind and Mimic Path).
    /// Attach this script directly to the Player.
    /// </summary>
    public class PlayerTracker : MonoBehaviour
    {
        [Tooltip("How often to drop a path breadcrumb.")]
        public float pathDropInterval = 1f;
        [Tooltip("Maximum amount of path history to remember.")]
        public int maxPathNodes = 15;

        private float idleTimer = 0f;
        private Vector3 lastPos;
        private Queue<Vector3> pathQueue = new Queue<Vector3>();

        private EnemyBlackboard globalBlackboard;

        private void Start()
        {
            lastPos = transform.position;

            // Connect to the Director's global blackboard
            DirectorAI director = FindObjectOfType<DirectorAI>();
            if (director != null)
            {
                globalBlackboard = director.globalBlackboard;
            }

            InvokeRepeating(nameof(RecordPath), pathDropInterval, pathDropInterval);
        }

        private void Update()
        {
            if (globalBlackboard == null) return;

            // Check if player is relatively idle (moving less than 0.1 units per frame)
            if (Vector3.Distance(transform.position, lastPos) < 0.1f * Time.deltaTime)
            {
                idleTimer += Time.deltaTime;
            }
            else
            {
                idleTimer = 0f;
            }

            lastPos = transform.position;
            globalBlackboard.SetData("PlayerIdleTime", idleTimer);
        }

        private void RecordPath()
        {
            pathQueue.Enqueue(transform.position);

            if (pathQueue.Count > maxPathNodes)
            {
                pathQueue.Dequeue();
            }

            if (globalBlackboard != null)
            {
                // Push standard list to blackboard so AI can iterate it
                globalBlackboard.SetData("PlayerPathHistory", new List<Vector3>(pathQueue));
            }
        }
    }
}