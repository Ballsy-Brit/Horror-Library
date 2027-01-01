using UnityEngine;
using UnityEngine.InputSystem;
using MyGame.AI;
using FMODUnity;
using MyGame.Core;

namespace MyGame.Player
{
    [RequireComponent(typeof(PlayerLocomotion))]
    [RequireComponent(typeof(PlayerCamera))]
    public class PlayerController : MonoBehaviour
    {
        private PlayerLocomotion locomotion;
        private PlayerCamera playerCamera;

        private InputAction moveAction;
        private InputAction sprintAction;
        private InputAction crouchAction;
        private InputAction lookAction;

        private bool isCrouched = false;

        // --- Stamina System ---
        [Header("Stamina System")]
        [SerializeField] private float maxStamina = 5f;
        [SerializeField] private float staminaDrainRate = 1f;
        [SerializeField] private float staminaRecoveryRate = 1.5f;
        [SerializeField] private float staminaRecoveryDelay = 2f;
        [Tooltip("FMOD event to play when stamina is fully drained.")]
        [SerializeField] private EventReference staminaDepletedEvent;

        private float currentStamina;
        private float staminaRecoveryTimer = 0f;
        private bool isStaminaDepleted = false;
        private bool hasPlayedDepletedAudio = false;

        // Placeholder for future screen effect
        public System.Action OnStaminaDepletedEffect;
        // Placeholder for UI update callback
        public System.Action<float, float> OnStaminaChanged;

        private void Awake()
        {
            locomotion = GetComponent<PlayerLocomotion>();
            playerCamera = GetComponent<PlayerCamera>();

            // Set up input actions for New Input System
            moveAction = new InputAction("Move");
            moveAction.AddCompositeBinding("2DVector(mode=2)") // mode 2 is Digital Normalized
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d")
                .With("Up", "<Gamepad>/leftStick/up")
                .With("Down", "<Gamepad>/leftStick/down")
                .With("Left", "<Gamepad>/leftStick/left")
                .With("Right", "<Gamepad>/leftStick/right");

            sprintAction = new InputAction("Sprint", binding: "<Keyboard>/leftShift");
            sprintAction.AddBinding("<Gamepad>/leftStickPress");

            crouchAction = new InputAction("Crouch", binding: "<Keyboard>/c");
            crouchAction.AddBinding("<Gamepad>/rightStickPress");

            lookAction = new InputAction("Look", binding: "<Pointer>/delta");
            lookAction.AddBinding("<Gamepad>/rightStick")
                .WithProcessor("scaleVector2(x=150,y=150)"); // Gamepad scaling increased since we removed delta time multiplication

            // Stamina system init
            currentStamina = maxStamina;
        }

        private void OnEnable()
        {
            SubscribeToPauseState();
            SetGameplayActionsEnabled(PauseManager.Instance == null || !PauseManager.Instance.IsPaused);
        }

        private void OnDisable()
        {
            UnsubscribeFromPauseState();
            SetGameplayActionsEnabled(false);
        }

        private void OnDestroy()
        {
            UnsubscribeFromPauseState();
            moveAction?.Dispose();
            sprintAction?.Dispose();
            crouchAction?.Dispose();
            lookAction?.Dispose();
        }

        private void SubscribeToPauseState()
        {
            if (PauseManager.Instance != null)
            {
                PauseManager.Instance.OnPauseStateChanged += HandlePauseStateChanged;
            }
        }

        private void UnsubscribeFromPauseState()
        {
            if (PauseManager.Instance != null)
            {
                PauseManager.Instance.OnPauseStateChanged -= HandlePauseStateChanged;
            }
        }

        private void HandlePauseStateChanged(bool isPaused)
        {
            SetGameplayActionsEnabled(!isPaused);

            if (playerCamera != null)
            {
                playerCamera.ResetLookState();
            }
        }

        private void SetGameplayActionsEnabled(bool enabled)
        {
            if (enabled)
            {
                moveAction?.Enable();
                sprintAction?.Enable();
                crouchAction?.Enable();
                lookAction?.Enable();
            }
            else
            {
                moveAction?.Disable();
                sprintAction?.Disable();
                crouchAction?.Disable();
                lookAction?.Disable();
            }
        }

