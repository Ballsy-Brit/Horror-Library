using UnityEngine;
using System;
using System.Collections;

namespace MyGame.NPC
{
    /// <summary>
    /// Smoothly rotates the camera to focus on an NPC during dialogue, and restores its original
    /// rotation when the dialogue ends or is interrupted. Attach to the same GameObject as your
    /// PlayerCamera.
    ///
    /// Unlike DialogueManager's events (which don't carry an NPC reference), focusing requires
    /// knowing WHICH transform to look at - so FocusOnNPC() is called directly by whatever starts
    /// the dialogue (see NPCInteractable.OnInteract), rather than being driven purely by
    /// events. Restoring the camera afterward IS purely event-driven, since "go back to normal"
    /// doesn't need any extra information.
    ///
    /// Fires OnFocusReturned once the return-to-default rotation has fully finished. Other systems
    /// (like PlayerControlAdapter) can wait for this before re-enabling camera/movement input, to
    /// avoid both this coroutine and the player's own look input fighting over the same Transform
    /// during the return transition.
    ///
    /// NOTE: the "disableWhileFocusing" list should normally be left EMPTY if you're using
    /// PlayerControlAdapter to disable PlayerController - PlayerController is what actually calls
    /// into PlayerCamera/PlayerLocomotion every frame, so disabling those two directly instead of
    /// PlayerController does NOT stop them from running (Unity only skips Update()/FixedUpdate()
    /// on a disabled component - it does nothing to stop other scripts from calling its public
    /// methods directly, which is exactly what PlayerController does). Only add scripts here that
    /// truly aren't managed anywhere else.
    ///
    /// IMPORTANT - Time.timeScale: the rotation coroutine below runs on UNSCALED time
    /// (Time.unscaledDeltaTime), not Time.deltaTime. If your game pauses (Time.timeScale = 0)
    /// while dialogue is active, a coroutine driven by Time.deltaTime would never advance, meaning
    /// the camera would freeze mid-rotation and OnFocusReturned would never fire - which would
    /// leave PlayerControlAdapter (which waits on that event) stuck locked forever.
    ///
    /// IMPORTANT - subscription timing: this script tries to subscribe to DialogueManager's events
    /// in BOTH OnEnable() and Start(). Unity does NOT guarantee that DialogueManager's Awake() (and
    /// therefore DialogueManager.Instance being set) has already run by the time this script's own
    /// OnEnable() fires - that depends on GameObject order in the Hierarchy, which is fragile. Start()
    /// IS guaranteed to run only after every object's Awake() has completed, so retrying there
    /// guarantees a successful subscription regardless of Hierarchy order.
    /// </summary>
    public class CameraFocusController : MonoBehaviour
    {
        public static CameraFocusController Instance { get; private set; }

