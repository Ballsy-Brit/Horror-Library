using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.NPC
{
    /// <summary>
    /// "While these conditions hold, this NPC barks lines from this set." Same selection model as
    /// NPCEntry: enabled + conditions pass -> highest priority wins (ties: latest wins).
    /// Swap what an NPC mutters as the story moves on by gating entries on flags/items or enabling them
    /// from events.
    /// </summary>
    [Serializable]
    public class BarkEntry
    {
        [Tooltip("Unique per character. Used by events to enable/disable or force this bark. Auto-filled if blank.")]
        [SerializeField] private string entryId;
        [Tooltip("Editor-only note.")]
        [SerializeField] private string note;

        [SerializeField] private BarkSet barkSet;
        [SerializeField] private int priority = 0;
        [SerializeField] private bool startsEnabled = true;
        [Tooltip("Once this entry has barked a line, it is never used again.")]
        [SerializeField] private bool once = false;
        [Tooltip("ALL must pass.")]
        [SerializeField] private List<NPCCondition> conditions = new List<NPCCondition>();

        public string EntryId => entryId;
        public string Note => note;
        public BarkSet BarkSet => barkSet;
        public int Priority => priority;
        public bool StartsEnabled => startsEnabled;
        public bool Once => once;
        public IReadOnlyList<NPCCondition> Conditions => conditions;

        public bool ConditionsMet()
        {
            for (int i = 0; i < conditions.Count; i++)
                if (conditions[i] != null && !conditions[i].Evaluate())
                    return false;
            return true;
        }

        public void EnsureId()
        {
            if (string.IsNullOrWhiteSpace(entryId))
                entryId = "bark_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }
    }
}
