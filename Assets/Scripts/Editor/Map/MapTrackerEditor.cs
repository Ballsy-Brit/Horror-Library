#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MyGame.Map.EditorTools
{
    /// <summary>
    /// Calibration helpers on the MapTracker inspector:
    ///  1. Fit World Bounds: measures the level and writes MapData.worldBounds (matching the canvas shape).
    ///  2. Capture Top-Down Reference: renders the level from above at canvas size so you can trace your map over it.
    /// </summary>
    [CustomEditor(typeof(MapTracker))]
    public class MapTrackerEditor : Editor
    {
        float marginPercent = 5f;
        float cutHeight = 3f;
        float floorY = 0f;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var tracker = (MapTracker)target;
            var map = tracker.Map;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Map calibration", EditorStyles.boldLabel);

            if (map == null)
            {
                EditorGUILayout.HelpBox("Assign a Map Data first.", MessageType.Info);
                return;
            }

            // Warn when the world area has a different shape than the canvas (causes a drifting / distorted dot).
            float canvasAspect = map.canvasSize.x / Mathf.Max(1f, map.canvasSize.y);
            float worldAspect = map.worldBounds.width / Mathf.Max(0.0001f, map.worldBounds.height);
            if (Mathf.Abs(canvasAspect - worldAspect) / canvasAspect > 0.01f)
                EditorGUILayout.HelpBox(
                    $"World Bounds shape ({worldAspect:0.00}) does not match the canvas shape ({canvasAspect:0.00}). " +
                    "The map will look stretched and the player dot will drift. Click 'Fit World Bounds'.",
                    MessageType.Warning);

            marginPercent = EditorGUILayout.Slider("Margin (%)", marginPercent, 0f, 25f);

            if (GUILayout.Button("Fit World Bounds to Level"))
                FitBounds(tracker, map);

            EditorGUILayout.Space(4);
            floorY = EditorGUILayout.FloatField("Floor Y (m)", floorY);
            cutHeight = EditorGUILayout.FloatField("Cut Height above floor (m)", cutHeight);
            EditorGUILayout.HelpBox("Camera sits this far above the floor, so ceilings above it are not drawn. Use about wall height or a bit less.", MessageType.None);

            if (GUILayout.Button("Capture Top-Down Reference PNG"))
                Capture(map);
        }

        // ---------------------------------------------------------------

        void FitBounds(MapTracker tracker, MapData map)
        {
            if (!TryGetLevelBounds(tracker.CalibrationRoot, out Bounds b))
            {
                EditorUtility.DisplayDialog("Map", "No renderers found. Assign the level's parent to 'Calibration Root'.", "OK");
                return;
            }

            float m = 1f + (marginPercent / 100f) * 2f;
            float w = Mathf.Max(1f, b.size.x * m);
            float h = Mathf.Max(1f, b.size.z * m);

            // Expand (never shrink) to the canvas shape, so the scale is uniform and nothing is stretched.
            float aspect = map.canvasSize.x / Mathf.Max(1f, map.canvasSize.y);
            if (w / h < aspect) w = h * aspect; else h = w / aspect;

            Undo.RecordObject(map, "Fit map world bounds");
            map.worldBounds = new Rect(b.center.x - w * 0.5f, b.center.z - h * 0.5f, w, h);
            EditorUtility.SetDirty(map);
            floorY = b.min.y;

            Debug.Log($"[Map] World Bounds set to X {map.worldBounds.x:0.0}, Z {map.worldBounds.y:0.0}, size {w:0.0} x {h:0.0}. Floor Y = {floorY:0.0}.", map);
        }

        static bool TryGetLevelBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;

            var renderers = new List<Renderer>();
            if (root != null)
                renderers.AddRange(root.GetComponentsInChildren<Renderer>());
            else
                foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                    renderers.AddRange(go.GetComponentsInChildren<Renderer>());

            foreach (var r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has;
        }

        // ---------------------------------------------------------------

        void Capture(MapData map)
        {
            Rect r = map.worldBounds;
            int w = Mathf.Clamp(Mathf.RoundToInt(map.canvasSize.x), 64, 8192);
            int h = Mathf.Clamp(Mathf.RoundToInt(map.canvasSize.y), 64, 8192);

            var camGo = new GameObject("MapCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            var lightGo = new GameObject("MapCaptureLight") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture rt = null;
            Texture2D tex = null;

            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = r.height * 0.5f;
                cam.aspect = r.width / r.height;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = Mathf.Max(10f, cutHeight + 200f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.05f, 0.05f, 1f);
                // Looking straight down: image right = world +X, image top = world +Z (same as the map).
                camGo.transform.SetPositionAndRotation(
                    new Vector3(r.center.x, floorY + cutHeight, r.center.y),
                    Quaternion.Euler(90f, 0f, 0f));

                // Even light from above so dark horror interiors are readable for tracing.
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.None;
                light.intensity = 1.1f;
                lightGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                rt = RenderTexture.GetTemporary(w, h, 24);
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                string id = string.IsNullOrEmpty(map.regionId) ? map.name : map.regionId;
                string dir = "Assets/MapReferences";
                Directory.CreateDirectory(dir);
                string path = $"{dir}/{id}_reference.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                AssetDatabase.Refresh();
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                Debug.Log($"[Map] Saved top-down reference to {path} ({w}x{h}). Trace your map over it in Figma/Canva in a frame of exactly this size.", map);
            }
            finally
            {
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) DestroyImmediate(tex);
                DestroyImmediate(camGo);
                DestroyImmediate(lightGo);
            }
        }
    }
}
#endif
