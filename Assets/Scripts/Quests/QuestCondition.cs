#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using UnityEngine;

namespace MyGame.Quests
{
    public enum QuestConditionType
    {
        NotStarted = 0,
        Available = 1,
        Active = 2,
        Completed = 3,
        Failed = 4,
        ObjectiveComplete = 5,
        ObjectiveNotComplete = 6,
        IsTracked = 7
    }

    /// <summary>A requirement about a quest's state. Used by NPC entries (type 'QuestState') so NPCs react to quests.</summary>
    [Serializable]
    public class QuestCondition
    {
        public QuestConditionType type = QuestConditionType.Active;
        public QuestDefinition quest;
        [Tooltip("Only for Objective types: the objective's Id.")]
        public string objectiveId;

        public bool Evaluate()
        {
            if (quest == null)
            {
                Debug.LogWarning("[QuestCondition] No quest assigned - treated as failed.");
                return false;
            }

            var manager = QuestManager.Instance;
            QuestStatus? status = manager != null ? manager.GetStatus(quest.Id) : null;

            switch (type)
            {
                case QuestConditionType.NotStarted:           return status == null;
                case QuestConditionType.Available:            return status == QuestStatus.Available;
                case QuestConditionType.Active:               return status == QuestStatus.Active;
                case QuestConditionType.Completed:            return status == QuestStatus.Completed;
                case QuestConditionType.Failed:               return status == QuestStatus.Failed;
                case QuestConditionType.ObjectiveComplete:    return manager != null && manager.IsObjectiveComplete(quest.Id, objectiveId);
                case QuestConditionType.ObjectiveNotComplete: return manager == null || !manager.IsObjectiveComplete(quest.Id, objectiveId);
                case QuestConditionType.IsTracked:            return manager != null && manager.TrackedQuestId == quest.Id;
                default: return false;
            }
        }

        public override string ToString() => $"Quest {(quest != null ? quest.name : "NONE")} {type}" +
            (type == QuestConditionType.ObjectiveComplete || type == QuestConditionType.ObjectiveNotComplete ? $" '{objectiveId}'" : "");
    }
}
#endif
