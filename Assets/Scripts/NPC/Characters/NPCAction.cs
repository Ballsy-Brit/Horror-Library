using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MyGame.Quests;
using MyGame.Events;
using MyGame.Player;

namespace MyGame.NPC
{
    public enum NPCActionType
    {
        // ---- Items (player inventory) ----
        GiveItem = 0,           // character gives item to the player
        TakeItem = 1,           // character takes item from the player

        // ---- Story flags ----
        SetFlag = 2,
        IncrementFlag = 3,
        ClearFlag = 4,

        // ---- Events ----
        RaiseEvent = 5,         // string ID through NPCEventRelay (see NPCEventListener)

        // ---- Dialogue entries ----
        EnableEntry = 6,
        DisableEntry = 7,
        ResetEntry = 8,
        StartDialogue = 9,      // make a character start talking (entry ID optional)

        // ---- Barks ----
        Bark = 10,              // make an NPC bark now (entry ID optional)
        EnableBarkEntry = 11,
        DisableBarkEntry = 12,

        // ---- Quests ----
        /// <summary>Offer / accept / complete / fail / track a quest, report an objective, show a title card... (see QuestAction).</summary>
        Quest = 13
    }

    /// <summary>When, within a single dialogue line, a line action runs.</summary>
    public enum DialogueActionTiming
    {
        /// <summary>The moment the line appears.</summary>
        LineStart = 0,
        /// <summary>When the line's text has finished typing (or the player skipped the typing).</summary>
        TextComplete = 1,
        /// <summary>When the player advances past the line. Not run if they exit mid-line.</summary>
        LineEnd = 2
    }

    /// <summary>
    /// One thing that happens: give/take an item, change a flag, fire an event, change what a
    /// character says, make someone bark...
    ///
    /// The same class is used everywhere, so it behaves identically whether it sits on a dialogue
    /// line, on a dialogue entry (start / complete / interrupted), or inside a ModularEventTrigger
    /// sequence (EventSequenceItem > RunNPCAction).
    ///
    /// 'Target Character Id' is blank = "the character who is speaking / this entry belongs to".
    /// In a ModularEventTrigger there's no speaker, so either assign the character on the sequence item
    /// or fill the ID.
    /// </summary>
    [Serializable]
    public class NPCAction
    {
        [SerializeField] private NPCActionType type = NPCActionType.GiveItem;
        [Tooltip("Seconds to wait before this action runs (actions in a list run in order).")]
        [SerializeField, Min(0f)] private float delay = 0f;

        [Header("Item")]
        [SerializeField] private ItemData item;
        [Tooltip("Uses given with the item (-1 = infinite). Same meaning as PlayerInventory.AddItem.")]
        [SerializeField] private int amount = 1;
        [Tooltip("Optional event ID raised if the transfer fails (inventory full when giving, player doesn't have it when taking).")]
        [SerializeField] private string failEventId;

        [Header("Flag / Event")]
        [SerializeField] private string key;
        [SerializeField] private int value = 1;
        [SerializeField] private string eventId;

        [Header("Target")]
        [Tooltip("Blank = the speaking character (or this entry's character). Otherwise the Character Id of any character in the scene.")]
        [SerializeField] private string targetCharacterId;
        [Tooltip("Dialogue entry ID or bark entry ID, depending on the action type.")]
        [SerializeField] private string entryId;

        [Header("Quest")]
        [SerializeField] private QuestAction questAction = new QuestAction();

        public NPCActionType Type => type;
        public float Delay => delay;
        public ItemData Item => item;
        public int Amount => amount;
        public string Key => key;
        public int Value => value;
        public string EventId => eventId;
        public string TargetCharacterId => targetCharacterId;
        public string EntryId => entryId;
        public QuestAction QuestAction => questAction;

        /// <summary>Raised after an item actually moved. (item, wasGivenToPlayer, characterContext). Hook your HUD toast here.</summary>
        public static event Action<ItemData, bool, NPCCharacter> OnItemTransferred;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => OnItemTransferred = null;

