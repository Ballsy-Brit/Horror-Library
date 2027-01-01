using System.Collections.Generic;
using UnityEngine;

namespace MyGame.AI
{
    /// <summary>
    /// Handles hearing perception for an enemy.
    ///
    /// Vertical level rules:
    ///   SAME LEVEL (yDiff <= crouchVerticalTolerance):
    ///     - All noise types work normally
    ///     - Guaranteed range (purple) triggers high-priority reaction
    ///     - Crouch sounds heard within guaranteed range
    ///
    ///   DIFFERENT LEVEL (yDiff > crouchVerticalTolerance):
    ///     - Crouch sounds NEVER heard regardless of range
    ///     - Guaranteed range DISABLED — no instant chase from directly below/above
    ///     - Regular range still works but vertical penalty reduces effective loudness
    ///     - Enemy only builds suspicion, does not get instant chase trigger
    ///     - Suspicion is capped at 89 so hearing alone can NEVER trigger Chase cross-floor
    ///
    /// Trail staleness rule:
    ///   Each trail entry is re-evaluated against the enemy's CURRENT vertical position
    ///   every tick. A trail entry that was same-floor when recorded but is now cross-floor
    ///   (enemy moved, or player moved to another floor) will NOT trigger guaranteed range.
    ///   This prevents old same-floor noise entries from keeping the enemy locked in Chase
    ///   after the player has moved to a different floor.
    /// </summary>
    [RequireComponent(typeof(EnemyController))]
    public class EnemyHearing : MonoBehaviour
    {
        [SerializeField, Tooltip("Maximum distance the enemy can hear a sound with loudness 1.0.")]
        private float baseHearingRadius = 30f;

        [SerializeField, Range(0.1f, 3f), Tooltip("Per-enemy sensitivity multiplier.")]
        private float hearingSensitivity = 1.0f;

        [SerializeField, Range(0f, 0.5f), Tooltip("Minimum score to consider a trail event worth investigating.")]
        private float minimumHearingThreshold = 0.01f;

        [SerializeField, Tooltip("If a sound is within this distance AND on the same vertical level, " +
                                  "the enemy will always hear it at maximum priority (purple circle).")]
        [Range(0f, 50f)]
        private float guaranteedHearingDistance = 8f;

        [SerializeField, Tooltip("Maximum height difference to count as 'same floor'. " +
                                  "Above this: guaranteed range is disabled and crouch is fully ignored.")]
        [Range(0f, 5f)]
        private float crouchVerticalTolerance = 2.0f;

        [SerializeField, Tooltip("Vertical distance threshold at which guaranteed hearing range disables entirely. " +
                                  "Use this to prevent guaranteed hearing from working in tall spaces (e.g., stairs, shafts). " +
                                  "If yDiff exceeds this, guaranteed range never triggers. Must be >= crouchVerticalTolerance. " +
                                  "Set to 0 to disable this limit (guaranteed range only checks crouchVerticalTolerance).")]
        [Range(0f, 10f)]
        private float guaranteedHearingVerticalLimit = 5f;

        [SerializeField, Tooltip("How much vertical height difference reduces effective loudness. " +
                                  "0 = no penalty. 1 = completely deaf directly above/below.")]
        [Range(0f, 1f)]
        private float verticalHearingPenalty = 0.3f;

        [Header("Trail Settings")]
        [SerializeField] private float trailLifetime = 3.0f;
        [SerializeField] private float evaluateInterval = 0.1f;
        [SerializeField] private int maxTrailCount = 30;

        [Header("Gizmo Settings")]
        [SerializeField] private Color hearingIdleColor = new Color(0f, 1f, 0f, 0.5f);
        [SerializeField] private Color hearingCautiousColor = new Color(1f, 1f, 0f, 0.5f);
        [SerializeField] private Color hearingAlertColor = new Color(1f, 0f, 0f, 0.5f);
        [SerializeField] private Color guaranteedHearingColor = new Color(1f, 0f, 1f, 0.3f);
        [SerializeField] private float debugLineThickness = 3f;

        private EnemyController controller;
        private EnemyBlackboard blackboard;

