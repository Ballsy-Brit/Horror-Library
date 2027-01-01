using UnityEngine;
using System.Collections.Generic;

namespace MyGame.NPC
{
    /// <summary>
    /// Enum for controlling voice playback behavior during dialogue lines.
    /// </summary>
    public enum VoicePlaybackMode
    {
        /// <summary>
        /// Voice line plays to completion. Dialogue waits for voice completion before allowing advance.
        /// </summary>
        Complete = 0,

        /// <summary>
        /// Player can advance to the next line at any time, interrupting voice playback.
        /// </summary>
        Interruptible = 1
    }

    /// <summary>
    /// A complete dialogue sequence ScriptableObject containing an ordered list of dialogue lines.
    /// 
    /// This is the primary dialogue content container. Create new instances via:
    /// Create > Game > Dialogue > Dialogue Sequence
    /// 
    /// Configure all dialogue content through the Inspector - no code editing required.
    /// 
    /// Supports:
    /// - Multiple speakers
    /// - Optional voice event references (FMOD)
    /// - Configurable voice playback behavior (Complete vs. Interruptible)
    /// - Default and line-specific dialogue importance levels
    /// - Typewriter effect configuration
    /// - Per-sequence customization
    /// </summary>
    [CreateAssetMenu(fileName = "Dialogue_New", menuName = "Game/Dialogue/Dialogue Sequence", order = 1)]
    public class DialogueSequence : ScriptableObject
    {
        [Header("Sequence Info")]
        [SerializeField] private string sequenceName = "New Dialogue";
        [Tooltip("Optional description of this dialogue - useful for organizing sequences. Not shown in-game.")]
        [SerializeField, TextArea(2, 3)] private string sequenceDescription;

        [Header("Dialogue Lines")]
        [Tooltip("Ordered list of dialogue lines. Edit, reorder, and expand in the Inspector.")]
        [SerializeField] private List<DialogueLine> dialogueLines = new List<DialogueLine>();

        [Header("Importance & Behavior")]
        [Tooltip("Default importance level for all lines (can be overridden per-line).")]
        [SerializeField] private DialogueImportance defaultImportance = DialogueImportance.Normal;

        [Tooltip("Whether player can exit dialogue (skip, press Escape). Overridden by Critical importance.")]
        [SerializeField] private bool allowPlayerExit = true;

        [Header("Voice Playback")]
        [Tooltip("How voice lines behave during dialogue progression.")]
        [SerializeField] private VoicePlaybackMode voicePlaybackMode = VoicePlaybackMode.Complete;

        [Tooltip("If true, voice is stopped when player advances to next line (only applies if VoicePlaybackMode is Interruptible).")]
        [SerializeField] private bool stopVoiceOnAdvance = true;

        [Header("Typewriter Effect")]
        [Tooltip("Speed of typewriter effect in characters per second.")]
        [SerializeField] private float typewriterSpeed = 50f;

        [Tooltip("If true, text appears instantly (typewriter effect disabled).")]
        [SerializeField] private bool instantTypewriter = false;

        [Tooltip("Pause duration (in seconds) after punctuation marks (. ! ?).")]
        [SerializeField] private float punctuationPauseDuration = 0.1f;

        // Getters
        public string SequenceName => sequenceName;
        public string SequenceDescription => sequenceDescription;
        public List<DialogueLine> DialogueLines => dialogueLines;
        public DialogueImportance DefaultImportance => defaultImportance;
        public bool AllowPlayerExit => allowPlayerExit;
        public VoicePlaybackMode VoicePlaybackMode => voicePlaybackMode;
        public bool StopVoiceOnAdvance => stopVoiceOnAdvance;
        public float TypewriterSpeed => typewriterSpeed;
        public bool InstantTypewriter => instantTypewriter;
        public float PunctuationPauseDuration => punctuationPauseDuration;

        /// <summary>
        /// Gets the number of dialogue lines in this sequence.
        /// </summary>
        public int LineCount => dialogueLines.Count;

        /// <summary>
        /// Gets a specific dialogue line by index.
        /// Returns false if index is out of bounds.
        /// </summary>
        public bool TryGetLine(int index, out DialogueLine line)
        {
            line = default;
            if (index < 0 || index >= dialogueLines.Count)
                return false;

            line = dialogueLines[index];
            return true;
        }

        /// <summary>
        /// Gets the effective importance level for a specific line.
        /// Considers line-specific override and defaults to sequence default.
        /// </summary>
        public DialogueImportance GetLineImportance(int lineIndex)
        {
            if (!TryGetLine(lineIndex, out DialogueLine line))
                return defaultImportance;

            return line.OverridesImportance ? line.LineImportance : defaultImportance;
        }

        /// <summary>
        /// Validates all lines in the sequence.
        /// Returns true if all lines are valid.
        /// </summary>
        public bool ValidateSequence(out string validationError)
        {
            validationError = string.Empty;

            if (dialogueLines.Count == 0)
            {
                validationError = "Dialogue sequence has no lines!";
                return false;
            }

            for (int i = 0; i < dialogueLines.Count; i++)
            {
                if (!dialogueLines[i].IsValid())
                {
                    validationError = $"Line {i}: {dialogueLines[i].GetValidationError()}";
                    return false;
                }
            }

            return true;
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            // Clamp typewriter speed to reasonable range
            if (typewriterSpeed < 1f) typewriterSpeed = 1f;
            if (typewriterSpeed > 200f) typewriterSpeed = 200f;

            // Clamp punctuation pause
            if (punctuationPauseDuration < 0f) punctuationPauseDuration = 0f;
            if (punctuationPauseDuration > 2f) punctuationPauseDuration = 2f;

            // Ensure importance is compatible with exit behavior
            if (defaultImportance == DialogueImportance.Critical)
            {
                allowPlayerExit = false;
            }
        }
    #endif
    }
}
