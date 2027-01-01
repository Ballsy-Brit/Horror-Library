#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.NPC;

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace MyGame.Quests
{
    public enum QuestCategory { Main, Side, Other }
    public enum ObjectiveOrder { Parallel, Sequential }
    public enum TrackOnAccept { IfNothingTracked, Always, Never }

    [CreateAssetMenu(fileName = "Quest_New", menuName = "Practice3D/Quests/Quest Definition")]
    public class QuestDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Unique, permanent id (saved). Auto-filled from the asset name if blank.")]
        [SerializeField] private string id;
        [SerializeField] private string title;
        [SerializeField, TextArea(3, 8)] private string description;
        [Tooltip("Optional extra guidance shown in the tracker/journal, e.g. 'Check the reception desk drawers.'")]
        [SerializeField, TextArea(2, 5)] private string extraInstructions;
        [SerializeField] private QuestCategory category = QuestCategory.Main;
        [SerializeField] private bool showInJournal = true;

        [Header("Objectives")]
        [Tooltip("Parallel: any objective can progress in any order. Sequential: one at a time, top to bottom (only the current one is shown).")]
        [SerializeField] private ObjectiveOrder objectiveOrder = ObjectiveOrder.Parallel;
        [SerializeField] private List<QuestObjectiveDefinition> objectives = new List<QuestObjectiveDefinition>();

        [Header("Start Behaviour")]
        [Tooltip("When an NPC/trigger offers this quest it is accepted straight away.")]
        [SerializeField] private bool autoAccept = true;
        [SerializeField] private TrackOnAccept trackOnAccept = TrackOnAccept.Always;

        [Header("Presentation Overrides (optional)")]
        [Tooltip("Empty = the card from the Presentation Settings.")]
        [FormerlySerializedAs("introduction")]
        [SerializeField] private TitleCard startedCardOverride;
        [SerializeField] private TitleCard completedCardOverride;
        [SerializeField] private TitleCard failedCardOverride;
        [Tooltip("Never show an announcement for this quest (it still appears in the tracker/journal).")]
        [SerializeField] private bool silent = false;

        [Header("Outcomes (same actions NPCs use: give items, set flags, raise events, change dialogue...)")]
        [SerializeField] private List<NPCAction> onAcceptActions = new List<NPCAction>();
        [SerializeField] private List<NPCAction> onCompleteActions = new List<NPCAction>();
        [SerializeField] private List<NPCAction> onFailActions = new List<NPCAction>();

        public string Id => id;
        public string Title => title;
        public string Description => description;
        public string ExtraInstructions => extraInstructions;
        public QuestCategory Category => category;
        public bool ShowInJournal => showInJournal;
        public ObjectiveOrder Order => objectiveOrder;
        public IReadOnlyList<QuestObjectiveDefinition> Objectives => objectives;
        public bool AutoAccept => autoAccept;
        public TrackOnAccept TrackBehaviour => trackOnAccept;
        public TitleCard StartedCardOverride => startedCardOverride;
        public TitleCard CompletedCardOverride => completedCardOverride;
        public TitleCard FailedCardOverride => failedCardOverride;
        public bool Silent => silent;
        public IReadOnlyList<NPCAction> OnAcceptActions => onAcceptActions;
        public IReadOnlyList<NPCAction> OnCompleteActions => onCompleteActions;
        public IReadOnlyList<NPCAction> OnFailActions => onFailActions;

#if UNITY_EDITOR
        void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id)) id = name.Replace(" ", "_").ToLowerInvariant();
            for (int i = 0; i < objectives.Count; i++) objectives[i]?.EnsureId(i);
        }
#endif
    }
}
#endif
