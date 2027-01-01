using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MyGame.UI
{
    /// <summary>Runs the hotkeys from UIConfig, disables gameplay maps while paused, handles the cursor.</summary>
    public sealed class UIInput : MonoBehaviour
    {
        struct Sub { public InputAction action; public Action<InputAction.CallbackContext> callback; }

        readonly List<Sub> subs = new List<Sub>();
        UIConfig config;
        bool hooked;
        bool warnedMissingMap;

        public void Init(UIConfig cfg)
        {
            config = cfg;
            if (isActiveAndEnabled) Hook();
        }

        void OnEnable() { if (config != null) Hook(); }
        void OnDisable() { Unhook(); }

        void Hook()
        {
            if (hooked) return;
            hooked = true;

            foreach (var h in config.hotkeys)
            {
                if (h == null) continue;
                if (h.action == null || h.action.action == null)
                {
                    Debug.LogWarning($"[UI] Hotkey '{h.label}' has no InputActionReference.");
                    continue;
                }
                var entry = h;
                Action<InputAction.CallbackContext> cb = _ => Handle(entry);
                var a = h.action.action;
                a.performed += cb;
                a.Enable();
                subs.Add(new Sub { action = a, callback = cb });
            }

            GameState.PauseChanged += OnPauseChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (GameState.IsPaused) OnPauseChanged(true);
        }

        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            foreach (var s in subs) { s.action.performed -= s.callback; s.action.Disable(); }
            subs.Clear();
            GameState.PauseChanged -= OnPauseChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void Handle(HotkeyEntry h)
        {
            if (!UIManager.IsReady || UIManager.IsLoading) return;
            if (h.gameplayScenesOnly && UIManager.IsMenuScene) return;

            switch (h.behaviour)
            {
                case HotkeyBehaviour.BackOrPause:
                    UIManager.BackOrPause();
                    break;
                case HotkeyBehaviour.ToggleScreen:
                    if (UIManager.AnyPausingOpenExcept(h.screen.id)) return;
                    UIManager.Toggle(h.screen.id);
                    break;
                case HotkeyBehaviour.ToggleScreenTab:
                    if (UIManager.AnyPausingOpenExcept(h.screen.id)) return;
                    UIManager.ToggleTab(h.screen.id, h.tabIndex);
                    break;
            }
        }

        void OnPauseChanged(bool paused)
        {
            SetGameplayMaps(!paused);
            EnableHotkeys();            // safety: hotkey actions must survive map changes
            UIManager.ApplyCursor();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnableHotkeys(); }

        void EnableHotkeys() { foreach (var s in subs) if (!s.action.enabled) s.action.Enable(); }

        void SetGameplayMaps(bool enable)
        {
            if (config.inputAsset == null || config.gameplayMaps == null) return;
            foreach (var name in config.gameplayMaps)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                var map = config.inputAsset.FindActionMap(name, false);
                if (map == null)
                {
                    if (!warnedMissingMap) { Debug.LogWarning($"[UI] Gameplay action map '{name}' not found in the input asset."); warnedMissingMap = true; }
                    continue;
                }
                if (enable) map.Enable(); else map.Disable();
            }
        }
    }
}
