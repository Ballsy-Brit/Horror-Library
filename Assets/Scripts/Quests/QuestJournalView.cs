#if !UNITY_EDITOR_ONLY_COMPILATION
using System.Collections.Generic;
using System.Text;
using MyGame.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace MyGame.Quests
{
    /// <summary>
    /// Fills the existing Journal tab (WorldMenu.uxml: EntryList / EntryTitle / EntryBody) with quests.
    /// Nothing is added to the UXML; element names and behaviour are set in JournalSettings.
    /// </summary>
    internal sealed class QuestJournalView
    {
        readonly QuestManager manager;
        readonly QuestPresentationSettings settings;
        JournalSettings cfg => settings.journal;

        VisualElement list;
        Label titleLabel, bodyLabel;
        Button trackButton;
        string selectedId;
        bool refreshQueued;
        bool warned;

        public QuestJournalView(QuestManager manager, QuestPresentationSettings settings)
        {
            this.manager = manager;
            this.settings = settings;
        }

        public void RequestRefresh()
        {
            if (!cfg.enabled || refreshQueued) return;
            refreshQueued = true;
            if (list != null)
            {
                // Deferred so a click handler is never destroyed while it is still running.
                list.schedule.Execute(() => { refreshQueued = false; Refresh(); });
                return;
            }
            UIManager.WhenReady(() =>
            {
                refreshQueued = false;
                Refresh();
            });
        }

        bool Bind()
        {
            VisualElement root = UIManager.GetRoot(cfg.screenId);
            if (root == null) return false;

            var newList = root.Q<VisualElement>(cfg.entryListName);
            if (newList == null)
            {
                if (!warned) { warned = true; Debug.LogWarning($"[Quests] Journal: element '{cfg.entryListName}' not found in screen '{cfg.screenId}'."); }
                return false;
            }
            if (newList != list)
            {
                list = newList;
                titleLabel = root.Q<Label>(cfg.entryTitleName);
                bodyLabel = root.Q<Label>(cfg.entryBodyName);
                trackButton = null;
            }
            return true;
        }

        void Refresh()
        {
            if (!Bind()) return;
            list.Clear();

            var groups = new List<(string heading, List<QuestDefinition> quests)>();
            var active = new List<QuestDefinition>(manager.GetQuests(QuestStatus.Active));
            active.Sort((a, b) => (b.Id == manager.TrackedQuestId ? 1 : 0).CompareTo(a.Id == manager.TrackedQuestId ? 1 : 0));
            AddGroups(groups, "ACTIVE", active);
            AddGroups(groups, "AVAILABLE", new List<QuestDefinition>(manager.GetQuests(QuestStatus.Available)));
            if (cfg.showCompleted) AddGroups(groups, "COMPLETED", new List<QuestDefinition>(manager.GetQuests(QuestStatus.Completed)));
            if (cfg.showFailed) AddGroups(groups, "FAILED", new List<QuestDefinition>(manager.GetQuests(QuestStatus.Failed)));

            bool any = false;
            bool selectedStillThere = false;
            foreach (var (heading, quests) in groups)
            {
                if (quests.Count == 0) continue;
                any = true;
                var h = new Label(heading) { pickingMode = PickingMode.Ignore };
                h.style.marginTop = 6; h.style.fontSize = 13; h.style.opacity = 0.7f;
                list.Add(h);

                foreach (var q in quests)
                {
                    if (q.Id == selectedId) selectedStillThere = true;
                    list.Add(MakeRow(q));
                }
            }

            if (!any)
            {
                list.Add(new Label(cfg.emptyText));
                ShowDetails(null);
                return;
            }

            if (!selectedStillThere)
                selectedId = !string.IsNullOrEmpty(manager.TrackedQuestId) ? manager.TrackedQuestId : FirstId(groups);
            ShowDetails(manager.FindDefinition(selectedId));
        }

        void AddGroups(List<(string, List<QuestDefinition>)> groups, string heading, List<QuestDefinition> quests)
        {
            quests.RemoveAll(q => q == null || !q.ShowInJournal);
            if (quests.Count == 0) return;

            if (!cfg.groupByCategory) { groups.Add((heading, quests)); return; }
            foreach (QuestCategory c in System.Enum.GetValues(typeof(QuestCategory)))
            {
                var subset = quests.FindAll(q => q.Category == c);
                if (subset.Count > 0) groups.Add(($"{heading} - {c.ToString().ToUpperInvariant()}", subset));
            }
        }

        static string FirstId(List<(string heading, List<QuestDefinition> quests)> groups)
        {
            foreach (var g in groups) if (g.quests.Count > 0) return g.quests[0].Id;
            return null;
        }

        Button MakeRow(QuestDefinition q)
        {
            bool tracked = q.Id == manager.TrackedQuestId;
            var b = new Button { text = (tracked ? cfg.trackedMarker : "") + q.Title };
            b.AddToClassList("button");
            b.style.unityTextAlign = TextAnchor.MiddleLeft;
            b.style.marginTop = 2;
            if (q.Id == selectedId) b.AddToClassList("tab--active");
            string id = q.Id;
            b.clicked += () => Select(id);
            return b;
        }

        void Select(string questId)
        {
            selectedId = questId;
            var q = manager.FindDefinition(questId);
            if (q != null && cfg.selectingTracksQuest && manager.GetStatus(questId) == QuestStatus.Active)
                manager.SetTrackedQuest(questId);     // raises Changed -> list is rebuilt
            else
                RequestRefresh();
        }

        void ShowDetails(QuestDefinition q)
        {
            if (titleLabel != null) titleLabel.text = q != null ? q.Title : string.Empty;
            if (bodyLabel != null) bodyLabel.text = q != null ? BuildBody(q) : string.Empty;
            UpdateTrackButton(q);
        }

        string BuildBody(QuestDefinition q)
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(q.Description)) sb.AppendLine(q.Description);
            if (!string.IsNullOrWhiteSpace(q.ExtraInstructions)) sb.AppendLine().AppendLine(q.ExtraInstructions);

            if (q.Objectives.Count > 0)
            {
                sb.AppendLine().AppendLine(cfg.objectivesHeading.ToUpperInvariant());
                var status = manager.GetStatus(q.Id);
                var current = manager.GetCurrentObjective(q.Id);
                foreach (var o in q.Objectives)
                {
                    if (o == null) continue;
                    int progress = manager.GetObjectiveProgress(q.Id, o.Id);
                    bool done = progress >= o.RequiredCount;
                    if (!done && q.Order == ObjectiveOrder.Sequential && status == QuestStatus.Active && o != current) continue;
                    sb.Append(done ? cfg.completedPrefix : cfg.pendingPrefix)
                      .Append(o.Format(progress, true))
                      .AppendLine(o.Optional ? " (optional)" : "");
                }
            }
            return sb.ToString().TrimEnd();
        }

        void UpdateTrackButton(QuestDefinition q)
        {
            bool wanted = !cfg.selectingTracksQuest && cfg.showTrackButton;
            if (!wanted) { if (trackButton != null) trackButton.style.display = DisplayStyle.None; return; }
            if (bodyLabel == null || bodyLabel.parent == null) return;

            if (trackButton == null)
            {
                trackButton = new Button();
                trackButton.AddToClassList("button");
                trackButton.AddToClassList("button--default");
                trackButton.style.marginTop = 12;
                trackButton.clicked += () =>
                {
                    if (!string.IsNullOrEmpty(selectedId)) manager.SetTrackedQuest(selectedId);
                };
                bodyLabel.parent.Add(trackButton);
            }

            bool canTrack = q != null && manager.GetStatus(q.Id) == QuestStatus.Active;
            bool isTracked = q != null && manager.TrackedQuestId == q.Id;
            trackButton.style.display = canTrack ? DisplayStyle.Flex : DisplayStyle.None;
            trackButton.text = isTracked ? "TRACKING" : "TRACK QUEST";
            trackButton.SetEnabled(!isTracked);
        }
    }
}
#endif
