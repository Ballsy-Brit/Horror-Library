using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MyGame.Events
{
    /// <summary>
    /// A small, general trigger: when something happens, run Unity events and component actions.
    /// For conditions and horror-specific sequences use ModularEventTrigger.
    /// </summary>
    [AddComponentMenu("Events/Simple Event Trigger")]
    public class SimpleEventTrigger : MonoBehaviour
    {
        public enum When { TriggerVolume, OnStart, OnlyWhenCalled }

        [SerializeField, Tooltip("Trigger Volume needs a Collider with Is Trigger on. Only When Called: use Fire() from another event.")]
        private When activation = When.TriggerVolume;
        [SerializeField, Tooltip("Only objects with this tag set off the volume. Empty = anything.")]
        private string requiredTag = "Player";
        [SerializeField] private bool onlyOnce = false;
        [SerializeField, Min(0f)] private float cooldown = 0f;

        [Header("When fired / entered")]
        [SerializeField] private UnityEvent onEnter = new UnityEvent();
        [SerializeField] private List<ComponentAction> enterActions = new List<ComponentAction>();

        [Header("When leaving the volume")]
        [SerializeField] private UnityEvent onExit = new UnityEvent();
        [SerializeField] private List<ComponentAction> exitActions = new List<ComponentAction>();

        private bool used;
        private bool inside;
        private float nextAllowed;

        private void Start()
        {
            if (activation == When.OnStart) Fire();
        }

        /// <summary>Runs the enter events, respecting Only Once and Cooldown.</summary>
        public void Fire()
        {
            if (!isActiveAndEnabled || (onlyOnce && used) || Time.time < nextAllowed) return;
            used = true;
            nextAllowed = Time.time + cooldown;
            onEnter.Invoke();
            Run(enterActions);
        }

        /// <summary>Allows an Only Once trigger to fire again.</summary>
        public void ResetTrigger()
        {
            used = false;
            nextAllowed = 0f;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (activation != When.TriggerVolume || !Matches(other)) return;
            bool allowed = isActiveAndEnabled && !(onlyOnce && used) && Time.time >= nextAllowed;
            Fire();
            if (allowed) inside = true;
        }

        private void OnTriggerExit(Collider other)
        {
            // Exit only answers an enter that actually fired.
            if (!inside || !Matches(other) || !isActiveAndEnabled) return;
            inside = false;
            onExit.Invoke();
            Run(exitActions);
        }

        private bool Matches(Collider other) => string.IsNullOrEmpty(requiredTag) || other.CompareTag(requiredTag);

        private void Run(List<ComponentAction> actions)
        {
            foreach (ComponentAction action in actions)
            {
                if (action.delay > 0f) StartCoroutine(RunLater(action));
                else action.Run();
            }
        }

        private IEnumerator RunLater(ComponentAction action)
        {
            yield return new WaitForSeconds(action.delay);
            action.Run();
        }
    }
}
