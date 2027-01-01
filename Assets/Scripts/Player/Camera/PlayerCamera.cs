using System;
using UnityEngine;
using MyGame.UI;
using MyGame.Core;

namespace MyGame.Player
{
    public class PlayerCamera : MonoBehaviour
    {
        [Header("Look Settings")]
        [SerializeField] private float minVerticalAngle = -80f;
        [SerializeField] private float maxVerticalAngle = 80f;

        [Header("Tweak & Test")]
        [SerializeField] private float sensitivityX = 0.5f;
        [SerializeField] private float sensitivityY = 0.5f;
        [SerializeField] private float fieldOfView = 60f;

        [Header("Damping & Weight")]
        [Tooltip("Enable for a weighty, horror-style camera feel.")]
        [SerializeField] private bool enableDamping = true;
        [Tooltip("Higher values mean more sluggish/weighty movement.")]
        [SerializeField] private float dampingTime = 0.05f;

        [Header("Head Bobbing")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float bobSmoothing = 10f; // New smoothing var
        [SerializeField] private float walkBobSpeed = 10f;
        [SerializeField] private float walkBobAmount = 0.05f;
        [SerializeField] private float sprintBobSpeed = 15f;
        [SerializeField] private float sprintBobAmount = 0.1f;
        [SerializeField] private float crouchBobSpeed = 6f;
        [SerializeField] private float crouchBobAmount = 0.025f;

        [Header("Stair Head Bobbing")]
        [Tooltip("Stair bobbing is separate and much slower/calmer than standard floor walking.")]
        [SerializeField] private float stairWalkBobSpeed = 2f;
        [SerializeField] private float stairWalkBobAmount = 0.04f;
        [SerializeField] private float stairSprintBobSpeed = 3f;
        [SerializeField] private float stairSprintBobAmount = 0.08f;
        [SerializeField] private float stairCrouchBobSpeed = 1.5f;
        [SerializeField] private float stairCrouchBobAmount = 0.02f;
        [Tooltip("Lower values create much heavier damping/smoothing on stairs to eat rigid stair jumps.")]
        [SerializeField] private float stairDamping = 3f;

        [Header("Water Head Bobbing")]
        [Tooltip("Full bob cycles per second while in water. This is applied directly with no smoothing/lerp interference — 0.2 means one full up-down cycle every 5 seconds.")]
        [SerializeField] private float waterBobSpeed = 0.3f;
        [Tooltip("Vertical bob magnitude (world units) while in water. Applied directly, not blended.")]
        [SerializeField] private float waterBobAmount = 0.15f;

        [Header("Head Wobble (Idle & Movement)")]
        [SerializeField] private bool enableWobble = true;
        [Tooltip("Wobble intensity when standing still (0 to disable idle wobble).")]
        [SerializeField] private float idleWobbleIntensity = 0.03f;
        [Tooltip("Speed of wobble when idle (Hz / full cycles per second).")]
        [SerializeField] private float idleWobbleSpeed = 0.4f;
        [Tooltip("How much vertical movement mixes into the idle wobble, relative to the horizontal intensity. 0 = flat side-to-side only, 1 = equal vertical and horizontal.")]
        [SerializeField] private float idleWobbleVerticalRatio = 0.5f;
        [Tooltip("Frequency multiplier for the vertical component vs. the horizontal one. A value other than 1 makes the horizontal+vertical motion trace a looping/angular drift instead of a straight diagonal line.")]
        [SerializeField] private float idleWobbleVerticalSpeedMultiplier = 1.3f;

        [Header("Walk Wobble")]
        [Tooltip("Horizontal wobble intensity while walking (applied to X/Z).")]
        [SerializeField] private float walkWobbleIntensity = 0.06f;
        [Tooltip("Primary wobble frequency while walking.")]
        [SerializeField] private float walkWobbleSpeed = 1.2f;
        [Tooltip("Secondary wobble frequency (creates more organic movement).")]
        [SerializeField] private float walkWobbleSpeed2 = 2.3f;
        [Tooltip("Subtle tilt rotation (roll) intensity while walking.")]
        [SerializeField] private float walkWobbleRoll = 0.2f;

        [Header("Sprint Wobble")]
        [Tooltip("Horizontal wobble intensity while sprinting (more pronounced).")]
        [SerializeField] private float sprintWobbleIntensity = 0.12f;
        [Tooltip("Primary wobble frequency while sprinting (faster).")]
        [SerializeField] private float sprintWobbleSpeed = 2.0f;
        [Tooltip("Secondary wobble frequency while sprinting.")]
        [SerializeField] private float sprintWobbleSpeed2 = 3.8f;
        [Tooltip("Tilt rotation (roll) intensity while sprinting.")]
        [SerializeField] private float sprintWobbleRoll = 0.4f;

        [Header("Crouch Wobble")]
        [Tooltip("Horizontal wobble intensity while crouching (minimal).")]
        [SerializeField] private float crouchWobbleIntensity = 0.02f;
        [Tooltip("Primary wobble frequency while crouching.")]
        [SerializeField] private float crouchWobbleSpeed = 0.7f;
        [Tooltip("Secondary wobble frequency while crouching.")]
        [SerializeField] private float crouchWobbleSpeed2 = 1.2f;
        [Tooltip("Tilt rotation (roll) intensity while crouching.")]
        [SerializeField] private float crouchWobbleRoll = 0.05f;

        [Header("Stair Wobble")]
        [Tooltip("Horizontal wobble intensity while on stairs.")]
        [SerializeField] private float stairWobbleIntensity = 0.1f;
        [Tooltip("Wobble speed modifier on stairs (typically slower).")]
        [SerializeField] private float stairWobbleSpeedMultiplier = 0.6f;
        [Tooltip("Stair wobble roll intensity (subtle).")]
        [SerializeField] private float stairWobbleRoll = 0.3f;

        [Header("Vertical Anti-Jitter Pivot")]
        [Tooltip("Independent vertical smoothing ensures stair snaps arent injected into the camera.")]
        [SerializeField] private float defaultVerticalDamping = 0.04f;
        [SerializeField] private float stairVerticalSmoothing = 0.2f;

        [Header("Collision Protection")]
        [Tooltip("Enable to prevent the camera from clipping through walls.")]
        [SerializeField] private bool enableCollisionProtection = true;
        [Tooltip("How far the camera should push back when hitting a wall.")]
        [SerializeField] private float collisionPushback = 0.3f;
        [Tooltip("Layers the camera should consider solid walls to back away from.")]
        [SerializeField] private LayerMask collisionLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private float cameraNearClipPlaneOffset = 0.05f;

        [Header("References")]
        [Tooltip("The player's main body to rotate horizontally.")]
        [SerializeField] private Transform playerBody;
        [Tooltip("The transform the Cinemachine camera is following, usually at eye level.")]
        [SerializeField] private Transform cameraTarget;

        private float xRotation = 0f;
        private Vector2 currentLooking;
        private Vector2 lookingVelocity;

        private float _timer = 0f;
        private float _waterTimer = 0f;
        private float _wobbleTimer1 = 0f;  // Primary wobble frequency
        private float _wobbleTimer2 = 0f;  // Secondary wobble frequency for organic variation
        private float _defaultYPos = 0f;

        private bool isOnStairs = false;
        private bool isInWater = false;

        // Smoothed Vertical State Tracker
        private float smoothedWorldY;
        private float verticalVelocity;
        private float currentBobYOffset = 0f;

        // Footstep tick detection (camera trough)
        public event Action OnFootstep;
        private float prevTargetBobY = 0f;
        private float prevBobDerivative = 0f;

        // Wobble Offsets (position-based)
        private float currentBobXOffset = 0f;  // Lateral sway
        private float currentBobZOffset = 0f;  // Forward/back subtle sway
        private float targetBobXOffset = 0f;
        private float targetBobZOffset = 0f;

        // Wobble Rotation (for head tilt)
        private float currentBobRoll = 0f;     // Roll rotation (tilt)
        private float targetBobRoll = 0f;
        private float wobbleXVelocity = 0f;    // Smoothing velocity for X
        private float wobbleZVelocity = 0f;    // Smoothing velocity for Z
        private float wobbleRollVelocity = 0f; // Smoothing velocity for roll
        private float idleWobbleYVelocity = 0f; // Smoothing velocity for idle vertical wobble

        // Attempt to track camera for FOV changes if not using Cinemachine directly
        private Camera mainCamera;

        // Frames to ignore look input after resuming, so the cursor re-lock cannot cause a camera jump.
        private int ignoreLookUntilFrame;

        private void OnEnable()
        {
            GameState.PauseChanged += OnPauseChanged;
        }

        private void OnDisable()
        {
            GameState.PauseChanged -= OnPauseChanged;
        }

        private void OnPauseChanged(bool paused)
        {
            if (!paused) ignoreLookUntilFrame = Time.frameCount + 2;
        }

        private void Start()
        {
            // Cursor lock/visibility is owned by the UI system (UIManager.ApplyCursor). Do not set it here.

            // Auto-assign references if not set
            if (playerBody == null) playerBody = transform;
            if (cameraTarget == null)
            {
                // Create a default camera target if none exists
                var target = new GameObject("CameraTarget");
                target.transform.SetParent(transform);
                target.transform.localPosition = new Vector3(0, 1.6f, 0); // approx eye level
                cameraTarget = target.transform;
                Debug.LogWarning("CameraTarget was not assigned. Created a default one at eye level.");
            }

            _defaultYPos = cameraTarget.localPosition.y;
            mainCamera = Camera.main;

            if (playerBody != null)
            {
                smoothedWorldY = playerBody.position.y + _defaultYPos;
            }
        }

        private void LateUpdate()
        {
            if (mainCamera != null && playerBody != null && cameraTarget != null)
            {
                float appliedFov = SettingsManager.Instance != null ? SettingsManager.Instance.FieldOfView : fieldOfView;
                if (mainCamera.fieldOfView != appliedFov)
                {
                    mainCamera.fieldOfView = appliedFov;
                }

                // 1. Separate Horizontal and Vertical smoothing (Virtual Pivot)
                float targetWorldY = playerBody.position.y + _defaultYPos;

                // Use SmoothDamp to prevent vertical stair snaps from infecting camera height
                float dampTime = isOnStairs ? stairVerticalSmoothing : defaultVerticalDamping;
                smoothedWorldY = Mathf.SmoothDamp(smoothedWorldY, targetWorldY, ref verticalVelocity, dampTime);

                // 2. Base Responsive Pivot (Responsive X/Z, smoothed Y, plus active bob and wobble)
                // Apply bobbing and wobbling in the player's local coordinate system, not world space
                // This ensures wobble direction follows player rotation

                // Local offset to apply relative to player's facing direction
                Vector3 localWobbleOffset = Vector3.zero;
                localWobbleOffset += Vector3.right * currentBobXOffset;    // Left-right wobble in local X (follows player direction)
                localWobbleOffset += Vector3.up * currentBobYOffset;       // Vertical wobble in local Y (breathing)
                localWobbleOffset += Vector3.forward * currentBobZOffset;  // Forward-back wobble in local Z

                // Convert local wobble to world space using player rotation, then apply to world position
                Vector3 worldWobbleOffset = playerBody.TransformDirection(localWobbleOffset);

                // NOTE: smoothedWorldY is already an ABSOLUTE world Y coordinate
                // (playerBody.position.y + _defaultYPos, smoothed). It must REPLACE
                // the player's Y here, not be added on top of the full playerBody.position
                // vector (which still contains playerBody.position.y itself) — otherwise
                // the player's height gets counted twice and grows/shrinks in lockstep
                // with playerBody.position.y (e.g. blows up on stairs).
                Vector3 bobPivotPos = new Vector3(playerBody.position.x, smoothedWorldY, playerBody.position.z) + worldWobbleOffset;

                // Force the CameraTarget object precisely to this world location
                cameraTarget.position = bobPivotPos;

                // Apply wobble rotation (roll for head tilt) to the camera target
                Quaternion wobbleRotation = Quaternion.Euler(0f, 0f, currentBobRoll);
                cameraTarget.localRotation = Quaternion.Euler(xRotation, 0f, 0f) * wobbleRotation;

                // 3. Render Camera Application & Collision
                if (enableCollisionProtection)
                {
                    HandleCameraCollision(bobPivotPos);
                }
                else
                {
                    // Smooth final integration lock
                    mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, bobPivotPos, Time.deltaTime * 25f);
                    mainCamera.transform.rotation = cameraTarget.rotation;
                }
            }
        }


