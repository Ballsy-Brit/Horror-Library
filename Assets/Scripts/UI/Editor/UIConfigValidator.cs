using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI.EditorTools
{
    public static class UIConfigValidator
    {
        public struct Issue { public bool error; public string text; }

        public static List<Issue> Validate(UIConfig c)
        {
            var issues = new List<Issue>();
            void Err(string t) => issues.Add(new Issue { error = true, text = t });
            void Warn(string t) => issues.Add(new Issue { error = false, text = t });

            // ---- screens
            var ids = new HashSet<string>();
            foreach (var e in c.screens)
            {
                if (e == null) { Err("A screen entry is null."); continue; }
                if (string.IsNullOrWhiteSpace(e.id)) { Err("A screen has an empty id."); continue; }
                if (!ids.Add(e.id)) Err($"Duplicate screen id '{e.id}'.");
            }

            foreach (var e in c.screens)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.id)) continue;
                string p = $"[{e.id}] ";

                if (e.prefab == null) { Err(p + "prefab is not assigned."); continue; }
                var doc = e.prefab.GetComponentInChildren<UIDocument>(true);
                if (doc == null) { Err(p + "prefab has no UIDocument."); continue; }
                if (doc.visualTreeAsset == null) { Err(p + "UIDocument has no UXML (Source Asset)."); continue; }
                if (doc.panelSettings == null && c.panelSettings == null) Err(p + "no PanelSettings (neither on the prefab nor in the config).");

                var extra = e.prefab.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var mb in extra)
                {
                    if (mb == null) { Warn(p + "prefab has a Missing Script component (run Tools > UI > Remove Missing Scripts From Screen Prefabs)."); break; }
                    if (!(mb is UIDocument)) { Warn(p + $"prefab has an extra component '{mb.GetType().Name}'. Screen prefabs should hold only a UIDocument."); }
                }

                var tree = doc.visualTreeAsset.CloneTree();
                void CheckButton(string name, string what)
                {
                    if (string.IsNullOrWhiteSpace(name)) { Err(p + what + ": name is empty."); return; }
                    if (tree.Q<Button>(name) != null) return;
                    if (tree.Q<VisualElement>(name) != null) Err(p + $"{what} '{name}' exists but is not a Button.");
                    else Err(p + $"{what} '{name}' not found in the UXML (names are case-sensitive).");
                }

                if (!string.IsNullOrWhiteSpace(e.defaultFocusButton)) CheckButton(e.defaultFocusButton, "defaultFocusButton");

                if (e.buttons != null)
                    foreach (var b in e.buttons)
                    {
                        if (b == null || b.action == ButtonAction.None && string.IsNullOrWhiteSpace(b.buttonName)) continue;
                        CheckButton(b.buttonName, "button");
                        bool needsTarget = b.action == ButtonAction.OpenScreen || b.action == ButtonAction.CloseScreen || b.action == ButtonAction.ToggleScreen;
                        if (needsTarget && !ids.Contains(b.targetScreen.id ?? "")) Err(p + $"button '{b.buttonName}' ({b.action}) targets missing screen '{b.targetScreen.id}'.");
                        if (b.action == ButtonAction.ShowTab && !string.IsNullOrEmpty(b.targetScreen.id) && !ids.Contains(b.targetScreen.id)) Err(p + $"button '{b.buttonName}' ShowTab targets missing screen '{b.targetScreen.id}'.");
                        if (b.action == ButtonAction.LoadScene && !b.scene.IsValid) Err(p + $"button '{b.buttonName}' is LoadScene but no scene is assigned.");
                        if (b.action == ButtonAction.LoadNextScene && c.sceneOrder.Count < 2) Err(p + $"button '{b.buttonName}' is LoadNextScene but Scene Order has fewer than 2 scenes.");
                    }

                if (e.tabs != null && e.tabs.Count > 0)
                {
                    if (e.defaultTab < 0 || e.defaultTab >= e.tabs.Count) Err(p + "defaultTab is out of range.");
                    for (int i = 0; i < e.tabs.Count; i++)
                    {
                        var t = e.tabs[i];
                        if (t == null) continue;
                        CheckButton(t.tabButtonName, $"tab {i} button");
                        if (string.IsNullOrWhiteSpace(t.panelName) || tree.Q<VisualElement>(t.panelName) == null)
                            Err(p + $"tab {i} panel '{t.panelName}' not found in the UXML.");
                    }
                }

                if (e.settings != null)
                    foreach (var s in e.settings)
                    {
                        if (s == null) continue;
                        var el = tree.Q<VisualElement>(s.elementName);
                        if (el == null) Err(p + $"settings element '{s.elementName}' not found in the UXML.");
                        else if (!(el is Slider) && !(el is SliderInt) && !(el is Toggle) && !(el is DropdownField)) Err(p + $"settings element '{s.elementName}' must be a Slider, SliderInt, Toggle or DropdownField.");
                        if (string.IsNullOrWhiteSpace(s.key)) Err(p + $"settings element '{s.elementName}' has no key.");
                    }
            }

            if (!ids.Contains(c.pauseScreenId ?? "")) Err($"pauseScreenId '{c.pauseScreenId}' is not a defined screen.");

            // ---- scenes
            var buildScenes = new Dictionary<string, bool>();
            foreach (var bs in EditorBuildSettings.scenes) buildScenes[bs.path] = bs.enabled;
            void CheckScene(SceneRef r, string what)
            {
                if (!r.IsValid) { Err($"{what} is not assigned."); return; }
                string path = AssetDatabase.GUIDToAssetPath(r.guid);
                if (string.IsNullOrEmpty(path)) { Err($"{what} '{r.name}': the scene asset no longer exists. Re-assign it."); return; }
                if (!buildScenes.TryGetValue(path, out bool enabled)) Err($"{what} '{r.name}' is not in Build Settings. Click 'Add scenes to Build Settings'.");
                else if (!enabled) Err($"{what} '{r.name}' is in Build Settings but unchecked.");
            }
            CheckScene(c.mainMenuScene, "mainMenuScene");
            CheckScene(c.gameScene, "gameScene");
            foreach (var r in c.sceneOrder) CheckScene(r, "sceneOrder entry");
            foreach (var r in c.sceneRules)
            {
                if (r == null) continue;
                CheckScene(r.scene, "scene rule scene");
                if (!string.IsNullOrEmpty(r.showOnStart.id) && !ids.Contains(r.showOnStart.id)) Err($"scene rule '{r.scene.name}': showOnStart '{r.showOnStart.id}' is not a defined screen.");
                if (r.additiveScenes != null) foreach (var a in r.additiveScenes) CheckScene(a, $"additive scene of '{r.scene.name}'");
            }
            if (c.mainMenuScene.IsValid && c.FindSceneRule(c.mainMenuScene.name, c.mainMenuScene.path) == null)
                Warn("No scene rule for the main menu scene: it would be treated as Gameplay and show no start screen.");

            // The player starts at the first enabled scene in Build Settings.
            SceneRef expectedFirst = c.sceneOrder.Count > 0 ? c.sceneOrder[0] : c.mainMenuScene;
            if (expectedFirst.IsValid)
            {
                string expectedPath = AssetDatabase.GUIDToAssetPath(expectedFirst.guid);
                foreach (var bs in EditorBuildSettings.scenes)
                {
                    if (!bs.enabled) continue;
                    if (!string.IsNullOrEmpty(expectedPath) && bs.path != expectedPath)
                        Warn($"The first scene in Build Settings is '{System.IO.Path.GetFileNameWithoutExtension(bs.path)}', so a build will start there. Expected '{expectedFirst.name}' first (drag it to the top of the Build Settings list).");
                    break;
                }
            }

            // ---- input
            if (c.inputAsset == null) Err("inputAsset is not assigned (gameplay maps cannot be disabled while paused).");
            else
                foreach (var m in c.gameplayMaps)
                    if (!string.IsNullOrWhiteSpace(m) && c.inputAsset.FindActionMap(m, false) == null) Err($"gameplay map '{m}' does not exist in the input asset.");

            foreach (var h in c.hotkeys)
            {
                if (h == null) continue;
                if (h.action == null) { Err($"hotkey '{h.label}': action is not assigned."); continue; }
                if (h.action.action != null && c.gameplayMaps != null && h.action.action.actionMap != null &&
                    System.Array.IndexOf(c.gameplayMaps, h.action.action.actionMap.name) >= 0)
                    Warn($"hotkey '{h.label}' lives in gameplay map '{h.action.action.actionMap.name}' which is disabled while paused. Move it to a 'Menus' map.");
                bool needsScreen = h.behaviour != HotkeyBehaviour.BackOrPause;
                if (needsScreen && !ids.Contains(h.screen.id ?? "")) Err($"hotkey '{h.label}': screen '{h.screen.id}' is not defined.");
            }

            // ---- look
            if (c.panelSettings == null) Warn("panelSettings is not assigned in the config.");
            if (c.themes != null && c.themes.Count > 0 && c.defaultTheme >= c.themes.Count) Err("defaultTheme is out of range.");
            if (c.audioMixer == null && c.mixerParams != null && c.mixerParams.Count > 0) Warn("No AudioMixer assigned: volume settings will be stored but not applied.");

            // ---- style: layout + shaders
            var st = c.style;
            if (st != null)
            {
                if (st.generatedSheet == null) Warn("UI Style has no generated USS yet (open the UI Style and press 'Regenerate USS now').");
                if (st.worldPanelHeightPercent < 60) Warn("UI Style: World panel height is below 60% of the screen, tabs and content may get cramped.");
                if (st.closeButtonHeight > 120) Warn("UI Style: the close button height is very large.");

                bool anyShader = st.panelMaterial != null || st.buttonMaterial != null || st.titleMaterial != null || st.menuBackgroundMaterial != null;
                if (st.shaderBindings != null)
                    foreach (var b in st.shaderBindings)
                    {
                        if (b == null) continue;
                        if (b.material != null) anyShader = true;
                        if (b.material != null && string.IsNullOrWhiteSpace(b.target)) Warn("UI Style > Shader Bindings: an entry has a material but no target.");
                        if (!string.IsNullOrWhiteSpace(b.onlyScreenId) && !ids.Contains(b.onlyScreenId.Trim())) Warn($"UI Style > Shader Bindings: screen id '{b.onlyScreenId}' is not defined.");
                    }
                if (st.screenText != null)
                    foreach (var t in st.screenText)
                    {
                        if (t == null) continue;
                        if (string.IsNullOrWhiteSpace(t.screenId)) Warn("UI Style > Text per screen: an entry has no screen id.");
                        else if (!ids.Contains(t.screenId.Trim())) Warn($"UI Style > Text per screen: screen id '{t.screenId}' is not defined in the UIConfig.");
                    }
                if (anyShader && !UIShaders.IsSupported) Warn("UI Style has shader materials, but this Unity version is older than 6.3: they are ignored.");
            }

            return issues;
        }
    }
}
