using UnityEngine;
using FMODUnity;
using FMOD.Studio;

namespace MyGame.NPC
{
    /// <summary>
    /// Plays FMOD voice-over events for dialogue lines.
    ///
    /// Responsibilities:
    /// - Subscribing to DialogueManager's line/dialogue events
    /// - Starting the current line's voiceEventReference (if one is assigned - lines are
    ///   text-only by default)
    /// - Stopping voice when the dialogue ends, is interrupted, or (if configured) when the
    ///   player advances past a line early
    ///
    /// This does NOT block dialogue advancement while voice is still playing. DialogueSequence
    /// exposes a VoicePlaybackMode (Complete vs Interruptible) as configuration, but making
    /// DialogueManager actually wait for voice completion under "Complete" mode would require
    /// additional state in DialogueManager itself (an event/query for "is voice still playing").
    /// If you want that behavior, this class already tracks IsVoicePlaying, which you can wire
    /// into DialogueManager/DialogueInputHandler as needed.
    ///
    /// IMPORTANT - subscription timing: this script tries to subscribe to DialogueManager's events
    /// in BOTH OnEnable() and Start(). Unity does NOT guarantee DialogueManager.Instance is already
    /// set by the time this script's own OnEnable() runs - that depends on GameObject order in the
    /// Hierarchy. Start() is guaranteed to run only after every object's Awake() has completed, so
    /// retrying there guarantees a successful subscription regardless of Hierarchy order.
    /// </summary>
    public class DialogueAudioManager : MonoBehaviour
    {
        public static DialogueAudioManager Instance { get; private set; }

        [Header("Attachment")]
        [Tooltip("Transform the voice event follows for 3D attenuation/positioning. Defaults to the main camera if left empty.")]
        [SerializeField] private Transform audioAttachTarget;

        private EventInstance currentVoiceInstance;
        private bool hasActiveInstance = false;
        private bool subscribedToDialogueEvents = false;

        /// <summary>
        /// True while a voice event is currently playing (or has been started and not yet stopped).
        /// </summary>
        public bool IsVoicePlaying { get; private set; } = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[DialogueAudioManager] Multiple instances detected. Destroying duplicate.");
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (audioAttachTarget == null && Camera.main != null)
            {
                audioAttachTarget = Camera.main.transform;
            }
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
            StopCurrentVoice(true);
        }

        private void TrySubscribeToDialogueEvents()
        {
            if (subscribedToDialogueEvents) return;

            if (DialogueManager.Instance == null)
            {
                // Not an error - Start() will retry this.
                return;
            }

            DialogueManager.Instance.OnLineStarted += HandleLineStarted;
            DialogueManager.Instance.OnDialogueCompleted += HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted += HandleDialogueInterrupted;
            subscribedToDialogueEvents = true;
        }

        private void UnsubscribeFromDialogueEvents()
        {
            if (!subscribedToDialogueEvents) return;
            if (DialogueManager.Instance == null) return;

            DialogueManager.Instance.OnLineStarted -= HandleLineStarted;
            DialogueManager.Instance.OnDialogueCompleted -= HandleDialogueEnded;
            DialogueManager.Instance.OnDialogueInterrupted -= HandleDialogueInterrupted;
            subscribedToDialogueEvents = false;
        }

        private void HandleLineStarted(DialogueLine line, int lineIndex)
        {
            // Advancing to a new line always stops whatever the previous line was playing,
            // regardless of stopVoiceOnAdvance - you can't have two lines' voice overlapping.
            StopCurrentVoice(true);

            if (line.VoiceEventReference.IsNull)
            {
                // Text-only line, nothing to play.
                return;
            }

            currentVoiceInstance = RuntimeManager.CreateInstance(line.VoiceEventReference);

            if (audioAttachTarget != null)
            {
                RuntimeManager.AttachInstanceToGameObject(currentVoiceInstance, audioAttachTarget);
            }

            currentVoiceInstance.start();
            hasActiveInstance = true;
            IsVoicePlaying = true;
        }

        private void HandleDialogueEnded(DialogueSequence sequence) => StopCurrentVoice(true);
        private void HandleDialogueInterrupted(DialogueSequence sequence, int lineIndex) => StopCurrentVoice(true);

        private void Update()
        {
            if (!hasActiveInstance)
                return;

            currentVoiceInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.STOPPED)
            {
                IsVoicePlaying = false;
                ReleaseCurrentInstance();
            }
        }

        private void StopCurrentVoice(bool allowedByConfig)
        {
            if (!hasActiveInstance)
                return;

            bool sequenceAllowsStop = DialogueManager.Instance?.CurrentSequence == null
                || DialogueManager.Instance.CurrentSequence.VoicePlaybackMode == VoicePlaybackMode.Interruptible
                || DialogueManager.Instance.CurrentSequence.StopVoiceOnAdvance
                || allowedByConfig;

            if (!sequenceAllowsStop)
                return;

            currentVoiceInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            IsVoicePlaying = false;
            ReleaseCurrentInstance();
        }

        private void ReleaseCurrentInstance()
        {
            if (!hasActiveInstance)
                return;

            currentVoiceInstance.release();
            hasActiveInstance = false;
        }
    }
}