        [Header("Focus Settings")]
        [Tooltip("How long the camera takes to rotate toward the NPC (and back afterward).")]
        [SerializeField] private float transitionDuration = 0.6f;
        [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Optional: Scripts To Freeze While Focusing")]
        [Tooltip("Leave this EMPTY if you're using PlayerControlAdapter - it already disables PlayerController for the whole dialogue duration, which is the only thing that needs disabling. Only add scripts here that aren't already managed elsewhere.")]
        [SerializeField] private Behaviour[] disableWhileFocusing;

        /// <summary>
        /// Fired once the camera has fully finished rotating back to its pre-focus rotation.
        /// Also fires immediately if ReturnToDefault() is called while not currently focusing,
        /// so listeners waiting on this event always eventually receive it.
        /// </summary>
        public event Action OnFocusReturned;

        private Quaternion originalRotation;
        private Coroutine focusRoutine;
        private bool isFocusing = false;
        private bool subscribedToDialogueEvents = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[CameraFocusController] Multiple instances detected. Destroying duplicate.");
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnEnable()
        {
            TrySubscribeToDialogueEvents();
        }

        private void Start()
        {
            // Second attempt: guaranteed to run after every object's Awake(), so
            // DialogueManager.Instance is guaranteed to be set by now, regardless of
            // Hierarchy/execution order between GameObjects.
            TrySubscribeToDialogueEvents();
        }

        private void OnDisable()
        {
            UnsubscribeFromDialogueEvents();
        }

        private void TrySubscribeToDialogueEvents()
        {
            if (subscribedToDialogueEvents) return;

            if (DialogueManager.Instance == null)
            {
                // Not an error - Start() will retry this. Only worth a warning if we're
                // still failing after Start() has already run once.
                return;
            }

            DialogueManager.Instance.OnDialogueCompleted += HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted += HandleDialogueInterrupted;
            subscribedToDialogueEvents = true;
        }

        private void UnsubscribeFromDialogueEvents()
        {
            if (!subscribedToDialogueEvents) return;
            if (DialogueManager.Instance == null) return;

            DialogueManager.Instance.OnDialogueCompleted -= HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted -= HandleDialogueInterrupted;
            subscribedToDialogueEvents = false;
        }

        private void HandleDialogueEnded(DialogueSequence sequence) => ReturnToDefault();
        private void HandleDialogueInterrupted(DialogueSequence sequence, int lineIndex) => ReturnToDefault();

        /// <summary>
        /// Call this directly (e.g. from NPCInteractable right after successfully starting a
        /// dialogue) with the NPC's speak-from transform to smoothly rotate the camera toward it.
        /// </summary>
        public void FocusOnNPC(Transform npcTransform)
        {
            if (npcTransform == null) return;

            if (!isFocusing)
            {
                originalRotation = transform.rotation;
            }

            SetFrozen(true);
            GetComponentInParent<MyGame.Player.PlayerCamera>()?.SetFocusing(true);
            isFocusing = true;

            if (focusRoutine != null) StopCoroutine(focusRoutine);

            // Flatten to yaw-only (ignore height difference entirely) so the camera never pitches
            // toward a near-vertical direction, which is what causes Quaternion.LookRotation to
            // become unstable and produce an unintended roll/tilt. This guarantees a level,
            // tilt-free focus rotation regardless of how tall the NPC is or how close you are.
            Vector3 flatDirection = npcTransform.position - transform.position;
            flatDirection.y = 0f;

            Quaternion targetRotation = flatDirection.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(flatDirection.normalized, Vector3.up)
                : transform.rotation;

            focusRoutine = StartCoroutine(RotateTo(targetRotation, transitionDuration));
        }

        /// <summary>
        /// Smoothly returns the camera to the rotation it had before FocusOnNPC was called.
        /// Fires OnFocusReturned when done - or immediately, if there was nothing to return from.
        /// </summary>
        public void ReturnToDefault()
        {
            if (!isFocusing)
            {
                OnFocusReturned?.Invoke();
                return;
            }

            if (focusRoutine != null) StopCoroutine(focusRoutine);

            focusRoutine = StartCoroutine(RotateTo(originalRotation, transitionDuration, () =>
            {
                SetFrozen(false);
                GetComponentInParent<MyGame.Player.PlayerCamera>()?.SetFocusing(false);
                isFocusing = false;
                OnFocusReturned?.Invoke();
            }));
        }

        private IEnumerator RotateTo(Quaternion target, float duration, Action onComplete = null)
        {
            Quaternion start = transform.rotation;

            if (duration <= 0f)
            {
                transform.rotation = target;
                onComplete?.Invoke();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                // Unscaled time on purpose - see the class-level comment above.
                elapsed += Time.unscaledDeltaTime;
                float t = transitionCurve.Evaluate(Mathf.Clamp01(elapsed / duration));
                transform.rotation = Quaternion.Slerp(start, target, t);
                yield return null;
            }

            transform.rotation = target;
            onComplete?.Invoke();
        }

        private void SetFrozen(bool frozen)
        {
            foreach (var behaviour in disableWhileFocusing)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = !frozen;
                }
            }
        }
    }
}
