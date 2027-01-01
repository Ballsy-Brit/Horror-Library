using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Drives TWO things, both intentionally cheap:
    ///  1) A standard Unity Particle System ("FogParticles") doing the actual
    ///     visible, moving, player-reactive fog via soft alpha-blended billboard
    ///     sprites — this is the old-school technique and costs almost nothing
    ///     (it's just blended quads; soft-particle geometry fade and camera-near
    ///     fade are BUILT INTO the particle renderer, no custom shader loop).
    ///  2) The optional HeightFogVolume material (analytic, O(1) per pixel) for
    ///     background ambient haze.
    ///
    /// SETUP (Editor, one-time):
    ///  - Create a Particle System (GameObject > Effects > Particle System).
    ///  - Renderer module: Render Mode = Billboard, material = a soft alpha
    ///    blended sprite material (Unity's default "Sprites-Default" works, or
    ///    make one with a soft cloud/smoke texture and Standard Unlit shader,
    ///    Surface Type = Transparent, Blend = Alpha). Enable "Soft Particles" in
    ///    the Renderer module — this alone fixes hard-edge clipping into
    ///    geometry for free.
    ///  - Renderer module > Camera Fade: set Near/Far so particles fade out
    ///    right at the lens instead of popping — this replaces the custom
    ///    near-camera fade math we hand-wrote for the raymarcher, for free.
    ///  - Shape module: Box, sized to your fog area.
    ///  - Emission: a modest rate (start around 5-15 for a corridor-sized area —
    ///    particles are cheap but don't need hundreds).
    ///  - Velocity over Lifetime + Noise modules give the drifting/organic
    ///    movement (wind).
    ///  - Color over Lifetime: alpha ramps 0 -> peak -> 0 across lifetime — this
    ///    is what naturally hides any hard volume-boundary edge, since sprites
    ///    fade individually rather than the whole volume having a rim.
    ///  - Assign that Particle System to `fogParticles` below.
    /// </summary>
    [ExecuteAlways]
    public class FogParticleController : MonoBehaviour
    {
        [Header("Targets")]
        public ParticleSystem fogParticles;
        [Tooltip("Optional. Renderer using Horror/HeightFogVolume for background ambient haze. Leave empty to skip.")]
        public Renderer heightFogRenderer;

        [Header("Look")]
        public Color fogColor = new Color(0.55f, 0.58f, 0.6f, 1f);
        [Range(0f, 1f)] public float opacity = 0.5f;
        [Range(0f, 50f)] public float emissionRate = 10f;

        [Header("Movement")]
        public Vector3 windDirection = new Vector3(1f, 0f, 0.3f);
        [Range(0f, 3f)] public float windSpeed = 0.4f;
        [Range(0f, 2f)] public float noiseStrength = 0.3f;

        [Header("Height Fog (optional background haze)")]
        [Range(0f, 2f)] public float heightFogDensity = 0.25f;
        [Range(0f, 5f)] public float heightFalloff = 1.0f;

        private MaterialPropertyBlock _mpb;

        private static readonly int ID_FogColor = Shader.PropertyToID("_FogColor");
        private static readonly int ID_Density = Shader.PropertyToID("_Density");
        private static readonly int ID_HeightFalloff = Shader.PropertyToID("_HeightFalloff");
        private static readonly int ID_MaxOpacity = Shader.PropertyToID("_MaxOpacity");

        private void OnEnable()
        {
            _mpb ??= new MaterialPropertyBlock();
            Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            if (fogParticles != null)
            {
                var main = fogParticles.main;
                var col = fogColor;
                col.a = opacity;
                main.startColor = col;

                var emission = fogParticles.emission;
                emission.rateOverTime = emissionRate;

                var vol = fogParticles.velocityOverLifetime;
                vol.enabled = true;
                Vector3 wind = windDirection.normalized * windSpeed;
                vol.x = wind.x;
                vol.y = wind.y;
                vol.z = wind.z;

                var noise = fogParticles.noise;
                noise.enabled = noiseStrength > 0.001f;
                noise.strength = noiseStrength;
            }

            if (heightFogRenderer != null)
            {
                heightFogRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(ID_FogColor, fogColor);
                _mpb.SetFloat(ID_Density, heightFogDensity);
                _mpb.SetFloat(ID_HeightFalloff, heightFalloff);
                _mpb.SetFloat(ID_MaxOpacity, opacity);
                heightFogRenderer.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Ramp emission + opacity in/out over time — e.g. fog rolling in as the player enters a room.</summary>
        public void FadeIn(float duration) => StartCoroutine(FadeRoutine(1f, emissionRate <= 0.01f ? 10f : emissionRate, duration));
        public void FadeOut(float duration) => StartCoroutine(FadeRoutine(0f, 0f, duration));

        private System.Collections.IEnumerator FadeRoutine(float targetOpacity, float targetEmission, float duration)
        {
            float startOpacity = opacity;
            float startEmission = emissionRate;
            duration = Mathf.Max(duration, 0.01f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                opacity = Mathf.Lerp(startOpacity, targetOpacity, k);
                emissionRate = Mathf.Lerp(startEmission, targetEmission, k);
                yield return null;
            }
            opacity = targetOpacity;
            emissionRate = targetEmission;
        }
    }
}
