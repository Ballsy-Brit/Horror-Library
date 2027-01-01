using UnityEngine;
using MyGame.Player;

namespace MyGame.Saving
{
    /// <summary>Reads / writes the player's position, look direction and inventory. Uses only public APIs of your existing scripts.</summary>
    internal static class PlayerSnapshot
    {
        static Transform FindRoot(out PlayerInventory inv)
        {
            inv = PlayerInventory.Instance;
            if (inv == null) return null;
            var cc = inv.GetComponentInParent<CharacterController>();
            return cc != null ? cc.transform : inv.transform;
        }

        public static void Capture(SaveData d, Transform spawn)
        {
            var root = FindRoot(out var inv);
            if (root == null)
            {
                Debug.LogWarning("[Save] No player (PlayerInventory.Instance) found: position and inventory were not saved.");
                return;
            }

            d.hasPlayer = true;

            float pitch = 0f, yaw = root.eulerAngles.y;
            var cam = root.GetComponentInChildren<PlayerCamera>(true);
            if (cam != null) { Vector3 r = cam.GetCameraRotation(); pitch = r.x; yaw = r.y; }

            if (spawn != null) { d.position = spawn.position; d.yaw = spawn.eulerAngles.y; d.pitch = 0f; }
            else { d.position = root.position; d.yaw = yaw; d.pitch = pitch; }

            d.bonusSlots = inv.BonusSlots;
            d.inventory.Clear();
            foreach (var it in inv.Items)
                d.inventory.Add(new InventoryEntry { name = it.itemName, uses = it.usageCount });
        }

        public static void Restore(SaveData d)
        {
            if (!d.hasPlayer) return;
            var root = FindRoot(out var inv);
            if (root == null)
            {
                Debug.LogWarning("[Save] Loaded scene has no player (PlayerInventory.Instance): position and inventory were not restored.");
                return;
            }

            // A CharacterController overrides transform changes while enabled, so switch it off for the teleport.
            var cc = root.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            root.position = d.position;
            if (cc != null) cc.enabled = true;

            var cam = root.GetComponentInChildren<PlayerCamera>(true);
            if (cam != null) { cam.SetCameraRotation(new Vector3(d.pitch, d.yaw, 0f)); cam.ResetLookState(); }
            else root.rotation = Quaternion.Euler(0f, d.yaw, 0f);
            Physics.SyncTransforms();

            RestoreInventory(inv, d);
        }

        static void RestoreInventory(PlayerInventory inv, SaveData d)
        {
            var cfg = SaveManager.Config;

            // Capacity first, then wipe whatever the scene started with, then re-add everything.
            inv.SetBonusSlots(d.bonusSlots);
            var existing = new System.Collections.Generic.List<string>();
            foreach (var it in inv.Items) existing.Add(it.itemName);
            foreach (var n in existing) inv.RemoveItem(n);

            foreach (var e in d.inventory)
            {
                var data = cfg.FindItem(e.name);
                bool ok = data != null ? inv.AddItem(data, e.uses) : inv.AddItem(e.name, e.uses);
                if (data == null) Debug.LogWarning($"[Save] '{e.name}' is not in the SaveConfig item database, so it has no icon/description.");
                if (!ok) Debug.LogWarning($"[Save] Could not restore '{e.name}' (inventory full?).");
            }
        }
    }
}
