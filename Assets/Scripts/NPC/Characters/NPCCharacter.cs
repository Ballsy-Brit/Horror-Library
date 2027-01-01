using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using MyGame.Interaction;
using MyGame.Player;

namespace MyGame.NPC
{
    /// <summary>
    /// The one component an NPC needs for dialogue. Replaces the old DialogueInteractable.
    ///
    /// - Holds many DialogueEntries (from an optional NPCProfile plus optional scene-local entries).
    /// - On interact, picks the best eligible entry (enabled, not consumed, conditions pass, highest priority).
    /// - Runs each entry's actions at start / complete / interrupted (give or take items, flags, events, ...).
    ///   Actions that must happen MID-conversation live on the individual DialogueLine instead.
    /// - Can be changed at runtime through the public API so story events can give a character new things to say.
    ///
    /// Setup: add this component (the Interactable layer is set automatically), assign a profile. Done.
    /// IMPORTANT: it must sit on the same GameObject as the Collider the player's interaction ray hits,
    /// because PlayerInteraction calls GetComponent&lt;IInteractable&gt; on that collider's object.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class NPCCharacter : MonoBehaviour, IInteractable
    {
        public const string LegacyOverrideEntryId = "__sequence_override";

        [Header("Character")]
        [Tooltip("Shared data for this character (ID, name, authored entries and barks). Optional if you only use scene entries.")]
        [SerializeField] private NPCProfile profile;
        [Tooltip("Only needed when there is no profile. Must be unique in the scene.")]
        [SerializeField] private string characterIdOverride;
        [Tooltip("Head/face transform the camera focuses on. Empty = this transform.")]
        [SerializeField] private Transform speaksFromTransform;

        [Header("Scene-Local Entries (optional)")]
        [Tooltip("Entries specific to this scene instance. Added after the profile's entries.")]
        [SerializeField] private List<NPCEntry> sceneEntries = new List<NPCEntry>();

        [Header("Interaction")]
        [SerializeField] private bool preventWhenDialogueActive = true;
        [Tooltip("If nothing is eligible, return an empty prompt so the interact UI shows nothing.")]
        [SerializeField] private bool emptyPromptWhenNoDialogue = true;

        // ---------- Runtime state ----------

        private class RuntimeEntry
        {
            public NPCEntry Definition;
            public bool Enabled;
            public bool Consumed;
            public RuntimeEntry(NPCEntry def) { Definition = def; Enabled = def.StartsEnabled; }
        }

        private readonly List<RuntimeEntry> entries = new List<RuntimeEntry>();
        private bool built;

        private RuntimeEntry activeEntry;
        private bool isStarting;
        private bool subscribedToManager;

        /// <summary>The character whose entry is currently playing (null if none / dialogue started another way).
        /// Line actions with a blank target use this.</summary>
        public static NPCCharacter ActiveSpeaker { get; private set; }

        // ---------- Registry ----------

        private static readonly Dictionary<string, NPCCharacter> registry = new Dictionary<string, NPCCharacter>();

        public static bool TryGet(string characterId, out NPCCharacter character)
            => registry.TryGetValue(characterId ?? string.Empty, out character);

        // ---------- Events ----------

        public event Action<NPCEntry> OnEntryStarted;
        public event Action<NPCEntry> OnEntryCompleted;
        public event Action<NPCEntry> OnEntryInterrupted;
        /// <summary>Raised when the set of eligible entries may have changed.</summary>
        public event Action OnEntriesChanged;

        public static event Action<NPCCharacter, NPCEntry> OnAnyEntryStarted;
        public static event Action<NPCCharacter, NPCEntry> OnAnyEntryCompleted;
        public static event Action<NPCCharacter, NPCEntry> OnAnyEntryInterrupted;

        // ---------- Properties ----------

        public string CharacterId
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(characterIdOverride)) return characterIdOverride;
                if (profile != null && !string.IsNullOrWhiteSpace(profile.CharacterId)) return profile.CharacterId;
                return gameObject.name;
            }
        }

        public string DisplayName => profile != null ? profile.DisplayName : gameObject.name;
        public NPCProfile Profile => profile;
        public Transform SpeaksFromTransform => speaksFromTransform != null ? speaksFromTransform : transform;
        public bool IsSpeaking => activeEntry != null;

        // ---------- Unity ----------

        private void Awake() => EnsureBuilt();

        private void OnEnable()
        {
            EnsureBuilt();
            string id = CharacterId;
            if (registry.TryGetValue(id, out var existing) && existing != null && existing != this)
                Debug.LogWarning($"[NPCCharacter] Duplicate character ID '{id}' on '{name}' and '{existing.name}'. Lookups will use the latest.", this);
            registry[id] = this;
        }

        private void OnDisable()
        {
            string id = CharacterId;
            if (registry.TryGetValue(id, out var existing) && existing == this)
                registry.Remove(id);

            ClearActive();
        }

        private void Reset()
        {
            int layer = LayerMask.NameToLayer("Interactable");
            if (layer >= 0) gameObject.layer = layer;
        }

        // ---------- IInteractable ----------

        public string GetInteractPrompt()
        {
            EnsureBuilt();
            RuntimeEntry best = SelectBestEntry();

            if (best == null)
                return emptyPromptWhenNoDialogue ? string.Empty : DefaultPrompt();

            string overridePrompt = best.Definition.PromptOverride;
            return !string.IsNullOrEmpty(overridePrompt) ? overridePrompt : DefaultPrompt();
        }

        public bool OnInteract(PlayerInventory inventory)
        {
            EnsureBuilt();
            return TryStartDialogue();
        }

        private string DefaultPrompt()
            => profile != null && !string.IsNullOrEmpty(profile.DefaultPrompt) ? profile.DefaultPrompt : "[E] Talk";

        // ---------- Starting dialogue ----------

        /// <summary>Plays the best eligible entry. Also callable from code/events.</summary>
        public bool TryStartDialogue()
        {
            EnsureBuilt();

            var manager = DialogueManager.Instance;
            if (manager == null)
            {
                Debug.LogError("[NPCCharacter] No DialogueManager in scene.", this);
                return false;
            }

            if (preventWhenDialogueActive && manager.IsDialogueActive)
                return false;

            RuntimeEntry entry = SelectBestEntry();
            return entry != null && StartEntry(entry);
        }

        /// <summary>Plays a specific entry by ID, ignoring priority. Must still be enabled and have a sequence.</summary>
        public bool TryStartEntry(string entryId, bool ignoreConditions = false)
        {
            EnsureBuilt();
            var manager = DialogueManager.Instance;
            if (manager == null) return false;
            if (preventWhenDialogueActive && manager.IsDialogueActive) return false;

            RuntimeEntry entry = Find(entryId);
            if (entry == null || !entry.Enabled || entry.Definition.Sequence == null) return false;
            if (entry.Definition.RepeatMode == NPCRepeatMode.Once && entry.Consumed) return false;
            if (!ignoreConditions && !entry.Definition.ConditionsMet()) return false;

            return StartEntry(entry);
        }

        private bool StartEntry(RuntimeEntry entry)
        {
            // Subscribe BEFORE starting so we receive OnDialogueStarted (which runs this entry's start
            // actions in the right order, before the first line's actions). 'isStarting' makes us ignore
            // the interrupt that fires when this call cuts off someone else's dialogue.
            activeEntry = entry;
            ActiveSpeaker = this;
            isStarting = true;
            Subscribe();

            bool started = DialogueManager.Instance.StartDialogue(entry.Definition.Sequence);
            isStarting = false;

            if (!started)
            {
                ClearActive();
                return false;
            }

            CameraFocusController.Instance?.FocusOnNPC(SpeaksFromTransform);
            return true;
        }

        // ---------- Manager callbacks ----------

        private void Subscribe()
        {
            if (subscribedToManager || DialogueManager.Instance == null) return;
            DialogueManager.Instance.OnDialogueStarted += HandleStarted;
            DialogueManager.Instance.OnDialogueCompleted += HandleCompleted;
            DialogueManager.Instance.OnDialogueInterrupted += HandleInterrupted;
            subscribedToManager = true;
        }

        private void Unsubscribe()
        {
            if (!subscribedToManager) return;
            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.OnDialogueStarted -= HandleStarted;
                DialogueManager.Instance.OnDialogueCompleted -= HandleCompleted;
                DialogueManager.Instance.OnDialogueInterrupted -= HandleInterrupted;
            }
            subscribedToManager = false;
        }

        private void ClearActive()
        {
            Unsubscribe();
            activeEntry = null;
            isStarting = false;
            if (ActiveSpeaker == this) ActiveSpeaker = null;
        }

        private void HandleStarted(DialogueSequence sequence)
        {
            if (!isStarting || activeEntry == null || sequence != activeEntry.Definition.Sequence) return;

            NPCEntry def = activeEntry.Definition;

            if (def.ConsumeOn == NPCConsumeOn.Started)
                activeEntry.Consumed = true;

            NPCActionRunner.Run(def.OnStartActions, this);
            def.OnStarted?.Invoke();
            OnEntryStarted?.Invoke(def);
            OnAnyEntryStarted?.Invoke(this, def);
        }

        private void HandleCompleted(DialogueSequence sequence)
        {
            if (isStarting || activeEntry == null || sequence != activeEntry.Definition.Sequence) return;

            RuntimeEntry finished = activeEntry;
            ClearActive();

            if (finished.Definition.ConsumeOn == NPCConsumeOn.Completed)
                finished.Consumed = true;

            // Actions are already deferred a frame by NPCActionRunner. The UnityEvents / C# events are
            // deferred too, for the same reason: DialogueManager sets its state to Inactive right AFTER this
            // event returns, so anything that immediately started a new dialogue would be overwritten.
            if (isActiveAndEnabled) StartCoroutine(RunCompletionNextFrame(finished));
            else RunCompletionOutcomes(finished);
        }

        private IEnumerator RunCompletionNextFrame(RuntimeEntry finished)
        {
            yield return null;
            RunCompletionOutcomes(finished);
        }

        private void RunCompletionOutcomes(RuntimeEntry finished)
        {
            NPCEntry def = finished.Definition;

            NPCActionRunner.Run(def.OnCompleteActions, this);
            def.OnCompleted?.Invoke();
            OnEntryCompleted?.Invoke(def);
            OnAnyEntryCompleted?.Invoke(this, def);

            if (def.RepeatMode == NPCRepeatMode.Once) OnEntriesChanged?.Invoke();
        }

        private void HandleInterrupted(DialogueSequence sequence, int lineIndex)
        {
            if (isStarting || activeEntry == null || sequence != activeEntry.Definition.Sequence) return;

            NPCEntry def = activeEntry.Definition;
            ClearActive();

            NPCActionRunner.Run(def.OnInterruptedActions, this);
            def.OnInterrupted?.Invoke();
            OnEntryInterrupted?.Invoke(def);
            OnAnyEntryInterrupted?.Invoke(this, def);
        }

        // ---------- Selection ----------

        private RuntimeEntry SelectBestEntry()
        {
            RuntimeEntry best = null;
            for (int i = 0; i < entries.Count; i++)
            {
                RuntimeEntry e = entries[i];
                if (!IsEligible(e)) continue;
                // >= so that later (more recently added) entries win ties.
                if (best == null || e.Definition.Priority >= best.Definition.Priority)
                    best = e;
            }
            return best;
        }

        private static bool IsEligible(RuntimeEntry e)
        {
            if (!e.Enabled) return false;
            if (e.Definition.Sequence == null) return false;
            if (e.Definition.RepeatMode == NPCRepeatMode.Once && e.Consumed) return false;
            return e.Definition.ConditionsMet();
        }

        private RuntimeEntry Find(string entryId)
        {
            if (string.IsNullOrEmpty(entryId)) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Definition.EntryId == entryId) return entries[i];
            return null;
        }

        // ---------- Build ----------

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;

            entries.Clear();
            if (profile != null)
                foreach (var def in profile.Entries)
                    if (def != null) entries.Add(new RuntimeEntry(def));

            foreach (var def in sceneEntries)
                if (def != null) entries.Add(new RuntimeEntry(def));

            var seen = new HashSet<string>();
            foreach (var e in entries)
                if (!seen.Add(e.Definition.EntryId))
                    Debug.LogWarning($"[NPCCharacter] '{name}' has duplicate entry ID '{e.Definition.EntryId}'. Lookups use the first match.", this);
        }

        // ================= Public runtime API =================

        public bool HasAvailableDialogue { get { EnsureBuilt(); return SelectBestEntry() != null; } }
        public bool HasEntry(string entryId) { EnsureBuilt(); return Find(entryId) != null; }
        public bool IsEntryEnabled(string entryId) { EnsureBuilt(); return Find(entryId)?.Enabled ?? false; }
        public bool IsEntryConsumed(string entryId) { EnsureBuilt(); return Find(entryId)?.Consumed ?? false; }

        /// <summary>
        /// Adds an entry at runtime (replaces one with the same ID, resetting its state). Runtime-added entries
        /// aren't part of CaptureState(); prefer authoring entries in the profile with startsEnabled = false.
        /// </summary>
        public void AddEntry(NPCEntry entry)
        {
            if (entry == null) return;
            EnsureBuilt();
            entry.EnsureId();

            var runtime = new RuntimeEntry(entry);
            int existing = entries.FindIndex(e => e.Definition.EntryId == entry.EntryId);
            if (existing >= 0) entries[existing] = runtime;
            else entries.Add(runtime);

            OnEntriesChanged?.Invoke();
        }

        public void AddEntry(string entryId, DialogueSequence sequence, int priority = 0,
                             NPCRepeatMode repeatMode = NPCRepeatMode.Repeatable,
                             params NPCCondition[] conditions)
            => AddEntry(new NPCEntry(entryId, sequence, priority, repeatMode, conditions));

        public bool RemoveEntry(string entryId)
        {
            EnsureBuilt();
            int index = entries.FindIndex(e => e.Definition.EntryId == entryId);
            if (index < 0) return false;
            entries.RemoveAt(index);
            OnEntriesChanged?.Invoke();
            return true;
        }

        public bool SetEntryEnabled(string entryId, bool enabled)
        {
            EnsureBuilt();
            RuntimeEntry e = Find(entryId);
            if (e == null)
            {
                Debug.LogWarning($"[NPCCharacter] '{name}': no entry '{entryId}' to {(enabled ? "enable" : "disable")}.", this);
                return false;
            }
            e.Enabled = enabled;
            OnEntriesChanged?.Invoke();
            return true;
        }

        public bool ResetEntry(string entryId)
        {
            EnsureBuilt();
            RuntimeEntry e = Find(entryId);
            if (e == null) return false;
            e.Consumed = false;
            OnEntriesChanged?.Invoke();
            return true;
        }

        public void ResetAllEntries()
        {
            EnsureBuilt();
            foreach (var e in entries) { e.Consumed = false; e.Enabled = e.Definition.StartsEnabled; }
            OnEntriesChanged?.Invoke();
        }

        /// <summary>
        /// Drop-in for the old NPCInteractable.SetDialogueSequence() so existing ChangeDialogueSequence
        /// event actions keep working. Makes the sequence this character's top-priority line until replaced or
        /// cleared (null). Prefer conditions + enabled entries for new content.
        /// </summary>
        public void SetDialogueSequence(DialogueSequence newSequence, bool resetUsedState = false)
        {
            EnsureBuilt();

            if (newSequence == null)
            {
                RemoveEntry(LegacyOverrideEntryId);
                return;
            }

            AddEntry(new NPCEntry(LegacyOverrideEntryId, newSequence, int.MaxValue));
        }

        // ---------- Save / load ----------

        [Serializable]
        public class EntryState
        {
            public string entryId;
            public bool enabled;
            public bool consumed;
        }

        [Serializable]
        public class CharacterState
        {
            public string characterId;
            public List<EntryState> entries = new List<EntryState>();
        }

        public CharacterState CaptureState()
        {
            EnsureBuilt();
            var state = new CharacterState { characterId = CharacterId };
            foreach (var e in entries)
                state.entries.Add(new EntryState { entryId = e.Definition.EntryId, enabled = e.Enabled, consumed = e.Consumed });
            return state;
        }

        public void RestoreState(CharacterState state)
        {
            if (state == null) return;
            EnsureBuilt();
            foreach (var s in state.entries)
            {
                RuntimeEntry e = Find(s.entryId);
                if (e == null) continue;
                e.Enabled = s.enabled;
                e.Consumed = s.consumed;
            }
            OnEntriesChanged?.Invoke();
        }

        // ---------- Debug ----------

        [ContextMenu("Debug: Log Entry Eligibility")]
        private void DebugLogEligibility()
        {
            EnsureBuilt();
            var sb = new StringBuilder($"[NPCCharacter] '{CharacterId}' entries:\n");
            RuntimeEntry best = SelectBestEntry();
            foreach (var e in entries)
            {
                var d = e.Definition;
                sb.Append(e == best ? " >> " : "    ")
                  .Append($"{d.EntryId} (p{d.Priority}) enabled={e.Enabled} consumed={e.Consumed} seq={(d.Sequence != null ? d.Sequence.name : "NONE")} conditions=");
                if (d.Conditions.Count == 0) sb.Append("none");
                else foreach (var c in d.Conditions) sb.Append($"[{c}{(c.Evaluate() ? " OK" : " FAIL")}] ");
                sb.AppendLine();
            }
            Debug.Log(sb.ToString(), this);
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (var e in sceneEntries) e?.EnsureId();

            int interactable = LayerMask.NameToLayer("Interactable");
            if (interactable >= 0 && gameObject.layer != interactable)
                Debug.LogWarning($"[NPCCharacter] '{name}' is not on the 'Interactable' layer. Interaction may not work.", this);
        }
    #endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            registry.Clear();
            ActiveSpeaker = null;
            OnAnyEntryStarted = null;
            OnAnyEntryCompleted = null;
            OnAnyEntryInterrupted = null;
        }
    }
}
