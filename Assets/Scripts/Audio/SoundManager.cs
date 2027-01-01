using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;
using FMODUnity;
using FMOD.Studio;
using MyGame.UI;

namespace MyGame.Audio
{
    /// <summary>
    /// A SoundManager to handle multiple background music (BGM) layers using a ScriptableObject container.
    /// Allows full control over PlayOnAwake, Volume, Pitch, looping, and exposed FMOD event parameters.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [Header("Configuration")]
        [Tooltip("The ScriptableObject containing all BGM track definitions.")]
        public BGMContainerSO bgmContainer;

        [Header("Lifetime")]
        [Tooltip("OFF (recommended): this SoundManager belongs to the scene it is placed in. Its music stops when that scene unloads, and the next scene brings its own SoundManager with its own BGM container (e.g. a menu track in MainMenu, level music in the level). ON: the old behaviour - survives scene loads and keeps playing (the first one wins, later duplicates are destroyed).")]
        public bool persistAcrossScenes = false;

        [Header("Spatial Attachment")]
        [Tooltip("Transform used to position ambient/BGM event instances in 3D space (e.g. the player or listener). Required even for 'non-spatialized' ambience events if any instrument inside them (like a Scatter Instrument) has 3D panning enabled - otherwise FMOD has no position to place those scattered sounds at and will silently skip them, logging 'set3DAttributes() has not been called'. If left empty, defaults to Camera.main's transform at runtime, falling back to world origin if no camera is found.")]
        public Transform listenerAttachTarget;

        public class BGMLayer
        {
            public string trackId;
            public EventInstance eventInstance;
            public Coroutine fadeCoroutine;
            public float currentVolume = 1f;

            // FMOD MIGRATION: script-side loop enforcement (see BGMLoopCallback below).
            public bool loop = true;
            public bool isStopping = false;
            public GCHandle gcHandle;
        }

        private Dictionary<string, BGMLayer> trackLayers = new Dictionary<string, BGMLayer>();
        private bool _isPaused = false;
        private static readonly HashSet<string> missingBusWarnings = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterAudioSettingsListener()
        {
            UISettings.SettingApplied -= ApplyAudioSetting;
            UISettings.SettingApplied += ApplyAudioSetting;
        }

        private static void ApplyAudioSetting(string key, float volume)
        {
            string busPath;
            switch (key)
            {
                case "master_volume": busPath = "bus:/"; break;
                case "music_volume": busPath = "bus:/Music"; break;
                case "sfx_volume": busPath = "bus:/SFX"; break;
                default: return;
            }

            if (!RuntimeManager.IsInitialized)
            {
                Debug.LogWarning("[SoundManager] FMOD is not initialized; audio setting was not applied.");
                return;
            }

            if (RuntimeManager.StudioSystem.getBus(busPath, out Bus bus) != FMOD.RESULT.OK)
            {
                if (missingBusWarnings.Add(busPath))
                    Debug.LogWarning($"[SoundManager] FMOD bus '{busPath}' was not found. Check the bus name and capitalization in FMOD Studio.");
                return;
            }

            FMOD.RESULT result = bus.setVolume(Mathf.Clamp01(volume));
            if (result != FMOD.RESULT.OK)
                Debug.LogWarning($"[SoundManager] Failed to set FMOD bus volume for '{busPath}': {result}.");
        }

        /// <summary>
        /// Stops all currently playing BGM tracks and clears looping coroutines.
        /// </summary>
        public void StopAllBGM(float fadeDuration = 0f)
        {
            foreach (var kv in trackLayers)
            {
                if (fadeDuration > 0f)
                    StopBGM(kv.Key, fadeDuration);
                else
                    StopBGM(kv.Key, 0f);
            }
        }

        /// <summary>
        /// Pauses or resumes all managed BGM instances without affecting non-managed UI audio.
        /// </summary>
        public void SetPaused(bool paused)
        {
            _isPaused = paused;

            foreach (var layer in trackLayers.Values)
            {
                if (layer == null || !layer.eventInstance.isValid())
                {
                    continue;
                }

                layer.eventInstance.setPaused(paused);
            }
        }

