using System;
using UnityEngine;

namespace MyGame.NPC
{
    /// <summary>
    /// The single hand-off point between dialogue and your modular event trigger system.
    ///
    /// Dialogue entries carry string "event IDs". When an entry starts/completes, each ID is raised here
    /// together with the character that raised it. Your event system subscribes once (or a small adapter
    /// script does) and maps IDs to its triggers / sequences. Dialogue never references the event system.
    ///
    /// The reverse direction needs no code here: your event system just calls the public
    /// NPCCharacter API (AddEntry, SetEntryEnabled, ...) or sets NPCFlags.
    /// </summary>
    public static class NPCEventRelay
    {
        /// <summary>(eventId, character that raised it)</summary>
        public static event Action<string, NPCCharacter> OnNPCEvent;

        public static void Raise(string eventId, NPCCharacter source)
        {
            if (string.IsNullOrEmpty(eventId)) return;
            OnNPCEvent?.Invoke(eventId, source);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => OnNPCEvent = null;
    }
}
