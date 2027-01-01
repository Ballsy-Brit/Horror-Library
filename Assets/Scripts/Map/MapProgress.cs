using System;
using System.Collections.Generic;
using MyGame.Saving;
using UnityEngine;

namespace MyGame.Map
{
    /// <summary>
    /// Runtime marker state and saved full-map unlocks, with no UI or scene dependencies.
    /// </summary>
    public static class MapProgress
    {
        sealed class State
        {
            public readonly Dictionary<string, bool> markers = new Dictionary<string, bool>();
        }

        static readonly Dictionary<string, State> states = new Dictionary<string, State>();
        static readonly HashSet<string> knownRegions = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Raised with the region id whenever anything for that region changes.</summary>
        public static event Action<string> Changed;

        static State Get(string region)
        {
            knownRegions.Add(region);
            if (!states.TryGetValue(region, out var s)) states[region] = s = new State();
            return s;
        }

        static string FullMapKey(string region) => "map.full:" + region;

        public static void Notify(string region) { Changed?.Invoke(region); }

        // ----- full map (the collectible) -----
        public static bool HasFullMap(string region)
        {
            if (string.IsNullOrEmpty(region)) return false;
            knownRegions.Add(region);
            return WorldState.HasFlag(FullMapKey(region));
        }

        public static void UnlockFullMap(string region)
        {
            if (string.IsNullOrEmpty(region)) return;
            knownRegions.Add(region);
            string key = FullMapKey(region);
            if (WorldState.HasFlag(key)) return;
            WorldState.SetFlag(key);
            Changed?.Invoke(region);
        }

        // ----- markers -----
        public static bool IsMarkerVisible(string region, MapMarker marker)
        {
            return Get(region).markers.TryGetValue(marker.id, out var v) ? v : marker.startVisible;
        }

        public static void SetMarker(string region, string markerId, bool visible)
        {
            Get(region).markers[markerId] = visible;
            Changed?.Invoke(region);
        }

        // ----- reset -----
        public static void Reset(string region)
        {
            states.Remove(region);
            knownRegions.Remove(region);
            WorldState.Remove(FullMapKey(region));
            Changed?.Invoke(region);
        }

        public static void ResetAll()
        {
            foreach (string region in knownRegions) WorldState.Remove(FullMapKey(region));
            states.Clear();
            knownRegions.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() { states.Clear(); knownRegions.Clear(); Changed = null; }
    }
}
