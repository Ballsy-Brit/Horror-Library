using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Player
{
    public class PlayerInventory : MonoBehaviour
    {
        /// <summary>The inventory of the player in the current scene (set in Awake).</summary>
        public static PlayerInventory Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        [Serializable]
        public class InventoryItem
        {
            public string itemName;
            [Tooltip("-1 means infinite uses.")]
            public int usageCount;
            [Tooltip("Optional. Gives the inventory screen an icon, description and 3D preview.")]
            public ItemData data;

            public InventoryItem(string name, int uses, ItemData data = null)
            {
                itemName = name;
                usageCount = uses;
                this.data = data;
            }
        }

        [Header("Capacity (a stat: upgrades raise it permanently)")]
        [SerializeField, Min(1)] private int baseMaxSlots = 8;
        [Tooltip("Permanent extra slots from upgrade pickups. Your stat/save system sets this with SetBonusSlots().")]
        [SerializeField, Min(0)] private int bonusSlots = 0;

        [Header("Current Inventory")]
        [SerializeField] private List<InventoryItem> items = new List<InventoryItem>();

        /// <summary>Raised after any change: items added/removed/used or capacity changed. The inventory screen listens to it.</summary>
        public event Action Changed;

        public int MaxSlots => baseMaxSlots + bonusSlots;
        public int BonusSlots => bonusSlots;
        /// <summary>Slots in use (one per distinct item; the usage count is the "stack").</summary>
        public int Count => items.Count;
        public bool IsFull => items.Count >= MaxSlots;
        public IReadOnlyList<InventoryItem> Items => items;

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ capacity

        /// <summary>Permanently adds (or removes) slots. Call from upgrade pickups / your stat system.</summary>
        public void AddMaxSlots(int amount)
        {
            SetBonusSlots(bonusSlots + amount);
        }

        public void SetBonusSlots(int value)
        {
            value = Mathf.Max(0, value);
            if (value == bonusSlots) return;
            bonusSlots = value;
            Changed?.Invoke();
        }

        /// <summary>True if the item can be added: it is already owned (it just stacks) or a slot is free.</summary>
        public bool HasSpaceFor(string itemName)
        {
            return !IsFull || HasItem(itemName);
        }

        // ------------------------------------------------------------------ add / query / use

        /// <summary>Adds an item with its data (icon, description, preview). Returns false if the inventory is full.</summary>
        public bool AddItem(ItemData item, int uses = 1)
        {
            if (item == null) { Debug.LogWarning("[Inventory] AddItem called with a null ItemData."); return false; }
            return AddInternal(item.DisplayName, uses, item);
        }

        /// <summary>
        /// Adds an item by name only (legacy). It works, but the screen cannot show an icon for it.
        /// Returns false if the inventory is full.
        /// </summary>
        public bool AddItem(string itemName, int uses = 1)
        {
            return AddInternal(itemName, uses, null);
        }

        private bool AddInternal(string itemName, int uses, ItemData data)
        {
            InventoryItem existingItem = items.Find(i => i.itemName == itemName);
            if (existingItem != null)
            {
                if (existingItem.usageCount != -1 && uses != -1)
                {
                    existingItem.usageCount += uses;
                }
                else if (uses == -1)
                {
                    existingItem.usageCount = -1; // Upgrade to infinite uses if picked up an infinite version
                }
                if (existingItem.data == null) existingItem.data = data;
            }
            else
            {
                if (IsFull)
                {
                    Debug.Log($"Inventory full ({Count}/{MaxSlots}). Could not add {itemName}.");
                    return false;
                }
                items.Add(new InventoryItem(itemName, uses, data));
            }

            Debug.Log($"Added {itemName} to inventory. Uses: {(uses == -1 ? "Infinite" : uses.ToString())}");
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Checks if the player possesses the item.
        /// </summary>
        public bool HasItem(string itemName)
        {
            return items.Exists(i => i.itemName == itemName);
        }

        /// <summary>
        /// Attempts to use an item. Decreases usage count if not infinite, and removes it if completely consumed.
        /// </summary>
        public bool TryUseItem(string itemName)
        {
            InventoryItem item = items.Find(i => i.itemName == itemName);

            if (item != null)
            {
                if (item.usageCount > 0)
                {
                    item.usageCount--;
                    Debug.Log($"Used {itemName}. Remaining uses: {item.usageCount}");

                    if (item.usageCount == 0)
                    {
                        items.Remove(item);
                        Debug.Log($"{itemName} broke/depleted and was removed from inventory.");
                    }
                }
                else if (item.usageCount == -1)
                {
                    Debug.Log($"Used {itemName}. It has infinite uses remaining.");
                }
                Changed?.Invoke();
                return true;
            }

            Debug.LogWarning($"Attempted to use {itemName}, but it was not found in the inventory.");
            return false;
        }

        /// <summary>Removes the item completely (all uses), e.g. when dropped or taken by a story event.</summary>
        public bool RemoveItem(string itemName)
        {
            int removed = items.RemoveAll(i => i.itemName == itemName);
            if (removed > 0) Changed?.Invoke();
            return removed > 0;
        }

    #if UNITY_EDITOR
        [ContextMenu("Debug: add 1 bonus slot")]
        private void DebugAddSlot() { AddMaxSlots(1); }
    #endif
    }
}
