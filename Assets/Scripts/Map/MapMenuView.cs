using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using MyGame.UI;

namespace MyGame.Map
{
    /// <summary>
    /// RENDERING ONLY. Fills the existing 'MapArea' (and 'Legend') of the World screen from MapData + MapProgress,
    /// with mouse zoom/pan and the spotlight fog. Put it on the same object as the MapTracker.
    /// UIManager is untouched: this just listens to UIManager.ScreenOpened like any other content script.
    /// </summary>
    public class MapMenuView : MonoBehaviour
    {
        const string ScreenId = "World";

        [Header("Zoom / pan")]
        [Tooltip("1 = whole map fits the area.")]
        [SerializeField] float minZoom = 1f;
        [SerializeField] float maxZoom = 6f;
        [Tooltip("Zoom change per wheel notch / button press (0.2 = 20%).")]
        [SerializeField] float zoomStep = 0.2f;
        [Tooltip("Zoom when the map opens or CENTER is pressed.")]
        [SerializeField] float defaultZoom = 1.5f;
        [Tooltip("Centre the map on the player every time it opens.")]
        [SerializeField] bool centerOnPlayerOnOpen = true;
        [Tooltip("Tick if the wheel zooms the wrong way on your setup.")]
        [SerializeField] bool invertWheel = false;

        VisualElement area, canvas, legend, playerDot, fogCircle;
        readonly VisualElement[] fogRects = new VisualElement[4];
        Label placeholder;
        Button zoomInBtn, zoomOutBtn, resetBtn;
        MapData builtFor;
        Texture2D fogTexture;
        float fogTextureSoftness = -1f;
        readonly Dictionary<string, VisualElement> sectionEls = new Dictionary<string, VisualElement>();
        readonly List<KeyValuePair<MapMarker, VisualElement>> markerEls = new List<KeyValuePair<MapMarker, VisualElement>>();
        IVisualElementScheduledItem tick;
        bool refreshing, warned, dragging, recenter, fullNow;
        float zoom = 1f;
        Vector2 pan;
        string legendKey;

        void OnEnable()
        {
            UIManager.ScreenOpened += OnOpened;
            UIManager.ScreenClosed += OnClosed;
            MapProgress.Changed += OnProgress;
        }

        void OnDisable()
        {
            UIManager.ScreenOpened -= OnOpened;
            UIManager.ScreenClosed -= OnClosed;
            MapProgress.Changed -= OnProgress;
            ClearCanvas();
            UnhookArea();
            if (fogTexture != null) { Destroy(fogTexture); fogTexture = null; }
        }

        void OnOpened(string id)
        {
            if (id != ScreenId) return;
            zoom = Mathf.Clamp(defaultZoom, minZoom, maxZoom);
            pan = Vector2.zero;
            recenter = centerOnPlayerOnOpen;
            Refresh();
        }

        void OnClosed(string id)
        {
            if (id != ScreenId) return;
            tick?.Pause();
            dragging = false;
        }

        void OnProgress(string region)
        {
            var t = MapTracker.Active;
            if (t != null && t.Map != null && t.Map.regionId == region && UIManager.IsOpen(ScreenId)) Refresh();
        }

        // ---------- bind to the UXML ----------

        bool Bind()
        {
            var root = UIManager.GetRoot(ScreenId);
            if (root == null) return false;
            var a = root.Q<VisualElement>("MapArea");
            if (a == null)
            {
                if (!warned) { warned = true; Debug.LogWarning("[Map] Element 'MapArea' not found in the World screen."); }
                return false;
            }
            if (a != area)
            {
                UnhookArea();
                area = a;
                canvas = null; builtFor = null; tick = null;
                placeholder = area.Q<Label>("MapPlaceholder");
                legend = root.Q<VisualElement>("Legend");

                area.RegisterCallback<GeometryChangedEvent>(OnGeometry);
                area.RegisterCallback<WheelEvent>(OnWheel);
                area.RegisterCallback<PointerDownEvent>(OnPointerDown);
                area.RegisterCallback<PointerMoveEvent>(OnPointerMove);
                area.RegisterCallback<PointerUpEvent>(OnPointerUp);
                area.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);

                zoomInBtn = root.Q<Button>("MapZoomInButton");
                zoomOutBtn = root.Q<Button>("MapZoomOutButton");
                resetBtn = root.Q<Button>("MapResetButton");
                if (zoomInBtn != null) zoomInBtn.clicked += ZoomInClicked;
                if (zoomOutBtn != null) zoomOutBtn.clicked += ZoomOutClicked;
                if (resetBtn != null) resetBtn.clicked += ResetClicked;
            }
            return true;
        }

