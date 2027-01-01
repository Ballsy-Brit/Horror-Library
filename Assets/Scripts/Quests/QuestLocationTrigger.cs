#if !UNITY_EDITOR_ONLY_COMPILATION
using MyGame.Player;

using System.Collections.Generic;
using MyGame.Saving;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace MyGame.Quests
{
    /// <summary>
    /// Walk into an area: show its title card ('CHAPTER 1 / LOBBY' + music), report a VisitLocation objective,
    /// and/or run quest actions. Needs a trigger Collider.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class QuestLocationTrigger : MonoBehaviour
    {
        [Header("Area")]
        [Tooltip("Reported as a Visit Location objective (blank = don't report).")]
        [SerializeField] private string locationId;
        [Tooltip("Title shown on entering. Layers, timing and music are all set on the card asset.")]
        [FormerlySerializedAs("introduction")]
        [SerializeField] private TitleCard titleCard;

        [Header("Repeat")]
        [SerializeField] private bool triggerOnce = true;
        [Tooltip("Remember it in the save, so loading a save doesn't replay the title. Needs triggerOnce.")]
        [SerializeField] private bool rememberInSave = true;
        [Tooltip("Optional unique key. Blank = built from this object's SaveId.")]
        [SerializeField] private string customSaveKey;

        [Header("Extras (optional)")]
        [SerializeField] private List<QuestAction> questActions = new List<QuestAction>();
        [SerializeField] private UnityEvent onEntered;

        bool hasTriggered;
        string SaveKey => string.IsNullOrWhiteSpace(customSaveKey) ? "area:" + SaveId.For(this) : customSaveKey;

        void Reset()
        {
            var trigger = GetComponent<Collider>();
            if (trigger != null) trigger.isTrigger = true;
        }

        void Start()
        {
            if (triggerOnce && rememberInSave && WorldState.HasFlag(SaveKey)) hasTriggered = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (hasTriggered || other.GetComponentInParent<PlayerInventory>() == null) return;
            EnterLocation();
        }

        /// <summary>Public so a ModularEventTrigger or UnityEvent can fire it too.</summary>
        public void EnterLocation()
        {
            if (hasTriggered) return;
            hasTriggered = triggerOnce;
            if (triggerOnce && rememberInSave) WorldState.SetFlag(SaveKey);

            if (!string.IsNullOrEmpty(locationId))
                QuestManager.Instance?.ReportObjective(QuestObjectiveType.VisitLocation, locationId);

            if (titleCard != null) QuestPresentation.Instance?.PlayCard(titleCard);

            foreach (var action in questActions) action?.Execute();
            onEntered?.Invoke();
        }
    }
}
#endif
