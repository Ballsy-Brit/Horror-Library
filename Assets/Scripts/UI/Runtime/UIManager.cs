using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// Static facade for all UI screens. Screens are instantiated once from UIConfig under UIRoot and are
    /// shown/hidden with style.display (never SetActive) so UIDocument keeps its tree and callbacks.
    /// </summary>
    public static class UIManager
    {
        const string ThemePref = "ui_theme";

        sealed class ScreenRuntime
        {
            public ScreenEntry entry;
            public GameObject go;
            public UIDocument doc;
            public VisualElement root;
            public bool open;
            public int currentTab = -1;
            public Button[] tabButtons;
            public VisualElement[] tabPanels;
            public StyleSheet appliedTheme;
            public StyleSheet appliedStyle;
            public readonly List<KeyValuePair<Button, Action>> handlers = new List<KeyValuePair<Button, Action>>();
            public readonly List<Action> refreshers = new List<Action>();
        }

        static readonly Dictionary<string, ScreenRuntime> screens = new Dictionary<string, ScreenRuntime>(StringComparer.Ordinal);
        static readonly List<ScreenRuntime> stack = new List<ScreenRuntime>();
        static UIConfig config;
        static MonoBehaviour runner;
        static Transform host, spawn;
        static int sortCounter;
        static int theme = -1;
        static bool ready;
        static Action onReady;
        static readonly Dictionary<string, Action> customActions = new Dictionary<string, Action>(StringComparer.Ordinal);

        public static event Action<string> ScreenOpened;
        public static event Action<string> ScreenClosed;
        /// <summary>Hooks for a future loading screen: started(sceneName), finished(sceneName), LoadProgress 0..1.</summary>
        public static event Action<string> SceneLoadStarted;
        public static event Action<string> SceneLoadFinished;
        public static float LoadProgress { get; private set; }

        public static UIConfig Config => config;
        public static bool IsReady => ready;
        public static bool IsLoading { get; private set; }
        public static bool IsMenuScene { get; private set; }
        public static int CurrentTheme => theme;
        public static string Top => stack.Count > 0 ? stack[stack.Count - 1].entry.id : null;
        public static IEnumerable<string> ScreenIds => screens.Keys;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            screens.Clear(); stack.Clear();
            config = null; runner = null; host = null; spawn = null;
            sortCounter = 0; theme = -1; ready = false; onReady = null; sceneHandled = false;
            ScreenOpened = null; ScreenClosed = null; SceneLoadStarted = null; SceneLoadFinished = null; LoadProgress = 0f;
            IsLoading = false; IsMenuScene = false;
            customActions.Clear();
        }

        /// <summary>Lets game code (e.g. the save system) answer a button whose action is CustomAction with this id.</summary>
        public static void RegisterAction(string id, Action action)
        {
            if (string.IsNullOrWhiteSpace(id) || action == null) return;
            customActions[id] = action;
        }

        static void RunCustom(string id)
        {
            if (string.IsNullOrEmpty(id) || !customActions.TryGetValue(id, out var a))
            {
                Debug.LogWarning($"[UI] No custom action registered with id '{id}'.");
                return;
            }
            try { a(); } catch (Exception ex) { Debug.LogException(ex); }
        }

        // ------------------------------------------------------------------ boot

        internal static void Init(UIConfig cfg, MonoBehaviour owner, Transform hostT, Transform spawnT)
        {
            config = cfg; runner = owner; host = hostT; spawn = spawnT;
            theme = cfg.themes != null && cfg.themes.Count > 0
                ? Mathf.Clamp(PlayerPrefs.GetInt(ThemePref, cfg.defaultTheme), 0, cfg.themes.Count - 1)
                : -1;
            UISettings.Init(cfg);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in cfg.screens)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.id)) { Debug.LogWarning("[UI] Skipping a screen entry with an empty id."); continue; }
                if (!seen.Add(e.id)) { Debug.LogWarning($"[UI] Duplicate screen id '{e.id}' skipped."); continue; }
                if (e.prefab == null) { Debug.LogWarning($"[UI] Screen '{e.id}' has no prefab."); continue; }

                // Instantiate under an INACTIVE holder so we can assign PanelSettings before the UIDocument builds its tree.
                var go = UnityEngine.Object.Instantiate(e.prefab, spawn);
                go.name = "Screen-" + e.id;
                var doc = go.GetComponentInChildren<UIDocument>(true);
                if (doc == null)
                {
                    Debug.LogError($"[UI] Prefab of screen '{e.id}' has no UIDocument.", e.prefab);
                    UnityEngine.Object.Destroy(go);
                    continue;
                }
                if (cfg.panelSettings != null) doc.panelSettings = cfg.panelSettings;
                go.SetActive(true);                 // still inactive in hierarchy (holder is inactive)
                go.transform.SetParent(host, false);  // activates -> UIDocument builds its tree once

                screens.Add(e.id, new ScreenRuntime { entry = e, go = go, doc = doc });
            }

            UIMenuBackground.Create(host, cfg);   // persistent layer behind every screen (menu scenes only)
