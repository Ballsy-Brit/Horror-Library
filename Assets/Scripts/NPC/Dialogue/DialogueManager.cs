using UnityEngine;
using System;

namespace MyGame.NPC
{
    /// <summary>
    /// Central dialogue manager and state machine.
    /// Handles dialogue flow, progression, and event broadcasting.
    /// 
    /// Designed as a singleton for ease of access from UI, input handlers, and other systems.
    /// However, the API is simple enough to be wrapped by a non-singleton accessor if needed.
    /// 
    /// Responsibilities:
    /// - Managing dialogue state transitions
    /// - Tracking current sequence and line index
    /// - Triggering events for subscribers (UI, camera, audio, player control)
    /// - Exposing clean public APIs for dialogue progression
    /// - NOT directly handling UI rendering, audio playback, camera movement, or player control
    ///   (those are delegated to separate components via events/adapter interfaces)
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        [Header("Configuration")]
        [SerializeField] private bool dontDestroyOnLoad = true;

        // Current state
        private DialogueState currentState = DialogueState.Inactive;
        private DialogueSequence currentSequence;
        private int currentLineIndex = -1;

        /// <summary>
        /// Event fired when a dialogue sequence starts.
        /// Parameter: the DialogueSequence that started.
        /// </summary>
        public event Action<DialogueSequence> OnDialogueStarted;

        /// <summary>
        /// Event fired when a new line begins display.
        /// Parameter: the DialogueLine being shown, and its index in the sequence.
        /// </summary>
        public event Action<DialogueLine, int> OnLineStarted;

        /// <summary>
        /// Event fired when a line's text has fully typed out.
        /// Parameter: the DialogueLine that completed typing.
        /// </summary>
        public event Action<DialogueLine> OnLineCompleted;

        /// <summary>
        /// Event fired when the player advances past a line (it was fully shown and is now being left).
        /// Parameter: the DialogueLine being left, and its index. Not fired if the dialogue is interrupted.
        /// </summary>
        public event Action<DialogueLine, int> OnLineFinished;

        /// <summary>
        /// Event fired when the entire dialogue sequence completes naturally.
        /// Parameter: the DialogueSequence that finished.
        /// </summary>
        public event Action<DialogueSequence> OnDialogueCompleted;

        /// <summary>
        /// Event fired when dialogue is interrupted (player exits, external cancel, etc).
        /// Parameter: the DialogueSequence that was interrupted, and the line it was on.
        /// </summary>
        public event Action<DialogueSequence, int> OnDialogueInterrupted;

