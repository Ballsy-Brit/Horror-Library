using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using MyGame.UI;

namespace MyGame.Saving
{
    public enum SaveMode { Load, Save }

    /// <summary>Extra info a Save Point / Checkpoint passes along when it saves.</summary>
    public sealed class SaveContext
    {
        public string location;       // slot text; empty = taken from the scene label
        public string checkpointId;
        public Transform spawn;       // optional: the player is saved at this point instead of where they stand
    }

    /// <summary>
    /// The one entry point for saving and loading. Manual saves and checkpoints go through exactly the same code
    /// (WriteSlot); they only differ in who calls it and which slot index they use (0 = autosave, 1..N = manual).
    ///
    /// Boots itself before the first scene (no scene setup needed) and registers the "Continue" custom button action.
    /// </summary>
    public static class SaveManager
    {
        public static SaveConfig Config { get; private set; }
        public static float PlaySeconds { get; internal set; }

        /// <summary>What the Save/Load screen shows next. Set by OpenSaveScreen / OpenLoadScreen.</summary>
        public static SaveMode PendingMode = SaveMode.Load;
        public static SaveContext PendingContext;

        /// <summary>Raised just before a save is captured. Other systems (journal, quests...) can write into WorldState here.</summary>
        public static event Action BeforeSave;
        /// <summary>Slot index (0 = autosave) after a successful save.</summary>
        public static event Action<int> Saved;
        /// <summary>After a loaded game has been fully restored.</summary>
        public static event Action<SaveData> Loaded;
        /// <summary>Human readable reason when a save/load failed.</summary>
        public static event Action<string> Failed;

        static SaveData pending;
        static SaveRunner runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Config = null; pending = null; runner = null;
            PendingMode = SaveMode.Load; PendingContext = null; PlaySeconds = 0f;
            BeforeSave = null; Saved = null; Loaded = null; Failed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Config = Resources.Load<SaveConfig>("SaveConfig");
            if (Config == null)
            {
                Config = ScriptableObject.CreateInstance<SaveConfig>();
                Debug.LogWarning("[Save] No SaveConfig found at Resources/SaveConfig. Using defaults (10 slots + autosave).");
            }

            var go = new GameObject("SaveSystem");
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<SaveRunner>();
            go.AddComponent<SaveSlotsView>();

            UIManager.RegisterAction("Continue", () => Continue());
            UIManager.SceneLoadFinished += OnSceneLoadFinished;
        }

        // ------------------------------------------------------------------ opening the screen

        public static bool CanOpenSaveScreen => UIManager.IsReady && !UIManager.IsLoading && !UIManager.IsMenuScene;

        /// <summary>Manual saving. Called by a SavePoint: opens the slot list in Save mode.</summary>
        public static bool OpenSaveScreen(SaveContext ctx)
        {
            if (!CanOpenSaveScreen) return false;
            PendingMode = SaveMode.Save;
            PendingContext = ctx ?? new SaveContext();
            UIManager.Open(Config.saveLoadScreenId);
            if (!UIManager.IsOpen(Config.saveLoadScreenId))
            {
                PendingMode = SaveMode.Load; PendingContext = null;
                Fail($"Screen '{Config.saveLoadScreenId}' is not set up in the UIConfig.");
                return false;
            }
            return true;
        }

