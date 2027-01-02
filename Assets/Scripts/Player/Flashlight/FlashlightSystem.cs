using UnityEngine;
using UnityEngine.InputSystem;
using FMODUnity;
using MyGame.Core;

namespace MyGame.Player
{
    /// <summary>
    /// Manages the player's flashlight/torch.
    /// The flashlight moves with the camera but with damping to simulate hand movement speed.
    /// Can be toggled on/off with the T key and plays activation sounds.
    /// </summary>
    public class FlashlightSystem : MonoBehaviour, IEquippable
    {
        [Header("Flashlight Setup")]
        [SerializeField] private Light flashlight;
        [SerializeField] private EventReference activationEvent;

        [Header("Flashlight Behavior")]
        [Tooltip("Key to toggle the flashlight on/off.")]
        [SerializeField] private Key toggleKey = Key.T;

        [Header("Light Settings")]
        [SerializeField, Range(0.1f, 3f)] private float lightIntensity = 1.5f;
        [SerializeField, Range(5f, 100f)] private float lightRange = 30f;
        [SerializeField, Range(5f, 90f)] private float spotAngle = 45f;

        [Header("Hand Damping (Movement Smoothing)")]
        [Tooltip("Higher values = slower hand response to camera movement (more damping).")]
        [SerializeField, Range(0.01f, 0.5f)] private float dampingTime = 0.1f;
        [Tooltip("Higher values = faster hand follows camera (less damping).")]
        [SerializeField, Range(0.1f, 5f)] private float dampingSpeed = 1f;

        [Header("Position Offset")]
        [Tooltip("Local position offset from the camera where the flashlight sits (relative to camera).")]
        [SerializeField] private Vector3 positionOffset = new Vector3(0.2f, -0.3f, 0.5f);
        [Tooltip("Local rotation offset to angle the flashlight downward slightly.")]
        [SerializeField] private Vector3 rotationOffset = new Vector3(15f, 0f, 0f);

        [Header("Audio")]
        [SerializeField, Range(0.1f, 1f)] private float activationSoundVolume = 0.8f;

        private bool isFlashlightOn = false;
        private Transform cameraTransform;
        private Vector3 currentPosition;
        private Quaternion currentRotation;
        private Vector3 positionVelocity = Vector3.zero;

        private void Start()
        {
            // Find the camera
            cameraTransform = Camera.main?.transform;
            if (cameraTransform == null)
            {
                Camera cam = FindObjectOfType<Camera>();
                if (cam != null)
                    cameraTransform = cam.transform;
                else
                {
                    Debug.LogError("[FlashlightSystem] Could not find main camera!");
                    return;
                }
            }

            Debug.Log("[FlashlightSystem] Camera found: " + cameraTransform.gameObject.name);

            // Validate flashlight is assigned
            if (flashlight == null)
            {
                Debug.LogError("[FlashlightSystem] CRITICAL: Flashlight Light component not assigned in Inspector! Drag the Spotlight into the 'Flashlight' field.");
                enabled = false;
                return;
            }

            Debug.Log("[FlashlightSystem] Flashlight Light component found: " + flashlight.gameObject.name);
            Debug.Log($"[FlashlightSystem] Flashlight initial state - Enabled: {flashlight.enabled}, Intensity: {flashlight.intensity}, Range: {flashlight.range}, Type: {flashlight.type}");

            // Store initial position and rotation
            currentPosition = flashlight.transform.position;
            currentRotation = flashlight.transform.rotation;

            // IMPORTANT: Use the prefab's existing light settings, do NOT override them
            // The script's inspector fields are only used if you want to override at runtime
            Debug.Log($"[FlashlightSystem] Using prefab light settings: Intensity={flashlight.intensity}, Range={flashlight.range}, SpotAngle={flashlight.spotAngle}");

            // Ensure light starts disabled - disable BOTH the GameObject and the Light component
            flashlight.enabled = false;
            flashlight.gameObject.SetActive(false);

            Debug.Log("[FlashlightSystem] ✓ Initialized successfully. Press T to toggle flashlight.");
        }

        private void Update()
        {
            if (cameraTransform == null) return;
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused) return;

            // Check for toggle input using new Input System
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame && CanUse)
            {
                ToggleFlashlight();
                Debug.Log("[FlashlightSystem] Key pressed - toggling flashlight");
            }

