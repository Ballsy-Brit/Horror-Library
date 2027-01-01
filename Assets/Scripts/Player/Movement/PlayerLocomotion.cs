using System;
using System.Collections;
using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using MyGame.AI;

namespace MyGame.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerLocomotion : MonoBehaviour
    {
        [Header("Movement Speeds")]
        [SerializeField, Range(1f, 10f)] private float walkSpeed = 5f;
        [SerializeField, Range(5f, 20f)] private float sprintSpeed = 10f;
        [SerializeField, Range(1f, 5f)] private float crouchSpeed = 2.5f;

        [Header("Stair Modification")]
        [Tooltip("Multiplier applied to movement speed while on stairs.")]
        [SerializeField, Range(0.1f, 1.0f)] private float stairSpeedMultiplier = 0.5f;
        [Tooltip("Bonus gravity applied when walking down stairs so the controller doesn't launch off steps.")]
        [SerializeField, Range(0f, 20f)] private float stairDownForce = 8f;

        [Header("Crouch Settings")]
        [SerializeField, Range(0.5f, 3f)] private float standingHeight = 2f;
        [SerializeField, Range(0.5f, 2f)] private float crouchHeight = 1f;

        [Header("Footstep Events - FMOD")]
        [Tooltip("FMOD event for normal walk footsteps")]
        [SerializeField] private EventReference walkFootstepEvent;
        [Tooltip("FMOD event for sprint footsteps")]
        [SerializeField] private EventReference sprintFootstepEvent;
        [Tooltip("FMOD event for crouch footsteps")]
        [SerializeField] private EventReference crouchFootstepEvent;
        [Tooltip("FMOD event for water walk footsteps")]
        [SerializeField] private EventReference waterWalkFootstepEvent;
        [Tooltip("FMOD event for water sprint footsteps")]
        [SerializeField] private EventReference waterSprintFootstepEvent;

        [Header("Stair Footstep Events - FMOD")]
        [Tooltip("FMOD event for stair walk footsteps")]
        [SerializeField] private EventReference stairWalkFootstepEvent;
        [Tooltip("FMOD event for stair sprint footsteps")]
        [SerializeField] private EventReference stairSprintFootstepEvent;
        [Tooltip("FMOD event for stair crouch footsteps")]
        [SerializeField] private EventReference stairCrouchFootstepEvent;

        [Header("Noise Event Generation")]
        [Tooltip("The loudness rating passed to the AI Noise Manager so enemies can hear the specific movement type.")]
        [SerializeField, Range(0.1f, 3f)] private float walkNoiseLoudness = 0.4f;
        [SerializeField, Range(0.1f, 3f)] private float sprintNoiseLoudness = 0.8f;
        [SerializeField, Range(0.1f, 3f)] private float crouchNoiseLoudness = 0.15f;

        // ──────────────────────────────────────────────────────────────────────────────────────
        //  WATER SETTINGS
        // ──────────────────────────────────────────────────────────────────────────────────────
        [Header("Water – Movement")]
        [Tooltip("Tag assigned to the water surface plane's collider.")]
        [SerializeField] private string waterTag = "Water";

        [Tooltip("Walking speed while inside the water trigger.")]
        [SerializeField, Range(0.5f, 10f)] private float waterWalkSpeed = 2.5f;

        [Tooltip("Sprinting speed while inside the water trigger (crouching is disabled in water).")]
        [SerializeField, Range(0.5f, 15f)] private float waterSprintSpeed = 4f;

        [Header("Water – Entry Splash")]
        [Tooltip("Optional FMOD event played the moment the player steps into water.")]
        [SerializeField] private EventReference waterEntrySplashEvent;

        [Header("Water – Camera Link")]
        [Tooltip("Reference to the PlayerCamera so it can be told when the player enters/exits water (drives the water head-bob branch). Assign in the Inspector.")]
        [SerializeField] private PlayerCamera playerCamera;
        // ──────────────────────────────────────────────────────────────────────────────────────

        private CharacterController characterController;
        private float verticalVelocity;

        // FMOD instance for currently playing footstep (legacy looping support)
        private EventInstance currentFootstepInstance = default;
        private EventReference currentFootstepEvent;
        private bool hasCurrentFootstepEvent = false;

        // Footstep sync with camera bob
        [Header("Footstep Sync")]
        [Tooltip("Walk footstep audio offset (seconds) relative to camera trough. Positive = play after trough.")]
        [SerializeField, Range(-0.5f, 0.5f)] private float walkFootstepOffset = 0f;
        [Tooltip("Sprint footstep audio offset (seconds)")]
        [SerializeField, Range(-0.5f, 0.5f)] private float sprintFootstepOffset = 0f;
        [Tooltip("Crouch footstep audio offset (seconds)")]
        [SerializeField, Range(-0.5f, 0.5f)] private float crouchFootstepOffset = 0f;
        [Tooltip("Stair footstep audio offset (seconds)")]
        [SerializeField, Range(-0.5f, 0.5f)] private float stairFootstepOffset = 0f;
        [Tooltip("Water footstep audio offset (seconds)")]
        [SerializeField, Range(-0.5f, 0.5f)] private float waterFootstepOffset = 0f;
        private Coroutine pendingFootstepCoroutine = null;

        // Last movement state remembered each frame so camera-triggered steps can choose correct clip
        private bool lastIsSprinting = false;
        private bool lastIsCrouching = false;
        private bool lastIsMoving = false;

        // Water state
        private bool isInWater = false;

        public bool IsOnStairs { get; private set; } = false;
        public bool IsInWater => isInWater;

        void Start()
        {
            characterController = GetComponent<CharacterController>();

            if (playerCamera == null)
                playerCamera = GetComponentInChildren<PlayerCamera>();

            if (playerCamera != null)
                playerCamera.OnFootstep += OnCameraFootstep;
        }

        // ──────────────────────────────────────────────────────────────────────────────────────
        //  WATER DETECTION  (tag-based – WaterInteractionTrigger untouched)
        // ──────────────────────────────────────────────────────────────────────────────────────
        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(waterTag)) return;

            bool wasInWater = isInWater;
            isInWater = true;
            playerCamera?.SetInWater(true);

            // Stop current footstep so water clip starts fresh
            StopCurrentFootstep();

            // One-shot entry splash (optional – safe if field is empty)
            if (!wasInWater && !waterEntrySplashEvent.IsNull)
            {
                RuntimeManager.PlayOneShotAttached(waterEntrySplashEvent, gameObject);
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag(waterTag)) return;

            isInWater = false;
            playerCamera?.SetInWater(false);

            // Stop the water footstep so the dry clip starts fresh on next step
            StopCurrentFootstep();
        }

        // Helper to stop and release current FMOD footstep instance
        private void StopCurrentFootstep()
        {
            if (currentFootstepInstance.isValid())
            {
                currentFootstepInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                currentFootstepInstance.release();
                currentFootstepInstance = default;
            }
            hasCurrentFootstepEvent = false;
        }

        // ──────────────────────────────────────────────────────────────────────────────────────
        //  MAIN MOVEMENT HANDLER
        // ──────────────────────────────────────────────────────────────────────────────────────
        public void HandleMovement(Vector2 input, bool isSprinting, bool isCrouching)
        {
            float currentSpeed = walkSpeed;

            // ── Stair detection ──────────────────────────────────────────────────────────────
            if (characterController.isGrounded)
            {
                Vector3 center = characterController.bounds.center;
                float rayLength = characterController.bounds.extents.y + 0.4f;

                if (Physics.Raycast(center, Vector3.down, out RaycastHit hit, rayLength))
                {
                    IsOnStairs = hit.collider.CompareTag("Stairs");
                    // Set FMOD parameter for surface type (for environmental audio)
                    SetFMODSurfaceParameter(hit.collider.tag);
                }
                else
                {
                    IsOnStairs = false;
                }
            }
            else
            {
                IsOnStairs = false;
            }

            // ── Water overrides ──────────────────────────────────────────────────────────────
            if (isInWater)
            {
                isCrouching = false; // crouching disabled in water

                characterController.height = Mathf.Lerp(characterController.height, standingHeight, Time.deltaTime * 10f);
                currentSpeed = isSprinting ? waterSprintSpeed : waterWalkSpeed;
            }
            else
            {
                // ── Normal crouch / sprint ──────────────────────────────────────────────────
                if (isCrouching)
                {
                    currentSpeed = crouchSpeed;
                    characterController.height = Mathf.Lerp(characterController.height, crouchHeight, Time.deltaTime * 10f);
                }
                else
                {
                    if (isSprinting)
                        currentSpeed = sprintSpeed;

                    characterController.height = Mathf.Lerp(characterController.height, standingHeight, Time.deltaTime * 10f);
                }

                if (IsOnStairs)
                    currentSpeed *= stairSpeedMultiplier;
            }

            // ── Gravity ──────────────────────────────────────────────────────────────────────
            Vector3 move = transform.right * input.x + transform.forward * input.y;

            if (!characterController.isGrounded)
                verticalVelocity += Physics.gravity.y * Time.deltaTime;
            else if (verticalVelocity < 0)
                verticalVelocity = -2f;

            if (IsOnStairs && verticalVelocity <= 0f)
                verticalVelocity -= stairDownForce;

            characterController.Move((move * currentSpeed + Vector3.up * verticalVelocity) * Time.deltaTime);

            // ── Audio ────────────────────────────────────────────────────────────────────────
            HandleAudio(input, isSprinting, isCrouching);
        }

        // ──────────────────────────────────────────────────────────────────────────────────────
        //  AUDIO HANDLING
        // ──────────────────────────────────────────────────────────────────────────────────────
        private void HandleAudio(Vector2 input, bool isSprinting, bool isCrouching)
        {
            bool isMoving = characterController.isGrounded && new Vector2(input.x, input.y).sqrMagnitude > 0.01f;

            // Stop and clear if not moving. Footsteps will be driven by camera bob events when moving.
            if (!isMoving)
            {
                lastIsMoving = false;
                StopCurrentFootstep();
                StopPendingFootstep();
                return;
            }

            // Update last known movement state so camera-triggered steps can choose the correct audio.
            lastIsSprinting = isSprinting;
            lastIsCrouching = isCrouching;
            lastIsMoving = true;

            // We drive actual playback from the camera's footstep tick. Stop any legacy looping instance to avoid conflicts.
            StopCurrentFootstep();

            // Note: noise emission is now performed per-step when the camera invokes the footstep event.
        }

        private void OnDestroy()
        {
            if (playerCamera != null)
                playerCamera.OnFootstep -= OnCameraFootstep;
        }

        private void OnCameraFootstep()
        {
            // Only produce a step if we were moving last frame
            if (!lastIsMoving) return;

            EventReference ev = GetFootstepEvent(lastIsSprinting, lastIsCrouching);
            if (ev.IsNull) return;

            float noiseLoudness = lastIsCrouching ? crouchNoiseLoudness : (lastIsSprinting ? sprintNoiseLoudness : walkNoiseLoudness);

            // Select per-movement offset (inspector sliders)
            float offset = 0f;
            if (isInWater) offset = waterFootstepOffset;
            else if (IsOnStairs) offset = stairFootstepOffset;
            else if (lastIsCrouching) offset = crouchFootstepOffset;
            else if (lastIsSprinting) offset = sprintFootstepOffset;
            else offset = walkFootstepOffset;

            // Cancel any pending delayed step before scheduling a new one
            StopPendingFootstep();

            if (offset <= 0f)
            {
                // Immediate playback (also covers negative offsets since we cannot play earlier than the trough)
                PlayFootstepImmediate(ev, noiseLoudness);
            }
            else
            {
                pendingFootstepCoroutine = StartCoroutine(PlayFootstepDelayed(ev, noiseLoudness, offset));
            }
        }

        private void PlayFootstepImmediate(EventReference ev, float noiseLoudness)
        {
            RuntimeManager.PlayOneShotAttached(ev, gameObject);
            NoiseManager.Instance?.EmitNoise(transform.position, noiseLoudness);
            // Clear pending coroutine reference if this was triggered immediately
            pendingFootstepCoroutine = null;
        }

        private IEnumerator PlayFootstepDelayed(EventReference ev, float noiseLoudness, float delay)
        {
            if (delay <= 0f)
            {
                PlayFootstepImmediate(ev, noiseLoudness);
                yield break;
            }

            float time = 0f;
            while (time < delay)
            {
                time += Time.deltaTime;
                yield return null;
            }

            PlayFootstepImmediate(ev, noiseLoudness);
            pendingFootstepCoroutine = null;
        }

        private void StopPendingFootstep()
        {
            if (pendingFootstepCoroutine != null)
            {
                StopCoroutine(pendingFootstepCoroutine);
                pendingFootstepCoroutine = null;
            }
        }


        /// <summary>
        /// Determines which footstep event should play based on current state.
        /// Returns the appropriate FMOD EventReference for the current movement type.
        /// </summary>
        private EventReference GetFootstepEvent(bool isSprinting, bool isCrouching)
        {
            if (isInWater)
            {
                return isSprinting ? waterSprintFootstepEvent : waterWalkFootstepEvent;
            }

            if (IsOnStairs)
            {
                if (isCrouching)
                    return stairCrouchFootstepEvent;
                else if (isSprinting)
                    return stairSprintFootstepEvent;
                else
                    return stairWalkFootstepEvent;
            }

            // Normal (non-stair) ground
            if (isCrouching)
                return crouchFootstepEvent;
            else if (isSprinting)
                return sprintFootstepEvent;
            else
                return walkFootstepEvent;
        }

        /// <summary>
        /// Sets FMOD parameter based on surface tag for environmental audio variety.
        /// This allows FMOD to play different sounds/variations for different surfaces.
        /// </summary>
        private void SetFMODSurfaceParameter(string surfaceTag)
        {
            // Set a global parameter that FMOD can use for surface-type logic
            RuntimeManager.StudioSystem.setParameterByName("SurfaceType", GetSurfaceTypeValue(surfaceTag));
        }

        /// <summary>
        /// Converts surface tag to a numeric FMOD parameter value.
        /// Customize this mapping based on your FMOD parameters.
        /// </summary>
        private float GetSurfaceTypeValue(string surfaceTag)
        {
            return surfaceTag switch
            {
                "Stairs" => 0f,
                "Concrete" => 1f,
                "Wood" => 2f,
                "Grass" => 3f,
                "Water" => 4f,
                _ => 0f  // Default
            };
        }
    }
}