        private void Awake()
        {
            if (persistAcrossScenes)
            {
                // Old behaviour: one persistent manager, later duplicates remove themselves.
                if (Instance != null && Instance != this)
                {
                    Destroy(this.gameObject);
                    return;
                }
                DontDestroyOnLoad(this.gameObject);
            }

            // Scene-scoped (default): the SoundManager of the scene that just loaded takes over.
            // The previous scene's one (if it is still alive for a frame) cleans itself up in OnDestroy.
            Instance = this;

            InitializeTracks();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            foreach (var kv in trackLayers)
            {
                var layer = kv.Value;

                // Make sure the loop callback can never restart this track again.
                layer.isStopping = true;
                layer.loop = false;

                if (layer.eventInstance.isValid())
                {
                    // Detach the native callback + userdata BEFORE the GCHandle below is freed. Otherwise FMOD's
                    // STOPPED callback fires after the handle is gone and throws inside native code.
                    layer.eventInstance.setCallback(null, EVENT_CALLBACK_TYPE.ALL);
                    layer.eventInstance.setUserData(IntPtr.Zero);

                    // ALLOWFADEOUT lets the event's own fade-out (AHDSR) play, so music does not cut off abruptly
                    // when the scene unloads. release() frees the instance once it has finished stopping.
                    layer.eventInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    layer.eventInstance.release();
                }

                // Free the GCHandle we allocated for the FMOD callback userdata to avoid leaking it.
                if (layer.gcHandle.IsAllocated)
                    layer.gcHandle.Free();
            }

            trackLayers.Clear();
        }

        private void InitializeTracks()
        {
            if (bgmContainer == null)
            {
                Debug.LogWarning("[SoundManager] BGM Container is not assigned! No tracks will be loaded.");
                return;
            }

            Debug.Log($"[SoundManager] Initializing {bgmContainer.tracks.Count} tracks from BGM Container.");

            foreach (var def in bgmContainer.tracks)
            {
                if (string.IsNullOrEmpty(def.trackId)) continue;
                if (trackLayers.ContainsKey(def.trackId)) continue;

                // Skip tracks with no assigned EventReference to avoid EventNotFound exceptions at runtime.
                if (def.eventReference.IsNull)
                {
                    Debug.LogWarning($"[SoundManager] Skipping track '{def.trackId}': EventReference is empty.");
                    continue;
                }

                // FMOD MIGRATION: Created EventInstance instead of AudioSource
                EventInstance instance = RuntimeManager.CreateInstance(def.eventReference);
                instance.setVolume(def.volume);
                instance.setPitch(def.pitch);

                var layer = new BGMLayer
                {
                    trackId = def.trackId,
                    eventInstance = instance,
                    currentVolume = def.volume,
                    loop = def.loop
                };

                EnsureSpatialAttributes(instance);
                ApplyParametersToInstance(layer, def);
                AttachLoopCallback(layer);

                trackLayers.Add(def.trackId, layer);

                if (def.playOnAwake)
                {
                    Debug.Log($"[SoundManager] Playing track '{def.trackId}' on Awake.");
                    layer.eventInstance.start();
                    if (_isPaused)
                    {
                        layer.eventInstance.setPaused(true);
                    }
                }
            }
        }

        /// <summary>
        /// Dynamically injects tracks from a generic container into the SoundManager so they can be modified/played.
        /// Returns the trackId of the requested id in that container.
        /// </summary>
        public string InjectAndGetTrackId(BGMContainerSO container, string trackId)
        {
            if (container == null || string.IsNullOrEmpty(trackId)) return null;

            BGMTrackDef def = container.tracks.Find(t => t.trackId == trackId);
            if (def == null || string.IsNullOrEmpty(def.trackId)) return null;

            if (!trackLayers.ContainsKey(def.trackId))
            {
                if (def.eventReference.IsNull)
                {
                    Debug.LogWarning($"[SoundManager] Cannot inject track '{def.trackId}': EventReference is empty.");
                    return null;
                }

                // FMOD MIGRATION: Created EventInstance dynamically
                EventInstance instance = RuntimeManager.CreateInstance(def.eventReference);
                instance.setVolume(def.volume);
                instance.setPitch(def.pitch);

                var layer = new BGMLayer
                {
                    trackId = def.trackId,
                    eventInstance = instance,
                    currentVolume = def.volume,
                    loop = def.loop
                };

                EnsureSpatialAttributes(instance);
                ApplyParametersToInstance(layer, def);
                AttachLoopCallback(layer);

                trackLayers.Add(def.trackId, layer);

                if (_isPaused)
                {
                    instance.setPaused(true);
                }

                // Add dynamically injected track to base container fallback lookup if needed
                if (bgmContainer != null && !bgmContainer.tracks.Exists(t => t.trackId == def.trackId))
                {
                    bgmContainer.tracks.Add(def);
                }
            }

            return def.trackId;
        }

        /// <summary>
        /// Plays or restarts a BGM track. Optionally seeks to a point in the event's timeline first.
        /// </summary>
        public void PlayBGM(string trackId, float timelineOffsetSeconds = 0f)
        {
            if (!trackLayers.TryGetValue(trackId, out var layer)) return;

            if (layer.fadeCoroutine != null)
            {
                StopCoroutine(layer.fadeCoroutine);
                layer.fadeCoroutine = null;
            }

            // Re-arm looping in case this track was previously stopped intentionally.
            layer.isStopping = false;

            if (!layer.eventInstance.isValid()) return;

            if (timelineOffsetSeconds > 0f)
            {
                layer.eventInstance.setTimelinePosition((int)(timelineOffsetSeconds * 1000f));
            }

            // FMOD MIGRATION: Start EventInstance if valid
            layer.eventInstance.start();
            if (_isPaused)
            {
                layer.eventInstance.setPaused(true);
            }
        }

