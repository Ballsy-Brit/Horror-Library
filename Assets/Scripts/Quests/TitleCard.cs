#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.Audio;

using System;
using System.Collections.Generic;
using FMODUnity;
using UnityEngine;

namespace MyGame.Quests
{
    public enum TitleAnchor
    {
        Center, UpperThird, LowerThird, TopCenter, BottomCenter,
        TopLeft, TopRight, BottomLeft, BottomRight, MiddleLeft, MiddleRight
    }

    public enum TitleTransition { None, Fade, SlideUp, SlideDown, SlideLeft, SlideRight, ScaleUp, ScaleDown, Typewriter }

    public enum TitleEase { Linear, EaseOut, EaseIn, EaseInOut }

    /// <summary>Which part of the tracker a docking layer flies into.</summary>
    public enum DockTarget { Title, Description }

    public enum TitleLayout
    {
        [Tooltip("Layers sit in a vertical column (like 'CHAPTER 1' above 'LOBBY'). Use Offset to nudge each one.")]
        Stacked,
        [Tooltip("Every layer is placed at the anchor + its own Offset. Layers can overlap.")]
        Free
    }

    /// <summary>One line of text inside a TitleCard, with its own look, timing, transition and movement.</summary>
    [Serializable]
    public class TitleLayer
    {
        [Header("Text")]
        [TextArea(1, 3)] public string text = "Title";
        [Min(1f)] public float fontSize = 48f;
        public Color color = Color.white;
        public FontStyle fontStyle = FontStyle.Normal;
        [Tooltip("Pixels between letters.")] public float letterSpacing = 4f;
        public bool uppercase = false;
        [Tooltip("Optional. Leave empty to use the panel's default font.")] public Font font;

        [Header("Timing (seconds from the start of the card)")]
        [Min(0f)] public float startDelay = 0f;
        [Min(0f)] public float fadeInDuration = 0.8f;
        [Tooltip("How long it stays fully visible. 0 = until the card ends.")]
        [Min(0f)] public float holdDuration = 0f;
        [Min(0f)] public float fadeOutDuration = 0.8f;

        [Header("Transition")]
        public TitleTransition enterTransition = TitleTransition.Fade;
        public TitleTransition exitTransition = TitleTransition.Fade;
        [Tooltip("Pixels travelled by Slide transitions.")] public float slideDistance = 30f;
        [Range(0.1f, 2f)] public float scaleFrom = 0.9f;
        public TitleEase ease = TitleEase.EaseOut;

        [Header("Placement")]
        [Tooltip("Pixels from where the layout puts it. +X right, +Y down.")]
        public Vector2 offset;

        [Header("Move After Appearing (optional)")]
        [Tooltip("e.g. 'CHAPTER 1' drifts up while 'LOBBY' appears below it.")]
        public bool shift = false;
        public Vector2 shiftBy = new Vector2(0f, -30f);
        [Min(0f)] public float shiftDelay = 1f;
        [Min(0f)] public float shiftDuration = 0.8f;
        [Tooltip("Optional: scale it to this value while shifting (1 = unchanged).")]
        [Range(0.2f, 2f)] public float shiftScale = 1f;

        [Header("Quest Docking")]
        [Tooltip("Quest cards only: instead of fading out, this layer shrinks and flies into the quest tracker. The tracker stays hidden until every docking layer has landed.")]
        public bool dockToTracker = false;
        [Tooltip("Only used when Dock To Tracker is on. Title = the quest title line in the tracker, Description = its description line (or the tracker panel if the tracker doesn't show descriptions).")]
        public DockTarget dockTarget = DockTarget.Title;

        [Header("Audio (optional)")]
        public EventReference audioOnShow;
    }

    /// <summary>
    /// A reusable on-screen title: 'CHAPTER 1 / LOBBY', 'NEW QUEST', 'AREA NAME'...
    /// Any number of text layers, each with its own style, timing, transition and movement, plus music/sfx.
    /// Text can contain tokens: {quest.title} {quest.description} {quest.instructions} {objective}.
    /// </summary>
    [CreateAssetMenu(fileName = "TitleCard_New", menuName = "Practice3D/Quests/Title Card", order = 0)]
    public class TitleCard : ScriptableObject
    {
        [Header("Layers")]
        public List<TitleLayer> layers = new List<TitleLayer> { new TitleLayer() };

        [Header("Layout")]
        public TitleLayout layout = TitleLayout.Stacked;
        [Tooltip("Gap between stacked layers (pixels).")] public float stackSpacing = 8f;
        public TitleAnchor anchor = TitleAnchor.Center;
        [Tooltip("Pixels from the anchor. +X right, +Y down.")] public Vector2 screenOffset;
        [Tooltip("Edge margin used by corner/side anchors (pixels).")] public float edgeMargin = 48f;

        [Header("Duration")]
        [Tooltip("Total time before layers that have no Hold start fading out. 0 = automatic (based on the layers).")]
        [Min(0f)] public float totalDuration = 0f;

        [Header("Background")]
        [Range(0f, 1f)] public float dimAmount = 0f;
        public Color dimColor = Color.black;
        [Min(0f)] public float dimFadeDuration = 0.5f;

        [Header("Audio / Music (optional)")]
        public EventReference startAudio;
        public EventReference endAudio;
        [Tooltip("Optional BGM change using your BGMContainerSO / SoundManager.")]
        public BGMContainerSO bgmContainer;
        public string bgmTrackId = "Main";
        [Min(0f)] public float bgmTimelineOffset = 0f;

        [Header("Queue")]
        [Tooltip("Higher priority cards replace lower ones when the Queue Mode is 'Replace'. Ignored otherwise.")]
        public int priority = 0;

        /// <summary>Time (from card start) at which layers with Hold = 0 begin leaving.</summary>
        public float ReleaseTime
        {
            get
            {
                if (totalDuration > 0f) return totalDuration;
                float t = 0f;
                bool any = false;
                foreach (var l in layers)
                {
                    if (l == null) continue;
                    float end = l.startDelay + l.fadeInDuration + Mathf.Max(0f, l.holdDuration);
                    if (l.holdDuration > 0f) { t = Mathf.Max(t, end); any = true; }
                    else t = Mathf.Max(t, l.startDelay + l.fadeInDuration + 2.5f);
                }
                return any || t > 0f ? t : 3f;
            }
        }
    }
}
#endif
