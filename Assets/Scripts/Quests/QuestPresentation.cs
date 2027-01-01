#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.Audio;
using MyGame.NPC;

using System;
using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using MyGame.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.Quests
{
    /// <summary>
    /// Everything the player SEES for quests: big title cards, the tracker on the side of the screen and the journal list.
    /// Created automatically by the QuestManager. All options live in QuestPresentationSettings.
    /// The UI is built in code on its own UIDocument, so no prefab / UIConfig entry is needed.
    /// </summary>
    public class QuestPresentation : MonoBehaviour
    {
        sealed class Request
        {
            public TitleCard card;
            public QuestDefinition quest;
            public QuestObjectiveDefinition objective;
            public bool hold;          // tracker/markers for this quest wait until the card is done
            public bool holding;       // hold currently registered
            public bool dock;          // card has docking layers
            public int stage;          // 0 none, 1 busy, 2 ready, 3 failed
            public int dockExpected, dockLanded;
            public bool dockReleased;
        }

        const int StageNone = 0, StageBusy = 1, StageReady = 2, StageFailed = 3;

        sealed class Flag { public bool ok; }

        public static QuestPresentation Instance { get; private set; }

        QuestManager manager;
        QuestPresentationSettings settings;
        UIDocument doc;
        VisualElement titleLayer;
        QuestTrackerView tracker;
        QuestJournalView journal;
        bool built;

        readonly HashSet<string> held = new HashSet<string>();
        readonly Queue<Request> queue = new Queue<Request>();
        Request current;
        readonly List<Coroutine> running = new List<Coroutine>();
        VisualElement currentContainer;
        int pendingLayers;
        float nextCardAllowedAt;

        public bool IsPlayingCard => current != null;

        /// <summary>True while a quest's start card is queued/playing: its tracker block and map markers must not show yet.</summary>
        public bool IsQuestHeld(string questId) => !string.IsNullOrEmpty(questId) && held.Contains(questId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        internal static QuestPresentation Create(QuestManager owner, QuestPresentationSettings config)
        {
            var go = new GameObject("QuestPresentation");
            go.SetActive(false);
            go.transform.SetParent(owner.transform, false);
            var p = go.AddComponent<QuestPresentation>();
            p.manager = owner;
            p.settings = config != null ? config : ScriptableObject.CreateInstance<QuestPresentationSettings>();
            go.SetActive(true);
            return p;
        }

        // ------------------------------------------------------------------ lifecycle

        void OnEnable()
        {
            Instance = this;
            if (manager == null) return;
            manager.Changed += OnChanged;
            manager.StatusChanged += OnStatusChanged;
            manager.ObjectiveProgressed += OnObjectiveProgressed;
            UIManager.ScreenOpened += OnScreenOpened;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (manager != null)
            {
                manager.Changed -= OnChanged;
                manager.StatusChanged -= OnStatusChanged;
                manager.ObjectiveProgressed -= OnObjectiveProgressed;
            }
            UIManager.ScreenOpened -= OnScreenOpened;
            tracker?.Dispose();
        }

        void Awake()
        {
            // Create the UIDocument while the object is still inactive-safe: PanelSettings first, then enable.
            var panel = settings != null && settings.panelSettings != null
                ? settings.panelSettings
                : (UIManager.Config != null ? UIManager.Config.panelSettings : null);
            if (panel == null)
            {
                Debug.LogWarning("[Quests] No PanelSettings found (Presentation Settings or UIConfig). The quest UI will not be shown.");
                enabled = false;
                return;
            }

            var uiGo = new GameObject("QuestUIDocument");
            uiGo.SetActive(false);
            uiGo.transform.SetParent(transform, false);
            doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.sortingOrder = settings.sortingOrder;
            uiGo.SetActive(true);
        }

        void Update()
        {
            if (!built) { TryBuild(); return; }
            tracker.Tick(Time.unscaledDeltaTime);
            ProcessQueue();
        }

        void TryBuild()
        {
            if (doc == null || doc.rootVisualElement == null) return;
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;

            var trackerLayer = NewLayer("QuestTrackerLayer");
            titleLayer = NewLayer("QuestTitleLayer");   // added last = drawn on top
            root.Add(trackerLayer);
            root.Add(titleLayer);

            tracker = new QuestTrackerView(manager, settings, trackerLayer, this);
            foreach (string id in held) tracker.Hold(id);   // quests accepted before the UI was built (e.g. a trigger on scene start)
            journal = new QuestJournalView(manager, settings);
            built = true;

            tracker.Refresh();
            journal.RequestRefresh();
        }

        static VisualElement NewLayer(string name)
        {
            var v = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            v.style.position = Position.Absolute;
            v.style.left = 0; v.style.right = 0; v.style.top = 0; v.style.bottom = 0;
            return v;
        }

        // ------------------------------------------------------------------ manager events

        void OnChanged()
        {
            if (!built) return;
            tracker.Refresh();
            journal.RequestRefresh();
            QuestMapChannel.Notify();
        }

        void OnScreenOpened(string id)
        {
            if (built && settings.journal.enabled && id == settings.journal.screenId) journal.RequestRefresh();
        }

        void OnStatusChanged(QuestDefinition quest, QuestStatus status)
        {
            if (!settings.announcements.enabled || quest.Silent) return;
            TitleCard card = null;
            switch (status)
            {
                case QuestStatus.Active:    card = quest.StartedCardOverride != null ? quest.StartedCardOverride : settings.announcements.questStarted; break;
                case QuestStatus.Completed: card = quest.CompletedCardOverride != null ? quest.CompletedCardOverride : settings.announcements.questCompleted; break;
                case QuestStatus.Failed:    card = quest.FailedCardOverride != null ? quest.FailedCardOverride : settings.announcements.questFailed; break;
            }
            if (card == null) return;
            Enqueue(card, quest, manager.GetCurrentObjective(quest.Id), status == QuestStatus.Active);
        }

        void OnObjectiveProgressed(QuestDefinition quest, QuestObjectiveDefinition objective, int progress, bool done, bool completesQuest)
        {
            if (built) tracker.Flash(quest.Id);
            if (completesQuest || quest.Silent || !settings.announcements.enabled) return;
            var card = settings.announcements.objectiveUpdated;
            if (card != null) Enqueue(card, quest, manager.GetCurrentObjective(quest.Id), false);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Plays a card now (or queues it). Tokens like {quest.title} resolve to nothing without a quest.</summary>
        public void PlayCard(TitleCard card) => Enqueue(card, null, null, false);

        public void PlayCard(TitleCard card, QuestDefinition quest, QuestObjectiveDefinition objective = null, bool allowDock = false)
            => Enqueue(card, quest, objective, allowDock);

        public void SetTrackerVisible(bool visible) { if (built) tracker.SetUserVisible(visible); }
        public void ToggleTracker() { if (built) tracker.SetUserVisible(!tracker.UserVisible); }

        /// <summary>Stops the card that is showing right now (the queue continues).</summary>
        public void SkipCurrentCard() => CancelCurrent();

        // ------------------------------------------------------------------ queue

        void Enqueue(TitleCard card, QuestDefinition quest, QuestObjectiveDefinition objective, bool isQuestStart)
        {
            if (card == null || !enabled) return;
            var mode = settings.announcements.queueMode;
            bool busy = current != null || queue.Count > 0;

            if (busy && mode == QueueMode.SkipIfBusy) return;
            if (busy && mode == QueueMode.ReplaceCurrent)
            {
                if (current != null && card.priority < current.card.priority) return;
                CancelCurrent();
                while (queue.Count > 0) ReleaseHold(queue.Dequeue());
            }

            var r = new Request { card = card, quest = quest, objective = objective };
            r.hold = isQuestStart && quest != null;
            r.dock = r.hold && HasDockLayer(card);
            if (r.hold) HoldQuest(r);
            queue.Enqueue(r);
        }

        static bool HasDockLayer(TitleCard card)
        {
            foreach (var l in card.layers) if (l != null && l.dockToTracker) return true;
            return false;
        }

        void HoldQuest(Request r)
        {
            r.holding = true;
            held.Add(r.quest.Id);
            if (built) tracker.Hold(r.quest.Id);   // not built yet -> TryBuild applies it
        }

        void ReleaseHold(Request r)
        {
            if (r == null || !r.holding) return;
            r.holding = false;
            held.Remove(r.quest.Id);
            tracker?.Release(r.quest.Id);
            QuestMapChannel.Notify();               // map markers may appear now
        }

        void ProcessQueue()
        {
            if (current != null || queue.Count == 0 || Time.unscaledTime < nextCardAllowedAt) return;
            var a = settings.announcements;
            if (!a.playWhilePaused && GameState.IsPaused) return;
            if (a.holdDuringDialogue && DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;

            current = queue.Dequeue();
            running.Add(StartCoroutine(PlayRequest(current)));
        }

        void CancelCurrent()
        {
            if (current == null) return;
            foreach (var c in running) if (c != null) StopCoroutine(c);
            running.Clear();
            currentContainer?.RemoveFromHierarchy();
            currentContainer = null;
            ReleaseHold(current);
            current = null;
            pendingLayers = 0;
        }

        // ------------------------------------------------------------------ card playback

        IEnumerator PlayRequest(Request r)
        {
            TitleCard card = r.card;
            PlayAudio(card.startAudio);
            PlayBgm(card);

            VisualElement container = NewLayer("TitleCard-" + card.name);
            currentContainer = container;
            titleLayer.Add(container);

            VisualElement dim = null;
            if (card.dimAmount > 0f)
            {
                dim = NewLayer("Dim");
                dim.style.backgroundColor = card.dimColor;
                dim.style.opacity = 0f;
                container.Add(dim);
                running.Add(StartCoroutine(Tween(card.dimFadeDuration, TitleEase.Linear, k => dim.style.opacity = k * card.dimAmount)));
            }

            float t0 = Time.unscaledTime;
            float release = card.ReleaseTime;

            r.dockExpected = 0; r.dockLanded = 0; r.dockReleased = false; r.stage = StageNone;
            if (r.dock && settings.dock.mode == DockMode.FlyToTracker)
                foreach (TitleLayer dl in card.layers) if (dl != null && dl.dockToTracker) r.dockExpected++;

            VisualElement stackWrapper = card.layout == TitleLayout.Stacked ? Wrapper(container, card) : null;
            pendingLayers = 0;

            int lastIndex = -1;
            for (int i = 0; i < card.layers.Count; i++) if (card.layers[i] != null) lastIndex = i;

            for (int i = 0; i < card.layers.Count; i++)
            {
                TitleLayer l = card.layers[i];
                if (l == null) continue;
                VisualElement parent = stackWrapper != null ? stackWrapper : Wrapper(container, card);
                // No gap under the last stacked line, so the block stays centred on the anchor.
                Label label = CreateLabel(l, r, parent, card, stackWrapper != null && i != lastIndex);
                var vis = new LayerVisual(label, l.offset);
                pendingLayers++;
                running.Add(StartCoroutine(LayerRoutine(r, l, label, vis, t0, release)));
            }

            while (pendingLayers > 0) yield return null;

            PlayAudio(card.endAudio);
            if (dim != null)
            {
                float from = dim.resolvedStyle.opacity;
                yield return Tween(card.dimFadeDuration, TitleEase.Linear, k => dim.style.opacity = Mathf.Lerp(from, 0f, k));
            }

            container.RemoveFromHierarchy();
            currentContainer = null;
            ReleaseHold(r);                              // tracker + markers appear now at the latest
            running.Clear();
            current = null;
            nextCardAllowedAt = Time.unscaledTime + settings.announcements.gapBetweenCards;
        }

        VisualElement Wrapper(VisualElement container, TitleCard card)
        {
            var w = NewLayer("Wrapper");
            w.style.flexDirection = FlexDirection.Column;
            ApplyAnchor(w, card.anchor, card.edgeMargin);
            w.style.translate = new Translate(new Length(card.screenOffset.x, LengthUnit.Pixel), new Length(card.screenOffset.y, LengthUnit.Pixel));
            container.Add(w);
            return w;
        }

        static void ApplyAnchor(VisualElement w, TitleAnchor anchor, float margin)
        {
            Justify vertical = Justify.Center;
            Align horizontal = Align.Center;
            switch (anchor)
            {
                case TitleAnchor.TopCenter:    vertical = Justify.FlexStart; break;
                case TitleAnchor.BottomCenter: vertical = Justify.FlexEnd; break;
                case TitleAnchor.TopLeft:      vertical = Justify.FlexStart; horizontal = Align.FlexStart; break;
                case TitleAnchor.TopRight:     vertical = Justify.FlexStart; horizontal = Align.FlexEnd; break;
                case TitleAnchor.BottomLeft:   vertical = Justify.FlexEnd; horizontal = Align.FlexStart; break;
                case TitleAnchor.BottomRight:  vertical = Justify.FlexEnd; horizontal = Align.FlexEnd; break;
                case TitleAnchor.MiddleLeft:   horizontal = Align.FlexStart; break;
                case TitleAnchor.MiddleRight:  horizontal = Align.FlexEnd; break;
                case TitleAnchor.UpperThird:   vertical = Justify.FlexStart; w.style.paddingTop = Length.Percent(28f); break;
                case TitleAnchor.LowerThird:   vertical = Justify.FlexEnd; w.style.paddingBottom = Length.Percent(28f); break;
            }
            w.style.justifyContent = vertical;
            w.style.alignItems = horizontal;
            if (anchor != TitleAnchor.UpperThird) w.style.paddingTop = margin;
            if (anchor != TitleAnchor.LowerThird) w.style.paddingBottom = margin;
            w.style.paddingLeft = margin;
            w.style.paddingRight = margin;
        }

        Label CreateLabel(TitleLayer l, Request r, VisualElement parent, TitleCard card, bool stacked)
        {
            string text = ResolveTokens(l.text, r.quest, r.objective);
            if (l.uppercase) text = text.ToUpperInvariant();

            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = true };
            label.userData = text;
            var s = label.style;
            s.fontSize = l.fontSize;
            s.color = l.color;
            s.unityFontStyleAndWeight = l.fontStyle;
            s.letterSpacing = l.letterSpacing;
            s.whiteSpace = WhiteSpace.Normal;
            s.opacity = 0f;
            s.marginTop = 0; s.marginBottom = stacked ? card.stackSpacing : 0; s.marginLeft = 0; s.marginRight = 0;
            s.paddingTop = 0; s.paddingBottom = 0; s.paddingLeft = 0; s.paddingRight = 0;
            if (l.font != null) s.unityFont = l.font;

            TextAnchor align = TextAnchor.MiddleCenter;
            if (card.anchor == TitleAnchor.TopLeft || card.anchor == TitleAnchor.BottomLeft || card.anchor == TitleAnchor.MiddleLeft) align = TextAnchor.MiddleLeft;
            if (card.anchor == TitleAnchor.TopRight || card.anchor == TitleAnchor.BottomRight || card.anchor == TitleAnchor.MiddleRight) align = TextAnchor.MiddleRight;
            s.unityTextAlign = align;

            parent.Add(label);
            return label;
        }

        static string ResolveTokens(string text, QuestDefinition quest, QuestObjectiveDefinition objective)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text
                .Replace("{quest.title}", quest != null ? quest.Title : "")
                .Replace("{quest.description}", quest != null ? quest.Description : "")
                .Replace("{quest.instructions}", quest != null ? quest.ExtraInstructions : "")
                .Replace("{objective}", objective != null ? objective.Description : "");
        }

        // ------------------------------------------------------------------ per-layer animation

        sealed class LayerVisual
        {
            readonly Label label;
            readonly Vector2 baseOffset;
            public Vector2 enter, shift, exit, dock;
            public float enterScale = 1f, shiftScale = 1f, exitScale = 1f, dockScale = 1f;

            public LayerVisual(Label label, Vector2 baseOffset) { this.label = label; this.baseOffset = baseOffset; Apply(); }

            public void Apply()
            {
                Vector2 o = baseOffset + enter + shift + exit + dock;
                float s = enterScale * shiftScale * exitScale * dockScale;
                label.style.translate = new Translate(new Length(o.x, LengthUnit.Pixel), new Length(o.y, LengthUnit.Pixel));
                label.style.scale = new Scale(new Vector2(s, s));
            }
        }

        IEnumerator LayerRoutine(Request r, TitleLayer l, Label label, LayerVisual vis, float t0, float release)
        {
            float startAt = t0 + l.startDelay;
            while (Time.unscaledTime < startAt) yield return null;

            PlayAudio(l.audioOnShow);
            if (l.shift) running.Add(StartCoroutine(ShiftRoutine(l, vis)));

            // ---- enter
            if (l.enterTransition == TitleTransition.Typewriter)
            {
                string full = (string)label.userData;
                label.style.opacity = 1f;
                yield return Tween(l.fadeInDuration, TitleEase.Linear, k =>
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(full.Length * k), 0, full.Length);
                    label.text = full.Substring(0, n) + "<color=#00000000>" + full.Substring(n) + "</color>";
                });
                label.text = full;
            }
            else
            {
                yield return Tween(l.fadeInDuration, l.ease, k =>
                {
                    label.style.opacity = l.enterTransition == TitleTransition.None ? 1f : k;
                    SetEnter(vis, l, 1f - k);
                    vis.Apply();
                });
                label.style.opacity = 1f;
            }

            // ---- hold
            float releaseAt = l.holdDuration > 0f ? Time.unscaledTime + l.holdDuration : t0 + release;
            while (Time.unscaledTime < releaseAt) yield return null;

            // ---- exit (dock into the tracker, or leave)
            var docked = new Flag();
            if (r.dock && l.dockToTracker && settings.dock.mode == DockMode.FlyToTracker)
                yield return DockLayer(r, l, label, vis, docked);

            if (!docked.ok)
            {
                yield return Tween(l.fadeOutDuration, l.ease, k =>
                {
                    label.style.opacity = 1f - k;
                    SetExit(vis, l, k);
                    vis.Apply();
                });
            }

            // IMPORTANT: the label is only made invisible, never removed. Removing it would let the
            // remaining stacked layers re-centre themselves (the "Y jump"). The whole card is removed at the end.
            label.style.opacity = 0f;
            pendingLayers--;
        }

        IEnumerator ShiftRoutine(TitleLayer l, LayerVisual vis)
        {
            float wait = Time.unscaledTime + l.shiftDelay;
            while (Time.unscaledTime < wait) yield return null;
            yield return Tween(l.shiftDuration, l.ease, k =>
            {
                vis.shift = l.shiftBy * k;
                vis.shiftScale = Mathf.Lerp(1f, l.shiftScale, k);
                vis.Apply();
            });
        }

        /// <summary>
        /// Flies one layer into the tracker. The tracker stays invisible until EVERY docking layer of the card has landed,
        /// then it fades in while the flying layers fade out on top of it.
        /// </summary>
        IEnumerator DockLayer(Request r, TitleLayer l, Label label, LayerVisual vis, Flag result)
        {
            if (r.stage == StageNone)
            {
                r.stage = StageBusy;
                bool ok = tracker.Stage(r.quest.Id);
                if (ok) { yield return null; yield return null; }   // let the tracker lay itself out
                r.stage = ok ? StageReady : StageFailed;
            }
            else
            {
                while (r.stage == StageBusy) yield return null;
            }

            if (r.stage != StageReady) { r.dockExpected--; yield break; }

            VisualElement target = tracker.GetDockTarget(r.quest.Id, l.dockTarget, out bool isPanel);
            Rect from = label.worldBound;
            Rect to = target.worldBound;
            if (from.width <= 0f || from.height <= 0f || to.width <= 0f || to.height <= 0f)
            {
                r.dockExpected--;
                TryRevealDock(r);
                yield break;
            }

            Vector2 delta = to.center - from.center;
            float scale = isPanel ? 0.25f : Mathf.Clamp(to.height / from.height, 0.05f, 1.5f);

            yield return Tween(settings.dock.duration, settings.dock.ease, k =>
            {
                vis.dock = delta * k;
                vis.dockScale = Mathf.Lerp(1f, scale, k);
                if (isPanel) label.style.opacity = 1f - 0.6f * k;
                vis.Apply();
            });

            result.ok = true;
            r.dockLanded++;
            TryRevealDock(r);

            // wait for the other docking layers (safety timeout so a failed layer can never freeze the card)
            float giveUp = Time.unscaledTime + 5f;
            while (!r.dockReleased && Time.unscaledTime < giveUp) yield return null;
            if (!r.dockReleased) { r.dockExpected = r.dockLanded; TryRevealDock(r); }

            // cross-fade: tracker fades in underneath, the flying copy fades out
            float startOpacity = label.resolvedStyle.opacity;
            yield return Tween(settings.tracker.fadeDuration, TitleEase.Linear, k => label.style.opacity = startOpacity * (1f - k));
        }

        void TryRevealDock(Request r)
        {
            if (r.dockReleased || r.dockLanded <= 0 || r.dockLanded < r.dockExpected) return;
            r.dockReleased = true;
            tracker.Release(r.quest.Id);
        }

        static void SetEnter(LayerVisual v, TitleLayer l, float remaining)
        {
            float d = l.slideDistance * remaining;
            v.enter = Vector2.zero;
            v.enterScale = 1f;
            switch (l.enterTransition)
            {
                case TitleTransition.SlideUp:    v.enter = new Vector2(0f, d); break;
                case TitleTransition.SlideDown:  v.enter = new Vector2(0f, -d); break;
                case TitleTransition.SlideLeft:  v.enter = new Vector2(d, 0f); break;
                case TitleTransition.SlideRight: v.enter = new Vector2(-d, 0f); break;
                case TitleTransition.ScaleUp:    v.enterScale = 1f - (1f - l.scaleFrom) * remaining; break;
                case TitleTransition.ScaleDown:  v.enterScale = 1f + (1f - l.scaleFrom) * remaining; break;
            }
        }

        static void SetExit(LayerVisual v, TitleLayer l, float progress)
        {
            float d = l.slideDistance * progress;
            v.exit = Vector2.zero;
            v.exitScale = 1f;
            switch (l.exitTransition)
            {
                case TitleTransition.SlideUp:    v.exit = new Vector2(0f, -d); break;
                case TitleTransition.SlideDown:  v.exit = new Vector2(0f, d); break;
                case TitleTransition.SlideLeft:  v.exit = new Vector2(-d, 0f); break;
                case TitleTransition.SlideRight: v.exit = new Vector2(d, 0f); break;
                case TitleTransition.ScaleUp:    v.exitScale = 1f + (1f - l.scaleFrom) * progress; break;
                case TitleTransition.ScaleDown:  v.exitScale = 1f - (1f - l.scaleFrom) * progress; break;
            }
        }

        // ------------------------------------------------------------------ helpers

        internal static float Ease(TitleEase e, float k)
        {
            switch (e)
            {
                case TitleEase.EaseOut:   return 1f - (1f - k) * (1f - k);
                case TitleEase.EaseIn:    return k * k;
                case TitleEase.EaseInOut: return k * k * (3f - 2f * k);
                default: return k;
            }
        }

        static IEnumerator Tween(float duration, TitleEase ease, Action<float> apply)
        {
            if (duration <= 0f) { apply(1f); yield break; }
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                apply(Ease(ease, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            apply(1f);
        }

        static void PlayAudio(EventReference ev)
        {
            if (!ev.IsNull) RuntimeManager.PlayOneShot(ev);
        }

        static void PlayBgm(TitleCard card)
        {
            if (card.bgmContainer == null || SoundManager.Instance == null) return;
            string id = SoundManager.Instance.InjectAndGetTrackId(card.bgmContainer, card.bgmTrackId);
            if (!string.IsNullOrEmpty(id)) SoundManager.Instance.PlayBGM(id, card.bgmTimelineOffset);
        }
    }
}
#endif
