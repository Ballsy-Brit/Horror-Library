# UI System Guide

Everything is driven by **one asset**: `Assets/Resources/UIConfig.asset`.
Select it and you get collapsible sections (they remember if they are open):

| Section | What is in it |
|---|---|
| **Scenes** | main menu / game scene, scene order, per-scene rules |
| **Screens** | every screen (prefab, buttons, tabs, settings bindings), pause screen id |
| **Input & Cursor** | input asset, gameplay maps, hotkeys, cursor lock |
| **Look: PanelSettings & Themes** | PanelSettings, theme USS files, default theme, the UI Style asset |
| **Settings (PlayerPrefs) & Audio** | setting defaults, AudioMixer, mixer params |
| **Look & Layout (UI Style)** | *at the bottom of the same inspector*: colours, **all sizes**, background, title, **shaders** |

The **UI Style** asset (`Create > Practice3D > UI Style`) is shown inside the UIConfig inspector, so you never have to hunt for it.
If none is assigned, press **Create UI Style next to this config and assign it**.
Every change is written to a generated `.generated.uss` and applies live while the game runs in the editor.

---

## 1. Changing sizes and button looks (UI Style, organised per screen)

The UI Style inspector is ordered like this. Everything has a real default value that reproduces the previous look
(except Journal List Width, 200 -> 280).

| # | Section | Contains |
|---|---|---|
| 1 | Colours & Opacity | all colours, backdrop/panel opacity |
| 2 | Typography | font, title size, hint size |
| 3 | **ALL BUTTONS (global)** | one look for **every button in every menu**: height, text size, padding (horizontal/vertical), spacing, letter spacing, border, left accent bar, corner radius. Also tab height/text size, the close button, panel padding |
| 4 | Main Menu | panel width / max width / height, optional own button look |
| 5 | Pause Menu | same |
| 6 | Settings Screen | panel size, label width, content min height, optional own button look |
| 7 | Confirm Dialogs & Save/Load | confirm width, optional own button looks |
| 8 | World Screen | screen size %, Journal list width, Inventory info/slot/preview sizes, Map min height, optional own button look |
| 9-11 | Background, Panel Placement, Title | as before |
| | Shaders | see section 3 |

### Panel heights
Each panel has **Height Auto** (ticked by default = the panel grows with its content, like before) and a **Height** value.
Untick Auto to use the fixed height. The default numbers (Main 600, Pause 440, Settings 470) are close to what the panels measure
with auto height at the default font, so you start from a sensible value instead of 0. They are only used when Auto is off.

### Buttons: global first, overrides only when needed
* Section 3 styles **all** buttons of all menus at once (you never touch single buttons).
* If one screen needs a different look (e.g. smaller buttons in World), open that screen's section, tick **Enabled** under
  "Button look for this screen" and change the values. Unticked = the screen follows the global look.
* Spacing is the space above AND below each button (gap between two buttons = 2x).
* Tabs use Tab Height / Tab Text Size; the World map `-` / `+` / CENTER buttons keep their own small size.
* Game Over and the stand-alone Inventory/Journal/Map panels use the global look too (their default spacing was 6, now follows the global spacing).

### Close button
Any Button with the class `button--close` is compact: Close Button Width (0 = full width), Height, Align (section 3).
The World CLOSE button already has the class; add `button--close` to any other button's `class` in its UXML (e.g. Settings `BackButton`).

**Reset sizes to defaults** (bottom of the inspector) restores panel, tab, close and global button sizes (Undo works).

## 2. World > Journal (quest entries overflowing)

Fixed in two ways:
1. `WorldMenu.uxml` now wraps the entry list and the entry detail in `ScrollView`s (`EntryScroll`, `EntryDetailScroll`). The element names `EntryList`, `EntryTitle`, `EntryBody` are **unchanged**, so your scripts keep working.
2. `screens.uss` makes long entry titles and descriptions **wrap** and clips anything that would cross a panel border.

If entries are still tight, raise **Journal List Width** in UI Style.

---

## 3. Shader support (Unity 6.3+ and URP)

UI Toolkit can use **UI Shader Graph** materials from Unity 6.3 (URP only).

1. `Create > Shader Graph > URP > UI Shader Graph`, build your effect, save.
2. `Create > Material`, choose that shader.
3. Put the material in **UI Style > Shaders**:

| Slot | Applied to |
|---|---|
| Panel Material | `.menu-panel`, `.panel-large`, `.gameover-panel` |
| Button Material | every element with class `button` (tabs included) |
| Title Material | element named `Title` / `TitleLogo` |
| Menu Background Material | the menu background layer (good for animated backgrounds) |
| **Shader Bindings** | anything else: choose *USS class* or *element Name*, an optional *Only Screen Id*, and a material |

