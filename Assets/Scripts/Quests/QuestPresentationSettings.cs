#if !UNITY_EDITOR_ONLY_COMPILATION
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MyGame.Quests
{
    public enum TrackerAnchor { MiddleLeft, TopLeft, BottomLeft, MiddleRight, TopRight, BottomRight, TopCenter, BottomCenter }
    public enum TrackerMode { TrackedQuestOnly, AllActiveQuests }
    public enum TrackerObjectives { None, CurrentOnly, AllVisible }
    public enum DockMode { None, FlyToTracker }
    public enum QueueMode { Queue, ReplaceCurrent, SkipIfBusy }

    [Serializable]
    public class AnnouncementSettings
    {
        [Tooltip("Master switch for every big on-screen quest announcement.")]
        public bool enabled = true;
        [Tooltip("Card played when a quest starts. The tracker and map markers for that quest stay hidden until this card has finished (or docked). Empty = no intro, tracker shows at once.")]
        public TitleCard questStarted;
        [Tooltip("Shown when an objective progresses/completes (not when the whole quest completes). Optional.")]
        public TitleCard objectiveUpdated;
        public TitleCard questCompleted;
        public TitleCard questFailed;
        [Tooltip("What happens if a card is requested while another one is still showing.")]
        public QueueMode queueMode = QueueMode.Queue;
        [Tooltip("Seconds to wait between queued cards.")]
        [Min(0f)] public float gapBetweenCards = 0.25f;
        [Tooltip("Show announcements even while a pausing menu is open? (They are held back and play after the menu closes when OFF.)")]
        public bool playWhilePaused = false;
        [Tooltip("Hold announcements back while an NPC conversation is running.")]
        public bool holdDuringDialogue = true;
    }

    [Serializable]
    public class DockSettings
    {
        [Tooltip("FlyToTracker: layers flagged 'Dock To Tracker' shrink and fly into the tracker, and only then does the tracker appear. None: layers just fade out (the tracker still waits for the card to finish).")]
        public DockMode mode = DockMode.FlyToTracker;
        [Min(0.05f)] public float duration = 1.1f;
        public TitleEase ease = TitleEase.EaseInOut;
    }

    [Serializable]
    public class TrackerSettings
    {
        public bool enabled = true;
        public TrackerMode mode = TrackerMode.TrackedQuestOnly;
        public TrackerAnchor anchor = TrackerAnchor.MiddleLeft;
        [Tooltip("Pixels from the screen edge (x) and from the anchor vertically (y). +Y moves down.")]
        public Vector2 margin = new Vector2(32f, 0f);
        [Min(100f)] public float width = 340f;

        [Header("Content")]
        public bool showTitle = true;
        public bool showDescription = false;
        public bool showExtraInstructions = true;
        public TrackerObjectives objectives = TrackerObjectives.CurrentOnly;
        public bool showProgressCounts = true;
        [Tooltip("Show finished objectives (dimmed with a check) when 'All Visible'.")]
        public bool showCompletedObjectives = true;
        public string completedPrefix = "✓ ";
        public string pendingPrefix = "• ";

        [Header("Look")]
        public Color backgroundColor = new Color(0f, 0f, 0f, 0.35f);
        public Color accentColor = new Color(0.78f, 0.12f, 0.12f, 1f);
        [Min(0f)] public float accentWidth = 3f;
        public Color titleColor = Color.white;
        public Color textColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        public Color instructionsColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        public Color completedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        [Min(1f)] public float titleSize = 24f;
        [Min(1f)] public float textSize = 17f;
        [Min(0f)] public float padding = 12f;
        [Min(0f)] public float lineSpacing = 4f;
        [Tooltip("Optional font for the whole tracker.")] public Font font;

        [Header("Visibility")]
        [Tooltip("Hide while the player is in a pausing menu (inventory, journal, pause...).")]
        public bool hideWhileMenuOpen = true;
        [Tooltip("Hide while an NPC conversation is running.")]
        public bool hideDuringDialogue = true;
        [Tooltip("Fade out after this many seconds without changes. 0 = stay on screen.")]
        [Min(0f)] public float autoHideAfterSeconds = 0f;
        [Min(0f)] public float fadeDuration = 0.35f;
        [Tooltip("Flash the accent colour when an objective changes.")]
        public bool flashOnUpdate = true;
        public Color flashColor = new Color(1f, 0.9f, 0.4f, 1f);
        [Tooltip("Optional key/button that shows or hides the tracker.")]
        public InputActionReference toggleAction;
    }

    [Serializable]
    public class JournalSettings
    {
        public bool enabled = true;
        [Tooltip("Screen id in the UIConfig that holds the journal (WorldMenu = 'World').")]
        public string screenId = "World";
        public string entryListName = "EntryList";
        public string entryTitleName = "EntryTitle";
        public string entryBodyName = "EntryBody";
        [Tooltip("Clicking an active quest makes it the tracked quest (it appears in the tracker).")]
        public bool selectingTracksQuest = true;
        [Tooltip("Adds a 'Track' button under the quest text when 'Selecting Tracks Quest' is OFF.")]
        public bool showTrackButton = true;
        public bool showCompleted = true;
        public bool showFailed = true;
        public bool groupByCategory = false;
        public string trackedMarker = "▶ ";
        public string emptyText = "No quests yet.";
        public string objectivesHeading = "Objectives";
        public string completedPrefix = "[x] ";
        public string pendingPrefix = "[ ] ";
    }

    [Serializable]
    public class MapSettings
    {
        [Tooltip("Publish marker data for objectives that have 'Show On Map'. Does nothing visible by itself; your map reads QuestMapChannel.")]
        public bool publishMarkers = false;
        [Tooltip("Only publish the markers of the tracked quest.")]
        public bool trackedQuestOnly = true;
    }

    /// <summary>
    /// Every presentation option in one asset, so you can try different looks without touching code.
    /// Assign it to the QuestManager. Leave empty to use the defaults.
    /// </summary>
    [CreateAssetMenu(fileName = "QuestPresentation", menuName = "Practice3D/Quests/Presentation Settings", order = 1)]
    public class QuestPresentationSettings : ScriptableObject
    {
        [Tooltip("Optional. Empty = the PanelSettings from the UIConfig.")]
        public PanelSettings panelSettings;
        [Tooltip("Draw order of the quest UI. Menus use higher numbers, so keep this low.")]
        public int sortingOrder = 0;

        public AnnouncementSettings announcements = new AnnouncementSettings();
        public DockSettings dock = new DockSettings();
        public TrackerSettings tracker = new TrackerSettings();
        public JournalSettings journal = new JournalSettings();
        public MapSettings map = new MapSettings();
    }
}
#endif
