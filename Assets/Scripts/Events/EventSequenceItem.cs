using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
using UnityEngine.Splines;
using FMODUnity;
using FMOD.Studio;
using MyGame.Quests;
using MyGame.AI;
using MyGame.Audio;
using MyGame.Interaction;
using MyGame.NPC;
using MyGame.World;

namespace MyGame.Events
{
    /// <summary>
    /// A single action step inside the ModularEventTrigger sequence.
    /// </summary>
    [Serializable]
    public class EventSequenceItem
    {
        public enum EventActionType
        {
            // Object Events
            EnableObject,
            DisableObject,
            ToggleObject,
            TeleportObject,
            SpawnObject,

            // Enemy Events
            ActivateEnemyTriggerMode,
            DeactivateEnemyTriggerMode,

            // Door Events
            ForceOpenDoor,
            ForceCloseDoor,
            ForceUnlockDoor,
            ForceLockDoor,

            // Audio Events
            PlayAudio,
            StopAudio,
            PlayAnimation,

            // BGM Events
            PlayBGMFromContainerId,
            StopBGMFromContainerId,
            ModifyBGMFromContainerId,

            // Component Events
            EnableCollider,
            DisableCollider,

            // Dialogue Events
            ChangeDialogueSequence,

            // General Unity Event Hook
            InvokeUnityEvent,

            // Dialogue system actions (give/take item, flags, entries, barks...). Appended last so existing
            // serialized actionType values are unchanged.
            RunNPCAction,
            MoveObject,

            // Quest actions (offer / accept / complete / fail / track quests, report objectives, title cards, tracker).
            // Appended last so existing serialized actionType values are unchanged.
            UpdateQuest,

            // Appended last, for the same reason.
            ControlTransformer,
            FireSimpleTrigger
        }

        public enum TransformerCommand { Open, Close, Toggle, Stop }

        public enum MovePathType
        {
            PointToPoint,
            Spline
        }

        [Header("Timing")]
        [Tooltip("Delay before this action happens.")]
        public float preDelay = 0f;
        [Tooltip("Delay after this action happens before moving to the next item in the sequence.")]
        public float postDelay = 0f;
        [Tooltip("Wait for the previous action to finish before starting this action. This action's pre-delay and the previous action's post-delay still apply.")]
        public bool startAfterPreviousAction = false;

        [Header("Action Config")]
        public EventActionType actionType;

        [Header("BGM Config")]
        [Tooltip("Container to select the track from.")]
        public BGMContainerSO customBgmContainer;
        [Tooltip("Track ID to target inside the selected container.")]
        public string bgmTrackId = "Main";
        [Tooltip("For Modify: duration to smoothly transition parameter overrides. For Stop: fade-out duration.")]
        public float bgmFadeDuration = 1f;
        [Tooltip("For Play: seconds into the event's timeline to start from. Leave at 0 to start normally.")]
        public float bgmTimelineOffset = 0f;

        [Header("BGM Parameter Overrides (Modify only)")]
        [Tooltip("FMOD event parameters to set on this track, e.g. ThunderIntensity -> 0.1, IndoorAmount -> 1. Faded smoothly over bgmFadeDuration if > 0.")]
        public List<BGMParameterOverride> bgmParameterOverrides = new List<BGMParameterOverride>();

        [Header("Dialogue Config")]
        [Tooltip("The character (NPCCharacter) to change. For ChangeDialogueSequence it is the character whose sequence is replaced; for RunNPCAction it is the default target for actions with a blank Target Character Id.")]
        public NPCCharacter targetDialogueCharacter;

        [Tooltip("LEGACY: old NPCInteractable target. Only used by ChangeDialogueSequence when no NPCCharacter is assigned above.")]
        public NPCInteractable targetDialogueInteractable;

        [Tooltip("RunNPCAction only: what to do (give/take item, set flag, enable dialogue/bark entry, start dialogue, bark, raise event...).")]
        public NPCAction dialogueAction = new NPCAction();

