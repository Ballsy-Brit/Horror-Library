using System;
using UnityEngine;
using MyGame.UI;

namespace MyGame.Core
{
    /// <summary>
    /// Compatibility shim. The real pause logic now lives in Practice3D.UI.GameState (reference-counted by owner).
    /// This keeps the old API (Instance, IsPaused, Pause, Resume, Toggle, OnPauseStateChanged) so existing code still compiles.
    /// For new code, use GameState directly.
    /// </summary>
    public class PauseManager : MonoBehaviour
    {
        private static PauseManager _instance;
        private bool _heldByThis;

        public static PauseManager Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("PauseManager");
                _instance = go.AddComponent<PauseManager>();
                return _instance;
            }
        }

        /// <summary>True while ANY owner (a menu, this manager, a cutscene...) holds a pause.</summary>
        public bool IsPaused => GameState.IsPaused;

        /// <summary>Raised whenever the global pause state changes.</summary>
        public event Action<bool> OnPauseStateChanged;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            GameState.PauseChanged += HandlePauseChanged;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                GameState.PauseChanged -= HandlePauseChanged;
                _instance = null;
            }
        }

        private void HandlePauseChanged(bool paused)
        {
            OnPauseStateChanged?.Invoke(paused);
        }

        // GameState handles Time.timeScale and AudioListener.pause. Never touch Time.fixedDeltaTime.
        public void Pause()
        {
            _heldByThis = true;
            GameState.RequestPause(this);
        }

        public void Resume()
        {
            _heldByThis = false;
            GameState.ReleasePause(this);
        }

        public void Toggle()
        {
            // Only toggles the pause owned by this manager (menus keep their own).
            if (_heldByThis) Resume(); else Pause();
        }

    }
}
