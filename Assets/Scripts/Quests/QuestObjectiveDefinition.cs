#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using UnityEngine;

namespace MyGame.Quests
{
    // New values are APPENDED so existing assets keep their meaning.
    public enum QuestObjectiveType
    {
        CollectItem,
        Interact,
        VisitLocation,
        TalkToNpc,
        DialogueEvent,
        Checkpoint,
        Custom
    }

    [Serializable]
    public class QuestObjectiveDefinition
    {
        [Tooltip("Unique inside this quest, e.g. 'find_key'. Auto-filled if blank.")]
        [SerializeField] private string id;
        [SerializeField] private QuestObjectiveType type;
        [Tooltip("What must be reported: item name, location id, NPC character id, dialogue event id, checkpoint id...")]
        [SerializeField] private string targetId;
        [Tooltip("What the player sees, e.g. 'Find a way into the west wing'.")]
        [SerializeField, TextArea(1, 3)] private string description;
        [SerializeField, Min(1)] private int requiredCount = 1;

        [Header("Options")]
        [Tooltip("Doesn't have to be finished for the quest to complete.")]
        [SerializeField] private bool optional = false;
        [Tooltip("Show this objective in the tracker.")]
        [SerializeField] private bool showInTracker = true;

        [Header("Map (optional)")]
        [SerializeField] private bool showOnMap = false;
        [Tooltip("Matches a QuestMarkerAnchor in the scene. Your map reads these through QuestMapChannel.")]
        [SerializeField] private string mapMarkerId;

        public string Id => id;
        public QuestObjectiveType Type => type;
        public string TargetId => targetId;
        public string Description => description;
        public int RequiredCount => Mathf.Max(1, requiredCount);
        public bool Optional => optional;
        public bool ShowInTracker => showInTracker;
        public bool ShowOnMap => showOnMap;
        public string MapMarkerId => mapMarkerId;

        internal void EnsureId(int index)
        {
            if (string.IsNullOrWhiteSpace(id)) id = "objective_" + (index + 1);
        }

        /// <summary>Text for the HUD/journal, with a counter when more than one is required.</summary>
        public string Format(int progress, bool showCount)
        {
            string text = string.IsNullOrWhiteSpace(description) ? targetId : description;
            if (showCount && RequiredCount > 1) text += $" ({Mathf.Min(progress, RequiredCount)}/{RequiredCount})";
            return text;
        }
    }
}
#endif
