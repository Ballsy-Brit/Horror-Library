using MyGame.CameraCinemachine;
using MyGame.UI;
using UnityEngine;

namespace MyGame.Player
{
    /// <summary>
    /// First-person look. Effects come from the CameraProfile. With no profile, the values on this
    /// component are used, so existing setups behave as before.
    /// </summary>
    public class PlayerCamera : MonoBehaviour
    {
        [Header("Profile")]
        [SerializeField] private CameraProfile profile;
        [Tooltip("What receives the final view. Empty = Main Camera. For Cinemachine, a CinemachinePlayerCamera.")]
        [SerializeField] private Transform cameraOutput;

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

        private CameraProfile settings;
        private CameraEffectState[] states = new CameraEffectState[0];
        private CameraEffect[] sources = new CameraEffect[0];
        private Camera mainCamera;
        private CinemachinePlayerCamera cinemachine;
        private PlayerLocomotion locomotion;

        private float xRotation, eyeHeight, smoothedWorldY, verticalVelocity;
        private Vector2 currentLooking, lookingVelocity;
        private CameraPose pose;
        private Vector2 moveInput;
        private bool sprinting, crouching, focusing;
        private float shakeStrength, shakeFade;
        private int ignoreLookUntilFrame;

        private bool cameraInputLocked, cameraInputRestricted;
        private float restrictedHorizontalRange, restrictedVerticalRange, restrictedCentreYaw;

        public CameraProfile Profile => settings;

        private void OnEnable() => GameState.PauseChanged += OnPauseChanged;
        private void OnDisable() => GameState.PauseChanged -= OnPauseChanged;

        private void OnPauseChanged(bool paused)
        {
            if (!paused) ignoreLookUntilFrame = Time.frameCount + 2;
        }

        private void Start()
        {
            if (playerBody == null) playerBody = transform;
            if (cameraTarget == null)
            {
                var target = new GameObject("CameraTarget");
                target.transform.SetParent(transform);
                target.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                cameraTarget = target.transform;
                Debug.LogWarning("CameraTarget was not assigned. Created a default one at eye level.");
            }
            eyeHeight = cameraTarget.localPosition.y;
            smoothedWorldY = playerBody.position.y + eyeHeight;
            mainCamera = Camera.main;
            locomotion = GetComponent<PlayerLocomotion>();
            if (cameraOutput == null && mainCamera != null) cameraOutput = mainCamera.transform;
            if (cameraOutput != null) cameraOutput.TryGetComponent(out cinemachine);
            SetProfile(profile);
        }

        /// <summary>Swaps the profile while playing, for example for a hiding spot or a drugged state.</summary>
        public void SetProfile(CameraProfile next)
        {
            profile = next;
            settings = next != null ? next : FromCurrentValues();
            sources = settings.effects.FindAll(e => e != null).ToArray();
            states = new CameraEffectState[sources.Length];
            for (int i = 0; i < sources.Length; i++) states[i] = sources[i].CreateState();
        }

        /// <summary>A profile and effects matching this component's inspector values.</summary>
        public CameraProfile FromCurrentValues()
        {
            var result = PlayerServices.FromComponent<CameraProfile>(this);
            var bob = PlayerServices.FromComponent<HeadBobEffect>(this);
            bob.active = enableHeadBob;
            var sway = PlayerServices.FromComponent<SwayEffect>(this);
            sway.active = enableHeadBob;
            if (!enableWobble) sway.idleWobbleIntensity = 0f;
            result.effects.Clear();
            result.effects.Add(bob);
            result.effects.Add(sway);
            result.effects.Add(ScriptableObject.CreateInstance<ShakeEffect>());
            result.effects.Add(ScriptableObject.CreateInstance<FovEffect>());
            result.effects.Add(ScriptableObject.CreateInstance<FocusEffect>());
            return result;
        }

        /// <summary>Shakes the view, fading out. Strength 0-1. Call it from triggers.</summary>
        public void Shake(float strength)
        {
            shakeStrength = Mathf.Clamp01(strength);
            shakeFade = shakeStrength / 0.6f;
        }

        public void SetFocusing(bool value) => focusing = value;

        /// <summary>Called by PlayerController so effects know what the player is doing.</summary>
        public void SetMovement(Vector2 input, bool isSprinting, bool isCrouching)
        {
            moveInput = input;
            sprinting = isSprinting;
            crouching = isCrouching;
        }

