using System;
using UnityEngine;
using UnityEngine.UIElements;
using MyGame.UI;

namespace MyGame.Saving
{
    /// <summary>
    /// Fills the "SaveLoad" screen with slot rows (Save mode or Load mode), shows the overwrite / load confirmation
    /// and greys out CONTINUE on the main menu while there is no save. Created automatically by SaveManager.
    /// Element names it looks for are in SaveLoadMenu.uxml and SaveConfirm.uxml.
    /// </summary>
    public sealed class SaveSlotsView : MonoBehaviour
    {
        VisualElement root, confirmRoot;
        Label title, status, confirmMessage;
        ScrollView list;
        bool mainBound, confirmBound;
        SaveMode mode = SaveMode.Load;
        Action confirmAction;

        void OnEnable()
        {
            UIManager.ScreenOpened += OnOpened;
            UIManager.ScreenClosed += OnClosed;
        }

        void OnDisable()
        {
            UIManager.ScreenOpened -= OnOpened;
            UIManager.ScreenClosed -= OnClosed;
        }

        // ------------------------------------------------------------------ screen events

        void OnOpened(string id)
        {
            var cfg = SaveManager.Config;
            if (cfg == null) return;

            if (id == cfg.saveLoadScreenId)
            {
                if (!BindMain(cfg.saveLoadScreenId)) return;
                mode = SaveManager.PendingMode;
                Rebuild(null);
            }
            else if (id == cfg.mainMenuScreenId) UpdateContinueButton(cfg);
        }

        void OnClosed(string id)
        {
            var cfg = SaveManager.Config;
            if (cfg == null) return;

            if (id == cfg.confirmScreenId) confirmAction = null;
            else if (id == cfg.saveLoadScreenId)
            {
                SaveManager.PendingMode = SaveMode.Load;
                SaveManager.PendingContext = null;
            }
        }

        // ------------------------------------------------------------------ binding

        bool BindMain(string screenId)
        {
            if (mainBound && root != null && UIManager.GetRoot(screenId) == root) return true;
            root = UIManager.GetRoot(screenId);
            if (root == null) return false;

            title = root.Q<Label>("Title");
            status = root.Q<Label>("Status");
            list = root.Q<ScrollView>("SlotList");
            if (list == null) { Debug.LogWarning($"[Save] Screen '{screenId}' has no ScrollView named 'SlotList'. Use SaveLoadMenu.uxml."); return false; }
            mainBound = true;
            return true;
        }

        bool BindConfirm(string screenId)
        {
            var r = UIManager.GetRoot(screenId);
            if (r == null) return false;
            if (confirmBound && r == confirmRoot) return true;

            confirmRoot = r;
            confirmMessage = r.Q<Label>("Message");
            var yes = r.Q<Button>("YesButton");
            if (yes == null) { Debug.LogWarning($"[Save] Screen '{screenId}' has no Button named 'YesButton'. Use SaveConfirm.uxml."); return false; }
            yes.clicked += OnConfirmYes;
            confirmBound = true;
            return true;
        }

        // ------------------------------------------------------------------ slot list

        void Rebuild(string message)
        {
            if (title != null) title.text = mode == SaveMode.Save ? "SAVE GAME" : "LOAD GAME";
            if (status != null) status.text = message ?? "";

            list.Clear();
            int shown = 0;
            foreach (var info in SaveManager.GetSlots())
            {
                if (info.IsAuto && mode == SaveMode.Save) continue;                       // checkpoints own the autosave: never a save target
                if (info.IsAuto && info.state == SlotState.Empty) continue;               // no autosave yet: nothing to show
                list.Add(MakeRow(info));
                shown++;
            }
            if (shown == 0 && status != null) status.text = "No slots available.";
        }