#if UNITY_EDITOR
            UIStyleSettings.EditorChanged -= OnStyleEdited;
            UIStyleSettings.EditorChanged += OnStyleEdited;
#endif

            if (SetupPending()) MarkReady();
            else runner.StartCoroutine(WaitForRoots());
        }

#if UNITY_EDITOR
        // Editing the UI Style asset while playing: re-apply title/text settings and shader materials to every screen (the USS part refreshes by itself).
        static void OnStyleEdited(UIStyleSettings changed)
        {
            if (config == null || changed != config.style) return;
            foreach (var s in screens.Values)
                if (s.root != null) UIStyleApplier.Apply(s.entry.id, s.root, changed);
        }
#endif

        static bool SetupPending()
        {
            bool all = true;
            foreach (var s in screens.Values)
            {
                if (s.root != null) continue;
                if (!Setup(s)) all = false;
            }
            return all;
        }

        static IEnumerator WaitForRoots()
        {
            int frames = 0;
            while (!SetupPending() && frames++ < 120) yield return null;
            if (frames >= 120) Debug.LogError("[UI] Some UIDocuments never produced a rootVisualElement. Is a UXML and PanelSettings assigned?");
            MarkReady();
        }

        static void MarkReady()
        {
            ready = true;
            var cb = onReady; onReady = null;
            cb?.Invoke();
        }

        public static void WhenReady(Action a)
        {
            if (ready) a(); else onReady += a;
        }

        static bool Setup(ScreenRuntime s)
        {
            var root = s.doc.rootVisualElement;
            if (root == null) return false;
            s.root = root;
            root.style.display = DisplayStyle.None;
            root.EnableInClassList("in-menu-scene", IsMenuScene);
            ApplyTheme(s);
            UIStyleApplier.Apply(s.entry.id, root, config.style);
            BindButtons(s);
            BindTabs(s);
            BindSettings(s);
            return true;
        }

        internal static void Shutdown()
        {
            foreach (var s in screens.Values)
                foreach (var h in s.handlers)
                    if (h.Key != null) h.Key.clicked -= h.Value;
            screens.Clear(); stack.Clear();
            ready = false; sceneHandled = false;
        }

        // ------------------------------------------------------------------ binding

        static void BindButtons(ScreenRuntime s)
        {
            if (s.entry.buttons == null) return;
            foreach (var b in s.entry.buttons)
            {
                if (b == null || string.IsNullOrWhiteSpace(b.buttonName) || b.action == ButtonAction.None) continue;
                var btn = s.root.Q<Button>(b.buttonName);
                if (btn == null) { Debug.LogWarning($"[UI] Screen '{s.entry.id}': Button '{b.buttonName}' not found in its UXML."); continue; }
                var binding = b;
                Action h = () => Execute(s, binding);
                btn.clicked += h;
                s.handlers.Add(new KeyValuePair<Button, Action>(btn, h));
            }
        }

        static void BindTabs(ScreenRuntime s)
        {
            var tabs = s.entry.tabs;
            if (tabs == null || tabs.Count == 0) return;
            s.tabButtons = new Button[tabs.Count];
            s.tabPanels = new VisualElement[tabs.Count];
            for (int i = 0; i < tabs.Count; i++)
            {
                int index = i;
                var t = tabs[i];
                if (t == null) continue;
                if (!string.IsNullOrWhiteSpace(t.panelName))
                {
                    s.tabPanels[i] = s.root.Q<VisualElement>(t.panelName);
                    if (s.tabPanels[i] == null) Debug.LogWarning($"[UI] Screen '{s.entry.id}': tab panel '{t.panelName}' not found.");
                }
                if (!string.IsNullOrWhiteSpace(t.tabButtonName))
                {
                    var btn = s.root.Q<Button>(t.tabButtonName);
                    if (btn == null) { Debug.LogWarning($"[UI] Screen '{s.entry.id}': tab button '{t.tabButtonName}' not found."); continue; }
                    s.tabButtons[i] = btn;
                    Action h = () => ShowTabInternal(s, index);
                    btn.clicked += h;
                    s.handlers.Add(new KeyValuePair<Button, Action>(btn, h));
                }
            }
        }

        static void BindSettings(ScreenRuntime s)
        {
            if (s.entry.settings == null) return;
            foreach (var sb in s.entry.settings)
            {
                if (sb == null || string.IsNullOrWhiteSpace(sb.elementName) || string.IsNullOrWhiteSpace(sb.key)) continue;
                var el = s.root.Q<VisualElement>(sb.elementName);
                if (el == null) { Debug.LogWarning($"[UI] Screen '{s.entry.id}': settings element '{sb.elementName}' not found."); continue; }
                string key = sb.key;

                if (el is SliderInt integerSlider)
                {
                    float displayScale = key == "master_volume" || key == "music_volume" || key == "sfx_volume" ? 100f : 1f;
                    if (displayScale > 1f)
                    {
                        integerSlider.lowValue = 0;
                        integerSlider.highValue = 100;
                    }
                    else if (UISettings.TryGetRange(key, out float min, out float max))
                    {
                        integerSlider.lowValue = Mathf.CeilToInt(min);
                        integerSlider.highValue = Mathf.FloorToInt(max);
                    }

                    s.refreshers.Add(() => integerSlider.SetValueWithoutNotify(Mathf.Clamp(Mathf.RoundToInt(UISettings.GetFloat(key) * displayScale), integerSlider.lowValue, integerSlider.highValue)));
                    integerSlider.RegisterValueChangedCallback(e => UISettings.SetFloat(key, e.newValue / displayScale));
                }
                else if (el is Slider slider)
                {
                    float displayScale = key == "master_volume" || key == "music_volume" || key == "sfx_volume" ? 100f : 1f;
                    if (displayScale > 1f)
                    {
                        slider.lowValue = 0f;
                        slider.highValue = 100f;
                    }
                    else if (UISettings.TryGetRange(key, out float min, out float max))
                    {
                        slider.lowValue = min;
                        slider.highValue = max;
                    }

                    s.refreshers.Add(() => slider.SetValueWithoutNotify(UISettings.GetFloat(key) * displayScale));
                    slider.RegisterValueChangedCallback(e => UISettings.SetFloat(key, e.newValue / displayScale));
                }
                else if (el is Toggle toggle)
                {
                    s.refreshers.Add(() => toggle.SetValueWithoutNotify(UISettings.GetBool(key)));
                    toggle.RegisterValueChangedCallback(e => UISettings.SetBool(key, e.newValue));
                }
                else if (el is DropdownField dropdown)
                {
                    dropdown.choices = UISettings.GetChoices(key);
                    s.refreshers.Add(() =>
                    {
                        var c = dropdown.choices;
                        if (c != null && c.Count > 0) dropdown.SetValueWithoutNotify(c[Mathf.Clamp(UISettings.GetChoiceIndex(key), 0, c.Count - 1)]);
                    });
                    dropdown.RegisterValueChangedCallback(e => UISettings.SetFloat(key, dropdown.index));
                }
                else Debug.LogWarning($"[UI] Screen '{s.entry.id}': '{sb.elementName}' is not a Slider, Toggle or DropdownField.");
            }
            foreach (var r in s.refreshers) r();
        }

        // ------------------------------------------------------------------ button actions

        static void Execute(ScreenRuntime s, ButtonBinding b)
        {
            switch (b.action)
            {
                case ButtonAction.OpenScreen:      Open(b.targetScreen.id); break;
                case ButtonAction.CloseThisScreen: Close(s.entry.id); break;
                case ButtonAction.CloseScreen:     Close(b.targetScreen.id); break;
                case ButtonAction.ToggleScreen:    Toggle(b.targetScreen.id); break;
                case ButtonAction.CloseAll:        CloseAll(); break;
                case ButtonAction.ShowTab:         ShowTab(string.IsNullOrEmpty(b.targetScreen.id) ? s.entry.id : b.targetScreen.id, b.tabIndex); break;
                case ButtonAction.LoadMainMenu:    LoadScene(b.scene.IsValid ? b.scene : config.mainMenuScene); break;
                case ButtonAction.LoadGameScene:   LoadScene(b.scene.IsValid ? b.scene : config.gameScene); break;
                case ButtonAction.LoadScene:       LoadScene(b.scene); break;
                case ButtonAction.ReloadScene:     LoadScene(SceneRef.FromScene(SceneManager.GetActiveScene())); break;
                case ButtonAction.LoadNextScene:   LoadNext(); break;
                case ButtonAction.QuitToDesktop:   Quit(); break;
                case ButtonAction.CustomAction:    RunCustom(b.customActionId); break;
            }
        }

        // ------------------------------------------------------------------ public API

        public static bool IsOpen(string id) => TryGet(id, out var s, false) && s.open;

        public static int CurrentTab(string id) => TryGet(id, out var s, false) ? s.currentTab : -1;

        public static void CopyStack(List<string> into)
        {
            into.Clear();
            for (int i = 0; i < stack.Count; i++) into.Add(stack[i].entry.id);
        }

        public static bool AnyPausingOpenExcept(string id)
        {
            for (int i = 0; i < stack.Count; i++)
                if (stack[i].entry.pausesGame && !string.Equals(stack[i].entry.id, id, StringComparison.Ordinal)) return true;
            return false;
        }

        public static void Open(string id)
        {
            if (!TryGet(id, out var s)) return;
            if (s.open)
            {
                if (stack[stack.Count - 1] != s) { stack.Remove(s); stack.Add(s); BringToFront(s); RefreshVisibility(); }
                return;
            }
            s.open = true;
            stack.Add(s);
            BringToFront(s);
            if (s.tabPanels != null) ShowTabInternal(s, s.entry.defaultTab);
            foreach (var r in s.refreshers) r();
            RefreshVisibility();
            if (s.entry.pausesGame) GameState.RequestPause(s);
            Focus(s);
            ScreenOpened?.Invoke(s.entry.id);
        }

        public static void Close(string id)
        {
            if (!TryGet(id, out var s) || !s.open) return;
            s.open = false;
            stack.Remove(s);
            s.root.style.display = DisplayStyle.None;
            if (s.entry.settings != null && s.entry.settings.Count > 0) PlayerPrefs.Save();
            RefreshVisibility();
            if (s.entry.pausesGame) GameState.ReleasePause(s);
            if (stack.Count > 0) Focus(stack[stack.Count - 1]);
            ScreenClosed?.Invoke(s.entry.id);
        }

        public static void Toggle(string id)
        {
            if (IsOpen(id)) Close(id); else Open(id);
        }

        /// <summary>Closes the top screen if it allows Back. Returns true if something was closed.</summary>
        public static bool CloseTop()
        {
            if (stack.Count == 0) return false;
            var top = stack[stack.Count - 1];
            string next = top.entry.backOpensScreen.id;
            if (!string.IsNullOrEmpty(next)) { Open(next); return true; }   // e.g. MainMenu -> ConfirmQuit, on top of it
            if (!top.entry.closeOnBack) return false;
            Close(top.entry.id);
            return true;
        }

        public static void CloseAll()
        {
            while (stack.Count > 0) Close(stack[stack.Count - 1].entry.id);
        }

        public static void BackOrPause()
        {
            if (stack.Count > 0) { CloseTop(); return; }
            if (!IsMenuScene) Open(config.pauseScreenId);
        }

        public static void ShowTab(string id, int index)
        {
            if (TryGet(id, out var s)) ShowTabInternal(s, index);
        }

        /// <summary>Open on this tab; same tab again closes; another tab switches.</summary>
        public static void ToggleTab(string id, int index)
        {
            if (!TryGet(id, out var s)) return;
            if (!s.open) { Open(id); ShowTabInternal(s, index); }
            else if (s.currentTab == index) Close(id);
            else ShowTabInternal(s, index);
        }

        /// <summary>Async load (Single). Additive scenes from the scene's rule are loaded afterwards, in order.</summary>
        public static void LoadScene(SceneRef scene)
        {
            if (IsLoading) return;
            if (!scene.IsValid) { Debug.LogError("[UI] LoadScene: no scene assigned. Drag a scene into the slot in the UIConfig."); return; }
            if (!Application.CanStreamedLevelBeLoaded(scene.name)) { Debug.LogError($"[UI] Scene '{scene.name}' is not in Build Settings. Select the UIConfig and click 'Add scenes to Build Settings'."); return; }
            runner.StartCoroutine(LoadRoutine(scene));
        }

        /// <summary>Loads the scene after the current one in UIConfig.sceneOrder.</summary>
        public static void LoadNext()
        {
            var order = config.sceneOrder;
            var cur = SceneManager.GetActiveScene();
            if (order != null)
                for (int i = 0; i < order.Count; i++)
                {
                    if (!order[i].Matches(cur.name, cur.path)) continue;
                    if (i + 1 < order.Count) LoadScene(order[i + 1]);
                    else Debug.LogWarning($"[UI] '{cur.name}' is the last scene in Scene Order.");
                    return;
                }
            Debug.LogWarning($"[UI] Current scene '{cur.name}' is not in Scene Order (UIConfig).");
        }

        static IEnumerator LoadRoutine(SceneRef scene)
        {
            IsLoading = true;
            LoadProgress = 0f;
            CloseAll();
            GameState.ResetAll();
            bool showLoading = UILoadingScreen.Begin(out float minSeconds);     // opens the Loading screen (if the UIConfig has one)
            float startTime = Time.unscaledTime;
            SceneLoadStarted?.Invoke(scene.name);
            var op = SceneManager.LoadSceneAsync(scene.LoadKey, LoadSceneMode.Single);
            if (op == null) { Debug.LogError($"[UI] Could not start loading '{scene.name}'."); IsLoading = false; if (showLoading) UILoadingScreen.Preview(false); yield break; }
            if (showLoading && minSeconds > 0f) op.allowSceneActivation = false;   // hold the scene back until the minimum time has passed
            while (!op.isDone)
            {
                LoadProgress = Mathf.Clamp01(op.progress / 0.9f);
                if (showLoading)
                {
                    float elapsed = minSeconds > 0f ? Mathf.Clamp01((Time.unscaledTime - startTime) / minSeconds) : 1f;
                    UILoadingScreen.SetProgress(Mathf.Min(LoadProgress, elapsed));
                    if (!op.allowSceneActivation && op.progress >= 0.9f && elapsed >= 1f) op.allowSceneActivation = true;
                }
                yield return null;
            }
            // From here UIBootstrap's sceneLoaded callback calls OnSceneLoaded, which applies the rule and loads additive scenes.
        }

        static IEnumerator LoadAdditives(SceneRule rule, Scene primary)
        {
            foreach (var a in rule.additiveScenes)
            {
                if (!a.IsValid) continue;
                var existing = SceneManager.GetSceneByName(a.name);
                if (existing.IsValid() && existing.isLoaded) continue;    // e.g. already open in the editor
                if (!Application.CanStreamedLevelBeLoaded(a.name)) { Debug.LogError($"[UI] Additive scene '{a.name}' is not in Build Settings."); continue; }
                var op = SceneManager.LoadSceneAsync(a.LoadKey, LoadSceneMode.Additive);
                if (op == null) continue;
                while (!op.isDone) yield return null;
            }
            if (primary.IsValid() && primary.isLoaded) SceneManager.SetActiveScene(primary);
            FinishLoad(primary.name);
        }

        static void FinishLoad(string sceneName)
        {
            LoadProgress = 1f;
            IsLoading = false;
            SceneLoadFinished?.Invoke(sceneName);
        }

        /// <summary>The VisualElement root of a screen, for scripts that fill it with content (inventory slots etc.). Null if unknown/not ready.</summary>
        public static VisualElement GetRoot(string id) => TryGet(id, out var s, false) ? s.root : null;

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static void SetTheme(int index)
        {
            if (config == null || config.themes == null || index < 0 || index >= config.themes.Count) return;
            theme = index;
            PlayerPrefs.SetInt(ThemePref, index);
            foreach (var s in screens.Values) ApplyTheme(s);
        }

        // ------------------------------------------------------------------ scene handling (called by UIBootstrap)

        static bool sceneHandled;

        /// <summary>Safety net: if the sceneLoaded event was missed for the very first scene, handle the active scene once the UI is ready.</summary>
        internal static void EnsureSceneHandled()
        {
            if (sceneHandled) return;
            Debug.Log("[UI] sceneLoaded was not received for the first scene; handling the active scene now.");
            OnSceneLoaded(SceneManager.GetActiveScene());
        }

        internal static void OnSceneLoaded(Scene scene)
        {
            sceneHandled = true;
            CloseAll();
            GameState.ResetAll();
            var rule = config.FindSceneRule(scene.name, scene.path);
            IsMenuScene = rule != null
                ? rule.kind == SceneKind.Menu
                : config.mainMenuScene.Matches(scene.name, scene.path);
            Debug.Log($"[UI] Scene '{scene.name}' loaded. Rule found: {(rule != null)}" +
                      (rule != null ? $", kind={rule.kind}, showOnStart='{rule.showOnStart.id}'" : "") + $", menuScene={IsMenuScene}");

            // Menu scenes: shared background behind everything + one common panel anchor (USS class on every screen root).
            UIMenuBackground.SetVisible(IsMenuScene);
            foreach (var sr in screens.Values)
                if (sr.root != null) sr.root.EnableInClassList("in-menu-scene", IsMenuScene);

            if (rule != null)
            {
                if (!string.IsNullOrEmpty(rule.showOnStart.id)) Open(rule.showOnStart.id);
            }
            else
            {
                int opened = 0;
                foreach (var e in config.screens)
                    if (e != null && !e.startHidden && !string.IsNullOrEmpty(e.id)) { Open(e.id); opened++; }
                if (opened == 0)
                    Debug.LogWarning($"[UI] Scene '{scene.name}' has no Scene Rule and no screen with Start Hidden off, so nothing opened. Add a Scene Rule in the UIConfig.");
            }
            ApplyCursor();

            if (rule != null && rule.additiveScenes != null && rule.additiveScenes.Count > 0)
            {
                IsLoading = true;
                runner.StartCoroutine(LoadAdditives(rule, scene));
            }
            else FinishLoad(scene.name);
        }

        public static void ApplyCursor()
        {
            if (config == null || !config.lockCursorInGameplay) return;
            bool lockIt = !IsMenuScene && !GameState.IsPaused;
            UnityEngine.Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !lockIt;
        }

        // ------------------------------------------------------------------ internals

        static bool TryGet(string id, out ScreenRuntime s, bool warn = true)
        {
            s = null;
            if (string.IsNullOrEmpty(id)) { if (warn) Debug.LogWarning("[UI] No screen id given."); return false; }
            if (!screens.TryGetValue(id, out s)) { if (warn) Debug.LogWarning($"[UI] Unknown screen '{id}'. Check the UIConfig screens list."); return false; }
            if (s.root == null) { if (warn) Debug.LogWarning($"[UI] Screen '{id}' is not ready yet."); return false; }
            return true;
        }

        static void BringToFront(ScreenRuntime s) { s.doc.sortingOrder = ++sortCounter; }

        static void RefreshVisibility()
        {
            bool hide = false;
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                var s = stack[i];
                s.root.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
                if (s.entry.hidesScreensBelow) hide = true;
            }
        }

        static void ShowTabInternal(ScreenRuntime s, int index)
        {
            if (s.tabPanels == null) { Debug.LogWarning($"[UI] Screen '{s.entry.id}' has no tabs."); return; }
            if (index < 0 || index >= s.tabPanels.Length) { Debug.LogWarning($"[UI] Screen '{s.entry.id}' has no tab {index}."); return; }
            s.currentTab = index;
            for (int i = 0; i < s.tabPanels.Length; i++)
            {
                if (s.tabPanels[i] != null) s.tabPanels[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
                if (s.tabButtons[i] != null) s.tabButtons[i].EnableInClassList("tab--active", i == index);
            }
        }

        static void Focus(ScreenRuntime s)
        {
            VisualElement target = null;
            if (!string.IsNullOrWhiteSpace(s.entry.defaultFocusButton)) target = s.root.Q<Button>(s.entry.defaultFocusButton);
            else if (s.tabButtons != null && s.currentTab >= 0 && s.currentTab < s.tabButtons.Length) target = s.tabButtons[s.currentTab];
            if (target == null) return;
            s.root.schedule.Execute(() => target.Focus()).ExecuteLater(1);
        }

        static void ApplyTheme(ScreenRuntime s)
        {
            if (s.root == null) return;
            if (s.appliedTheme != null) { s.root.styleSheets.Remove(s.appliedTheme); s.appliedTheme = null; }
            if (s.appliedStyle != null) { s.root.styleSheets.Remove(s.appliedStyle); s.appliedStyle = null; }
            if (config.themes != null && theme >= 0 && theme < config.themes.Count && config.themes[theme] != null)
            {
                s.appliedTheme = config.themes[theme];
                s.root.styleSheets.Add(s.appliedTheme);
            }
            // The UI Style asset (if assigned) is added LAST, so its values override the theme.
            if (config.style != null && config.style.generatedSheet != null)
            {
                s.appliedStyle = config.style.generatedSheet;
                s.root.styleSheets.Add(s.appliedStyle);
            }
        }
    }
}