        void UnhookArea()
        {
            if (area != null)
            {
                area.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
                area.UnregisterCallback<WheelEvent>(OnWheel);
                area.UnregisterCallback<PointerDownEvent>(OnPointerDown);
                area.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
                area.UnregisterCallback<PointerUpEvent>(OnPointerUp);
                area.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            }
            if (zoomInBtn != null) zoomInBtn.clicked -= ZoomInClicked;
            if (zoomOutBtn != null) zoomOutBtn.clicked -= ZoomOutClicked;
            if (resetBtn != null) resetBtn.clicked -= ResetClicked;
            area = null; zoomInBtn = zoomOutBtn = resetBtn = null; tick = null;
        }

        // ---------- zoom / pan input ----------

        void OnGeometry(GeometryChangedEvent e) { Fit(); }

        void OnWheel(WheelEvent e)
        {
            if (canvas == null) return;
            float dy = invertWheel ? -e.delta.y : e.delta.y;
            if (Mathf.Approximately(dy, 0f)) return;
            ZoomAt(dy < 0f ? 1f + zoomStep : 1f / (1f + zoomStep), e.localMousePosition);
            e.StopPropagation();
        }

        void OnPointerDown(PointerDownEvent e)
        {
            if (canvas == null || (e.button != 0 && e.button != 2)) return;
            dragging = true;
            area.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent e)
        {
            if (!dragging || !area.HasPointerCapture(e.pointerId)) return;
            pan += new Vector2(e.deltaPosition.x, e.deltaPosition.y);
            Fit();
            e.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent e)
        {
            if (area.HasPointerCapture(e.pointerId)) area.ReleasePointer(e.pointerId);
            dragging = false;
        }

        void OnCaptureOut(PointerCaptureOutEvent e) { dragging = false; }

        void ZoomInClicked() { ZoomAt(1f + zoomStep, AreaCenter()); }
        void ZoomOutClicked() { ZoomAt(1f / (1f + zoomStep), AreaCenter()); }

        void ResetClicked()
        {
            zoom = Mathf.Clamp(defaultZoom, minZoom, maxZoom);
            pan = Vector2.zero;
            recenter = true;
            Fit();
        }

        Vector2 AreaCenter()
        {
            return area == null ? Vector2.zero : new Vector2(area.resolvedStyle.width * 0.5f, area.resolvedStyle.height * 0.5f);
        }

        /// <summary>Zoom by factor k keeping the point under 'mouse' (area coordinates) fixed.</summary>
        void ZoomAt(float k, Vector2 mouse)
        {
            if (area == null || canvas == null) return;
            float newZoom = Mathf.Clamp(zoom * k, minZoom, maxZoom);
            k = newZoom / zoom;
            if (Mathf.Approximately(k, 1f)) return;
            Vector2 d = mouse - (AreaCenter() + pan);
            pan += d * (1f - k);
            zoom = newZoom;
            Fit();
        }

        // ---------- refresh ----------

        void Refresh()
        {
            if (refreshing || !Bind()) return;
            refreshing = true;
            try
            {
                var tracker = MapTracker.Active;
                var map = tracker != null ? tracker.Map : null;
                if (map == null) { ClearCanvas(); return; }

                tracker.Sample();
                if (canvas == null || builtFor != map) Build(map);
                if (placeholder != null) placeholder.style.display = DisplayStyle.None;

                Apply(map, tracker);
                Fit();

                if (tick == null) tick = area.schedule.Execute(OnTick).Every(150);
                else tick.Resume();
            }
            finally { refreshing = false; }
        }

        void OnTick()
        {
            var t = MapTracker.Active;
            if (t == null || builtFor == null) return;
            t.Sample();   // fires Changed (-> Refresh) only if the section changed
            UpdateDynamic(builtFor, t);
        }

        // ---------- build (once per MapData) ----------

