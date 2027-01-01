using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.UI.EditorTools
{
    /// <summary>
    /// Turns a UIStyleSettings asset into "<name>.generated.uss" (next to the asset) and keeps it in sync.
    /// The sheet only defines :root variables (+ an optional font rule), exactly like the theme files, so all
    /// hover/focus states keep working. Runs automatically whenever the asset changes.
    /// </summary>
    [InitializeOnLoad]
    public static class UIStyleGenerator
    {
        // Dragging a value fires a change every frame. Regenerating + re-importing the USS for each one piles up and lags,
        // so changes are collected and ONE up-to-date generation runs at most every 0.12 s (always with the latest values).
        static readonly HashSet<UIStyleSettings> pending = new HashSet<UIStyleSettings>();
        static double lastRun;
        const double MinInterval = 0.12;

        static UIStyleGenerator()
        {
            UIStyleSettings.EditorChanged += s =>
            {
                if (s == null) return;
                if (pending.Count == 0) EditorApplication.update += Pump;
                pending.Add(s);
            };
        }

        static void Pump()
        {
            if (EditorApplication.timeSinceStartup - lastRun < MinInterval) return;
            lastRun = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Pump;
            var batch = new List<UIStyleSettings>(pending);
            pending.Clear();
            foreach (var s in batch) Generate(s);
        }

        public static void Generate(UIStyleSettings s)
        {
            if (s == null) return;
            string assetPath = AssetDatabase.GetAssetPath(s);
            if (string.IsNullOrEmpty(assetPath)) return;   // not a saved asset yet

            string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string ussPath = $"{dir}/{s.name}.generated.uss";
            string content = Build(s);

            bool changed = !File.Exists(ussPath) || File.ReadAllText(ussPath) != content;
            if (changed)
            {
                File.WriteAllText(ussPath, content);
                AssetDatabase.ImportAsset(ussPath, ImportAssetOptions.Default);
            }

            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(ussPath);
            if (sheet != null && s.generatedSheet != sheet)
            {
                s.generatedSheet = sheet;
                EditorUtility.SetDirty(s);
                AssetDatabase.SaveAssets();
            }
        }

        static string Build(UIStyleSettings s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("/* GENERATED from the UI Style asset. Do not edit: change the asset instead. */");
            sb.AppendLine(":root, .container, .screen-root, .hud-root, .popup-center, .gameover-root, .loading-screen {");
            Var(sb, "--color-bg", Rgb(s.background));
            Var(sb, "--color-panel", Rgba(s.panel, s.panelOpacity));
            Var(sb, "--color-border", Rgb(s.border));
            Var(sb, "--color-text", Rgb(s.text));
            Var(sb, "--color-text-dim", Rgb(s.textDim));
            Var(sb, "--color-accent", Rgb(s.accent));
            Var(sb, "--color-accent-hover", Rgb(s.accentHover));
            Var(sb, "--color-button", Rgb(s.button));
            Var(sb, "--color-button-hover", Rgb(s.buttonHover));
            Var(sb, "--color-panel-hover", Rgb(s.buttonHover));
            Var(sb, "--color-title", Rgb(s.titleColor));
            Var(sb, "--overlay-color", Rgba(s.backdrop, s.backdropOpacity));
            Var(sb, "--title-size", s.titleSize + "px");
            Var(sb, "--hint-size", s.hintSize + "px");
            Var(sb, "--main-width", s.mainPanelWidth + "px");
            Var(sb, "--pause-width", s.pausePanelWidth + "px");
            Var(sb, "--settings-width", s.settingsPanelWidth + "px");
            Var(sb, "--world-width", s.worldPanelWidthPercent + "%");
            Var(sb, "--world-height", s.worldPanelHeightPercent + "%");
            Var(sb, "--main-max-width", s.mainPanelMaxWidthPercent + "%");
            Var(sb, "--pause-max-width", s.pausePanelMaxWidthPercent + "%");
            Var(sb, "--settings-max-width", s.settingsPanelMaxWidthPercent + "%");
            Var(sb, "--confirm-width", s.confirmPanelWidth + "px");
            Var(sb, "--panel-padding", s.menuPanelPadding + "px");
            Var(sb, "--tab-height", s.tabHeight + "px");
            ButtonVars(sb, s.buttons, s.buttonSize, false);
            Var(sb, "--tab-text-size", s.tabTextSize + "px");
            Var(sb, "--journal-list-width", s.journalListWidth + "px");
            Var(sb, "--inventory-info-width", s.inventoryInfoWidth + "px");
            Var(sb, "--slot-size", s.itemSlotSize + "px");
            Var(sb, "--slot-spacing", s.itemSlotSpacing + "px");
            Var(sb, "--item-preview-height", s.itemPreviewHeight + "px");
            Var(sb, "--map-min-height", s.mapMinHeight + "px");
            Var(sb, "--settings-label-width", s.settingsLabelWidth + "px");
            Var(sb, "--settings-content-min-height", s.settingsContentMinHeight + "px");
            sb.AppendLine("}");

            // Fixed heights (0 = fit content) and the compact close button. These selectors are deliberately MORE specific
            // than the ones in menu.uss / screens.uss so they always win, whatever order the sheets are applied in.
            AppendHeight(sb, ".container .menu-panel.main-panel", s.mainPanelHeightAuto, s.mainPanelHeight);
            AppendHeight(sb, ".container .menu-panel.pause-panel", s.pausePanelHeightAuto, s.pausePanelHeight);
            AppendHeight(sb, ".container .menu-panel.settings-panel", s.settingsPanelHeightAuto, s.settingsPanelHeight);

            // Per-screen button looks: they only redefine the button variables on that screen's panel, so every button
            // inside inherits them. No specificity tricks needed.
            AppendButtonOverride(sb, ".container .menu-panel.main-panel", s.mainButtons);
            AppendButtonOverride(sb, ".container .menu-panel.pause-panel", s.pauseButtons);
            AppendButtonOverride(sb, ".container .menu-panel.settings-panel", s.settingsButtons);
            AppendButtonOverride(sb, ".container .menu-panel.world-panel", s.worldButtons);
            AppendButtonOverride(sb, ".container .menu-panel.confirm-panel", s.confirmButtons);
            AppendButtonOverride(sb, ".container .menu-panel.saveload-panel", s.saveLoadButtons);

            sb.AppendLine();
            sb.AppendLine(".container .menu-panel .button.button--close, .container .panel-large .button.button--close {");
            if (s.closeButtonWidth > 0) sb.AppendLine($"    width: {s.closeButtonWidth}px;");
            else sb.AppendLine("    width: auto;");
            sb.AppendLine($"    align-self: {(s.closeButtonWidth > 0 ? Horizontal(s.closeButtonAlign) : "stretch")};");
            sb.AppendLine($"    height: {s.closeButtonHeight}px;");
            sb.AppendLine($"    min-height: {s.closeButtonHeight}px;");
            sb.AppendLine("}");

            // Menu scenes: every screen shares one anchor, so Main menu / Settings / Confirm line up.
            sb.AppendLine();
            sb.AppendLine(".in-menu-scene .container {");
            sb.AppendLine($"    align-items: {Horizontal(s.menuHorizontal)};");
            sb.AppendLine($"    justify-content: {Vertical(s.menuVertical)};");
            sb.AppendLine($"    padding: 4% {s.menuMarginPercent}%;");
            sb.AppendLine("}");

            if (s.font != null)
            {
                string fp = AssetDatabase.GetAssetPath(s.font);
                if (!string.IsNullOrEmpty(fp))
                {
                    sb.AppendLine();
                    sb.AppendLine(".container, .screen-root, .hud-root, .popup-center, .gameover-root, .loading-screen {");
                    sb.AppendLine($"    -unity-font-definition: url(\"/{fp}\");");
                    sb.AppendLine("}");
                }
            }
            return sb.ToString();
        }

        static void ButtonVars(StringBuilder sb, ButtonStyle b, int textSize, bool isOverride)
        {
            if (b == null) return;
            Var(sb, "--button-size", textSize + "px");
            Var(sb, "--button-height", b.height + "px");
            Var(sb, "--button-pad-h", b.paddingHorizontal + "px");
            Var(sb, "--button-pad-v", b.paddingVertical + "px");
            Var(sb, "--button-gap", b.spacing + "px");
            Var(sb, "--button-letter", b.letterSpacing.ToString("0.##", CultureInfo.InvariantCulture) + "px");
            Var(sb, "--button-border", b.borderWidth + "px");
            Var(sb, "--button-bar", b.accentBarWidth + "px");
            Var(sb, "--button-radius", b.cornerRadius + "px");

            // Label alignment / fixed width / position: only written when changed (the USS fallbacks are the old look).
            // A per-screen override always writes width + position, so it can also switch a global fixed width back off.
            if (b.textAlign != TextAlignOption.Default)
                Var(sb, "--button-align", b.textAlign == TextAlignOption.Left ? "middle-left" : b.textAlign == TextAlignOption.Center ? "middle-center" : "middle-right");
            if (b.width > 0 || isOverride)
                Var(sb, "--button-width", b.width > 0 ? b.width + "px" : "auto");
            if (b.placement != ButtonPlacement.Default || isOverride)
                Var(sb, "--button-self", b.placement == ButtonPlacement.Left ? "flex-start" : b.placement == ButtonPlacement.Center ? "center" : b.placement == ButtonPlacement.Right ? "flex-end" : "auto");
        }

        static void AppendButtonOverride(StringBuilder sb, string selector, ButtonOverride o)
        {
            if (o == null || !o.enabled || o.style == null) return;
            sb.AppendLine();
            sb.AppendLine(selector + " {");
            ButtonVars(sb, o.style, o.style.textSize, true);
            sb.AppendLine("}");
        }

        static void AppendHeight(StringBuilder sb, string selector, bool auto, int height)
        {
            if (auto || height <= 0) return;
            sb.AppendLine();
            sb.AppendLine(selector + " {");
            sb.AppendLine($"    height: {height}px;");
            sb.AppendLine("}");
        }

        static string Horizontal(MenuHorizontal h) { return h == MenuHorizontal.Left ? "flex-start" : h == MenuHorizontal.Right ? "flex-end" : "center"; }
        static string Vertical(MenuVertical v) { return v == MenuVertical.Top ? "flex-start" : v == MenuVertical.Bottom ? "flex-end" : "center"; }

        static void Var(StringBuilder sb, string name, string value) { sb.AppendLine($"    {name}: {value};"); }

        static string Rgb(Color c)
        {
            return $"rgb({B(c.r)}, {B(c.g)}, {B(c.b)})";
        }

        static string Rgba(Color c, float a)
        {
            return $"rgba({B(c.r)}, {B(c.g)}, {B(c.b)}, {Mathf.Clamp01(a).ToString("0.###", CultureInfo.InvariantCulture)})";
        }

        static int B(float v) { return Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }
    }

    [CustomEditor(typeof(UIStyleSettings))]
    public class UIStyleSettingsEditor : UnityEditor.Editor
    {
        // Every size field: used by the "Reset sizes" button.
        static readonly string[] LayoutFields =
        {
            "mainPanelWidth","mainPanelHeightAuto","mainPanelHeight","mainPanelMaxWidthPercent",
            "pausePanelWidth","pausePanelHeightAuto","pausePanelHeight","pausePanelMaxWidthPercent",
            "settingsPanelWidth","settingsPanelHeightAuto","settingsPanelHeight","settingsPanelMaxWidthPercent",
            "confirmPanelWidth","menuPanelPadding",
            "worldPanelWidthPercent","worldPanelHeightPercent","tabHeight","tabTextSize",
            "journalListWidth","inventoryInfoWidth","itemSlotSize","itemSlotSpacing","itemPreviewHeight","mapMinHeight",
            "closeButtonWidth","closeButtonHeight","closeButtonAlign",
            "settingsLabelWidth","settingsContentMinHeight",
            "buttons.height","buttons.textSize","buttons.paddingHorizontal","buttons.paddingVertical","buttons.spacing",
            "buttons.letterSpacing","buttons.borderWidth","buttons.accentBarWidth","buttons.cornerRadius",
            "buttons.textAlign","buttons.width","buttons.placement"
        };

        // Items for one per-screen button override block.
        static string[] ButtonOverrideItems(string field)
        {
            return new[]
            {
                "#Button look for this screen (tick Enabled to replace the global buttons)",
                field + ".enabled",
                field + ".style.height", field + ".style.textSize", field + ".style.paddingHorizontal", field + ".style.paddingVertical",
                field + ".style.spacing", field + ".style.letterSpacing", field + ".style.borderWidth", field + ".style.accentBarWidth", field + ".style.cornerRadius",
                field + ".style.textAlign", field + ".style.width", field + ".style.placement"
            };
        }

        static string[] Join(string[] a, string[] b)
        {
            var r = new string[a.Length + b.Length];
            a.CopyTo(r, 0); b.CopyTo(r, a.Length);
            return r;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var used = new HashSet<string>();

            EditorGUILayout.HelpBox(
                "Look and size of every menu screen, organised per screen. Each change is written to a generated USS file and applies live while the game runs " +
                "(title text/logo apply when the menu is created). Assign this asset to UIConfig > Style.\n" +
                "Order: Colours > Typography > global text > ALL BUTTONS (global) > one section per screen (panel size, its own texts, its own button look) > background, title, shaders.",
                MessageType.Info);

            InspectorKit.Section(serializedObject, used, "style.colors", "1. Colours & Opacity",
                "backdropOpacity", "panelOpacity", "backdrop", "background", "panel", "border", "text", "textDim",
                "accent", "accentHover", "button", "buttonHover");

            InspectorKit.Section(serializedObject, used, "style.type", "2. Typography",
                "font", "titleSize", "hintSize");

            InspectorKit.Section(serializedObject, used, "style.text", "3. Text on ALL screens (titles, subtitles, hints)",
                "#Screen titles (SETTINGS, PAUSED, LOAD GAME...)",
                "screenTitleStyle.align", "screenTitleStyle.size", "screenTitleStyle.letterSpacing", "screenTitleStyle.indentLeft", "screenTitleStyle.indentRight", "screenTitleStyle.spaceAbove", "screenTitleStyle.spaceBelow",
                "#Subtitle (small line under a title)",
                "showSubtitle", "subtitleStyle.placement", "subtitleStyle.align", "subtitleStyle.size", "subtitleStyle.letterSpacing", "subtitleStyle.indentLeft", "subtitleStyle.indentRight", "subtitleStyle.spaceAbove", "subtitleStyle.spaceBelow",
                "#Hint (small line, e.g. 'Esc resumes')",
                "showHint", "hintStyle.placement", "hintStyle.align", "hintStyle.size", "hintStyle.letterSpacing", "hintStyle.indentLeft", "hintStyle.indentRight", "hintStyle.spaceAbove", "hintStyle.spaceBelow");

            InspectorKit.Section(serializedObject, used, "style.buttons", "4. ALL BUTTONS (every menu, global)",
                "#Look of every button", "buttonSize", "buttons.height", "buttons.paddingHorizontal", "buttons.paddingVertical", "buttons.spacing",
                "buttons.letterSpacing", "buttons.borderWidth", "buttons.accentBarWidth", "buttons.cornerRadius",
                "#Label position and width", "buttons.textAlign", "buttons.width", "buttons.placement",
                "#Tabs", "tabHeight", "tabTextSize",
                "#Close button (any Button with class 'button--close')", "closeButtonWidth", "closeButtonHeight", "closeButtonAlign",
                "#All menu panels", "menuPanelPadding");

            // ---- one section per screen: only what that screen really has
            InspectorKit.Section(serializedObject, used, "style.main", "5. Main Menu",
                () => ScreenText("MainMenu"),
                Join(new[] { "#Panel", "mainPanelWidth", "mainPanelMaxWidthPercent", "mainPanelHeightAuto", "mainPanelHeight" }, ButtonOverrideItems("mainButtons")));

            InspectorKit.Section(serializedObject, used, "style.pause", "6. Pause Menu",
                () => ScreenText("Pause"),
                Join(new[] { "#Panel", "pausePanelWidth", "pausePanelMaxWidthPercent", "pausePanelHeightAuto", "pausePanelHeight" }, ButtonOverrideItems("pauseButtons")));

            InspectorKit.Section(serializedObject, used, "style.settings", "7. Settings Screen",
                () => ScreenText("Settings"),
                Join(new[] { "#Panel", "settingsPanelWidth", "settingsPanelMaxWidthPercent", "settingsPanelHeightAuto", "settingsPanelHeight",
                             "#Rows", "settingsLabelWidth", "settingsContentMinHeight", "settingsRowSpacing", "settingsLabelText", "settingsValueText" },
                     ButtonOverrideItems("settingsButtons")));

            InspectorKit.Section(serializedObject, used, "style.confirm", "8. Confirm Dialogs (Quit, Save/Load confirm)",
                () => { ScreenText("ConfirmQuit"); ScreenText("SaveConfirm"); },
                Join(new[] { "#Dialog", "confirmPanelWidth", "confirmMessageText" }, ButtonOverrideItems("confirmButtons")));

            InspectorKit.Section(serializedObject, used, "style.saveload", "9. Save / Load Screen",
                () => ScreenText("SaveLoad"),
                ButtonOverrideItems("saveLoadButtons"));

            InspectorKit.Section(serializedObject, used, "style.world", "10. World Screen (Inventory / Journal / Map)",
                () => ScreenText("World"),
                Join(new[] { "#Whole screen", "worldPanelWidthPercent", "worldPanelHeightPercent",
                             "#INVENTORY tab", "inventoryInfoWidth", "itemSlotSize", "itemSlotSpacing", "itemPreviewHeight",
                             "inventoryCountText", "inventoryInfoTitleText", "inventoryInfoTypeText", "inventoryInfoBodyText",
                             "#JOURNAL tab: quest list (left)", "journalListWidth", "journalListHeaderText", "journalEntryText",
                             "#JOURNAL tab: quest details (right)", "journalDetailMaxWidth", "journalDetailPadding", "journalDetailTitleText", "journalDetailBodyText",
                             "#MAP tab", "mapMinHeight", "mapHintText", "mapButtonText" },
                     ButtonOverrideItems("worldButtons")));

            InspectorKit.Section(serializedObject, used, "style.gameover", "11. Game Over & Loading Screen",
                () => { ScreenText("GameOver"); ScreenText("Loading"); LoadingPreview(); },
                "#Loading screen (images, slideshow, bar)",
                "showLoadingScreen", "loadingScreenId", "loadingImages", "loadingSlideSeconds", "loadingFadeSeconds", "loadingShuffle",
                "loadingImageFit", "loadingDim", "loadingMinSeconds", "showLoadingBar");

            DrawScreenText(used);

            InspectorKit.Section(serializedObject, used, "style.background", "13. Menu Scene: Background",
                "backgroundMode", "backgroundImage", "imageFit", "backgroundVideo", "backgroundDim");

            InspectorKit.Section(serializedObject, used, "style.placement", "14. Menu Scene: Panel Placement",
                "menuHorizontal", "menuVertical", "menuMarginPercent");

            InspectorKit.Section(serializedObject, used, "style.title", "15. Main Menu Title",
                "titleText", "titleSprite", "logoHeight", "titleColor", "tagline");

            DrawShaders(used);

            InspectorKit.Section(serializedObject, used, "style.generated", "Generated (do not edit)", "generatedSheet");

            InspectorKit.Leftovers(serializedObject, used);
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Regenerate USS now")) UIStyleGenerator.Generate((UIStyleSettings)target);
                if (GUILayout.Button("Reset sizes to defaults")) ResetLayout();
            }
        }

        void LoadingPreview()
        {
            EditorGUILayout.Space(4);
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("To see the loading screen: press Play, then use Preview here. Image and slideshow changes update live while it is shown.", MessageType.Info);
                return;
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Preview loading screen")) UILoadingScreen.Preview(true);
            if (GUILayout.Button("Stop preview")) UILoadingScreen.Preview(false);
            EditorGUILayout.EndHorizontal();
        }

        // The text of ONE screen (title / subtitle / hint text, show/hide, own look), shown inside that screen's section.
        // It edits the matching entry of the 'screenText' list (created on demand), so it follows the global text until you change something.
        void ScreenText(string id)
        {
            var list = serializedObject.FindProperty("screenText");
            SerializedProperty el = null;
            int index = -1;
            for (int i = 0; i < list.arraySize; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("screenId").stringValue == id) { el = e; index = i; break; }
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Text of this screen  (" + id + ")", EditorStyles.miniBoldLabel);
            if (el == null)
            {
                if (GUILayout.Button("Customize the text of '" + id + "' (otherwise it follows the global text)"))
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).FindPropertyRelative("screenId").stringValue = id;
                }
                return;
            }
            foreach (var n in new[] { "titleText", "subtitleText", "hintText", "subtitle", "hint", "titleLook", "subtitleLook", "hintLook" })
                EditorGUILayout.PropertyField(el.FindPropertyRelative(n), true);
            if (GUILayout.Button("Remove the custom text of '" + id + "'", GUILayout.Width(240))) list.DeleteArrayElementAtIndex(index);
        }

        // Per-screen text overrides (title / subtitle / hint text, visibility, own look). Only what you change here differs from the global text settings.
        void DrawScreenText(HashSet<string> used)
        {
            used.Add("screenText");
            bool open = EditorPrefs.GetBool("Practice3D.UI.Foldout.style.screentext", false);
            bool now = EditorGUILayout.Foldout(open, "12. Text of any other screen (advanced list)", true);
            if (now != open) EditorPrefs.SetBool("Practice3D.UI.Foldout.style.screentext", now);
            if (!now) return;

            EditorGUILayout.HelpBox("One entry per screen. Empty text / Default / UseGlobal = follow the global text settings. " +
                                    "'Look' blocks only count once Enabled is ticked. Changes show live while the game runs.", MessageType.None);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("screenText"), true);
            EditorGUI.indentLevel--;
            if (GUILayout.Button("Add an entry for every screen of the UIConfig"))
            {
                var cfg = Resources.Load<UIConfig>("UIConfig");
                var list = serializedObject.FindProperty("screenText");
                if (cfg == null) Debug.LogWarning("[UI] UIConfig not found in a Resources folder.");
                else
                {
                    var have = new HashSet<string>();
                    for (int i = 0; i < list.arraySize; i++) have.Add(list.GetArrayElementAtIndex(i).FindPropertyRelative("screenId").stringValue);
                    foreach (var e in cfg.screens)
                    {
                        if (e == null || string.IsNullOrEmpty(e.id) || have.Contains(e.id)) continue;
                        list.arraySize++;
                        var el = list.GetArrayElementAtIndex(list.arraySize - 1);
                        el.FindPropertyRelative("screenId").stringValue = e.id;
                        have.Add(e.id);
                    }
                }
            }
            EditorGUILayout.Space(2);
        }

        void DrawShaders(HashSet<string> used)
        {
            used.UnionWith(new[] { "panelMaterial", "buttonMaterial", "titleMaterial", "menuBackgroundMaterial", "shaderBindings" });
            bool open = EditorPrefs.GetBool("Practice3D.UI.Foldout.style.shaders", false);
            bool now = EditorGUILayout.Foldout(open, "Shaders (UI Shader Graph materials)", true);
            if (now != open) EditorPrefs.SetBool("Practice3D.UI.Foldout.style.shaders", now);
            if (now)
            {
                EditorGUILayout.HelpBox(UIStyleSettings.ShaderTipText, MessageType.Info);
                if (!UIShaders.IsSupported)
                    EditorGUILayout.HelpBox("This Unity version is older than 6.3: the material slots below are ignored at runtime.", MessageType.Warning);
                else
                {
                    var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                    if (rp == null || rp.GetType().Name.IndexOf("Universal", System.StringComparison.OrdinalIgnoreCase) < 0)
                        EditorGUILayout.HelpBox("UI Shader Graph needs the Universal Render Pipeline. The active pipeline is not URP, so these materials may not render.", MessageType.Warning);
                }

                EditorGUI.indentLevel++;
                foreach (var n in new[] { "panelMaterial", "buttonMaterial", "titleMaterial", "menuBackgroundMaterial", "shaderBindings" })
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(n), true);
                EditorGUI.indentLevel--;
            }
        }

        void ResetLayout()
        {
            if (!EditorUtility.DisplayDialog("Reset layout sizes", "Reset every panel, tab, close-button and global button size to its default? (Colours, per-screen button overrides, background and shaders stay.) You can undo this.", "Reset", "Cancel")) return;
            var fresh = CreateInstance<UIStyleSettings>();
            var src = new SerializedObject(fresh);
            Undo.RecordObject(target, "Reset UI layout sizes");
            serializedObject.Update();
            foreach (var n in LayoutFields)
            {
                var a = serializedObject.FindProperty(n);
                var b = src.FindProperty(n);
                if (a == null || b == null) continue;
                if (a.propertyType == SerializedPropertyType.Enum) a.enumValueIndex = b.enumValueIndex;
                else if (a.propertyType == SerializedPropertyType.Integer) a.intValue = b.intValue;
                else if (a.propertyType == SerializedPropertyType.Boolean) a.boolValue = b.boolValue;
                else if (a.propertyType == SerializedPropertyType.Float) a.floatValue = b.floatValue;
            }
            DestroyImmediate(fresh);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
