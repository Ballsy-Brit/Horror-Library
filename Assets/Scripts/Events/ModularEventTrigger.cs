using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using MyGame.World;

namespace MyGame.Events
{
    /// <summary>
    /// A modular, configurable event sequence trigger for horror pacing, scripting and level design.
    ///
    /// HOW TO SET UP
    ///   1. Add this to a GameObject with a Collider (set "Is Trigger" for Player Touch / Look modes).
    ///   2. Pick HOW it activates   (Activation section).
    ///   3. Pick WHEN it may fire   (Limits &amp; Conditions section).
    ///   4. Fill in WHAT happens    (Event Sequence section).
    ///
    /// NOTE: Renamed fields use [FormerlySerializedAs] so existing scenes/prefabs keep their values.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [AddComponentMenu("Events/Modular Event Trigger")]
    public class ModularEventTrigger : MonoBehaviour
    {
        public enum RoomVariantAction
        {
            SetVariant = 0,
            NextVariant = 1,
            PreviousVariant = 2
        }

        // =====================================================================
        // 1. ACTIVATION  - how the trigger gets fired
        // =====================================================================

        // --- Player Look ---
        [SerializeField, FormerlySerializedAs("isLookTrigger")]
        [Tooltip("Fire when the player looks at this trigger (no collision needed). While ON, walking into the collider does NOT fire it.")]
        private bool useLookActivation = false;

        [SerializeField, FormerlySerializedAs("lookTriggerDistance")]
        [Tooltip("Maximum distance (metres) the player can be from the look point and still trigger it.")]
        private float lookMaxDistance = 15f;

        [SerializeField, FormerlySerializedAs("lookAnchor")]
        [Tooltip("Optional point the player must look at. Defaults to this object's transform.")]
        private Transform lookPoint;

        // --- Enemy State ---
        [SerializeField, FormerlySerializedAs("isAutoTrigger")]
        [Tooltip("Fire automatically when a monitored enemy enters a given movement mode or state. No player interaction needed.")]
        private bool useEnemyStateActivation = false;

        [SerializeField, FormerlySerializedAs("autoTriggerEnemy")]
        [Tooltip("The enemy to watch. Used by both the Fire and Reset conditions.")]
        private AI.EnemyController monitoredEnemy;

        [SerializeField, FormerlySerializedAs("autoTriggerMovementMode")]
        [Tooltip("Fire when the enemy is in this movement mode. Ignored if 'Fire On State Name' is filled in.")]
        private AI.EnemyController.MovementMode fireOnMovementMode = AI.EnemyController.MovementMode.Chase;

        [SerializeField, FormerlySerializedAs("autoTriggerStateName")]
        [Tooltip("Optional exact state name (e.g. ChaseState, InvestigateState). Case-insensitive. Overrides Movement Mode if set.")]
        private string fireOnStateName = "";

        // --- Enemy State Reset ---
        [SerializeField, FormerlySerializedAs("autoResetOnState")]
        [Tooltip("Re-arm this trigger after it has fired, once the enemy reaches the reset condition below.")]
        private bool resetWhenEnemyReachesState = false;

        [SerializeField, FormerlySerializedAs("autoResetMovementMode")]
        [Tooltip("Reset when the enemy is in this movement mode. Ignored if 'Reset On State Name' is filled in.")]
        private AI.EnemyController.MovementMode resetOnMovementMode = AI.EnemyController.MovementMode.Patrol;

        [SerializeField, FormerlySerializedAs("autoResetStateName")]
        [Tooltip("Optional exact state name (e.g. PatrolState). Case-insensitive. Overrides Movement Mode if set.")]
        private string resetOnStateName = "";

        // =====================================================================
        // 2. LIMITS & CONDITIONS - when it is allowed to fire
        // =====================================================================

        [SerializeField]
        [Tooltip("Can only fire once (forces Max Activations to 1).")]
        private bool triggerOnce = true;

        [SerializeField]
        [Tooltip("How many times it can fire before being disabled. Only used if 'Trigger Once' is OFF.")]
        private int maxActivations = 1;

        [SerializeField]
        [Tooltip("Fire any number of times, ignoring Max Activations.")]
        private bool infiniteActivations = false;

        [SerializeField]
        [Tooltip("Seconds before it can fire again (when not one-time).")]
        private float cooldownTime = 0f;

        [SerializeField, Range(0f, 100f)]
        [Tooltip("Percentage chance to fire (0-100). Use for random scares.")]
        private float triggerChance = 100f;

        [SerializeField]
        [Tooltip("Optional: this trigger only fires if the given trigger has already fired.")]
        private ModularEventTrigger prerequisiteTrigger;

