using UnityEngine;
using System.Collections.Generic;

namespace MyGame.World
{
    /// <summary>
    /// Scans nearby wall colliders (on wallLayerMask) and uploads their
    /// boundary line segments (projected to XZ) to the GPU so the water
    /// shader can compute distance-to-wall per fragment and curl the
    /// surface for a surface-tension/meniscus effect.
    ///
    /// This is intentionally separate from RippleManager — wall proximity
    /// is static geometry, not a timed event, so it has its own lifecycle,
    /// its own arrays, and its own HLSL sampling function.
    ///
    /// Only the two LONG opposite faces of each wall's AABB footprint are
    /// kept (not the short end-caps), and segments from adjacent wall
    /// pieces that are collinear/overlapping are merged into one continuous
    /// line. This avoids the stray/duplicate foam lines that appear when
    /// every short edge and every joint between wall pieces gets its own
    /// independent segment.
    /// </summary>
    public class WallProximityManager : MonoBehaviour
    {
        public static WallProximityManager Instance { get; private set; }

        [Header("Wall Detection")]
        [Tooltip("Layer containing walls the water should curl against. Reuse the same layer as RippleManager's wallLayerMask for consistency.")]
        public LayerMask wallLayerMask;

        [Tooltip("How far from the water plane to search for nearby walls.")]
        public float detectionRadius = 15f;

        [Tooltip("Max wall segments to track at once. Must match the _WallSegments[] array size in WaterSurfaceTension.hlsl. Each wall contributes 2 segments (its two long faces), so size this to roughly 2x your wall piece count.")]
        public int maxWallSegments = 32;

        [Header("Surface Tension Look")]
        [Tooltip("How far from a wall the curl effect reaches, in world units.")]
        public float tensionWidth = 0.6f;

        [Tooltip("How strongly the surface tilts/curls toward the wall.")]
        [Range(0f, 2f)]
        public float tensionStrength = 0.5f;

        [Header("Segment Merging")]
        [Tooltip("Segments within this angle (degrees) of each other are considered parallel candidates for merging.")]
        [Range(0.1f, 10f)]
        public float mergeAngleTolerance = 2f;

        [Tooltip("Max perpendicular gap (world units) between two parallel segments to still merge them. Use this to bridge small gaps between adjacent wall pieces.")]
        [Range(0.01f, 1f)]
        public float mergeDistanceTolerance = 0.15f;

        [Tooltip("Colliders smaller than this in both X and Z are skipped as noise (decorations, trim, etc. accidentally on the wall layer).")]
        public float minColliderSize = 0.05f;

        [Header("Rescan")]
        [Tooltip("Re-scan for walls periodically in case geometry moves. Set to 0 to scan only once on Start.")]
        public float rescanInterval = 0f;

        // ── Internal ─────────────────────────────────────────────────────────
        private Vector4[] _wallSegments; // xy = start.xz, zw = end.xz
        private float _rescanTimer;

        private static readonly int _ID_WallSegments = Shader.PropertyToID("_WallSegments");
        private static readonly int _ID_WallSegmentCount = Shader.PropertyToID("_WallSegmentCount");
        private static readonly int _ID_TensionWidth = Shader.PropertyToID("_SurfaceTensionWidth");
        private static readonly int _ID_TensionStrength = Shader.PropertyToID("_SurfaceTensionStrength");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            _wallSegments = new Vector4[maxWallSegments];
        }

        void Start()
        {
            ScanWalls();
            UploadToShader();
        }

        void Update()
        {
            if (rescanInterval <= 0f) return;

            _rescanTimer += Time.deltaTime;
            if (_rescanTimer >= rescanInterval)
            {
                _rescanTimer = 0f;
                ScanWalls();
            }

            // Upload every frame is cheap (maxWallSegments * float4) and keeps
            // this resilient to any runtime tweaks to width/strength.
            UploadToShader();
        }

