using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using FMODUnity;

namespace MyGame.Audio
{
    /// <summary>
    /// A single exposed FMOD parameter for a track, auto-populated from the FMOD event's
    /// actual parameter list via the "Refresh Parameters From FMOD Event" button in the
    /// BGMContainerSO inspector. Edit "value" here to change what gets applied when the
    /// track's EventInstance is created.
    /// </summary>
    [System.Serializable]
    public class BGMParameterOverride
    {
        [Tooltip("Name of the FMOD event parameter to set (e.g. 'ThunderIntensity', 'IndoorAmount').")]
        public string parameterName;
        public float value;
    }

    [System.Serializable]
    public class BGMParameterDef
    {
        public string parameterName;
        public float value;

        [Tooltip("Reference only - captured from FMOD when parameters were last refreshed.")]
        public float minValue;
        [Tooltip("Reference only - captured from FMOD when parameters were last refreshed.")]
        public float maxValue;
    }

    [System.Serializable]
    public class BGMTrackDef
    {
        [Tooltip("Unique ID for this track (e.g. 'Main', 'Battle')")]
        public string trackId;
        public EventReference eventReference;

        [Header("Playback Settings")]
        public bool playOnAwake;

        [Tooltip("If true, SoundManager will automatically restart this track whenever its EventInstance stops on its own (i.e. it wasn't stopped intentionally via StopBGM). Use this if the loop isn't behaving as expected from FMOD Studio authoring alone.")]
        public bool loop = true;

        [Tooltip("Time in seconds to crossfade the track into itself when looping for a seamless transition. Currently informational - actual crossfade-on-loop behavior should be authored via a loop region/transition markers in the FMOD event timeline.")]
        [Range(0f, 5f)] public float loopCrossfade = 1f;

        [Header("Mixer Settings")]
        [Tooltip("Legacy field from the AudioSource-based system. Not used by the FMOD-based SoundManager - routing/mixing is handled in FMOD Studio instead.")]
        public AudioMixerGroup outputMixerGroup;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.1f, 3f)] public float pitch = 1f;
        [Tooltip("Legacy field from the AudioSource-based system. Not currently applied to the FMOD EventInstance.")]
        [Range(0, 256)] public int priority = 128;

        [Header("FMOD Event Parameters")]
        [Tooltip("Exposed parameters for the assigned FMOD event (e.g. IndoorAmount, ThunderIntensity). Use the 'Refresh Parameters From FMOD Event' button in the container inspector to populate this from the actual event.")]
        public List<BGMParameterDef> parameters = new List<BGMParameterDef>();
    }

    [CreateAssetMenu(fileName = "NewBGMContainer", menuName = "Audio/BGM Container")]
    public class BGMContainerSO : ScriptableObject
    {
        public List<BGMTrackDef> tracks = new List<BGMTrackDef>();
    }
}
