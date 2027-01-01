using UnityEngine;
using System.Collections;
using UnityEngine.Events;
using FMODUnity;
using MyGame.Saving;
using MyGame.Events;
using MyGame.Player;

namespace MyGame.Interaction
{
    [RequireComponent(typeof(Collider))]
    public class InteractableToolTarget : MonoBehaviour, IInteractable
    {
        [Header("Target Info")]
        [SerializeField] private string targetName = "Locked Door";

        [Header("Requirement Settings")]
        [Tooltip("Optional. Assign the item asset instead of typing its name (avoids typos). Takes priority over 'Required Item'.")]
        [SerializeField] private ItemData requiredItemData;
        [Tooltip("Leave empty if no item is required.")]
        [SerializeField] private string requiredItem = "Generic Key";
        [Tooltip("E.g., Turn on, Unlock, Open. Leave empty to default to 'Interact'.")]
        [SerializeField] private string actionName = "Interact";

        [Header("State")]
        [SerializeField] private bool isResolved = false;

        [Header("Audio")]
        [Tooltip("FMOD event played when successfully interacted with/unlocked.")]
        [SerializeField] private EventReference successEvent;
        [Tooltip("FMOD event played when denied (e.g. missing required item).")]
        [SerializeField] private EventReference deniedEvent;

        [Header("Save / Load")]
        [Tooltip("After loading a save in which this was already resolved, fire the linked ModularEventTrigger again (one frame after the scene starts) so the door/puzzle ends up in its resolved state. Turn OFF for triggers that play a cutscene or give rewards, and use 'On Restored Resolved' instead.")]
        [SerializeField] private bool replayTriggerOnLoad = true;
        [Tooltip("Fired once after loading a save in which this was already resolved. Put the instant 'already open' state here.")]
        [SerializeField] private UnityEvent onRestoredResolved;

        [Header("Event Trigger (Optional)")]
        [Tooltip("Assign a GameObject with a ModularEventTrigger. It will fire when this interaction succeeds.")]
        [SerializeField] private ModularEventTrigger onSuccessEventTrigger;

        // Saved world state: "this target was resolved".
        private string ResolvedKey => "resolved:" + SaveId.For(this);

        private void Start()
        {
            if (!WorldState.HasFlag(ResolvedKey)) return;
            isResolved = true;
            StartCoroutine(RestoreResolved());
        }

        private IEnumerator RestoreResolved()
        {
            yield return null;   // let the rest of the scene finish its Start()
            onRestoredResolved?.Invoke();
            if (replayTriggerOnLoad) FireEventTrigger();
        }

        private void MarkResolved()
        {
            isResolved = true;
            WorldState.SetFlag(ResolvedKey);
            InteractableGlow.NotifyInteracted(this);   // glow fades out (if its 'Disable After Interaction' is on)
        }

        private string RequiredName => requiredItemData != null ? requiredItemData.DisplayName : requiredItem;

        public string GetInteractPrompt()
        {
            if (isResolved)
                return $"{targetName} - Already Used";

            string action = string.IsNullOrEmpty(actionName) ? "Interact" : actionName;

            if (string.IsNullOrEmpty(RequiredName))
                return $"{targetName} [E] {action}";

            return $"{targetName} [E] {action} (Requires {RequiredName})";
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            if (isResolved) return false;

            string required = RequiredName;

            if (string.IsNullOrEmpty(required))
            {
                MarkResolved();
                Debug.Log($"Successfully interacted with {gameObject.name}");
                if (!successEvent.IsNull)
                    RuntimeManager.PlayOneShotAttached(successEvent, gameObject);

                FireEventTrigger();
                return true;
            }

            if (inventory.HasItem(required))
            {
                if (inventory.TryUseItem(required))
                {
                    MarkResolved();
                    Debug.Log($"Successfully used {required} on {gameObject.name}");
                    if (!successEvent.IsNull)
                        RuntimeManager.PlayOneShotAttached(successEvent, gameObject);

                    FireEventTrigger();
                    return true;
                }
            }
            else
            {
                Debug.Log($"You don't have the required item: {required}");
                if (!deniedEvent.IsNull)
                    RuntimeManager.PlayOneShotAttached(deniedEvent, gameObject);
            }

            return false;
        }

        private void FireEventTrigger()
        {
            if (onSuccessEventTrigger != null)
            {
                Debug.Log($"[InteractableToolTarget] {gameObject.name} - Firing linked ModularEventTrigger.");
                onSuccessEventTrigger.TryActivate();
            }
        }
    }
}