        /// <summary>
        /// Stops a BGM track.
        /// </summary>
        public void StopBGM(string trackId, float fadeDuration = 0f)
        {
            StopBGMAndGetCompletion(trackId, fadeDuration);
        }

        public Coroutine StopBGMAndGetCompletion(string trackId, float fadeDuration = 0f)
        {
            if (!trackLayers.TryGetValue(trackId, out var layer)) return null;

            if (layer.fadeCoroutine != null)
            {
                StopCoroutine(layer.fadeCoroutine);
                layer.fadeCoroutine = null;
            }

            // Mark this as an intentional stop so the loop callback doesn't restart it.
            layer.isStopping = true;

            if (fadeDuration > 0f)
            {
                layer.fadeCoroutine = StartCoroutine(FadeVolume(layer, 0f, fadeDuration, true));
                return layer.fadeCoroutine;
            }
            else
            {
                // FMOD MIGRATION: Stop EventInstance if valid
                if (layer.eventInstance.isValid())
                    layer.eventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            }

            return null;
        }

        /// <summary>
        /// Applies a set of FMOD event parameter overrides to a currently loaded track - e.g. a zone
        /// trigger entering a basement setting ThunderIntensity lower and IndoorAmount higher. If
        /// fadeDuration is 0, values are set instantly; otherwise each parameter smoothly transitions
        /// from its current value to the target over that duration.
        /// </summary>
        public void ModifyBGMParameters(string trackId, List<BGMParameterOverride> overrides, float fadeDuration = 0f)
        {
            ModifyBGMParametersAndGetCompletion(trackId, overrides, fadeDuration);
        }

        public Coroutine ModifyBGMParametersAndGetCompletion(string trackId, List<BGMParameterOverride> overrides, float fadeDuration = 0f)
        {
            if (overrides == null) return null;
            if (!trackLayers.TryGetValue(trackId, out var layer)) return null;
            if (!layer.eventInstance.isValid()) return null;

            List<Coroutine> fadeCoroutines = fadeDuration > 0f ? new List<Coroutine>() : null;

            foreach (var over in overrides)
            {
                if (string.IsNullOrEmpty(over.parameterName)) continue;

                if (fadeDuration > 0f)
                {
                    fadeCoroutines.Add(StartCoroutine(FadeParameter(layer, over.parameterName, over.value, fadeDuration)));
                }
                else
                {
                    SetBGMParameter(trackId, over.parameterName, over.value);
                }
            }

            return fadeCoroutines != null && fadeCoroutines.Count > 0
                ? StartCoroutine(WaitForFades(fadeCoroutines))
                : null;
        }

        private IEnumerator WaitForFades(List<Coroutine> fades)
        {
            foreach (Coroutine fade in fades)
                yield return fade;
        }

        private IEnumerator FadeParameter(BGMLayer layer, string parameterName, float targetValue, float duration)
        {
            if (!layer.eventInstance.isValid()) yield break;

            layer.eventInstance.getParameterByName(parameterName, out float startValue);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float value = Mathf.Lerp(startValue, targetValue, elapsed / duration);
                layer.eventInstance.setParameterByName(parameterName, value);
                yield return null;
            }

            layer.eventInstance.setParameterByName(parameterName, targetValue);

