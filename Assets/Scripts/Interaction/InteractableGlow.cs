using System.Collections.Generic;
using UnityEngine;
using MyGame.Saving;
using Object = UnityEngine.Object;

namespace MyGame.Interaction
{
    /// <summary>
    /// Highlight for interactable objects, independent of the object's own materials.
    ///
    /// Stage 1  IDLE      subtle glow (set Idle Intensity to 0 to turn it off)
    /// Stage 2  FOCUSED   stronger glow while the player's raycast is on the interactable
    /// Stage 3  CONSUMED  fades out after a successful interaction (toggle: Disable After Interaction)
    ///
    /// Put it on the object that should glow (e.g. only the door KNOB). The interactable script
    /// (door, collectible...) can be on this object, a parent, or assigned in 'Interactable Override'.
    ///
    /// It draws the object's mesh again with the Interactable Glow shader (Graphics.DrawMesh), so the original
    /// materials are never touched and nothing has to use the glow shader. Only MeshRenderer + MeshFilter
    /// are supported (not SkinnedMeshRenderer).
    ///
    /// Looked-at detection is built in (a ray from the screen centre), nothing to hook up.
    /// Optional: call InteractableGlow.SetFocus(x) from your own interaction script to drive the focus yourself,
    /// and InteractableGlow.NotifyInteracted(x) after a successful OnInteract for objects that don't notify it already.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Practice3D/Interactable Glow")]
    public class InteractableGlow : MonoBehaviour
    {
        // ------------------------------------------------------------------ static API
        static readonly List<InteractableGlow> Active = new List<InteractableGlow>();
        static Object focused;
        static Material fallbackMaterial;
        static bool shaderMissingLogged;

        static readonly int ColorId = Shader.PropertyToID("_GlowColor");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int InflateId = Shader.PropertyToID("_Inflate");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active.Clear(); focused = null; externalFocus = false; probeFrame = -1; fallbackMaterial = null; shaderMissingLogged = false; }

        static float focusedDistance;
        static bool externalFocus;          // true once a player script calls SetFocus: then auto-detection is skipped
        static int probeFrame = -1;
        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>OPTIONAL. Only needed if you want your own interaction script to drive the focus instead of the
        /// built-in look detection. Pass the looked-at interactable every frame (null when none).</summary>
        public static void SetFocus(object interactable)
        {
            externalFocus = true;
            focused = interactable as Object;
            focusedDistance = 0f;
        }

        public static void ClearFocus() { focused = null; }

