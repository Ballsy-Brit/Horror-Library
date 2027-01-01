#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.NPC;

using System;
using System.Collections.Generic;
using MyGame.Saving;
using MyGame.UI;
using UnityEngine;

namespace MyGame.Quests
{
    /// <summary>
    /// Owns quest state: offer / accept / progress / complete / fail / track, saving and loading.
    /// Everything visual (announcements, tracker, journal) lives in QuestPresentation, which this creates.
    /// Put ONE of these in the first gameplay scene (it persists). List every quest asset in 'Quest Definitions'.
    /// </summary>
    public class QuestManager : MonoBehaviour
    {
        const string SaveKey = "quest_system.progress";

        [Tooltip("Every quest in the game. Needed so saved progress can be matched back to its asset.")]
        [SerializeField] private List<QuestDefinition> questDefinitions = new List<QuestDefinition>();
        [Tooltip("Optional. All announcement / tracker / journal options. Empty = defaults.")]
        [SerializeField] private QuestPresentationSettings presentationSettings;

        readonly Dictionary<string, QuestDefinition> definitions = new Dictionary<string, QuestDefinition>(StringComparer.Ordinal);
        readonly Dictionary<string, QuestProgressData> progress = new Dictionary<string, QuestProgressData>(StringComparer.Ordinal);

        public static QuestManager Instance { get; private set; }

        /// <summary>Anything about quests changed (status, progress, tracking). Cheap to listen to for UI refresh.</summary>
        public event Action Changed;
        public event Action TrackedObjectiveChanged;
        /// <summary>A quest moved to a new status (Available, Active, Completed, Failed).</summary>
        public event Action<QuestDefinition, QuestStatus> StatusChanged;
        /// <summary>(quest, objective, newProgress, objectiveFinished, thisFinishesTheQuest)</summary>
        public event Action<QuestDefinition, QuestObjectiveDefinition, int, bool, bool> ObjectiveProgressed;

        public string TrackedQuestId { get; private set; }
        public QuestDefinition TrackedQuest => FindDefinition(TrackedQuestId);
        public QuestObjectiveDefinition TrackedObjective => GetCurrentObjective(TrackedQuestId);
        public QuestPresentationSettings PresentationSettings => presentationSettings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            RegisterDefinitions();
            RestoreProgress(WorldState.GetString(SaveKey));
            QuestPresentation.Create(this, presentationSettings);
        }

        void OnEnable()
        {
            SaveManager.BeforeSave += SaveProgress;
            SaveManager.Loaded += OnLoaded;
            UIManager.SceneLoadFinished += OnSceneLoadFinished;
        }

