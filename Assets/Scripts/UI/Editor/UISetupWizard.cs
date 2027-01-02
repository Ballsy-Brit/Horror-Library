using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MyGame.UI.EditorTools
{
    /// <summary>
    /// Tools > UI > Setup Wizard. Edit-mode helper that:
    ///  1. registers the OPEN scene as Main Menu / Game scene (creates its Scene Rule, adds it to Build Settings),
    ///  2. cleans the open scene (EventSystems, missing scripts, leftover menu objects),
    ///  3. reads the REAL element names from each screen's UXML and fills the buttons/tabs in the UIConfig.
    /// Nothing is ever placed in your scenes.
    /// </summary>
    public class UISetupWizard : EditorWindow
    {
        UIConfig config;
        Vector2 scroll;
        string report = "";

        readonly List<GameObject> esObjs = new List<GameObject>();
        readonly List<GameObject> missingObjs = new List<GameObject>();
        readonly List<GameObject> oldUiObjs = new List<GameObject>();
        readonly Dictionary<GameObject, string> oldUiWhy = new Dictionary<GameObject, string>();
        readonly Dictionary<string, string[]> nameCache = new Dictionary<string, string[]>();
        bool scanned;

        [MenuItem("Tools/UI/Setup Wizard")]
        static void Open() { GetWindow<UISetupWizard>(MyGame.UI.ProjectInfo.Title("UI Setup Wizard")); }

        void OnEnable() { if (config == null) config = Resources.Load<UIConfig>("UIConfig"); }

        void OnGUI()
        {
            if (Application.isPlaying) { EditorGUILayout.HelpBox("Leave Play mode to use the wizard.", MessageType.Info); return; }

            config = (UIConfig)EditorGUILayout.ObjectField("UIConfig", config, typeof(UIConfig), false);
            if (config == null)
            {
                EditorGUILayout.HelpBox("No UIConfig found. Create/move it to Assets/Resources/UIConfig.asset, or drag it here.", MessageType.Warning);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawSceneSection();
            EditorGUILayout.Space(10);
            DrawCleanSection();
            EditorGUILayout.Space(10);
            DrawAutoFillSection();
            EditorGUILayout.Space(10);
            DrawNamesSection();
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Report", EditorStyles.boldLabel);
            report = EditorGUILayout.TextArea(report, GUILayout.MinHeight(110));
            EditorGUILayout.EndScrollView();
        }

        // =====================================================================  1. open scene

        void DrawSceneSection()
        {
            EditorGUILayout.LabelField("1. Register the OPEN scene", EditorStyles.boldLabel);
            var scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorGUILayout.HelpBox("The open scene is not saved yet. Save it first (Ctrl+S).", MessageType.Warning);
                return;
            }

            var rule = config.FindSceneRule(scene.name, scene.path);
            bool isMenu = config.mainMenuScene.Matches(scene.name, scene.path);
            bool isGame = config.gameScene.Matches(scene.name, scene.path);
            EditorGUILayout.LabelField("Scene", scene.path);
            EditorGUILayout.LabelField("Role in config", isMenu ? "Main Menu scene" : isGame ? "Game scene" : "(none)");
            EditorGUILayout.LabelField("Scene Rule", rule == null
                ? "none: treated as Gameplay, NO start screen"
                : $"{rule.kind}, start screen: {(string.IsNullOrEmpty(rule.showOnStart.id) ? "(none)" : rule.showOnStart.id)}, {(rule.additiveScenes == null ? 0 : rule.additiveScenes.Count)} additive scene(s)");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Use as MAIN MENU scene", GUILayout.Height(26))) SetRole(scene, true);
                if (GUILayout.Button("Use as GAME scene", GUILayout.Height(26))) SetRole(scene, false);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add to Scene Order (end)")) AddToOrder(scene);
                if (GUILayout.Button("Add all config scenes to Build Settings"))
                {
                    SceneRefTools.SyncAll(config);
                    report = $"Build Settings: {SceneRefTools.AddToBuildSettings(config)} scene(s) added/enabled.";
                }
            }
        }

        void SetRole(Scene scene, bool menu)
        {
            var r = SceneRefTools.RefFromPath(scene.path);
            Undo.RecordObject(config, "UI scene setup");
            if (menu) config.mainMenuScene = r; else config.gameScene = r;

            var wanted = menu ? SceneKind.Menu : SceneKind.Gameplay;
            var rule = config.FindSceneRule(scene.name, scene.path);
            if (rule == null)
            {
                // reuse a stale rule left over from the old text-based format (scene is empty but kind/start screen survived)
                rule = config.sceneRules.FirstOrDefault(x => x != null && !x.scene.IsValid && x.kind == wanted);
                if (rule == null) { rule = new SceneRule(); config.sceneRules.Add(rule); }
            }
            rule.scene = r;
            rule.kind = wanted;
            if (menu)
            {
                if (config.FindScreen("MainMenu") == null) report = "Warning: there is no screen with id 'MainMenu' in the config yet, so nothing will open on start.\n";
                else report = "";
                rule.showOnStart = new ScreenId { id = "MainMenu" };
            }
            else report = "";

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            int added = SceneRefTools.AddToBuildSettings(config);
            report += $"'{scene.name}' is now the {(menu ? "Main Menu" : "Game")} scene (rule: {wanted}{(menu ? ", start screen MainMenu" : "")}). Build Settings: {added} scene(s) added.";
        }

        void AddToOrder(Scene scene)
        {
            var r = SceneRefTools.RefFromPath(scene.path);
            if (config.sceneOrder.Any(x => x.Matches(scene.name, scene.path))) { report = $"'{scene.name}' is already in Scene Order."; return; }
            Undo.RecordObject(config, "UI scene order");
            config.sceneOrder.Add(r);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            report = $"'{scene.name}' added to Scene Order (position {config.sceneOrder.Count}).";
        }

        // =====================================================================  2. clean

        static readonly string[] OldObjectNames =
            { "PlayerInput_Root", "MenuManager", "UIScreenManager", "SceneLoader", "MenuScreenBridge", "PauseStateBridge", "PauseInputBlocker", "UIRoot", "UI_Root" };

        void DrawCleanSection()
        {
            EditorGUILayout.LabelField("2. Clean the open scene(s)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Removes what causes 'only one active Event System' and 'referenced script is missing'. Menus must NOT live in scenes any more. Save the scene afterwards.", MessageType.None);

            if (GUILayout.Button("Scan open scene(s)")) Scan();
            if (!scanned) return;

            EditorGUILayout.LabelField($"EventSystems: {esObjs.Count}    Objects with missing scripts: {missingObjs.Count}    Possible old menu objects: {oldUiObjs.Count}");

            using (new EditorGUI.DisabledScope(esObjs.Count == 0 && missingObjs.Count == 0))
                if (GUILayout.Button("Remove EventSystems + missing scripts", GUILayout.Height(24)))
                {
                    if (EditorUtility.DisplayDialog("Clean scene(s)", $"Remove {esObjs.Count} EventSystem object(s) and missing scripts on {missingObjs.Count} object(s)?\n(Undo with Ctrl+Z.)", "Clean", "Cancel"))
                        CleanNow();
                }

            foreach (var go in missingObjs.Where(g => g != null && PrefabUtility.IsPartOfPrefabInstance(g)).Take(5))
                EditorGUILayout.HelpBox($"'{go.name}' is part of a prefab instance: its missing script must be removed inside the prefab (open it, or use Tools > UI > Remove Missing Scripts From Screen Prefabs).", MessageType.Warning);

            if (oldUiObjs.Count > 0)
            {
                EditorGUILayout.LabelField("Possible old menu objects (check, then delete the ones you don't need):", EditorStyles.miniBoldLabel);
                foreach (var go in oldUiObjs.ToList())
                {
                    if (go == null) continue;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(go.name + "  (" + oldUiWhy[go] + ")");
                        if (GUILayout.Button("Select", GUILayout.Width(60))) { Selection.activeGameObject = go; EditorGUIUtility.PingObject(go); }
                        if (GUILayout.Button("Delete", GUILayout.Width(60)) &&
                            EditorUtility.DisplayDialog("Delete object", $"Delete '{go.name}' from the scene?", "Delete", "Cancel"))
                        {
                            var sc = go.scene;
                            Undo.DestroyObjectImmediate(go);
                            EditorSceneManager.MarkSceneDirty(sc);
                            Scan();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        void Scan()
        {
            esObjs.Clear(); missingObjs.Clear(); oldUiObjs.Clear(); oldUiWhy.Clear();
            var screenUxml = new Dictionary<VisualTreeAsset, string>();
            foreach (var e in config.screens)
            {
                if (e == null || e.prefab == null) continue;
                var d = e.prefab.GetComponentInChildren<UIDocument>(true);
                if (d != null && d.visualTreeAsset != null) screenUxml[d.visualTreeAsset] = e.id;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                foreach (var root in sc.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        var go = t.gameObject;
                        if (go.GetComponent<EventSystem>() != null) esObjs.Add(go);
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) missingObjs.Add(go);

                        var doc = go.GetComponent<UIDocument>();
                        if (doc != null)
                        {
                            string why = doc.visualTreeAsset != null && screenUxml.TryGetValue(doc.visualTreeAsset, out var sid)
                                ? $"UIDocument duplicating screen '{sid}'"
                                : "UIDocument in scene (keep only if it is a HUD)";
                            oldUiObjs.Add(go); oldUiWhy[go] = why;
                        }
                        else if (System.Array.IndexOf(OldObjectNames, go.name) >= 0)
                        {
                            oldUiObjs.Add(go); oldUiWhy[go] = "old UI object by name";
                        }
                    }
            }
            scanned = true;
        }

        void CleanNow()
        {
            int es = 0, ms = 0, skipped = 0;

            foreach (var go in esObjs.ToList())
            {
                if (go == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) { skipped++; continue; }
                var sc = go.scene;
                bool onlyEs = go.GetComponents<Component>().All(c => c == null || c is Transform || c is EventSystem || c is BaseInputModule);
                if (onlyEs) Undo.DestroyObjectImmediate(go);
                else
                {
                    foreach (var m in go.GetComponents<BaseInputModule>()) Undo.DestroyObjectImmediate(m);
                    foreach (var e in go.GetComponents<EventSystem>()) Undo.DestroyObjectImmediate(e);
                }
                es++;
                EditorSceneManager.MarkSceneDirty(sc);
            }

            foreach (var go in missingObjs.ToList())
            {
                if (go == null) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(go)) { skipped++; continue; }
                Undo.RegisterCompleteObjectUndo(go, "Remove missing scripts");
                ms += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                EditorSceneManager.MarkSceneDirty(go.scene);
            }

            report = $"Removed {es} EventSystem object(s) and {ms} missing script component(s). Skipped {skipped} inside prefab instances. Save the scene (Ctrl+S).";
            Scan();
        }

        // =====================================================================  3. auto-fill from UXML

        void DrawAutoFillSection()
        {
            EditorGUILayout.LabelField("3. Fill buttons and tabs from the real UXML names", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Reads each screen's UXML. Removes bindings whose element does not exist, adds the missing ones by guessing from the name (Resume, Settings, Quit, Main, Back, Retry...), and pairs tab buttons with panels. Always check the Report afterwards. Ctrl+Z undoes it.", MessageType.None);

            if (GUILayout.Button("Auto-fill ALL screens", GUILayout.Height(26)))
            {
                var log = new StringBuilder();
                foreach (var e in config.screens) if (e != null) AutoFill(e, log);
                report = log.ToString();
                nameCache.Clear();
            }

            foreach (var e in config.screens)
            {
                if (e == null) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(e.id) ? "(no id)" : e.id);
                    if (GUILayout.Button("Auto-fill this screen", GUILayout.Width(150)))
                    {
                        var log = new StringBuilder();
                        AutoFill(e, log);
                        report = log.ToString();
                        nameCache.Remove(e.id ?? "");
                    }
                }
            }
        }

        VisualElement LoadTree(ScreenEntry e)
        {
            if (e == null || e.prefab == null) return null;
            var doc = e.prefab.GetComponentInChildren<UIDocument>(true);
            if (doc == null || doc.visualTreeAsset == null) return null;
            return doc.visualTreeAsset.CloneTree();
        }

        static string Stem(string s)
        {
            s = s.ToLowerInvariant();
            foreach (var t in new[] { "button", "btn", "panel", "page", "content", "view", "section", "tab", "_", "-", " " }) s = s.Replace(t, "");
            return s;
        }

        static bool IsPanelName(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("panel") || n.Contains("page") || n.Contains("content") || n.Contains("view") || n.Contains("section");
        }

        void AutoFill(ScreenEntry e, StringBuilder log)
        {
            string id = string.IsNullOrEmpty(e.id) ? "(no id)" : e.id;
            var tree = LoadTree(e);
            if (tree == null) { log.AppendLine($"[{id}] skipped: no prefab / UIDocument / UXML."); return; }

            var buttons = tree.Query<Button>().ToList().Where(b => !string.IsNullOrEmpty(b.name)).Select(b => b.name).ToList();
            var named = tree.Query<VisualElement>().ToList().Where(v => !string.IsNullOrEmpty(v.name)).ToList();
            Undo.RecordObject(config, "UI auto-fill");
            if (e.buttons == null) e.buttons = new List<ButtonBinding>();
            if (e.tabs == null) e.tabs = new List<TabEntry>();

            // ---- tabs
            bool tabsOk = e.tabs.Count > 0 && e.tabs.All(t => t != null && buttons.Contains(t.tabButtonName) && named.Any(v => v.name == t.panelName));
            if (!tabsOk)
            {
                var panels = named.Where(v => !(v is Button) && IsPanelName(v.name)).Select(v => v.name).ToList();
                var tabBtns = buttons.Where(n => n.ToLowerInvariant().Contains("tab")).ToList();
                var pairs = new List<TabEntry>();

                if (tabBtns.Count >= 2)
                    foreach (var tb in tabBtns)
                    {
                        string stem = Stem(tb);
                        string panel = panels.FirstOrDefault(p => Stem(p) == stem) ?? panels.FirstOrDefault(p => stem.Length > 0 && (Stem(p).Contains(stem) || stem.Contains(Stem(p))));
                        pairs.Add(new TabEntry { tabButtonName = tb, panelName = panel ?? "" });
                        if (panel == null) log.AppendLine($"[{id}] tab button '{tb}': no matching panel found. Set its panel by hand.");
                    }
                else
                    foreach (var p in panels)
                    {
                        string btn = buttons.FirstOrDefault(b => Stem(b) == Stem(p));
                        if (btn != null) pairs.Add(new TabEntry { tabButtonName = btn, panelName = p });
                    }

                if (pairs.Count >= 2)
                {
                    pairs = pairs.OrderBy(t => buttons.IndexOf(t.tabButtonName)).ToList();
                    e.tabs = pairs;
                    log.AppendLine($"[{id}] tabs set: " + string.Join(", ", pairs.Select((t, i) => $"{i}={t.tabButtonName}>{t.panelName}")));
                }
                else if (e.tabs.Count > 0)
                    log.AppendLine($"[{id}] tabs still invalid (names not found in UXML) and could not be guessed. Fix by hand using section 4.");
            }
            else log.AppendLine($"[{id}] tabs OK.");

            // ---- buttons
            var tabNames = new HashSet<string>(e.tabs.Where(t => t != null).Select(t => t.tabButtonName));
            int removed = e.buttons.RemoveAll(b => b == null || (!string.IsNullOrEmpty(b.buttonName) && !buttons.Contains(b.buttonName)));
            if (removed > 0) log.AppendLine($"[{id}] removed {removed} binding(s) whose button does not exist in the UXML.");

            var unmatched = new List<string>();
            foreach (var name in buttons)
            {
                if (tabNames.Contains(name)) continue;
                if (e.buttons.Any(b => b.buttonName == name)) continue;
                if (!TryGuess(id, name, out var action, out var target)) { unmatched.Add(name); continue; }
                e.buttons.Add(new ButtonBinding { buttonName = name, action = action, targetScreen = new ScreenId { id = target } });
                log.AppendLine($"[{id}] {name} -> {action}{(string.IsNullOrEmpty(target) ? "" : " " + target)}");
            }
            if (unmatched.Count > 0) log.AppendLine($"[{id}] no action guessed for: {string.Join(", ", unmatched)} (leave unbound, or set by hand).");

            // ---- focus
            if (string.IsNullOrEmpty(e.defaultFocusButton) || !buttons.Contains(e.defaultFocusButton))
            {
                string focus = e.tabs.Count > 0 && buttons.Contains(e.tabs[0].tabButtonName) ? e.tabs[0].tabButtonName
                             : e.buttons.Count > 0 ? e.buttons[0].buttonName
                             : (buttons.Count > 0 ? buttons[0] : "");
                e.defaultFocusButton = focus;
                log.AppendLine($"[{id}] default focus button = '{focus}'.");
            }

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }

        bool TryGuess(string screenId, string name, out ButtonAction action, out string target)
        {
            action = ButtonAction.None;
            target = null;
            string n = name.ToLowerInvariant();
            bool Has(params string[] keys) { foreach (var k in keys) if (n.Contains(k)) return true; return false; }

            if (Has("credit")) return false;

            if (Has("desktop")) { action = ButtonAction.QuitToDesktop; return true; }

            if (Has("main") && Has("menu", "exit", "quit", "return", "back", "title", "home", "to"))
            { action = ButtonAction.LoadMainMenu; return true; }

            if (Has("setting", "option"))
            {
                if (screenId == "Settings" || config.FindScreen("Settings") == null) return false;
                action = ButtonAction.OpenScreen; target = "Settings"; return true;
            }

            if (Has("quit", "exit")) { action = ButtonAction.QuitToDesktop; return true; }
            if (Has("newgame", "new_game", "play", "start")) { action = ButtonAction.LoadGameScene; return true; }

            if (Has("continue", "load"))
            {
                action = screenId == "MainMenu" ? ButtonAction.LoadGameScene : ButtonAction.CloseThisScreen;
                return true;
            }

            if (Has("resume", "unpause")) { action = ButtonAction.CloseThisScreen; return true; }
            if (Has("retry", "restart", "tryagain")) { action = ButtonAction.ReloadScene; return true; }
            if (Has("back", "close", "return", "cancel")) { action = ButtonAction.CloseThisScreen; return true; }
            return false;
        }

        // =====================================================================  4. names viewer

        void DrawNamesSection()
        {
            EditorGUILayout.LabelField("4. Real element names in each UXML (copy from here)", EditorStyles.boldLabel);
            foreach (var e in config.screens)
            {
                if (e == null) continue;
                string key = e.id ?? "";
                if (!nameCache.TryGetValue(key, out var info))
                {
                    var tree = LoadTree(e);
                    if (tree == null) info = new[] { "(no prefab / UIDocument / UXML)", "" };
                    else
                    {
                        var btns = tree.Query<Button>().ToList().Where(b => !string.IsNullOrEmpty(b.name)).Select(b => b.name).ToList();
                        var others = tree.Query<VisualElement>().ToList().Where(v => !string.IsNullOrEmpty(v.name) && !(v is Button)).Select(v => v.name).Take(60).ToList();
                        info = new[] { string.Join(", ", btns), string.Join(", ", others) };
                    }
                    nameCache[key] = info;
                }
                EditorGUILayout.LabelField(string.IsNullOrEmpty(e.id) ? "(no id)" : e.id, EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("Buttons");
                EditorGUILayout.SelectableLabel(info[0], EditorStyles.textField, GUILayout.Height(34));
                EditorGUILayout.LabelField("Other named elements (panels, sliders, labels...)");
                EditorGUILayout.SelectableLabel(info[1], EditorStyles.textField, GUILayout.Height(44));
            }
            if (GUILayout.Button("Refresh names")) nameCache.Clear();
        }
    }
}