        // Public query properties
        public DialogueState CurrentState => currentState;
        public DialogueSequence CurrentSequence => currentSequence;
        public int CurrentLineIndex => currentLineIndex;
        public bool IsDialogueActive => currentState != DialogueState.Inactive && currentState != DialogueState.Ending;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (dontDestroyOnLoad)
                    DontDestroyOnLoad(gameObject);
            }
            else
            {
                Debug.LogWarning("[DialogueManager] Multiple instances detected. Destroying duplicate.");
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Starts a new dialogue sequence.
        /// If a dialogue is already active, it will be interrupted first.
        /// </summary>
        public bool StartDialogue(DialogueSequence sequence)
        {
            if (sequence == null)
            {
                Debug.LogError("[DialogueManager] Cannot start dialogue with null sequence!");
                return false;
            }

            // Validate sequence
            if (!sequence.ValidateSequence(out string validationError))
            {
                Debug.LogError($"[DialogueManager] Dialogue validation failed: {validationError}");
                return false;
            }

            // Interrupt any active dialogue
            if (IsDialogueActive)
            {
                InterruptDialogue();
            }

            // Initialize new dialogue
            currentSequence = sequence;
            currentLineIndex = 0;
            SetState(DialogueState.Starting);

            // Fire started event
            OnDialogueStarted?.Invoke(currentSequence);

            // Begin showing first line
            BeginNextLine();

            return true;
        }

        /// <summary>
        /// Advances to the next line in the sequence.
        /// If on the last line, this will end the dialogue.
        /// </summary>
        public void AdvanceToNextLine()
        {
            if (!IsDialogueActive)
            {
                Debug.LogWarning("[DialogueManager] Cannot advance when dialogue is not active.");
                return;
            }

            // Let the line that is being left run its "Line End" actions (item hand-overs, flags, events).
            if (currentSequence.TryGetLine(currentLineIndex, out DialogueLine finishedLine))
            {
                OnLineFinished?.Invoke(finishedLine, currentLineIndex);
                NPCActionRunner.RunLineActions(finishedLine, DialogueActionTiming.LineEnd);
            }

            // Move to next line
            currentLineIndex++;

            // Check if sequence is complete
            if (currentLineIndex >= currentSequence.LineCount)
            {
                EndDialogue();
            }
            else
            {
                BeginNextLine();
            }
        }

        /// <summary>
        /// Forcibly stops the current dialogue without firing completion event.
        /// Used when player exits or external systems cancel dialogue.
        /// </summary>
        public void InterruptDialogue()
        {
            if (currentState == DialogueState.Inactive)
                return;

            int lastLineIndex = currentLineIndex;
            DialogueSequence lastSequence = currentSequence;

            ResetState();
            SetState(DialogueState.Ending);

            OnDialogueInterrupted?.Invoke(lastSequence, lastLineIndex);

            SetState(DialogueState.Inactive);
        }

        /// <summary>
        /// Marks the current line as fully displayed.
        /// Called by UI/typewriter effect when text is complete.
        /// Transitions from Typing to WaitingForInput state.
        /// </summary>
        public void OnLineTextComplete()
        {
            if (currentState == DialogueState.Typing)
            {
                SetState(DialogueState.WaitingForInput);
                DialogueLine completedLine = currentSequence.DialogueLines[currentLineIndex];
                OnLineCompleted?.Invoke(completedLine);
                NPCActionRunner.RunLineActions(completedLine, DialogueActionTiming.TextComplete);
            }
        }

        /// <summary>
        /// Gets the effective importance level for the current line.
        /// </summary>
        public DialogueImportance GetCurrentLineImportance()
        {
            if (currentSequence == null || currentLineIndex < 0)
                return DialogueImportance.Normal;

            return currentSequence.GetLineImportance(currentLineIndex);
        }

        /// <summary>
        /// Gets the effective importance level for a specific line in the current sequence.
        /// </summary>
        public DialogueImportance GetLineImportance(int lineIndex)
        {
            if (currentSequence == null)
                return DialogueImportance.Normal;

            return currentSequence.GetLineImportance(lineIndex);
        }

        /// <summary>
        /// Gets the current dialogue line being shown.
        /// Returns false if no dialogue is active or index is out of bounds.
        /// </summary>
        public bool TryGetCurrentLine(out DialogueLine line)
        {
            line = default;

            if (currentSequence == null || currentLineIndex < 0)
                return false;

            return currentSequence.TryGetLine(currentLineIndex, out line);
        }

        // ============ Private Helpers ============

        private void BeginNextLine()
        {
            if (!currentSequence.TryGetLine(currentLineIndex, out DialogueLine line))
            {
                Debug.LogError($"[DialogueManager] Invalid line index {currentLineIndex}");
                EndDialogue();
                return;
            }

            SetState(DialogueState.ShowingLine);
            SetState(DialogueState.Typing);

            // Fire line started event
            OnLineStarted?.Invoke(line, currentLineIndex);
            NPCActionRunner.RunLineActions(line, DialogueActionTiming.LineStart);
        }

        private void EndDialogue()
        {
            if (currentSequence == null)
                return;

            SetState(DialogueState.Ending);
            DialogueSequence completedSequence = currentSequence;

            ResetState();

            OnDialogueCompleted?.Invoke(completedSequence);
            SetState(DialogueState.Inactive);
        }

        private void SetState(DialogueState newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
        }

        private void ResetState()
        {
            currentSequence = null;
            currentLineIndex = -1;
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            // Display current dialogue info in inspector for debugging
        }
    #endif
    }
}
