using UnityEngine;
using FMODUnity;

namespace MyGame.NPC
{
    /// <summary>
    /// Represents a single line of dialogue within a conversation.
    /// This is a serializable data structure with no runtime logic.
    /// 
    /// The DialogueLine includes speaker name, text, optional voice event reference,
    /// and optional line-specific importance override.
    /// 
    /// Line index is automatically determined by position in parent DialogueSequence list.
    /// Do not manually edit indices - reorder items in the Inspector instead.
    /// </summary>
    [System.Serializable]
    public struct DialogueLine
    {
        [Header("Speaker")]
        [Tooltip("Name of the character speaking this line (e.g., 'Night Manager', 'Player').")]
        [SerializeField] private string speakerName;

        [Header("Text")]
        [Tooltip("The dialogue text to display.")]
        [SerializeField, TextArea(2, 4)] private string dialogueText;

        [Header("Voice")]
        [Tooltip("Optional FMOD event to play for this line's voice acting. Leave empty for text-only.")]
        [SerializeField] private EventReference voiceEventReference;

        [Tooltip("If true, use this line's importance override instead of the sequence default.")]
        [SerializeField] private bool overrideImportance;

        [Tooltip("Importance level for this specific line (only used if overrideImportance is true).")]
        [SerializeField] private DialogueImportance lineImportance;

        [Header("Actions")]
        [Tooltip("Things that happen at a specific moment of THIS line: hand over an item right after it, set a flag when it appears, raise an event when the text finishes... Works mid-conversation.")]
        [SerializeField] private System.Collections.Generic.List<DialogueLineAction> lineActions;

        /// <summary>
        /// Constructor for DialogueLine.
        /// </summary>
        public DialogueLine(string speaker, string text, EventReference voiceEvent = default)
        {
            speakerName = speaker;
            dialogueText = text;
            voiceEventReference = voiceEvent;
            overrideImportance = false;
            lineImportance = DialogueImportance.Normal;
            lineActions = null;
        }

        // Properties with backing fields
        public string SpeakerName => speakerName;
        public string DialogueText => dialogueText;
        public EventReference VoiceEventReference => voiceEventReference;
        public bool OverridesImportance => overrideImportance;
        public DialogueImportance LineImportance => lineImportance;
        /// <summary>May be null for lines created in code.</summary>
        public System.Collections.Generic.IReadOnlyList<DialogueLineAction> LineActions => lineActions;

        /// <summary>
        /// Validates this line's data. Used during sequence validation.
        /// </summary>
        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(speakerName) && !string.IsNullOrWhiteSpace(dialogueText);
        }

        /// <summary>
        /// Gets validation error message if invalid. Empty string if valid.
        /// </summary>
        public string GetValidationError()
        {
            if (string.IsNullOrWhiteSpace(speakerName))
                return "Speaker name is empty";
            if (string.IsNullOrWhiteSpace(dialogueText))
                return "Dialogue text is empty";
            return string.Empty;
        }
    }
}
