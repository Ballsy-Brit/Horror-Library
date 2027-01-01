using UnityEngine;
using FMODUnity;

namespace MyGame.NPC
{
    /// <summary>One short sentence an NPC says when the player passes by: text plus an optional FMOD voice event.</summary>
    [System.Serializable]
    public struct BarkLine
    {
        [SerializeField, TextArea(1, 3)] private string text;
        [Tooltip("Optional FMOD voice event, played 3D from the NPC.")]
        [SerializeField] private EventReference voiceEvent;
        [Tooltip("Seconds the text stays up. 0 = automatic from text length (and never shorter than the voice).")]
        [SerializeField, Min(0f)] private float displayDuration;

        public BarkLine(string text, EventReference voiceEvent = default, float displayDuration = 0f)
        {
            this.text = text;
            this.voiceEvent = voiceEvent;
            this.displayDuration = displayDuration;
        }

        public string Text => text;
        public EventReference VoiceEvent => voiceEvent;
        public float DisplayDuration => displayDuration;
    }
}
