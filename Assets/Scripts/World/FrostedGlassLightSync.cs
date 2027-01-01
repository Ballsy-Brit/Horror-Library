using UnityEngine;

namespace MyGame.World
{
    /// <summary>
    /// Feeds a real scene Light's position/color/intensity/range into a glass material's
    /// _GlowLightPosition / _GlowLightColor / _GlowLightIntensity / _GlowLightRange properties,
    /// which the Glass shader graph's ComputeFrostedGlow_float custom function reads to fake
    /// light diffusing through the frosted material.
    ///
    /// WHY THIS EXISTS: pulling scene lights automatically from inside the shader (via
    /// GetAdditionalLight/the URP light loop) depends on which additional-lights subsystem your
    /// URP build uses internally (classic per-object array vs. Forward+/clustered), and that
    /// turned out to vary/break across setups. Explicitly pushing one specific light's data onto
    /// one specific material from a script has no dependency on any of that - it just works.
    ///
    /// SETUP:
    /// 1. Put this on the same GameObject as your point Light (the "bulb"), or any GameObject -
    ///    it only needs the Light and Renderer references, not to be a child of either.
    /// 2. Assign the Light and the glass MeshRenderer (or drag the Material asset directly into
    ///    an optional override field if you'd rather share one material across several glass
    ///    objects lit by the same bulb).
    /// 3. Make sure your Glass shader graph has these Blackboard properties (Float/Vector3/Color,
    ///    exposed) with EXACTLY these reference names, and that they're wired into the
    ///    ComputeFrostedGlow_float Custom Function node's LightPositionWS/LightColor/
    ///    LightIntensity/LightRange inputs:
    ///       _GlowLightPosition   (Vector3)
    ///       _GlowLightColor      (Color)
    ///       _GlowLightIntensity  (Float)
    ///       _GlowLightRange      (Float)
    /// </summary>
    [ExecuteAlways]
    public class FrostedGlassLightSync : MonoBehaviour
    {
        [Tooltip("The point/spot light acting as the 'bulb' inside the glass.")]
        public Light sourceLight;

        [Tooltip("The glass object's renderer. Leave empty if you're assigning materialOverride instead.")]
        public Renderer glassRenderer;

        [Tooltip("Optional: sync directly onto a shared Material asset instead of a renderer's instance. Useful if many glass objects share one material lit by the same bulb.")]
        public Material materialOverride;

        [Tooltip("Extra multiplier on top of the light's own intensity, in case you want the glow dimmer/brighter than the light itself without touching the Light component.")]
        public float glowIntensityMultiplier = 1f;

        private static readonly int PositionId = Shader.PropertyToID("_GlowLightPosition");
        private static readonly int ColorId = Shader.PropertyToID("_GlowLightColor");
        private static readonly int IntensityId = Shader.PropertyToID("_GlowLightIntensity");
        private static readonly int RangeId = Shader.PropertyToID("_GlowLightRange");

        private MaterialPropertyBlock mpb;

        void LateUpdate()
        {
            if (sourceLight == null) return;

            float intensity = sourceLight.intensity * glowIntensityMultiplier;
            // Fall back to a sane default range for directional lights (which report range = 0).
            float range = sourceLight.type == LightType.Directional ? 50f : sourceLight.range;

            if (materialOverride != null)
            {
                materialOverride.SetVector(PositionId, sourceLight.transform.position);
                materialOverride.SetColor(ColorId, sourceLight.color);
                materialOverride.SetFloat(IntensityId, intensity);
                materialOverride.SetFloat(RangeId, range);
                return;
            }

            if (glassRenderer == null) return;

            // MaterialPropertyBlock avoids creating a material instance per object, so multiple
            // glass renderers can each track their own light without breaking SRP batching as hard
            // as calling renderer.material would.
            if (mpb == null) mpb = new MaterialPropertyBlock();
            glassRenderer.GetPropertyBlock(mpb);
            mpb.SetVector(PositionId, sourceLight.transform.position);
            mpb.SetColor(ColorId, sourceLight.color);
            mpb.SetFloat(IntensityId, intensity);
            mpb.SetFloat(RangeId, range);
            glassRenderer.SetPropertyBlock(mpb);
        }
    }
}
