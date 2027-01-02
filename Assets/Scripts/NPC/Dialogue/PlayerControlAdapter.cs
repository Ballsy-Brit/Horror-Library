using UnityEngine;
using MyGame.Player;

namespace MyGame.NPC
{
    /// <summary>
    /// Adapts DialogueManager's lock/unlock requests to your player by disabling/enabling the
    /// PlayerController component itself. Attach to the same GameObject as PlayerController.
    ///
    /// Since PlayerController.Update() is the sole driver of movement, look, head bob, and
    /// stamina (locomotion and camera have no independent Update of their own - they're called
    /// from PlayerController), disabling PlayerController stops all of it in one step. Its own
    /// OnEnable()/OnDisable() already handle enabling/disabling its InputActions, so no direct
    /// access to PlayerController's or PlayerLocomotion's internals is needed here.
    ///
    /// IMPORTANT: if a CameraFocusController exists in the scene, unlocking waits for its
    /// OnFocusReturned event instead of unlocking immediately on dialogue end. Without this,
    /// PlayerController would start reading mouse input again and driving camera rotation at the
    /// exact same moment CameraFocusController's own "rotate back to default" coroutine is still
    /// running on the same Transform - both writing to camera rotation simultaneously causes a
    /// wobble/fight during the exit transition. If no CameraFocusController is present, unlocking
    /// happens immediately as before.
    ///
    /// IMPORTANT - subscription timing: this script tries to subscribe to DialogueManager's events
    /// in BOTH OnEnable() and Start(). Unity does NOT guarantee DialogueManager.Instance is already
    /// set by the time this script's own OnEnable() runs - that depends on GameObject order in the
    /// Hierarchy. Start() is guaranteed to run only after every object's Awake() has completed, so
    /// retrying there guarantees a successful subscription regardless of Hierarchy order.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerControlAdapter : MonoBehaviour, IPlayerControlLockable
    {
        private PlayerController playerController;
        private System.IDisposable controlBlock;
        private bool isLocked = false;
        private bool waitingForCameraReturn = false;
        private bool subscribedToDialogueEvents = false;

        private void Awake()
        {
            playerController = GetComponent<PlayerController>();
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
            if (waitingForCameraReturn && CameraFocusController.Instance != null)
            {
                CameraFocusController.Instance.OnFocusReturned -= HandleCameraFocusReturned;
            }

            UnsubscribeFromDialogueEvents();
            UnlockPlayerControl(); // never leave a block behind
        }

        private void TrySubscribeToDialogueEvents()
        {
            if (subscribedToDialogueEvents) return;

            if (DialogueManager.Instance == null)
            {
                // Not an error - Start() will retry this.
                return;
            }

            DialogueManager.Instance.OnDialogueStarted += HandleDialogueStarted;
            DialogueManager.Instance.OnDialogueCompleted += HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted += HandleDialogueInterrupted;
            subscribedToDialogueEvents = true;
        }

        private void UnsubscribeFromDialogueEvents()
        {
            if (!subscribedToDialogueEvents) return;
            if (DialogueManager.Instance == null) return;

            DialogueManager.Instance.OnDialogueStarted -= HandleDialogueStarted;
            DialogueManager.Instance.OnDialogueCompleted -= HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted -= HandleDialogueInterrupted;
            subscribedToDialogueEvents = false;
        }

        private void HandleDialogueStarted(DialogueSequence sequence) => LockPlayerControl();
        private void HandleDialogueEnded(DialogueSequence sequence) => RequestUnlock();
        private void HandleDialogueInterrupted(DialogueSequence sequence, int lineIndex) => RequestUnlock();

        private void RequestUnlock()
        {
            if (CameraFocusController.Instance != null)
            {
                waitingForCameraReturn = true;
                CameraFocusController.Instance.OnFocusReturned += HandleCameraFocusReturned;
            }
            else
            {
                UnlockPlayerControl();
            }
        }

        private void HandleCameraFocusReturned()
        {
            if (CameraFocusController.Instance != null)
            {
                CameraFocusController.Instance.OnFocusReturned -= HandleCameraFocusReturned;
            }

            waitingForCameraReturn = false;
            UnlockPlayerControl();
        }

        public void LockPlayerControl()
        {
            if (isLocked) return;
            isLocked = true;

            if (playerController != null)
            {
                controlBlock = playerController.Permissions.Block(PlayerCapability.All, "Dialogue");
                GetComponent<PlayerCamera>()?.ResetLookState();
            }
        }

        public void UnlockPlayerControl()
        {
            if (!isLocked) return;
            isLocked = false;

            if (playerController != null)
            {
                controlBlock?.Dispose();
                controlBlock = null;
            }
        }

        public bool IsPlayerControlLocked() => isLocked;
    }
}