Notes
* A material affects the element **and all its children** (Unity behaviour). A Panel Material also hits the buttons inside; give a child its own material if you need different looks.
* Empty slots do nothing and never clear materials set in UI Builder / UXML.
* Materials are applied when a screen is created (and re-applied live when you edit the UI Style while playing). Clearing a slot needs a Play restart.
* Older Unity than 6.3: the slots are ignored, one warning is logged, nothing breaks. The **Validate** button also reports this.
* From code: `UIShaders.Apply(element, material)`, `UIShaders.ApplyToClass(root, "my-class", mat)`, `UIShaders.ApplyToName(root, "MyElement", mat)`.
* Per-element in a UXML: UI Builder > element > **Material** also works and is independent of this system.

---

## 4. Which file controls what

| You want to change | Where |
|---|---|
| Any size, colour, font, background, shader | **UI Style** (inside UIConfig) |
| Which screens / buttons / tabs / hotkeys exist | **UIConfig** sections |
| Structure of a screen (add a label, a row) | its `.uxml` in `uxml/` |
| Layout behaviour that is not a number (wrapping, scrolling) | `uxml/menu.uss`, `uxml/screens.uss` |
| Whole-colour themes | `UI/Themes/*.uss` (only `:root` variables) |

How it works: the UI Style generates a USS with `:root` variables (`--slot-size`, `--button-height`, ...). A per-screen button override just redefines the `--button-*` variables on that screen's panel. `menu.uss` / `screens.uss` read them with a fallback (`var(--slot-size, 84px)`), so the UI still looks right if no UI Style is assigned.
Fixed heights and the close button are emitted as extra, more specific rules in the generated USS so they always win.

---

## 5. Existing workflow (unchanged)

**Add a screen**: UXML -> prefab with only a UIDocument -> UIConfig > Screens > `+` (id, prefab, Pauses Game, Close On Back, Default Focus Button).
**Add a button**: Screens > screen > Buttons > `+` (name = UXML name, action, target).
**Add a tab**: Screens > screen > Tabs > `+` (tab button name + panel name; order = index).
**Add a hotkey**: create the action in a never-disabled map (e.g. `Menus`), then Hotkeys > `+`.
**Themes**: add a `.uss` that only redefines `:root` variables to Themes. UI Style overrides the theme.

Use **Validate** (bottom of the UIConfig inspector) after changes.

---

## 6. Changed files

* New: `Runtime/UIShaders.cs`, `Editor/InspectorKit.cs`, `UI_GUIDE.md`
* Changed: `UIStyleSettings.cs` (new fields, same old fields/values), `UIStyleApplier.cs`, `UIMenuBackground.cs`, `UIManager.cs` (editor-only live reapply), `UIConfig.cs` (only removed `[Header]` attributes), `UIStyleGenerator.cs`, `UIConfigEditor.cs`, `UIConfigValidator.cs`
* Changed: `uxml/menu.uss`, `uxml/screens.uss`, `uxml/WorldMenu.uxml`
* No serialized field was renamed or removed, so existing UIConfig / UI Style assets keep their values.

---

## 7. Text: titles, subtitles, hints (global + per-screen)

New UI Style sections **2b. Text (global)** and **2c. Text per screen**. Every value has a "keep as is" setting
(`Default` / `0` / `-1`), so nothing changes until you set it.

**Global (2b)** - one look for every screen: screen titles (SETTINGS, PAUSED, LOAD GAME, GAME OVER, LOADING...), subtitles and hints.
Each has Align (Left / Center / Right), Size, Letter Spacing, Indent Left / Right, Space Above / Below.
Subtitle and Hint also have **Placement**: `Default` (where the UXML puts it), `Top` (directly under the title) or `Bottom` (end of the panel).
* **Show Subtitle** is OFF by default, so "Video, audio and gameplay" on Settings is gone. Tick it to bring subtitles back.
* **Show Hint** is ON by default ("Esc resumes" etc.). Untick to hide them everywhere.
* The main menu game title keeps using `Title Size` (Typography) and `Title Text` (Main Menu Title); alignment, spacing and indent from here still apply.

**Per screen (2c)** - one entry per screen id, only for what differs:
* Title / Subtitle / Hint **text** (empty = keep the UXML text; clearing it restores the UXML text live).
* Subtitle / Hint **visibility**: UseGlobal / Show / Hide.
* **Title / Subtitle / Hint Look**: tick Enabled to replace the global look for this screen only.
* Button **Add an entry for every screen** creates the entries for you.

All of it re-applies live while the game runs.