        private void HandleCameraCollision(Vector3 desiredCameraPos)
        {
            // 1. Ensure the camera's near clip plane is extremely small.
            if (mainCamera.nearClipPlane > 0.01f)
            {
                mainCamera.nearClipPlane = 0.01f;
            }

            // 2. Clamp wobble offset so the head doesn't clip outside the CharacterController.
            // CRITICAL FIX FOR STAIRS: We MUST use the already-smoothed camera "Y" as the baseline for our raycast center.
            // If we use the raw playerBody.position.y, the raycast origin rigidly snaps up and down every single stair step.
            // This causes the raycast to angle sharply up/down and hit the stair steps themselves, overriding our smooth vertical dampening!
            float chestLevelY = desiredCameraPos.y - (_defaultYPos * 0.2f);
            Vector3 smoothPlayerCenter = new Vector3(playerBody.position.x, chestLevelY, playerBody.position.z);

            Vector3 directionToCamera = desiredCameraPos - smoothPlayerCenter;
            float distanceToCamera = directionToCamera.magnitude;

            // We use your 'cameraNearClipPlaneOffset' as the sweep radius.
            if (distanceToCamera > 0.001f && Physics.SphereCast(smoothPlayerCenter, cameraNearClipPlaneOffset, directionToCamera.normalized, out RaycastHit hit, distanceToCamera, collisionLayers, QueryTriggerInteraction.Ignore))
            {
                float adjustedDistance = Mathf.Max(0f, hit.distance - 0.01f);
                desiredCameraPos = smoothPlayerCenter + directionToCamera.normalized * adjustedDistance;
            }

            // Apply position to actual camera
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, desiredCameraPos, Time.deltaTime * 25f);

