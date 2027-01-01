using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MyGame.NPC
{
    public enum NPCRepeatMode
    {
        /// <summary>Can be played every time it is the best eligible entry.</summary>
        Repeatable = 0,
        /// <summary>Once consumed, never selected again (unless reset).</summary>
        Once = 1
    }

    public enum NPCConsumeOn
    {
        /// <summary>Counts as played the moment it starts (even if the player exits early).</summary>
        Started = 0,
        /// <summary>Counts as played only if the sequence finishes. Interrupted = can be replayed.</summary>
        Completed = 1
    }

    /// <summary>
    /// One "thing this character can say", plus WHEN they say it and WHAT happens because of it.
    /// A character holds many of these; each interaction the best eligible one is played.
    ///
    /// Selection rule: enabled + not consumed + all conditions pass -> highest Priority wins.
    /// Ties: the entry added most recently (later in the list) wins.
    /// </summary>
    [Serializable]
    public class NPCEntry
    {
        [Header("Identity")]
        [Tooltip("Unique per character. Used by events/saves to enable, disable, add or reset this entry. Auto-filled if left blank.")]
        [SerializeField] private string entryId;
        [Tooltip("Editor-only note for yourself, e.g. 'After power is restored'.")]
        [SerializeField] private string note;

        [Header("Content")]
        [SerializeField] private DialogueSequence sequence;
        [Tooltip("Overrides the interact prompt while this entry is the one that would play. Blank = character default.")]
        [SerializeField] private string promptOverride;

        [Header("Selection")]
        [Tooltip("Higher wins when several entries are eligible. Suggested: 0 = idle chatter, 10 = story beats, 100 = urgent.")]
        [SerializeField] private int priority = 0;
        [Tooltip("If false, the entry is dormant until something enables it (an event, another entry's 'Enable Entries', or code).")]
        [SerializeField] private bool startsEnabled = true;
        [SerializeField] private NPCRepeatMode repeatMode = NPCRepeatMode.Repeatable;
        [SerializeField] private NPCConsumeOn consumeOn = NPCConsumeOn.Completed;
        [Tooltip("ALL must pass for this entry to be eligible.")]
        [SerializeField] private List<NPCCondition> conditions = new List<NPCCondition>();

        [Header("On Start")]
        [Tooltip("Run when this entry's dialogue begins.")]
        [SerializeField] private List<NPCAction> onStartActions = new List<NPCAction>();
        [SerializeField] private UnityEvent onStarted;

        [Header("On Complete")]
        [Tooltip("Run when the sequence finishes. Give/take items, set flags, enable follow-up entries, raise events...")]
        [SerializeField] private List<NPCAction> onCompleteActions = new List<NPCAction>();
        [SerializeField] private UnityEvent onCompleted;

        [Header("On Interrupted")]
        [SerializeField] private List<NPCAction> onInterruptedActions = new List<NPCAction>();
        [SerializeField] private UnityEvent onInterrupted;

        // Tip: actions that should happen MID-conversation (e.g. "hand over the key right after this line")
        // go on the individual DialogueLine inside the DialogueSequence, not here.

        public string EntryId => entryId;
        public string Note => note;
        public DialogueSequence Sequence => sequence;
        public string PromptOverride => promptOverride;
        public int Priority => priority;
        public bool StartsEnabled => startsEnabled;
        public NPCRepeatMode RepeatMode => repeatMode;
        public NPCConsumeOn ConsumeOn => consumeOn;
        public IReadOnlyList<NPCCondition> Conditions => conditions;
        public IReadOnlyList<NPCAction> OnStartActions => onStartActions;
        public UnityEvent OnStarted => onStarted;
        public IReadOnlyList<NPCAction> OnCompleteActions => onCompleteActions;
        public UnityEvent OnCompleted => onCompleted;
        public IReadOnlyList<NPCAction> OnInterruptedActions => onInterruptedActions;
        public UnityEvent OnInterrupted => onInterrupted;

        public NPCEntry() { }

        /// <summary>Code-side constructor for entries created at runtime.</summary>
        public NPCEntry(string id, DialogueSequence sequence, int priority = 0,
                             NPCRepeatMode repeatMode = NPCRepeatMode.Repeatable,
                             params NPCCondition[] conditions)
        {
            entryId = id;
            this.sequence = sequence;
            this.priority = priority;
            this.repeatMode = repeatMode;
            if (conditions != null) this.conditions.AddRange(conditions);
        }

        public bool ConditionsMet()
        {
            for (int i = 0; i < conditions.Count; i++)
                if (conditions[i] != null && !conditions[i].Evaluate())
                    return false;
            return true;
        }

        /// <summary>Gives the entry a unique ID if it has none. Called from OnValidate in the editor.</summary>
        public void EnsureId()
        {
            if (string.IsNullOrWhiteSpace(entryId))
                entryId = "entry_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }
    }
}