        Button MakeRow(SlotInfo info)
        {
            var row = new Button { name = "Slot" + info.index };
            row.AddToClassList("button");      // pick up the theme's button look (colours, hover, focus) from menu.uss
            row.AddToClassList("save-slot");
            row.focusable = true;

            var tag = new Label(info.IsAuto ? "AUTOSAVE" : "SLOT " + info.index.ToString("00"));
            tag.AddToClassList("save-slot__tag");
            tag.pickingMode = PickingMode.Ignore;

            var body = new VisualElement();
            body.AddToClassList("save-slot__body");
            body.pickingMode = PickingMode.Ignore;

            var line1 = new Label();
            line1.AddToClassList("save-slot__location");
            line1.pickingMode = PickingMode.Ignore;
            var line2 = new Label();
            line2.AddToClassList("save-slot__detail");
            line2.pickingMode = PickingMode.Ignore;

            switch (info.state)
            {
                case SlotState.Valid:
                    line1.text = string.IsNullOrEmpty(info.data.location) ? info.data.sceneName : info.data.location;
                    line2.text = FormatDate(info.data.savedAtUtcTicks) + "   -   " + FormatTime(info.data.playSeconds)
                                 + (info.recoveredFromBackup ? "   (recovered)" : "");
                    break;
                case SlotState.Corrupt:
                    line1.text = "Damaged save";
                    line2.text = "This file could not be read.";
                    row.AddToClassList("save-slot--corrupt");
                    break;
                default:
                    line1.text = "- Empty -";
                    line2.text = "";
                    row.AddToClassList("save-slot--empty");
                    break;
            }

            body.Add(line1);
            body.Add(line2);
            row.Add(tag);
            row.Add(body);

            if (mode == SaveMode.Load && info.state != SlotState.Valid)
            {
                // Nothing to load: not clickable / focusable, but NOT SetEnabled(false), which would fade the text.
                row.focusable = false;
                row.pickingMode = PickingMode.Ignore;
                row.AddToClassList("save-slot--inert");
            }
            var captured = info;
            row.clicked += () => OnSlotClicked(captured);
            return row;
        }

        // ------------------------------------------------------------------ actions

        void OnSlotClicked(SlotInfo info)
        {
            if (mode == SaveMode.Save)
            {
                if (info.state == SlotState.Empty) DoSave(info.index);
                else
                {
                    string what = info.state == SlotState.Valid ? info.data.location : "a damaged save";
                    Confirm($"Overwrite slot {info.index:00}?\n{what}", () => DoSave(info.index));
                }
            }
            else
            {
                if (info.state != SlotState.Valid) return;
                // From the main menu there is nothing to lose. Mid-game, loading discards progress since the last save.
                if (UIManager.IsMenuScene) DoLoad(info.index);
                else Confirm("Load this save?\nProgress since your last save will be lost.", () => DoLoad(info.index));
            }
        }

        void DoSave(int index)
        {
            bool ok = SaveManager.SaveToSlot(index, SaveManager.PendingContext);
            Rebuild(ok ? $"Game saved to slot {index:00}." : "Could not save. Check the console.");
        }

        void DoLoad(int index)
        {
            if (!SaveManager.Load(index)) Rebuild("Could not load this save.");
            // On success UIManager closes every screen and loads the scene.
        }

        void Confirm(string message, Action action)
        {
            var cfg = SaveManager.Config;
            if (!BindConfirm(cfg.confirmScreenId))
            {
                Debug.LogWarning($"[Save] Confirm screen '{cfg.confirmScreenId}' is not set up; continuing without confirmation.");
                action();
                return;
            }
            if (confirmMessage != null) confirmMessage.text = message;
            confirmAction = action;
            UIManager.Open(cfg.confirmScreenId);
        }

        void OnConfirmYes()
        {
            var action = confirmAction;
            confirmAction = null;
            UIManager.Close(SaveManager.Config.confirmScreenId);
            action?.Invoke();
        }

        // ------------------------------------------------------------------ main menu: Continue

        void UpdateContinueButton(SaveConfig cfg)
        {
            var r = UIManager.GetRoot(cfg.mainMenuScreenId);
            var b = r?.Q<Button>(cfg.continueButtonName);
            if (b == null) return;
            bool has = SaveManager.HasAnySave;
            b.SetEnabled(has);
            b.style.opacity = has ? 1f : 0.4f;
        }

        // ------------------------------------------------------------------ formatting

        static string FormatDate(long utcTicks)
        {
            if (utcTicks <= 0) return "";
            return new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy  HH:mm");
        }

        static string FormatTime(float seconds)
        {
            var t = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }
    }
}
