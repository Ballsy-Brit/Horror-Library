using UnityEngine;
using System.Collections.Generic;

namespace MyGame.AI
{
    /// <summary>
    /// Manages the cooldown and spawning rights for Rare Events in the stalker AI.
    /// Prevents repeated rare events and tracks global cooldowns.
    /// </summary>
    public class RareEventManager : MonoBehaviour
    {
        private static RareEventManager _instance;
        public static RareEventManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<RareEventManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("RareEventManager");
                        _instance = go.AddComponent<RareEventManager>();
                    }
                }
                return _instance;
            }
        }

        [Header("Global Rare Event Settings")]
        [Tooltip("Minimum time (in seconds) between any rare event happening.")]
        public float globalCooldown = 30f;

        private float lastEventTime = -999f;
        private string lastEventName = "";

        private Dictionary<string, float> specificEventCooldowns = new Dictionary<string, float>();

        private void Awake()
        {
            if (_instance != null && _instance != this)
                Destroy(this.gameObject);
            else
                _instance = this;
        }

        /// <summary>
        /// Checks if a rare event is allowed to run right now.
        /// </summary>
        public bool CanTriggerEvent(string eventName, float specificCooldownTime)
        {
            // Global timeout prevent back-to-back rare occurrences
            if (Time.time < lastEventTime + globalCooldown) return false;

            // Don't repeat the literal exact same event twice in a row
            if (eventName == lastEventName) return false;

            // Ensure specific event's personal cooldown has passed
            if (specificEventCooldowns.TryGetValue(eventName, out float nextAllowedTime))
            {
                if (Time.time < nextAllowedTime) return false;
            }

            return true;
        }

        /// <summary>
        /// Registers that an event fired, locking out other rare events.
        /// </summary>
        public void RegisterEventFired(string eventName, float specificCooldownTime)
        {
            lastEventTime = Time.time;
            lastEventName = eventName;
            specificEventCooldowns[eventName] = Time.time + specificCooldownTime;
        }
    }
}