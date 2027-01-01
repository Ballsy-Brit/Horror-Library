#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.NPC;

using System.Collections.Generic;
using MyGame.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MyGame.Quests
{
    /// <summary>The quest list pinned to the side of the screen (built in code, styled from TrackerSettings).</summary>
    internal sealed class QuestTrackerView
    {
        sealed class Block
        {
            public string questId;
            public VisualElement root;
            public Label title;
            public Label description;
        }

        readonly QuestManager manager;
        readonly QuestPresentationSettings settings;
        TrackerSettings cfg => settings.tracker;

        readonly VisualElement wrapper;
        readonly VisualElement panel;
        readonly List<Block> blocks = new List<Block>();
        readonly List<QuestObjectiveDefinition> scratch = new List<QuestObjectiveDefinition>();
        // 'held' = the quest's intro has not finished yet, so it gets NO block at all.
        readonly HashSet<string> held = new HashSet<string>();
        // 'staged' = block exists and is laid out (so the intro can fly to it) but is invisible.
        string stagedId;
        // 'reveal' = the block is fading in on its own (only when other quests are already visible).
        string revealId;
        float revealAlpha = 1f;

        float alpha;
        float lastChangeTime;
        float flashLeft;
        const float FlashSeconds = 0.9f;
        InputAction toggleAction;
        System.Action<InputAction.CallbackContext> toggleCallback;

        public bool UserVisible { get; private set; } = true;
        public float Alpha => alpha;

        public QuestTrackerView(QuestManager manager, QuestPresentationSettings settings, VisualElement layer, MonoBehaviour owner)
        {
            this.manager = manager;
            this.settings = settings;

            wrapper = new VisualElement { name = "QuestTrackerWrapper", pickingMode = PickingMode.Ignore };
            wrapper.style.position = Position.Absolute;
            wrapper.style.left = 0; wrapper.style.right = 0; wrapper.style.top = 0; wrapper.style.bottom = 0;
            wrapper.style.flexDirection = FlexDirection.Column;

            panel = new VisualElement { name = "QuestTracker", pickingMode = PickingMode.Ignore };
            panel.style.display = DisplayStyle.None;
            panel.style.opacity = 0f;
            wrapper.Add(panel);
            layer.Add(wrapper);

            ApplyStaticStyle();
            lastChangeTime = Time.unscaledTime;

            if (cfg.toggleAction != null && cfg.toggleAction.action != null)
            {
                toggleAction = cfg.toggleAction.action;
                toggleCallback = _ => SetUserVisible(!UserVisible);
                toggleAction.performed += toggleCallback;
                toggleAction.Enable();
            }
        }

        public void Dispose()
        {
            if (toggleAction != null && toggleCallback != null) toggleAction.performed -= toggleCallback;
        }

        // ------------------------------------------------------------------ style

        void ApplyStaticStyle()
        {
            Justify vertical = Justify.Center;
            Align horizontal = Align.FlexStart;
            switch (cfg.anchor)
            {
                case TrackerAnchor.TopLeft:      vertical = Justify.FlexStart; break;
                case TrackerAnchor.BottomLeft:   vertical = Justify.FlexEnd; break;
                case TrackerAnchor.MiddleRight:  horizontal = Align.FlexEnd; break;
                case TrackerAnchor.TopRight:     vertical = Justify.FlexStart; horizontal = Align.FlexEnd; break;
                case TrackerAnchor.BottomRight:  vertical = Justify.FlexEnd; horizontal = Align.FlexEnd; break;
                case TrackerAnchor.TopCenter:    vertical = Justify.FlexStart; horizontal = Align.Center; break;
                case TrackerAnchor.BottomCenter: vertical = Justify.FlexEnd; horizontal = Align.Center; break;
            }
            wrapper.style.justifyContent = vertical;
            wrapper.style.alignItems = horizontal;
            wrapper.style.paddingLeft = cfg.margin.x;
            wrapper.style.paddingRight = cfg.margin.x;
            wrapper.style.paddingTop = vertical == Justify.FlexStart ? cfg.margin.x : 0f;
            wrapper.style.paddingBottom = vertical == Justify.FlexEnd ? cfg.margin.x : 0f;
            wrapper.style.translate = new Translate(new Length(0f, LengthUnit.Pixel), new Length(cfg.margin.y, LengthUnit.Pixel));

            var s = panel.style;
            s.width = cfg.width;
            s.backgroundColor = cfg.backgroundColor;
            s.paddingLeft = cfg.padding; s.paddingRight = cfg.padding;
            s.paddingTop = cfg.padding; s.paddingBottom = cfg.padding;
            s.borderLeftWidth = cfg.accentWidth;
            s.borderLeftColor = cfg.accentColor;
            s.flexDirection = FlexDirection.Column;
        }

        // ------------------------------------------------------------------ content

        public void Refresh()
        {
            blocks.Clear();
            panel.Clear();
            if (!cfg.enabled) return;

            if (cfg.mode == TrackerMode.TrackedQuestOnly)
            {
                AddBlock(manager.TrackedQuestId);
            }
            else
            {
                string tracked = manager.TrackedQuestId;
                AddBlock(tracked);
                foreach (var q in manager.GetQuests(QuestStatus.Active))
                    if (q.Id != tracked) AddBlock(q.Id);
            }

            lastChangeTime = Time.unscaledTime;
        }

        void AddBlock(string questId)
        {
            if (string.IsNullOrEmpty(questId) || held.Contains(questId)) return;
            var quest = manager.FindDefinition(questId);
            if (quest == null || manager.GetStatus(questId) != QuestStatus.Active) return;

            var block = new Block { questId = questId, root = new VisualElement { pickingMode = PickingMode.Ignore } };
            if (blocks.Count > 0) block.root.style.marginTop = cfg.padding;

            if (cfg.showTitle)
            {
                block.title = MakeLabel(quest.Title, cfg.titleSize, cfg.titleColor, FontStyle.Bold);
                block.title.style.alignSelf = Align.FlexStart;   // shrink-wraps the text so a flying title can land exactly on it
                block.root.Add(block.title);
            }
            if (cfg.showDescription && !string.IsNullOrWhiteSpace(quest.Description))
            {
                block.description = MakeLabel(quest.Description, cfg.textSize, cfg.textColor, FontStyle.Normal);
                block.description.style.alignSelf = Align.FlexStart;
                block.root.Add(block.description);
            }

            AddObjectives(block, quest);

            if (cfg.showExtraInstructions && !string.IsNullOrWhiteSpace(quest.ExtraInstructions))
            {
                var l = MakeLabel(quest.ExtraInstructions, cfg.textSize - 1f, cfg.instructionsColor, FontStyle.Italic);
                l.style.marginTop = cfg.lineSpacing * 2f;
                block.root.Add(l);
            }

            if (stagedId == questId) block.root.style.opacity = 0f;
            else if (revealId == questId) block.root.style.opacity = revealAlpha;

            panel.Add(block.root);
            blocks.Add(block);
        }

        void AddObjectives(Block block, QuestDefinition quest)
        {
            if (cfg.objectives == TrackerObjectives.None) return;

            if (cfg.objectives == TrackerObjectives.CurrentOnly)
            {
                var o = manager.GetCurrentObjective(quest.Id);
                if (o != null && o.ShowInTracker) block.root.Add(ObjectiveRow(quest.Id, o));
                return;
            }

            manager.GetVisibleObjectives(quest.Id, cfg.showCompletedObjectives, scratch);
            foreach (var o in scratch) block.root.Add(ObjectiveRow(quest.Id, o));
        }

        Label ObjectiveRow(string questId, QuestObjectiveDefinition o)
        {
            int progress = manager.GetObjectiveProgress(questId, o.Id);
            bool done = progress >= o.RequiredCount;
            string text = (done ? cfg.completedPrefix : cfg.pendingPrefix) + o.Format(progress, cfg.showProgressCounts);
            var l = MakeLabel(text, cfg.textSize, done ? cfg.completedColor : cfg.textColor, FontStyle.Normal);
            l.style.marginTop = cfg.lineSpacing;
            return l;
        }

        Label MakeLabel(string text, float size, Color color, FontStyle fontStyle)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = size;
            s.color = color;
            s.unityFontStyleAndWeight = fontStyle;
            s.whiteSpace = WhiteSpace.Normal;
            s.unityTextAlign = TextAnchor.UpperLeft;
            s.marginTop = 0; s.marginBottom = 0; s.marginLeft = 0; s.marginRight = 0;
            s.paddingTop = 0; s.paddingBottom = 0; s.paddingLeft = 0; s.paddingRight = 0;
            if (cfg.font != null) s.unityFont = cfg.font;
            return l;
        }

        // ------------------------------------------------------------------ visibility

        public void SetUserVisible(bool visible)
        {
            UserVisible = visible;
            if (visible) lastChangeTime = Time.unscaledTime;
        }

        bool ShouldBeVisible()
        {
            if (!cfg.enabled || !UserVisible) return false;
            bool any = false;                                   // a staged (invisible) block alone must not show the panel
            foreach (var b in blocks) if (b.questId != stagedId) { any = true; break; }
            if (!any) return false;
            if (cfg.hideWhileMenuOpen && GameState.IsPaused) return false;
            if (cfg.hideDuringDialogue && DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return false;
            if (cfg.autoHideAfterSeconds > 0f && Time.unscaledTime - lastChangeTime > cfg.autoHideAfterSeconds) return false;
            return true;
        }

        public void Tick(float dt)
        {
            bool visible = ShouldBeVisible();
            float step = cfg.fadeDuration > 0f ? dt / cfg.fadeDuration : 1f;
            alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, step);
            panel.style.opacity = alpha;
            // While staging the panel must stay laid out (display:flex) so the intro can measure where to land.
            panel.style.display = alpha <= 0.001f && !visible && stagedId == null ? DisplayStyle.None : DisplayStyle.Flex;

            if (revealId != null)
            {
                revealAlpha = Mathf.MoveTowards(revealAlpha, 1f, step);
                Block b = blocks.Find(x => x.questId == revealId);
                if (b != null) b.root.style.opacity = revealAlpha;
                if (revealAlpha >= 1f || b == null) revealId = null;
            }

            if (flashLeft > 0f)
            {
                flashLeft = Mathf.Max(0f, flashLeft - dt);
                panel.style.borderLeftColor = Color.Lerp(cfg.accentColor, cfg.flashColor, flashLeft / FlashSeconds);
            }
        }

        public void Flash(string questId)
        {
            lastChangeTime = Time.unscaledTime;
            if (cfg.flashOnUpdate) flashLeft = FlashSeconds;
        }

        // ------------------------------------------------------------------ intro handshake (title card -> tracker)
        //
        //   Hold(id)     quest accepted, intro queued/playing  -> tracker shows NOTHING for it
        //   Stage(id)    intro is about to fly in              -> block laid out but invisible (landing spot)
        //   Release(id)  intro finished / landed               -> block appears (fades in)

        public void Hold(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return;
            if (held.Add(questId)) Refresh();
        }

        /// <summary>Lays the quest's block out invisibly so layers can fly to it. False = nothing to land on (tracker off / quest not shown).</summary>
        public bool Stage(string questId)
        {
            if (!cfg.enabled || !UserVisible || manager.GetStatus(questId) != QuestStatus.Active) return false;
            bool wasHeld = held.Remove(questId);
            stagedId = questId;
            Refresh();
            if (blocks.Find(x => x.questId == questId) == null)
            {
                stagedId = null;
                if (wasHeld) { held.Add(questId); Refresh(); }
                return false;
            }
            panel.style.display = DisplayStyle.Flex;
            return true;
        }

        /// <summary>The element a docking layer should land on: the title/description label, or the whole panel as a fallback.</summary>
        public VisualElement GetDockTarget(string questId, DockTarget kind, out bool isPanel)
        {
            Block b = blocks.Find(x => x.questId == questId);
            if (b != null)
            {
                if (kind == DockTarget.Title && b.title != null) { isPanel = false; return b.title; }
                if (kind == DockTarget.Description && b.description != null) { isPanel = false; return b.description; }
            }
            isPanel = true;
            return panel;
        }

        /// <summary>Intro is over: the quest's block becomes visible. Safe to call more than once.</summary>
        public void Release(string questId)
        {
            bool changed = held.Remove(questId);
            if (stagedId == questId)
            {
                stagedId = null;
                // Panel already on screen (other quests listed) -> fade just this block in. Panel hidden -> the panel fade does it.
                revealId = alpha > 0.5f ? questId : null;
                revealAlpha = alpha > 0.5f ? 0f : 1f;
                changed = true;
            }
            if (!changed) return;
            Refresh();
            Flash(questId);
        }
    }
}
#endif
