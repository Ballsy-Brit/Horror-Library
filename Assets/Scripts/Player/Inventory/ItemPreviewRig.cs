using UnityEngine;

namespace MyGame.Player
{
    /// <summary>
    /// Off-screen 3D preview for ONE item: a camera (disabled, rendered manually), one small point light and the model,
    /// all parked far below the level. Cheap by design: single small RenderTexture, no shadows, renders only when asked.
    /// Used by the inventory screen (live rotation) and by the editor icon baker.
    /// </summary>
    public sealed class ItemPreviewRig : System.IDisposable
    {
        const float FarAway = -5000f;

        readonly GameObject root;
        readonly Camera cam;
        readonly Transform pivot, scaler;
        RenderTexture rt;
        GameObject model;
        float yaw, tilt;

        public RenderTexture Texture => rt;

        public ItemPreviewRig(int size = 256)
        {
            root = new GameObject("ItemPreviewRig") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = new Vector3(0f, FarAway, 0f);

            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            scaler = new GameObject("Scaler").transform;
            scaler.SetParent(pivot, false);

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -3.2f);   // looks along +Z at the pivot
            cam = camGo.AddComponent<Camera>();
            cam.enabled = false;                                          // we call Render() ourselves
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.allowHDR = false;
            cam.useOcclusionCulling = false;

            // A point light (not directional) so it cannot affect the real level.
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(-1.5f, 2f, -2.5f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;

            size = Mathf.Clamp(size, 64, 1024);
            rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
            cam.targetTexture = rt;
        }

        /// <summary>Copies the visible meshes of the item's preview prefab, centres and scales them to fit. False if there is nothing to show.</summary>
        public bool SetItem(ItemData data)
        {
            DestroyModel();
            if (data == null || data.previewPrefab == null) return false;

            pivot.localRotation = Quaternion.identity;
            scaler.localScale = Vector3.one;

            model = new GameObject("Model");
            model.transform.SetParent(scaler, false);
            CloneVisuals(data.previewPrefab, model.transform);

            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { DestroyModel(); return false; }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            // centre the bounds on the pivot, then scale the whole thing (around the pivot) to a unit size
            model.transform.localPosition = -pivot.InverseTransformPoint(b.center);
            float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float s = (max > 0.0001f ? 1f / max : 1f) * Mathf.Max(0.1f, data.previewZoom);
            scaler.localScale = Vector3.one * s;

            tilt = data.previewAngle.x;
            yaw = data.previewAngle.y;
            ApplyRotation();
            return true;
        }

        public void Rotate(float degrees) { yaw += degrees; ApplyRotation(); }
        public void SetYaw(float degrees) { yaw = degrees; ApplyRotation(); }

        void ApplyRotation() { pivot.localRotation = Quaternion.Euler(tilt, yaw, 0f); }

        public void Render()
        {
            if (cam != null && rt != null && model != null) cam.Render();
        }

        /// <summary>Renders once and copies the result to a readable texture (editor icon baking).</summary>
        public Texture2D Capture()
        {
            Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        static void CloneVisuals(GameObject prefab, Transform parent)
        {
            Matrix4x4 inv = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;

                var go = new GameObject(mf.name);
                go.transform.SetParent(parent, false);
                Matrix4x4 m = inv * mf.transform.localToWorldMatrix;
                go.transform.localPosition = m.GetColumn(3);
                go.transform.localRotation = m.rotation;
                go.transform.localScale = m.lossyScale;

                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        void DestroyModel()
        {
            if (model == null) return;
            if (Application.isPlaying) Object.Destroy(model); else Object.DestroyImmediate(model);
            model = null;
        }

        public void Dispose()
        {
            if (rt != null)
            {
                rt.Release();
                if (Application.isPlaying) Object.Destroy(rt); else Object.DestroyImmediate(rt);
                rt = null;
            }
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
            }
        }
    }
}
