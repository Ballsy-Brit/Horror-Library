using System;
using System.Collections.Generic;
using UnityEngine;
using MyGame.Audio;

namespace MyGame.AI.Graph
{
    public abstract class BehaviorNode : ScriptableObject
    {
        [HideInInspector] public string guid;
        [HideInInspector] public Vector2 position;

        public string nodeTitle;
        [TextArea(2, 5)] public string description;

        [HideInInspector] public List<string> childrenGuids = new List<string>();

        [Header("Utility Settings")]
        public float baseWeight = 50f;

        [Header("State Audio (Optional)")]
        [Tooltip("FMOD Event Reference specific to this state. One is picked randomly and looped.")]
        public List<FMODUnity.EventReference> stateSpecificFMODEvents = new List<FMODUnity.EventReference>();

        [Tooltip("Pitch applied when playing this state's audio clip.")]
        [Range(0.1f, 3f)] public float nodeAudioPitch = 1f;

        [Tooltip("Volume scale for this state's audio clips. 0 = silent, 100 = maximum. " +
                 "Also scales the AudioSource maxDistance so louder states carry further in 3D space.")]
        [Range(0f, 100f)] public float nodeAudioVolume = 50f;

        [Header("State BGM (Optional)")]
        [Tooltip("Track ID of the BGM to play when this state is active. Leave empty to not change BGM.")]
        public string stateSpecificBGMTrackId = "";
        [Tooltip("Container to use for state-specific BGM. If empty, uses the default SoundManager container.")]
        public BGMContainerSO stateSpecificBGMContainer;

        public abstract Type StateToExecute { get; }
        public abstract float CalculateUtility(EnemyBlackboard blackboard, EnemyController controller);

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(guid))
                guid = Guid.NewGuid().ToString();
        }
    }
}