        private struct TrailNoise
        {
            public Vector3 Position;
            public float Loudness;
            public float Timestamp;
            public NoiseEvent.NoiseType Type;
        }

        private readonly List<TrailNoise> trail = new List<TrailNoise>(32);
        private float evaluateTimer = 0f;

        private void Awake()
        {
            controller = GetComponent<EnemyController>();
        }

        private void Start()
        {
            blackboard = controller.localBlackboard;
            if (NoiseManager.Instance != null)
                NoiseManager.Instance.RegisterListener(this);
            else
                Debug.LogWarning("[EnemyHearing] NoiseManager not found at Start().");
        }

        private void OnDestroy()
        {
            if (NoiseManager.Instance != null)
                NoiseManager.Instance.UnregisterListener(this);
        }

        private void Update()
        {
            evaluateTimer += Time.deltaTime;
            if (evaluateTimer >= evaluateInterval)
            {
                evaluateTimer = 0f;
                EvaluateTrail();
            }
        }

        public void OnNoiseHeard(NoiseEvent noise)
        {
            if (blackboard == null) return;

            float ts = noise.Timestamp > 0f ? noise.Timestamp : Time.time;
            trail.Add(new TrailNoise
            {
                Position = noise.Position,
                Loudness = Mathf.Clamp01(noise.Loudness),
                Timestamp = ts,
                Type = noise.Type
            });

            if (trail.Count > maxTrailCount)
                trail.RemoveRange(0, trail.Count - maxTrailCount);

            EvaluateTrail();
        }

        private void EvaluateTrail()
        {
            if (blackboard == null) return;

            float now = Time.time;

            // Expire old trail entries
            for (int i = trail.Count - 1; i >= 0; i--)
                if (now - trail[i].Timestamp > trailLifetime)
                    trail.RemoveAt(i);

            if (trail.Count == 0)
            {
                blackboard.SetData("HeardNoise", false);
                return;
            }

            float bestScore = 0f;
            Vector3 bestPos = Vector3.zero;
            bool triggeredGuaranteed = false;

            foreach (var n in trail)
            {
                float distance = Vector3.Distance(transform.position, n.Position);

                // ── Vertical check ────────────────────────────────────────────────
                // IMPORTANT: sameLevel is evaluated against the enemy's CURRENT y
                // position every tick, not the y at the time the sound was recorded.
                // This means if the enemy or player has since moved to a different
                // floor, old trail entries from when they were on the same floor will
                // correctly fall through to regular scoring instead of triggering
                // guaranteed range. This is what stops the Chase<->Investigate flicker.
                float yDiff = Mathf.Abs(transform.position.y - n.Position.y);
                bool sameLevel = yDiff <= crouchVerticalTolerance;

                // Check if vertical distance exceeds the guaranteed hearing limit
                // (tall spaces like shafts/stairs where sounds carry far vertically)
                bool verticalLimitExceeded = guaranteedHearingVerticalLimit > 0f && 
                                             yDiff > guaranteedHearingVerticalLimit;

                // ── Crouch ────────────────────────────────────────────────────────
                // Only heard on same level within guaranteed range. Silent otherwise.
                if (n.Type == NoiseEvent.NoiseType.Crouch)
                {
                    if (!sameLevel || distance > guaranteedHearingDistance || verticalLimitExceeded)
                        continue;

                    triggeredGuaranteed = true;
                    bestScore = 1f;
                    bestPos = n.Position;
                    break;
                }

                // ── Guaranteed range ──────────────────────────────────────────────
                // Triggers when:
                // 1. The noise source is within guaranteedHearingDistance (using TRUE 3D distance)
                // 2. The noise source is on the same vertical level as the enemy RIGHT NOW
                // 3. The vertical distance does not exceed the guaranteed hearing vertical limit
                // 
                // If any of these fail, the sound falls through to regular scoring.
                if (distance <= guaranteedHearingDistance && sameLevel && !verticalLimitExceeded)
                {
                    triggeredGuaranteed = true;
                    bestScore = 1f;
                    bestPos = n.Position;
                    break;
                }

                // ── Regular range scoring ─────────────────────────────────────────
                float age = now - n.Timestamp;
                float timeDecay = Mathf.Clamp01(1f - (age / trailLifetime));

                // Vertical penalty: gradually reduces effective loudness as height
                // difference grows. Normalised against 5x the floor-tolerance so
                // the penalty is gradual — not a hard cliff — across multiple floors.
                float verticalFactor = 1f;
                if (verticalHearingPenalty > 0f)
                {
                    float normY = Mathf.Clamp01(yDiff / (crouchVerticalTolerance * 5f));
                    verticalFactor = Mathf.Clamp01(1f - (normY * verticalHearingPenalty));
                }

                float typeWeight = NoiseManager.Instance != null
                    ? NoiseManager.Instance.GetNoiseWeight(n.Type) : 1f;
                float effectiveLoudness = Mathf.Max(0f,
                    n.Loudness * typeWeight * hearingSensitivity * verticalFactor);

                float effectiveRadius = baseHearingRadius * Mathf.Max(0.0001f, effectiveLoudness);
                if (distance > effectiveRadius) continue;

                float proximityFactor = 1f - (distance / effectiveRadius);
                float score = effectiveLoudness * timeDecay * proximityFactor;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = n.Position;
                }
            }

