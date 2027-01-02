using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MyGame.LevelTools.EditorTools
{
    /// <summary>
    /// Extras on top of Unity's normal tools: duplicate arrows, line and volume selection,
    /// a closed Hierarchy and visible vertices while V is held. On/Off is remembered,
    /// and it keeps working when the panel is closed.
    /// </summary>
    [InitializeOnLoad]
    public static class LevelTools
    {
        public enum Select { UnityDefault, Line, Volume }

        static bool Get(string key, bool fallback) => EditorPrefs.GetBool("MyGame.LevelTools." + key, fallback);
        static void Put(string key, bool value) => EditorPrefs.SetBool("MyGame.LevelTools." + key, value);
        static float Get(string key, float fallback) => EditorPrefs.GetFloat("MyGame.LevelTools." + key, fallback);
        static void Put(string key, float value) => EditorPrefs.SetFloat("MyGame.LevelTools." + key, value);

        public static bool On { get => Get("on", false); set { Put("on", value); Reset(); } }
        public static bool Horizontal { get => Get("horizontal", true); set => Put("horizontal", value); }
        public static bool Vertical { get => Get("vertical", true); set => Put("vertical", value); }
        public static bool LocalAxes { get => Get("local", true); set => Put("local", value); }
        public static float Gap { get => Get("gap", 0f); set => Put("gap", value); }
        public static float MinStep { get => Get("minStep", 0.5f); set => Put("minStep", Mathf.Max(0.05f, value)); }
        public static int MaxCopies { get => (int)Get("max", 50f); set => Put("max", (float)value); }
        public static Select Selecting { get => (Select)(int)Get("select", 0f); set => Put("select", (float)(int)value); }
        public static float VolumeHeight { get => Get("height", 3f); set => Put("height", Mathf.Max(0.1f, value)); }
        public static bool KeepClosed { get => Get("closed", true); set => Put("closed", value); }
        public static bool ShowVertices { get => Get("vertices", true); set => Put("vertices", value); }
        public static bool HierarchySupported { get; private set; } = true;

        // Selection drag
        static bool dragging;
        static Vector2 dragStart;
        static Vector3 volumeStart, volumeEnd;

        // Duplicate drag
        static int activeHandle;
        static float distance, step;
        static Vector3 anchor, axis;

        static bool vKey;

        static LevelTools() => SceneView.duringSceneGui += OnScene;

        static void Reset()
        {
            dragging = vKey = false;
            activeHandle = 0;
            distance = 0f;
            SceneView.RepaintAll();
        }

        static void OnScene(SceneView view)
        {
            if (!On || EditorApplication.isPlaying) return;
            Event e = Event.current;

            // Remember which Hierarchy rows were open before this click changes the selection.
            if (e.type == EventType.MouseDown && e.button == 0 && KeepClosed) RememberHierarchy();
            if (e.rawType == EventType.MouseUp && e.button == 0 && KeepClosed) RestoreHierarchy();

            // Only watched, never consumed: Unity's own V snapping does the work.
            if (e.keyCode == KeyCode.V && (e.type == EventType.KeyDown || e.type == EventType.KeyUp)) vKey = e.type == EventType.KeyDown;
            bool vertexMode = UnityVertexDragging() ?? vKey;

            var current = Selection.transforms.Where(t => !EditorUtility.IsPersistent(t)).Select(t => t.gameObject).ToList();

            if (vertexMode) VertexGUI(e, current);
            else
            {
                if (current.Count > 0 && !Tools.viewToolActive) DuplicateGUI(e, current);
                if (Selecting != Select.UnityDefault) SelectGUI(e);
            }

            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
        }

        // ──────────────────────────── Duplicate ───────────────────────────

        static void DuplicateGUI(Event e, List<GameObject> current)
        {
            Bounds bounds = BoundsOf(current[0]);
            foreach (var go in current) bounds.Encapsulate(BoundsOf(go));
            Quaternion rotation = LocalAxes ? current[0].transform.rotation : Quaternion.identity;

            var axes = new List<Vector3>();
            if (Horizontal) axes.AddRange(new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back });
            if (Vertical) axes.AddRange(new[] { Vector3.up, Vector3.down });

            // Each arrow moves along exactly one axis, so a shaky mouse can never add rows or layers.
            for (int i = 0; i < axes.Count; i++)
            {
                Vector3 local = axes[i], direction = rotation * local;
                int id = GUIUtility.GetControlID(("LevelTools" + local).GetHashCode(), FocusType.Passive);
                bool active = activeHandle == id;

                // Placed past the object and past Unity's own gizmo, so the two never overlap.
                float handle = HandleUtility.GetHandleSize(bounds.center);
                Vector3 origin = active ? anchor
                    : bounds.center + direction * (Extent(current, direction) * 0.5f + handle * 1.2f);
                Vector3 position = origin + direction * (active ? distance : 0f);

                Handles.color = local.y != 0f ? Color.green : local.x != 0f ? Color.red : new Color(0.3f, 0.5f, 1f);
                Vector3 result = Handles.Slider(id, position, direction, handle * 0.22f, Handles.ConeHandleCap, 0f);

                if (GUIUtility.hotControl == id && activeHandle == 0)
                {
                    activeHandle = id;
                    anchor = origin;
                    axis = direction;
                    distance = 0f;
                    step = Mathf.Max(MinStep, Extent(current, axis) + Gap);
                }
                if (activeHandle == id) distance = Vector3.Dot(result - anchor, axis);
            }

            if (activeHandle == 0) return;
            int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.Abs(distance) / step), 0, MaxCopies);
            Vector3 offset = axis * (step * Mathf.Sign(distance));

            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                activeHandle = 0;
                GUIUtility.hotControl = 0;
                e.Use();
                return;
            }

            if (e.type == EventType.Repaint)
            {
                Handles.color = Color.cyan;
                for (int k = 1; k <= count; k++) Handles.DrawWireCube(bounds.center + offset * k, bounds.size);
                Handles.Label(bounds.center + offset * count + Vector3.up * bounds.extents.y, $"  +{count}", EditorStyles.whiteLargeLabel);
            }

            if (GUIUtility.hotControl != activeHandle)
            {
                activeHandle = 0;
                distance = 0f;
                if (count > 0) Duplicate(current, offset, count);
            }
        }

        static void Duplicate(List<GameObject> originals, Vector3 offset, int count)
        {
            var copies = new List<Object>();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Duplicate along axis");

            for (int k = 1; k <= count; k++)
            {
                // Same as Ctrl+D, so prefab links, overrides and added components survive.
                Selection.objects = originals.Cast<Object>().ToArray();
                Unsupported.DuplicateGameObjectsUsingPasteboard();
                copies.Clear(); // keeps only the last (furthest) set
                foreach (var copy in Selection.gameObjects)
                {
                    Undo.RecordObject(copy.transform, "Offset copy");
                    copy.transform.position += offset * k;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(copy.transform);
                    copies.Add(copy);
                }
            }

            // Select the far end so you can keep dragging from there.
            Selection.objects = copies.ToArray();
            Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
            EditorSceneManager.MarkAllScenesDirty();
            if (KeepClosed) RestoreHierarchy();
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.25f);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        // Total width of the selection along a direction, using mesh bounds so rotated objects tile exactly.
        static float Extent(List<GameObject> objects, Vector3 along)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var go in objects)
                foreach (var f in go.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null) continue;
                    Bounds b = f.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        float d = Vector3.Dot(f.transform.TransformPoint(corner), along);
                        min = Mathf.Min(min, d);
                        max = Mathf.Max(max, d);
                    }
                }
            return max > min ? max - min : 0f;
        }

        // ───────────────────────── Line / Volume select ───────────────────

        static void SelectGUI(Event e)
        {
            int id = GUIUtility.GetControlID("LevelToolsSelect".GetHashCode(), FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            if (e.alt || Tools.viewToolActive) return;

            // Gizmos and arrows win: this only starts on empty space.
            if (e.type == EventType.MouseDown && e.button == 0 && HandleUtility.nearestControl == id)
            {
                dragging = true;
                dragStart = e.mousePosition;
                volumeStart = volumeEnd = GroundPoint(e.mousePosition, null);
                GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && dragging)
            {
                volumeEnd = GroundPoint(e.mousePosition, volumeStart.y);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && dragging)
            {
                dragging = false;
                GUIUtility.hotControl = 0;
                FinishSelect(e);
                e.Use();
            }

            if (e.type != EventType.Repaint || !dragging) return;
            Handles.color = Color.cyan;
            if (Selecting == Select.Volume)
            {
                Bounds v = Volume();
                Handles.DrawWireCube(v.center, v.size);
            }
            else
            {
                Handles.BeginGUI();
                Handles.DrawAAPolyLine(3f, dragStart, e.mousePosition);
                Handles.EndGUI();
            }
        }

        static Bounds Volume()
        {
            var b = new Bounds(volumeStart, Vector3.zero);
            b.Encapsulate(volumeEnd);
            b.Encapsulate(volumeStart + Vector3.up * VolumeHeight);
            return b;
        }

        static void FinishSelect(Event e)
        {
            var found = new List<Object>();
            if (Vector2.Distance(dragStart, e.mousePosition) < 4f)
            {
                GameObject hit = HandleUtility.PickGameObject(e.mousePosition, false);
                if (hit != null) found.Add(Unit(hit));
            }
            else
            {
                Bounds volume = Volume();
                volume.Expand(-0.02f); // do not catch the floor the box stands on
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    var go = r.gameObject;
                    if (SceneVisibilityManager.instance.IsHidden(go) || SceneVisibilityManager.instance.IsPickingDisabled(go)) continue;
                    bool inside = Selecting == Select.Volume
                        ? volume.Intersects(r.bounds)
                        : HandleUtility.WorldToGUIPointWithDepth(r.bounds.center).z > 0f
                          && LineCrosses(dragStart, e.mousePosition, ScreenRect(r.bounds));
                    if (inside) found.Add(Unit(go));
                }
            }

            // Same modifiers as Unity: Shift or Ctrl adds (a click on a selected object removes it).
            if (e.shift || e.control || e.command)
            {
                var all = Selection.objects.ToList();
                if (found.Count == 1 && all.Contains(found[0])) all.Remove(found[0]);
                else all.AddRange(found);
                found = all;
            }
            Selection.objects = found.Distinct().ToArray();
            if (KeepClosed) RestoreHierarchy();
        }

        // The prop itself (or the prefab it belongs to), never a plain grouping parent.
        static GameObject Unit(GameObject go)
        {
            var root = PrefabUtility.GetNearestPrefabInstanceRoot(go);
            return root != null ? root : go;
        }

        static Rect ScreenRect(Bounds b)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector2 p = HandleUtility.WorldToGUIPoint(corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static bool LineCrosses(Vector2 a, Vector2 b, Rect r)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 4f));
            for (int i = 0; i <= steps; i++)
                if (r.Contains(Vector2.Lerp(a, b, (float)i / steps))) return true;
            return false;
        }

        // ────────────────────────── Vertex display ────────────────────────

        static void VertexGUI(Event e, List<GameObject> current)
        {
            if (!ShowVertices || e.type != EventType.Repaint || current.Count == 0) return;
            var vertices = current.SelectMany(Vertices).ToList();
            Handles.color = Color.green;
            if (vertices.Count <= 3000)
                foreach (var v in vertices) Dot(v, 0.025f);

            if (GUIUtility.hotControl != 0) Dot(Tools.handlePosition, 0.08f);   // the vertex being dragged
            else if (Nearest(vertices, e.mousePosition, 40f, out Vector3 near)) Dot(near, 0.08f);
        }

        // Null if this Unity version does not expose it: then the V key is watched instead.
        static bool? UnityVertexDragging()
        {
            var property = typeof(Tools).GetProperty("vertexDragging", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return property != null ? (bool?)property.GetValue(null) : null;
        }

        static void Dot(Vector3 p, float size) =>
            Handles.DotHandleCap(0, p, Quaternion.identity, HandleUtility.GetHandleSize(p) * size, EventType.Repaint);

        static IEnumerable<Vector3> Vertices(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Matrix4x4 m = f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices) yield return m.MultiplyPoint3x4(v);
            }
        }

        static bool Nearest(IEnumerable<Vector3> vertices, Vector2 mouse, float pixels, out Vector3 nearest)
        {
            float best = pixels * pixels;
            bool found = false;
            nearest = Vector3.zero;
            foreach (var v in vertices)
            {
                Vector3 gui = HandleUtility.WorldToGUIPointWithDepth(v);
                if (gui.z < 0f) continue;
                float d = ((Vector2)gui - mouse).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = v;
                found = true;
            }
            return found;
        }

        // Point under the mouse on a horizontal plane. No height given: the surface under the mouse, else y = 0.
        static Vector3 GroundPoint(Vector2 mouse, float? height)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
            float y = height ?? 0f;
            if (height == null)
            {
                GameObject under = HandleUtility.PickGameObject(mouse, false);
                var r = under != null ? under.GetComponent<Renderer>() : null;
                if (r != null) y = r.bounds.max.y;
            }
            return new Plane(Vector3.up, new Vector3(0f, y, 0f)).Raycast(ray, out float d)
                ? ray.GetPoint(d) : ray.GetPoint(10f);
        }

        // ────────────────────────── Closed Hierarchy ──────────────────────
        // Unity has no public API for this, so it reaches into the Hierarchy window.

        static readonly List<(object data, object expanded)> remembered = new List<(object, object)>();

        static object Member(object owner, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (var t = owner?.GetType(); t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, flags | BindingFlags.DeclaredOnly);
                if (p != null) return p.GetValue(owner);
                var f = t.GetField(name, flags | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(owner);
            }
            return null;
        }

        static MethodInfo Method(object owner, string name) => owner?.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(m => m.Name == name);

        static void RememberHierarchy()
        {
            remembered.Clear();
            try
            {
                var type = typeof(Editor).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
                foreach (var window in Resources.FindObjectsOfTypeAll(type))
                {
                    object data = Member(Member(Member(window, "sceneHierarchy"), "treeView"), "data");
                    var get = Method(data, "GetExpandedIDs");
                    if (get == null || Method(data, "SetExpandedIDs") == null) { HierarchySupported = false; continue; }
                    remembered.Add((data, get.Invoke(data, null)));
                }
            }
            catch (System.Exception) { HierarchySupported = false; }
        }

        // The Hierarchy reacts a moment after the selection changes, so restore after that.
        static void RestoreHierarchy()
        {
            var saved = remembered.ToList();
            if (saved.Count == 0) return;
            void Apply()
            {
                try
                {
                    foreach (var (data, expanded) in saved) Method(data, "SetExpandedIDs").Invoke(data, new[] { expanded });
                    EditorApplication.RepaintHierarchyWindow();
                }
                catch (System.Exception) { HierarchySupported = false; }
            }
            EditorApplication.delayCall += () => { Apply(); EditorApplication.delayCall += Apply; };
        }
    }

    public class LevelToolsWindow : EditorWindow
    {
        Vector2 scroll;

        [MenuItem("Tools/Level Tools")]
        static void Open() => GetWindow<LevelToolsWindow>(MyGame.UI.ProjectInfo.Title("Level Tools"));

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();
            bool on = GUILayout.Toggle(LevelTools.On, LevelTools.On ? "Level Tools ON" : "Level Tools OFF", "Button", GUILayout.Height(30));
            if (EditorGUI.EndChangeCheck()) LevelTools.On = on;

            using (new EditorGUI.DisabledScope(!on))
            {
                Section("Duplicate arrows", () =>
                {
                    LevelTools.Horizontal = EditorGUILayout.Toggle("Horizontal (X / Z)", LevelTools.Horizontal);
                    LevelTools.Vertical = EditorGUILayout.Toggle("Vertical (Y)", LevelTools.Vertical);
                    LevelTools.LocalAxes = EditorGUILayout.Toggle("Follow object rotation", LevelTools.LocalAxes);
                    LevelTools.Gap = EditorGUILayout.FloatField("Gap between copies", LevelTools.Gap);
                    LevelTools.MinStep = EditorGUILayout.FloatField("Smallest step", LevelTools.MinStep);
                    LevelTools.MaxCopies = EditorGUILayout.IntSlider("Max copies per drag", LevelTools.MaxCopies, 1, 200);
                });
                Section("Selection", () =>
                {
                    LevelTools.Selecting = (LevelTools.Select)GUILayout.Toolbar((int)LevelTools.Selecting, new[] { "Unity", "Line", "Volume" });
                    if (LevelTools.Selecting == LevelTools.Select.Volume)
                        LevelTools.VolumeHeight = EditorGUILayout.FloatField("Volume height", LevelTools.VolumeHeight);
                    LevelTools.KeepClosed = EditorGUILayout.Toggle("Keep Hierarchy closed", LevelTools.KeepClosed);
                    if (LevelTools.KeepClosed && !LevelTools.HierarchySupported)
                        EditorGUILayout.HelpBox("This Unity version does not allow keeping the Hierarchy closed.", MessageType.Warning);
                });
                Section("Vertex snap (hold V)", () =>
                    LevelTools.ShowVertices = EditorGUILayout.Toggle("Show vertex points", LevelTools.ShowVertices));
            }
            if (GUI.changed) SceneView.RepaintAll();
            EditorGUILayout.EndScrollView();
        }

        static void Section(string title, System.Action body)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                body();
            }
        }
    }
}