            if (flashlight != null && isFlashlightOn)
            {
                UpdateFlashlightPosition();
            }
        }

        private void UpdateFlashlightPosition()
        {
            if (flashlight == null || cameraTransform == null) return;

            // Calculate target position based on camera
            Vector3 targetPosition = cameraTransform.position + cameraTransform.TransformDirection(positionOffset);
            Quaternion targetRotation = cameraTransform.rotation * Quaternion.Euler(rotationOffset);

            // Smoothly damp the position (simulating hand movement)
            currentPosition = Vector3.SmoothDamp(
                currentPosition,
                targetPosition,
                ref positionVelocity,
                dampingTime,
                Mathf.Infinity,
                Time.deltaTime
            );

            // Smoothly damp the rotation using Slerp
            currentRotation = Quaternion.Lerp(
                currentRotation,
                targetRotation,
                Time.deltaTime / (dampingTime * dampingSpeed)
            );

            // Apply to flashlight
            try
            {
                flashlight.transform.position = currentPosition;
                flashlight.transform.rotation = currentRotation;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[FlashlightSystem] Error updating position: {e.Message}");
            }
        }

        public void ToggleFlashlight()
        {
            if (flashlight == null)
            {
                Debug.LogError("[FlashlightSystem] Cannot toggle: Flashlight component is NULL!");
                return;
            }

            isFlashlightOn = !isFlashlightOn;

            try
            {
                // Enable/disable BOTH the Light component AND the GameObject
                flashlight.enabled = isFlashlightOn;
                flashlight.gameObject.SetActive(isFlashlightOn);
                Debug.Log($"[FlashlightSystem] ✓ Flashlight toggled to {(isFlashlightOn ? "ON" : "OFF")} - GameObject.active = {flashlight.gameObject.activeSelf}, Light.enabled = {flashlight.enabled}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[FlashlightSystem] Error enabling/disabling light: {e.Message}");
                isFlashlightOn = !isFlashlightOn; // Revert on error
                return;
            }

            // Play activation sound using FMOD
            if (!activationEvent.IsNull)
            {
                try
                {
                    RuntimeManager.PlayOneShotAttached(activationEvent, gameObject);
                    Debug.Log("[FlashlightSystem] Playing activation sound");
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[FlashlightSystem] Could not play sound: {e.Message}");
                }
            }

            if (isFlashlightOn)
            {
                Debug.Log($"[FlashlightSystem] Flashlight STATE: ON | Position: {flashlight.transform.position} | Intensity: {flashlight.intensity}");
            }
        }

        private PlayerController controller;
        private bool controllerSearched;

        // Works without a PlayerController too.
        private bool CanUse
        {
            get
            {
                if (!controllerSearched)
                {
                    controller = GetComponentInParent<PlayerController>();
                    controllerSearched = true;
                }
                return controller == null || controller.Permissions.Can(PlayerCapability.Equipment);
            }
        }

        bool IEquippable.IsActive => isFlashlightOn;
        void IEquippable.Use() => ToggleFlashlight();

        public bool IsFlashlightOn => isFlashlightOn;

        /// <summary>
        /// Diagnose why the light might not be showing. Call this from console or debug script.
        /// </summary>
        public void DiagnoseLight()
        {
            Debug.Log("===== FLASHLIGHT DIAGNOSTICS =====");

            if (flashlight == null)
            {
                Debug.LogError("❌ Flashlight component is NULL!");
                return;
            }

            Debug.Log($"✓ Flashlight found: {flashlight.gameObject.name}");
            Debug.Log($"✓ Spotlight GameObject active: {flashlight.gameObject.activeInHierarchy}");
            Debug.Log($"✓ Light component enabled: {flashlight.enabled}");
            Debug.Log($"✓ Light type: {flashlight.type}");
            Debug.Log($"✓ Light intensity: {flashlight.intensity}");
            Debug.Log($"✓ Light range: {flashlight.range}");
            Debug.Log($"✓ Light spot angle: {flashlight.spotAngle}");
            Debug.Log($"✓ Light color: {flashlight.color}");
            Debug.Log($"✓ Light shadows: {flashlight.shadows}");
            Debug.Log($"✓ Light position (world): {flashlight.transform.position}");
            Debug.Log($"✓ Light position (local): {flashlight.transform.localPosition}");
            Debug.Log($"✓ Light rotation (world): {flashlight.transform.eulerAngles}");
            Debug.Log($"✓ Light rotation (local): {flashlight.transform.localEulerAngles}");
            Debug.Log($"✓ Light forward direction: {flashlight.transform.forward}");

            Debug.Log($"✓ Flashlight flag IsFlashlightOn: {isFlashlightOn}");
            Debug.Log($"✓ Camera found: {(cameraTransform != null ? cameraTransform.gameObject.name : "NOT FOUND")}");

            // Check if there are any render issues
            Renderer renderer = flashlight.GetComponent<Renderer>();
            Debug.Log($"✓ Light has Renderer: {(renderer != null ? "Yes" : "No (this is normal for lights)")}");

            // Warning checks
            if (flashlight.intensity <= 0)
                Debug.LogWarning("⚠️  Light intensity is 0 or negative - light won't show!");
            if (flashlight.range <= 0)
                Debug.LogWarning("⚠️  Light range is 0 or negative - light won't show!");
            if (flashlight.spotAngle <= 0)
                Debug.LogWarning("⚠️  Spot angle is 0 or negative - light won't show!");
            if (!flashlight.gameObject.activeInHierarchy)
                Debug.LogWarning("⚠️  Spotlight GameObject is inactive in hierarchy!");

            Debug.Log("===== END DIAGNOSTICS =====");
        }

        /// <summary>
        /// Allows external scripts to set the flashlight intensity at runtime.
        /// </summary>
        public void SetIntensity(float intensity)
        {
            lightIntensity = intensity;
            if (flashlight != null)
                flashlight.intensity = intensity;
        }

        /// <summary>
        /// Allows external scripts to set the flashlight range at runtime.
        /// </summary>
        public void SetRange(float range)
        {
            lightRange = range;
            if (flashlight != null)
                flashlight.range = range;
        }

        /// <summary>
        /// Allows external scripts to set the spot angle at runtime.
        /// </summary>
        public void SetSpotAngle(float angle)
        {
            spotAngle = angle;
            if (flashlight != null)
                flashlight.spotAngle = angle;
        }
    }
}
