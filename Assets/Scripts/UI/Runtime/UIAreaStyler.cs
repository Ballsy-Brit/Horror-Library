using UnityEngine.UIElements;

namespace MyGame.UI
{
    /// <summary>
    /// Screen-specific areas: Settings rows, confirm message, World > Inventory / Journal / Map texts.
    /// Each area is found by its UXML element name or class, so it only does something on screens that have it.
    /// Inline styles (instant live editing). Entries created at runtime (journal quest list) are styled by a light timer.
    /// </summary>
    internal static class UIAreaStyler
    {
        const string Hooked = "ui-area-hooked";

        public static void Apply(VisualElement root, UIStyleSettings s)
        {
            if (root == null || s == null) return;

            // ---- Settings rows
            foreach (var row in root.Query<VisualElement>(className: "setting-row").ToList())
            {
                UITextStyler.Spacing(row, s.settingsRowSpacing);
                foreach (var l in row.Query<VisualElement>(className: "unity-base-field__label").ToList()) UITextStyler.Look(l, s.settingsLabelText, false, true);
                foreach (var v in row.Query<VisualElement>(className: "unity-base-popup-field__text").ToList()) UITextStyler.Look(v, s.settingsValueText, false, true);
                foreach (var v in row.Query<VisualElement>(className: "unity-base-text-field__input").ToList()) UITextStyler.Look(v, s.settingsValueText, false, true);
            }

            // ---- Confirm dialogs
            UITextStyler.Look(root.Q<VisualElement>("Message"), s.confirmMessageText, false, true);

            // ---- World > Inventory
            UITextStyler.Look(root.Q<VisualElement>("InventoryCount"), s.inventoryCountText, false, true);
            UITextStyler.Look(root.Q<VisualElement>("ItemInfoTitle"), s.inventoryInfoTitleText, false, true);
            UITextStyler.Look(root.Q<VisualElement>("ItemInfoType"), s.inventoryInfoTypeText, false, true);
            UITextStyler.Look(root.Q<VisualElement>("ItemInfoBody"), s.inventoryInfoBodyText, false, true);

            // ---- World > Journal
            var side = root.Q<VisualElement>(className: "sub-panel--side");
            if (side != null) UITextStyler.Look(side.Q<Label>(), s.journalListHeaderText, false, true);
            UITextStyler.Look(root.Q<VisualElement>("EntryTitle"), s.journalDetailTitleText, false, true);
            UITextStyler.Look(root.Q<VisualElement>("EntryBody"), s.journalDetailBodyText, false, true);
            var scroll = root.Q<VisualElement>("EntryDetailScroll");
            if (scroll != null) UITextStyler.Box(scroll.parent, s.journalDetailPadding, s.journalDetailMaxWidth);
            var list = root.Q<VisualElement>("EntryList");
            if (list != null)
            {
                StyleEntries(list);
                if (!list.ClassListContains(Hooked))
                {
                    list.AddToClassList(Hooked);
                    // quest entries are created by the journal script when it opens / changes: keep them styled
                    list.schedule.Execute(() => StyleEntries(list)).Every(300);
                }
            }

            // ---- World > Map
            UITextStyler.Look(root.Q<VisualElement>(className: "map-hint"), s.mapHintText, false, true);
            foreach (var b in root.Query<Button>(className: "map-btn").ToList()) UITextStyler.Look(b, s.mapButtonText, false, true);
        }

        static void StyleEntries(VisualElement list)
        {
            var s = UIManager.Config != null ? UIManager.Config.style : null;
            if (s == null) return;
            for (int i = 0; i < list.childCount; i++) UITextStyler.Look(list[i], s.journalEntryText, false, true);
        }
    }
}
