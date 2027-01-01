#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Quests
{
    [Serializable]
    public struct QuestMapMarker
    {
        public string questId;
        public string objectiveId;
        public string markerId;
        public string label;
        public Vector3 position;
        /// <summary>False when no QuestMarkerAnchor with this id is loaded in the scene.</summary>
        public bool hasPosition;
        public bool isTracked;
    }

    /// <summary>Place in the scene where an objective's map marker belongs. Match 'Marker Id' to the objective's Map Marker Id.</summary>
    public class QuestMarkerAnchor : MonoBehaviour
    {
        static readonly Dictionary<string, QuestMarkerAnchor> registry = new Dictionary<string, QuestMarkerAnchor>(StringComparer.Ordinal);

        [SerializeField] private string markerId;
        public string MarkerId => markerId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => registry.Clear();

        void OnEnable() { if (!string.IsNullOrEmpty(markerId)) registry[markerId] = this; }
        void OnDisable() { if (!string.IsNullOrEmpty(markerId) && registry.TryGetValue(markerId, out var a) && a == this) registry.Remove(markerId); }

        public static void TryGetPosition(string id, out Vector3 position, out bool found)
        {
            found = registry.TryGetValue(id ?? string.Empty, out var anchor) && anchor != null;
            position = found ? anchor.transform.position : default;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.4f);
        }
    }

    /// <summary>
    /// The one place a map (or world-space indicator) reads quest markers from. Nothing is drawn by the quest system.
    /// Subscribe to Changed, then call GetMarkers.
    /// </summary>
    public static class QuestMapChannel
    {
        public static event Action Changed;
        internal static void Notify() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        /// <summary>Honours the Map settings of the Presentation Settings (publish markers / tracked only).</summary>
        public static void GetMarkers(List<QuestMapMarker> into)
        {
            into.Clear();
            var manager = QuestManager.Instance;
            var map = manager != null ? (manager.PresentationSettings != null ? manager.PresentationSettings.map : new MapSettings()) : null;
            if (manager == null || map == null || !map.publishMarkers) return;
            manager.CollectMapMarkers(into, map.trackedQuestOnly);
            var presentation = QuestPresentation.Instance;
            if (presentation != null) into.RemoveAll(m => presentation.IsQuestHeld(m.questId));   // not before the intro has played
        }
    }
}
#endif
