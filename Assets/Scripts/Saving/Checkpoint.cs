using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;
using MyGame.Quests;
using MyGame.UI;
using MyGame.Events;
using MyGame.Player;

namespace MyGame.Saving
{
    /// <summary>
    /// Writes the single autosave slot. Can be reached three ways:
    ///   1. the player walks into its trigger collider (Save On Player Enter),
    ///   2. a ModularEventTrigger / UnityEvent / any script calls Trigger()  (story beats, finished puzzles...),
    ///   3. both.
    /// It can also fire a ModularEventTrigger and a UnityEvent when reached.
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        [Header("Save")]
        [Tooltip("Shown in the autosave slot, e.g. 'Hallway'. Empty = the scene's label from the SaveConfig.")]
        [SerializeField] private string locationName = "";
        [Tooltip("Optional. If set, the player is saved standing here (position + facing).")]
        [SerializeField] private Transform respawnPoint;
        [Tooltip("Only the first time. Remembered in the save, so reloading and walking through again does NOT overwrite the autosave with older progress.")]
        [SerializeField] private bool oneShot = true;

        [Header("Activation")]
        [Tooltip("Needs a Collider with 'Is Trigger' on this object. Leave OFF for story checkpoints that are fired by an event instead.")]
        [SerializeField] private bool saveOnPlayerEnter = true;

        [Header("Events (optional)")]
        [Tooltip("A GameObject with a ModularEventTrigger. Fired when this checkpoint is reached.")]
        [SerializeField] private ModularEventTrigger onReachedTrigger;
        [Tooltip("ON: fire the trigger first, so what it changes is part of the save. OFF: save first, then fire.")]
        [SerializeField] private bool fireTriggerBeforeSave = true;
        [SerializeField] private UnityEvent onCheckpointReached;

        [Header("Quests (optional)")]
        [Tooltip("Quest actions run when this checkpoint is reached (report a Checkpoint objective, complete a quest, offer the next one...).")]
        [SerializeField] private List<QuestAction> questActions = new List<QuestAction>();

        private string Key => "checkpoint:" + SaveId.For(this);

        private void OnTriggerEnter(Collider other)
        {
            if (!saveOnPlayerEnter) return;
            if (other.GetComponentInParent<PlayerInventory>() == null) return;   // only the player
            Trigger();
        }

        /// <summary>Public on purpose: wire it from a ModularEventTrigger action, a UnityEvent or code.</summary>
        public void Trigger()
        {
            if (!UIManager.IsReady || UIManager.IsLoading || UIManager.IsMenuScene) return;
            if (oneShot && WorldState.HasFlag(Key)) return;

            if (fireTriggerBeforeSave) FireEvents();

            WorldState.SetFlag(Key);   // set BEFORE saving so the save itself remembers it
            var ctx = new SaveContext { location = locationName, checkpointId = SaveId.For(this), spawn = respawnPoint };
            if (!SaveManager.Autosave(ctx))
            {
                WorldState.SetFlag(Key, false);   // failed: allow another try
                return;
            }

            if (!fireTriggerBeforeSave) FireEvents();
        }

        private void FireEvents()
        {
            if (onReachedTrigger != null) onReachedTrigger.TryActivate();
            onCheckpointReached?.Invoke();
            for (int i = 0; i < questActions.Count; i++) questActions[i]?.Execute();
        }
    }
}
