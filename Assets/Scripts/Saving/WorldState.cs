using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Saving
{
    /// <summary>
    /// The persistent "what has changed in the world" store: collected pickups, opened doors, solved puzzles, story flags.
    /// It lives in memory for the whole play session, is written into every save and replaced when a save is loaded.
    /// It is cleared when a Menu scene loads (= a new session starts).
    ///
    /// Objects do NOT need to exist when you save: they ask the store in Start() and put themselves in the right state.
    /// That is why destroyed pickups and one-shot events survive saving and loading.
    ///
    /// Use it from any script:   WorldState.SetFlag("lab.generator_on");   if (WorldState.HasFlag("lab.generator_on")) ...
    /// </summary>
    public static class WorldState
    {
        static readonly Dictionary<string, string> data = new Dictionary<string, string>(StringComparer.Ordinal);

        public static int Count => data.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { data.Clear(); }

        // ---- flags ----
        public static void SetFlag(string key, bool value = true)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (value) data[key] = "1"; else data.Remove(key);
        }

        public static bool HasFlag(string key) => !string.IsNullOrEmpty(key) && data.ContainsKey(key);

        // ---- numbers / text (counters, chosen dialogue option, code entered...) ----
        public static void SetInt(string key, int value) { if (!string.IsNullOrEmpty(key)) data[key] = value.ToString(); }

        public static int GetInt(string key, int fallback = 0)
        {
            return !string.IsNullOrEmpty(key) && data.TryGetValue(key, out var s) && int.TryParse(s, out int v) ? v : fallback;
        }

        public static void SetString(string key, string value) { if (!string.IsNullOrEmpty(key)) data[key] = value ?? ""; }

        public static string GetString(string key, string fallback = "")
        {
            return !string.IsNullOrEmpty(key) && data.TryGetValue(key, out var s) ? s : fallback;
        }

        public static void Remove(string key) { if (!string.IsNullOrEmpty(key)) data.Remove(key); }

        public static void Clear() { data.Clear(); }

        // ---- used by SaveManager ----
        internal static List<KeyValue> Export()
        {
            var list = new List<KeyValue>(data.Count);
            foreach (var kv in data) list.Add(new KeyValue { key = kv.Key, value = kv.Value });
            return list;
        }

        internal static void Import(List<KeyValue> list)
        {
            data.Clear();
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
                if (!string.IsNullOrEmpty(list[i].key)) data[list[i].key] = list[i].value ?? "";
        }
    }
}