        private void LateUpdate()
        {
            if (mainCamera == null || playerBody == null || cameraTarget == null || cameraOutput == null) return;

            bool onStairs = locomotion != null && locomotion.IsOnStairs;
            if (!GameState.IsPaused)
            {
                var context = new CameraContext
                {
                    deltaTime = Time.deltaTime,
                    moving = Mathf.Abs(moveInput.x) > 0.1f || Mathf.Abs(moveInput.y) > 0.1f,
                    sprinting = sprinting,
                    crouching = crouching,
                    focusing = focusing,
                    onStairs = onStairs,
                    inWater = locomotion != null && locomotion.IsInWater,
                    stepPhase = locomotion != null ? locomotion.StepPhase : 0f,
                    waterPhase = locomotion != null ? locomotion.WaterPhase : 0f,
                    shake = shakeStrength
                };
                pose = default;
                for (int i = 0; i < states.Length; i++)
                    if (sources[i].active) states[i].Apply(context, ref pose);
                shakeStrength = Mathf.MoveTowards(shakeStrength, 0f, shakeFade * Time.deltaTime);
            }

            float? chosen = PlayerServices.FieldOfView?.Invoke();
            float fov = (chosen ?? settings.fieldOfView) + pose.fieldOfView;

            float damping = onStairs ? settings.stairVerticalSmoothing : settings.defaultVerticalDamping;
            smoothedWorldY = Mathf.SmoothDamp(smoothedWorldY, playerBody.position.y + eyeHeight, ref verticalVelocity, damping);
            Vector3 position = new Vector3(playerBody.position.x, smoothedWorldY, playerBody.position.z)
                + playerBody.TransformDirection(pose.offset);
            cameraTarget.position = position;
            cameraTarget.localRotation = Quaternion.Euler(xRotation + pose.angles.x, pose.angles.y, 0f)
                * Quaternion.Euler(0f, 0f, pose.angles.z);

            if (settings.enableCollisionProtection) position = KeepOutOfWalls(position);

            cameraOutput.position = Vector3.Lerp(cameraOutput.position, position, Time.deltaTime * 25f);
            cameraOutput.rotation = cameraTarget.rotation;

            if (cinemachine != null) cinemachine.FieldOfView = fov;
            else
            {
                mainCamera.fieldOfView = fov;
                if (settings.enableCollisionProtection && mainCamera.nearClipPlane > 0.01f) mainCamera.nearClipPlane = 0.01f;
            }
        }

        private Vector3 KeepOutOfWalls(Vector3 desired)
        {
            Vector3 chest = new Vector3(playerBody.position.x, desired.y - eyeHeight * 0.2f, playerBody.position.z);
            Vector3 direction = desired - chest;
            float distance = direction.magnitude;
            if (distance > 0.001f && Physics.SphereCast(chest, settings.cameraNearClipPlaneOffset, direction / distance,
                    out RaycastHit hit, distance, settings.collisionLayers, QueryTriggerInteraction.Ignore))
                return chest + direction / distance * Mathf.Max(0f, hit.distance - 0.01f);
            return desired;
        }

        public void HandleLook(Vector2 lookInput)
        {
            if (playerBody == null || cameraTarget == null || settings == null) return;
            if (GameState.IsPaused || Time.frameCount < ignoreLookUntilFrame || cameraInputLocked) return;

            float sensitivity = UISettings.GetFloat("mouse_sensitivity");
            if (sensitivity <= 0f) sensitivity = 1f;
            sensitivity *= settings.sensitivityX;
            float invert = UISettings.GetBool("invert_y") ? -1f : 1f;

            var goal = new Vector2(lookInput.x * sensitivity, lookInput.y * sensitivity * invert);
            currentLooking = settings.enableDamping
                ? Vector2.SmoothDamp(currentLooking, goal, ref lookingVelocity, settings.dampingTime)
                : goal;

            float pitchMin = settings.minVerticalAngle, pitchMax = settings.maxVerticalAngle;
            if (cameraInputRestricted)
            {
                pitchMin = -restrictedVerticalRange / 2f;
                pitchMax = restrictedVerticalRange / 2f;
                float turned = Mathf.DeltaAngle(restrictedCentreYaw, playerBody.localEulerAngles.y) + currentLooking.x;
                float half = restrictedHorizontalRange / 2f;
                playerBody.localEulerAngles = new Vector3(0f, restrictedCentreYaw + Mathf.Clamp(turned, -half, half), 0f);
            }
            else playerBody.Rotate(Vector3.up * currentLooking.x);

            xRotation = Mathf.Clamp(xRotation - currentLooking.y, pitchMin, pitchMax);
        }

        public Transform GetCameraTarget() => cameraTarget;

        public Vector3 GetCameraRotation() => new Vector3(xRotation, playerBody.localEulerAngles.y, 0f);

        public void SetCameraRotation(Vector3 eulerAngles)
        {
            xRotation = Mathf.DeltaAngle(0f, eulerAngles.x);
            if (playerBody != null) playerBody.localEulerAngles = new Vector3(0f, eulerAngles.y, 0f);
        }

        public void ResetLookState()
        {
            currentLooking = Vector2.zero;
            lookingVelocity = Vector2.zero;
        }

        public Vector2 GetLookAngles() => new Vector2(xRotation, playerBody != null ? playerBody.localEulerAngles.y : 0f);

        public void LockCameraInput(bool locked) => cameraInputLocked = locked;

        public void RestrictCameraInput(bool restricted, float horizontalRange, float verticalRange)
        {
            cameraInputRestricted = restricted;
            restrictedHorizontalRange = horizontalRange;
            restrictedVerticalRange = verticalRange;
            if (restricted) restrictedCentreYaw = (playerBody != null ? playerBody : transform).localEulerAngles.y;
        }

        public bool IsCameraInputLocked() => cameraInputLocked;
        public bool IsCameraInputRestricted() => cameraInputRestricted;
    }
}
