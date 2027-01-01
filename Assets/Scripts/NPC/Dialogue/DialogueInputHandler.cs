using UnityEngine;
using MyGame.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MyGame.NPC
{
    /// <summary>
    /// Handles dialogue input (advance/exit requests).
    /// </summary>
    public class DialogueInputHandler : MonoBehaviour
    {
        [SerializeField] private KeyCode primaryAdvanceKey = KeyCode.Space;
        [SerializeField] private KeyCode secondaryAdvanceKey = KeyCode.Return;
        [SerializeField] private KeyCode exitKey = KeyCode.Escape;

    #if ENABLE_INPUT_SYSTEM
        private InputAction advanceAction;
        private InputAction exitAction;
    #endif

        private DialogueUIPanel uiPanel;

        private void Awake()
        {
    #if ENABLE_INPUT_SYSTEM
            SetupInputActions();
    #endif
            uiPanel = GetComponent<DialogueUIPanel>();
        }

        private void OnEnable()
        {
    #if ENABLE_INPUT_SYSTEM
            advanceAction?.Enable();
            exitAction?.Enable();
    #endif
        }

        private void OnDisable()
        {
    #if ENABLE_INPUT_SYSTEM
            advanceAction?.Disable();
            exitAction?.Disable();
    #endif
        }

        private void OnDestroy()
        {
    #if ENABLE_INPUT_SYSTEM
            // Manually-created InputActions (not from an Input Action Asset) hold native resources
            // and must be explicitly disposed, or Unity logs an "InputAction was not disposed" warning.
            advanceAction?.Dispose();
            exitAction?.Dispose();
    #endif
        }

        private void Update()
        {
            if (PauseManager.Instance != null && PauseManager.Instance.IsPaused)
                return;

            if (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueActive)
                return;

            HandleAdvanceInput();
            HandleExitInput();
        }

    #if ENABLE_INPUT_SYSTEM
        private void SetupInputActions()
        {
            advanceAction = new InputAction("DialogueAdvance");
            advanceAction.AddBinding(KeyCodeToBindingPath(primaryAdvanceKey));
            advanceAction.AddBinding(KeyCodeToBindingPath(secondaryAdvanceKey));
            advanceAction.AddBinding("<Gamepad>/buttonSouth");

            exitAction = new InputAction("DialogueExit");
            exitAction.AddBinding(KeyCodeToBindingPath(exitKey));
            exitAction.AddBinding("<Gamepad>/start");
        }

        /// <summary>
        /// Converts a KeyCode (as set in the Inspector) into an Input System control path, so the
        /// serialized primaryAdvanceKey/secondaryAdvanceKey/exitKey fields actually take effect
        /// instead of being silently ignored in favor of hardcoded bindings. Covers the common
        /// special keys explicitly; falls back to the lowercase KeyCode name for standard
        /// letter/number keys, which matches Input System's Keyboard control naming in most cases.
        /// </summary>
        private static string KeyCodeToBindingPath(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Return: return "<Keyboard>/enter";
                case KeyCode.KeypadEnter: return "<Keyboard>/numpadEnter";
                case KeyCode.Escape: return "<Keyboard>/escape";
                case KeyCode.Space: return "<Keyboard>/space";
                case KeyCode.Tab: return "<Keyboard>/tab";
                case KeyCode.Backspace: return "<Keyboard>/backspace";
                case KeyCode.LeftShift: return "<Keyboard>/leftShift";
                case KeyCode.RightShift: return "<Keyboard>/rightShift";
                case KeyCode.LeftControl: return "<Keyboard>/leftCtrl";
                case KeyCode.RightControl: return "<Keyboard>/rightCtrl";
                default:
                    // Works for standard letter keys (KeyCode.Q -> "<Keyboard>/q", etc.)
                    return $"<Keyboard>/{key.ToString().ToLowerInvariant()}";
            }
        }
    #endif

        private void HandleAdvanceInput()
        {
    #if ENABLE_INPUT_SYSTEM
            if (advanceAction == null || !advanceAction.WasPressedThisFrame())
                return;
    #else
            if (!Input.GetKeyDown(primaryAdvanceKey) && !Input.GetKeyDown(secondaryAdvanceKey))
                return;
    #endif

            if (uiPanel != null && DialogueManager.Instance.CurrentState == DialogueState.Typing)
            {
                uiPanel.CompleteTypewriter();
                DialogueManager.Instance.OnLineTextComplete();
            }
            else if (DialogueManager.Instance.CurrentState == DialogueState.WaitingForInput)
            {
                DialogueManager.Instance.AdvanceToNextLine();
            }
        }

        private void HandleExitInput()
        {
    #if ENABLE_INPUT_SYSTEM
            if (exitAction == null || !exitAction.WasPressedThisFrame())
                return;
    #else
            if (!Input.GetKeyDown(exitKey))
                return;
    #endif

            DialogueImportance currentImportance = DialogueManager.Instance.GetCurrentLineImportance();

            if (currentImportance == DialogueImportance.Critical)
            {
                return;
            }

            if (DialogueManager.Instance.CurrentSequence != null &&
                !DialogueManager.Instance.CurrentSequence.AllowPlayerExit)
            {
                return;
            }

            DialogueManager.Instance.InterruptDialogue();
        }
    }
}
