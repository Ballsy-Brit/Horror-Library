using UnityEngine;
using MyGame.AI;

namespace MyGame.Events
{
    /// <summary>
    /// Reusable trigger script for activating enemies in trigger mode.
    /// 
    /// Attach this script to any GameObject with a Collider (set to "Is Trigger").
    /// When the player collides with this trigger, any enemy with trigger mode enabled
    /// will be activated and begin its hunt routine.
    /// 
    /// This is a one-time-use trigger — after activation, it will disable itself.
    /// This script works with any enemy that has an ActivateTriggerMode() method (e.g., StalkerAI, advanced enemies with trigger mode).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class EnemyActivationTrigger : MonoBehaviour
    {
        [Header("Trigger Settings")]
        [Tooltip("The enemy to activate when the player collides with this trigger.")]
        [SerializeField] private GameObject targetEnemy;

        [Tooltip("If true, searches for any StalkerAI component on the target enemy if one isn't found.")]
        [SerializeField] private bool autoFindStalkerAI = true;

        [Tooltip("If true, searches for any EnemyController component on the target enemy if one isn't found.")]
        [SerializeField] private bool autoFindEnemyController = true;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        private bool hasTriggered = false;
        private Collider triggerCollider;

        private void Start()
        {
            triggerCollider = GetComponent<Collider>();

            if (triggerCollider == null)
            {
                Debug.LogError($"[EnemyActivationTrigger] {gameObject.name}: No Collider found! This script requires a Collider with 'Is Trigger' checked.");
                enabled = false;
                return;
            }

            if (!triggerCollider.isTrigger)
            {
                Debug.LogWarning($"[EnemyActivationTrigger] {gameObject.name}: Collider is not set to 'Is Trigger'. Setting it now.");
                triggerCollider.isTrigger = true;
            }

            if (targetEnemy == null)
            {
                Debug.LogWarning($"[EnemyActivationTrigger] {gameObject.name}: Target Enemy not assigned. This trigger will not activate any enemy.");
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[EnemyActivationTrigger] {gameObject.name} initialized. Target: {(targetEnemy != null ? targetEnemy.name : "NONE")}");
            }
        }

        private void OnTriggerEnter(Collider collision)
        {
            // Only trigger once
            if (hasTriggered)
            {
                return;
            }

            // Check if the colliding object is the player
            if (!collision.CompareTag("Player"))
            {
                return;
            }

            if (targetEnemy == null)
            {
                Debug.LogWarning($"[EnemyActivationTrigger] {gameObject.name}: Player entered trigger but target enemy is null. Cannot activate.");
                return;
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[EnemyActivationTrigger] {gameObject.name}: Player collision detected! Activating enemy: {targetEnemy.name}");
            }

            // Try to activate the target enemy
            ActivateEnemy();

            // Mark as triggered and disable this trigger
            hasTriggered = true;
            enabled = false;
        }

        private void ActivateEnemy()
        {
            // First, try to find and activate StalkerAI
            StalkerAI stalkerAI = targetEnemy.GetComponent<StalkerAI>();
            if (stalkerAI != null && autoFindStalkerAI)
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[EnemyActivationTrigger] Activating StalkerAI on {targetEnemy.name}");
                }
                stalkerAI.ActivateTriggerMode();
                return;
            }

            // Try to find and activate advanced enemy (EnemyController with trigger mode)
            AI.EnemyController enemyController = targetEnemy.GetComponent<AI.EnemyController>();
            if (enemyController != null && autoFindEnemyController)
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[EnemyActivationTrigger] Activating EnemyController trigger mode on {targetEnemy.name}");
                }
                enemyController.ActivateTriggerMode();
                return;
            }

            // No suitable enemy component found
            if (enableDebugLogs)
            {
                Debug.LogWarning($"[EnemyActivationTrigger] {targetEnemy.name}: Could not find StalkerAI or EnemyController with trigger mode support.");
            }
        }

        /// <summary>
        /// Manually set the target enemy for this trigger (can be called from inspector or code).
        /// </summary>
        public void SetTargetEnemy(GameObject enemy)
        {
            targetEnemy = enemy;
        }

        /// <summary>
        /// Manually trigger the activation (useful for external event systems).
        /// </summary>
        public void ManuallyTrigger()
        {
            if (!hasTriggered && targetEnemy != null)
            {
                ActivateEnemy();
                hasTriggered = true;
                enabled = false;
            }
        }

        /// <summary>
        /// Check if this trigger has already been activated.
        /// </summary>
        public bool HasBeenTriggered => hasTriggered;
    }
}
