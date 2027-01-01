using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    [CustomEditor(typeof(UIConfig))]
    public class UIConfigEditor : UnityEditor.Editor
    {
        static bool showHelp;
        List<UIConfigValidator.Issue> last;
        UnityEditor.Editor styleEditor;

        void OnDisable() { if (styleEditor != null) DestroyImmediate(styleEditor); }

        const string Cheat =
@"ADD A SCREEN
  1. Create a UXML (UI Builder). Give every button/panel a unique Name.
  2. Create a prefab with ONLY a UIDocument (Source Asset = your UXML).
  3. Screens > + : set Id, drag the prefab, set Pauses Game / Close On Back / Default Focus Button.
ADD A BUTTON
  Screens > (screen) > Buttons > + : Button Name = UXML name, pick an Action, set Target Screen if needed.
ADD A TAB
  Screens > (screen) > Tabs > + : Tab Button Name + Panel Name. Order = index. Tab buttons need no Buttons entry.
ADD A HOTKEY
  Create the action in the Input Actions asset (map 'Menus'), then Hotkeys > + : drag the action, pick behaviour + screen.
CHANGE THEME
  Add a .uss that only redefines :root variables to Themes. Defaults: Default Theme index. Runtime: UIManager.SetTheme(i).
SCENES
  Drag scene assets into the slots (never type names). Click 'Add scenes to Build Settings' afterwards.
  Scene Order: the flow (Splash, MainMenu, Game...). Button action LoadNextScene follows it.
  Scene Rules > + : scene, Menu/Gameplay, Show On Start, Additive Scenes (loaded after it, in order).
  Unlisted scenes = Gameplay, no start screen.
RESIZE ANYTHING (panels, journal list, inventory slots, close button, rows)
  Look & Layout > UI Style (shown right here) > Layout sections. Height 0 = fit the content.
SHADERS
  Look & Layout > UI Style > Shaders. Unity 6.3+ and URP: drop a UI Shader Graph material into a slot or add a binding.";

        void DrawSections(UIConfig c)
        {
            serializedObject.Update();
            var used = new HashSet<string>();

            InspectorKit.Section(serializedObject, used, "cfg.scenes", "Scenes", "mainMenuScene", "gameScene", "sceneOrder", "sceneRules");
            InspectorKit.Section(serializedObject, used, "cfg.screens", "Screens", "pauseScreenId", "screens");
            InspectorKit.Section(serializedObject, used, "cfg.input", "Input & Cursor", "inputAsset", "gameplayMaps", "hotkeys", "lockCursorInGameplay");
            InspectorKit.Section(serializedObject, used, "cfg.look", "Look: PanelSettings & Themes", "panelSettings", "themes", "defaultTheme", "style");
            InspectorKit.Section(serializedObject, used, "cfg.settings", "Settings (PlayerPrefs) & Audio", "settingDefaults", "audioMixer", "mixerParams");
            InspectorKit.Leftovers(serializedObject, used);
            serializedObject.ApplyModifiedProperties();

            DrawStyleEditor(c);
        }

        // The UI Style asset (sizes, colours, background, shaders) is edited right here, so UIConfig is the one place to go.
        void DrawStyleEditor(UIConfig c)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Look & Layout (UI Style)", EditorStyles.boldLabel);
            if (c.style == null)
            {
                EditorGUILayout.HelpBox("No UI Style assigned. Sizes, colours, the background and shaders are edited in a UI Style asset.", MessageType.Info);
                if (GUILayout.Button("Create UI Style next to this config and assign it"))
                {
                    string dir = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(c)).Replace('\\', '/');
                    string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/UIStyle.asset");
                    var created = CreateInstance<UIStyleSettings>();
                    AssetDatabase.CreateAsset(created, path);
                    Undo.RecordObject(c, "Assign UI Style");
                    c.style = created;
                    EditorUtility.SetDirty(c);
                    AssetDatabase.SaveAssets();
                    UIStyleGenerator.Generate(created);
                }
                return;
            }

            if (styleEditor == null || styleEditor.target != c.style)
            {
                if (styleEditor != null) DestroyImmediate(styleEditor);
                styleEditor = UnityEditor.Editor.CreateEditor(c.style);
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(c.style.name, EditorStyles.miniLabel);
                    if (GUILayout.Button("Ping asset", GUILayout.Width(80))) EditorGUIUtility.PingObject(c.style);
                }
                styleEditor.OnInspectorGUI();
            }
        }

        public override void OnInspectorGUI()
        {
            var c = (UIConfig)target;

            string path = AssetDatabase.GetAssetPath(c);
            if (!path.Contains("/Resources/") || System.IO.Path.GetFileNameWithoutExtension(path) != "UIConfig")
                EditorGUILayout.HelpBox("This asset must be named 'UIConfig' and live in a folder named 'Resources' (e.g. Assets/Resources/UIConfig.asset), otherwise the bootstrapper cannot find it.", MessageType.Error);

            showHelp = EditorGUILayout.Foldout(showHelp, "How this works", true);
            if (showHelp) EditorGUILayout.HelpBox(Cheat, MessageType.None);

            EditorGUILayout.Space();
            DrawSections(c);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Screens: quick actions", EditorStyles.boldLabel);
            foreach (var e in c.screens)
            {
                if (e == null) continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(e.id) ? "(no id)" : e.id);
                    using (new EditorGUI.DisabledScope(e.prefab == null))
                        if (GUILayout.Button("Ping prefab", GUILayout.Width(100))) EditorGUIUtility.PingObject(e.prefab);
                }
            }

            EditorGUILayout.Space();
            var missing = SceneRefTools.FindMissingInBuild(c);
            if (missing.Count > 0) EditorGUILayout.HelpBox("Not in Build Settings: " + string.Join(", ", missing), MessageType.Warning);
            if (GUILayout.Button("Add scenes to Build Settings"))
            {
                SceneRefTools.SyncAll(c);
                int n = SceneRefTools.AddToBuildSettings(c);
                Debug.Log($"[UI] Build Settings updated ({n} scene(s) added/enabled).");
            }
            if (GUILayout.Button("Validate", GUILayout.Height(28)))
            {
                SceneRefTools.SyncAll(c);
                last = UIConfigValidator.Validate(c);
            }
            if (last != null)
            {
                if (last.Count == 0) EditorGUILayout.HelpBox("Validation passed: 0 errors, 0 warnings.", MessageType.Info);
                foreach (var i in last)
                    EditorGUILayout.HelpBox(i.text, i.error ? MessageType.Error : MessageType.Warning);
            }
        }
    }
}