            // Ensure rotation matches the camera target exactly
            mainCamera.transform.rotation = cameraTarget.rotation;
        }

        public void HandleLook(Vector2 lookInput)
        {
            if (playerBody == null || cameraTarget == null) return;

            if (GameState.IsPaused || Time.frameCount < ignoreLookUntilFrame)
            {
                return;
            }

            // Check if camera input is locked (dialogue or other system)
            if (cameraInputLocked)
            {
                return;
            }

            // Settings screen slider is a multiplier on the serialized sensitivity (1 = unchanged).
            float sensSetting = UISettings.GetFloat("mouse_sensitivity");
            if (sensSetting <= 0f) sensSetting = 1f;
            float appliedSensitivity = sensitivityX * sensSetting;
            bool invertY = UISettings.GetBool("invert_y");
            Vector2 targetLook = new Vector2(lookInput.x * appliedSensitivity, lookInput.y * appliedSensitivity * (invertY ? -1f : 1f));

            if (enableDamping)
            {
                currentLooking = Vector2.SmoothDamp(currentLooking, targetLook, ref lookingVelocity, dampingTime);
            }
            else
            {
                currentLooking = targetLook;
            }

            // Apply camera input restrictions if active
            if (cameraInputRestricted)
            {
                // Limit horizontal rotation
                float maxHorizontalRotation = restrictedHorizontalRange / 2f;
                float currentYRotation = playerBody.localEulerAngles.y;
                float deltaRotation = currentLooking.x;
                float newYRotation = Mathf.Clamp(currentYRotation + deltaRotation, -maxHorizontalRotation, maxHorizontalRotation);
                playerBody.localEulerAngles = new Vector3(0f, newYRotation, 0f);

                // Limit vertical rotation
                float maxVerticalRotation = restrictedVerticalRange / 2f;
                xRotation -= currentLooking.y;
                xRotation = Mathf.Clamp(xRotation, -maxVerticalRotation, maxVerticalRotation);
            }
            else
            {
                xRotation -= currentLooking.y;
                xRotation = Mathf.Clamp(xRotation, minVerticalAngle, maxVerticalAngle);

                playerBody.Rotate(Vector3.up * currentLooking.x);
            }

            cameraTarget.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }

