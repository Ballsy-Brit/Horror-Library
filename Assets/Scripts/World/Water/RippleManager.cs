using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace MyGame.World
{
    public class RippleManager : MonoBehaviour
    {
        // ── Singleton ──────────────────────────────────────────────────────────
        public static RippleManager Instance { get; private set; }

        // ── Inspector Settings ─────────────────────────────────────────────────
        [Header("Ripple Limits")]
        [Tooltip("Maximum simultaneously active ripples. Must match MAX_RIPPLES in shader.")]
        public int maxRipples = 16;

        [Header("Default Ripple Parameters")]
        public float defaultExpandSpeed = 2.5f;   // world units per second
        public float defaultMaxRadius = 6.0f;   // world units
        public float defaultStrength = 0.8f;   // normal perturbation scale
        public float defaultFadeExponent = 2.0f;   // how quickly tail fades (2 = quadratic)
        public float defaultRingWidth = 0.35f;  // width of the visible ring band
        public float defaultFoamWidth = 0.25f;  // width of foam inside ring leading edge

        [Header("Foam Color")]
        public Color foamColor = new Color(1f, 1f, 1f, 0.85f);

        [Header("Ripple Shape Distortion")]
        [Tooltip("0 = perfectly circular ripples. 1 = strongly irregular. Start low (0.1-0.3) for a subtle, mostly-circular wobble.")]
        [Range(0f, 1f)]
        public float distortionAmount = 0.2f;
        [Tooltip("Number of bumps/lobes around the ring. 2-3 = gentle blob-like asymmetry. 6+ = flower/gear look.")]
        [Range(1f, 12f)]
        public float distortionFrequency = 3f;

        [Header("Wall Reflection")]
        [Tooltip("Layer containing walls/obstacles that ripples should bounce off of.")]
        public LayerMask wallLayerMask;
        [Tooltip("Number of rays cast outward from a ripple origin to detect nearby walls.")]
        public int reflectionRayCount = 12;
        [Tooltip("Strength multiplier applied to each successive bounce. 0.5 = each bounce is half as strong.")]
        [Range(0f, 1f)]
        public float reflectionStrengthFalloff = 0.5f;
        [Tooltip("Maximum number of times a ripple may bounce off walls before it stops spawning reflections.")]
        public int maxBounces = 1;
        [Tooltip("Reflected ripples below this strength are not spawned at all.")]
        public float minReflectedStrength = 0.05f;
        [Tooltip("Reflected ripple's max radius is shrunk by this factor relative to the ripple that hit the wall.")]
        public float reflectedRadiusScale = 0.6f;

        // ── Internal State ─────────────────────────────────────────────────────
        // Two float4 arrays per ripple. We use parallel arrays for shader compatibility.
        private Vector4[] _ripplePackA;   // (originX, originY, originZ, birthTime)
        private Vector4[] _ripplePackB;   // (maxRadius, expandSpeed, strength, ringWidth)
        private float[] _ripplePackC;   // [maxRipples] fadeExponent (packed separately)

        private int _activeCount = 0;

        // Birth times indexed by slot — used for lifetime checking
        private float[] _birthTimes;

        // ── Shader Property IDs (cached for perf) ─────────────────────────────
        private static readonly int _ID_RipplePackA = Shader.PropertyToID("_RipplePackA");
        private static readonly int _ID_RipplePackB = Shader.PropertyToID("_RipplePackB");
        private static readonly int _ID_RippleCount = Shader.PropertyToID("_RippleCount");
        private static readonly int _ID_FoamColor = Shader.PropertyToID("_RippleFoamColor");
        private static readonly int _ID_DistortionAmount = Shader.PropertyToID("_RippleDistortionAmount");
        private static readonly int _ID_DistortionFrequency = Shader.PropertyToID("_RippleDistortionFrequency");

        // ── Unity Lifecycle ────────────────────────────────────────────────────
        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            _ripplePackA = new Vector4[maxRipples];
            _ripplePackB = new Vector4[maxRipples];
            _birthTimes = new float[maxRipples];

            // Initialize all slots as dead (birthTime far in the past)
            for (int i = 0; i < maxRipples; i++)
            {
                _ripplePackA[i] = Vector4.zero;
                _ripplePackB[i] = Vector4.zero;
                _birthTimes[i] = -9999f;
            }

            // Push initial dead state to shader
            UploadToShader();
        }

        void LateUpdate()
        {
            // We don't need to expire slots on CPU — the shader uses age vs maxRadius
            // to determine death naturally. But we DO track slots so SpawnRipple can
            // overwrite the oldest. This is already handled by the circular buffer.
            UploadToShader();
        }

        // ── Public API ─────────────────────────────────────────────────────────

        /// <summary>
        /// Spawn a ripple at a world-space position.
        /// Call this from any interactor (player, rock, fish, rain drop, etc.)
        /// </summary>
        /// <param name="bounceDepth">
        /// Internal — tracks how many times this ripple is itself a reflection of
        /// another ripple, so we can stop recursing past maxBounces. Leave at 0
        /// when calling from gameplay code.
        /// </param>
        public void SpawnRipple(
            Vector3 worldPosition,
            float strength = -1f,
            float expandSpeed = -1f,
            float maxRadius = -1f,
            float fadeExponent = -1f,
            float ringWidth = -1f,
            int bounceDepth = 0)
        {
            // Apply defaults
            if (strength < 0) strength = defaultStrength;
            if (expandSpeed < 0) expandSpeed = defaultExpandSpeed;
            if (maxRadius < 0) maxRadius = defaultMaxRadius;
            if (fadeExponent < 0) fadeExponent = defaultFadeExponent;
            if (ringWidth < 0) ringWidth = defaultRingWidth;

            // Use a finished slot first. Echoes are dropped when none is free, so they
            // never cut off a live ripple; direct ripples replace the oldest one.
            int slot = FindSlot(bounceDepth == 0);
            if (slot < 0) return;
            _activeCount = Mathf.Min(_activeCount + 1, maxRipples);

            float birthTime = Time.time;

            // Pack A: world origin XYZ + birth time
            _ripplePackA[slot] = new Vector4(
                worldPosition.x,
                worldPosition.y,
                worldPosition.z,
                birthTime
            );

            // Pack B: maxRadius, expandSpeed, strength, ringWidth
            _ripplePackB[slot] = new Vector4(
                maxRadius,
                expandSpeed,
                strength,
                ringWidth
            );

            _birthTimes[slot] = birthTime;

            // ── Wall Reflection ──────────────────────────────────────────────
            // Predict where this ripple's expanding ring will hit nearby walls
            // and schedule fainter "echo" ripples timed to appear when the ring
            // would have physically reached each wall. This approximates a
            // bounce without needing per-pixel collision in the shader.
            if (bounceDepth < maxBounces && wallLayerMask.value != 0)
            {
                ScheduleWallReflections(worldPosition, strength, expandSpeed, maxRadius, fadeExponent, ringWidth, bounceDepth);
            }
        }

        // ── Private Helpers ────────────────────────────────────────────────────

        int FindSlot(bool mayReplaceOldest)
        {
            int oldest = 0;
            for (int i = 0; i < maxRipples; i++)
            {
                float life = _ripplePackB[i].x / Mathf.Max(_ripplePackB[i].y, 0.01f);
                if (Time.time - _birthTimes[i] >= life) return i;
                if (_birthTimes[i] < _birthTimes[oldest]) oldest = i;
            }
            return mayReplaceOldest ? oldest : -1;
        }

        void UploadToShader()
        {
            // Pass _Time equivalent: we send current Time.time in shader globals.
            // The shader uses _TimeParameters.x natively, so we only need the arrays.

            Shader.SetGlobalVectorArray(_ID_RipplePackA, _ripplePackA);
            Shader.SetGlobalVectorArray(_ID_RipplePackB, _ripplePackB);
            Shader.SetGlobalInt(_ID_RippleCount, maxRipples); // always send max; dead slots have 0 strength
            Shader.SetGlobalColor(_ID_FoamColor, foamColor);

            Shader.SetGlobalFloat(_ID_DistortionAmount, distortionAmount);
            Shader.SetGlobalFloat(_ID_DistortionFrequency, distortionFrequency);
        }

        /// <summary>
        /// Casts rays outward from a ripple's origin (on the water's XZ plane) to
        /// find nearby walls within the ripple's max radius. For each hit, a
        /// weaker reflected ripple is scheduled to spawn at the wall point at
        /// the moment the original ring would have reached it.
        /// </summary>
        void ScheduleWallReflections(
            Vector3 origin, float strength, float expandSpeed, float maxRadius,
            float fadeExponent, float ringWidth, int bounceDepth)
        {
            float reflectedStrength = strength * reflectionStrengthFalloff;
            if (reflectedStrength < minReflectedStrength) return;

            // Keep only the nearest hit per wall collider, so one wall gives one echo.
            var nearest = new Dictionary<Collider, RaycastHit>();
            for (int i = 0; i < reflectionRayCount; i++)
            {
                float t = (i / (float)reflectionRayCount) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));

                if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRadius, wallLayerMask,
                        QueryTriggerInteraction.Ignore)
                    && (!nearest.TryGetValue(hit.collider, out RaycastHit best) || hit.distance < best.distance))
                {
                    nearest[hit.collider] = hit;
                }
            }

            foreach (RaycastHit hit in nearest.Values)
            {
                // Nudge the echo back out of the wall, toward the water.
                Vector3 reflectedOrigin = hit.point + hit.normal * 0.05f;

                StartCoroutine(SpawnDelayed(
                    hit.distance / Mathf.Max(expandSpeed, 0.01f),
                    reflectedOrigin,
                    reflectedStrength,
                    expandSpeed,
                    maxRadius * reflectedRadiusScale,
                    fadeExponent,
                    ringWidth,
                    bounceDepth + 1));
            }
        }

        IEnumerator SpawnDelayed(
            float delay, Vector3 pos, float strength, float expandSpeed,
            float maxRadius, float fadeExponent, float ringWidth, int bounceDepth)
        {
            yield return new WaitForSeconds(delay);
            SpawnRipple(pos, strength, expandSpeed, maxRadius, fadeExponent, ringWidth, bounceDepth);
        }
    }
}
