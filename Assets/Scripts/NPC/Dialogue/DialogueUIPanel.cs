using UnityEngine;
using UnityEngine.UIElements;
using System;

namespace MyGame.NPC
{
    /// <summary>
    /// Manages the Dialogue UI Panel using UI Toolkit.
    /// Handles text display, typewriter animation, and responds to DialogueManager events.
    /// 
    /// This component only handles presentation logic.
    /// It does NOT contain dialogue progression logic - that's DialogueManager's responsibility.
    /// Input handling is separate.
    /// 
    /// Connection pattern:
    /// Awake/Start: Initialize UI elements, subscribe to DialogueManager
    /// DialogueManager.OnLineStarted: Display new line
    /// Update: Run typewriter animation
    /// DialogueManager.OnLineCompleted: Show continue indicator
    ///
    /// IMPORTANT - subscription timing: this script tries to subscribe to DialogueManager's events
    /// in BOTH OnEnable() and Start(). Unity does NOT guarantee DialogueManager.Instance is already
    /// set by the time this script's own OnEnable() runs - that depends on GameObject order in the
    /// Hierarchy. Start() is guaranteed to run only after every object's Awake() has completed, so
    /// retrying there guarantees a successful subscription regardless of Hierarchy order.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DialogueUIPanel : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private bool dontDestroyOnLoad = false;

        // UI Elements
        private VisualElement documentRoot;   // uiDocument.rootVisualElement - implicit top-level wrapper, used only as a search base
        private VisualElement panelRoot;      // the actual "DialogueRoot" named element from the UXML - this is what Show()/Hide() toggle
        private VisualElement dialoguePanel;
        private Label speakerLabel;
        private Label dialogueTextLabel;
        private VisualElement continueIndicator;

        private bool isInitialized = false;
        private bool subscribedToDialogueEvents = false;

        // Typewriter animation
        private TypewriterEffect typewriter;
        private float typewriterElapsedTime = 0f;
        private bool isAnimatingText = false;

        // Current dialogue state
        private DialogueLine currentLine;
        private VoicePlaybackMode currentVoiceMode;
        private float typewriterSpeed = 50f;
        private float punctuationPauseDuration = 0.1f;
        private bool instantTypewriter = false;

        private void Awake()
        {
            InitializeUIElements();
            if (isInitialized && dontDestroyOnLoad)
                DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            TrySubscribeToDialogueEvents();
        }

        private void Start()
        {
            // Second attempt: guaranteed to run after every object's Awake(), so
            // DialogueManager.Instance is guaranteed to be set by now, regardless of
            // Hierarchy/execution order between GameObjects.
            TrySubscribeToDialogueEvents();
        }

        private void OnDisable()
        {
            UnsubscribeFromDialogueEvents();
        }

        private void TrySubscribeToDialogueEvents()
        {
            if (!isInitialized) return;
            if (subscribedToDialogueEvents) return;

            if (DialogueManager.Instance == null)
            {
                // Not an error - Start() will retry this.
                return;
            }

            DialogueManager.Instance.OnLineStarted += HandleLineStarted;
            DialogueManager.Instance.OnLineCompleted += HandleLineCompleted;
            DialogueManager.Instance.OnDialogueInterrupted += HandleDialogueInterrupted;
            DialogueManager.Instance.OnDialogueCompleted += HandleDialogueCompleted;
            subscribedToDialogueEvents = true;
        }

        private void UnsubscribeFromDialogueEvents()
        {
            if (!isInitialized) return;
            if (!subscribedToDialogueEvents) return;
            if (DialogueManager.Instance == null) return;

            DialogueManager.Instance.OnLineStarted -= HandleLineStarted;
            DialogueManager.Instance.OnLineCompleted -= HandleLineCompleted;
            DialogueManager.Instance.OnDialogueInterrupted -= HandleDialogueInterrupted;
            DialogueManager.Instance.OnDialogueCompleted -= HandleDialogueCompleted;
            subscribedToDialogueEvents = false;
        }

        private void Update()
        {
            if (!isInitialized || !isAnimatingText)
                return;

            // Update typewriter animation
            typewriterElapsedTime += Time.deltaTime;
            typewriter.Update(Time.deltaTime);

            // Update displayed text
            dialogueTextLabel.text = typewriter.GetDisplayedText();

            // Check if typewriter animation is complete
            if (typewriter.IsComplete)
            {
                isAnimatingText = false;

                // Natural typewriter completion now correctly notifies DialogueManager so it can
                // transition Typing -> WaitingForInput on its own, instead of only doing so when
                // the player happens to press the advance key while text is still typing.
                if (DialogueManager.Instance != null)
                {
                    DialogueManager.Instance.OnLineTextComplete();
                }
            }
        }

        /// <summary>
        /// Shows the dialogue UI panel.
        /// </summary>
        public void Show()
        {
            if (!isInitialized) return;
            panelRoot.style.display = DisplayStyle.Flex;
        }

        /// <summary>
        /// Hides the dialogue UI panel.
        /// </summary>
        public void Hide()
        {
            if (!isInitialized) return;
            panelRoot.style.display = DisplayStyle.None;
            HideContinueIndicator();
            isAnimatingText = false;
        }