        void OnDisable()
        {
            SaveManager.BeforeSave -= SaveProgress;
            SaveManager.Loaded -= OnLoaded;
            UIManager.SceneLoadFinished -= OnSceneLoadFinished;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void RegisterDefinitions()
        {
            definitions.Clear();
            foreach (var definition in questDefinitions)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id)) continue;
                if (!definitions.ContainsKey(definition.Id)) definitions.Add(definition.Id, definition);
                else Debug.LogWarning($"[Quests] Duplicate quest id '{definition.Id}' on '{definition.name}'.", definition);
            }
        }

        // ------------------------------------------------------------------ lifecycle

        /// <summary>Makes a quest known to the player. If the quest is Auto Accept it becomes Active immediately.</summary>
        public bool OfferQuest(QuestDefinition definition)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id)) return false;
            definitions[definition.Id] = definition;

            if (progress.TryGetValue(definition.Id, out var existing))
                return existing.status == QuestStatus.Available || existing.status == QuestStatus.Active;

            progress.Add(definition.Id, CreateProgress(definition, QuestStatus.Available));
            if (definition.AutoAccept) return AcceptQuest(definition.Id);

            Changed?.Invoke();
            StatusChanged?.Invoke(definition, QuestStatus.Available);
            return true;
        }

        public bool AcceptQuest(string questId)
        {
            if (!progress.TryGetValue(questId, out var data) || data.status != QuestStatus.Available) return false;
            QuestDefinition definition = FindDefinition(questId);
            data.status = QuestStatus.Active;

            bool track = false;
            if (definition != null)
            {
                switch (definition.TrackBehaviour)
                {
                    case TrackOnAccept.Always: track = true; break;
                    case TrackOnAccept.IfNothingTracked: track = string.IsNullOrEmpty(TrackedQuestId); break;
                }
            }
            if (track) TrackedQuestId = questId;

            // StatusChanged goes FIRST so the presentation can hold the tracker back
            // before the first 'Changed' refresh would show it (the intro must play first).
            if (definition != null) StatusChanged?.Invoke(definition, QuestStatus.Active);
            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
            if (definition != null) RunActions(definition.OnAcceptActions);
            return true;
        }

        public bool CompleteQuest(string questId)
        {
            if (!progress.TryGetValue(questId, out var data) || data.status != QuestStatus.Active) return false;
            FinishQuest(data, QuestStatus.Completed);
            return true;
        }

        public bool FailQuest(string questId)
        {
            if (!progress.TryGetValue(questId, out var data) || data.status != QuestStatus.Active) return false;
            FinishQuest(data, QuestStatus.Failed);
            return true;
        }

        /// <summary>Forgets all progress for a quest so it can be offered again.</summary>
        public bool ResetQuest(string questId)
        {
            if (!progress.Remove(questId)) return false;
            ClearTrackingIf(questId);
            Changed?.Invoke();
            return true;
        }

        void FinishQuest(QuestProgressData data, QuestStatus status)
        {
            data.status = status;
            ClearTrackingIf(data.questId);
            Changed?.Invoke();
            QuestDefinition definition = FindDefinition(data.questId);
            if (definition == null) return;
            StatusChanged?.Invoke(definition, status);
            RunActions(status == QuestStatus.Completed ? definition.OnCompleteActions : definition.OnFailActions);
        }

        public bool SetTrackedQuest(string questId)
        {
            if (!progress.TryGetValue(questId, out var data) || data.status != QuestStatus.Active) return false;
            if (TrackedQuestId == questId) return true;
            TrackedQuestId = questId;
            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
            return true;
        }

        public void UntrackQuest()
        {
            if (string.IsNullOrEmpty(TrackedQuestId)) return;
            TrackedQuestId = null;
            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
        }

        // ------------------------------------------------------------------ objectives

        public bool ReportObjective(QuestObjectiveType type, string targetId, int amount = 1)
        {
            if (amount <= 0 || string.IsNullOrEmpty(targetId)) return false;
            bool anyChanged = false;
            var questIds = new List<string>(progress.Keys);

            foreach (string questId in questIds)
            {
                if (!progress.TryGetValue(questId, out var questProgress) || questProgress.status != QuestStatus.Active) continue;
                if (!definitions.TryGetValue(questId, out var definition)) continue;

                int currentIndex = definition.Order == ObjectiveOrder.Sequential ? CurrentIndex(definition, questProgress) : -1;
                for (int i = 0; i < definition.Objectives.Count; i++)
                {
                    if (definition.Order == ObjectiveOrder.Sequential && i != currentIndex) continue;
                    QuestObjectiveDefinition objective = definition.Objectives[i];
                    if (objective == null || objective.Type != type || objective.TargetId != targetId) continue;
                    if (AddProgress(definition, questProgress, objective, amount)) anyChanged = true;
                }
            }
            return anyChanged;
        }

        /// <summary>Marks one objective as fully done (for scripted story beats).</summary>
        public bool CompleteObjective(string questId, string objectiveId)
        {
            if (!progress.TryGetValue(questId, out var data) || data.status != QuestStatus.Active) return false;
            if (!definitions.TryGetValue(questId, out var definition)) return false;
            foreach (var objective in definition.Objectives)
            {
                if (objective == null || objective.Id != objectiveId) continue;
                var op = FindObjectiveProgress(data, objective.Id);
                if (op == null || op.progress >= objective.RequiredCount) return false;
                return AddProgress(definition, data, objective, objective.RequiredCount - op.progress);
            }
            return false;
        }

        bool AddProgress(QuestDefinition definition, QuestProgressData data, QuestObjectiveDefinition objective, int amount)
        {
            QuestObjectiveProgress op = FindObjectiveProgress(data, objective.Id);
            if (op == null || op.progress >= objective.RequiredCount) return false;

            op.progress = Mathf.Min(objective.RequiredCount, op.progress + amount);
            bool objectiveDone = op.progress >= objective.RequiredCount;
            bool questDone = objectiveDone && AllObjectivesComplete(definition, data);

            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
            ObjectiveProgressed?.Invoke(definition, objective, op.progress, objectiveDone, questDone);
            if (questDone) FinishQuest(data, QuestStatus.Completed);
            return true;
        }

        // ------------------------------------------------------------------ queries

        public QuestStatus? GetStatus(string questId)
        {
            return progress.TryGetValue(questId, out var data) ? data.status : (QuestStatus?)null;
        }

        public int GetObjectiveProgress(string questId, string objectiveId)
        {
            if (!progress.TryGetValue(questId, out var data)) return 0;
            var objective = FindObjectiveProgress(data, objectiveId);
            return objective != null ? objective.progress : 0;
        }

        public bool IsObjectiveComplete(string questId, string objectiveId)
        {
            var definition = FindDefinition(questId);
            if (definition == null) return false;
            foreach (var o in definition.Objectives)
                if (o != null && o.Id == objectiveId) return GetObjectiveProgress(questId, objectiveId) >= o.RequiredCount;
            return false;
        }

        public IReadOnlyList<QuestDefinition> GetQuests(QuestStatus status)
        {
            var result = new List<QuestDefinition>();
            foreach (var pair in progress)
                if (pair.Value.status == status && definitions.TryGetValue(pair.Key, out var definition)) result.Add(definition);
            return result;
        }

        public QuestDefinition FindDefinition(string questId)
        {
            return !string.IsNullOrEmpty(questId) && definitions.TryGetValue(questId, out var definition) ? definition : null;
        }

        /// <summary>The objective the player should be working on next (first unfinished, non-optional preferred).</summary>
        public QuestObjectiveDefinition GetCurrentObjective(string questId)
        {
            QuestDefinition definition = FindDefinition(questId);
            if (definition == null || !progress.TryGetValue(questId, out var data)) return null;
            int index = CurrentIndex(definition, data);
            return index >= 0 ? definition.Objectives[index] : null;
        }

        /// <summary>Fills 'into' with the objectives the tracker/journal should list, per the quest's order mode.</summary>
        public void GetVisibleObjectives(string questId, bool includeFinished, List<QuestObjectiveDefinition> into)
        {
            into.Clear();
            QuestDefinition definition = FindDefinition(questId);
            if (definition == null || !progress.TryGetValue(questId, out var data)) return;
            int current = CurrentIndex(definition, data);
            for (int i = 0; i < definition.Objectives.Count; i++)
            {
                var o = definition.Objectives[i];
                if (o == null || !o.ShowInTracker) continue;
                bool done = FindObjectiveProgress(data, o.Id)?.progress >= o.RequiredCount;
                if (done && !includeFinished) continue;
                if (!done && definition.Order == ObjectiveOrder.Sequential && i != current) continue;
                into.Add(o);
            }
        }

        public bool IsTrackedOrAnyActive => !string.IsNullOrEmpty(TrackedQuestId) || GetQuests(QuestStatus.Active).Count > 0;

        /// <summary>Marker data for objectives flagged 'Show On Map'. Prefer QuestMapChannel.</summary>
        public void CollectMapMarkers(List<QuestMapMarker> into, bool trackedOnly)
        {
            into.Clear();
            foreach (var pair in progress)
            {
                if (pair.Value.status != QuestStatus.Active) continue;
                if (trackedOnly && pair.Key != TrackedQuestId) continue;
                var definition = FindDefinition(pair.Key);
                if (definition == null) continue;
                int current = CurrentIndex(definition, pair.Value);
                for (int i = 0; i < definition.Objectives.Count; i++)
                {
                    var o = definition.Objectives[i];
                    if (o == null || !o.ShowOnMap || string.IsNullOrEmpty(o.MapMarkerId)) continue;
                    if (FindObjectiveProgress(pair.Value, o.Id)?.progress >= o.RequiredCount) continue;
                    if (definition.Order == ObjectiveOrder.Sequential && i != current) continue;
                    QuestMarkerAnchor.TryGetPosition(o.MapMarkerId, out Vector3 pos, out bool found);
                    into.Add(new QuestMapMarker
                    {
                        questId = pair.Key, objectiveId = o.Id, markerId = o.MapMarkerId,
                        label = o.Description, position = pos, hasPosition = found,
                        isTracked = pair.Key == TrackedQuestId
                    });
                }
            }
        }

        // ------------------------------------------------------------------ internals

        static void RunActions(IReadOnlyList<NPCAction> actions)
        {
            if (actions != null && actions.Count > 0) NPCActionRunner.Run(actions, null);
        }

        void ClearTrackingIf(string questId)
        {
            if (TrackedQuestId != questId) return;
            TrackedQuestId = null;
            TrackedObjectiveChanged?.Invoke();
        }

        static int CurrentIndex(QuestDefinition definition, QuestProgressData data)
        {
            int firstOptional = -1;
            for (int i = 0; i < definition.Objectives.Count; i++)
            {
                var o = definition.Objectives[i];
                if (o == null) continue;
                var op = FindObjectiveProgress(data, o.Id);
                if (op == null || op.progress >= o.RequiredCount) continue;
                if (!o.Optional || definition.Order == ObjectiveOrder.Sequential) return i;
                if (firstOptional < 0) firstOptional = i;
            }
            return firstOptional;
        }

        static QuestProgressData CreateProgress(QuestDefinition definition, QuestStatus status)
        {
            var data = new QuestProgressData { questId = definition.Id, status = status };
            foreach (var objective in definition.Objectives)
                if (objective != null) data.objectives.Add(new QuestObjectiveProgress { objectiveId = objective.Id });
            return data;
        }

        static QuestObjectiveProgress FindObjectiveProgress(QuestProgressData data, string objectiveId)
        {
            if (data.objectives == null) return null;
            for (int i = 0; i < data.objectives.Count; i++)
                if (data.objectives[i].objectiveId == objectiveId) return data.objectives[i];
            return null;
        }

        static bool AllObjectivesComplete(QuestDefinition definition, QuestProgressData data)
        {
            bool anyRequired = false;
            foreach (var objective in definition.Objectives)
            {
                if (objective == null || objective.Optional) continue;
                anyRequired = true;
                var objectiveProgress = FindObjectiveProgress(data, objective.Id);
                if (objectiveProgress == null || objectiveProgress.progress < objective.RequiredCount) return false;
            }
            return anyRequired;
        }

        // ------------------------------------------------------------------ save / load

        void SaveProgress()
        {
            WorldState.SetString(SaveKey, JsonUtility.ToJson(CreateSaveData()));
        }

        void OnLoaded(SaveData data)
        {
            RestoreProgress(WorldState.GetString(SaveKey));
        }

        void OnSceneLoadFinished(string sceneName)
        {
            if (!UIManager.IsMenuScene) return;
            progress.Clear();
            TrackedQuestId = null;
            WorldState.Remove(SaveKey);
            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
        }

        QuestProgressSaveData CreateSaveData()
        {
            var saveData = new QuestProgressSaveData { trackedQuestId = TrackedQuestId };
            foreach (var item in progress.Values) saveData.quests.Add(item);
            return saveData;
        }

        void RestoreProgress(string json)
        {
            progress.Clear();
            TrackedQuestId = null;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var saveData = JsonUtility.FromJson<QuestProgressSaveData>(json);
                    if (saveData != null && saveData.quests != null)
                    {
                        foreach (var item in saveData.quests)
                        {
                            if (item == null || string.IsNullOrEmpty(item.questId)) continue;
                            if (item.objectives == null) item.objectives = new List<QuestObjectiveProgress>();
                            progress[item.questId] = item;
                        }
                        if (!string.IsNullOrEmpty(saveData.trackedQuestId) &&
                            progress.TryGetValue(saveData.trackedQuestId, out var tracked) && tracked.status == QuestStatus.Active)
                            TrackedQuestId = saveData.trackedQuestId;
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[Quests] Could not restore quest progress: {exception.Message}");
                }
            }

            Changed?.Invoke();
            TrackedObjectiveChanged?.Invoke();
        }
    }
}
#endif