            // Keep the container definition in sync so the Inspector reflects the current value.
            BGMTrackDef def = GetTrackDef(layer.trackId);
            BGMParameterDef paramDef = def?.parameters.Find(p => p.parameterName == parameterName);
            if (paramDef != null) paramDef.value = targetValue;
        }

        /// <summary>
        /// Sets an FMOD event parameter (e.g. "IndoorAmount", "ThunderIntensity") on a currently loaded track,
        /// and keeps the value in the BGMContainerSO's BGMParameterDef in sync so the Inspector reflects it.
        /// </summary>
        public void SetBGMParameter(string trackId, string parameterName, float value)
        {
            if (!trackLayers.TryGetValue(trackId, out var layer)) return;

            if (layer.eventInstance.isValid())
            {
                FMOD.RESULT result = layer.eventInstance.setParameterByName(parameterName, value);
                if (result != FMOD.RESULT.OK)
                {
                    Debug.LogWarning($"[SoundManager] Failed to set parameter '{parameterName}' on track '{trackId}': {result}");
                    return;
                }
            }

            BGMTrackDef def = GetTrackDef(trackId);
            BGMParameterDef paramDef = def?.parameters.Find(p => p.parameterName == parameterName);
            if (paramDef != null)
            {
                paramDef.value = value;
            }
        }

        /// <summary>
        /// Applies every BGMParameterDef entry on the track's definition to its EventInstance.
        /// Called when a track's instance is created so the FMOD event starts with the values
        /// configured in the BGMContainerSO.
        /// </summary>
        private void ApplyParametersToInstance(BGMLayer layer, BGMTrackDef def)
        {
            if (def.parameters == null) return;

            foreach (var param in def.parameters)
            {
                if (string.IsNullOrEmpty(param.parameterName)) continue;

                FMOD.RESULT result = layer.eventInstance.setParameterByName(param.parameterName, param.value);
                if (result != FMOD.RESULT.OK)
                {
                    Debug.LogWarning($"[SoundManager] Failed to apply parameter '{param.parameterName}' on track '{def.trackId}': {result}");
                }
            }
        }

        /// <summary>
        /// Ensures the EventInstance has valid 3D attributes before it starts playing. This is
        /// required even for events that sound "non-spatialized" overall, if any instrument inside
        /// them (e.g. a Scatter Instrument) has 3D panning enabled - without a position, FMOD has
        /// nowhere to place those spawned sounds and will silently skip them while logging
        /// "set3DAttributes() has not been called". Attaches to listenerAttachTarget (or Camera.main,
        /// or world origin as a last resort) so the instance's position updates automatically every frame.
        /// </summary>
        private void EnsureSpatialAttributes(EventInstance instance)
        {
            Transform attachTarget = listenerAttachTarget;
            if (attachTarget == null && Camera.main != null)
            {
                attachTarget = Camera.main.transform;
            }

            if (attachTarget != null)
            {
                RuntimeManager.AttachInstanceToGameObject(instance, attachTarget);
            }
            else
            {
                // Last resort: no listener/camera found yet, just give it a static valid position
                // so it doesn't warn/skip 3D content. AttachInstanceToGameObject above is preferred
                // since it keeps the position updated every frame.
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(Vector3.zero));
            }
        }

        private BGMTrackDef GetTrackDef(string trackId)
        {
            if (bgmContainer == null) return null;
            return bgmContainer.tracks.Find(t => t.trackId == trackId);
        }

        private IEnumerator FadeVolume(BGMLayer layer, float targetVolume, float duration, bool stopOnComplete)
        {
            float startVol = layer.currentVolume;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                layer.currentVolume = Mathf.Lerp(startVol, targetVolume, t);
                layer.eventInstance.setVolume(layer.currentVolume);
                yield return null;
            }

            layer.currentVolume = targetVolume;
            layer.eventInstance.setVolume(targetVolume);

            if (stopOnComplete)
            {
                layer.eventInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            }

            layer.fadeCoroutine = null;
        }

        // ---------------------------------------------------------------------
        // FMOD MIGRATION: Script-side loop enforcement.
        //
        // FMOD event instances don't expose a generic "loop" flag from the API the way
        // AudioSource.loop did - looping is normally authored via a loop region/transition
        // markers on the event's timeline in FMOD Studio. If that isn't behaving as expected
        // (e.g. the event is flagged "Oneshot" in its Deployment settings, or the loop region
        // isn't set up), this callback provides a reliable fallback: whenever an instance with
        // loop == true stops on its own (not via an intentional StopBGM call), it restarts.
        // ---------------------------------------------------------------------

        private void AttachLoopCallback(BGMLayer layer)
        {
            if (!layer.eventInstance.isValid()) return;

            layer.gcHandle = GCHandle.Alloc(layer, GCHandleType.Normal);
            layer.eventInstance.setUserData(GCHandle.ToIntPtr(layer.gcHandle));
            layer.eventInstance.setCallback(BGMLoopCallback, EVENT_CALLBACK_TYPE.STOPPED);
        }

        [MonoPInvokeCallback(typeof(EVENT_CALLBACK))]
        private static FMOD.RESULT BGMLoopCallback(EVENT_CALLBACK_TYPE type, IntPtr instancePtr, IntPtr parameterPtr)
        {
            if (type != EVENT_CALLBACK_TYPE.STOPPED) return FMOD.RESULT.OK;

            EventInstance instance = new EventInstance(instancePtr);

            FMOD.RESULT userDataResult = instance.getUserData(out IntPtr userDataPtr);
            if (userDataResult != FMOD.RESULT.OK || userDataPtr == IntPtr.Zero) return FMOD.RESULT.OK;

            GCHandle handle = GCHandle.FromIntPtr(userDataPtr);
            if (handle.Target is BGMLayer layer && layer.loop && !layer.isStopping)
            {
                instance.start();
            }

            return FMOD.RESULT.OK;
        }
    }
}
