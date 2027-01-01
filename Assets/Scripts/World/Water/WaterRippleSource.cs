using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Drop this on ANY object that should disturb water — player, pushable
    /// crates, NPCs, boats, rocks knocked into the water, etc. It watches the
    /// object's movement speed and calls RippleManager.SpawnRipple automatically,
    /// scaling ripple strength by how fast the object is moving.
    ///
    /// Two detection modes:
    ///  - If a Rigidbody is present, uses its velocity (works well for physics
    ///    objects like pushed crates or thrown rocks).
    ///  - Otherwise falls back to measuring Transform delta per frame (works
    ///    fine for CharacterController-driven players, NavMeshAgents, etc).
    ///
    /// This replaces having ripple-spawn logic hardcoded into your player
    /// controller — now anything can react with water for free.
    /// </summary>
    public class WaterRippleSource : MonoBehaviour
    {
        [Header("Trigger Conditions")]
        [Tooltip("Minimum speed (units/sec) required before a ripple is spawned. Prevents idle jitter from spawning ripples.")]
        public float minSpeedToRipple = 0.3f;

        [Tooltip("Minimum time between ripples from this object, in seconds.")]
        public float rippleCooldown = 0.15f;

        [Header("Ripple Scaling")]
        [Tooltip("Ripple strength = speed * this multiplier, clamped 0-1.")]
        public float strengthPerSpeed = 0.15f;

        [Tooltip("Optional override for ripple max radius. Leave at 0 to use RippleManager's default.")]
        public float maxRadiusOverride = 0f;

        [Tooltip("Optional override for ripple expand speed. Leave at 0 to use RippleManager's default.")]
        public float expandSpeedOverride = 0f;

        [Header("Water Plane Reference")]
        [Tooltip("If your object moves in 3D (e.g. jumping) but water is a flat plane, ripples should spawn at the water's Y height rather than the object's current Y. Set this to your water surface Y; leave at 0 if the object stays on the water plane anyway.")]
        public float waterSurfaceY = 0f;
        public bool useWaterSurfaceY = false;

        // ── Internal ─────────────────────────────────────────────────────────
        private Vector3 _lastPos;
        private float _lastRippleTime;
        private Rigidbody _rb;

        void Start()
        {
            _lastPos = transform.position;
            _rb = GetComponent<Rigidbody>();
        }

        void Update()
        {
            Vector3 pos = transform.position;

            float speed;
            if (_rb != null)
            {
                speed = _rb.linearVelocity.magnitude;
            }
            else
            {
                speed = (pos - _lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            }
            _lastPos = pos;

            if (speed < minSpeedToRipple) return;
            if (Time.time - _lastRippleTime < rippleCooldown) return;
            if (RippleManager.Instance == null) return;

            _lastRippleTime = Time.time;

            Vector3 spawnPos = pos;
            if (useWaterSurfaceY) spawnPos.y = waterSurfaceY;

            float strength = Mathf.Clamp01(speed * strengthPerSpeed);

            RippleManager.Instance.SpawnRipple(
                spawnPos,
                strength: strength,
                expandSpeed: expandSpeedOverride > 0f ? expandSpeedOverride : -1f,
                maxRadius: maxRadiusOverride > 0f ? maxRadiusOverride : -1f
            );
        }

        /// <summary>
        /// Call this directly for one-off events instead of relying on per-frame
        /// speed detection — e.g. an object landing/splashing into the water,
        /// or a scripted "drop rock here" moment.
        /// </summary>
        public void SpawnRippleNow(float strengthOverride = -1f)
        {
            if (RippleManager.Instance == null) return;

            Vector3 spawnPos = transform.position;
            if (useWaterSurfaceY) spawnPos.y = waterSurfaceY;

            RippleManager.Instance.SpawnRipple(
                spawnPos,
                strength: strengthOverride,
                expandSpeed: expandSpeedOverride > 0f ? expandSpeedOverride : -1f,
                maxRadius: maxRadiusOverride > 0f ? maxRadiusOverride : -1f
            );

            _lastRippleTime = Time.time;
        }
    }
}