        public void HandleHeadBob(Vector2 movementInput, bool isSprinting, bool isCrouching)
        {
            if (!enableHeadBob || cameraTarget == null)
            {
                currentBobYOffset = Mathf.Lerp(currentBobYOffset, 0f, Time.deltaTime * bobSmoothing);
                currentBobXOffset = Mathf.Lerp(currentBobXOffset, 0f, Time.deltaTime * bobSmoothing);
                currentBobZOffset = Mathf.Lerp(currentBobZOffset, 0f, Time.deltaTime * bobSmoothing);
                currentBobRoll = Mathf.Lerp(currentBobRoll, 0f, Time.deltaTime * bobSmoothing);
                return;
            }

            if (GameState.IsPaused)
            {
                return;
            }

            bool isMoving = Mathf.Abs(movementInput.x) > 0.1f || Mathf.Abs(movementInput.y) > 0.1f;

            // ── WATER: handled FIRST and SEPARATELY. Hard-set, no Lerp, no damping,
            // no shared timer. Nothing below this block can touch currentBobYOffset
            // while isInWater is true, so there is no possible dilution from any
            // other state's leftover values.
            if (isInWater)
            {
                if (isMoving)
                {
                    _waterTimer += Time.deltaTime * waterBobSpeed * (Mathf.PI * 2f); // waterBobSpeed = full cycles/sec
                    float targetWaterY = Mathf.Sin(_waterTimer) * waterBobAmount;
                    // Detect trough (derivative sign change negative->positive)
                    float derivWater = targetWaterY - prevTargetBobY;
                    if (prevBobDerivative < 0f && derivWater >= 0f)
                    {
                        OnFootstep?.Invoke();
                    }
                    prevBobDerivative = derivWater;
                    prevTargetBobY = targetWaterY;
                    currentBobYOffset = targetWaterY;
                }
                else
                {
                    _waterTimer = 0f;
                    currentBobYOffset = 0f;
                    prevTargetBobY = 0f;
                    prevBobDerivative = 0f;
                }
                // Water doesn't have wobble, keep other offsets zeroed
                currentBobXOffset = Mathf.Lerp(currentBobXOffset, 0f, Time.deltaTime * bobSmoothing);
                currentBobZOffset = Mathf.Lerp(currentBobZOffset, 0f, Time.deltaTime * bobSmoothing);
                currentBobRoll = Mathf.Lerp(currentBobRoll, 0f, Time.deltaTime * bobSmoothing);
                return; // hard stop — nothing else executes this call
            }

            _waterTimer = 0f; // always reset water phase when not in water

            if (isMoving)
            {
                // Movement-based head bob and wobble
                float bobSpeed;
                float bobAmount;
                float wobbleIntensity;
                float wobbleSpeed1;
                float wobbleSpeed2;
                float wobbleRoll;
                float timeMultiplier;
                float smoothFactor;

                if (isOnStairs)
                {
                    bobSpeed = isCrouching ? stairCrouchBobSpeed : (isSprinting ? stairSprintBobSpeed : stairWalkBobSpeed);
                    bobAmount = isCrouching ? stairCrouchBobAmount : (isSprinting ? stairSprintBobAmount : stairWalkBobAmount);
                    wobbleIntensity = stairWobbleIntensity;
                    wobbleSpeed1 = (isCrouching ? crouchWobbleSpeed : (isSprinting ? sprintWobbleSpeed : walkWobbleSpeed)) * stairWobbleSpeedMultiplier;
                    wobbleSpeed2 = (isCrouching ? crouchWobbleSpeed2 : (isSprinting ? sprintWobbleSpeed2 : walkWobbleSpeed2)) * stairWobbleSpeedMultiplier;
                    wobbleRoll = stairWobbleRoll;
                    timeMultiplier = 0.5f;
                    smoothFactor = stairDamping;
                }
                else
                {
                    bobSpeed = isCrouching ? crouchBobSpeed : (isSprinting ? sprintBobSpeed : walkBobSpeed);
                    bobAmount = isCrouching ? crouchBobAmount : (isSprinting ? sprintBobAmount : walkBobAmount);
                    wobbleIntensity = isCrouching ? crouchWobbleIntensity : (isSprinting ? sprintWobbleIntensity : walkWobbleIntensity);
                    wobbleSpeed1 = isCrouching ? crouchWobbleSpeed : (isSprinting ? sprintWobbleSpeed : walkWobbleSpeed);
                    wobbleSpeed2 = isCrouching ? crouchWobbleSpeed2 : (isSprinting ? sprintWobbleSpeed2 : walkWobbleSpeed2);
                    wobbleRoll = isCrouching ? crouchWobbleRoll : (isSprinting ? sprintWobbleRoll : walkWobbleRoll);
                    timeMultiplier = 1f;
                    smoothFactor = bobSmoothing;
                }

                // Vertical head bob (original system)
                _timer += Time.deltaTime * (bobSpeed * timeMultiplier);
                float targetBobY = Mathf.Sin(_timer) * bobAmount;
                // Detect trough (derivative sign change negative->positive)
                float deriv = targetBobY - prevTargetBobY;
                if (prevBobDerivative < 0f && deriv >= 0f)
                {
                    OnFootstep?.Invoke();
                }
                prevBobDerivative = deriv;
                prevTargetBobY = targetBobY;
                currentBobYOffset = Mathf.Lerp(currentBobYOffset, targetBobY, Time.deltaTime * smoothFactor);

                // Wobble timers always increment during movement
                _wobbleTimer1 += Time.deltaTime * (wobbleSpeed1 * (Mathf.PI * 2f));

                // Simplified wobble: mainly left-right sway with single sine wave
                float wobbleX = Mathf.Sin(_wobbleTimer1) * wobbleIntensity;

                targetBobXOffset = wobbleX;
                targetBobZOffset = 0f; // Minimal forward-back movement for Outlast style

                // Minimal wobble roll (very subtle head tilt)
                targetBobRoll = Mathf.Sin(_wobbleTimer1 * 0.5f) * wobbleRoll * 0.3f;

                // Smooth the wobble offsets
                currentBobXOffset = Mathf.SmoothDamp(currentBobXOffset, targetBobXOffset, ref wobbleXVelocity, 0.1f, Mathf.Infinity, Time.deltaTime);
                currentBobZOffset = Mathf.SmoothDamp(currentBobZOffset, targetBobZOffset, ref wobbleZVelocity, 0.1f, Mathf.Infinity, Time.deltaTime);
                currentBobRoll = Mathf.SmoothDamp(currentBobRoll, targetBobRoll, ref wobbleRollVelocity, 0.1f, Mathf.Infinity, Time.deltaTime);
            }
            else
            {
                // Not moving - apply idle wobble
                if (enableWobble && idleWobbleIntensity > 0f)
                {
                    _wobbleTimer1 += Time.deltaTime * (idleWobbleSpeed * (Mathf.PI * 2f));

                    // Horizontal sway
                    float idleWobbleX = Mathf.Sin(_wobbleTimer1) * idleWobbleIntensity;

                    // Vertical component uses a different frequency AND a phase offset from the
                    // horizontal one. If X and Y shared the same frequency/phase the head would
                    // just move along a straight diagonal line — offsetting them traces a looping,
                    // angular (Lissajous-style) path instead, which reads as a much more natural,
                    // less mechanical idle sway.
                    float idleWobbleY = Mathf.Sin(_wobbleTimer1 * idleWobbleVerticalSpeedMultiplier + 1.2f)
                                         * idleWobbleIntensity * idleWobbleVerticalRatio;

                    targetBobXOffset = idleWobbleX;
                    targetBobZOffset = 0f; // Minimal depth movement
                    targetBobRoll = Mathf.Sin(_wobbleTimer1 * 0.5f) * 0.1f; // Very subtle roll when idle

                    currentBobXOffset = Mathf.SmoothDamp(currentBobXOffset, targetBobXOffset, ref wobbleXVelocity, 0.15f, Mathf.Infinity, Time.deltaTime);
                    currentBobZOffset = Mathf.SmoothDamp(currentBobZOffset, targetBobZOffset, ref wobbleZVelocity, 0.15f, Mathf.Infinity, Time.deltaTime);
                    currentBobYOffset = Mathf.SmoothDamp(currentBobYOffset, idleWobbleY, ref idleWobbleYVelocity, 0.15f, Mathf.Infinity, Time.deltaTime);
                    currentBobRoll = Mathf.SmoothDamp(currentBobRoll, targetBobRoll, ref wobbleRollVelocity, 0.2f, Mathf.Infinity, Time.deltaTime);
                }
                else
                {
                    _timer = 0f;
                    currentBobYOffset = Mathf.Lerp(currentBobYOffset, 0f, Time.deltaTime * bobSmoothing);
                    currentBobXOffset = Mathf.Lerp(currentBobXOffset, 0f, Time.deltaTime * bobSmoothing);
                    currentBobZOffset = Mathf.Lerp(currentBobZOffset, 0f, Time.deltaTime * bobSmoothing);
                    currentBobRoll = Mathf.Lerp(currentBobRoll, 0f, Time.deltaTime * bobSmoothing);
                    prevTargetBobY = 0f;
                    prevBobDerivative = 0f;
                }
            }
        }

