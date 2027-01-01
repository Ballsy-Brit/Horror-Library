using System.Collections;
using System;
using UnityEngine;
using MyGame.Player;

namespace MyGame.Interaction
{
    [RequireComponent(typeof(Collider))]
    public class InteractiveDoor : MonoBehaviour, IInteractable, IInteractablePromptChangeNotifier
    {
        public event Action PromptChanged;

        [Header("Door Configuration")]
        [Tooltip("The name of the door shown in the UI.")]
        [SerializeField] private string doorName = "Wooden Door";

        [Tooltip("The pivot object to rotate. If left empty, it will rotate this object.")]
        [SerializeField] private Transform doorPivot;

        [Tooltip("The angle to rotate the door when opening (+90 or -90 depending on swing direction).")]
        [SerializeField] private float openAngle = 90f;

        [Tooltip("How fast the door rotates.")]
        [SerializeField] private float rotationSpeed = 5f;

        [Header("Lock Settings (Optional)")]
        [Tooltip("Check this if the door starts locked.")]
        [SerializeField] private bool isLocked = false;

        [Tooltip("The specific key required to unlock the door. Leave empty if locked permanently.")]
        [SerializeField] private string requiredKey = "";

        [Header("Audio")]
        [SerializeField] private FMODUnity.EventReference openSound;
        [Tooltip("Time in seconds to skip at the start of the OPEN audio (e.g. 1f to skip first second).")]
        [SerializeField, Range(0f, 3f)] private float openAudioOffset = 0.3f;

        [SerializeField] private FMODUnity.EventReference closeSound;
        [Tooltip("Time in seconds to skip at the start of the CLOSE audio.")]
        [SerializeField, Range(0f, 3f)] private float closeAudioOffset = 0.2f;

        [SerializeField] private FMODUnity.EventReference lockedSound;
        [SerializeField] private FMODUnity.EventReference unlockSound;

        [Header("Audio Root")]
        [Tooltip("Optional transform to use as the audio emitter root. If empty, the top-level parent (transform.root) will be used.")]
        [SerializeField] private Transform audioRoot;

        private bool isOpen = false;
        private bool isAnimating = false;
        private Quaternion closedRotation;
        private Quaternion openRotation;

        private void Start()
        {
            // If pivot is not assigned, assume this very object is the pivot
            if (doorPivot == null)
            {
                doorPivot = transform;
            }

            // Resolve audio root default to immediate parent if not provided (safer for prefabs)
            if (audioRoot == null)
            {
                audioRoot = transform.parent != null ? transform.parent : transform;
                Debug.Log($"[InteractiveDoor] audioRoot not set in inspector; defaulting to '{audioRoot.name}' ({(audioRoot == transform ? "self" : "parent")}).");
            }

            // Store the starting rotation as the closed state
            closedRotation = doorPivot.localRotation;

            // Calculate what the completely open rotation should be
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        }

        public string GetInteractPrompt()
        {
            if (isAnimating) return ""; // Hide the generic prompt while door is moving

            if (isLocked)
            {
                if (!string.IsNullOrEmpty(requiredKey))
                {
                    return $"{doorName} [E] Unlock (Requires {requiredKey})";
                }
                return $"{doorName} - Locked";
            }

            string action = isOpen ? "Close" : "Open";
            return $"{doorName} [E] {action}";
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            if (isAnimating) return false;

            // Handle unlocking logic
            if (isLocked)
            {
                if (!string.IsNullOrEmpty(requiredKey) && inventory != null && inventory.HasItem(requiredKey))
                {
                    // We have the key: unlock and optionally consume a key use
                    inventory.TryUseItem(requiredKey);
                    isLocked = false;
                    Debug.Log($"Successfully unlocked {doorName}.");

                    if (!unlockSound.IsNull)
                    {
                        if (audioRoot != null)
                        {
                            FMODUnity.RuntimeManager.PlayOneShotAttached(unlockSound, audioRoot.gameObject);
                        }
                        else
                        {
                            FMODUnity.RuntimeManager.PlayOneShotAttached(unlockSound, gameObject);
                        }
                    }

                    // Immediately open it upon unlocking
                    ToggleDoor();
                    return true;
                }
                else
                {
                    // Just jiggled a locked door
                    Debug.Log($"{doorName} is locked.");
                    if (!lockedSound.IsNull) 
                        FMODUnity.RuntimeManager.PlayOneShotAttached(lockedSound, audioRoot.gameObject);
                    return false;
                }
            }

            // Normal Open/Close
            ToggleDoor();
            return true;
        }

