using UnityEngine;
using FMODUnity;

namespace MyGame.Audio
{
    /// <summary>
    /// Drives the "WindowProximity" local FMOD parameter on this window's StudioEventEmitter based
    /// on distance to the player, capped by the window's current state (closed / open / broken).
    /// Attach this alongside a StudioEventEmitter (set to play the near-window splash event, Local
    /// Parameter "WindowProximity" 0-100) on each window GameObject.
    /// </summary>
    [RequireComponent(typeof(StudioEventEmitter))]
    public class WindowProximityAudio : MonoBehaviour
    {
        public enum WindowState
        {
            Closed,
            Open,
            Broken
        }

        [Header("References")]
        [Tooltip("Player transform to measure distance against. If left empty, will try to find a GameObject tagged 'Player' on Start.")]
        [SerializeField] private Transform player;

        [Header("Distance Mapping")]
        [Tooltip("Distance at or beyond which proximity is 0 (splash inaudible/unfocused).")]
        [SerializeField] private float maxHearDistance = 8f;
        [Tooltip("Distance at or below which proximity reaches its cap (splash fully clear).")]
        [SerializeField] private float minHearDistance = 0.5f;
        [Tooltip("Optional easing curve for the 0-1 distance falloff before it's scaled by the cap. Leave default (linear) if unsure.")]
        [SerializeField] private AnimationCurve falloffCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Window State Caps")]
        [Tooltip("Current state of the window - swap this via ForceState() from your door/window interaction script later.")]
        [SerializeField] private WindowState currentState = WindowState.Closed;
        [Tooltip("Max WindowProximity value achievable while the window is closed.")]
        [SerializeField] private float closedProximityCap = 60f;
        [Tooltip("Max WindowProximity value achievable while the window is open or broken.")]
        [SerializeField] private float openOrBrokenProximityCap = 100f;

        [Header("Update Rate")]
        [Tooltip("Seconds between proximity recalculations. Distance-based ambience doesn't need to update every frame.")]
        [SerializeField] private float updateInterval = 0.1f;

        private StudioEventEmitter emitter;
        private float updateTimer;

        private const string ParameterName = "WindowProximity";

        private void Awake()
        {
            emitter = GetComponent<StudioEventEmitter>();
        }

        private void Start()
        {
            if (player == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) player = playerObj.transform;
            }
        }

        private void Update()
        {
            if (player == null) return;

            updateTimer -= Time.deltaTime;
            if (updateTimer > 0f) return;
            updateTimer = updateInterval;

            UpdateProximity();
        }

        private void UpdateProximity()
        {
            float distance = Vector3.Distance(player.position, transform.position);

            // 1 = right at the window, 0 = at/beyond maxHearDistance
            float normalized = Mathf.InverseLerp(maxHearDistance, minHearDistance, distance);
            normalized = Mathf.Clamp01(falloffCurve.Evaluate(normalized));

            float cap = GetCurrentCap();
            float proximityValue = normalized * cap;

            emitter.SetParameter(ParameterName, proximityValue);
        }

        private float GetCurrentCap()
        {
            switch (currentState)
            {
                case WindowState.Closed:
                    return closedProximityCap;
                case WindowState.Open:
                case WindowState.Broken:
                    return openOrBrokenProximityCap;
                default:
                    return closedProximityCap;
            }
        }

        /// <summary>
        /// Call this from your window/door interaction or trigger system when the window's state changes
        /// (opened, closed, broken by an event, etc.). The next proximity update will respect the new cap.
        /// </summary>
        public void SetWindowState(WindowState newState)
        {
            currentState = newState;
        }
    }
}
