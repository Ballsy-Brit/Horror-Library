using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using MyGame.Events;

namespace MyGame.NPC
{
    /// <summary>
    /// Scene-side bridge from dialogue event IDs to your ModularEventTrigger system.
    ///
    /// Dialogue assets can't reference scene objects, so they raise plain string IDs (RaiseEvent action).
    /// Put ONE of these anywhere in the scene and map IDs to what should happen:
    ///   - ModularEventTrigger(s) to activate (their whole action sequence runs, delays and all)
    ///   - and/or any UnityEvent
    ///
    /// Example: line action "RaiseEvent: power_on"  ->  binding "power_on" -> [PowerRestoredTrigger]
    /// </summary>
    public class NPCEventListener : MonoBehaviour
    {
        [Serializable]
        public class Binding
        {
            [Tooltip("The event ID raised by a RaiseEvent dialogue action.")]
            public string eventId;
            [Tooltip("Optional. Only react if raised by this character. Blank = any.")]
            public string onlyFromCharacterId;
            [Tooltip("Triggers whose event sequence should run (calls TryActivate, so their own once/cooldown/chance rules still apply).")]
            public List<ModularEventTrigger> triggers = new List<ModularEventTrigger>();
            public UnityEvent onRaised;
        }

        [SerializeField] private List<Binding> bindings = new List<Binding>();

        private void OnEnable() => NPCEventRelay.OnNPCEvent += HandleEvent;
        private void OnDisable() => NPCEventRelay.OnNPCEvent -= HandleEvent;

        private void HandleEvent(string eventId, NPCCharacter source)
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                Binding b = bindings[i];
                if (b.eventId != eventId) continue;

                if (!string.IsNullOrEmpty(b.onlyFromCharacterId) &&
                    (source == null || source.CharacterId != b.onlyFromCharacterId))
                    continue;

                foreach (var trigger in b.triggers)
                    if (trigger != null) trigger.TryActivate();

                b.onRaised?.Invoke();
            }
        }
    }
}