        private void ToggleDoor()
        {
            isOpen = !isOpen;
            StopAllCoroutines(); // Stop any current swing to smoothly reverse direction instantly

            // Play the correct sound with required offsets
            FMODUnity.EventReference evToPlay = isOpen ? openSound : closeSound;
            float offset = isOpen ? openAudioOffset : closeAudioOffset;

            if (!evToPlay.IsNull)
            {
                FMOD.Studio.EventInstance inst = FMODUnity.RuntimeManager.CreateInstance(evToPlay);
                var attachTarget = audioRoot != null ? audioRoot : transform; // prefer immediate transform fallback instead of top-level root; ensures emitter sits on correct object
                var rb = attachTarget.GetComponent<Rigidbody>();
                FMODUnity.RuntimeManager.AttachInstanceToGameObject(inst, attachTarget, rb);
                inst.setTimelinePosition((int)(offset * 1000f));
                inst.start();
                inst.release();
                var _sb_door = new System.Text.StringBuilder(128);
                _sb_door.Append("[InteractiveDoor] Playing '");
                _sb_door.Append(evToPlay.ToString());
                _sb_door.Append("' on '");
                _sb_door.Append(attachTarget.name);
                _sb_door.Append("' (offset ");
                _sb_door.Append(offset);
                _sb_door.Append("s).");
                Debug.Log(_sb_door.ToString());

            }

            StartCoroutine(AnimateDoor(isOpen ? openRotation : closedRotation));
        }

        private IEnumerator AnimateDoor(Quaternion targetRotation)
        {
            isAnimating = true;
            PromptChanged?.Invoke();

            // Smoothly rotate over time until we are incredibly close to the target angle
            while (Quaternion.Angle(doorPivot.localRotation, targetRotation) > 0.1f)
            {
                doorPivot.localRotation = Quaternion.Slerp(doorPivot.localRotation, targetRotation, Time.deltaTime * rotationSpeed);
                yield return null; // Wait for next frame
            }

            // Snap exactly to the final degree to prevent floating point inaccuracies
            doorPivot.localRotation = targetRotation;
            isAnimating = false;
            PromptChanged?.Invoke();
        }

        /// <summary>
        /// Forces the door to open regardless of locking or keys.
        /// Useful for scripted trigger events.
        /// </summary>
        public void ForceOpen()
        {
            ForceOpenAndGetCompletion();
        }

        public Coroutine ForceOpenAndGetCompletion()
        {
            if (!isOpen)
            {
                isOpen = true; // Set open

                // Bypass locks
                if (isLocked) isLocked = false; 
                PromptChanged?.Invoke();

                StopAllCoroutines();
                Coroutine animation = gameObject.activeInHierarchy ? StartCoroutine(AnimateDoor(openRotation)) : null;
                if (!openSound.IsNull)
                {
                    FMOD.Studio.EventInstance inst = FMODUnity.RuntimeManager.CreateInstance(openSound);
                    var attachTarget = audioRoot != null ? audioRoot : transform; // immediate fallback
                    var rb = attachTarget.GetComponent<Rigidbody>();
                    FMODUnity.RuntimeManager.AttachInstanceToGameObject(inst, attachTarget, rb);
                    inst.setTimelinePosition((int)(openAudioOffset * 1000f));
                    inst.start();
                    inst.release();
                    Debug.Log($"[InteractiveDoor] Playing 'open' on '{attachTarget.name}' (offset {openAudioOffset}s).");
                }

                return animation;
            }

            return null;
        }

        /// <summary>
        /// Forces the door to close.
        /// </summary>
        public void ForceClose()
        {
            ForceCloseAndGetCompletion();
        }

        public Coroutine ForceCloseAndGetCompletion()
        {
            if (isOpen)
            {
                isOpen = false;
                PromptChanged?.Invoke();
                StopAllCoroutines();
                Coroutine animation = gameObject.activeInHierarchy ? StartCoroutine(AnimateDoor(closedRotation)) : null;
                if (!closeSound.IsNull)
                {
                    FMOD.Studio.EventInstance inst = FMODUnity.RuntimeManager.CreateInstance(closeSound);
                    var attachTarget = audioRoot != null ? audioRoot : transform; // immediate fallback
                    var rb = attachTarget.GetComponent<Rigidbody>();
                    FMODUnity.RuntimeManager.AttachInstanceToGameObject(inst, attachTarget, rb);
                    inst.setTimelinePosition((int)(closeAudioOffset * 1000f));
                    inst.start();
                    inst.release();
                    Debug.Log($"[InteractiveDoor] Playing 'close' on '{attachTarget.name}' (offset {closeAudioOffset}s).");
                }

                return animation;
            }

            return null;
        }

        /// <summary>
        /// Unlocks the door without a key.
        /// </summary>
        public void ForceUnlock()
        {
            isLocked = false;
            PromptChanged?.Invoke();
            if (!unlockSound.IsNull)
            {
                FMODUnity.RuntimeManager.PlayOneShotAttached(unlockSound, audioRoot != null ? audioRoot.gameObject : gameObject);
            }
        }

        /// <summary>
        /// Locks the door artificially.
        /// </summary>
        public void ForceLock()
        {
            isLocked = true;
            PromptChanged?.Invoke();
            // Optionally play a sound
        }
    }
}