        // =====================================================================
        // 3. EVENT SEQUENCE - what happens
        // =====================================================================

        [SerializeField]
        [Tooltip("Actions executed in order when the trigger fires. Each has its own pre/post delay.")]
        private List<EventSequenceItem> eventSequence = new List<EventSequenceItem>();

        // =====================================================================
        // 4. ROOM VARIANT (optional)
        // =====================================================================

        [SerializeField]
        [Tooltip("Optional RoomVariantController to change when this fires.")]
        private RoomVariantController roomVariantController;

        [SerializeField, FormerlySerializedAs("variantActionType")]
        [Tooltip("What to do to the room: Set a specific variant, go to the Next, or go to the Previous.")]
        private RoomVariantAction roomVariantAction = RoomVariantAction.NextVariant;

        [SerializeField, FormerlySerializedAs("variantIndexToSet")]
        [Tooltip("Variant index to apply (only used by SetVariant).")]
        private int roomVariantIndex = 0;

        // =====================================================================
        // 5. DEBUG
        // =====================================================================

        [SerializeField]
        [Tooltip("Print trigger/enemy-state logs to the Console. Turn OFF for builds and perf testing.")]
        private bool showDebugLogs = true;

        // ---------------------------------------------------------------------
        // Runtime state
        // ---------------------------------------------------------------------
        private bool hasTriggered = false;
        private bool isOnCooldown = false;
        private int activationCount = 0;

        private Camera playerCamera;
        private float lastLookCheckTime = 0f;

        /// <summary>True once this trigger has fired at least once (used by prerequisite checks).</summary>
        public bool HasTriggered => hasTriggered;
        public int ActivationCount => activationCount;
        public bool IsOnCooldown => isOnCooldown;

        private bool HasActivationsLeft => infiniteActivations || maxActivations <= 0 || activationCount < maxActivations;

        // ---------------------------------------------------------------------
        // Unity messages
        // ---------------------------------------------------------------------
        private void Start()
        {
            playerCamera = Camera.main;

            // Backwards compatibility: "Trigger Once" forces a single activation.
            if (triggerOnce) maxActivations = 1;

            if (lookPoint == null) lookPoint = transform;
        }

        private void Update()
        {
            UpdateEnemyStateReset();
            UpdateEnemyStateActivation();
            UpdateLookActivation();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!useLookActivation && other.CompareTag("Player"))
            {
                TryActivate();
            }
        }

        // ---------------------------------------------------------------------
        // Activation modes
        // ---------------------------------------------------------------------
        private void UpdateEnemyStateReset()
        {
            if (resetWhenEnemyReachesState && hasTriggered && monitoredEnemy != null)
            {
                if (IsResetConditionMet())
                {
                    Log($"{gameObject.name} - Resetting trigger (enemy in reset state)");
                    ResetTrigger();
                }
            }
        }

        private void UpdateEnemyStateActivation()
        {
            if (!useEnemyStateActivation || isOnCooldown) return;

            if (!HasActivationsLeft) return;

            if (monitoredEnemy != null)
            {
                if (IsFireConditionMet())
                {
                    Log($"{gameObject.name} - AUTO TRIGGER FIRED!");
                    TryActivate();
                }
            }
            else if (Time.deltaTime > 0 && Time.frameCount % 60 == 0)
            {
                Debug.LogWarning($"[ModularEventTrigger] {gameObject.name} - Enemy State activation enabled but Monitored Enemy is NULL!");
            }
        }

        private void UpdateLookActivation()
        {
            if (!useLookActivation || isOnCooldown) return;
            if (!HasActivationsLeft) return;

            if (Time.time >= lastLookCheckTime + 0.1f) // 10 checks per second
            {
                lastLookCheckTime = Time.time;
                if (IsPlayerLookingAtTrigger())
                {
                    TryActivate();
                }
            }
        }

        private bool IsFireConditionMet()
        {
            if (monitoredEnemy == null) return false;

            if (!string.IsNullOrWhiteSpace(fireOnStateName))
            {
                bool matches = string.Equals(monitoredEnemy.CurrentStateName, fireOnStateName, StringComparison.OrdinalIgnoreCase);
                if (Time.frameCount % 120 == 0)
                    Log($"{gameObject.name} - State check: current='{monitoredEnemy.CurrentStateName}' target='{fireOnStateName}' match={matches}");
                return matches;
            }

            bool modeMatches = monitoredEnemy.CurrentMovementMode == fireOnMovementMode;
            if (Time.frameCount % 120 == 0)
                Log($"{gameObject.name} - Movement mode check: current={monitoredEnemy.CurrentMovementMode} target={fireOnMovementMode} match={modeMatches}");
            return modeMatches;
        }

