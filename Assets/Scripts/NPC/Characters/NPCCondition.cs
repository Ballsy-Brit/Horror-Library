using System;
using UnityEngine;
using MyGame.Quests;
using MyGame.Player;

namespace MyGame.NPC
{
    public enum NPCConditionType
    {
        // ---- Story flags ----
        FlagSet = 0,
        FlagNotSet = 1,
        IntEquals = 2,
        IntNotEquals = 3,
        IntGreaterOrEqual = 4,
        IntLessThan = 5,

        // ---- Player inventory ----
        PlayerHasItem = 6,
        PlayerLacksItem = 7,
        /// <summary>True if the item could be added (already owned, or a free slot exists). Use for "give" entries.</summary>
        PlayerHasSpaceForItem = 8,

        // ---- Quests ----
        /// <summary>Checks a quest's state (not started, active, completed, objective done...). See QuestCondition.</summary>
        QuestState = 9
    }

    /// <summary>
    /// A single requirement for a dialogue/bark entry to be eligible. ALL of an entry's conditions must pass.
    /// Reads NPCFlags for flag types and PlayerInventory for item types.
    /// </summary>
    [Serializable]
    public class NPCCondition
    {
        [SerializeField] private string key;
        [SerializeField] private NPCConditionType type = NPCConditionType.FlagSet;
        [Tooltip("Comparison value. Only used by the Int... types.")]
        [SerializeField] private int value = 1;
        [Tooltip("Only used by the Player... item types.")]
        [SerializeField] private ItemData item;

        [Tooltip("Only used by QuestState.")]
        [SerializeField] private QuestCondition questCondition = new QuestCondition();

        public string Key => key;
        public NPCConditionType Type => type;
        public int Value => value;
        public ItemData Item => item;

        public NPCCondition() { }

        public NPCCondition(string key, NPCConditionType type = NPCConditionType.FlagSet, int value = 1)
        {
            this.key = key;
            this.type = type;
            this.value = value;
        }

        public NPCCondition(ItemData item, NPCConditionType type = NPCConditionType.PlayerHasItem)
        {
            this.item = item;
            this.type = type;
        }

        public bool Evaluate()
        {
            switch (type)
            {
                case NPCConditionType.FlagSet:           return NPCFlags.Get(key) != 0;
                case NPCConditionType.FlagNotSet:        return NPCFlags.Get(key) == 0;
                case NPCConditionType.IntEquals:         return NPCFlags.Get(key) == value;
                case NPCConditionType.IntNotEquals:      return NPCFlags.Get(key) != value;
                case NPCConditionType.IntGreaterOrEqual: return NPCFlags.Get(key) >= value;
                case NPCConditionType.IntLessThan:       return NPCFlags.Get(key) < value;

                case NPCConditionType.QuestState:             return questCondition != null && questCondition.Evaluate();

                case NPCConditionType.PlayerHasItem:
                case NPCConditionType.PlayerLacksItem:
                case NPCConditionType.PlayerHasSpaceForItem:
                    return EvaluateItem();

                default: return false;
            }
        }

        private bool EvaluateItem()
        {
            PlayerInventory inventory = PlayerInventory.Instance;
            if (item == null)
            {
                Debug.LogWarning("[NPCCondition] Item condition has no ItemData assigned - treated as failed.");
                return false;
            }

            switch (type)
            {
                case NPCConditionType.PlayerHasItem:
                    return inventory != null && inventory.HasItem(item.DisplayName);
                case NPCConditionType.PlayerLacksItem:
                    return inventory == null || !inventory.HasItem(item.DisplayName);
                case NPCConditionType.PlayerHasSpaceForItem:
                    return inventory != null && inventory.HasSpaceFor(item.DisplayName);
                default:
                    return false;
            }
        }

        public override string ToString()
        {
            if (type == NPCConditionType.QuestState) return questCondition != null ? questCondition.ToString() : "QuestState";

            bool isItem = type >= NPCConditionType.PlayerHasItem;
            return isItem
                ? $"{type} '{(item != null ? item.DisplayName : "NONE")}'"
                : $"{key} {type} {value} (current {NPCFlags.Get(key)})";
        }
    }
}
