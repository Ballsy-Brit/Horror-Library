using UnityEngine;
using MyGame.Interaction;

namespace MyGame.Player
{
    /// <summary>
    /// One asset per inventory item (keys, tools, notes...). NOT for one-time pickups such as maps or stat upgrades.
    /// Create via: Create > Practice3D > Item Data.
    /// </summary>
    [CreateAssetMenu(fileName = "Item", menuName = "Practice3D/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("The exact name used everywhere else. 'Required Item' on doors/targets must match it (or assign this asset there instead).")]
        public string itemName = "Generic Key";
        public ItemType type = ItemType.Key;
        [TextArea(2, 6)] public string description;

        [Header("Inventory slot")]
        [Tooltip("Shown in the slot and, if there is no 3D preview, in the info panel. Tip: use 'Bake icon' below to create it from the Preview Prefab.")]
        public Sprite icon;

        [Header("Optional 3D inspect preview (info panel only)")]
        [Tooltip("Model to show rotating when this item is selected. Only meshes are copied, scripts/colliders are ignored. Can be the same prefab as the world pickup.")]
        public GameObject previewPrefab;
        [Range(0.3f, 2f)] public float previewZoom = 1f;
        [Tooltip("X = tilt (degrees), Y = starting rotation (degrees).")]
        public Vector2 previewAngle = new Vector2(15f, 25f);

        /// <summary>The key used by PlayerInventory / doors. Falls back to the asset name.</summary>
        public string DisplayName => string.IsNullOrWhiteSpace(itemName) ? name : itemName;
    }
}
