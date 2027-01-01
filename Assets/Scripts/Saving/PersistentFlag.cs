using UnityEngine;
using UnityEngine.Events;

namespace MyGame.Saving
{
    /// <summary>
    /// Zero-code persistence for puzzles, levers, switches, story props.
    /// Wire your "it happened" event (a ModularEventTrigger action, a UnityEvent) to Mark().
    /// After a load, if it had happened, 'On Restored' fires once in Start() so you can put the object in its final state
    /// (open the door instantly, enable the light...). Optionally the object removes itself instead.
    /// </summary>
    public class PersistentFlag : MonoBehaviour
    {
        [Tooltip("Unique key shared with nothing else. Empty = built from this object's SaveId.")]
        [SerializeField] private string customKey = "";
        [Tooltip("When already set at load time, destroy this GameObject (one-off props, used-up pickups).")]
        [SerializeField] private bool destroyIfSet = false;
        [Tooltip("Fired once at Start when the flag was already set (i.e. after loading a save, or coming back to the scene).")]
        [SerializeField] private UnityEvent onRestored;

        private string Key => string.IsNullOrWhiteSpace(customKey) ? "flag:" + SaveId.For(this) : customKey;

        public bool IsSet => WorldState.HasFlag(Key);

        /// <summary>Call when the thing happens.</summary>
        public void Mark() { WorldState.SetFlag(Key); }

        public void Unmark() { WorldState.SetFlag(Key, false); }

        private void Start()
        {
            if (!IsSet) return;
            onRestored?.Invoke();
            if (destroyIfSet) Destroy(gameObject);
        }
    }
}
