using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.UI
{
    /// <summary>
    /// Reference-counted pause. Each owner (a screen, a cutscene...) requests/releases; the game is paused while any owner exists.
    /// Game code should read GameState.IsPaused or listen to PauseChanged.
    /// </summary>
    public static class GameState
    {
        static readonly HashSet<object> owners = new HashSet<object>();
        public static bool IsPaused => owners.Count > 0;
        public static event Action<bool> PauseChanged;

        public static void RequestPause(object owner)
        {
            bool was = IsPaused;
            owners.Add(owner);
            if (!was) Apply(true);
        }

        public static void ReleasePause(object owner)
        {
            if (owners.Remove(owner) && !IsPaused) Apply(false);
        }

        public static void ResetAll() { owners.Clear(); Apply(false); }

        static void Apply(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;   // never touch fixedDeltaTime
            AudioListener.pause = paused;
            try { PauseChanged?.Invoke(paused); } catch (Exception ex) { Debug.LogException(ex); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init() { owners.Clear(); PauseChanged = null; Time.timeScale = 1f; AudioListener.pause = false; }
    }
}