        /// <summary>
        /// Finds nearby wall colliders and extracts their boundary edges as
        /// line segments projected onto the XZ plane (the water's surface plane).
        /// Only the two long opposite faces of each wall's AABB are kept; short
        /// end-cap edges are discarded since they rarely correspond to a visible
        /// wall surface and otherwise produce stray tension lines.
        /// Adjacent/collinear segments from neighboring wall pieces are then
        /// merged so joints between separate colliders don't create seams.
        /// Call this manually if you move/spawn walls at runtime.
        /// </summary>
        public void ScanWalls()
        {
            for (int i = 0; i < maxWallSegments; i++)
                _wallSegments[i] = Vector4.zero;

            Collider[] hits = Physics.OverlapSphere(transform.position, detectionRadius, wallLayerMask);

            List<Vector4> rawSegments = new List<Vector4>();

            foreach (Collider col in hits)
            {
                Bounds b = col.bounds;

                Vector2 min = new Vector2(b.min.x, b.min.z);
                Vector2 max = new Vector2(b.max.x, b.max.z);

                float width = max.x - min.x; // X extent
                float depth = max.y - min.y; // Z extent (stored in .y of our Vector2)

                // Skip degenerate/tiny colliders (decorations, trim, etc. on the
                // same layer by mistake) — avoids noise segments.
                if (width < minColliderSize && depth < minColliderSize) continue;

                Vector2[] corners = new Vector2[]
                {
                    new Vector2(min.x, min.y),
                    new Vector2(max.x, min.y),
                    new Vector2(max.x, max.y),
                    new Vector2(min.x, max.y)
                };

                // Only take the TWO LONG opposite faces (the real wall surfaces),
                // never the short end-caps. End-caps are usually buried inside
                // level geometry and never touch water, but the shader would
                // still find them as "nearest segment" for some fragments,
                // producing a tension line that doesn't match any visible wall.
                if (width >= depth)
                {
                    // Long faces run along X — top and bottom edges
                    rawSegments.Add(new Vector4(corners[0].x, corners[0].y, corners[1].x, corners[1].y));
                    rawSegments.Add(new Vector4(corners[2].x, corners[2].y, corners[3].x, corners[3].y));
                }
                else
                {
                    // Long faces run along Z — left and right edges
                    rawSegments.Add(new Vector4(corners[1].x, corners[1].y, corners[2].x, corners[2].y));
                    rawSegments.Add(new Vector4(corners[3].x, corners[3].y, corners[0].x, corners[0].y));
                }
            }

            // ── Merge near-duplicate / overlapping segments from adjacent wall
            // pieces (corner trims, segmented level geo) so seams don't appear
            // at joints between separate colliders.
            List<Vector4> merged = MergeCollinearSegments(rawSegments);

            int count = Mathf.Min(merged.Count, maxWallSegments);
            for (int i = 0; i < count; i++)
                _wallSegments[i] = merged[i];

            if (merged.Count > maxWallSegments)
            {
                Debug.LogWarning($"WallProximityManager: found {merged.Count} wall segments but maxWallSegments is only {maxWallSegments}. Some walls won't get surface tension. Raise maxWallSegments (and the _WallSegments[] array size in WaterSurfaceTension.hlsl) to match.");
            }
        }

        /// <summary>
        /// Merges segments that are nearly collinear and overlapping/touching,
        /// which happens when a wall is built from multiple adjacent collider
        /// pieces. Prevents duplicate/crossing segments at joints from causing
        /// inconsistent closest-point results (visible as stray foam lines).
        /// </summary>
        private List<Vector4> MergeCollinearSegments(List<Vector4> segments)
        {
            List<Vector4> result = new List<Vector4>(segments);
            bool mergedAny = true;

            while (mergedAny)
            {
                mergedAny = false;

                for (int i = 0; i < result.Count; i++)
                {
                    for (int j = i + 1; j < result.Count; j++)
                    {
                        Vector2 a1 = new Vector2(result[i].x, result[i].y);
                        Vector2 a2 = new Vector2(result[i].z, result[i].w);
                        Vector2 b1 = new Vector2(result[j].x, result[j].y);
                        Vector2 b2 = new Vector2(result[j].z, result[j].w);

                        Vector2 dirA = (a2 - a1).normalized;
                        Vector2 dirB = (b2 - b1).normalized;

                        if (dirA.sqrMagnitude < 0.0001f || dirB.sqrMagnitude < 0.0001f)
                            continue; // zero-length segment, skip

                        float angle = Vector2.Angle(dirA, dirB);
                        bool parallel = angle < mergeAngleTolerance || angle > (180f - mergeAngleTolerance);
                        if (!parallel) continue;

                        // Perpendicular distance from b1 to line A
                        Vector2 toB1 = b1 - a1;
                        float perpDist = Mathf.Abs(toB1.x * dirA.y - toB1.y * dirA.x);
                        if (perpDist > mergeDistanceTolerance) continue;

                        // Check if their projections onto dirA overlap or touch
                        float aMin = 0f;
                        float aMax = Vector2.Dot(a2 - a1, dirA);
                        float bMinProj = Vector2.Dot(b1 - a1, dirA);
                        float bMaxProj = Vector2.Dot(b2 - a1, dirA);
                        float bMin = Mathf.Min(bMinProj, bMaxProj);
                        float bMax = Mathf.Max(bMinProj, bMaxProj);

                        bool overlapping = bMax >= aMin - mergeDistanceTolerance && bMin <= aMax + mergeDistanceTolerance;
                        if (!overlapping) continue;

                        // Merge into a single segment spanning the full combined range
                        float combinedMin = Mathf.Min(aMin, bMin);
                        float combinedMax = Mathf.Max(aMax, bMax);

                        Vector2 newStart = a1 + dirA * combinedMin;
                        Vector2 newEnd = a1 + dirA * combinedMax;

                        result[i] = new Vector4(newStart.x, newStart.y, newEnd.x, newEnd.y);
                        result.RemoveAt(j);
                        mergedAny = true;
                        break;
                    }
                    if (mergedAny) break;
                }
            }

            return result;
        }

        void UploadToShader()
        {
            Shader.SetGlobalVectorArray(_ID_WallSegments, _wallSegments);
            Shader.SetGlobalInt(_ID_WallSegmentCount, maxWallSegments);
            Shader.SetGlobalFloat(_ID_TensionWidth, tensionWidth);
            Shader.SetGlobalFloat(_ID_TensionStrength, tensionStrength);
        }

    #if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            if (_wallSegments == null) return;

            Gizmos.color = Color.yellow;
            foreach (var seg in _wallSegments)
            {
                if (seg == Vector4.zero) continue;
                Vector3 a = new Vector3(seg.x, transform.position.y, seg.y);
                Vector3 b = new Vector3(seg.z, transform.position.y, seg.w);
                Gizmos.DrawLine(a, b);
            }
        }
    #endif
    }
}