        void Update()
        {
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused)
            {
                return;
            }

            HandleInput();
            HandleStamina();
        }

        private void HandleInput()
        {
            Vector2 inputDirection = moveAction.ReadValue<Vector2>();
            bool wantsToSprint = sprintAction.IsPressed();

            bool toggleCrouch = GameSettings.Instance != null && GameSettings.Instance.toggleCrouch;

            if (toggleCrouch)
            {
                if (crouchAction.WasPressedThisFrame())
                {
                    isCrouched = !isCrouched;
                }
            }
            else
            {
                isCrouched = crouchAction.IsPressed();
            }

            // --- Stamina logic: block sprinting if stamina is depleted ---
            bool canSprint = !isStaminaDepleted && wantsToSprint && !isCrouched && inputDirection.sqrMagnitude > 0.01f;
            locomotion.HandleMovement(inputDirection, canSprint, isCrouched);

            // Emit noise based on movement state. These values are base loudness and will be modified by NoiseManager weights.
            if (inputDirection.sqrMagnitude > 0.01f)
            {
                Vector3 position = transform.position;
                if (canSprint)
                {
                    NoiseManager.Instance?.EmitNoise(position, 1.0f, AI.NoiseEvent.NoiseType.Sprint);
                }
                else if (isCrouched)
                {
                    NoiseManager.Instance?.EmitNoise(position, 0.2f, AI.NoiseEvent.NoiseType.Crouch);
                }
                else
                {
                    NoiseManager.Instance?.EmitNoise(position, 0.5f, AI.NoiseEvent.NoiseType.Walk);
                }
            }

            Vector2 lookInput = lookAction.ReadValue<Vector2>();
            if (playerCamera != null)
            {
                playerCamera.SetOnStairs(locomotion.IsOnStairs);
                playerCamera.HandleLook(lookInput);
                playerCamera.HandleHeadBob(inputDirection, canSprint, isCrouched);
            }
        }

        private void HandleStamina()
        {
            Vector2 inputDirection = moveAction.ReadValue<Vector2>();
            bool wantsToSprint = sprintAction.IsPressed();
            bool isMoving = inputDirection.sqrMagnitude > 0.01f;
            bool isActuallySprinting = wantsToSprint && !isStaminaDepleted && !isCrouched && isMoving;

            if (isActuallySprinting)
            {
                currentStamina -= staminaDrainRate * Time.deltaTime;
                staminaRecoveryTimer = 0f;
                if (currentStamina <= 0f)
                {
                    currentStamina = 0f;
                    isStaminaDepleted = true;
                    if (!hasPlayedDepletedAudio && !staminaDepletedEvent.IsNull)
                    {
                        RuntimeManager.PlayOneShotAttached(staminaDepletedEvent, gameObject);
                        hasPlayedDepletedAudio = true;
                    }
                    // Placeholder for screen effect
                    OnStaminaDepletedEffect?.Invoke();
                }
            }
            else
            {
                if (currentStamina < maxStamina)
                {
                    staminaRecoveryTimer += Time.deltaTime;
                    if (isStaminaDepleted)
                    {
                        // Only start refilling after delay
                        if (staminaRecoveryTimer >= staminaRecoveryDelay)
                        {
                            currentStamina += staminaRecoveryRate * Time.deltaTime;
                            if (currentStamina >= maxStamina)
                            {
                                currentStamina = maxStamina;
                                isStaminaDepleted = false;
                                hasPlayedDepletedAudio = false;
                            }
                        }
                    }
                    else
                    {
                        // Normal refill (not fully depleted)
                        currentStamina += staminaRecoveryRate * Time.deltaTime;
                        if (currentStamina > maxStamina) currentStamina = maxStamina;
                    }
                }
                else
                {
                    staminaRecoveryTimer = 0f;
                }
            }
            // Placeholder for UI update
            OnStaminaChanged?.Invoke(currentStamina, maxStamina);
        }

        // Optionally expose stamina for UI
        public float GetStamina() => currentStamina;
        public float GetMaxStamina() => maxStamina;
        public bool IsStaminaDepleted() => isStaminaDepleted;
    }
}