        // Built-in detection: one ray from the middle of the screen per frame, shared by all glows.
        static void ProbeFocus(Camera cam)
        {
            if (externalFocus || probeFrame == Time.frameCount) return;
            probeFrame = Time.frameCount;
            focused = null;
            if (cam == null) return;

            int n = Physics.RaycastNonAlloc(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), hits, 50f,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            Collider bestCol = null;
            Transform camRoot = cam.transform.root;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || hits[i].distance >= best) continue;
                bool hasInteractable = c.GetComponentInParent<IInteractable>() != null;
                if (c.isTrigger && !hasInteractable) continue;                          // ignore plain trigger zones
                if (!hasInteractable && c.transform.root == camRoot) continue;          // ignore the player's own colliders
                best = hits[i].distance;
                bestCol = c;
            }
            if (bestCol != null)
            {
                focused = bestCol.GetComponentInParent<IInteractable>() as Object;
                focusedDistance = best;
            }
        }

        /// <summary>Call after a SUCCESSFUL interaction. Glows with 'Disable After Interaction' fade out.</summary>
        public static void NotifyInteracted(object interactable)
        {
            var target = interactable as Object;
            if (target == null) return;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var g = Active[i];
                if (g != null && g.owner == target) g.OnOwnerInteracted();
            }
        }

        // ------------------------------------------------------------------ settings
        [Header("What glows")]
        [Tooltip("Leave empty to use the MeshRenderer(s) on this object (and its children if the toggle below is on).")]
        [SerializeField] private Renderer[] renderers;
        [SerializeField] private bool includeChildren = true;

        [Header("Interactable link")]
        [Tooltip("Optional. The interactable script this glow belongs to. Empty = the first IInteractable on this object or a parent.")]
        [SerializeField] private MonoBehaviour interactableOverride;

        [Header("Idle glow (stage 1)")]
        [Tooltip("Master switch for the subtle always-on glow.")]
        [SerializeField] private bool enableIdleGlow = true;
        [ColorUsage(true, true)] [SerializeField] private Color idleColor = new Color(0.35f, 0.75f, 1f, 1f);
        [Min(0f)] [SerializeField] private float idleIntensity = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float idlePulseAmount = 0.25f;
        [Min(0f)] [SerializeField] private float idlePulseSpeed = 1.2f;

        [Header("Looked-at glow (stage 2)")]
        [Tooltip("Master switch for the glow while the player looks at the object.")]
        [SerializeField] private bool enableFocusGlow = true;
        [Tooltip("Looked-at glow only shows when the object is closer than this (use your interaction range).")]
        [Min(0.1f)] [SerializeField] private float lookDistance = 3f;
        [ColorUsage(true, true)] [SerializeField] private Color focusColor = new Color(0.6f, 0.9f, 1f, 1f);
        [Min(0f)] [SerializeField] private float focusIntensity = 2.5f;
        [Range(0f, 1f)] [SerializeField] private float focusPulseAmount = 0.1f;
        [Min(0f)] [SerializeField] private float focusPulseSpeed = 3f;

        [Header("After interaction (stage 3)")]
        [Tooltip("ON: the glow fades out for good after a successful interaction. OFF: it keeps glowing (switches, save points...).")]
        [SerializeField] private bool disableAfterInteraction = true;
        [Tooltip("Remember in the save file that this glow was switched off.")]
        [SerializeField] private bool rememberInSave = true;
        [Min(0.01f)] [SerializeField] private float disableFadeTime = 0.35f;

        [Header("Look")]
        [Range(0.1f, 10f)] [SerializeField] private float rimPower = 3f;
        [Tooltip("How much the glow also covers flat faces (0 = edges only).")]
        [Range(0f, 1f)] [SerializeField] private float flatFill = 0.15f;
        [Tooltip("Grows the glow shell outward a little (world units).")]
        [Range(0f, 0.05f)] [SerializeField] private float inflate = 0.003f;
        [Tooltip("How fast it blends between idle and looked-at (higher = faster).")]
        [Min(0.1f)] [SerializeField] private float blendSpeed = 8f;

        [Header("Rendering")]
        [Tooltip("Material using the 'Practice3D/Interactable Glow' shader. Auto-filled when the component is added if a material named InteractableGlow exists.")]
        [SerializeField] private Material glowMaterial;
        [Tooltip("Only this camera draws the glow (so inventory 3D previews never glow). Empty = Camera.main.")]
        [SerializeField] private Camera targetCamera;

        // ------------------------------------------------------------------ runtime state
        struct Entry { public Renderer renderer; public MeshFilter filter; }
        readonly List<Entry> entries = new List<Entry>();
        MaterialPropertyBlock block;
        Object owner;
        float focusAmount;
        float aliveAmount = 1f;
        bool consumed;
        float phase;
        bool skinnedWarned;

        string SaveKey => "glowoff:" + SaveId.For(this);

        public bool IsConsumed => consumed;

        // ------------------------------------------------------------------ lifecycle
        void Awake()
        {
            block = new MaterialPropertyBlock();
            phase = Random.value * Mathf.PI * 2f;
            GetMaterial();
        }

        void OnEnable()
        {
            if (block == null) block = new MaterialPropertyBlock();
            Active.Add(this);
            ResolveOwner();
            RefreshRenderers();

            if (disableAfterInteraction && rememberInSave && WorldState.HasFlag(SaveKey))
            {
                consumed = true;
                aliveAmount = 0f;
            }
        }

        void OnDisable() { Active.Remove(this); }

        void ResolveOwner()
        {
            if (interactableOverride != null) { owner = interactableOverride; return; }
            var i = GetComponentInParent<IInteractable>(true);
            owner = i as Object;
        }

        /// <summary>Re-scan the renderers (call it if you swap meshes or add children at runtime).</summary>
        public void RefreshRenderers()
        {
            entries.Clear();
            Renderer[] src = (renderers != null && renderers.Length > 0)
                ? renderers
                : (includeChildren ? GetComponentsInChildren<Renderer>(true) : GetComponents<Renderer>());

            for (int i = 0; i < src.Length; i++)
            {
                var r = src[i];
                if (r == null) continue;
                if (r is SkinnedMeshRenderer)
                {
                    if (!skinnedWarned) { skinnedWarned = true; Debug.LogWarning("[Glow] SkinnedMeshRenderer is not supported, skipped.", this); }
                    continue;
                }
                if (!(r is MeshRenderer)) continue;
                var f = r.GetComponent<MeshFilter>();
                if (f == null) continue;
                entries.Add(new Entry { renderer = r, filter = f });
            }
        }

        // ------------------------------------------------------------------ interaction hooks
        void OnOwnerInteracted()
        {
            if (!disableAfterInteraction) return;
            consumed = true;
            if (rememberInSave) WorldState.SetFlag(SaveKey);
        }

        /// <summary>Switch the glow off (same as after an interaction).</summary>
        public void Consume() { OnOwnerInteracted(); if (!disableAfterInteraction) { consumed = true; } }

        /// <summary>Bring the glow back (e.g. from a UnityEvent when a puzzle resets).</summary>
        public void Restore()
        {
            consumed = false;
            if (rememberInSave) WorldState.Remove(SaveKey);
        }

        // ------------------------------------------------------------------ drawing
        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (enableFocusGlow) ProbeFocus(cam);
            bool looked = enableFocusGlow && owner != null && focused != null && owner == focused
                          && (externalFocus || focusedDistance <= lookDistance);
            focusAmount = Mathf.MoveTowards(focusAmount, (looked && !consumed) ? 1f : 0f, blendSpeed * dt);
            aliveAmount = Mathf.MoveTowards(aliveAmount, consumed ? 0f : 1f, dt / Mathf.Max(0.01f, disableFadeTime));

            if (aliveAmount <= 0.001f) return;

            float t = Time.unscaledTime;
            float idle = enableIdleGlow ? idleIntensity * Pulse(t, idlePulseSpeed, idlePulseAmount) : 0f;
            float look = enableFocusGlow ? focusIntensity * Pulse(t, focusPulseSpeed, focusPulseAmount) : 0f;
            float f = Mathf.SmoothStep(0f, 1f, focusAmount);
            float intensity = Mathf.Lerp(idle, look, f) * Mathf.SmoothStep(0f, 1f, aliveAmount);
            if (intensity <= 0.001f) return;

            Material mat = GetMaterial();
            if (mat == null) return;

            if (cam == null) return;

            block.SetColor(ColorId, Color.Lerp(idleColor, focusColor, f));
            block.SetFloat(IntensityId, intensity);
            block.SetFloat(RimPowerId, rimPower);
            block.SetFloat(FillId, flatFill);
            block.SetFloat(InflateId, inflate);

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.renderer == null || e.filter == null) continue;
                if (!e.renderer.enabled || !e.renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh = e.filter.sharedMesh;
                if (mesh == null) continue;

                Matrix4x4 m = e.renderer.transform.localToWorldMatrix;
                int layer = e.renderer.gameObject.layer;
                for (int s = 0; s < mesh.subMeshCount; s++)
                    Graphics.DrawMesh(mesh, m, mat, layer, cam, s, block, false, false, false);
            }
        }

        static float Pulse(float time, float speed, float amount)
        {
            if (amount <= 0f || speed <= 0f) return 1f;
            float wave = 0.5f + 0.5f * Mathf.Sin(time * speed * Mathf.PI * 2f);
            return Mathf.Lerp(1f - amount, 1f, wave);   // never brighter than the intensity you set
        }

        Material GetMaterial()
        {
            if (glowMaterial != null) return glowMaterial;
            if (fallbackMaterial == null)
            {
                var sh = Shader.Find("Practice3D/Interactable Glow");
                if (sh == null)
                {
                    if (!shaderMissingLogged)
                    {
                        shaderMissingLogged = true;
                        Debug.LogError("[Glow] Shader 'Practice3D/Interactable Glow' not found. Create a material from it and assign it to 'Glow Material'.", this);
                    }
                    return null;
                }
                fallbackMaterial = new Material(sh) { name = "InteractableGlow (runtime)", hideFlags = HideFlags.HideAndDontSave };
            }
            return fallbackMaterial;
        }

    #if UNITY_EDITOR
        void Reset()
        {
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("InteractableGlow t:Material"))
            {
                var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && m.shader != null && m.shader.name == "Practice3D/Interactable Glow") { glowMaterial = m; break; }
            }
        }
    #endif
    }
}
