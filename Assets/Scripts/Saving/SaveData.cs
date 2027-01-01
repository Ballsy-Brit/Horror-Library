using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Saving
{
    [Serializable] public struct KeyValue { public string key; public string value; }

    [Serializable] public class InventoryEntry { public string name; public int uses; }

    /// <summary>
    /// Everything stored in one save file. Plain data only (JsonUtility friendly).
    /// Add new fields at the END and give them sensible defaults: old saves keep loading.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveFileStore.CurrentVersion;

        // where / when
        public string sceneName;
        public string scenePath;
        public string location;          // text shown in the slot, e.g. "Basement"
        public string checkpointId;      // set for checkpoint autosaves
        public bool isAutosave;
        public long savedAtUtcTicks;
        public float playSeconds;

        // player
        public bool hasPlayer;
        public Vector3 position;
        public float yaw;
        public float pitch;

        // inventory
        public int bonusSlots;
        public List<InventoryEntry> inventory = new List<InventoryEntry>();

        // world: doors, puzzles, collected items, story flags (see WorldState)
        public List<KeyValue> world = new List<KeyValue>();
    }

    public enum SlotState { Empty, Valid, Corrupt }

    /// <summary>What the UI needs to draw one slot. Index 0 is the autosave, 1..N are the manual slots.</summary>
    public sealed class SlotInfo
    {
        public int index;
        public SlotState state;
        public SaveData data;
        public bool recoveredFromBackup;
        public bool IsAuto => index == 0;
    }
}