        private bool IsResetConditionMet()
        {
            if (monitoredEnemy == null) return false;

            if (!string.IsNullOrWhiteSpace(resetOnStateName))
            {
                return string.Equals(monitoredEnemy.CurrentStateName, resetOnStateName, StringComparison.OrdinalIgnoreCase);
            }

            return monitoredEnemy.CurrentMovementMode == resetOnMovementMode;
        }

        private bool IsPlayerLookingAtTrigger()
        {
            if (playerCamera == null) return false;

            Vector3 origin = playerCamera.transform.position;
            Vector3 target = lookPoint.position;
            Vector3 directionToTrigger = target - origin;
            float distance = directionToTrigger.magnitude;

            if (distance <= Mathf.Epsilon || distance > lookMaxDistance) return false;
            Vector3 direction = directionToTrigger / distance;

            Vector3 viewportPos = playerCamera.WorldToViewportPoint(target);

            // z > 0 means in front of the camera.
            bool isOnScreen = viewportPos.z > 0f &&
                              viewportPos.x > 0f && viewportPos.x < 1f &&
                              viewportPos.y > 0f && viewportPos.y < 1f;

            if (isOnScreen)
            {
                // Cast a ray to see if anything solid BLOCKS the view. Trigger colliders are ignored.
                bool isBlocked = false;

                if (Physics.Raycast(origin, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.gameObject != gameObject && !hit.transform.IsChildOf(transform))
                    {
                        isBlocked = true;
                    }
                }

                if (!isBlocked)
                {
                    return true;
                }
            }

            return false;
        }

        // ---------------------------------------------------------------------
        // Activation
        // ---------------------------------------------------------------------
        /// <summary>Checks all conditions, then runs the event sequence.</summary>
        public void TryActivate()
        {
            if (!HasActivationsLeft) return;
            if (isOnCooldown) return;

            if (prerequisiteTrigger != null && !prerequisiteTrigger.HasTriggered) return;

            if (triggerChance < 100f)
            {
                if (UnityEngine.Random.Range(0f, 100f) > triggerChance)
                {
                    StartCooldown();
                    return; // Failed the chance roll
                }
            }

            ActivateSequence();
        }

        private void ActivateSequence()
        {
            hasTriggered = true;
            activationCount++;

            StartCoroutine(ExecuteSequenceRoutine());

            if (roomVariantController != null)
            {
                ExecuteRoomVariantAction();
            }

            if (!infiniteActivations && maxActivations > 0 && activationCount >= maxActivations)
            {
                // Disable the collider so it can't be tripped again. The object itself stays alive
                // because the sequence coroutine is still running on it.
                Collider col = GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }
            else if (cooldownTime > 0)
            {
                StartCooldown();
            }
        }

        private void ExecuteRoomVariantAction()
        {
            switch (roomVariantAction)
            {
                case RoomVariantAction.SetVariant:      roomVariantController.SetVariant(roomVariantIndex); break;
                case RoomVariantAction.NextVariant:     roomVariantController.NextVariant();               break;
                case RoomVariantAction.PreviousVariant: roomVariantController.PreviousVariant();           break;
                default:
                    Debug.LogWarning("[ModularEventTrigger] Invalid room variant action.");
                    break;
            }
        }

        private IEnumerator ExecuteSequenceRoutine()
        {
            Coroutine previousAction = null;

            foreach (var item in eventSequence)
            {
                if (item.preDelay > 0f) yield return new WaitForSeconds(item.preDelay);

                if (item.startAfterPreviousAction && previousAction != null)
                    yield return previousAction;

                previousAction = item.Execute();

                if (item.postDelay > 0f) yield return new WaitForSeconds(item.postDelay);
            }
        }

        private void StartCooldown()
        {
            if (cooldownTime > 0) StartCoroutine(CooldownRoutine());
        }

        private IEnumerator CooldownRoutine()
        {
            isOnCooldown = true;
            yield return new WaitForSeconds(cooldownTime);
            isOnCooldown = false;
        }

        /// <summary>Resets the trigger completely, including the one-time lock.</summary>
        public void ResetTrigger()
        {
            hasTriggered = false;
            activationCount = 0;
            isOnCooldown = false;
            StopAllCoroutines();

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
        }

        private void Log(string message)
        {
            if (showDebugLogs) Debug.Log($"[ModularEventTrigger] {message}");
        }
    }
}
