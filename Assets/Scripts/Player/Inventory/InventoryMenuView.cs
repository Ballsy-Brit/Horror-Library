using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using MyGame.UI;

namespace MyGame.Player
{
    /// <summary>
    /// RENDERING ONLY. Fills the World screen's inventory tab ('ItemGrid', 'InventoryCount', 'ItemPreview', 'ItemInfo*')
    /// from the PlayerInventory. Put it on the same persistent object as MapMenuView.
    /// Slots show icons (cheap sprites). The selected item can also show a rotating 3D preview, rendered only while the
    /// inventory tab is visible, at a low fixed frame rate, into one small RenderTexture.
    /// </summary>
    public class InventoryMenuView : MonoBehaviour
    {
        const string ScreenId = "World";

        [Header("3D preview (only for items that have a Preview Prefab)")]
        [SerializeField, Range(128, 512)] int previewSize = 256;
        [SerializeField] bool rotatePreview = true;
        [SerializeField] float rotateSpeed = 40f;
        [Tooltip("Preview refresh rate while visible. Lower = cheaper. Static (no rotation) previews render once.")]
        [SerializeField, Range(10, 60)] int previewFps = 30;

        PlayerInventory inv;
        VisualElement panel, grid;
        Label countLabel, titleLabel, typeLabel, bodyLabel;
        Image previewImage;
        readonly List<Button> slots = new List<Button>();
        int selected = -1;
        string selectedName;
        ItemPreviewRig rig;
        ItemData rigItem;
        IVisualElementScheduledItem tick;
        bool refreshing, warned, building;

        void OnEnable()
        {
            UIManager.ScreenOpened += OnOpened;
            UIManager.ScreenClosed += OnClosed;
        }

        void OnDisable()
        {
            UIManager.ScreenOpened -= OnOpened;
            UIManager.ScreenClosed -= OnClosed;
            if (inv != null) inv.Changed -= OnInventoryChanged;
            inv = null;
            tick?.Pause();
            tick = null;
            DisposeRig();
            grid?.Clear();
            slots.Clear();
        }

        void OnOpened(string id)
        {
            if (id == ScreenId) Refresh();
        }

        void OnClosed(string id)
        {
            if (id != ScreenId) return;
            tick?.Pause();
            DisposeRig();      // free the RenderTexture while the screen is closed
        }

        void OnInventoryChanged()
        {
            if (UIManager.IsOpen(ScreenId)) Refresh();
        }

        // ---------- bind ----------

        bool Bind()
        {
            var root = UIManager.GetRoot(ScreenId);
            if (root == null) return false;

            var g = root.Q<VisualElement>("ItemGrid");
            if (g == null)
            {
                if (!warned) { warned = true; Debug.LogWarning("[Inventory] Element 'ItemGrid' not found in the World screen. Is the new WorldMenu.uxml installed?"); }
                return false;
            }
            if (g != grid)
            {
                grid = g;
                tick = null;
                panel = root.Q<VisualElement>("InventoryPanel");
                countLabel = root.Q<Label>("InventoryCount");
                titleLabel = root.Q<Label>("ItemInfoTitle");
                typeLabel = root.Q<Label>("ItemInfoType");
                bodyLabel = root.Q<Label>("ItemInfoBody");
                previewImage = root.Q<Image>("ItemPreview");
                if (previewImage != null) previewImage.scaleMode = ScaleMode.ScaleToFit;
            }
            return true;
        }

        bool ResolveInventory()
        {
            var current = PlayerInventory.Instance;
            if (current == null) return false;
            if (inv != current)
            {
                if (inv != null) inv.Changed -= OnInventoryChanged;
                inv = current;
                inv.Changed += OnInventoryChanged;
            }
            return true;
        }

        // ---------- refresh ----------

        void Refresh()
        {
            if (refreshing) return;
            if (!Bind()) { Debug.LogWarning("[Inventory] Refresh aborted: World screen / ItemGrid not found."); return; }
            if (!ResolveInventory()) { Debug.LogWarning("[Inventory] Refresh aborted: no PlayerInventory.Instance."); return; }
            refreshing = true;
            try
            {
                Rebuild();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Inventory] Rebuild failed: " + e);
            }
            finally { refreshing = false; }


            if (tick == null) tick = grid.schedule.Execute(OnTick).Every(Mathf.RoundToInt(1000f / previewFps));
            else tick.Resume();
        }