        public void SetOnStairs(bool onStairs)
        {
            isOnStairs = onStairs;
        }

        public void SetInWater(bool inWater)
        {
            isInWater = inWater;
        }

        /// <summary>
        /// Dialogue system support: Get the camera target transform (eye level).
        /// </summary>
        public Transform GetCameraTarget()
        {
            return cameraTarget;
        }

        /// <summary>
        /// Dialogue system support: Get current camera rotation as Euler angles.
        /// </summary>
        public Vector3 GetCameraRotation()
        {
            return new Vector3(xRotation, playerBody.localEulerAngles.y, 0f);
        }

        /// <summary>
        /// Dialogue system support: Set camera rotation directly.
        /// </summary>
        public void SetCameraRotation(Vector3 eulerAngles)
        {
            xRotation = eulerAngles.x;
            if (playerBody != null)
            {
                playerBody.localEulerAngles = new Vector3(0f, eulerAngles.y, 0f);
            }
        }

        /// <summary>
        /// Clears cached look input so pausing/resuming does not carry over stale mouse delta.
        /// </summary>
        public void ResetLookState()
        {
            currentLooking = Vector2.zero;
            lookingVelocity = Vector2.zero;
        }

        /// <summary>
        /// Dialogue system support: Get current look angles.
        /// </summary>
        public Vector2 GetLookAngles()
        {
            return new Vector2(xRotation, playerBody != null ? playerBody.localEulerAngles.y : 0f);
        }

        /// <summary>
        /// Dialogue system support: Lock camera input completely.
        /// </summary>
        private bool cameraInputLocked = false;
        public void LockCameraInput(bool locked)
        {
            cameraInputLocked = locked;
        }

        /// <summary>
        /// Dialogue system support: Restrict camera input to limited look ranges.
        /// </summary>
        private bool cameraInputRestricted = false;
        private float restrictedHorizontalRange = 0f;
        private float restrictedVerticalRange = 0f;
        public void RestrictCameraInput(bool restricted, float horizontalRange, float verticalRange)
        {
            cameraInputRestricted = restricted;
            restrictedHorizontalRange = horizontalRange;
            restrictedVerticalRange = verticalRange;
        }

        /// <summary>
        /// Internal: Check if camera input is currently restricted.
        /// Called from HandleLook to apply restrictions.
        /// </summary>
        public bool IsCameraInputLocked()
        {
            return cameraInputLocked;
        }

        public bool IsCameraInputRestricted()
        {
            return cameraInputRestricted;
        }
    }
}