        void Build(MapData map)
        {
            canvas?.RemoveFromHierarchy();
            sectionEls.Clear();
            markerEls.Clear();
            legendKey = null;
            var cs = map.canvasSize;

            canvas = new VisualElement { name = "MapCanvas", pickingMode = PickingMode.Ignore };
            canvas.AddToClassList("map-canvas");

            if (map.background != null)
                canvas.Add(MakeLayer(map.background, new Rect(0, 0, cs.x, cs.y), cs, "map-background"));

            foreach (var s in map.sections)
            {
                if (s == null || string.IsNullOrEmpty(s.id)) continue;
                if (sectionEls.ContainsKey(s.id)) { Debug.LogWarning($"[Map] Duplicate section id '{s.id}' ignored."); continue; }
                if (s.sprite == null) Debug.LogWarning($"[Map] Section '{s.id}' has no sprite.");
                var el = MakeLayer(s.sprite, map.GetRect(s), cs, "map-section");
                el.name = "Section-" + s.id;
                sectionEls[s.id] = el;
                canvas.Add(el);
            }

            // Fog: a soft circle (gradient texture) surrounded by four solid rectangles that cover the rest.
            EnsureFogTexture(map.spotlightSoftness);
            fogCircle = MakeFog();
            fogCircle.style.backgroundImage = new StyleBackground(fogTexture);
            canvas.Add(fogCircle);
            for (int i = 0; i < fogRects.Length; i++)
            {
                fogRects[i] = MakeFog();
                fogRects[i].style.backgroundColor = Color.black;
                canvas.Add(fogRects[i]);
            }
            SetFogOpacity(map.fogDarkness);

            foreach (var m in map.markers)
            {
                if (m == null || string.IsNullOrEmpty(m.id)) continue;
                var el = new VisualElement { name = "Marker-" + m.id, pickingMode = PickingMode.Ignore };
                el.AddToClassList("map-marker");
                el.style.position = Position.Absolute;
                el.style.left = Pct(m.canvasPos.x / cs.x * 100f);
                el.style.top = Pct(m.canvasPos.y / cs.y * 100f);
                el.style.translate = new StyleTranslate(new Translate(Pct(-50f), Pct(-50f)));
                if (m.icon != null) el.style.backgroundImage = new StyleBackground(m.icon);
                else
                {
                    var l = new Label(string.IsNullOrEmpty(m.glyph) ? "?" : m.glyph) { pickingMode = PickingMode.Ignore };
                    l.AddToClassList("map-marker__glyph");
                    el.Add(l);
                }
                markerEls.Add(new KeyValuePair<MapMarker, VisualElement>(m, el));
                canvas.Add(el);
            }

            playerDot = new VisualElement { name = "PlayerDot", pickingMode = PickingMode.Ignore };
            playerDot.AddToClassList("map-player");
            playerDot.style.position = Position.Absolute;
            playerDot.style.translate = new StyleTranslate(new Translate(Pct(-50f), Pct(-50f)));
            canvas.Add(playerDot);

            area.Add(canvas);
            builtFor = map;
        }

