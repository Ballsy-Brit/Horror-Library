using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using MyGame.Core;
using MyGame.Player;

namespace MyGame.Interaction
{
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Interaction Settings")]
        [SerializeField] private float interactRange = 3f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI promptText;

        private Camera mainCamera;
        private PlayerInventory inventory;
        private PlayerController controller; // optional

        [Tooltip("If Prompt Text is empty, make a simple prompt while playing.")]
        [SerializeField] private bool createPromptAutomatically = true;
        private GameObject ownedPrompt;

        private void Start()
        {
            if (promptText != null || !createPromptAutomatically) return;

            // A separate root object, so it never gets in the way of selecting the player.
            ownedPrompt = new GameObject("Interaction Prompt", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            ownedPrompt.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = ownedPrompt.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            promptText = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            promptText.transform.SetParent(ownedPrompt.transform, false);
            promptText.alignment = TextAlignmentOptions.Center;
            promptText.fontSize = 32f;
            promptText.rectTransform.sizeDelta = new Vector2(800f, 60f);
            promptText.rectTransform.anchoredPosition = new Vector2(0f, -160f);
            promptText.gameObject.SetActive(false);
        }

        [Tooltip("Optional. Overrides the range and layer above.")]
        [SerializeField] private InteractionProfile profile;

        private float Range => profile != null ? profile.interactRange : interactRange;
        private LayerMask Layers => profile != null ? profile.interactableLayer : interactableLayer;

        // Abstracted interaction action for the new Input System
        private InputAction interactAction;
        private IInteractable currentTarget;
        private IInteractablePromptChangeNotifier currentPromptNotifier;
        private Collider currentCollider;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            controller = GetComponent<PlayerController>();
            mainCamera = Camera.main;

            // Matching your PlayerController style of code-based InputAction setup
            interactAction = new InputAction("Interact", binding: "<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonWest"); // Square / X button on gamepad
        }

        private void OnEnable()
        {
            SubscribeToPauseState();
            SetInteractionEnabled(PauseManager.Instance == null || !PauseManager.Instance.IsPaused);
        }

        private void OnDisable()
        {
            UnsubscribeFromPauseState();
            SetInteractionEnabled(false);
        }

        private void OnDestroy()
        {
            if (ownedPrompt != null) Destroy(ownedPrompt);
            interactAction?.Dispose();
        }

        private void Update()
        {
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused)
            {
                return;
            }

            if (controller != null && !controller.Permissions.Can(PlayerCapability.Interact))
            {
                // Forget the target so the prompt comes back cleanly afterwards.
                currentCollider = null;
                SetCurrentTarget(null);
                if (promptText != null && promptText.gameObject.activeSelf) promptText.gameObject.SetActive(false);
                return;
            }

            HandleRaycast();

            if (interactAction.WasPressedThisFrame() && currentTarget != null)
            {
                currentTarget.OnInteract(inventory);
                RefreshPrompt();
            }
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
            SetInteractionEnabled(!isPaused);
        }

        private void SetInteractionEnabled(bool enabled)
        {
            if (enabled)
            {
                interactAction?.Enable();
                return;
            }

            interactAction?.Disable();
            currentTarget = null;
            currentCollider = null;
            if (currentPromptNotifier != null)
            {
                currentPromptNotifier.PromptChanged -= RefreshPrompt;
                currentPromptNotifier = null;
            }

            if (promptText != null && promptText.gameObject.activeSelf)
            {
                promptText.gameObject.SetActive(false);
            }
        }

        private void HandleRaycast()
        {
            if (mainCamera == null) return;

            Ray ray = new Ray(mainCamera.transform.position, mainCamera.transform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, Range, Layers))
            {
                if (hit.collider != currentCollider)
                {
                    currentCollider = hit.collider;
                    SetCurrentTarget(hit.collider.GetComponent<IInteractable>());
                }
            }
            else
            {
                currentCollider = null;
                SetCurrentTarget(null);
            }
        }

        private void SetCurrentTarget(IInteractable target)
        {
            if (currentTarget == target) return;

            if (currentPromptNotifier != null)
            {
                currentPromptNotifier.PromptChanged -= RefreshPrompt;
            }

            currentTarget = target;
            currentPromptNotifier = target as IInteractablePromptChangeNotifier;
            if (currentPromptNotifier != null)
            {
                currentPromptNotifier.PromptChanged += RefreshPrompt;
            }

            RefreshPrompt();
        }

        private void RefreshPrompt()
        {
            if (promptText == null) return;

            if (currentTarget != null)
            {
                promptText.text = currentTarget.GetInteractPrompt();
                if (!promptText.gameObject.activeSelf)
                {
                    promptText.gameObject.SetActive(true);
                }
            }
            else if (promptText.gameObject.activeSelf)
            {
                promptText.gameObject.SetActive(false);
            }
        }
    }
}
