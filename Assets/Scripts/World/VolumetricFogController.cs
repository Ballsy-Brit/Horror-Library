using System.Collections;
using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Drives the "Horror/VolumetricFog" shader (v3) at runtime. Attach to the
    /// same GameObject as the Renderer using the VolumetricFog material (a
    /// scaled Cube works well). Exposes all dynamic properties in the
    /// Inspector, feeds the player's world position AND velocity to the shader
    /// (position carves a clearing, velocity makes nearby fog visibly swirl/drag
    /// as the player walks through it), and provides FadeIn()/FadeOut()/presets.
    ///
    /// Uses a MaterialPropertyBlock so many fog volumes can share one material
    /// asset while each keeps its own settings. Player position/velocity are
    /// pushed as *global* shader values once per frame (only one instance needs
    /// autoDrivePlayerGlobal on, even with multiple fog volumes in the scene).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class VolumetricFogController : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("Renderer using the Horror/VolumetricFog material. Auto-filled from this GameObject if left empty.")]
        public Renderer targetRenderer;

        [Header("Player Interaction")]
        [Tooltip("Usually your FPS camera or player root. If left empty, will try to find an object tagged 'Player'.")]
        public Transform player;
        [Tooltip("Only ONE fog volume needs this on if you have several — player position/velocity are global shader values shared by every fog volume. Leave true if this is your only/main volume.")]
        public bool autoDrivePlayerGlobal = true;
        [Range(0f, 5f)] public float playerClearRadius = 0.9f;
        [Range(0.01f, 5f)] public float playerClearSoftness = 1.3f;
        [Tooltip("How strongly fog visibly drags/swirls around the player as they move, not just a static hole.")]
        [Range(0f, 3f)] public float playerSwirlStrength = 0.8f;
        [Range(0.5f, 10f)] public float playerSwirlRadius = 3f;
        [Tooltip("Smooths the velocity sample so swirl doesn't jitter on noisy movement input.")]
        [Range(0f, 1f)] public float velocitySmoothing = 0.15f;

        [Header("Fog Look")]
        public Color fogColor = new Color(0.55f, 0.58f, 0.6f, 1f);
        [Range(0f, 8f)] public float density = 1.5f;
        [Range(0f, 1f)] public float maxOpacity = 0.85f;

        [Header("Noise Shape")]
        [Range(0.01f, 8f)] public float noiseScale = 1.2f;
        [Range(0f, 2f)] public float noiseIntensity = 1f;
        [Tooltip("Hard-capped at 3 in the shader regardless of this value. Each extra octave re-samples noise for every raymarch step on every covered pixel — the biggest cost dial after step count.")]
        [Range(1, 3)] public int noiseOctaves = 1;

        [Header("Movement")]
        public Vector3 windDirection = new Vector3(1f, 0f, 0.3f);
        [Range(0f, 5f)] public float windSpeed = 0.3f;
        [Range(-2f, 2f)] public float verticalDrift = 0.05f;

        [Header("Edge Dissolve (kills the boxy look — raise if you still see the cube)")]
        [Tooltip("Now in WORLD units, and scale-aware, so it stays consistent even on a stretched/non-uniform box.")]
        [Range(0.05f, 3f)] public float edgeSoftness = 0.6f;
        [Range(0f, 1f)] public float edgeNoiseStrength = 0.4f;
        [Range(0.05f, 2f)] public float edgeNoiseScale = 0.35f;

        [Header("Falloff / Fading")]
        [Range(0f, 5f)] public float heightFalloff = 1.2f;
        public float baseHeight = 0f;
        [Tooltip("Now evaluated per raymarch sample, not once for the whole ray — this is what fixes fog vanishing when the camera enters the volume.")]
        [Range(0.01f, 5f)] public float cameraFadeDistance = 0.35f;
        [Range(0.01f, 10f)] public float edgeFadeDistance = 1.0f;

        [Header("Quality / Performance")]
        [Tooltip("Hard-capped at 24 in the shader regardless of this value — lower this first if you need FPS/thermal headroom back. 8-14 looks fine for most ground fog on mid-range GPUs.")]
        [Range(4, 24)] public int stepCount = 12;
        [Range(1f, 50f)] public float stepLODDistance = 15f;
        [Tooltip("Steps are also capped by how much world distance actually needs marching for a given pixel — a thin slice of fog won't spend full steps just because the camera is inside the box.")]
        [Range(0.02f, 1f)] public float minStepWorldSize = 0.12f;
        [Range(0f, 1f)] public float jitterStrength = 1f;

        private MaterialPropertyBlock _mpb;
        private Coroutine _fadeRoutine;

        private Vector3 _lastPlayerPos;
        private Vector3 _smoothedVelocity;
        private bool _hasLastPlayerPos;
        private bool _warnedMissingPlayer;

        // If `player` is ever null, we still push this sentinel position every
        // frame instead of silently leaving the shader global at its unset
        // default of (0,0,0,0). Previously, an unassigned `player` meant the
        // clearing was carved around WORLD ORIGIN instead of around nothing —
        // which is exactly what produced fog only surviving near far
        // walls/corners while the middle of a room straddling the origin stayed
        // empty. Far away + high Y keeps it out of any reasonable player-clear
        // or swirl radius.
        private static readonly Vector3 NoPlayerSentinel = new Vector3(100000f, 100000f, 100000f);

        private static readonly int ID_FogColor = Shader.PropertyToID("_FogColor");
        private static readonly int ID_Density = Shader.PropertyToID("_Density");
        private static readonly int ID_MaxOpacity = Shader.PropertyToID("_MaxOpacity");
        private static readonly int ID_NoiseScale = Shader.PropertyToID("_NoiseScale");
        private static readonly int ID_NoiseIntensity = Shader.PropertyToID("_NoiseIntensity");
        private static readonly int ID_NoiseOctaves = Shader.PropertyToID("_NoiseOctaves");
        private static readonly int ID_WindDirection = Shader.PropertyToID("_WindDirection");
        private static readonly int ID_WindSpeed = Shader.PropertyToID("_WindSpeed");
        private static readonly int ID_VerticalDrift = Shader.PropertyToID("_VerticalDrift");
        private static readonly int ID_EdgeSoftness = Shader.PropertyToID("_EdgeSoftness");
        private static readonly int ID_EdgeNoiseStrength = Shader.PropertyToID("_EdgeNoiseStrength");
        private static readonly int ID_EdgeNoiseScale = Shader.PropertyToID("_EdgeNoiseScale");
        private static readonly int ID_HeightFalloff = Shader.PropertyToID("_HeightFalloff");
        private static readonly int ID_BaseHeight = Shader.PropertyToID("_BaseHeight");
        private static readonly int ID_CameraFadeDistance = Shader.PropertyToID("_CameraFadeDistance");
        private static readonly int ID_EdgeFadeDistance = Shader.PropertyToID("_EdgeFadeDistance");
        private static readonly int ID_PlayerClearRadius = Shader.PropertyToID("_PlayerClearRadius");
        private static readonly int ID_PlayerClearSoftness = Shader.PropertyToID("_PlayerClearSoftness");
        private static readonly int ID_PlayerSwirlStrength = Shader.PropertyToID("_PlayerSwirlStrength");
        private static readonly int ID_PlayerSwirlRadius = Shader.PropertyToID("_PlayerSwirlRadius");
        private static readonly int ID_StepCount = Shader.PropertyToID("_StepCount");
        private static readonly int ID_StepLODDistance = Shader.PropertyToID("_StepLODDistance");
        private static readonly int ID_MinStepWorldSize = Shader.PropertyToID("_MinStepWorldSize");
        private static readonly int ID_JitterStrength = Shader.PropertyToID("_JitterStrength");

        private static readonly int ID_PlayerPositionWS = Shader.PropertyToID("_PlayerPositionWS");
        private static readonly int ID_PlayerVelocityWS = Shader.PropertyToID("_PlayerVelocityWS");

        private void OnEnable()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            if (player == null)
            {
                var found = GameObject.FindGameObjectWithTag("Player");
                if (found != null) player = found.transform;
            }

            if (player != null)
            {
                _lastPlayerPos = player.position;
                _hasLastPlayerPos = true;
            }

            _mpb ??= new MaterialPropertyBlock();
            Apply();
        }

        private void Update()
        {
            Apply();

            if (autoDrivePlayerGlobal)
            {
                if (player != null)
                {
                    Shader.SetGlobalVector(ID_PlayerPositionWS, player.position);

                    float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                    Vector3 instVelocity = _hasLastPlayerPos ? (player.position - _lastPlayerPos) / dt : Vector3.zero;
                    _lastPlayerPos = player.position;
                    _hasLastPlayerPos = true;

                    // Smooth so a single jittery frame of input doesn't spike the
                    // swirl; also avoids feeding a raw per-frame velocity that's
                    // noisy at low framerates.
                    float smoothT = 1f - Mathf.Pow(velocitySmoothing, Time.deltaTime * 10f);
                    _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, instVelocity, Mathf.Clamp01(smoothT));

                    Vector4 velocityAndSpeed = _smoothedVelocity;
                    velocityAndSpeed.w = _smoothedVelocity.magnitude;
                    Shader.SetGlobalVector(ID_PlayerVelocityWS, velocityAndSpeed);
                }
                else
                {
                    // Critical: still push a value every frame. Leaving the
                    // shader global untouched defaults it to (0,0,0,0), which
                    // silently carves a permanent "clear zone" around world
                    // origin — this was the cause of fog only surviving near
                    // far walls/corners in earlier testing.
                    Shader.SetGlobalVector(ID_PlayerPositionWS, NoPlayerSentinel);
                    Shader.SetGlobalVector(ID_PlayerVelocityWS, Vector4.zero);
                    _hasLastPlayerPos = false;

                    if (!_warnedMissingPlayer)
                    {
                        Debug.LogWarning($"[VolumetricFogController] No 'player' Transform assigned on '{name}' and no GameObject tagged 'Player' was found. Fog clearing/swirl around the player is disabled until this is set.", this);
                        _warnedMissingPlayer = true;
                    }
                }
            }
        }

        private void Apply()
        {
            if (targetRenderer == null) return;

            targetRenderer.GetPropertyBlock(_mpb);

            _mpb.SetColor(ID_FogColor, fogColor);
            _mpb.SetFloat(ID_Density, density);
            _mpb.SetFloat(ID_MaxOpacity, maxOpacity);
            _mpb.SetFloat(ID_NoiseScale, noiseScale);
            _mpb.SetFloat(ID_NoiseIntensity, noiseIntensity);
            _mpb.SetFloat(ID_NoiseOctaves, noiseOctaves);
            _mpb.SetVector(ID_WindDirection, windDirection);
            _mpb.SetFloat(ID_WindSpeed, windSpeed);
            _mpb.SetFloat(ID_VerticalDrift, verticalDrift);
            _mpb.SetFloat(ID_EdgeSoftness, edgeSoftness);
            _mpb.SetFloat(ID_EdgeNoiseStrength, edgeNoiseStrength);
            _mpb.SetFloat(ID_EdgeNoiseScale, edgeNoiseScale);
            _mpb.SetFloat(ID_HeightFalloff, heightFalloff);
            _mpb.SetFloat(ID_BaseHeight, baseHeight);
            _mpb.SetFloat(ID_CameraFadeDistance, cameraFadeDistance);
            _mpb.SetFloat(ID_EdgeFadeDistance, edgeFadeDistance);
            _mpb.SetFloat(ID_PlayerClearRadius, playerClearRadius);
            _mpb.SetFloat(ID_PlayerClearSoftness, playerClearSoftness);
            _mpb.SetFloat(ID_PlayerSwirlStrength, playerSwirlStrength);
            _mpb.SetFloat(ID_PlayerSwirlRadius, playerSwirlRadius);
            _mpb.SetFloat(ID_StepCount, stepCount);
            _mpb.SetFloat(ID_StepLODDistance, stepLODDistance);
            _mpb.SetFloat(ID_MinStepWorldSize, minStepWorldSize);
            _mpb.SetFloat(ID_JitterStrength, jitterStrength);

            targetRenderer.SetPropertyBlock(_mpb);
        }

        public void FadeTo(float targetOpacity, float duration, float? targetDensity = null)
        {
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(targetOpacity, targetDensity, duration));
        }

        public void FadeIn(float duration, float toOpacity = 0.85f) => FadeTo(toOpacity, duration);
        public void FadeOut(float duration) => FadeTo(0f, duration);

        private IEnumerator FadeRoutine(float targetOpacity, float? targetDensityNullable, float duration)
        {
            float startOpacity = maxOpacity;
            float startDensity = density;
            float targetDensity = targetDensityNullable ?? density;
            duration = Mathf.Max(duration, 0.0001f);

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                maxOpacity = Mathf.Lerp(startOpacity, targetOpacity, k);
                density = Mathf.Lerp(startDensity, targetDensity, k);
                Apply();
                yield return null;
            }

            maxOpacity = targetOpacity;
            density = targetDensity;
            Apply();
            _fadeRoutine = null;
        }

        public void ApplyPreset(FogPreset preset)
        {
            switch (preset)
            {
                case FogPreset.Light:
                    density = 0.8f; maxOpacity = 0.4f; windSpeed = 0.15f; noiseIntensity = 0.7f;
                    break;
                case FogPreset.Medium:
                    density = 1.5f; maxOpacity = 0.85f; windSpeed = 0.3f; noiseIntensity = 1f;
                    break;
                case FogPreset.Heavy:
                    density = 3f; maxOpacity = 0.95f; windSpeed = 0.5f; noiseIntensity = 1.3f;
                    break;
                case FogPreset.HorrorCreeping:
                    density = 2.2f; maxOpacity = 0.9f; windSpeed = 0.08f; noiseIntensity = 1.6f;
                    heightFalloff = 2.5f; verticalDrift = 0.02f;
                    break;
            }
            Apply();
        }

        public enum FogPreset { Light, Medium, Heavy, HorrorCreeping }

    #if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (player == null) return;
            UnityEditor.Handles.color = new Color(0.4f, 0.9f, 1f, 0.5f);
            UnityEditor.Handles.DrawWireDisc(player.position, Vector3.up, playerClearRadius);
            UnityEditor.Handles.color = new Color(0.4f, 0.9f, 1f, 0.15f);
            UnityEditor.Handles.DrawWireDisc(player.position, Vector3.up, playerClearRadius + playerClearSoftness);
            UnityEditor.Handles.color = new Color(1f, 0.6f, 0.2f, 0.12f);
            UnityEditor.Handles.DrawWireDisc(player.position, Vector3.up, playerSwirlRadius);
        }
    #endif
    }
}
