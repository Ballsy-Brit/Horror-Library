using UnityEngine;
using FMODUnity;
using MyGame.UI;

namespace MyGame.Player
{
    [RequireComponent(typeof(PlayerLocomotion))]
    [RequireComponent(typeof(PlayerCamera))]
    public class PlayerController : MonoBehaviour
    {
        private PlayerLocomotion locomotion;
        private PlayerCamera playerCamera;

        private PlayerInputReader input;
        private System.IDisposable eventLock;

        /// <summary>Dialogue, cutscenes and other systems restrict the player through this.</summary>
        public PlayerPermissions Permissions { get; } = new PlayerPermissions();

        private bool isCrouched = false;

        // --- Stamina System ---
        [Header("Stamina System")]
        [SerializeField] private float maxStamina = 5f;
        [SerializeField] private float staminaDrainRate = 1f;
        [SerializeField] private float staminaRecoveryRate = 1.5f;
        [SerializeField] private float staminaRecoveryDelay = 2f;
        [Tooltip("FMOD event to play when stamina is fully drained.")]
        [SerializeField] private EventReference staminaDepletedEvent;

        [Header("Profile (empty = use the values above)")]
        [SerializeField] private StaminaProfile staminaProfile;

        private StaminaProfile staminaSettings;
        private PlayerStamina stamina;
        private bool isSprinting;

        // Placeholder for future screen effect
        public System.Action OnStaminaDepletedEffect;
        // Placeholder for UI update callback
        public System.Action<float, float> OnStaminaChanged;

        private void Awake()
        {
            locomotion = GetComponent<PlayerLocomotion>();
            playerCamera = GetComponent<PlayerCamera>();

            input = new PlayerInputReader();

            staminaSettings = staminaProfile != null ? staminaProfile : PlayerServices.FromComponent<StaminaProfile>(this);
            stamina = new PlayerStamina(staminaSettings);
        }

        /// <summary>Raised when a player starts, so game systems can attach themselves.</summary>
        public static event System.Action<PlayerController> Spawned;

        private void Start() => Spawned?.Invoke(this);

        private void OnEnable()
        {
            GameState.PauseChanged += HandlePauseStateChanged;
            input.SetEnabled(!GameState.IsPaused);
        }

        private void OnDisable()
        {
            GameState.PauseChanged -= HandlePauseStateChanged;
            input?.SetEnabled(false);
        }

        private void OnDestroy() => input?.Dispose();

        /// <summary>Blocks every control. Usable from UnityEvents and the Simple Event Trigger.</summary>
        public void LockControls()
        {
            if (eventLock != null) return;
            eventLock = Permissions.Block(PlayerCapability.All, "Event");
            playerCamera?.ResetLookState();
        }

        public void UnlockControls()
        {
            eventLock?.Dispose();
            eventLock = null;
        }

        private void HandlePauseStateChanged(bool isPaused)
        {
            input?.SetEnabled(!isPaused);
            playerCamera?.ResetLookState();
        }

        // Blocked controls read as "nothing pressed".
        private Vector2 MoveInput => Permissions.Can(PlayerCapability.Move) ? input.Move : Vector2.zero;

        private void Update()
        {
            if (GameState.IsPaused) return;

            Vector2 move = MoveInput;
            bool moving = move.sqrMagnitude > 0.01f;
            UpdateCrouch();

            isSprinting = moving && !isCrouched && !stamina.Depleted
                && Permissions.Can(PlayerCapability.Sprint) && input.SprintHeld;

            if (playerCamera != null && Permissions.Can(PlayerCapability.Look)) playerCamera.HandleLook(input.Look);
            locomotion.HandleMovement(move, isSprinting, isCrouched);
            playerCamera?.SetMovement(move, isSprinting, isCrouched);

            // Continuous movement noise (footsteps add their own).
            if (moving)
            {
                if (isSprinting) PlayerServices.Noise?.Invoke(transform.position, 1.0f, PlayerNoise.Sprint);
                else if (isCrouched) PlayerServices.Noise?.Invoke(transform.position, 0.2f, PlayerNoise.Crouch);
                else PlayerServices.Noise?.Invoke(transform.position, 0.5f, PlayerNoise.Walk);
            }

            if (stamina.Tick(isSprinting, Time.deltaTime))
            {
                if (!staminaSettings.staminaDepletedEvent.IsNull)
                    RuntimeManager.PlayOneShotAttached(staminaSettings.staminaDepletedEvent, gameObject);
                OnStaminaDepletedEffect?.Invoke();
            }
            OnStaminaChanged?.Invoke(stamina.Current, stamina.Max);
        }

        private void UpdateCrouch()
        {
            // A blocked crouch keeps the current stance, so nobody pops up during a conversation.
            if (!Permissions.Can(PlayerCapability.Crouch)) return;

            bool wanted = isCrouched;
            if (PlayerServices.ToggleCrouch?.Invoke() ?? false)
            {
                if (input.CrouchPressed) wanted = !isCrouched;
            }
            else wanted = input.CrouchHeld;

            if (isCrouched && !wanted && !locomotion.CanStand()) return; // no headroom
            isCrouched = wanted;
        }

        public float GetStamina() => stamina.Current;
        public float GetMaxStamina() => stamina.Max;
        public bool IsStaminaDepleted() => stamina.Depleted;
    }
}