        // ---------- Code-side factories ----------

        public static NPCAction GiveItem(ItemData item, int uses = 1)
            => new NPCAction { type = NPCActionType.GiveItem, item = item, amount = uses };

        public static NPCAction TakeItem(ItemData item)
            => new NPCAction { type = NPCActionType.TakeItem, item = item };

        public static NPCAction SetFlag(string key, int value = 1)
            => new NPCAction { type = NPCActionType.SetFlag, key = key, value = value };

        public static NPCAction Quest(QuestAction action)
            => new NPCAction { type = NPCActionType.Quest, questAction = action };

        public static NPCAction RaiseEvent(string eventId)
            => new NPCAction { type = NPCActionType.RaiseEvent, eventId = eventId };

        // ---------- Execution ----------

        /// <summary>
        /// Runs the action immediately (ignores Delay). Prefer NPCActionRunner.Run(...), which
        /// honours Delay and defers by a frame so actions can safely start other dialogues.
        /// </summary>
        public void Execute(NPCCharacter context)
        {
            switch (type)
            {
                case NPCActionType.GiveItem:        DoGive(context); break;
                case NPCActionType.TakeItem:        DoTake(context); break;

                case NPCActionType.SetFlag:         NPCFlags.Set(key, value); break;
                case NPCActionType.IncrementFlag:   NPCFlags.Increment(key, value); break;
                case NPCActionType.ClearFlag:       NPCFlags.Clear(key); break;

                case NPCActionType.RaiseEvent:      NPCEventRelay.Raise(eventId, context); break;

                case NPCActionType.EnableEntry:     ResolveCharacter(context)?.SetEntryEnabled(entryId, true); break;
                case NPCActionType.DisableEntry:    ResolveCharacter(context)?.SetEntryEnabled(entryId, false); break;
                case NPCActionType.ResetEntry:      ResolveCharacter(context)?.ResetEntry(entryId); break;
                case NPCActionType.StartDialogue:   DoStartDialogue(context); break;

                case NPCActionType.Bark:            ResolveBarker(context)?.Bark(string.IsNullOrEmpty(entryId) ? null : entryId); break;
                case NPCActionType.EnableBarkEntry: ResolveBarker(context)?.SetEntryEnabled(entryId, true); break;
                case NPCActionType.DisableBarkEntry:ResolveBarker(context)?.SetEntryEnabled(entryId, false); break;

                case NPCActionType.Quest:               questAction?.Execute(); break;
            }
        }

        private void DoGive(NPCCharacter context)
        {
            PlayerInventory inventory = PlayerInventory.Instance;
            if (item == null || inventory == null)
            {
                Debug.LogWarning("[NPCAction] GiveItem needs an ItemData and a PlayerInventory in the scene.");
                NPCEventRelay.Raise(failEventId, context);
                return;
            }

            if (inventory.AddItem(item, amount))
                OnItemTransferred?.Invoke(item, true, context);
            else
                NPCEventRelay.Raise(failEventId, context); // inventory full
        }

        private void DoTake(NPCCharacter context)
        {
            PlayerInventory inventory = PlayerInventory.Instance;
            if (item == null || inventory == null)
            {
                Debug.LogWarning("[NPCAction] TakeItem needs an ItemData and a PlayerInventory in the scene.");
                NPCEventRelay.Raise(failEventId, context);
                return;
            }

            if (inventory.RemoveItem(item.DisplayName))
                OnItemTransferred?.Invoke(item, false, context);
            else
                NPCEventRelay.Raise(failEventId, context); // player doesn't have it
        }

        private void DoStartDialogue(NPCCharacter context)
        {
            NPCCharacter target = ResolveCharacter(context);
            if (target == null) return;

            if (string.IsNullOrEmpty(entryId)) target.TryStartDialogue();
            else target.TryStartEntry(entryId);
        }

