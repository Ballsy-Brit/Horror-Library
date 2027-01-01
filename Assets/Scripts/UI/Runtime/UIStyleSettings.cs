using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace MyGame.UI
{
    public enum MenuBackgroundMode { SolidColor, Image, Video, LiveScene }
    public enum BackgroundFit { Cover, Contain, Stretch }
    public enum MenuHorizontal { Left, Center, Right }
    public enum MenuVertical { Top, Center, Bottom }
    /// <summary>Default = leave the look from the UXML / USS exactly as it is today.</summary>
    public enum TextAlignOption { Default, Left, Center, Right }
    /// <summary>Where a subtitle / hint line sits inside its panel. Default = where the UXML puts it.</summary>
    public enum LinePlacement { Default, Top, Bottom }
    /// <summary>UseGlobal = follow the global Show checkbox.</summary>
    public enum LineVisibility { UseGlobal, Show, Hide }
    /// <summary>Horizontal position of a button inside its panel. Default = stretch across the panel (today's look).</summary>
    public enum ButtonPlacement { Default, Left, Center, Right }

    /// <summary>
    /// ONE place for the look of every menu screen. Assign it to UIConfig > Style.
    /// Colours, opacity, sizes and font are written into a generated USS file (see "Generated Sheet") every time you
    /// change something here, so it works with hover/focus states and updates live in the editor.
    /// Title/logo/tagline are applied to the main menu when it is created.
    /// Create via: Create > Practice3D > UI Style.
    /// </summary>
    [CreateAssetMenu(fileName = "UIStyle", menuName = "Practice3D/UI Style")]
    public class UIStyleSettings : ScriptableObject
    {
        [Tooltip("Darkness of the full-screen overlay behind Pause, Settings and World. 0 = see-through, 1 = solid.")]
        [Range(0f, 1f)] public float backdropOpacity = 0.82f;
        [Tooltip("Opacity of the menu panels (the boxes holding buttons/tabs).")]
        [Range(0f, 1f)] public float panelOpacity = 0.94f;

        public Color backdrop = Color.black;
        [Tooltip("Menu background colour (used by the SolidColor background mode).")]
        public Color background = new Color32(3, 3, 4, 255);
        public Color panel = new Color32(7, 7, 9, 255);
        public Color border = new Color32(115, 15, 22, 255);
        public Color text = new Color32(226, 218, 210, 255);
        public Color textDim = new Color32(130, 122, 117, 255);
        public Color accent = new Color32(215, 32, 44, 255);
        public Color accentHover = new Color32(244, 55, 63, 255);
        public Color button = new Color32(22, 19, 21, 255);
        public Color buttonHover = new Color32(60, 20, 24, 255);

        [Tooltip("Optional TTF/OTF. Empty = Unity default font.")]
        public Font font;
        [Min(8)] public int titleSize = 56;
        [Min(8)] public int buttonSize = 16;
        [Min(8)] public int hintSize = 12;

        // ---- Menu panels (Main menu, Pause, Settings, Confirm) ----
        [Min(200)] public int mainPanelWidth = 430;
        [Tooltip("Tick = the panel grows with its content (the old behaviour). Untick to use the fixed height below.")]
        public bool mainPanelHeightAuto = true;
        [Tooltip("Fixed height in px, used only when Auto Height is OFF. The default is roughly the height the panel has with auto height.")]
        [Min(100)] public int mainPanelHeight = 600;
        [Tooltip("The panel never gets wider than this % of the screen (small screens).")]
        [Range(20, 100)] public int mainPanelMaxWidthPercent = 45;

        [Min(200)] public int pausePanelWidth = 420;
        [Tooltip("Tick = the panel grows with its content (the old behaviour). Untick to use the fixed height below.")]
        public bool pausePanelHeightAuto = true;
        [Tooltip("Fixed height in px, used only when Auto Height is OFF. The default is roughly the height the panel has with auto height.")]
        [Min(100)] public int pausePanelHeight = 440;
        [Range(20, 100)] public int pausePanelMaxWidthPercent = 70;

        [Min(300)] public int settingsPanelWidth = 680;
        [Tooltip("Tick = the panel grows with its content (the old behaviour). Untick to use the fixed height below.")]
        public bool settingsPanelHeightAuto = true;
        [Tooltip("Fixed height in px, used only when Auto Height is OFF. The default is roughly the height the panel has with auto height.")]
        [Min(100)] public int settingsPanelHeight = 470;
        [Range(20, 100)] public int settingsPanelMaxWidthPercent = 90;

        [Tooltip("Width of the confirm dialogs (ConfirmQuit, SaveConfirm).")]
        [Min(200)] public int confirmPanelWidth = 420;
        [Tooltip("Inner padding of every menu panel (not the World screen).")]
        [Min(0)] public int menuPanelPadding = 24;

        // ---- World screen (Inventory / Journal / Map) ----
        [Tooltip("World screen (inventory/journal/map) size in % of the screen.")]
        [Range(50, 100)] public int worldPanelWidthPercent = 96;
        [Range(50, 100)] public int worldPanelHeightPercent = 94;
        [Tooltip("Height of the tab buttons (INVENTORY / JOURNAL / MAP, and the Settings tabs).")]
        [Min(20)] public int tabHeight = 38;

        // World > Journal
        [Tooltip("Width of the quest/entry list on the left. Long titles wrap inside it and the list scrolls.")]
        [Min(120)] public int journalListWidth = 280;

        // World > Inventory
        [Tooltip("Width of the item info panel on the right.")]
        [Min(160)] public int inventoryInfoWidth = 340;
        [Tooltip("Width and height of one inventory slot.")]
        [Min(32)] public int itemSlotSize = 84;
        [Tooltip("Gap around each slot.")]
        [Min(0)] public int itemSlotSpacing = 5;
        [Tooltip("Height of the big item preview image.")]
        [Min(60)] public int itemPreviewHeight = 260;

        // World > Map
        [Tooltip("Minimum height of the map area.")]
        [Min(100)] public int mapMinHeight = 240;

        // ---- Buttons: ONE global style for every menu button, optional per-screen overrides ----
        [Tooltip("Applies to every button of every menu screen (Main, Pause, Settings, World, Confirm, Save/Load...). Text size comes from 'Button Size' in Typography.")]
        public ButtonStyle buttons = new ButtonStyle();
        [Tooltip("Text size of the tab buttons (INVENTORY / JOURNAL / MAP, Settings tabs).")]
        [Min(8)] public int tabTextSize = 14;
        [Tooltip("Buttons with the USS class 'button--close' (the World screen CLOSE button). 0 = full width of the panel.")]
        [Min(0)] public int closeButtonWidth = 220;
        [Min(20)] public int closeButtonHeight = 44;
        [Tooltip("Where the close button sits inside the panel.")]
        public MenuHorizontal closeButtonAlign = MenuHorizontal.Center;

        [Tooltip("Tick 'Enabled' to give this screen its own button look instead of the global one.")]
        public ButtonOverride mainButtons = new ButtonOverride();
        public ButtonOverride pauseButtons = new ButtonOverride();
        public ButtonOverride settingsButtons = new ButtonOverride();
        public ButtonOverride worldButtons = new ButtonOverride();
        public ButtonOverride confirmButtons = new ButtonOverride();
        public ButtonOverride saveLoadButtons = new ButtonOverride();

        // ---- Settings screen ----
        [Tooltip("Width of the label column (Fullscreen, Master Volume...).")]
        [Min(60)] public int settingsLabelWidth = 190;
        [Tooltip("Minimum height of the tab content area, so switching tabs does not resize the panel.")]
        [Min(0)] public int settingsContentMinHeight = 220;

        [Tooltip("SolidColor: flat colour (the 'Background' colour above). Image: a texture. Video: a looping clip (no sound). LiveScene: nothing is drawn, your 3D menu scene shows through.")]
        public MenuBackgroundMode backgroundMode = MenuBackgroundMode.SolidColor;
        [Tooltip("Used by Image mode.")]
        public Texture backgroundImage;
        [Tooltip("Cover = fills the screen and crops; Contain = whole image with bars; Stretch = distorts.")]
        public BackgroundFit imageFit = BackgroundFit.Cover;
        [Tooltip("Used by Video mode. Use H.264 mp4 for the best compatibility.")]
        public VideoClip backgroundVideo;
        [Tooltip("Extra darkening over an image, video or live scene so the menu stays readable.")]
        [Range(0f, 1f)] public float backgroundDim = 0.35f;

        public MenuHorizontal menuHorizontal = MenuHorizontal.Left;
        public MenuVertical menuVertical = MenuVertical.Center;
        [Tooltip("Distance from the screen edge when anchored left/right, in % of the screen width.")]
        [Range(0, 40)] public int menuMarginPercent = 8;

        [Tooltip("Your game's name. New lines are allowed.")]
        [TextArea(1, 4)] public string titleText = "THE\nLAST\nROOM";
        [Tooltip("Optional logo image. If set, it replaces the title text.")]
        public Sprite titleSprite;
        [Min(20)] public float logoHeight = 180f;
        public Color titleColor = new Color32(215, 32, 44, 255);
        [Tooltip("Small line under the buttons. Empty = hidden.")]
        public string tagline = "Some doors should stay closed.";

        // ---- Text: screen titles, subtitles, hints (ONE global look + optional per-screen overrides) ----
        // Every value has a "keep as is" setting (Default / 0 / -1), so an existing asset looks exactly like before until you change something.
        [Tooltip("Look of the title on every screen (SETTINGS, LOAD GAME, PAUSED, GAME OVER, LOADING...). The main menu game title keeps using 'Title Size' in Typography.")]
        public TextStyleSettings screenTitleStyle = new TextStyleSettings();
        [Tooltip("The small line under a title (e.g. 'Video, audio and gameplay' on Settings). Off by default; tick to show it on every screen that has one.")]
        public bool showSubtitle = false;
        public LineStyleSettings subtitleStyle = new LineStyleSettings();
        [Tooltip("The small line at the bottom of a screen (e.g. 'Esc resumes'). Untick to hide it everywhere.")]
        public bool showHint = true;
        public LineStyleSettings hintStyle = new LineStyleSettings();
        [Tooltip("Per-screen text: change a title / subtitle / hint text, show or hide it, or give it its own look. Anything left empty / on Default follows the global values above.")]
        public List<ScreenTextEntry> screenText = new List<ScreenTextEntry>();

        // ---- Screen areas (each screen has its own: Settings rows, Confirm message, World > Inventory / Journal / Map) ----
        // 0 / -1 / Default = keep the current look. They apply instantly while you edit in play mode.
        [Tooltip("Settings screen: the label of every row (Fullscreen, Master Volume...).")]
        public TextStyleSettings settingsLabelText = new TextStyleSettings();
        [Tooltip("Settings screen: the value text (dropdown text, slider number).")]
        public TextStyleSettings settingsValueText = new TextStyleSettings();
        [Tooltip("Settings screen: space above AND below every row. -1 = keep.")]
        [Min(-1)] public int settingsRowSpacing = -1;
        [Tooltip("Confirm dialogs: the question text.")]
        public TextStyleSettings confirmMessageText = new TextStyleSettings();

        [Tooltip("World > Inventory: the 'Slots' counter above the grid.")]
        public TextStyleSettings inventoryCountText = new TextStyleSettings();
        [Tooltip("World > Inventory: item name in the info panel.")]
        public TextStyleSettings inventoryInfoTitleText = new TextStyleSettings();
        [Tooltip("World > Inventory: item type line.")]
        public TextStyleSettings inventoryInfoTypeText = new TextStyleSettings();
        [Tooltip("World > Inventory: item description.")]
        public TextStyleSettings inventoryInfoBodyText = new TextStyleSettings();

        [Tooltip("World > Journal: the 'Entries' heading above the quest list.")]
        public TextStyleSettings journalListHeaderText = new TextStyleSettings();
        [Tooltip("World > Journal: every quest in the list on the left.")]
        public TextStyleSettings journalEntryText = new TextStyleSettings();
        [Tooltip("World > Journal: quest name in the details area. Default size 24 (it used to be tiny). Set 0 to get the old size.")]
        public TextStyleSettings journalDetailTitleText = new TextStyleSettings { size = 24 };
        [Tooltip("World > Journal: quest description in the details area. Default size 16 (it used to be tiny). Set 0 to get the old size.")]
        public TextStyleSettings journalDetailBodyText = new TextStyleSettings { size = 16 };
        [Tooltip("World > Journal: inner padding of the details area. -1 = keep.")]
        [Min(-1)] public int journalDetailPadding = -1;
        [Tooltip("World > Journal: the details area never gets wider than this (px). 0 = fill all the remaining space (as before).")]
        [Min(0)] public int journalDetailMaxWidth = 0;

        [Tooltip("World > Map: the 'Wheel: zoom  Drag: pan' hint.")]
        public TextStyleSettings mapHintText = new TextStyleSettings();
        [Tooltip("World > Map: the - / CENTER / + buttons.")]
        public TextStyleSettings mapButtonText = new TextStyleSettings();

        // ---- Loading screen (shown while a scene loads) ----
        [Tooltip("Show the loading screen while scenes load. Needs a screen with the id below in the UIConfig.")]
        public bool showLoadingScreen = true;
        [Tooltip("Id of the loading screen in the UIConfig > Screens list.")]
        public string loadingScreenId = "Loading";
        [Tooltip("One image = a fixed background. Several = a slideshow that cross-fades. Leave empty for the plain dark screen.")]
        public List<Texture> loadingImages = new List<Texture>();
        [Tooltip("Seconds each image stays (slideshow only).")]
        [Min(0.5f)] public float loadingSlideSeconds = 5f;
        [Tooltip("Cross-fade duration between images, in seconds. 0 = hard cut.")]
        [Min(0f)] public float loadingFadeSeconds = 0.6f;
        [Tooltip("Start on a random image and play them in random order.")]
        public bool loadingShuffle = false;
        [Tooltip("Cover = fills the screen and crops; Contain = whole image with bars; Stretch = distorts.")]
        public BackgroundFit loadingImageFit = BackgroundFit.Cover;
        [Tooltip("Darkening over the images so the title and bar stay readable.")]
        [Range(0f, 1f)] public float loadingDim = 0.35f;
        [Tooltip("The loading screen stays at least this long (seconds), so a fast load does not just flash. 0 = as short as the load.")]
        [Min(0f)] public float loadingMinSeconds = 1.5f;
        [Tooltip("Show the progress bar.")]
        public bool showLoadingBar = true;

        // ---- Shaders (Unity 6.3+ with URP, "UI Shader Graph" materials) ----
        [Tooltip("Material applied to every menu panel (.menu-panel, .panel-large, .gameover-panel). It also affects the children, so prefer subtle effects.")]
        public Material panelMaterial;
        [Tooltip("Material applied to every Button (including tabs).")]
        public Material buttonMaterial;
        [Tooltip("Material applied to the main menu title label / logo.")]
        public Material titleMaterial;
        [Tooltip("Material applied to the menu background layer (the place for animated backgrounds).")]
        public Material menuBackgroundMaterial;
        [Tooltip("Anything else: pick a USS class or element Name and a material. Applied when a screen is created.")]
        public List<ShaderBinding> shaderBindings = new List<ShaderBinding>();

        public const string ShaderTipText =
            "Needs Unity 6.3 or newer and the Universal Render Pipeline. Create the shader with Create > Shader Graph > URP > UI Shader Graph, " +
            "make a Material from it and drop it into a slot. A material affects the element AND all its children. On older Unity versions the slots are ignored.";

        public StyleSheet generatedSheet;

#if UNITY_EDITOR
        /// <summary>Raised in the editor when this asset changes; the editor assembly regenerates the USS.</summary>
        public static Action<UIStyleSettings> EditorChanged;
        void OnValidate() { EditorChanged?.Invoke(this); }
#endif
    }

    /// <summary>Everything that shapes a menu button. Sizes in pixels.</summary>
    [Serializable]
    public class ButtonStyle
    {
        [Tooltip("Minimum button height.")]
        [Min(16)] public int height = 44;
        [Tooltip("Text size. (For the global style this is taken from Typography > Button Size.)")]
        [Min(8)] public int textSize = 16;
        [Tooltip("Space between the text and the left/right edge.")]
        [Min(0)] public int paddingHorizontal = 14;
        [Tooltip("Space between the text and the top/bottom edge.")]
        [Min(0)] public int paddingVertical = 0;
        [Tooltip("Space ABOVE and BELOW each button. The gap between two buttons is twice this.")]
        [Min(0)] public int spacing = 8;
        [Tooltip("Gap between letters.")]
        [Range(0f, 8f)] public float letterSpacing = 1.6f;
        [Tooltip("Outline thickness.")]
        [Min(0)] public int borderWidth = 1;
        [Tooltip("Thickness of the coloured bar on the left of a button.")]
        [Min(0)] public int accentBarWidth = 5;
        [Tooltip("Rounded corners.")]
        [Min(0)] public int cornerRadius = 0;
        [Tooltip("Where the label sits inside the button. Default = as before (left in menus, centred in tabs / confirm / close buttons).")]
        public TextAlignOption textAlign = TextAlignOption.Default;
        [Tooltip("Fixed button width in px. 0 = full width of the panel (as before). Does not apply to tabs, Yes/No rows or save slots.")]
        [Min(0)] public int width = 0;
        [Tooltip("Where a button with a fixed Width sits in the panel. Default = stretch.")]
        public ButtonPlacement placement = ButtonPlacement.Default;
    }

    /// <summary>Text look. Every field has a 'keep as is' value, so nothing changes until you set it. Sizes in pixels.</summary>
    [Serializable]
    public class TextStyleSettings
    {
        [Tooltip("Text alignment. Default = keep the current one.")]
        public TextAlignOption align = TextAlignOption.Default;
        [Tooltip("Font size. 0 = keep the current size.")]
        [Min(0)] public int size = 0;
        [Tooltip("Gap between letters. -1 = keep the current spacing.")]
        [Min(-1)] public float letterSpacing = -1f;
        [Tooltip("Extra space between the text and the panel's left edge.")]
        [Min(0)] public int indentLeft = 0;
        [Tooltip("Extra space between the text and the panel's right edge.")]
        [Min(0)] public int indentRight = 0;
        [Tooltip("Space above the text. -1 = keep the current one.")]
        [Min(-1)] public int spaceAbove = -1;
        [Tooltip("Space below the text. -1 = keep the current one.")]
        [Min(-1)] public int spaceBelow = -1;
    }

    /// <summary>A subtitle or hint line: the text look plus where it sits in the panel.</summary>
    [Serializable]
    public class LineStyleSettings : TextStyleSettings
    {
        [Tooltip("Top = directly under the title. Bottom = last element of the panel. Default = where the UXML puts it.")]
        public LinePlacement placement = LinePlacement.Default;
    }

    [Serializable] public class TextStyleOverride { public bool enabled; public TextStyleSettings style = new TextStyleSettings(); }
    [Serializable] public class LineStyleOverride { public bool enabled; public LineStyleSettings style = new LineStyleSettings(); }

    /// <summary>Text settings of ONE screen. Used instead of the global ones only where you change something.</summary>
    [Serializable]
    public class ScreenTextEntry
    {
        [Tooltip("The screen id from the UIConfig (e.g. Settings, Pause, GameOver, Loading). Case-sensitive.")]
        public string screenId;
        [Tooltip("Replaces the title text of this screen. Empty = keep the text from the UXML. (The main menu title is edited under 'Main Menu Title'. Save/Load sets its own title from code, see UIText.Title.)")]
        public string titleText;
        [Tooltip("Replaces the subtitle text. Empty = keep.")]
        public string subtitleText;
        [Tooltip("Replaces the hint text. Empty = keep. (The main menu hint is the Tagline.)")]
        public string hintText;
        public LineVisibility subtitle = LineVisibility.UseGlobal;
        public LineVisibility hint = LineVisibility.UseGlobal;
        [Tooltip("Tick Enabled to give this screen's title its own look instead of the global one.")]
        public TextStyleOverride titleLook = new TextStyleOverride();
        public LineStyleOverride subtitleLook = new LineStyleOverride();
        public LineStyleOverride hintLook = new LineStyleOverride();
    }

    /// <summary>A per-screen button style. Used instead of the global one only when Enabled is ticked.</summary>
    [Serializable]
    public class ButtonOverride
    {
        public bool enabled;
        public ButtonStyle style = new ButtonStyle();
    }

    public enum ShaderTargetType { UssClass, ElementName }

    /// <summary>Applies a (UI Shader Graph) material to the elements matching a USS class or element name.</summary>
    [Serializable]
    public class ShaderBinding
    {
        [Tooltip("Just a note for you.")]
        public string label;
        public ShaderTargetType targetType = ShaderTargetType.UssClass;
        [Tooltip("USS class WITHOUT the dot (e.g. menu-panel) or the UXML element Name, depending on Target Type.")]
        public string target;
        [Tooltip("Only this screen id (e.g. Pause). Empty = every screen.")]
        public string onlyScreenId;
        public Material material;
    }
}
