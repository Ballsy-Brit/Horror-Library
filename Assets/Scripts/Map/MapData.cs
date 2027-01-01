using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyGame.Map
{
    /// <summary>
    /// CONTENT ONLY. One asset per region/level: the artwork layers, where they sit on the canvas, and the markers.
    /// No logic besides coordinate maths. Create via: Create > Practice3D > Map Data.
    /// </summary>
    [CreateAssetMenu(fileName = "MapData", menuName = "Practice3D/Map Data")]
    public class MapData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Unique id. Progress (full map collected, visited rooms, markers) is stored under it.")]
        public string regionId = "region_01";
        public string displayName = "Region";

        [Header("Artwork")]
        [Tooltip("Size in pixels of the Figma/Canva frame you authored the map in. All positions below use this space (origin = top-left).")]
        public Vector2 canvasSize = new Vector2(1920, 1080);
        [Tooltip("Optional base layer under everything (paper, grid, frame). Always visible.")]
        public Sprite background;

        [Header("World -> map calibration (ground plane, X/Z)")]
        [Tooltip("X = world X of the canvas LEFT edge, Y = world Z of the canvas BOTTOM edge, Width = world X size, Height = world Z size. World +Z points to the TOP of the map. Select the MapTracker to see this box in the Scene view.")]
        public Rect worldBounds = new Rect(-50f, -50f, 100f, 100f);

        [Header("Without the full map: spotlight around the player")]
        [Tooltip("Radius of the visible circle, in canvas pixels (your Figma frame pixels). Select the MapTracker to see it in the Scene view.")]
        [Min(10f)] public float spotlightRadius = 220f;
        [Tooltip("How much of the radius is a soft fade at the edge. 0.05 = hard edge, 1 = fades from the centre.")]
        [Range(0.05f, 1f)] public float spotlightSoftness = 0.5f;
        [Tooltip("Brightness of the map artwork inside the circle (dimmed light).")]
        [Range(0f, 1f)] public float spotlightOpacity = 0.85f;
        [Tooltip("How dark the area outside the circle is. 1 = completely hidden.")]
        [Range(0f, 1f)] public float fogDarkness = 1f;

        [Header("Content")]
        public List<MapSection> sections = new List<MapSection>();
        public List<MapMarker> markers = new List<MapMarker>();

        // ---------- helpers ----------

        public Vector2 WorldToCanvas(Vector3 world)
        {
            float w = Mathf.Max(0.0001f, worldBounds.width), h = Mathf.Max(0.0001f, worldBounds.height);
            float u = (world.x - worldBounds.xMin) / w;
            float v = (world.z - worldBounds.yMin) / h;
            return new Vector2(u * canvasSize.x, (1f - v) * canvasSize.y);
        }

        public Vector3 CanvasToWorld(Vector2 canvas, float y = 0f)
        {
            float u = canvas.x / Mathf.Max(1f, canvasSize.x);
            float v = 1f - canvas.y / Mathf.Max(1f, canvasSize.y);
            return new Vector3(worldBounds.xMin + u * worldBounds.width, y, worldBounds.yMin + v * worldBounds.height);
        }

        /// <summary>Where the section's image is placed. Zero width/height = the whole canvas.</summary>
        public Rect GetRect(MapSection s)
        {
            return s.rect.width > 0f && s.rect.height > 0f ? s.rect : new Rect(0f, 0f, canvasSize.x, canvasSize.y);
        }

        /// <summary>0 = lit, fogDarkness = fully fogged, for a point 'distancePx' (canvas px) away from the player. Matches the circle texture.</summary>
        public float FogAlpha(float distancePx)
        {
            float soft = Mathf.Clamp(spotlightSoftness, 0.02f, 1f);
            float t = Mathf.InverseLerp(1f - soft, 1f, distancePx / Mathf.Max(1f, spotlightRadius));
            return Mathf.SmoothStep(0f, 1f, t) * fogDarkness;
        }

        public MapSection FindSection(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < sections.Count; i++)
                if (sections[i] != null && sections[i].id == id) return sections[i];
            return null;
        }

        public MapSection FindSectionAt(Vector2 canvasPos)
        {
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                if (s == null || string.IsNullOrEmpty(s.id)) continue;
                if (s.detectAreas != null && s.detectAreas.Length > 0)
                {
                    for (int a = 0; a < s.detectAreas.Length; a++)
                        if (s.detectAreas[a].Contains(canvasPos)) return s;
                }
                else if (GetRect(s).Contains(canvasPos)) return s;
            }
            return null;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            var seen = new HashSet<string>();
            foreach (var s in sections)
                if (s != null && !string.IsNullOrEmpty(s.id) && !seen.Add(s.id))
                    Debug.LogWarning($"[Map] '{name}': duplicate section id '{s.id}'.", this);
        }
#endif
    }

    [Serializable]
    public class MapSection
    {
        [Tooltip("Unique within this map, e.g. 'lobby', 'corridor_a'.")]
        public string id;
        public string displayName;
        [Tooltip("Transparent PNG of this room/corridor (import as Sprite). Drawn fully lit; the game dims/fogs it.")]
        public Sprite sprite;
        [Tooltip("Where the image sits on the canvas (px, top-left origin). Leave width/height at 0 if the PNG is the full canvas size.")]
        public Rect rect;
        [Tooltip("Optional. Areas (canvas px) that count as 'player is in this section' (used for the 'Location' line in the legend). Leave empty to use 'rect'. Use several for L-shaped corridors.")]
        public Rect[] detectAreas;
    }

    [Serializable]
    public class MapMarker
    {
        public string id;
        [Tooltip("Shown in the map legend when visible. Leave empty to keep it out of the legend.")]
        public string label;
        [Tooltip("Optional icon. If empty, the glyph is drawn instead.")]
        public Sprite icon;
        public string glyph = "?";
        [Tooltip("Position on the canvas in pixels (top-left origin).")]
        public Vector2 canvasPos;
        public bool startVisible = true;
    }
}