        private NPCCharacter ResolveCharacter(NPCCharacter context)
        {
            if (!string.IsNullOrEmpty(targetCharacterId))
            {
                if (NPCCharacter.TryGet(targetCharacterId, out NPCCharacter found)) return found;
                Debug.LogWarning($"[NPCAction] {type}: no active character with ID '{targetCharacterId}'.");
                return null;
            }

            if (context != null) return context;

            Debug.LogWarning($"[NPCAction] {type}: no target. Fill 'Target Character Id' (or assign the character on the event item).");
            return null;
        }

        private NPCBarker ResolveBarker(NPCCharacter context)
        {
            if (!string.IsNullOrEmpty(targetCharacterId))
            {
                if (NPCBarker.TryGet(targetCharacterId, out NPCBarker found)) return found;
                Debug.LogWarning($"[NPCAction] {type}: no active barker with ID '{targetCharacterId}'.");
                return null;
            }

            if (context != null)
            {
                NPCBarker own = context.GetComponent<NPCBarker>();
                if (own != null) return own;
            }

            Debug.LogWarning($"[NPCAction] {type}: no barker target. Fill 'Target Character Id'.");
            return null;
        }
    }

    /// <summary>A NPCAction attached to a specific moment of a dialogue line.</summary>
    [Serializable]
    public class DialogueLineAction
    {
        [SerializeField] private DialogueActionTiming timing = DialogueActionTiming.LineEnd;
        [SerializeField] private NPCAction action = new NPCAction();

        public DialogueActionTiming Timing => timing;
        public NPCAction Action => action;
    }

    /// <summary>
    /// Runs lists of DialogueActions in order, honouring each action's Delay. Everything is deferred by one
    /// frame: DialogueManager fires its events from inside its own state transitions, so an action that
    /// started another dialogue synchronously would have its state overwritten when the first call unwinds.
    /// Runs on SequenceCoroutineRunner so it survives the NPC being disabled mid-conversation.
    /// </summary>
    public static class NPCActionRunner
    {
        public static void Run(IReadOnlyList<NPCAction> actions, NPCCharacter context)
        {
            RunAndGetCompletion(actions, context);
        }

        public static Coroutine RunAndGetCompletion(IReadOnlyList<NPCAction> actions, NPCCharacter context)
        {
            if (actions == null || actions.Count == 0) return null;

            var copy = new List<NPCAction>(actions.Count);
            for (int i = 0; i < actions.Count; i++)
                if (actions[i] != null) copy.Add(actions[i]);

            return copy.Count > 0
                ? SequenceCoroutineRunner.Instance.StartCoroutine(RunRoutine(copy, context))
                : null;
        }

        public static void Run(NPCAction action, NPCCharacter context)
        {
            RunAndGetCompletion(action, context);
        }

        public static Coroutine RunAndGetCompletion(NPCAction action, NPCCharacter context)
        {
            if (action == null) return null;
            return SequenceCoroutineRunner.Instance.StartCoroutine(RunRoutine(new List<NPCAction> { action }, context));
        }

        /// <summary>Called by DialogueManager. Runs the line's actions that match the given timing.</summary>
        public static void RunLineActions(DialogueLine line, DialogueActionTiming timing)
        {
            IReadOnlyList<DialogueLineAction> all = line.LineActions;
            if (all == null || all.Count == 0) return;

            List<NPCAction> matching = null;
            for (int i = 0; i < all.Count; i++)
            {
                DialogueLineAction la = all[i];
                if (la == null || la.Action == null || la.Timing != timing) continue;
                (matching ??= new List<NPCAction>()).Add(la.Action);
            }

            // The speaker is captured NOW, not when the coroutine runs, because the dialogue may have ended by then.
            if (matching != null)
                Run(matching, NPCCharacter.ActiveSpeaker);
        }

        private static IEnumerator RunRoutine(List<NPCAction> actions, NPCCharacter context)
        {
            yield return null;

            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i].Delay > 0f)
                    yield return new WaitForSeconds(actions[i].Delay);

                actions[i].Execute(context);
            }
        }
    }
}
