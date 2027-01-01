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

        // Abstracted interaction action for the new Input System
        private InputAction interactAction;
        private IInteractable currentTarget;
        private IInteractablePromptChangeNotifier currentPromptNotifier;
        private Collider currentCollider;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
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
            interactAction?.Dispose();
        }

        private void Update()
        {
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused)
            {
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

            if (Physics.Raycast(ray, out RaycastHit hit, interactRange, interactableLayer))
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
