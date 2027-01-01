#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using UnityEngine;

namespace MyGame.Quests
{
    public enum QuestActionType
    {
        OfferQuest = 0,
        AcceptQuest = 1,
        CompleteQuest = 2,
        FailQuest = 3,
        TrackQuest = 4,
        ReportObjective = 5,
        CompleteObjective = 6,
        ShowTitleCard = 7,
        ShowTracker = 8,
        HideTracker = 9,
        ResetQuest = 10,
        UntrackQuest = 11
    }

    /// <summary>
    /// One quest-related thing that happens. The same class is used by ModularEventTrigger sequences,
    /// NPC entries/lines, Checkpoints and QuestLocationTriggers, so it behaves identically everywhere.
    /// </summary>
    [Serializable]
    public class QuestAction
    {
        public QuestActionType type = QuestActionType.OfferQuest;
        [Tooltip("The quest this acts on (not needed for Report Objective, Show Title Card, Show/Hide Tracker).")]
        public QuestDefinition quest;

        [Header("Report Objective")]
        public QuestObjectiveType objectiveType = QuestObjectiveType.Custom;
        [Tooltip("Report Objective: the target id the objective waits for.\nComplete Objective: the objective's own Id.")]
        public string targetId;
        [Min(1)] public int amount = 1;

        [Header("Title Card")]
        public TitleCard titleCard;

        public void Execute()
        {
            var manager = QuestManager.Instance;
            bool needsManager = type != QuestActionType.ShowTitleCard && type != QuestActionType.ShowTracker && type != QuestActionType.HideTracker;
            if (needsManager && manager == null)
            {
                Debug.LogWarning($"[QuestAction] {type}: there is no QuestManager in the scene.");
                return;
            }

            string id = quest != null ? quest.Id : null;
            switch (type)
            {
                case QuestActionType.OfferQuest:        if (Need(quest)) manager.OfferQuest(quest); break;
                case QuestActionType.AcceptQuest:
                    if (!Need(quest)) break;
                    manager.OfferQuest(quest);             // make sure it is known (no-op if it already is)
                    manager.AcceptQuest(id);
                    break;
                case QuestActionType.CompleteQuest:     if (Need(quest)) manager.CompleteQuest(id); break;
                case QuestActionType.FailQuest:         if (Need(quest)) manager.FailQuest(id); break;
                case QuestActionType.TrackQuest:        if (Need(quest)) manager.SetTrackedQuest(id); break;
                case QuestActionType.UntrackQuest:      manager.UntrackQuest(); break;
                case QuestActionType.ResetQuest:        if (Need(quest)) manager.ResetQuest(id); break;
                case QuestActionType.ReportObjective:   manager.ReportObjective(objectiveType, targetId, Mathf.Max(1, amount)); break;
                case QuestActionType.CompleteObjective: if (Need(quest)) manager.CompleteObjective(id, targetId); break;
                case QuestActionType.ShowTitleCard:     QuestPresentation.Instance?.PlayCard(titleCard); break;
                case QuestActionType.ShowTracker:       QuestPresentation.Instance?.SetTrackerVisible(true); break;
                case QuestActionType.HideTracker:       QuestPresentation.Instance?.SetTrackerVisible(false); break;
            }
        }

        bool Need(QuestDefinition q)
        {
            if (q != null) return true;
            Debug.LogWarning($"[QuestAction] {type}: no Quest assigned.");
            return false;
        }

        public override string ToString()
        {
            switch (type)
            {
                case QuestActionType.ReportObjective:
                    return $"Report {objectiveType} '{targetId}'";
                case QuestActionType.CompleteObjective:
                    return $"Complete objective '{targetId}'" + (quest != null ? $" of {quest.name}" : "");
                case QuestActionType.ShowTitleCard:
                    return "Show card" + (titleCard != null ? $" {titleCard.name}" : "");
                case QuestActionType.ShowTracker:
                case QuestActionType.HideTracker:
                case QuestActionType.UntrackQuest:
                    return type.ToString();
                default:
                    return $"{type}" + (quest != null ? $": {quest.name}" : "");
            }
        }
    }
}
#endif