        static VisualElement MakeLayer(Sprite sprite, Rect r, Vector2 cs, string cls)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList(cls);
            el.style.position = Position.Absolute;
            SetRect(el, r.x, r.y, r.width, r.height, cs);
            if (sprite != null) el.style.backgroundImage = new StyleBackground(sprite);
            return el;
        }

        static VisualElement MakeFog()
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList("map-fog");
            el.style.position = Position.Absolute;
            return el;
        }

        void SetFogOpacity(float v)
        {
            fogCircle.style.opacity = v;
            foreach (var r in fogRects) r.style.opacity = v;
        }

        static void SetRect(VisualElement el, float x, float y, float w, float h, Vector2 cs)
        {
            el.style.left = Pct(x / cs.x * 100f);
            el.style.top = Pct(y / cs.y * 100f);
            el.style.width = Pct(w / cs.x * 100f);
            el.style.height = Pct(h / cs.y * 100f);
        }

        static Length Pct(float v) { return new Length(v, LengthUnit.Percent); }

        void EnsureFogTexture(float softness)
        {
            softness = Mathf.Clamp(softness, 0.02f, 1f);
            if (fogTexture != null && Mathf.Approximately(softness, fogTextureSoftness)) return;
            if (fogTexture != null) Destroy(fogTexture);

            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[N * N];
            float c = (N - 1) * 0.5f;
            float inner = 1f - softness;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;   // 0 centre .. 1 edge
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, 1f, d));
                    px[y * N + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            fogTexture = tex;
            fogTextureSoftness = softness;
        }

        // ---------- apply state ----------

        /// <summary>Things that change rarely: full map unlocked, artwork brightness.</summary>
        void Apply(MapData map, MapTracker tracker)
        {
            fullNow = MapProgress.HasFullMap(map.regionId);
            float a = fullNow ? 1f : map.spotlightOpacity;
            foreach (var kv in sectionEls) kv.Value.style.opacity = a;

            legendKey = null;
            UpdateDynamic(map, tracker);
        }

        /// <summary>Things that change as the player moves: dot, fog, marker fading, legend.</summary>
        void UpdateDynamic(MapData map, MapTracker tracker)
        {
            if (canvas == null) return;
            var cs = map.canvasSize;
            Vector2 p = tracker.PlayerCanvasPos;

            // player dot
            bool inside = p.x >= 0f && p.y >= 0f && p.x <= cs.x && p.y <= cs.y;
            playerDot.style.display = inside ? DisplayStyle.Flex : DisplayStyle.None;
            playerDot.style.left = Pct(p.x / cs.x * 100f);
            playerDot.style.top = Pct(p.y / cs.y * 100f);

            // fog
            var fogDisplay = fullNow ? DisplayStyle.None : DisplayStyle.Flex;
            fogCircle.style.display = fogDisplay;
            foreach (var r in fogRects) r.style.display = fogDisplay;
            if (!fullNow)
            {
                float R = Mathf.Max(1f, map.spotlightRadius);
                float x0 = p.x - R, x1 = p.x + R, y0 = p.y - R, y1 = p.y + R;
                float cx = cs.x, cy = cs.y;
                SetRect(fogCircle, x0, y0, 2f * R, 2f * R, cs);

                float top = Mathf.Clamp(y0, 0f, cy), bottom = Mathf.Clamp(y1, 0f, cy);
                float left = Mathf.Clamp(x0, 0f, cx), right = Mathf.Clamp(x1, 0f, cx);
                SetRect(fogRects[0], 0f, 0f, cx, top, cs);                         // above the circle
                SetRect(fogRects[1], 0f, bottom, cx, cy - bottom, cs);             // below
                SetRect(fogRects[2], 0f, top, left, bottom - top, cs);             // left
                SetRect(fogRects[3], right, top, cx - right, bottom - top, cs);    // right
            }

            // markers (state + distance fade) and the list for the legend
            string region = map.regionId;
            var shown = new List<MapMarker>();
            foreach (var pair in markerEls)
            {
                var m = pair.Key;
                float alpha = MapProgress.IsMarkerVisible(region, m) ? 1f : 0f;
                if (alpha > 0f && !fullNow) alpha = 1f - map.FogAlpha(Vector2.Distance(m.canvasPos, p));
                bool show = alpha > 0.02f;
                pair.Value.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                pair.Value.style.opacity = alpha;
                if (show && alpha > 0.5f && !string.IsNullOrEmpty(m.label)) shown.Add(m);
            }

            BuildLegend(map, tracker, shown);
        }

        void BuildLegend(MapData map, MapTracker tracker, List<MapMarker> shown)
        {
            if (legend == null) return;

            var sb = new StringBuilder();
            sb.Append(fullNow ? 'F' : 'P').Append('|').Append(tracker.CurrentSectionId);
            foreach (var m in shown) sb.Append('|').Append(m.id);
            string key = sb.ToString();
            if (key == legendKey) return;
            legendKey = key;

            legend.Clear();
            AddLegendLine(string.IsNullOrEmpty(map.displayName) ? "Map" : map.displayName, "map-legend-title");
            AddLegendLine(fullNow ? "Complete map" : "Incomplete: find the map to see more.", "map-legend-line");
            var here = map.FindSection(tracker.CurrentSectionId);
            if (here != null && !string.IsNullOrEmpty(here.displayName))
                AddLegendLine("Location: " + here.displayName, "map-legend-line");
            foreach (var m in shown)
                AddLegendLine($"{(string.IsNullOrEmpty(m.glyph) ? "•" : m.glyph)}  {m.label}", "map-legend-line");
        }

        void AddLegendLine(string text, string cls)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            legend.Add(l);
        }

        // ---------- layout / cleanup ----------

        void Fit()
        {
            if (area == null || canvas == null || builtFor == null) return;
            float aw = area.resolvedStyle.width, ah = area.resolvedStyle.height;
            if (float.IsNaN(aw) || float.IsNaN(ah) || aw < 1f || ah < 1f) return;

            var cs = builtFor.canvasSize;
            float scale = Mathf.Min(aw / cs.x, ah / cs.y) * zoom;
            float w = cs.x * scale, h = cs.y * scale;

            if (recenter)
            {
                var t = MapTracker.Active;
                if (t != null)
                {
                    Vector2 p = t.PlayerCanvasPos;
                    pan = new Vector2(-(p.x / cs.x - 0.5f) * w, -(p.y / cs.y - 0.5f) * h);
                }
                recenter = false;
            }

            // keep the map from being dragged completely out of view
            float maxX = Mathf.Max(0f, (w - aw) * 0.5f) + aw * 0.25f;
            float maxY = Mathf.Max(0f, (h - ah) * 0.5f) + ah * 0.25f;
            pan.x = Mathf.Clamp(pan.x, -maxX, maxX);
            pan.y = Mathf.Clamp(pan.y, -maxY, maxY);

            canvas.style.width = w;
            canvas.style.height = h;
            canvas.style.left = (aw - w) * 0.5f + pan.x;
            canvas.style.top = (ah - h) * 0.5f + pan.y;
        }

        void ClearCanvas()
        {
            tick?.Pause();
            canvas?.RemoveFromHierarchy();
            canvas = null; playerDot = null; fogCircle = null; builtFor = null;
            for (int i = 0; i < fogRects.Length; i++) fogRects[i] = null;
            sectionEls.Clear(); markerEls.Clear();
            legendKey = null;
            if (placeholder != null) placeholder.style.display = DisplayStyle.Flex;
            legend?.Clear();
        }
    }
}