        void Rebuild()
        {
            grid.Clear();
            slots.Clear();

            var items = inv.Items;
            int max = inv.MaxSlots;

            // keep the same item selected if it still exists
            int idx = -1;
            if (!string.IsNullOrEmpty(selectedName))
                for (int i = 0; i < items.Count; i++)
                    if (items[i].itemName == selectedName) { idx = i; break; }
            if (idx < 0 && items.Count > 0) idx = Mathf.Clamp(selected, 0, items.Count - 1);
            selected = idx;

            if (countLabel != null) countLabel.text = $"Slots  {items.Count} / {max}";

            int total = Mathf.Max(max, items.Count);
            building = true;   // ignore focus events fired while the slots are being created
            for (int i = 0; i < total; i++)
            {
                Button slot;
                try { slot = MakeSlot(i, i < items.Count ? items[i] : null); }
                catch (System.Exception e)
                {
                    Debug.LogError($"[Inventory] Slot {i} failed to build: {e}");
                    slot = new Button { name = "Slot" + i };
                    slot.AddToClassList("item-slot");
                    slot.AddToClassList("item-slot--empty");
                }
                slots.Add(slot);
                grid.Add(slot);
            }
            building = false;
            ShowSelected();
        }

        Button MakeSlot(int index, PlayerInventory.InventoryItem item)
        {
            var b = new Button { name = "Slot" + index, focusable = true };
            b.AddToClassList("item-slot");

            if (item == null)
            {
                b.AddToClassList("item-slot--empty");
                return b;
            }

            var data = item.data;
            if (data != null && data.icon != null)
            {
                var icon = new Image { sprite = data.icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("item-slot__icon");
                b.Add(icon);
            }
            else
            {
                var l = new Label(Initials(item.itemName)) { pickingMode = PickingMode.Ignore };
                l.AddToClassList("item-slot__fallback");
                b.Add(l);
            }

            string badge = item.usageCount == -1 ? "∞" : item.usageCount > 1 ? "x" + item.usageCount : null;
            if (badge != null)
            {
                var l = new Label(badge) { pickingMode = PickingMode.Ignore };
                l.AddToClassList("item-slot__badge");
                b.Add(l);
            }

            b.clicked += () => Select(index);
            b.RegisterCallback<FocusInEvent>(_ => Select(index));   // arrow keys / gamepad browse the info panel too
            return b;
        }

        static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Trim().Split(' ');
            string s = parts[0].Substring(0, 1);
            if (parts.Length > 1 && parts[1].Length > 0) s += parts[1].Substring(0, 1);
            return s.ToUpperInvariant();
        }

        // ---------- selection / info panel ----------

        void Select(int index)
        {
            if (building || index == selected) return;
            selected = index;
            ShowSelected();
        }

        void ShowSelected()
        {
            for (int i = 0; i < slots.Count; i++) slots[i].EnableInClassList("item-slot--selected", i == selected);

            if (selected < 0 || inv == null || selected >= inv.Items.Count)
            {
                selectedName = null;
                if (titleLabel != null) titleLabel.text = "Empty";
                if (typeLabel != null) typeLabel.text = "";
                if (bodyLabel != null) bodyLabel.text = "Nothing here yet.";
                ShowPreview(null);
                return;
            }

            var it = inv.Items[selected];
            selectedName = it.itemName;
            var d = it.data;

            if (titleLabel != null) titleLabel.text = it.itemName;
            if (typeLabel != null)
            {
                string type = d != null ? d.type.ToString() : "";
                string uses = it.usageCount == -1 ? "Infinite uses" : it.usageCount > 1 ? it.usageCount + " uses" : "";
                typeLabel.text = string.IsNullOrEmpty(type) ? uses : string.IsNullOrEmpty(uses) ? type : type + "  •  " + uses;
            }
            if (bodyLabel != null) bodyLabel.text = d != null ? d.description : "";
            ShowPreview(d);
        }

        void ShowPreview(ItemData d)
        {
            if (previewImage == null) return;
            try
            {
                if (d != null && d.previewPrefab != null)
                {
                    if (rig == null) rig = new ItemPreviewRig(previewSize);
                    if (rigItem != d) rigItem = rig.SetItem(d) ? d : null;
                    if (rigItem != null)
                    {
                        previewImage.image = rig.Texture;
                        previewImage.style.display = DisplayStyle.Flex;
                        rig.Render();
                        previewImage.MarkDirtyRepaint();
                        return;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Inventory] 3D preview failed, falling back to the icon: " + e);
                DisposeRig();
            }

            rigItem = null;
            if (d != null && d.icon != null)
            {
                previewImage.sprite = d.icon;
                previewImage.style.display = DisplayStyle.Flex;
            }
            else
            {
                previewImage.sprite = null;
                previewImage.style.display = DisplayStyle.None;
            }
        }

        void OnTick(TimerState t)
        {
            if (rig == null || rigItem == null || panel == null || previewImage == null) return;
            if (panel.resolvedStyle.display == DisplayStyle.None) return;   // another tab is showing: render nothing
            try
            {
                if (rotatePreview) rig.Rotate(t.deltaTime * 0.001f * rotateSpeed);
                rig.Render();
                previewImage.MarkDirtyRepaint();
            }
            catch (System.Exception e) { Debug.LogError("[Inventory] Preview tick failed: " + e); DisposeRig(); }
        }

        void DisposeRig()
        {
            rigItem = null;
            if (rig != null) { rig.Dispose(); rig = null; }
            if (previewImage != null) previewImage.image = null;
        }
    }
}
