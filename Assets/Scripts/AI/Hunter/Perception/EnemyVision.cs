using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Handles visual perception. Calculates a gradual suspicion score based on
    /// distance, light level, player movement speed, and exposure duration.
    ///
    /// Blackboard keys written:
    ///   Suspicion              float  0-100
    ///   SawPlayer              bool   true when suspicion >= spottedThreshold (main vision only)
    ///   InMainVision           bool   true while player is inside the main FOV cone with LOS
    ///   InPeripheralVision     bool   true while player is inside peripheral cone with LOS
    ///   LastKnownPlayerPosition Vector3
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class EnemyVision : MonoBehaviour
    {
        [Header("Vision Settings")]
        [SerializeField, Tooltip("Main Field of View in degrees.")]
        private float fieldOfView = 90f;
        [SerializeField, Tooltip("Maximum distance the enemy can see clearly.")]
        private float detectionDistance = 30f; // increased for more robust spotting

        [SerializeField, Tooltip("Peripheral FOV in degrees. Wider than main FOV.")]
        [Range(0f, 360f)]
        private float peripheralFieldOfView = 180f;
        [SerializeField, Tooltip("Max distance for peripheral detection.")]
        private float peripheralDetectionDistance = 20f; // increased peripheral range
        [SerializeField, Tooltip("How fast suspicion builds in peripheral vision.")]
        private float peripheralSensitivityMultiplier = 3.0f; // stronger peripheral build
        [SerializeField, Tooltip("Extra suspicion rate if player is moving in peripheral zone.")]
        private float peripheralMovementBoost = 1.2f; // slight boost for moving player

        [SerializeField, Tooltip("Eye position on the enemy model.")]
        private Transform eyeTransform;
        [SerializeField, Tooltip("Layers that block line of sight.")]
        private LayerMask obstacleMask;

        [Header("Detection Rates")]
        [SerializeField] private float maxDetectionRate = 80f; // increase max detection rate to build suspicion faster
        [SerializeField] private float suspicionDecayRate = 10f;

        [Header("Thresholds")]
        [SerializeField, Tooltip("Suspicion level at which the enemy fully spots the player (main vision only).")]
        private float spottedThreshold = 80f; // lower threshold so Chase engages faster

        [Header("Chase Vision Tracking")]
        [SerializeField, Tooltip("While in Chase state, the enemy tracks the player through BOTH vision cones. " +
                                  "This is the rate at which LastKnownPlayerPosition updates per second.")]
        private float chaseTrackingRate = 0.05f; // more frequent tracking updates during chase

        [Header("Vertical Floor Check")]
        [SerializeField, Tooltip("Must match the crouchVerticalTolerance in EnemyHearing. " +
                                  "Player must be within this vertical distance for SawPlayer to be set. " +
                                  "Prevents a brief geometry gap on a different floor from triggering Chase.")]
        private float sameFloorTolerance = 2.0f;

        private EnemyController controller;
        private EnemyBlackboard blackboard;
        private Transform playerTarget;
        private Rigidbody playerRb;
        private float currentSuspicion = 0f;
        private float chaseTrackTimer = 0f;

        [Header("Gizmo Settings")]
        [SerializeField] private Color visionIdleColor = new Color(0f, 1f, 0f, 0.2f);
        [SerializeField] private Color visionCautiousColor = new Color(1f, 1f, 0f, 0.2f);
        [SerializeField] private Color visionAlertColor = new Color(1f, 0f, 0f, 0.2f);
        [SerializeField] private Color stateIdleColor = Color.green;
        [SerializeField] private Color stateCautiousColor = Color.yellow;
        [SerializeField] private Color stateAlertColor = Color.red;

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
            if (eyeTransform == null) eyeTransform = transform;
        }

        private void Start()
        {
            blackboard = controller.localBlackboard;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTarget = player.transform;
                playerRb = player.GetComponent<Rigidbody>();
            }
        }

        private void Update()
        {
            if (playerTarget == null || blackboard == null) return;

            currentSuspicion = blackboard.GetData("Suspicion", 0f);

            bool inMain = false;
            bool inPeripheral = false;
            bool hasLOS = EvaluateVisibility(out inMain, out inPeripheral);

            bool isChasing = controller.CurrentMovementMode == EnemyController.MovementMode.Chase;

            // ── Vertical floor check ──────────────────────────────────────────────
            // Even if the enemy has line-of-sight through a gap in the floor geometry,
            // SawPlayer must NOT be set when the player is on a different floor.
            // This prevents a single stray frame of cross-floor LOS from pushing
            // suspicion (already raised by hearing) over the Chase threshold.
            float yDiff = Mathf.Abs(transform.position.y - playerTarget.position.y);
            bool sameFloor = yDiff <= sameFloorTolerance;

            if (hasLOS)
            {
                // Update last-known position and timestamp so InvestigateState can detect new events
                blackboard.SetData("LastKnownPlayerPosition", playerTarget.position);
                blackboard.SetData("LastKnownPositionTimestamp", Time.time);

                blackboard.SetData("InMainVision", inMain);
                blackboard.SetData("InPeripheralVision", inPeripheral);

                // SawPlayer only triggers from main vision reaching the spotted threshold,
                // AND only when the player is on the same floor as the enemy.
                // Cross-floor geometry gaps must never set this flag.
                if (inMain && sameFloor && currentSuspicion >= spottedThreshold)
                    blackboard.SetData("SawPlayer", true);
                else if (!inMain)
                    // Clear SawPlayer if player leaves main vision (unless suspicion keeps it high)
                    blackboard.SetData("SawPlayer", false);
            }
            else
            {
                // While chasing, if player just left vision, keep tracking their last position
                // for a short window so the enemy doesn't immediately snap to Search
                if (isChasing)
                {
                    chaseTrackTimer += Time.deltaTime;
                }

                // Decay suspicion when player not visible
                currentSuspicion -= suspicionDecayRate * Time.deltaTime;
                currentSuspicion = Mathf.Max(currentSuspicion, 0f);

                blackboard.SetData("InMainVision", false);
                blackboard.SetData("InPeripheralVision", false);
                blackboard.SetData("SawPlayer", false);
            }

            // While chasing: both vision cones act as full tracking vision.
            // Update last known position continuously as long as either cone has LOS.
            if (isChasing && hasLOS)
            {
                chaseTrackTimer = 0f; // reset dropout timer while still seen
                blackboard.SetData("LastKnownPlayerPosition", playerTarget.position);
            }

            blackboard.SetData("Suspicion", currentSuspicion);
        }

        /// <summary>
        /// Evaluates whether the player is visible and builds suspicion accordingly.
        /// Returns true if any LOS exists. Outputs which cone(s) the player is in.
        /// </summary>
        private bool EvaluateVisibility(out bool inMain, out bool inPeripheral)
        {
            inMain = false;
            inPeripheral = false;

            Vector3 diff = playerTarget.position - eyeTransform.position;
            float distance = diff.magnitude;
            float angle = Vector3.Angle(eyeTransform.forward, diff.normalized);

            bool withinMain = distance <= detectionDistance && angle <= fieldOfView * 0.5f;
            bool withinPeripheral = distance <= peripheralDetectionDistance && angle <= peripheralFieldOfView * 0.5f;

            if (!withinMain && !withinPeripheral) return false;

            // Line of sight check
            float rayDist = withinMain ? detectionDistance : peripheralDetectionDistance;
            if (Physics.Raycast(eyeTransform.position, diff.normalized, out RaycastHit hit, rayDist, obstacleMask))
            {
                if (hit.transform != playerTarget && !hit.transform.IsChildOf(playerTarget))
                    return false;
            }

            // We have LOS — set which cone(s) apply
            inMain = withinMain;
            inPeripheral = withinPeripheral && !withinMain; // peripheral is exclusive of main

            // Distance and movement factors
            float maxDist = withinMain ? detectionDistance : peripheralDetectionDistance;
            float distanceFactor = 1f - (distance / maxDist);
            float movementFactor = 0.2f;

            if (playerRb != null)
                movementFactor = Mathf.Clamp(playerRb.linearVelocity.magnitude / 5f, 0.2f, 1.0f);

            float lightFactor = 1.0f;
            float visibilityScore = (distanceFactor + movementFactor + lightFactor) / 3f;

            if (inMain)
            {
                currentSuspicion += maxDetectionRate * visibilityScore * Time.deltaTime;
                currentSuspicion = Mathf.Clamp(currentSuspicion, 0f, 100f);
            }
            else if (inPeripheral)
            {
                if (playerRb != null && playerRb.linearVelocity.magnitude > 0.1f)
                    visibilityScore += peripheralMovementBoost;

                currentSuspicion += (maxDetectionRate * peripheralSensitivityMultiplier) * visibilityScore * Time.deltaTime;

                // Peripheral caps at 89 — triggers alert threshold but never full spot
                currentSuspicion = Mathf.Clamp(currentSuspicion, 0f, 89f);
            }

            return true;
        }

        private void OnDrawGizmos()
        {
            if (eyeTransform == null) return;

#if UNITY_EDITOR
            Color coneColor = visionIdleColor;
            Color stateColor = stateIdleColor;

            if (Application.isPlaying && blackboard != null)
            {
                bool sawPlayer = blackboard.GetData<bool>("SawPlayer", false);
                bool heardNoise = blackboard.GetData<bool>("HeardNoise", false);
                float suspicion = blackboard.GetData<float>("Suspicion", 0f);

                if (sawPlayer)
                {
                    coneColor = visionAlertColor;
                    stateColor = stateAlertColor;
                }
                else if (heardNoise || suspicion > 50f)
                {
                    coneColor = visionCautiousColor;
                    stateColor = stateCautiousColor;
                }
            }

            UnityEditor.Handles.color = coneColor;
            Vector3 leftRay = Quaternion.Euler(0, -fieldOfView * 0.5f, 0) * eyeTransform.forward;
            UnityEditor.Handles.DrawSolidArc(eyeTransform.position, Vector3.up, leftRay, fieldOfView, detectionDistance);

            Color peripheralColor = new Color(visionCautiousColor.r, visionCautiousColor.g, visionCautiousColor.b, 0.1f);
            UnityEditor.Handles.color = peripheralColor;
            Vector3 leftPeripheralRay = Quaternion.Euler(0, -peripheralFieldOfView * 0.5f, 0) * eyeTransform.forward;
            UnityEditor.Handles.DrawSolidArc(eyeTransform.position, Vector3.up, leftPeripheralRay, peripheralFieldOfView, peripheralDetectionDistance);

            if (Application.isPlaying && blackboard != null)
            {
                Gizmos.color = stateColor;
                Gizmos.DrawSphere(transform.position + Vector3.up * 2.5f, 0.3f);
            }
#endif
        }
    }
}