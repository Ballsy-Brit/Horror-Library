using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyGame.World.EditorTools
{
    public class VertexPaintTool : EditorWindow
    {
        const string BakeRoot = "Assets/VertexPaintMeshes";

        enum Channel { Red, Green, Blue, Alpha }
        enum Scope { Selection, WholeScene }

        Channel channel;
        float radius = 1f, strength = 1f, flow = 0.25f, noise, noiseScale = 2f;
        bool painting, preview = true, onlySelected;
        Scope scope;
        Vector2 scroll;

        bool lockSurface = true, acrossObjects = true;

        // Everything cached about one mesh near the brush.
        class Target
        {
            public MeshFilter filter;
            public Renderer renderer;
            public Mesh mesh, original, preview;
            public Vector3[] verts, normals;
            public int[] tris;
            public Matrix4x4 matrix;
            public Vector4[] stroke;              // smooth (unrounded) paint during a stroke
            public VertexPaintStorage storage;
        }

        readonly Dictionary<MeshFilter, Target> targets = new Dictionary<MeshFilter, Target>();
        MeshFilter[] sceneMeshes;

        // Brush position, and the current stroke
        Target hovered;
        Vector3 brushPoint, brushNormal, lastPoint, planePoint, planeNormal;
        Vector2 mouse;
        bool hasBrush, stroking, erasing;
        double lastTime;

        [MenuItem("Tools/Vertex Paint Tool")]
        public static void ShowWindow() => GetWindow<VertexPaintTool>(MyGame.UI.ProjectInfo.Title("Vertex Paint"));

        void OnEnable()
        {
            SceneView.duringSceneGui += OnScene;
            Undo.undoRedoPerformed += OnUndo;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorApplication.playModeStateChanged += OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            EditorApplication.update += Tick;
            EditorApplication.hierarchyChanged += OnHierarchy;
        }

        void OnDisable()
        {
            Release();
            SceneView.duringSceneGui -= OnScene;
            Undo.undoRedoPerformed -= OnUndo;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload -= Release;
            EditorApplication.update -= Tick;
            EditorApplication.hierarchyChanged -= OnHierarchy;
        }

        void OnSceneSaving(Scene scene, string path) => Release();
        void OnPlayMode(PlayModeStateChange state) => Release();

        void OnUndo()
        {
            Release();
            foreach (var s in Find<VertexPaintStorage>(Scope.WholeScene)) s.Reload();
        }

        void Release()
        {
            EndStroke();
            ClearPreview();
            foreach (var target in targets.Values)
                if (target.preview != null) DestroyImmediate(target.preview);
            targets.Clear();
            sceneMeshes = null;
            hovered = null;
            hasBrush = false;
        }

        void OnHierarchy() => sceneMeshes = null;

        // Redraws continuously while the button is held, so holding still keeps building up.
        void Tick()
        {
            if (stroking) SceneView.RepaintAll();
        }

        // ───────────────────────────── Window ─────────────────────────────

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUI.BeginChangeCheck();
            painting = GUILayout.Toggle(painting, painting ? "Painting ON" : "Painting OFF", "Button", GUILayout.Height(28));
            if (EditorGUI.EndChangeCheck()) Release();

            channel = (Channel)EditorGUILayout.EnumPopup("Channel", channel);
            radius = EditorGUILayout.Slider("Radius", radius, 0.05f, 10f);
            strength = EditorGUILayout.Slider("Max Strength", strength, 0f, 1f);
            flow = EditorGUILayout.Slider("Flow", flow, 0.02f, 1f);
            noise = EditorGUILayout.Slider("Noise breakup", noise, 0f, 1f);
            noiseScale = EditorGUILayout.Slider("Noise scale", noiseScale, 0.2f, 10f);
            preview = EditorGUILayout.Toggle("Preview on hover", preview);
            onlySelected = EditorGUILayout.Toggle("Only paint selected", onlySelected);
            lockSurface = EditorGUILayout.Toggle(new GUIContent("Lock to surface",
                "While dragging, stay on the flat surface where the stroke started. Ignores sides, props and gaps."), lockSurface);
            acrossObjects = EditorGUILayout.Toggle(new GUIContent("Paint across objects",
                "Paint every mesh inside the brush, not only the one under the mouse."), acrossObjects);
            EditorGUILayout.HelpBox("Drag to paint; hold still to build up. Shift erases. [ and ] change the radius. Alt orbits.\n" +
                "The preview is visible on materials that read vertex color.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Bulk tools", EditorStyles.boldLabel);
            scope = (Scope)EditorGUILayout.EnumPopup("Apply to", scope);

            if (GUILayout.Button("Add paint storage")) Bulk("add", AddStorage);
            if (GUILayout.Button("Fill channel to Max Strength (with noise)")) Bulk("fill", Fill);
            if (GUILayout.Button("Clear channel")) Bulk("clear", ClearChannel);
            if (GUILayout.Button("Bake (keep storage)")) Bulk("bake", go => Bake(go, false));
            if (GUILayout.Button("Bake and remove storage")) Bulk("bake and remove storage from", go => Bake(go, true));
            if (GUILayout.Button("Remove storage (discard unbaked paint)")) Bulk("discard paint on", Remove);
            if (GUILayout.Button("Strip ProBuilder (keeps mesh and paint)")) Bulk("strip ProBuilder from", Strip);

            EditorGUILayout.Space();
            if (GUILayout.Button("Report scene size")) Report();

            EditorGUILayout.EndScrollView();
        }

        // ─────────────────────────── Scene view ───────────────────────────

        void OnScene(SceneView view)
        {
            if (!painting || EditorApplication.isPlaying) return;

            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) { HandleUtility.AddDefaultControl(id); return; }

            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.LeftBracket || e.keyCode == KeyCode.RightBracket))
            {
                radius = Mathf.Clamp(radius * (e.keyCode == KeyCode.RightBracket ? 1.15f : 0.87f), 0.05f, 10f);
                e.Use();
                Repaint();
            }

            if (e.alt && !stroking) { ClearPreview(); return; }

            if (e.isMouse) { mouse = e.mousePosition; erasing = e.shift; }

            if (e.type == EventType.MouseMove && !stroking)
            {
                ClearPreview();
                Locate();
                if (hasBrush && preview) ShowPreview();
                view.Repaint();
            }
            else if (e.type == EventType.MouseDown && e.button == 0)
            {
                ClearPreview();
                Locate();
                if (hasBrush) BeginStroke();
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && e.button == 0 && stroking)
            {
                // Picking must happen on a mouse event; painting happens once per frame, below.
                if (!lockSurface) Locate();
                view.Repaint();
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0 && stroking)
            {
                EndStroke();
                e.Use();
            }
            else if (e.type == EventType.MouseLeaveWindow && !stroking)
            {
                ClearPreview();
                hasBrush = false;
            }

            if (e.type != EventType.Repaint) return;
            if (stroking) PaintFrame();
            if (hasBrush)
            {
                Handles.color = erasing ? Color.magenta : Color.white;
                Handles.DrawWireDisc(brushPoint, brushNormal, radius);
                Handles.color = new Color(Handles.color.r, Handles.color.g, Handles.color.b, 0.35f);
                Handles.DrawWireDisc(brushPoint, brushNormal, radius * 0.5f);
            }
        }

        // Finds where the brush is.
        void Locate()
        {
            // Locked stroke: slide on the starting plane. Nothing in the way can move the brush.
            if (stroking && lockSurface)
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
                hasBrush = new Plane(planeNormal, planePoint).Raycast(ray, out float d);
                if (hasBrush) { brushPoint = ray.GetPoint(d); brushNormal = planeNormal; }
                return;
            }

            GameObject go = HandleUtility.PickGameObject(mouse, false);
            MeshFilter filter = go != null ? go.GetComponent<MeshFilter>() : null;
            hovered = filter != null && filter.sharedMesh != null && (!onlySelected || Selection.Contains(go))
                ? Get(filter) : null;
            hasBrush = hovered != null && Raycast(hovered, out brushPoint, out brushNormal);
        }

        Target Get(MeshFilter filter)
        {
            Matrix4x4 matrix = filter.transform.localToWorldMatrix;
            if (targets.TryGetValue(filter, out Target t))
            {
                if (t.mesh == filter.sharedMesh && t.matrix == matrix) return t;
                if (t.preview != null) DestroyImmediate(t.preview);
            }

            t = new Target { filter = filter, renderer = filter.GetComponent<Renderer>(), mesh = filter.sharedMesh, matrix = matrix };
            Vector3[] local = t.mesh.vertices;
            Vector3[] localNormals = t.mesh.normals;
            t.tris = t.mesh.triangles;
            t.verts = new Vector3[local.Length];
            t.normals = new Vector3[local.Length];
            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            for (int i = 0; i < local.Length; i++)
            {
                t.verts[i] = matrix.MultiplyPoint3x4(local[i]);
                if (i < localNormals.Length) t.normals[i] = normalMatrix.MultiplyVector(localNormals[i]).normalized;
            }
            targets[filter] = t;
            return t;
        }

        // Meshes whose bounds touch the brush.
        List<Target> Near(Vector3 from, Vector3 to)
        {
            var result = new List<Target>();
            if (!acrossObjects)
            {
                if (hovered != null && hovered.filter != null) result.Add(hovered);
                return result;
            }

            if (sceneMeshes == null) sceneMeshes = FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            var area = new Bounds(from, Vector3.zero);
            area.Encapsulate(to);
            area.Expand(radius * 2f);
            foreach (MeshFilter f in sceneMeshes)
            {
                if (f == null || f.sharedMesh == null) continue;
                var r = f.GetComponent<Renderer>();
                if (r == null || !r.enabled || !r.bounds.Intersects(area)) continue;
                if (SceneVisibilityManager.instance.IsHidden(f.gameObject) || SceneVisibilityManager.instance.IsPickingDisabled(f.gameObject)) continue;
                if (onlySelected && !Selection.Contains(f.gameObject)) continue;
                result.Add(Get(f));
            }
            return result;
        }

        // Works without colliders: tests the mouse ray against the mesh triangles.
        bool Raycast(Target target, out Vector3 point, out Vector3 normal)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
            Vector3[] verts = target.verts;
            int[] tris = target.tris;
            float best = float.MaxValue;
            point = normal = Vector3.zero;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], e1 = verts[tris[t + 1]] - a, e2 = verts[tris[t + 2]] - a;
                Vector3 p = Vector3.Cross(ray.direction, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                Vector3 s = ray.origin - a;
                float u = Vector3.Dot(s, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(ray.direction, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float d = Vector3.Dot(e2, q) / det;
                if (d <= 0f || d >= best) continue;
                Vector3 face = Vector3.Cross(e1, e2).normalized;
                if (Vector3.Dot(face, ray.direction) > 0f) continue; // back face
                best = d;
                point = ray.GetPoint(d);
                normal = face;
            }
            return best < float.MaxValue;
        }

        // ───────────────────────────── Painting ───────────────────────────

        // Paints a continuous line from 'from' to 'to'. Returns true if any vertex changed.
        bool Brush(Target t, Vector4[] paint, Vector3 from, Vector3 to, Vector3 normal, float amount, bool erase)
        {
            Vector3 line = to - from;
            float lengthSq = line.sqrMagnitude;
            float r2 = radius * radius;
            float depth = Mathf.Max(0.1f, radius * 0.25f);
            int c = (int)channel;
            float max = strength * 255f;
            bool any = false;

            int count = Mathf.Min(paint.Length, t.verts.Length);
            for (int i = 0; i < count; i++)
            {
                Vector3 v = t.verts[i];
                float along = lengthSq > 0f ? Mathf.Clamp01(Vector3.Dot(v - from, line) / lengthSq) : 0f;
                Vector3 offset = v - (from + line * along);
                float sq = offset.sqrMagnitude;
                if (sq > r2) continue;
                if (t.normals[i] != Vector3.zero && Vector3.Dot(t.normals[i], normal) < 0.2f) continue;
                if (lockSurface && Mathf.Abs(Vector3.Dot(offset, normal)) > depth) continue;

                float falloff = Mathf.SmoothStep(1f, 0f, Mathf.Sqrt(sq) / radius);
                float step = amount * falloff * Breakup(v) * 255f;
                float value = paint[i][c];
                if (erase) value = Mathf.Max(0f, value - step);
                else if (value < max) value = Mathf.Min(max, value + step);
                if (value == paint[i][c]) continue;

                Vector4 result = paint[i];
                result[c] = value;
                paint[i] = result;
                any = true;
            }
            return any;
        }

        float Breakup(Vector3 p)
        {
            if (noise <= 0f) return 1f;
            float x = p.x * noiseScale, y = p.y * noiseScale, z = p.z * noiseScale;
            float n = (Mathf.PerlinNoise(x, y) + Mathf.PerlinNoise(y + 17f, z) + Mathf.PerlinNoise(z, x + 41f)) / 3f;
            return Mathf.Lerp(1f, Mathf.Clamp01((n - 0.35f) * 3f), noise);
        }

        static Vector4[] ToSmooth(Color32[] colors)
        {
            var result = new Vector4[colors.Length];
            for (int i = 0; i < colors.Length; i++) result[i] = new Vector4(colors[i].r, colors[i].g, colors[i].b, colors[i].a);
            return result;
        }

        static void ToBytes(Vector4[] from, Color32[] to)
        {
            for (int i = 0; i < from.Length && i < to.Length; i++)
                to[i] = new Color32((byte)(from[i].x + 0.5f), (byte)(from[i].y + 0.5f), (byte)(from[i].z + 0.5f), (byte)(from[i].w + 0.5f));
        }

        Color32 Set(Color32 c, byte v)
        {
            if (channel == Channel.Red) c.r = v;
            else if (channel == Channel.Green) c.g = v;
            else if (channel == Channel.Blue) c.b = v;
            else c.a = v;
            return c;
        }

        static Color32[] CurrentColors(Target t)
        {
            var s = t.filter.GetComponent<VertexPaintStorage>();
            return s != null && s.Ready ? (Color32[])s.Colors.Clone() : VertexPaintStorage.StartColors(t.mesh);
        }

        void ShowPreview()
        {
            foreach (Target t in Near(brushPoint, brushPoint))
            {
                Color32[] colors = CurrentColors(t);
                Vector4[] paint = ToSmooth(colors);
                if (!Brush(t, paint, brushPoint, brushPoint, brushNormal, flow, erasing)) continue;
                ToBytes(paint, colors);

                // The mesh is copied once per object; after that only its colors change.
                if (t.preview == null)
                {
                    t.preview = Instantiate(t.mesh);
                    t.preview.hideFlags = HideFlags.HideAndDontSave;
                }
                t.preview.colors32 = colors;
                t.original = t.mesh;
                t.filter.sharedMesh = t.preview;
            }
        }

        void ClearPreview()
        {
            foreach (Target t in targets.Values)
                if (t.filter != null && t.preview != null && t.filter.sharedMesh == t.preview)
                    t.filter.sharedMesh = t.original;
        }

        void BeginStroke()
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Vertex Paint");
            planePoint = lastPoint = brushPoint;
            planeNormal = brushNormal;
            foreach (Target t in targets.Values) t.stroke = null;
            lastTime = EditorApplication.timeSinceStartup;
            stroking = true;
            Apply(brushPoint, brushPoint, flow * 0.25f); // a single click leaves a light dab
        }

        void PaintFrame()
        {
            double now = EditorApplication.timeSinceStartup;
            float elapsed = Mathf.Min((float)(now - lastTime), 0.05f);
            lastTime = now;

            if (lockSurface) Locate();
            if (!hasBrush) return;

            // Unlocked strokes can jump between surfaces: don't draw a line across the jump.
            if (Vector3.Distance(lastPoint, brushPoint) > radius * 4f) lastPoint = brushPoint;

            // Builds with time when held still, and with distance when moving, so fast strokes stay even.
            float amount = flow * Mathf.Max(elapsed * 4f, Vector3.Distance(lastPoint, brushPoint) / radius * 0.5f);
            Apply(lastPoint, brushPoint, amount);
            lastPoint = brushPoint;
        }

        void Apply(Vector3 from, Vector3 to, float amount)
        {
            foreach (Target near in Near(from, to))
            {
                Target t = near;
                bool first = t.stroke == null;
                Vector4[] paint = first ? ToSmooth(CurrentColors(t)) : t.stroke;
                if (!Brush(t, paint, from, to, brushNormal, amount, erasing)) continue;

                // Storage is added only to meshes the brush really touches.
                if (first)
                {
                    t.storage = GetStorage(t.filter.gameObject);
                    if (t.storage == null || !t.storage.Ready) continue;
                    t.mesh = t.filter.sharedMesh;
                    t.stroke = paint;
                }
                ToBytes(t.stroke, t.storage.Colors);
                t.storage.Show();
            }
        }

        void EndStroke()
        {
            if (!stroking) return;
            stroking = false;
            foreach (Target t in targets.Values)
            {
                if (t.stroke != null && t.storage != null) Save(t.storage);
                t.stroke = null;
            }
            Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
        }

        static void Save(VertexPaintStorage s)
        {
            Undo.RegisterCompleteObjectUndo(s, "Vertex Paint");
            s.Commit();
            EditorUtility.SetDirty(s);
            PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            EditorSceneManager.MarkSceneDirty(s.gameObject.scene);
        }

        static VertexPaintStorage GetStorage(GameObject go)
        {
            var s = go.GetComponent<VertexPaintStorage>();
            return s != null ? s : Undo.AddComponent<VertexPaintStorage>(go);
        }

        // ──────────────────────────── Bulk tools ──────────────────────────

        static List<T> Find<T>(Scope where) where T : Component
        {
            var result = new List<T>();
            if (where == Scope.WholeScene)
                result.AddRange(FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            else
                foreach (GameObject go in Selection.gameObjects)
                    if (!EditorUtility.IsPersistent(go))
                        foreach (T c in go.GetComponentsInChildren<T>(true))
                            if (!result.Contains(c)) result.Add(c);
            return result;
        }

        void Bulk(string verb, System.Action<GameObject> action)
        {
            Release();
            var objects = new List<GameObject>();
            foreach (var mf in Find<MeshFilter>(scope))
                if (mf.sharedMesh != null) objects.Add(mf.gameObject);

            if (objects.Count == 0) { ShowNotification(new GUIContent("No meshes found")); return; }
            if (!EditorUtility.DisplayDialog("Vertex Paint",
                    $"This will {verb} up to {objects.Count} object(s). Commit your project first.", "Continue", "Cancel")) return;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Vertex Paint: " + verb);
            try
            {
                for (int i = 0; i < objects.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Vertex Paint", objects[i].name, (float)i / objects.Count)) break;
                    action(objects[i]);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(Undo.GetCurrentGroup());
            }
        }

        void AddStorage(GameObject go) => GetStorage(go);

        void Fill(GameObject go)
        {
            var s = GetStorage(go);
            if (s == null || !s.Ready) return;
            Matrix4x4 m = go.transform.localToWorldMatrix;
            Vector3[] local = s.SourceMesh.vertices;
            for (int i = 0; i < s.Colors.Length && i < local.Length; i++)
                s.Colors[i] = Set(s.Colors[i], (byte)Mathf.RoundToInt(strength * 255f * Breakup(m.MultiplyPoint3x4(local[i]))));
            Save(s);
        }

        void ClearChannel(GameObject go)
        {
            var s = go.GetComponent<VertexPaintStorage>();
            if (s == null || !s.Ready) return;
            for (int i = 0; i < s.Colors.Length; i++) s.Colors[i] = Set(s.Colors[i], 0);
            Save(s);
        }

        static void Remove(GameObject go)
        {
            var s = go.GetComponent<VertexPaintStorage>();
            if (s == null) return;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Undo.DestroyObjectImmediate(s);
        }

        public static void Bake(GameObject go, bool removeStorage)
        {
            var s = go.GetComponent<VertexPaintStorage>();
            if (s == null || !s.Ready) return;

            Mesh source = s.SourceMesh;
            Mesh baked = Instantiate(s.WorkingMesh);
            baked.hideFlags = HideFlags.None;

            // Re-baking an object overwrites its own baked mesh, unless another object also uses it.
            Mesh asset = source;
            string path = AssetDatabase.GetAssetPath(source);
            if (path.StartsWith(BakeRoot) && !SharedByOthers(source, go))
            {
                baked.name = source.name;
                EditorUtility.CopySerialized(baked, asset);
                DestroyImmediate(baked);
                EditorUtility.SetDirty(asset);
            }
            else
            {
                asset = SaveNew(baked, go);
            }

            var filter = go.GetComponent<MeshFilter>();
            if (removeStorage) Undo.DestroyObjectImmediate(s);
            else
            {
                Undo.RegisterCompleteObjectUndo(s, "Bake Vertex Paint");
                s.UseBakedMesh(asset);
                EditorUtility.SetDirty(s);
                PrefabUtility.RecordPrefabInstancePropertyModifications(s);
            }
            Undo.RecordObject(filter, "Bake Vertex Paint");
            filter.sharedMesh = asset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static bool SharedByOthers(Mesh mesh, GameObject owner)
        {
            foreach (var s in Find<VertexPaintStorage>(Scope.WholeScene))
                if (s.gameObject != owner && s.SourceMesh == mesh) return true;
            foreach (var f in Find<MeshFilter>(Scope.WholeScene))
                if (f.gameObject != owner && f.sharedMesh == mesh) return true;
            return false;
        }

        static Mesh SaveNew(Mesh mesh, GameObject go)
        {
            string scene = string.IsNullOrEmpty(go.scene.name) ? "Unsaved" : go.scene.name;
            string folder = BakeRoot + "/" + scene;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            string safe = string.Join("_", go.name.Split(Path.GetInvalidFileNameChars()));
            mesh.name = safe + "_Paint";
            AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{mesh.name}.asset"));
            return mesh;
        }

        // ProBuilder is found by type name, so this compiles with or without the package.
        static bool IsProBuilder(Component c) =>
            c != null && c.GetType().Namespace != null && c.GetType().Namespace.StartsWith("UnityEngine.ProBuilder");

        static void Strip(GameObject go)
        {
            var parts = new List<Component>();
            foreach (var c in go.GetComponents<Component>())
                if (IsProBuilder(c)) parts.Add(c);
            if (parts.Count == 0) return;

            var filter = go.GetComponent<MeshFilter>();
            Mesh copy = Instantiate(filter.sharedMesh); // includes the paint
            copy.hideFlags = HideFlags.None;
            Remove(go);

            // ProBuilderMesh goes last because the other ProBuilder components need it.
            parts.Sort((a, b) => (a.GetType().Name == "ProBuilderMesh" ? 1 : 0)
                .CompareTo(b.GetType().Name == "ProBuilderMesh" ? 1 : 0));
            foreach (var c in parts) Undo.DestroyObjectImmediate(c);

            Mesh asset = SaveNew(copy, go);
            Undo.RecordObject(filter, "Strip ProBuilder");
            filter.sharedMesh = asset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            var collider = go.GetComponent<MeshCollider>();
            if (collider != null)
            {
                Undo.RecordObject(collider, "Strip ProBuilder");
                collider.sharedMesh = asset;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static void Report()
        {
            var storages = Find<VertexPaintStorage>(Scope.WholeScene);
            long characters = 0;
            foreach (var s in storages) characters += s.SavedCharacters;
            int proBuilder = 0;
            foreach (var f in Find<MeshFilter>(Scope.WholeScene))
                foreach (var c in f.GetComponents<Component>())
                    if (IsProBuilder(c) && c.GetType().Name == "ProBuilderMesh") proBuilder++;

            string path = SceneManager.GetActiveScene().path;
            string file = File.Exists(path) ? $"{new FileInfo(path).Length / 1048576f:F1} MB (as last saved)" : "not saved yet";
            EditorUtility.DisplayDialog("Scene size",
                $"Scene file: {file}\nPainted-data objects: {storages.Count}\n" +
                $"Paint data: {characters / 1048576f:F2} MB\nProBuilder meshes (stored in the scene): {proBuilder}\n\n" +
                "GitHub rejects single files over 100 MB.", "OK");
        }
    }

    [CustomEditor(typeof(VertexPaintStorage)), CanEditMultipleObjects]
    public class VertexPaintStorageInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            var s = (VertexPaintStorage)target;
            if (targets.Length == 1)
                EditorGUILayout.HelpBox(s.Ready
                    ? $"{s.Colors.Length} vertices, {s.SavedCharacters / 1024f:F1} KB of paint saved in the scene."
                    : "No usable mesh on this object.", MessageType.Info);

            if (GUILayout.Button("Open Vertex Paint Tool")) VertexPaintTool.ShowWindow();
            if (GUILayout.Button("Bake and remove storage"))
            {
                foreach (Object o in targets)
                    VertexPaintTool.Bake(((VertexPaintStorage)o).gameObject, true);
                AssetDatabase.SaveAssets();
                GUIUtility.ExitGUI();
            }
        }
    }
}