            if (triggeredGuaranteed || bestScore >= minimumHearingThreshold)
            {
                blackboard.SetData("HeardNoise", true);
                blackboard.SetData("LastKnownPlayerPosition", bestPos);
                blackboard.SetData("LastKnownPositionTimestamp", Time.time);

                float suspicion = blackboard.GetData("Suspicion", 0f);

                if (triggeredGuaranteed)
                {
                    // Same-level guaranteed range: large spike — can push all the way into Chase.
                    // This only ever fires when sameLevel is true RIGHT NOW (see comment above),
                    // so it is physically impossible for a cross-floor sound to reach this branch.
                    suspicion += bestScore * 50f;
                    suspicion = Mathf.Clamp(suspicion, 0f, 100f);
                }
                else
                {
                    // Cross-floor regular range: modest build toward Investigate only.
                    // Hard cap at 89 — mirrors EnemyVision's peripheral cap — so hearing
                    // alone can never push suspicion to the Chase threshold (100) cross-floor.
                    suspicion += bestScore * 20f;
                    suspicion = Mathf.Clamp(suspicion, 0f, 89f);
                }

                blackboard.SetData("Suspicion", suspicion);
            }
            else
            {
                blackboard.SetData("HeardNoise", false);
            }
        }

        private void OnDrawGizmosSelected()
        {
#if UNITY_EDITOR
            Color radiusColor = hearingIdleColor;

            if (Application.isPlaying && blackboard != null)
            {
                bool saw = blackboard.GetData<bool>("SawPlayer", false);
                bool heard = blackboard.GetData<bool>("HeardNoise", false);
                float suspicion = blackboard.GetData<float>("Suspicion", 0f);

                if (saw) radiusColor = hearingAlertColor;
                else if (heard || suspicion > 50f) radiusColor = hearingCautiousColor;
                else radiusColor = hearingIdleColor;
            }

            UnityEditor.Handles.color = guaranteedHearingColor;
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up,
                guaranteedHearingDistance, debugLineThickness);

            UnityEditor.Handles.color = radiusColor;
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up,
                baseHearingRadius, debugLineThickness);

            Color thresholdColor = radiusColor;
            thresholdColor.a *= 0.6f;
            UnityEditor.Handles.color = thresholdColor;
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up,
                baseHearingRadius * minimumHearingThreshold, debugLineThickness * 0.7f);

            for (int i = 0; i < trail.Count; i++)
            {
                float age = Time.time - trail[i].Timestamp;
                float alpha = Mathf.Clamp01(1f - (age / Mathf.Max(0.0001f, trailLifetime)));
                UnityEditor.Handles.color = new Color(1f, 0.5f, 0f, alpha);
                UnityEditor.Handles.DrawSolidDisc(trail[i].Position, Vector3.up, 0.2f);
            }
#endif
        }
    }
}