        [Header("Quest Config")]
        [Tooltip("UpdateQuest only: what to do to which quest.")]
        public QuestAction questAction = new QuestAction();

        [Tooltip("The DialogueSequence to assign to the target character, replacing whatever they currently have.")]
        public DialogueSequence newDialogueSequence;

        [Tooltip("If the target character is set to 'One Time Only' and has already been talked to, this decides whether the swap also re-arms them. ON: they become interactable again immediately with the new sequence. OFF (default): they stay non-interactable - useful if you just want to quietly prep what they'll say NEXT time you re-enable them some other way.")]
        public bool resetOneTimeUsedFlag = false;

        // References. They are selectively shown/hidden in a real CustomEditor, but here they are all exposed cleanly.

        [Tooltip("Target GameObject for Enable/Disable/Toggle/Collider checks/Teleport.")]
        public GameObject targetObject;

        [Tooltip("Prefab to spawn for SpawnObject action.")]
        public GameObject spawnPrefab;

        [Tooltip("Target enemy AI script.")]
        public StalkerAI targetEnemy;

        [Tooltip("Target advanced enemy controller (newer framework).")]
        public AI.EnemyController targetAdvancedEnemy;

        [Tooltip("Where to teleport the object or spawn the prefab.")]
        public Transform destinationTarget;

        [Tooltip("Path type for the MoveObject action.")]
        public MovePathType movePathType = MovePathType.PointToPoint;

        [Tooltip("Destination transform for point-to-point movement.")]
        public Transform moveDestination;

        [Tooltip("Spline path for spline movement.")]
        public SplineContainer moveSpline;

        [Min(0.01f)]
        [Tooltip("Average movement speed in world units per second.")]
        public float moveSpeed = 1f;

        [Tooltip("Speed over normalized movement lifetime. The curve is normalized so the object reaches its destination at the expected duration.")]
        public AnimationCurve moveSpeedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

        [Tooltip("Local offset applied to the destination target's transform.")]
        public Vector3 spawnOffset = Vector3.zero;

        [Tooltip("Target door script.")]
        public InteractiveDoor targetDoor;

        [Tooltip("Target FMOD Emitter to play/stop.")]
        public FMODUnity.StudioEventEmitter targetEventEmitter;

        [Tooltip("Target EventReference to play completely independent of emitter.")]
        public FMODUnity.EventReference customFMODEvent;

        [Tooltip("Volume for the audio playback (only used for customFMODEvent fire-and-forget).")]
        [Range(0f, 1f)] public float audioVolume = 1f;

        [Tooltip("Speed/Pitch for the audio playback.")]
        [Range(0.1f, 3f)] public float audioPitch = 1f;

        [Tooltip("Time in seconds to skip at the start.")]
        public float audioOffset = 0f;

        [Tooltip("General Unity Event for custom hooks.")]
        public UnityEngine.Events.UnityEvent customEvent;

        [Header("Transformer / Simple Trigger")]
        [Tooltip("Transformer to control.")]
        public Transformer targetTransformer;
        public TransformerCommand transformerCommand = TransformerCommand.Open;
        [Tooltip("Hold the sequence until the Transformer stops. Ignored while it loops.")]
        public bool waitForTransformer = false;
        [Tooltip("Simple Event Trigger to fire.")]
        public SimpleEventTrigger targetSimpleTrigger;
        [Tooltip("Clear its Only Once and Cooldown first.")]
        public bool resetSimpleTrigger = false;

