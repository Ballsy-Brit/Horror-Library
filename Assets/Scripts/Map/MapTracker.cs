using UnityEngine;

namespace MyGame.Map
{
    /// <summary>
    /// GAMEPLAY SIDE. One per scene/area (put it on any persistent object in the gameplay scene).
    /// Knows which MapData is active, follows the player and records which section they are in.
    /// Its public methods are UnityEvent / ModularEventTrigger friendly.
    /// </summary>
    public class MapTracker : MonoBehaviour
    {
        public static MapTracker Active { get; private set; }

        [SerializeField] MapData map;
        [Tooltip("Leave empty to use the object tagged 'Player'.")]
        [SerializeField] Transform player;
        [SerializeField] float sampleInterval = 0.25f;

        [Header("Editor helper (calibration tools only)")]
        [Tooltip("Parent of the level geometry. Used by the 'Fit World Bounds' and 'Capture Top-Down Reference' buttons. Empty = whole scene.")]
        [SerializeField] Transform calibrationRoot;

        public MapData Map => map;
        public Transform CalibrationRoot => calibrationRoot;
        public string CurrentSectionId { get; private set; } = "";
        public Vector2 PlayerCanvasPos { get; private set; }

        float timer;

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            if (player == null)
            {
                var go = GameObject.FindWithTag("Player");
                if (go != null) player = go.transform;
            }
            if (player == null) Debug.LogWarning("[Map] MapTracker has no player. Assign one or tag the player 'Player'.", this);
            Sample();
        }

        void Update()
        {
            timer += Time.deltaTime;
            if (timer < sampleInterval) return;
            timer = 0f;
            Sample();
        }

        /// <summary>Recompute the player's map position and section. Cheap; safe to call any time.</summary>
        public void Sample()
        {
            if (map == null || player == null) return;
            PlayerCanvasPos = map.WorldToCanvas(player.position);
            var section = map.FindSectionAt(PlayerCanvasPos);
            string id = section != null ? section.id : "";
            if (id == CurrentSectionId) return;
            CurrentSectionId = id;
            MapProgress.Notify(map.regionId);
        }

        // ----- gameplay hooks (UnityEvents) -----
        public void UnlockFullMap() { if (map != null) MapProgress.UnlockFullMap(map.regionId); }
        public void ShowMarker(string markerId) { if (map != null) MapProgress.SetMarker(map.regionId, markerId, true); }
        public void HideMarker(string markerId) { if (map != null) MapProgress.SetMarker(map.regionId, markerId, false); }

        /// <summary>Several areas in one scene: call this from a trigger when the player enters a new area.</summary>
        public void SetMap(MapData newMap)
        {
            if (newMap == map) return;
            map = newMap;
            CurrentSectionId = "";
            Sample();
            if (map != null) MapProgress.Notify(map.regionId);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (map == null) return;
            float y = transform.position.y;
            Gizmos.color = Color.yellow;
            DrawCanvasRect(new Rect(0, 0, map.canvasSize.x, map.canvasSize.y), y);   // = worldBounds
            Gizmos.color = Color.cyan;
            foreach (var s in map.sections)
            {
                if (s == null) continue;
                if (s.detectAreas != null && s.detectAreas.Length > 0)
                    foreach (var a in s.detectAreas) DrawCanvasRect(a, y);
                else DrawCanvasRect(map.GetRect(s), y);
            }

            // Spotlight radius around the player (what you see on the map without the full map).
            if (player != null)
            {
                Gizmos.color = Color.green;
                float pxToWorld = map.worldBounds.width / Mathf.Max(1f, map.canvasSize.x);
                Gizmos.DrawWireSphere(player.position, map.spotlightRadius * pxToWorld);
            }
        }

        void DrawCanvasRect(Rect r, float y)
        {
            Vector3 a = map.CanvasToWorld(new Vector2(r.xMin, r.yMin), y), b = map.CanvasToWorld(new Vector2(r.xMax, r.yMin), y);
            Vector3 c = map.CanvasToWorld(new Vector2(r.xMax, r.yMax), y), d = map.CanvasToWorld(new Vector2(r.xMin, r.yMax), y);
            Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
        }
#endif
    }
}
