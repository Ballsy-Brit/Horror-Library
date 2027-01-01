using UnityEngine;
using MyGame.Interaction;
using MyGame.Player;

namespace MyGame.Saving
{
    /// <summary>
    /// An interactable save location (a desk, a typewriter, a bed...). Look at it and press E: the Save screen opens
    /// with the manual slots. This is the ONLY way to reach the manual save slots.
    /// Put it on an object with a collider, on the layer your PlayerInteraction uses.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SavePoint : MonoBehaviour, IInteractable
    {
        [Tooltip("Shown in the slot list, e.g. 'Basement'. Empty = the scene's label from the SaveConfig.")]
        [SerializeField] private string locationName = "";
        [Tooltip("Optional. If set, the player is saved standing here (position + facing) instead of where they happen to be.")]
        [SerializeField] private Transform respawnPoint;
        [SerializeField] private string displayName = "Save point";
        [SerializeField] private string actionText = "Save game";

        public string GetInteractPrompt() => $"{displayName} [E] {actionText}";

        public bool OnInteract(PlayerInventory inventory)
        {
            return SaveManager.OpenSaveScreen(new SaveContext { location = locationName, spawn = respawnPoint });
        }
    }
}
