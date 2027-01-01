using UnityEngine;
using UnityEngine.Events;
using FMODUnity;
using MyGame.Interaction;
using MyGame.Player;

namespace MyGame.Map
{
    /// <summary>
    /// One-time pickup that unlocks the FULL map of a region. Works with your existing PlayerInteraction (IInteractable),
    /// but does NOT add anything to PlayerInventory.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MapCollectible : MonoBehaviour, IInteractable
    {
        [SerializeField] MapData map;
        [SerializeField] string interactPrompt = "Take the map";

        [Header("Audio")]
        [SerializeField] EventReference pickupEvent;

        [Header("Optional")]
        [SerializeField] UnityEvent onCollected;

        void Start()
        {
            // Already collected earlier in this session (scene reload / retry): do not spawn again.
            if (map != null && MapProgress.HasFullMap(map.regionId)) Destroy(gameObject);
        }

        public string GetInteractPrompt()
        {
            string title = map != null && !string.IsNullOrEmpty(map.displayName) ? map.displayName + " map" : "Map";
            return $"{title} [E] {interactPrompt}";
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            if (map == null)
            {
                Debug.LogWarning("[Map] MapCollectible has no MapData assigned.", this);
                return false;
            }

            MapProgress.UnlockFullMap(map.regionId);
            if (!pickupEvent.IsNull) RuntimeManager.PlayOneShotAttached(pickupEvent, gameObject);
            onCollected?.Invoke();
            Destroy(gameObject);
            return true;
        }
    }
}
