using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.UI
{
    /// <summary>
    /// Tiny settings store over PlayerPrefs. Defaults/ranges come from UIConfig.settingDefaults.
    /// Applies: master_volume / music_volume / sfx_volume (AudioMixer), fullscreen, quality, resolution.
    /// Game code reads the rest: UISettings.GetFloat("mouse_sensitivity"), UISettings.GetBool("invert_y").
    /// </summary>
    public static class UISettings
    {
        static UIConfig config;
        static readonly Dictionary<string, SettingDefault> defaults = new Dictionary<string, SettingDefault>(StringComparer.Ordinal);
        static List<Vector2Int> resolutions;

        public static event Action<string> Changed;
        public static event Action<string, float> SettingApplied;

        internal static void Init(UIConfig cfg)
        {
            config = cfg;
            defaults.Clear();
            resolutions = null;
            if (cfg.settingDefaults == null) return;
            foreach (var d in cfg.settingDefaults)
                if (d != null && !string.IsNullOrWhiteSpace(d.key)) defaults[d.key] = d;
        }

        public static float GetFloat(string key)
        {
            if (!PlayerPrefs.HasKey(key) && TryGetLiveDefault(key, out float live)) return live;
            return PlayerPrefs.GetFloat(key, defaults.TryGetValue(key, out var d) ? d.value : 0f);
        }

        public static bool GetBool(string key)
        {
            if (!PlayerPrefs.HasKey(key) && key == "fullscreen" && !defaults.ContainsKey(key)) return Screen.fullScreen;
            return PlayerPrefs.GetInt(key, defaults.TryGetValue(key, out var d) && d.value > 0.5f ? 1 : 0) == 1;
        }

        public static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            Apply(key);
            Changed?.Invoke(key);
        }

        public static void SetBool(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Apply(key);
            Changed?.Invoke(key);
        }

        public static bool TryGetRange(string key, out float min, out float max)
        {
            min = 0; max = 1;
            if (!defaults.TryGetValue(key, out var d) || d.max <= d.min) return false;
            min = d.min; max = d.max;
            return true;
        }

        // ---- dropdown support -------------------------------------------------

        public static List<string> GetChoices(string key)
        {
            var list = new List<string>();
            if (key == "quality") list.AddRange(QualitySettings.names);
            else if (key == "resolution") foreach (var r in Resolutions()) list.Add(r.x + " x " + r.y);
            return list;
        }

        public static int GetChoiceIndex(string key)
        {
            if (key == "resolution" && !PlayerPrefs.HasKey(key))
            {
                var list = Resolutions();
                for (int i = 0; i < list.Count; i++) if (list[i].x == Screen.width && list[i].y == Screen.height) return i;
                return Mathf.Max(0, list.Count - 1);
            }
            return Mathf.RoundToInt(GetFloat(key));
        }

        // ---- applying ---------------------------------------------------------

        internal static void ApplyAll()
        {
            foreach (var key in defaults.Keys)
            {
                if ((key == "quality" || key == "resolution") && !PlayerPrefs.HasKey(key)) continue; // keep the user's current values on first run
                Apply(key);
            }
        }

        static void Apply(string key)
        {
            if (config == null) return;

            if (config.audioMixer != null && config.mixerParams != null)
            {
                foreach (var m in config.mixerParams)
                {
                    if (m == null || m.key != key || string.IsNullOrWhiteSpace(m.parameter)) continue;
                    float v = Mathf.Clamp01(GetFloat(key));
                    if (!config.audioMixer.SetFloat(m.parameter, Mathf.Log10(Mathf.Max(v, 0.0001f)) * 20f))
                        Debug.LogWarning($"[UI] AudioMixer has no exposed parameter '{m.parameter}'.");
                }
            }

            if (key == "master_volume" || key == "music_volume" || key == "sfx_volume")
                SettingApplied?.Invoke(key, Mathf.Clamp01(GetFloat(key)));

            switch (key)
            {
                case "fullscreen":
                    Screen.fullScreenMode = GetBool(key) ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                    break;
                case "quality":
                    QualitySettings.SetQualityLevel(Mathf.Clamp(Mathf.RoundToInt(GetFloat(key)), 0, QualitySettings.names.Length - 1), true);
                    break;
                case "resolution":
                    var list = Resolutions();
                    int i = Mathf.Clamp(Mathf.RoundToInt(GetFloat(key)), 0, list.Count - 1);
                    if (list.Count > 0) Screen.SetResolution(list[i].x, list[i].y, Screen.fullScreenMode);
                    break;
            }
        }

        static bool TryGetLiveDefault(string key, out float value)
        {
            value = 0;
            if (defaults.ContainsKey(key)) return false;
            if (key == "quality") { value = QualitySettings.GetQualityLevel(); return true; }
            return false;
        }

        static List<Vector2Int> Resolutions()
        {
            if (resolutions != null) return resolutions;
            resolutions = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(v)) resolutions.Add(v);
            }
            return resolutions;
        }
    }
}
