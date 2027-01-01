#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.Interaction;
using MyGame.NPC;

using UnityEngine;

namespace MyGame.Quests
{
    public class QuestNPCBridge : MonoBehaviour
    {
        void OnEnable()
        {
            NPCCharacter.OnAnyEntryCompleted += OnNpcEntryCompleted;
            NPCEventRelay.OnNPCEvent += OnNPCEvent;
            CollectibleItem.OnCollected += OnItemCollected;
        }

        void OnDisable()
        {
            NPCCharacter.OnAnyEntryCompleted -= OnNpcEntryCompleted;
            NPCEventRelay.OnNPCEvent -= OnNPCEvent;
            CollectibleItem.OnCollected -= OnItemCollected;
        }

        static void OnNpcEntryCompleted(NPCCharacter character, NPCEntry entry)
        {
            if (character != null)
                QuestManager.Instance?.ReportObjective(QuestObjectiveType.TalkToNpc, character.CharacterId);
        }

        static void OnNPCEvent(string eventId, NPCCharacter source)
        {
            QuestManager.Instance?.ReportObjective(QuestObjectiveType.DialogueEvent, eventId);
        }

        static void OnItemCollected(string itemId)
        {
            QuestManager.Instance?.ReportObjective(QuestObjectiveType.CollectItem, itemId);
        }
    }
}
#endif
