#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using System.Collections.Generic;

namespace MyGame.Quests
{
    public enum QuestStatus
    {
        Available,
        Active,
        Completed,
        Failed
    }

    [Serializable]
    public class QuestObjectiveProgress
    {
        public string objectiveId;
        public int progress;
    }

    [Serializable]
    public class QuestProgressData
    {
        public string questId;
        public QuestStatus status;
        public List<QuestObjectiveProgress> objectives = new List<QuestObjectiveProgress>();
    }

    [Serializable]
    public class QuestProgressSaveData
    {
        public string trackedQuestId;
        public List<QuestProgressData> quests = new List<QuestProgressData>();
    }
}
#endif
