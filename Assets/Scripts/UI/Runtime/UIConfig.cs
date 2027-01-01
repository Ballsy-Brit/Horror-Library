using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// The single source of truth for the whole UI. Put the asset at Assets/Resources/UIConfig.asset.
    /// Everything is data: screens, buttons, tabs, hotkeys, scene rules, themes, setting defaults.
    /// </summary>
    [CreateAssetMenu(menuName = "Practice3D/UI Config", fileName = "UIConfig")]
    public class UIConfig : ScriptableObject
    {
        [Tooltip("Drag the main menu scene here. Used by the LoadMainMenu button action.")]
        public SceneRef mainMenuScene;
        [Tooltip("Drag the game scene here. Used by LoadGameScene (New Game / Continue).")]
        public SceneRef gameScene;
        [Tooltip("Optional ordered flow, e.g. Splash, MainMenu, Game. The LoadNextScene button action loads the scene after the current one.")]
        public List<SceneRef> sceneOrder = new List<SceneRef>();
        [Tooltip("Per-scene behaviour (menu or gameplay, start screen, extra additive scenes). Scenes NOT listed here are treated as Gameplay with no start screen.")]
        public List<SceneRule> sceneRules = new List<SceneRule>();

        [Tooltip("Every UI screen. Each one is a prefab holding ONLY a UIDocument. Ids must be unique.")]
        public List<ScreenEntry> screens = new List<ScreenEntry>();
        [Tooltip("Screen opened by the BackOrPause hotkey when nothing is open (gameplay scenes only).")]
        public string pauseScreenId = "Pause";

        [Tooltip("Your InputSystem_Actions asset. Needed to disable gameplay maps while paused.")]
        public InputActionAsset inputAsset;
        [Tooltip("Action maps disabled while the game is paused (blocks movement/camera).")]
        public string[] gameplayMaps = { "Player" };
        [Tooltip("Hotkeys. Drag actions from the input asset (keep these in a map that is never disabled, e.g. 'Menus').")]
        public List<HotkeyEntry> hotkeys = new List<HotkeyEntry>();

        [Tooltip("PanelSettings applied to every screen's UIDocument.")]
        public PanelSettings panelSettings;
        [Tooltip("USS files that only redefine :root variables. One is active at a time.")]
        public List<StyleSheet> themes = new List<StyleSheet>();
        [Tooltip("Theme used until the player picks one (index into Themes).")]
        [Min(0)] public int defaultTheme = 0;
        [Tooltip("Colours, opacity, fonts, sizes and the main menu title in one asset. Overrides the active theme. Optional.")]
        public UIStyleSettings style;

        [Tooltip("Lock + hide the cursor in Gameplay scenes while not paused; free it in menus and while paused.")]
        public bool lockCursorInGameplay = true;

        [Tooltip("Defaults and ranges for each setting key. Keys used by the runtime: master_volume, music_volume, sfx_volume, fullscreen, quality, resolution. Any other key (mouse_sensitivity, invert_y...) is just stored for your game code.")]
        public List<SettingDefault> settingDefaults = new List<SettingDefault>();
        [Tooltip("AudioMixer with exposed parameters (optional).")]
        public AudioMixer audioMixer;
        [Tooltip("Maps a setting key to an EXPOSED parameter name of the AudioMixer (value 0..1 is converted to dB).")]
        public List<MixerParam> mixerParams = new List<MixerParam>
        {
            new MixerParam { key = "master_volume", parameter = "MasterVolume" },
            new MixerParam { key = "music_volume",  parameter = "MusicVolume"  },
            new MixerParam { key = "sfx_volume",    parameter = "SfxVolume"    },
        };

        // ---- legacy fields from the first version; migrated automatically in the editor ----
        [HideInInspector, FormerlySerializedAs("pauseMenuPrefab")] public GameObject legacy_pauseMenuPrefab;
        [HideInInspector, FormerlySerializedAs("worldMenuPrefab")] public GameObject legacy_worldMenuPrefab;

        public ScreenEntry FindScreen(string id)
        {
            if (string.IsNullOrEmpty(id) || screens == null) return null;
            for (int i = 0; i < screens.Count; i++)
                if (screens[i] != null && string.Equals(screens[i].id, id, StringComparison.Ordinal)) return screens[i];
            return null;
        }

        public SceneRule FindSceneRule(string sceneName, string scenePath)
        {
            if (sceneRules == null) return null;
            for (int i = 0; i < sceneRules.Count; i++)
                if (sceneRules[i] != null && sceneRules[i].scene.Matches(sceneName, scenePath)) return sceneRules[i];
            return null;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            bool dirty = false;
            dirty |= Migrate(ref legacy_pauseMenuPrefab, "Pause", true, "ResumeButton");
            dirty |= Migrate(ref legacy_worldMenuPrefab, "World", true, "");
            if (dirty) UnityEditor.EditorUtility.SetDirty(this);
        }

        bool Migrate(ref GameObject prefab, string id, bool pauses, string focus)
        {
            if (prefab == null) return false;
            if (FindScreen(id) == null)
                screens.Add(new ScreenEntry { id = id, prefab = prefab, pausesGame = pauses, defaultFocusButton = focus });
            prefab = null;
            return true;
        }
#endif
    }

    /// <summary>Wraps a screen id string. In the Inspector it shows a dropdown of the ids defined in the UIConfig.</summary>
    [Serializable]
    public struct ScreenId
    {
        public string id;
        public override string ToString() => id ?? string.Empty;
        public static implicit operator string(ScreenId s) => s.id;
    }

    [Serializable]
    public class ScreenEntry
    {
        [Tooltip("Unique id, e.g. MainMenu, Pause, Settings, World, GameOver.")]
        public string id;
        [Tooltip("Prefab containing ONLY a UIDocument (UXML assigned). Never put it in a scene.")]
        public GameObject prefab;
        [Tooltip("While open, the game is paused (timeScale 0, gameplay input off, cursor free).")]
        public bool pausesGame;
        [Tooltip("Hidden when created. If false, the screen opens automatically in scenes that have NO scene rule (e.g. a HUD).")]
        public bool startHidden = true;
        [Tooltip("Back (Esc) closes this screen when it is on top. Turn OFF for MainMenu and GameOver.")]
        public bool closeOnBack = true;
        [Tooltip("Optional. When Back (Esc) is pressed while this screen is on top, open THIS screen on top of it instead of closing anything (e.g. MainMenu -> ConfirmQuit). Takes priority over Close On Back.")]
        public ScreenId backOpensScreen;
        [Tooltip("While this screen is open, screens underneath it are hidden (they stay in the stack). Tick for full-screen Settings.")]
        public bool hidesScreensBelow;
        [Tooltip("UXML element name of the Button to focus when opened (keyboard/gamepad). Case-sensitive.")]
        public string defaultFocusButton;
        [Tooltip("Button name -> action. Tab buttons do NOT need an entry here, use Tabs instead.")]
        public List<ButtonBinding> buttons = new List<ButtonBinding>();
        [Tooltip("Optional tabs: tab button name -> panel name. Order = tab index.")]
        public List<TabEntry> tabs = new List<TabEntry>();
        [Tooltip("Tab index shown when the screen opens.")]
        public int defaultTab = 0;
        [Tooltip("Optional: bind Slider / Toggle / DropdownField elements to setting keys.")]
        public List<SettingBinding> settings = new List<SettingBinding>();
    }

    [Serializable]
    public class ButtonBinding
    {
        [Tooltip("UXML element name of the Button (case-sensitive).")]
        public string buttonName;
        public ButtonAction action;
        [Tooltip("For OpenScreen / CloseScreen / ToggleScreen / ShowTab (empty = this screen for ShowTab).")]
        public ScreenId targetScreen;
        [Tooltip("For LoadScene. For LoadMainMenu / LoadGameScene it overrides the config scene when assigned.")]
        public SceneRef scene;
        [Tooltip("For ShowTab.")]
        public int tabIndex;
        [Tooltip("For CustomAction: the id a script registered with UIManager.RegisterAction (e.g. 'Continue').")]
        public string customActionId;
    }

    public enum ButtonAction
    {
        None, OpenScreen, CloseThisScreen, CloseScreen, ToggleScreen, CloseAll,
        ShowTab, LoadMainMenu, LoadGameScene, LoadScene, ReloadScene, QuitToDesktop,
        LoadNextScene,  // loads the scene after the current one in UIConfig.sceneOrder (appended: keeps old saved values valid)
        CustomAction    // runs an action a game script registered with UIManager.RegisterAction(id, ...) (e.g. 'Continue' from the save system)
    }

    [Serializable]
    public class TabEntry
    {
        [Tooltip("UXML name of the tab Button. Gets the USS class 'tab--active' when selected.")]
        public string tabButtonName;
        [Tooltip("UXML name of the panel shown for this tab (display flex/none).")]
        public string panelName;
    }

    [Serializable]
    public class HotkeyEntry
    {
        [Tooltip("Just a note for you.")]
        public string label;
        [Tooltip("Drag the action from the Input Actions asset.")]
        public InputActionReference action;
        public HotkeyBehaviour behaviour;
        [Tooltip("For ToggleScreen / ToggleScreenTab.")]
        public ScreenId screen;
        [Tooltip("For ToggleScreenTab.")]
        public int tabIndex;
        [Tooltip("Ignore this hotkey in Menu scenes. Turn OFF for Back (it must close Settings in the main menu).")]
        public bool gameplayScenesOnly = true;
    }

    public enum HotkeyBehaviour
    {
        BackOrPause,      // nothing open -> open pause screen (gameplay only); otherwise close the top screen
        ToggleScreen,     // open/close a screen
        ToggleScreenTab   // open on this tab; same tab again closes; other tab switches
    }

    [Serializable]
    public class SceneRule
    {
        [Tooltip("The scene this rule applies to (drag the scene asset).")]
        public SceneRef scene;
        public SceneKind kind;
        [Tooltip("Screen opened right after this scene loads, e.g. MainMenu.")]
        public ScreenId showOnStart;
        [Tooltip("Scenes loaded ADDITIVELY, in this order, right after this scene (e.g. Game -> Level01 -> Audio). The main scene stays the active scene.")]
        public List<SceneRef> additiveScenes = new List<SceneRef>();
    }
    public enum SceneKind { Menu, Gameplay }

    [Serializable]
    public class SettingDefault
    {
        public string key;
        public SettingType type;
        public float value;
        [Tooltip("Slider range (used when Max > Min).")] public float min;
        public float max;
    }
    public enum SettingType { Float, Bool }

    [Serializable]
    public class SettingBinding
    {
        [Tooltip("UXML element name of a Slider, SliderInt, Toggle or DropdownField.")] public string elementName;
        [Tooltip("Setting key, e.g. master_volume.")] public string key;
    }

    /// <summary>
    /// A scene reference you assign by dragging the scene asset (no typed names, no typos).
    /// guid/path/name are filled by the editor drawer and kept in sync; at runtime only path/name are used.
    /// </summary>
    [Serializable]
    public struct SceneRef
    {
        public string guid;
        public string path;
        public string name;

        public bool IsValid => !string.IsNullOrEmpty(name);
        /// <summary>What SceneManager is given: the full path when known (unambiguous), otherwise the name.</summary>
        public string LoadKey => !string.IsNullOrEmpty(path) ? path : name;
        public override string ToString() => name ?? string.Empty;

        public bool Matches(string sceneName, string scenePath)
        {
            if (!IsValid) return false;
            if (!string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(scenePath)) return path == scenePath;
            return name == sceneName;
        }

        public static SceneRef FromScene(Scene s) => new SceneRef { name = s.name, path = s.path };
    }

    [Serializable]
    public class MixerParam { public string key; public string parameter; }
}