        /// <summary>
        /// Instantly completes the typewriter animation for the current line.
        /// </summary>
        public void CompleteTypewriter()
        {
            if (!isAnimatingText || typewriter == null)
                return;

            typewriter.CompleteInstantly();
            dialogueTextLabel.text = typewriter.GetDisplayedText();
            isAnimatingText = false;
        }

        // ============ Private Helpers ============

        private void InitializeUIElements()
        {
            if (isInitialized) return;

            UIDocument uiDocument = GetComponent<UIDocument>();
            if (uiDocument == null)
            {
                Debug.LogError("[DialogueUIPanel] UIDocument component not found!");
                return;
            }

            documentRoot = uiDocument.rootVisualElement;
            if (documentRoot == null)
            {
                Debug.LogError("[DialogueUIPanel] Failed to get root VisualElement from UIDocument! Check that a Panel Settings asset is assigned on the UIDocument component - without one, rootVisualElement is null and nothing will ever render.");
                return;
            }

            // IMPORTANT: uiDocument.rootVisualElement is Unity's own implicit top-level wrapper -
            // it is NOT the same element as the "DialogueRoot" VisualElement named in the UXML
            // (the one carrying the "dialogue-root" USS class with "display: none" by default).
            // We need to grab that specific named element and toggle IT, otherwise Show()/Hide()
            // silently do nothing because they'd be operating on a different, always-visible wrapper
            // while the actual USS-hidden element never gets touched.
            panelRoot = documentRoot.Q<VisualElement>("DialogueRoot");
            if (panelRoot == null)
            {
                Debug.LogError("[DialogueUIPanel] Could not find a VisualElement named 'DialogueRoot' in the UXML. Check that the root element in DialoguePanel.uxml has name=\"DialogueRoot\", and that the UIDocument's Source Asset is set to DialoguePanel.uxml.");
                return;
            }

            // Get UI element references
            dialoguePanel = documentRoot.Q<VisualElement>("DialoguePanel");
            speakerLabel = documentRoot.Q<Label>("SpeakerLabel");
            dialogueTextLabel = documentRoot.Q<Label>("DialogueText");
            continueIndicator = documentRoot.Q<VisualElement>("ContinueIndicator");

            // Validate all elements exist
            if (dialoguePanel == null || speakerLabel == null || dialogueTextLabel == null || continueIndicator == null)
            {
                Debug.LogError("[DialogueUIPanel] One or more UI elements not found in DialoguePanel.uxml. Check element names: DialoguePanel, SpeakerLabel, DialogueText, ContinueIndicator.");
                return;
            }

            isInitialized = true;

            // Start with dialogue hidden
            Hide();
        }

        private void HandleLineStarted(DialogueLine line, int lineIndex)
        {
            if (!isInitialized) return;

            currentLine = line;
            typewriterSpeed = DialogueManager.Instance.CurrentSequence.TypewriterSpeed;
            instantTypewriter = DialogueManager.Instance.CurrentSequence.InstantTypewriter;
            punctuationPauseDuration = DialogueManager.Instance.CurrentSequence.PunctuationPauseDuration;
            currentVoiceMode = DialogueManager.Instance.CurrentSequence.VoicePlaybackMode;

            // Update speaker label
            speakerLabel.text = line.SpeakerName;

            // Apply importance styling
            DialogueImportance importance = DialogueManager.Instance.GetCurrentLineImportance();
            UpdatePanelImportanceStyle(importance);

            // Initialize typewriter
            typewriter = new TypewriterEffect(
                line.DialogueText,
                typewriterSpeed,
                punctuationPauseDuration,
                instantTypewriter
            );

            // Start text animation
            typewriterElapsedTime = 0f;
            isAnimatingText = true;
            dialogueTextLabel.text = string.Empty;

            // Show panel
            Show();

            // Hide continue indicator initially
            HideContinueIndicator();

            // If typewriter is instant or text is empty, immediately fire completion
            if (typewriter.IsComplete)
            {
                dialogueTextLabel.text = typewriter.GetDisplayedText();
                isAnimatingText = false;
                // DialogueManager will call OnLineTextComplete via its own timing
                DialogueManager.Instance.OnLineTextComplete();
            }
        }

        private void HandleLineCompleted(DialogueLine line)
        {
            if (!isInitialized) return;

            // Show continue indicator
            ShowContinueIndicator();
        }

        private void HandleDialogueInterrupted(DialogueSequence sequence, int lineIndex)
        {
            if (!isInitialized) return;
            Hide();
        }

        private void HandleDialogueCompleted(DialogueSequence sequence)
        {
            if (!isInitialized) return;
            Hide();
        }

        private void ShowContinueIndicator()
        {
            if (continueIndicator != null)
            {
                continueIndicator.AddToClassList("visible");
            }
        }

        private void HideContinueIndicator()
        {
            if (continueIndicator != null)
            {
                continueIndicator.RemoveFromClassList("visible");
            }
        }

        private void UpdatePanelImportanceStyle(DialogueImportance importance)
        {
            if (dialoguePanel == null) return;

            // Remove all importance classes
            dialoguePanel.RemoveFromClassList("important");
            dialoguePanel.RemoveFromClassList("critical");

            // Add appropriate class
            if (importance == DialogueImportance.Important)
            {
                dialoguePanel.AddToClassList("important");
            }
            else if (importance == DialogueImportance.Critical)
            {
                dialoguePanel.AddToClassList("critical");
            }
        }
    }
}
