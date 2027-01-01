#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MyGame.UI.EditorTools
{
    /// <summary>
    /// Select your HorrorUI shader graph in the Project window, then run
    /// Tools > Practice3D > UI > Create Horror UI Materials.
    /// It makes Panel / Button / Title / Background materials from the SAME shader with different preset values
    /// and assigns them to your UI Style asset (Shaders section). Re-running overwrites those four presets.
    /// </summary>
    public static class HorrorUIMaterialTool
    {
        struct Preset
        {
            public string name;
            public float intensity, tintStrength, sat, contrast, bright, posterize;
            public float grime, grimeScale, scan, scanSpacing, scanScroll, roll, rollSpeed;
            public float grain, grainSize, flicker, flickerSpeed, stutter;
            public float vig, vigRadius, vigSoft, pulse, pulseSpeed, alpha;
            public Color tint, vigColor;
        }

        static Preset Base(string n) => new Preset
        {
            name = n, intensity = 1f, tintStrength = 0.35f, sat = 0.7f, contrast = 1.1f, bright = 1f, posterize = 0f,
            grime = 0.25f, grimeScale = 180f, scan = 0.08f, scanSpacing = 3f, scanScroll = 0.15f, roll = 0.05f, rollSpeed = 0.07f,
            grain = 0.05f, grainSize = 2f, flicker = 0.05f, flickerSpeed = 6f, stutter = 0.01f,
            vig = 0.6f, vigRadius = 0.55f, vigSoft = 0.6f, pulse = 0f, pulseSpeed = 0.9f, alpha = 1f,
            tint = new Color(0.78f, 0.7f, 0.55f), vigColor = new Color(0.12f, 0.01f, 0.01f)
        };

        [MenuItem("Tools/Practice3D/UI/Create Horror UI Materials")]
        static void Create()
        {
            var shader = Selection.activeObject as Shader;
            if (shader == null) shader = Shader.Find("Shader Graphs/HorrorUI");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Horror UI", "Select your HorrorUI shader graph in the Project window first.", "OK");
                return;
            }

            string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader));

            // PANEL: dirty, subtle (it also affects the buttons inside it)
            var panel = Base("HorrorUI_Panel");
            panel.grime = 0.35f; panel.scan = 0.05f; panel.grain = 0.04f; panel.vig = 0.35f; panel.flicker = 0.03f; panel.roll = 0.03f;

            // BUTTON: flickery, slightly harsher
            var button = Base("HorrorUI_Button");
            button.grime = 0.15f; button.scan = 0.1f; button.grain = 0.06f; button.vig = 0f; button.flicker = 0.1f; button.stutter = 0.02f; button.tintStrength = 0.2f;

            // TITLE: blood red heartbeat, strong flicker
            var title = Base("HorrorUI_Title");
            title.grime = 0.1f; title.scan = 0.12f; title.vig = 0f; title.flicker = 0.18f; title.stutter = 0.03f; title.sat = 1f;
            title.tint = new Color(1f, 0.25f, 0.25f); title.tintStrength = 0.5f; title.pulse = 0.5f; title.roll = 0f;

            // BACKGROUND: full atmosphere
            var bg = Base("HorrorUI_Background");
            bg.grime = 0.5f; bg.scan = 0.12f; bg.roll = 0.1f; bg.grain = 0.09f; bg.vig = 0.85f; bg.vigRadius = 0.4f;
            bg.pulse = 0.35f; bg.sat = 0.5f; bg.posterize = 24f; bg.flicker = 0.08f;

            var mPanel = Make(shader, dir, panel);
            var mButton = Make(shader, dir, button);
            var mTitle = Make(shader, dir, title);
            var mBg = Make(shader, dir, bg);

            var guids = AssetDatabase.FindAssets("t:UIStyleSettings");
            if (guids.Length > 0)
            {
                var style = AssetDatabase.LoadAssetAtPath<UIStyleSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
                Undo.RecordObject(style, "Assign Horror UI materials");
                style.panelMaterial = mPanel;
                style.buttonMaterial = mButton;
                style.titleMaterial = mTitle;
                style.menuBackgroundMaterial = mBg;
                EditorUtility.SetDirty(style);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Horror UI] Materials created in " + dir + (guids.Length > 0 ? " and assigned to the UI Style." : ". No UI Style asset found, assign them manually."));
        }

        static Material Make(Shader shader, string dir, Preset p)
        {
            string path = dir + "/" + p.name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;

            m.SetFloat("_Intensity", p.intensity); m.SetColor("_Tint", p.tint); m.SetFloat("_TintStrength", p.tintStrength);
            m.SetFloat("_Saturation", p.sat); m.SetFloat("_Contrast", p.contrast); m.SetFloat("_Brightness", p.bright);
            m.SetFloat("_Posterize", p.posterize);
            m.SetFloat("_GrimeStrength", p.grime); m.SetFloat("_GrimeScale", p.grimeScale);
            m.SetFloat("_ScanStrength", p.scan); m.SetFloat("_ScanSpacing", p.scanSpacing); m.SetFloat("_ScanScroll", p.scanScroll);
            m.SetFloat("_RollStrength", p.roll); m.SetFloat("_RollSpeed", p.rollSpeed);
            m.SetFloat("_GrainStrength", p.grain); m.SetFloat("_GrainSize", p.grainSize);
            m.SetFloat("_FlickerStrength", p.flicker); m.SetFloat("_FlickerSpeed", p.flickerSpeed); m.SetFloat("_StutterChance", p.stutter);
            m.SetColor("_VignetteColor", p.vigColor); m.SetFloat("_VignetteStrength", p.vig);
            m.SetFloat("_VignetteRadius", p.vigRadius); m.SetFloat("_VignetteSoftness", p.vigSoft);
            m.SetFloat("_PulseStrength", p.pulse); m.SetFloat("_PulseSpeed", p.pulseSpeed);
            m.SetFloat("_AlphaMul", p.alpha);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
