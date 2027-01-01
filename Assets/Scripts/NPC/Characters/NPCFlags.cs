using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.NPC
{
    /// <summary>
    /// Lightweight global story-progress store used by dialogue conditions and outcomes.
    /// Every flag is an int: 0 / missing = "not set", anything else = "set". Use Increment for counters.
    ///
    /// This is intentionally small and self-contained. If you already have (or later build) a central
    /// game-progression/save system, point Get/Set at it - nothing else in the dialogue code touches the
    /// dictionary directly, so this is the only file that needs to change.
    /// </summary>
    public static class NPCFlags
    {
        [Serializable]
        public struct FlagEntry
        {
            public string key;
            public int value;
        }

        private static readonly Dictionary<string, int> values = new Dictionary<string, int>();

        /// <summary>Fired whenever a flag's value actually changes. (key, newValue)</summary>
        public static event Action<string, int> OnFlagChanged;

        public static bool IsSet(string key) => Get(key) != 0;

        public static int Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            return values.TryGetValue(key, out int v) ? v : 0;
        }

        public static void Set(string key, int value = 1)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (Get(key) == value) return;

            if (value == 0) values.Remove(key);
            else values[key] = value;

            OnFlagChanged?.Invoke(key, value);
        }

        public static void Clear(string key) => Set(key, 0);

        public static void Increment(string key, int amount = 1) => Set(key, Get(key) + amount);

        // ---------- Save / load hooks ----------

        public static List<FlagEntry> CaptureState()
        {
            var list = new List<FlagEntry>(values.Count);
            foreach (var kv in values)
                list.Add(new FlagEntry { key = kv.Key, value = kv.Value });
            return list;
        }

        public static void RestoreState(IEnumerable<FlagEntry> saved)
        {
            values.Clear();
            if (saved == null) return;
            foreach (var f in saved)
                if (!string.IsNullOrEmpty(f.key) && f.value != 0)
                    values[f.key] = f.value;
        }

        // Keeps statics clean when "Enter Play Mode Options" has domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            values.Clear();
            OnFlagChanged = null;
        }
    }
}
