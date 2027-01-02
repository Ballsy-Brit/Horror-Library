// Place this file in any folder named "Editor" (e.g. Assets/Editor/ContinuousColliderBuilder.cs)
// Open via: Tools > Continuous Collider Builder
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MyGame.World.EditorTools
{
    public class ContinuousColliderBuilder : EditorWindow
    {
        enum Mode { MergedBoxColliders, CombinedMeshCollider }
        enum ExistingAction { Keep, Disable, Remove }

        Mode mode = Mode.MergedBoxColliders;
        ExistingAction existingColliders = ExistingAction.Disable;
        bool onlyActiveRenderers = true;
        bool includeChildren = true;
        bool isTrigger = false;
        PhysicsMaterial physMaterial;           // Unity 6: rename to PhysicsMaterial if you get a warning
        string outputName = "MergedColliders";
        bool saveMeshAsset = true;
        bool convexMesh = false;
        float snapEpsilon = 0.0005f;
        int maxCells = 4_000_000;
        float rotationTolerance = 0.5f;        // degrees away from 90° multiples that triggers a warning

        [MenuItem("Tools/Continuous Collider Builder")]
        static void Open() => GetWindow<ContinuousColliderBuilder>(MyGame.UI.ProjectInfo.Title("Collider Builder"));

        void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Select your floor / wall / ceiling prefab instances, pick a mode and press Build.\n" +
                "Box mode: exact grid-based coverage, merged into the fewest boxes the greedy pass can find, with no collider outside the mesh bounds.\n" +
                "Mesh mode: one combined MeshCollider for the whole selection.",
                MessageType.Info);

            mode = (Mode)EditorGUILayout.EnumPopup("Collider Type", mode);
            existingColliders = (ExistingAction)EditorGUILayout.EnumPopup("Existing Colliders", existingColliders);
            includeChildren = EditorGUILayout.Toggle("Include Children", includeChildren);
            onlyActiveRenderers = EditorGUILayout.Toggle("Skip Inactive Renderers", onlyActiveRenderers);
            outputName = EditorGUILayout.TextField("Output Object Name", outputName);
            isTrigger = EditorGUILayout.Toggle("Is Trigger", isTrigger);
            physMaterial = (PhysicsMaterial)EditorGUILayout.ObjectField("Physic Material", physMaterial, typeof(PhysicsMaterial), false);

            if (mode == Mode.MergedBoxColliders)
            {
                snapEpsilon = EditorGUILayout.FloatField(new GUIContent("Snap Epsilon", "Coordinates closer than this are treated as equal. Fixes tiny gaps from float error."), snapEpsilon);
                maxCells = EditorGUILayout.IntField("Max Grid Cells", maxCells);
            }
            else
            {
                convexMesh = EditorGUILayout.Toggle("Convex", convexMesh);
                saveMeshAsset = EditorGUILayout.Toggle("Save Mesh As Asset", saveMeshAsset);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Selected objects: {Selection.gameObjects.Length}");

            using (new EditorGUI.DisabledScope(Selection.gameObjects.Length == 0))
            {
                if (GUILayout.Button("Build Collider", GUILayout.Height(32)))
                    Build();
            }
        }

        // ---------------------------------------------------------------- common

        List<Renderer> GatherRenderers()
        {
            var result = new HashSet<Renderer>();
            foreach (var go in Selection.gameObjects)
            {
                if (!go.scene.IsValid()) continue; // ignore project assets
                var rs = includeChildren ? go.GetComponentsInChildren<Renderer>(true) : go.GetComponents<Renderer>();
                foreach (var r in rs)
                {
                    if (!(r is MeshRenderer) ) continue;
                    if (onlyActiveRenderers && (!r.enabled || !r.gameObject.activeInHierarchy)) continue;
                    if (r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null) continue;
                    result.Add(r);
                }
            }
            return result.ToList();
        }

        void HandleExisting(List<Renderer> renderers)
        {
            if (existingColliders == ExistingAction.Keep) return;
            var cols = new HashSet<Collider>();
            foreach (var r in renderers)
                foreach (var c in r.GetComponents<Collider>())
                    cols.Add(c);

            foreach (var c in cols)
            {
                if (existingColliders == ExistingAction.Remove) Undo.DestroyObjectImmediate(c);
                else { Undo.RecordObject(c, "Disable collider"); c.enabled = false; }
            }
        }

        GameObject CreateHost(List<Renderer> renderers)
        {
            var host = new GameObject(outputName);
            Undo.RegisterCreatedObjectUndo(host, "Create merged collider host");

            // Parent under the common parent of the selection (if any), keep identity world transform.
            Transform commonParent = Selection.gameObjects[0].transform.parent;
            if (commonParent != null && Selection.gameObjects.All(g => g.transform.parent == commonParent))
                host.transform.SetParent(commonParent, false);

            host.transform.position = Vector3.zero;
            host.transform.rotation = Quaternion.identity;
            host.transform.localScale = Vector3.one;

            // If the parent is scaled/rotated, world-space identity is not guaranteed by SetParent(false).
            // Force world identity then compensate scale warning.
            if (commonParent != null && (commonParent.lossyScale != Vector3.one || commonParent.rotation != Quaternion.identity))
                Debug.LogWarning("[ColliderBuilder] The parent is rotated/scaled. Output uses world coordinates and may not match exactly. Consider selecting objects under an unscaled parent.");

            var first = renderers[0].gameObject;
            host.layer = first.layer;
            try { host.tag = first.tag; } catch { }
            GameObjectUtility.SetStaticEditorFlags(host, GameObjectUtility.GetStaticEditorFlags(first));
            return host;
        }

        void Build()
        {
            var renderers = GatherRenderers();
            if (renderers.Count == 0)
            {
                EditorUtility.DisplayDialog("Collider Builder", "No mesh renderers found in the selection.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();

            try
            {
                if (mode == Mode.MergedBoxColliders) BuildBoxes(renderers);
                else BuildMesh(renderers);
            }
            catch (Exception e)
            {
                Debug.LogError("[ColliderBuilder] " + e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Undo.CollapseUndoOperations(group);
        }

        // ---------------------------------------------------------------- mesh mode

        void BuildMesh(List<Renderer> renderers)
        {
            var combine = new List<CombineInstance>();
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
                {
                    combine.Add(new CombineInstance
                    {
                        mesh = mf.sharedMesh,
                        subMeshIndex = sub,
                        transform = mf.transform.localToWorldMatrix
                    });
                }
            }

            var mesh = new Mesh { name = outputName + "_Mesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(combine.ToArray(), true, true);
            mesh.RecalculateBounds();

            if (saveMeshAsset)
            {
                const string dir = "Assets/GeneratedColliders";
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{outputName}_Mesh.asset");
                AssetDatabase.CreateAsset(mesh, path);
                AssetDatabase.SaveAssets();
            }

            HandleExisting(renderers);
            var host = CreateHost(renderers);
            var mc = Undo.AddComponent<MeshCollider>(host);
            mc.sharedMesh = mesh;
            mc.convex = convexMesh;
            mc.isTrigger = isTrigger && convexMesh;
            if (physMaterial) mc.sharedMaterial = physMaterial;

            Selection.activeGameObject = host;
            Debug.Log($"[ColliderBuilder] Created 1 MeshCollider from {renderers.Count} renderers ({mesh.vertexCount} verts).");
        }

        // ---------------------------------------------------------------- box mode

        void BuildBoxes(List<Renderer> renderers)
        {
            // 1) Collect world AABBs, quantized to epsilon.
            var boxes = new List<Bounds>();
            int rotatedWarnings = 0;
            foreach (var r in renderers)
            {
                if (!IsAxisAligned(r.transform.rotation)) rotatedWarnings++;
                boxes.Add(r.bounds);
            }
            if (rotatedWarnings > 0)
                Debug.LogWarning($"[ColliderBuilder] {rotatedWarnings} object(s) are not rotated in 90° steps. Their world AABB is used, which may be larger than the mesh. Use Mesh mode for those.");

            // 2) Coordinate compression: every unique min/max edge becomes a grid line.
            var xs = new SortedSet<float>(); var ys = new SortedSet<float>(); var zs = new SortedSet<float>();
            var q = boxes.Select(b => (min: Quant(b.min), max: Quant(b.max))).ToList();
            foreach (var b in q)
            {
                xs.Add(b.min.x); xs.Add(b.max.x);
                ys.Add(b.min.y); ys.Add(b.max.y);
                zs.Add(b.min.z); zs.Add(b.max.z);
            }
            float[] X = xs.ToArray(), Y = ys.ToArray(), Z = zs.ToArray();
            int nx = X.Length - 1, ny = Y.Length - 1, nz = Z.Length - 1;
            if (nx <= 0 || ny <= 0 || nz <= 0)
            {
                Debug.LogWarning("[ColliderBuilder] Degenerate bounds (flat in one axis). Nothing built.");
                return;
            }
            long total = (long)nx * ny * nz;
            if (total > maxCells)
            {
                EditorUtility.DisplayDialog("Collider Builder",
                    $"Grid would have {total:N0} cells (limit {maxCells:N0}). Select fewer objects, or use a mesh collider.", "OK");
                return;
            }

            // 3) Mark occupied cells.
            var occ = new bool[nx * ny * nz];
            int Idx(int x, int y, int z) => x + nx * (y + ny * z);
            foreach (var b in q)
            {
                int x0 = Array.BinarySearch(X, b.min.x), x1 = Array.BinarySearch(X, b.max.x);
                int y0 = Array.BinarySearch(Y, b.min.y), y1 = Array.BinarySearch(Y, b.max.y);
                int z0 = Array.BinarySearch(Z, b.min.z), z1 = Array.BinarySearch(Z, b.max.z);
                for (int z = z0; z < z1; z++)
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                            occ[Idx(x, y, z)] = true;
            }

            // 4) Greedy merge into boxes. Try all 6 axis orders, keep the one with the fewest boxes.
            List<(Vector3 min, Vector3 max)> best = null;
            int[][] orders = { new[]{0,1,2}, new[]{0,2,1}, new[]{1,0,2}, new[]{1,2,0}, new[]{2,0,1}, new[]{2,1,0} };
            foreach (var order in orders)
            {
                var result = GreedyMerge(occ, nx, ny, nz, X, Y, Z, order);
                if (best == null || result.Count < best.Count) best = result;
            }

            // 5) Spawn colliders.
            HandleExisting(renderers);
            var host = CreateHost(renderers);
            foreach (var (min, max) in best)
            {
                var bc = Undo.AddComponent<BoxCollider>(host);
                bc.center = (min + max) * 0.5f;
                bc.size = max - min;
                bc.isTrigger = isTrigger;
                if (physMaterial) bc.sharedMaterial = physMaterial;
            }

            Selection.activeGameObject = host;
            Debug.Log($"[ColliderBuilder] Created {best.Count} BoxCollider(s) from {renderers.Count} renderers (grid {nx}x{ny}x{nz}).");
        }

        static List<(Vector3, Vector3)> GreedyMerge(bool[] occ, int nx, int ny, int nz, float[] X, float[] Y, float[] Z, int[] order)
        {
            var used = new bool[occ.Length];
            int[] n = { nx, ny, nz };
            int Idx(int x, int y, int z) => x + nx * (y + ny * z);
            bool Free(int[] c) { int i = Idx(c[0], c[1], c[2]); return occ[i] && !used[i]; }

            var output = new List<(Vector3, Vector3)>();
            int a0 = order[0], a1 = order[1], a2 = order[2]; // a0 grows first, then a1, then a2
            var c = new int[3];

            for (c[a2] = 0; c[a2] < n[a2]; c[a2]++)
            for (c[a1] = 0; c[a1] < n[a1]; c[a1]++)
            for (c[a0] = 0; c[a0] < n[a0]; c[a0]++)
            {
                if (!Free(c)) continue;
                var start = (int[])c.Clone();
                var end = (int[])c.Clone();

                // grow along a0
                while (end[a0] + 1 < n[a0]) { var t = (int[])end.Clone(); t[a0]++; if (!Free(t)) break; end[a0]++; }

                // grow along a1 (whole row must be free)
                while (end[a1] + 1 < n[a1])
                {
                    bool ok = true; int row = end[a1] + 1;
                    for (int i = start[a0]; i <= end[a0] && ok; i++)
                    { var t = new int[3]; t[a0] = i; t[a1] = row; t[a2] = start[a2]; ok = Free(t); }
                    if (!ok) break;
                    end[a1]++;
                }

                // grow along a2 (whole slab must be free)
                while (end[a2] + 1 < n[a2])
                {
                    bool ok = true; int layer = end[a2] + 1;
                    for (int j = start[a1]; j <= end[a1] && ok; j++)
                    for (int i = start[a0]; i <= end[a0] && ok; i++)
                    { var t = new int[3]; t[a0] = i; t[a1] = j; t[a2] = layer; ok = Free(t); }
                    if (!ok) break;
                    end[a2]++;
                }

                // mark used
                for (int k = start[2]; k <= end[2]; k++)
                for (int j = start[1]; j <= end[1]; j++)
                for (int i = start[0]; i <= end[0]; i++)
                    used[Idx(i, j, k)] = true;

                output.Add((
                    new Vector3(X[start[0]], Y[start[1]], Z[start[2]]),
                    new Vector3(X[end[0] + 1], Y[end[1] + 1], Z[end[2] + 1])));
            }
            return output;
        }

        Vector3 Quant(Vector3 v) => new Vector3(Q(v.x), Q(v.y), Q(v.z));
        float Q(float f) => Mathf.Round(f / snapEpsilon) * snapEpsilon;

        bool IsAxisAligned(Quaternion rot)
        {
            Vector3 e = rot.eulerAngles;
            return Near90(e.x) && Near90(e.y) && Near90(e.z);
        }
        bool Near90(float a) { float m = Mathf.Abs(a % 90f); return m < rotationTolerance || 90f - m < rotationTolerance; }
    }
}
#endif