**Save/Load title:** `SaveSlotsView` sets SAVE GAME / LOAD GAME from code, so a text typed here would be overwritten. Change that one line to
`title.text = UIText.Title("SaveLoad", isSave ? "SAVE GAME" : "LOAD GAME");`
(use your real screen id). The text then comes from the entry for that screen. Style (size, align...) already works without any code change.

## 8. Buttons: new fields (global and per-screen override)

* **Text Align** - Left / Center / Right label (Default = as before).
* **Width** - fixed width in px, 0 = full width (as before).
* **Placement** - Left / Center / Right position of a fixed-width button in its panel.
Not applied to tabs, Yes/No rows, map buttons and save slots. A per-screen override writes Width/Placement explicitly, so it can switch a global width back off.

## 9. Files changed by this update

* New: `Runtime/UITextStyler.cs`
* Changed: `UIStyleSettings.cs` (new fields only), `UIStyleApplier.cs`, `UIManager.cs` (editor live re-apply now also re-applies text), `UIStyleGenerator.cs`, `UIConfigValidator.cs`
* Changed: `uxml/menu.uss`, `uxml/screens.uss`, `uxml/saveload.uss` (only `var(...)` fallbacks and `width/align-self: auto` guards; no value changed)
* No UXML changed, no serialized field renamed or removed.

---

## 10. Screen-specific areas and live editing (update 2)

The UI Style inspector is now one section per screen, and each section only shows what that screen really has:

| Section | Screen-specific settings |
|---|---|
| 3 Text on ALL screens | global title / subtitle / hint look |
| 4 ALL BUTTONS | global button look (+ label align, width, placement) |
| 5-6 Main / Pause | panel, own button look, **Text of this screen** |
| 7 Settings | panel, row label width, **row spacing, row label text, row value text** |
| 8 Confirm | dialog width, **message text**, texts of ConfirmQuit / SaveConfirm |
| 9 Save / Load | own button look, text |
| 10 World | **INVENTORY tab** (slot sizes, count / item name / type / description text), **JOURNAL tab** (list width, "Entries" heading, quest entry text; details max width, details padding, quest title and description text), **MAP tab** (min height, hint text, - / CENTER / + text) |
| 11 Game Over & Loading | text |
| 12 Text of any other screen | advanced list for ids not covered above |

"Text of this screen" shows a **Customize** button; until you press it the screen follows the global text. The ids used are
MainMenu, Pause, Settings, ConfirmQuit, SaveConfirm, SaveLoad, World, GameOver, Loading. If yours differ, use section 12 instead.

**Journal:** quest details default to title size 24 and body size 16 (they used to be tiny). Set a size to 0 to get the old size back.
Use **Details Max Width** to stop the details area from taking all the free space.

**Live editing:** all text and area settings (sections 3, 5-11 text parts) are inline styles and update instantly while playing.
Panel / button / slot sizes still go through the generated USS; that re-import is now batched (at most one every ~0.12 s, always with the latest values) instead of queued per change.

New file: `Runtime/UIAreaStyler.cs`. Changed: `UITextStyler.cs` (restores the exact original look instead of clearing it, and no longer uses `userData`), `UIStyleSettings.cs`, `UIStyleGenerator.cs`, `InspectorKit.cs`, `UIStyleApplier.cs`.

---

## 11. Loading screen (image / slideshow)

**How it works:** `UIManager.LoadScene` (every New Game / Continue / Load Scene button) now opens the screen with the id from UI Style > Loading
(default `Loading`) before the async scene load starts, fills its bar from the real load progress, keeps it for at least *Min Seconds*,
then lets the new scene activate. The new scene builds its own UI, so the loading screen disappears by itself.
If there is no screen with that id in the UIConfig, nothing happens (one warning in the console).

**Setup:**
1. UIConfig > Screens: make sure an entry with id `Loading` exists: prefab with ONLY a UIDocument using `LoadingScreen.uxml`, Start Hidden ON, Pauses Game OFF.
2. UI Style > 11. Game Over & Loading Screen: drag 1 texture into *Loading Images* for a fixed background, or several for a slideshow
   (*Slide Seconds*, *Fade Seconds*, *Shuffle*, *Image Fit*, *Dim*).
3. Press Play, then **Preview loading screen** (same section). Everything updates live while it is shown. **Stop preview** closes it.

The title text ("LOADING...") uses the normal text settings (section 3, or "Text of this screen" > Loading). The image layers are created from code,
so `LoadingScreen.uxml` did not change.

New file: `Runtime/UILoadingScreen.cs`. Changed: `UIManager.cs` (LoadRoutine), `UIStyleSettings.cs`, `UIStyleApplier.cs`, `UIStyleGenerator.cs`.