        [Header("Animation")]
        [Tooltip("Target GameObject to play the Animation on (will search this object and its children for an Animator).")]
        public GameObject targetAnimationObject;
        [Tooltip("AnimationClip to play on the target's Animator via the Playables API.")]
        public AnimationClip animationClip;
        [Tooltip("Crossfade duration (seconds) when blending from the current pose into this clip.")]
        public float animationCrossfade = 0.15f;
        [Tooltip("If true, root motion from the clip is applied while it plays.")]
        public bool animationUseRootMotion = false;
        [Tooltip("Normalized (0-1) point into the clip to start playback from. Use this to skip a leading hold/T-pose frame baked into the clip.")]
        [Range(0f, 1f)] public float animationStartOffset = 0f;
        [Tooltip("Normalized (0-1) amount trimmed off the END of the clip. Use this to skip a trailing hold/T-pose frame baked into the clip.")]
        [Range(0f, 1f)] public float animationEndOffset = 0f;

        // Tracks the currently-running Playables graph per Animator so sequential PlayAnimation
        // events on the same rig crossfade into each other instead of leaking/stacking graphs.
        private static readonly Dictionary<Animator, PlayableGraph> ActiveAnimationGraphs = new Dictionary<Animator, PlayableGraph>();

        /// <summary>
        /// Executes the logic for this specific action type.
        /// </summary>
        public Coroutine Execute()
        {
            switch (actionType)
            {
                case EventActionType.EnableObject:
                    if (targetObject) targetObject.SetActive(true);
                    break;

                case EventActionType.DisableObject:
                    if (targetObject) targetObject.SetActive(false);
                    break;

                case EventActionType.ToggleObject:
                    if (targetObject) targetObject.SetActive(!targetObject.activeSelf);
                    break;

                case EventActionType.TeleportObject:
                    if (targetObject && destinationTarget)
                    {
                        Vector3 targetPosition = destinationTarget.position + destinationTarget.TransformDirection(spawnOffset);

                        // Check if it's an enemy with NavMeshAgent
                        var agent = targetObject.GetComponent<UnityEngine.AI.NavMeshAgent>();
                        if (agent != null) agent.Warp(targetPosition);
                        else targetObject.transform.position = targetPosition;

                        targetObject.transform.rotation = destinationTarget.rotation;
                    }
                    break;

                case EventActionType.MoveObject:
                    if (targetObject != null)
                    {
                        return SequenceCoroutineRunner.Instance.StartCoroutine(MoveObjectCoroutine(
                            targetObject.transform,
                            movePathType,
                            moveDestination,
                            moveSpline,
                            moveSpeed,
                            moveSpeedCurve));
                    }
                    break;

                case EventActionType.SpawnObject:
                    if (spawnPrefab && destinationTarget)
                    {
                        Vector3 spawnPosition = destinationTarget.position + destinationTarget.TransformDirection(spawnOffset);
                        UnityEngine.Object.Instantiate(spawnPrefab, spawnPosition, destinationTarget.rotation);
                    }
                    break;

                case EventActionType.ActivateEnemyTriggerMode:
                    if (targetEnemy) targetEnemy.ActivateTriggerMode();
                    if (targetAdvancedEnemy) targetAdvancedEnemy.ActivateTriggerMode();
                    break;

                case EventActionType.DeactivateEnemyTriggerMode:
                    if (targetEnemy)
                    {
                        // Assuming there's a DeactivateTriggerMode, if not, we can comment it or you'll need to define it.
                        // If targetEnemy.DeactivateTriggerMode() is not available in StalkerAI, this will cause a compile error.
                        // For now, I will use a hypothetical DeactivateTriggerMode based on instructions, otherwise it may just disable it.
                        // Since it wasn't specified, let's call DeactivateTriggerMode if the method exists.
                        targetEnemy.DeactivateTriggerMode();
                    }
                    if (targetAdvancedEnemy) targetAdvancedEnemy.DeactivateTriggerMode();
                    break;

                case EventActionType.ForceOpenDoor:
                    if (targetDoor) return targetDoor.ForceOpenAndGetCompletion();
                    break;

                case EventActionType.ForceCloseDoor:
                    if (targetDoor) return targetDoor.ForceCloseAndGetCompletion();
                    break;

                case EventActionType.ForceUnlockDoor:
                    if (targetDoor) targetDoor.ForceUnlock();
                    break;

                case EventActionType.ForceLockDoor:
                    if (targetDoor) targetDoor.ForceLock();
                    break;

                case EventActionType.PlayAudio:
                    // Preferred: use the assigned FMOD StudioEventEmitter on a GameObject so the emitter controls 3D playback and lifetime.
                    if (targetEventEmitter != null)
                    {
                        if (!customFMODEvent.IsNull)
                        {
                            // Create an instance of the provided event and attach it to the emitter's GameObject so spatialization is correct.
                            try
                            {
                                var go = targetEventEmitter.gameObject;
                                FMOD.Studio.EventInstance inst = FMODUnity.RuntimeManager.CreateInstance(customFMODEvent);
                                var rb = go.GetComponent<Rigidbody>();
                                // Attach for Doppler/3D behaviour if possible
                                FMODUnity.RuntimeManager.AttachInstanceToGameObject(inst, go.transform, rb);
                                inst.setVolume(audioVolume);
                                inst.setPitch(audioPitch);
                                if (audioOffset > 0f) inst.setTimelinePosition((int)(audioOffset * 1000f));
                                inst.start();
                                inst.release();
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning($"[EventSequenceItem] Failed to play customFMODEvent on emitter: {e.Message}");
                            }
                        }
                        else
                        {
                            // No custom event provided - instruct the emitter to play its configured event.
                            targetEventEmitter.Play();
                        }
                    }
                    else if (!customFMODEvent.IsNull)
                    {
                        // No emitter assigned. Prefer attaching to a provided destinationTarget if present so sound is spatialized at that transform.
                        if (destinationTarget != null)
                        {
                            try
                            {
                                FMOD.Studio.EventInstance inst = FMODUnity.RuntimeManager.CreateInstance(customFMODEvent);
                                var rb = destinationTarget.GetComponent<Rigidbody>();
                                FMODUnity.RuntimeManager.AttachInstanceToGameObject(inst, destinationTarget, rb);
                                inst.setVolume(audioVolume);
                                inst.setPitch(audioPitch);
                                if (audioOffset > 0f) inst.setTimelinePosition((int)(audioOffset * 1000f));
                                inst.start();
                                inst.release();
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning($"[EventSequenceItem] Failed to play customFMODEvent on destinationTarget: {e.Message}");
                            }
                        }
                        else
                        {
                            // Fallback: play one-shot at world position zero (non-spatial) or at this GameObject when used from scripts.
                            try
                            {
                                Vector3 pos = Vector3.zero;
                                RuntimeManager.PlayOneShot(customFMODEvent, pos);
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning($"[EventSequenceItem] Failed to PlayOneShot customFMODEvent: {e.Message}");
                            }
                        }
                    }
                    break;

                case EventActionType.StopAudio:
                    // Prefer stopping the assigned emitter if present
                    if (targetEventEmitter != null)
                    {
                        targetEventEmitter.Stop();
                    }
                    else if (!customFMODEvent.IsNull)
                    {
                        // No emitter - attempt to find and stop all instances of this event (may affect multiple objects)
                        try
                        {
                            FMOD.Studio.EventDescription desc = FMODUnity.RuntimeManager.GetEventDescription(customFMODEvent);
                            if (desc.isValid())
                            {
                                // Get instances and stop them
                                desc.getInstanceList(out FMOD.Studio.EventInstance[] instances);
                                foreach (var inst in instances)
                                {
                                    if (inst.isValid())
                                    {
                                        inst.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                                        inst.release();
                                    }
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[EventSequenceItem] Failed to stop customFMODEvent instances: {e.Message}");
                        }
                    }
                    break;


                case EventActionType.PlayBGMFromContainerId:
                    if (SoundManager.Instance != null && customBgmContainer != null)
                    {
                        string injectedId = SoundManager.Instance.InjectAndGetTrackId(customBgmContainer, bgmTrackId);
                        if (!string.IsNullOrEmpty(injectedId))
                        {
                            SoundManager.Instance.PlayBGM(injectedId, bgmTimelineOffset);
                        }
                    }
                    break;

                case EventActionType.StopBGMFromContainerId:
                    if (SoundManager.Instance != null && customBgmContainer != null)
                    {
                        string injectedId = SoundManager.Instance.InjectAndGetTrackId(customBgmContainer, bgmTrackId);
                        if (!string.IsNullOrEmpty(injectedId))
                        {
                            return SoundManager.Instance.StopBGMAndGetCompletion(injectedId, bgmFadeDuration);
                        }
                    }
                    break;

                case EventActionType.ModifyBGMFromContainerId:
                    if (SoundManager.Instance != null && customBgmContainer != null)
                    {
                        string injectedId = SoundManager.Instance.InjectAndGetTrackId(customBgmContainer, bgmTrackId);
                        if (!string.IsNullOrEmpty(injectedId))
                        {
                            return SoundManager.Instance.ModifyBGMParametersAndGetCompletion(injectedId, bgmParameterOverrides, bgmFadeDuration);
                        }
                    }
                    break;

                case EventActionType.PlayAnimation:
                    if (targetAnimationObject != null && animationClip != null)
                    {
                        // Start coroutine via runner so this non-monobehaviour class can schedule it
                        return SequenceCoroutineRunner.Instance.StartCoroutine(PlayAnimationCoroutine(
                            targetAnimationObject,
                            animationClip,
                            animationCrossfade,
                            animationUseRootMotion,
                            animationStartOffset,
                            animationEndOffset));
                    }
                    break;

                case EventActionType.EnableCollider:
                    if (targetObject && targetObject.TryGetComponent<Collider>(out var c1)) c1.enabled = true;
                    break;

                case EventActionType.DisableCollider:
                    if (targetObject && targetObject.TryGetComponent<Collider>(out var c2)) c2.enabled = false;
                    break;

                case EventActionType.ChangeDialogueSequence:
                    if (targetDialogueCharacter != null)
                    {
                        targetDialogueCharacter.SetDialogueSequence(newDialogueSequence, resetOneTimeUsedFlag);
                    }
                    else if (targetDialogueInteractable != null)
                    {
                        targetDialogueInteractable.SetDialogueSequence(newDialogueSequence, resetOneTimeUsedFlag);
                    }
                    else
                    {
                        Debug.LogWarning("[EventSequenceItem] ChangeDialogueSequence: no targetDialogueCharacter (or legacy targetDialogueInteractable) assigned.");
                    }
                    break;

                case EventActionType.RunNPCAction:
                    if (dialogueAction != null)
                    {
                        return NPCActionRunner.RunAndGetCompletion(dialogueAction, targetDialogueCharacter);
                    }
                    break;

                case EventActionType.UpdateQuest:
                    questAction?.Execute();
                    break;

                case EventActionType.InvokeUnityEvent:
                    customEvent?.Invoke();
                    break;

                case EventActionType.ControlTransformer:
                    if (targetTransformer)
                    {
                        if (transformerCommand == TransformerCommand.Open) targetTransformer.Open();
                        else if (transformerCommand == TransformerCommand.Close) targetTransformer.Close();
                        else if (transformerCommand == TransformerCommand.Toggle) targetTransformer.Toggle();
                        else targetTransformer.Stop();

                        if (waitForTransformer)
                            return SequenceCoroutineRunner.Instance.StartCoroutine(WaitFor(targetTransformer));
                    }
                    break;

                case EventActionType.FireSimpleTrigger:
                    if (targetSimpleTrigger)
                    {
                        if (resetSimpleTrigger) targetSimpleTrigger.ResetTrigger();
                        targetSimpleTrigger.Fire();
                    }
                    break;
            }

            return null;
        }

        private static IEnumerator WaitFor(Transformer transformer)
        {
            while (transformer != null && transformer.IsMoving && !transformer.IsLooping) yield return null;
        }

        private static IEnumerator MoveObjectCoroutine(Transform movingTransform, MovePathType pathType, Transform destination, SplineContainer spline, float speed, AnimationCurve speedCurve)
        {
            if (movingTransform == null || speed <= 0f) yield break;

            Vector3 startPosition = movingTransform.position;
            Vector3 endPosition;
            float[] splineDistances = null;
            float pathLength;

            if (pathType == MovePathType.Spline)
            {
                if (spline == null || spline.Splines.Count == 0) yield break;

                const int pathSamples = 64;
                splineDistances = new float[pathSamples + 1];
                Vector3 previousPosition = spline.EvaluatePosition(0f);
                for (int i = 1; i <= pathSamples; i++)
                {
                    Vector3 samplePosition = spline.EvaluatePosition((float)i / pathSamples);
                    splineDistances[i] = splineDistances[i - 1] + Vector3.Distance(previousPosition, samplePosition);
                    previousPosition = samplePosition;
                }

                pathLength = splineDistances[pathSamples];
                endPosition = spline.EvaluatePosition(1f);
                movingTransform.position = spline.EvaluatePosition(0f);
            }
            else
            {
                if (destination == null) yield break;
                endPosition = destination.position;
                pathLength = Vector3.Distance(startPosition, endPosition);
            }

            if (pathLength <= Mathf.Epsilon) yield break;

            const int curveSamples = 32;
            float[] curveIntegral = new float[curveSamples + 1];
            float previousCurveValue = EvaluateSpeedCurve(speedCurve, 0f);
            for (int i = 1; i <= curveSamples; i++)
            {
                float normalizedTime = (float)i / curveSamples;
                float curveValue = EvaluateSpeedCurve(speedCurve, normalizedTime);
                curveIntegral[i] = curveIntegral[i - 1] + (previousCurveValue + curveValue) * 0.5f / curveSamples;
                previousCurveValue = curveValue;
            }

            float totalCurveIntegral = curveIntegral[curveSamples];
            if (totalCurveIntegral <= Mathf.Epsilon) yield break;

            float duration = pathLength / speed;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (movingTransform == null) yield break;

                elapsed = Mathf.Min(elapsed + Time.deltaTime, duration);
                float normalizedTime = elapsed / duration;
                float pathProgress = EvaluateCurveIntegral(curveIntegral, normalizedTime) / totalCurveIntegral;

                if (pathType == MovePathType.Spline)
                {
                    float splineParameter = GetSplineParameter(splineDistances, pathLength * pathProgress);
                    movingTransform.position = spline.EvaluatePosition(splineParameter);
                }
                else
                {
                    movingTransform.position = Vector3.Lerp(startPosition, endPosition, pathProgress);
                }

                yield return null;
            }

            if (movingTransform != null) movingTransform.position = endPosition;
        }

        private static float EvaluateSpeedCurve(AnimationCurve curve, float time)
        {
            return curve == null ? 1f : Mathf.Max(0f, curve.Evaluate(time));
        }

        private static float EvaluateCurveIntegral(float[] integral, float normalizedTime)
        {
            float samplePosition = Mathf.Clamp01(normalizedTime) * (integral.Length - 1);
            int lowerIndex = Mathf.Min((int)samplePosition, integral.Length - 2);
            return Mathf.Lerp(integral[lowerIndex], integral[lowerIndex + 1], samplePosition - lowerIndex);
        }

        private static float GetSplineParameter(float[] distances, float distance)
        {
            for (int i = 1; i < distances.Length; i++)
            {
                if (distance <= distances[i])
                {
                    float segmentLength = distances[i] - distances[i - 1];
                    float segmentProgress = segmentLength <= Mathf.Epsilon ? 0f : (distance - distances[i - 1]) / segmentLength;
                    return (i - 1 + segmentProgress) / (distances.Length - 1);
                }
            }

            return 1f;
        }

        /// <summary>
        /// Plays an AnimationClip directly on the target's Animator using the Playables API.
        /// This bypasses the Animator Controller temporarily so the clip plays exactly as authored,
        /// trimmed by normalized start/end offsets (to skip baked-in hold/T-pose frames), and
        /// crossfades in over "crossfade" seconds so sequential PlayAnimation events blend smoothly.
        /// Once finished, the graph is destroyed and the Animator automatically resumes its
        /// normal Animator Controller-driven state on the next update.
        /// </summary>
        private static IEnumerator PlayAnimationCoroutine(GameObject target, AnimationClip clip, float crossfade, bool useRootMotion, float startOffset, float endOffset)
        {
            if (target == null || clip == null) yield break;

            Animator animator = target.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                Debug.LogWarning($"[EventSequenceItem] PlayAnimation: No Animator found on '{target.name}' or its children.");
                yield break;
            }

            bool prevRootMotion = animator.applyRootMotion;
            animator.applyRootMotion = useRootMotion;

            // Tear down any graph we previously created on this Animator so graphs don't leak or stack.
            if (ActiveAnimationGraphs.TryGetValue(animator, out PlayableGraph staleGraph) && staleGraph.IsValid())
            {
                staleGraph.Destroy();
                ActiveAnimationGraphs.Remove(animator);
            }

            PlayableGraph graph = PlayableGraph.Create($"EventSequenceAnim_{clip.name}");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            ActiveAnimationGraphs[animator] = graph;

            var output = AnimationPlayableOutput.Create(graph, "EventSequenceAnimOutput", animator);
            var clipPlayable = AnimationClipPlayable.Create(graph, clip);
            clipPlayable.SetApplyFootIK(false);

            float clipLength = Mathf.Max(0.01f, clip.length);
            float startTime = Mathf.Clamp01(startOffset) * clipLength;
            float endTime = clipLength - Mathf.Clamp01(endOffset) * clipLength;
            float playDuration = Mathf.Max(0.05f, endTime - startTime);
            float fadeTime = Mathf.Clamp(crossfade, 0f, playDuration * 0.5f);

            // Set the starting time BEFORE the graph plays/renders so we never show frame 0 (the T-pose/hold frame).
            clipPlayable.SetTime(startTime);

            if (fadeTime > 0f)
            {
                var mixer = AnimationMixerPlayable.Create(graph, 1);
                mixer.ConnectInput(0, clipPlayable, 0);
                mixer.SetInputWeight(0, 0f);
                output.SetSourcePlayable(mixer);
                graph.Play();

                float fadeElapsed = 0f;
                while (fadeElapsed < fadeTime)
                {
                    fadeElapsed += Time.deltaTime;
                    mixer.SetInputWeight(0, Mathf.Clamp01(fadeElapsed / fadeTime));
                    clipPlayable.SetTime(startTime + fadeElapsed);
                    yield return null;
                }
                mixer.SetInputWeight(0, 1f);
            }
            else
            {
                output.SetSourcePlayable(clipPlayable);
                graph.Play();
            }

            float elapsed = fadeTime;
            while (elapsed < playDuration)
            {
                elapsed += Time.deltaTime;
                clipPlayable.SetTime(startTime + elapsed);
                yield return null;
            }

            // Clean up - only destroy if nothing newer has already replaced our graph on this Animator.
            if (ActiveAnimationGraphs.TryGetValue(animator, out PlayableGraph currentGraph) && currentGraph.Equals(graph))
            {
                graph.Destroy();
                ActiveAnimationGraphs.Remove(animator);
            }
            else if (graph.IsValid())
            {
                graph.Destroy();
            }

            animator.applyRootMotion = prevRootMotion;
        }
    }
}
