using System;
using UnityEngine;
using FMODUnity;
using MyGame.Saving;
using MyGame.Player;

namespace MyGame.Interaction
{
    public enum ItemType
    {
        Tool,
        Key,
        Misc
    }

    [RequireComponent(typeof(Collider))]
    public class CollectibleItem : MonoBehaviour, IInteractable
    {
        public static event Action<string> OnCollected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => OnCollected = null;

        [Header("Item Info")]
        [Tooltip("Recommended. Gives the inventory an icon, description and 3D preview. When set, its name replaces 'Item Name' below.")]
        [SerializeField] private ItemData item;
        [SerializeField] private string itemName = "Generic Key";
        [SerializeField] private ItemType itemType = ItemType.Key;
        [Tooltip("How many times the item can be used (-1 for infinite).")]
        [SerializeField] private int usageAmount = 1;
        [SerializeField] private string interactPrompt = "Pick up";

        [Header("Audio")]
        [Tooltip("FMOD event played when this item is picked up.")]
        [SerializeField] private EventReference pickupEvent;

        private string ResolvedName => item != null ? item.DisplayName : itemName;

        // Saved world state: "this pickup was collected". Survives scene reloads and save/load.
        private string PickupKey => "pickup:" + SaveId.For(this);

        private void Start()
        {
            if (WorldState.HasFlag(PickupKey)) Destroy(gameObject);
        }

        public string GetInteractPrompt()
        {
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv != null && !inv.HasSpaceFor(ResolvedName))
                return $"{ResolvedName} - Inventory full";

            return $"{ResolvedName} [E] {interactPrompt}";
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            if (inventory != null)
            {
                bool added = item != null
                    ? inventory.AddItem(item, usageAmount)
                    : inventory.AddItem(itemName, usageAmount);

                // No free slot: leave the item in the world.
                if (!added) return false;

                // Play FMOD event exactly where the item was
                if (!pickupEvent.IsNull)
                {
                    RuntimeManager.PlayOneShotAttached(pickupEvent, gameObject);
                }

                WorldState.SetFlag(PickupKey);
                OnCollected?.Invoke(ResolvedName);
                Destroy(gameObject);
                return true;
            }
            return false;
        }
    }
}
