#if !UNITY_EDITOR_ONLY_COMPILATION
using UnityEngine;

namespace MyGame.Quests
{
    public class QuestObjectiveReporter : MonoBehaviour
    {
        [SerializeField] private QuestObjectiveType objectiveType = QuestObjectiveType.Interact;
        [SerializeField] private string targetId;
        [SerializeField, Min(1)] private int amount = 1;

        public void ReportObjective()
        {
            ReportObjective(targetId);
        }

        public void ReportObjective(string reportedTargetId)
        {
            QuestManager.Instance?.ReportObjective(objectiveType, reportedTargetId, amount);
        }
    }
}
#endif