        /// <summary>Opens the slot list in Load mode (main menu / pause menu).</summary>
        public static void OpenLoadScreen()
        {
            PendingMode = SaveMode.Load; PendingContext = null;
            UIManager.Open(Config.saveLoadScreenId);
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Writes a manual slot (1..N). Only allowed while the Save screen was opened by a Save Point.</summary>
        public static bool SaveToSlot(int slot, SaveContext ctx)
        {
            if (PendingMode != SaveMode.Save || !UIManager.IsOpen(Config.saveLoadScreenId))
            {
                Fail("Manual saving is only possible at a save point.");
                return false;
            }
            if (slot < 1 || slot > Config.manualSlots) { Fail("Invalid save slot."); return false; }
            return WriteSlot(slot, ctx, false);
        }

        /// <summary>Overwrites the single autosave slot. Called by checkpoints.</summary>
        public static bool Autosave(SaveContext ctx)
        {
            if (!Config.useAutosave) return false;
            return WriteSlot(0, ctx, true);
        }

        static bool WriteSlot(int index, SaveContext ctx, bool auto)
        {
            if (UIManager.IsMenuScene || UIManager.IsLoading) { Fail("Cannot save right now."); return false; }

            try { BeforeSave?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }

            var scene = SceneManager.GetActiveScene();
            var d = new SaveData
            {
                sceneName = scene.name,
                scenePath = scene.path,
                location = ctx != null && !string.IsNullOrWhiteSpace(ctx.location) ? ctx.location : Config.GetSceneLabel(scene.name, scene.path),
                checkpointId = ctx != null ? ctx.checkpointId : null,
                isAutosave = auto,
                savedAtUtcTicks = DateTime.UtcNow.Ticks,
                playSeconds = PlaySeconds,
            };
            PlayerSnapshot.Capture(d, ctx != null ? ctx.spawn : null);
            d.world = WorldState.Export();

            if (!SaveFileStore.Write(Config, index, d)) { Fail("The save file could not be written."); return false; }

            Debug.Log($"[Save] Saved {(auto ? "autosave" : "slot " + index)} at '{d.location}'.");
            Saved?.Invoke(index);
            return true;
        }

        // ------------------------------------------------------------------ loading

        public static List<SlotInfo> GetSlots()
        {
            var list = new List<SlotInfo>();
            if (Config.useAutosave) list.Add(Probe(0));
            for (int i = 1; i <= Config.manualSlots; i++) list.Add(Probe(i));
            return list;
        }

        static SlotInfo Probe(int index)
        {
            var s = new SlotInfo { index = index };
            if (SaveFileStore.TryRead(Config, index, out var d, out bool recovered)) { s.state = SlotState.Valid; s.data = d; s.recoveredFromBackup = recovered; }
            else s.state = SaveFileStore.AnyFileExists(Config, index) ? SlotState.Corrupt : SlotState.Empty;
            return s;
        }

        /// <summary>Index of the most recently written valid save (manual or auto), or -1.</summary>
        public static int LatestSlot()
        {
            int best = -1; long ticks = long.MinValue;
            foreach (var s in GetSlots())
                if (s.state == SlotState.Valid && s.data.savedAtUtcTicks > ticks) { ticks = s.data.savedAtUtcTicks; best = s.index; }
            return best;
        }

        public static bool HasAnySave => LatestSlot() >= 0;

        /// <summary>Loads the most recent save, manual or automatic.</summary>
        public static bool Continue()
        {
            int i = LatestSlot();
            if (i < 0) { Fail("There is no saved game to continue."); return false; }
            return Load(i);
        }

        public static bool Load(int index)
        {
            if (!UIManager.IsReady || UIManager.IsLoading) return false;
            if (!SaveFileStore.TryRead(Config, index, out var d, out _)) { Fail("That save file is missing or damaged."); return false; }
            if (string.IsNullOrEmpty(d.sceneName) || !Application.CanStreamedLevelBeLoaded(d.sceneName))
            {
                Fail($"The scene '{d.sceneName}' of this save is not in the build."); return false;
            }

            // Order matters: the world flags must be in place BEFORE the scene loads, because objects read them in Start().
            WorldState.Import(d.world);
            pending = d;
            PlaySeconds = d.playSeconds;
            PendingMode = SaveMode.Load; PendingContext = null;

            UIManager.LoadScene(new SceneRef { name = d.sceneName, path = d.scenePath });
            if (!UIManager.IsLoading) { pending = null; Fail("The scene could not be loaded."); return false; }
            return true;
        }

        static void OnSceneLoadFinished(string sceneName)
        {
            if (UIManager.IsMenuScene)
            {
                // Back at a menu scene: the play session is over. A new game / another load starts from a clean world.
                WorldState.Clear();
                PlaySeconds = 0f;
                pending = null;
                return;
            }
            if (pending == null) return;

            var d = pending;
            pending = null;
            runner.StartCoroutine(RestoreRoutine(d));
        }

        static IEnumerator RestoreRoutine(SaveData d)
        {
            // Let every Awake/Start of the freshly loaded scene(s) run first (objects read WorldState there).
            yield return null;
            yield return null;
            try
            {
                PlayerSnapshot.Restore(d);
                Loaded?.Invoke(d);
                Debug.Log($"[Save] Loaded '{d.location}'.");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        static void Fail(string message)
        {
            Debug.LogWarning("[Save] " + message);
            Failed?.Invoke(message);
        }
    }

    /// <summary>Tiny persistent behaviour: runs coroutines and counts play time (not while paused / in menus).</summary>
    internal sealed class SaveRunner : MonoBehaviour
    {
        void Update()
        {
            if (UIManager.IsMenuScene || UIManager.IsLoading || GameState.IsPaused) return;
            SaveManager.PlaySeconds += Time.unscaledDeltaTime;
        }
    }
}
