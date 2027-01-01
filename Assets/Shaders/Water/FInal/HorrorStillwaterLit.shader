Shader "Horror/Stillwater Lit"
{
    // -----------------------------------------------------------------
    // HORROR STILLWATER LIT - Stylized opaque painterly water, URP, Unity 6
    // This is the LIT version of Custom/PaintWaterV3. Every property of the unlit
    // shader is kept (same names), so you can switch a material between the two.
    // Lit adds: main light + additional lights, shadow receiving, GI/ambient,
    // specular highlights, smoothness/metallic, emission, fog. The wave normal map
    // now also shades the surface, so waves are visible even without reflections.
    // Surface color : depth color -> wet patches -> albedo overlay -> algae
    //                 (albedo + algae can be driven by noise AND/OR vertex paint)
    // Reflections   : sky cubemap + screen-space PLANAR reflection (ray-marched
    //                 against Camera Depth + Opaque textures; upside-down mirror
    //                 image, works with orthographic cameras, no 2nd camera)
    // Waves         : two scrolling normal maps that tilt the reflections
    // Extras        : reflection wobble, ripples, intersection foam (traveling strokes)
    //
    // Every feature has a switch in section 0. Switches are plain material values
    // (uniform branches), so they work on old and new materials and at runtime.
    //
    // Texture Tiling/Offset (Patches, Albedo, Warp textures, Wave normals)
    // are in WORLD units (XZ).
    // -----------------------------------------------------------------
    Properties
    {
        // =================================================================
        //  0. FEATURE SWITCHES
        // =================================================================
        [Header(0. FEATURE SWITCHES)]
        [Toggle]      _PatchesEnabled     (" Wet Patches", Float) = 1
        [Toggle]       _AlbedoEnabled      (" Albedo (noise driven)", Float) = 1
        [Toggle] _AlbedoPaintEnabled (" Albedo Vertex Paint (replaces noise: only painted areas show)", Float) = 0
        [Toggle]        _AlgaeEnabled       (" Algae (noise driven)", Float) = 1
        [Toggle]  _AlgaePaintEnabled  (" Algae Vertex Paint (replaces noise: only painted areas show)", Float) = 0
        [Toggle]   _ReflectionEnabled  (" Reflection (sky + mirror + wobble)", Float) = 1
        [Toggle]  _WaveNormalEnabled  (" Wave Normal Map (needs Reflection)", Float) = 1
        [Toggle]         _FoamEnabled        (" Foams (intersection + ripple foam)", Float) = 1

        // =================================================================
        //  LIT. LIGHTING  (only in the Lit version)
        // =================================================================
        [Space(12)]
        [Header(LIT. LIGHTING)]
        [Toggle] _LightingEnabled (" Enable Lighting", Float) = 1
        _LightingStrength (" Lighting Strength (0 = same look as unlit)", Range(0,1)) = 1
        _MinBrightness    (" Minimum Brightness (stops pure black)", Range(0,1)) = 0.0
        [Space(4)]
        _Smoothness (" Smoothness (sun highlight sharpness)", Range(0,1)) = 0.85
        _Metallic   (" Metallic", Range(0,1)) = 0.0
        // Patches, albedo, algae and foam are matte: they lower smoothness
        // by the same amounts as their "Reflection Reduction" settings.
        [Toggle(_SPECULARHIGHLIGHTS_OFF)] _SpecularOff (" Disable Specular Highlights", Float) = 0
        [Toggle(_RECEIVE_SHADOWS_OFF)] _ReceiveShadowsOff (" Disable Shadow Receiving", Float) = 0
        [Space(4)]
        // How strongly the wave normal map + ripples tilt the lit surface.
        _LitNormalStrength (" Wave Normal Strength For Lighting", Range(0,10)) = 2
        [HDR] _EmissionColor (" Emission", Color) = (0,0,0,1)

        // =================================================================
        //  1. WATER COLOR
        // =================================================================
        [Space(12)]
        [Header(1. WATER COLOR)]
        _ShallowColor (" Shallow Color", Color) = (0.70, 0.92, 0.85, 1)
        _DeepColor    (" Deep Color", Color)    = (0.10, 0.40, 0.40, 1)
        _DepthFade    (" Depth Fade Distance (world units)", Float) = 3.0

        // =================================================================
        //  2. WET PATCHES  (soft dark clouds tinting the water)
        // =================================================================
        [Space(12)]
        [Header(2. WET PATCHES)]
        // Tileable grayscale noise, import with sRGB OFF, Wrap = Repeat.
        // Tiling and Offset below the texture slot control the pattern size
        // and position (world units on XZ; try Tiling 0.2).
        _PatchNoiseTex (" Noise Texture (Tiling / Offset)", 2D) = "gray" {}
        _PatchTint     (" Patch Tint (multiplies water color)", Color) = (0.55, 0.78, 0.72, 1)
        _PatchCoverage (" Coverage", Range(0,1)) = 0.5
        _PatchSoftness (" Edge Softness", Range(0.01,1)) = 0.35
        _PatchWarp     (" Domain Warp (breaks up repetition)", Range(0,2)) = 0.6
        _PatchSpeed    (" Scroll Speed (x, y)", Vector) = (0.01, 0.006, 0, 0)
        _PatchReflectionSuppression (" Reflection Reduction", Range(0,1)) = 0.5

        // =================================================================
        //  3. ALBEDO OVERLAY  (painted texture blended over the water)
        // =================================================================
        [Space(12)]
        [Header(3. ALBEDO OVERLAY)]
        // Use a COLORLESS (grayscale) noise texture, sRGB OFF, Wrap = Repeat.
        // Its gray value only varies brightness/hue; the color comes from the
        // HSV settings below. Tiling and Offset work here too (world XZ).
        _AlbedoTex      (" Grayscale Noise (Tiling / Offset)", 2D) = "white" {}
        _AlbedoStrength (" Overall Strength (noise driven)", Range(0,1)) = 0.0
        [Space(4)]
        _AlbedoHue        (" Hue", Range(0,1)) = 0.15
        _AlbedoSaturation (" Saturation", Range(0,1)) = 0.5
        _AlbedoValue      (" Value (brightness)", Range(0,2)) = 1.0
        _AlbedoNoiseValue (" Noise > Brightness Variation", Range(0,1)) = 0.5
        _AlbedoNoiseHue   (" Noise > Hue Shift", Range(0,0.5)) = 0.0
        [Space(4)]
        _AlbedoScrollSpeed (" Scroll (x, y = direction, z = speed)", Vector) = (1, 0, 0.02, 0)
        [Space(4)]
        _AlbedoBlendScale    (" Mask Noise Scale", Float) = 0.25
        _AlbedoBlendCutoff   (" Mask Coverage Cutoff", Range(0,1)) = 0.45
        _AlbedoBlendSoftness (" Mask Edge Softness", Range(0.001,0.5)) = 0.2
        _AlbedoReflectionEffect (" Reflection Reduction", Range(0,1)) = 0.5
        [Space(4)]
        // Texture warp: distorts the albedo color texture AND the mask noise,
        // the same way the patches are warped. Gray (default) = no warp.
        // Grayscale texture, sRGB OFF, Wrap = Repeat. Try Tiling 0.2.
        _AlbedoWarpTex    (" Warp: Texture (Tiling / Offset)", 2D) = "gray" {}
        _AlbedoWarpAmount (" Warp: Amount", Range(0,2)) = 0.5
        _AlbedoWarpSpeed  (" Warp: Scroll Speed (x, y)", Vector) = (0.01, 0.008, 0, 0)
        [Space(4)]
        // Vertex paint: paint this channel on the mesh (0 = none, 1 = full).
        // With the paint switch ON the noise coverage is OFF: the layer shows
        // ONLY where painted. The painted edge is wobbled + warped by the noise.
        // NOTE: a mesh with NO vertex colors reads as white = fully painted.
        // Use VertexPaintStorage: it gives the mesh a cleared (0) color stream.
        [Enum(R,0,G,1,B,2,A,3)] _AlbedoPaintChannel (" Paint: Vertex Channel", Float) = 0
        _AlbedoPaintStrength (" Paint: Strength", Range(0,1)) = 1.0
        _AlbedoPaintCutoff   (" Paint: Edge Position", Range(0,1)) = 0.5
        _AlbedoPaintSoftness (" Paint: Edge Softness", Range(0.001,0.5)) = 0.15
        _AlbedoPaintWobble   (" Paint: Edge Wobble", Range(0,3)) = 1.0

        // =================================================================
        //  4. ALGAE / SURFACE GROWTH
        // =================================================================
        [Space(12)]
        [Header(4. ALGAE)]
        _AlgaeColor    (" Algae Color", Color) = (0.35, 0.55, 0.15, 1)
        _AlgaeStrength (" Overall Strength (noise driven)", Range(0,1)) = 0.6
        _AlgaeScale    (" Noise Scale", Float) = 0.5
        _AlgaeSpeed    (" Scroll Speed (x, y)", Vector) = (0.01, 0.008, 0, 0)
        _AlgaeCutoff   (" Coverage Cutoff", Range(0,1)) = 0.6
        _AlgaeSoftness (" Edge Softness", Range(0.001,0.5)) = 0.1
        _AlgaeReflectionEffect (" Reflection Reduction", Range(0,1)) = 0.8
        [Space(4)]
        // Texture warp for the algae noise (gray = no warp).
        _AlgaeWarpTex    (" Warp: Texture (Tiling / Offset)", 2D) = "gray" {}
        _AlgaeWarpAmount (" Warp: Amount", Range(0,2)) = 0.5
        _AlgaeWarpSpeed  (" Warp: Scroll Speed (x, y)", Vector) = (0.012, -0.009, 0, 0)
        [Space(4)]
        [Enum(R,0,G,1,B,2,A,3)] _AlgaePaintChannel (" Paint: Vertex Channel", Float) = 1
        _AlgaePaintStrength (" Paint: Strength", Range(0,1)) = 1.0
        _AlgaePaintCutoff   (" Paint: Edge Position", Range(0,1)) = 0.5
        _AlgaePaintSoftness (" Paint: Edge Softness", Range(0.001,0.5)) = 0.15
        _AlgaePaintWobble   (" Paint: Edge Wobble", Range(0,3)) = 1.0

        // =================================================================
        //  5. SKY REFLECTION   (sections 5, 6, 7 are all gated by the
        //                       "Reflection" switch)
        // =================================================================
        [Space(12)]
        [Header(5. SKY REFLECTION)]
        [NoScaleOffset] _SkyCube (" Sky Cubemap", Cube) = "grey" {}
        _SkyReflectionStrength (" Strength", Range(0,1)) = 0.35
        _SkyTiling      (" UV Tiling (x, y)", Vector) = (1, 1, 0, 0)
        _SkyScrollSpeed (" Scroll (x, y = direction, z = speed)", Vector) = (1, 1, 0.02, 0)

        // =================================================================
        //  6. MIRROR REFLECTION  (screen-space, upside-down)
        // =================================================================
        [Space(12)]
        [Header(6. MIRROR REFLECTION SSR)]
        _EnvReflectionStrength (" Strength", Range(0,1)) = 0.6
        _PlaneHeight       (" Water Plane World Y", Float) = 0.0
        _ReflectDistance   (" Max Distance (world units)", Float) = 8.0
        _SSRSteps          (" Quality (steps)", Range(8,64)) = 32
        _SSRThickness      (" Hit Thickness", Float) = 0.5
        _EdgeFadeWidth     (" Screen Edge Fade", Range(0.001,0.3)) = 0.08

        // =================================================================
        //  7. REFLECTION WOBBLE  (distortion of both reflections)
        // =================================================================
        [Space(12)]
        [Header(7. REFLECTION WOBBLE)]
        _ReflectionDistortion (" Overall Amount", Range(0,10)) = 3.0
        [Space(4)]
        _LargeNoiseScale    (" Large Waves: Scale", Float) = 0.15
        _LargeNoiseStrength (" Large Waves: Strength", Float) = 0.02
        _LargeNoiseSpeed    (" Large Waves: Speed (x, y)", Vector) = (0.02, 0.015, 0, 0)
        [Space(4)]
        _SmallNoiseScale    (" Small Waves: Scale", Float) = 0.8
        _SmallNoiseStrength (" Small Waves: Strength", Float) = 0.006
        _SmallNoiseSpeed    (" Small Waves: Speed (x, y)", Vector) = (0.05, -0.04, 0, 0)

        // =================================================================
        //  8. WAVE NORMAL MAP  (two scrolling layers tilting the reflections)
        // =================================================================
        [Space(12)]
        [Header(8. WAVE NORMAL MAP)]
        // Import as Normal Map, Wrap = Repeat. Tiling / Offset in world XZ
        // (try Tiling 0.3). Layer 2 is the same map at another scale, rotation
        // and scroll direction so the waves never look like a sliding sheet.
        [Normal] _WaveNormalMap (" Normal Map (Tiling / Offset)", 2D) = "bump" {}
        _WaveNormalStrength (" Strength", Range(0,1)) = 0.3
        _WaveScrollA        (" Layer 1 Scroll (x, y)", Vector) = (0.03, 0.02, 0, 0)
        [Space(4)]
        _WaveLayerBStrength (" Layer 2 Strength", Range(0,1)) = 0.7
        _WaveLayerBScale    (" Layer 2 Scale Multiplier", Range(0.25,4)) = 1.7
        _WaveLayerBRotation (" Layer 2 Rotation (degrees)", Range(0,360)) = 35
        _WaveScrollB        (" Layer 2 Scroll (x, y)", Vector) = (-0.02, 0.035, 0, 0)

        // =================================================================
        //  9. RIPPLES  (driven by RippleManager)
        // =================================================================
        [Space(12)]
        [Header(9. RIPPLES)]
        _RippleNormalStrength (" Wobble Strength", Range(0,0.2)) = 0.04
        _RippleFoamStrength   (" Foam Strength", Range(0,1)) = 0.8

        // =================================================================
        //  10. INTERSECTION FOAM  (where objects touch the water)
        // =================================================================
        [Space(12)]
        [Header(10. INTERSECTION FOAM)]
        // A stroke of foam is born at the contact line, travels outward to
        // Travel Distance and fades. Only appears where something is
        // actually touching the water.
        _FoamColor        (" Foam Color", Color) = (0.95, 0.98, 0.97, 1)
        _FoamDistance     (" Travel Distance (world units)", Float) = 0.6
        _FoamSpeed        (" Speed (cycles per second)", Range(0.02,2)) = 0.3
        _FoamStrokeWidth  (" Stroke Width", Range(0.01,0.5)) = 0.1
        _FoamSoftness     (" Stroke Edge Softness", Range(0.01,1)) = 0.5
        _FoamContactStrength (" Contact Line Strength", Range(0,1)) = 1.0
        [Space(4)]
        _FoamDistortion   (" Line Wobble Amount", Range(0,1)) = 0.3
        _FoamNoiseScale   (" Line Wobble Scale", Float) = 1.2
        _FoamScrollSpeed  (" Line Wobble Scroll (x, y)", Vector) = (0.03, 0.02, 0, 0)
        [Space(4)]
        // Hides false foam on silhouette edges (MSAA / filtered depth).
        _FoamEdgeRejection (" Edge Artifact Rejection", Range(0,1)) = 1.0
        _FoamEdgeThreshold (" Edge Artifact Threshold", Float) = 0.15
    }

    SubShader
    {
        // Transparent queue so this draws AFTER URP's opaque-texture copy,
        // but Blend One Zero means it still writes fully opaque pixels.
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PaintWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One Zero
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            // ---- URP lighting variants ----
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // Forward+ was renamed in newer Unity 6 versions; both names are listed.
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _RECEIVE_SHADOWS_OFF

            // The water has its own sky + screen-space reflections, so URP's probe/skybox
            // reflection is switched off (the light's specular highlight still works).
            #define _ENVIRONMENTREFLECTIONS_OFF 1

            // OPTIONAL: 1 = sine-free hash for ValueNoise (about 64 fewer sin() per pixel).
            // Same style of noise, but the blobs land in different places than before.
            // 0 = original hash, pixel-identical to the old shader.
            #define PW_FAST_NOISE 0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // ---- SRP Batcher compatible property block ----
            CBUFFER_START(UnityPerMaterial)
                // Feature switches (values drive keywords; declared for SRP Batcher)
                float  _PatchesEnabled;
                float  _AlbedoEnabled;
                float  _AlbedoPaintEnabled;
                float  _AlgaeEnabled;
                float  _AlgaePaintEnabled;
                float  _ReflectionEnabled;
                float  _WaveNormalEnabled;
                float  _FoamEnabled;

                float4 _ShallowColor;
                float4 _DeepColor;
                float  _DepthFade;

                float4 _PatchNoiseTex_ST;   // Tiling (xy) / Offset (zw) of the patch noise
                float4 _PatchTint;
                float4 _PatchSpeed;
                float  _PatchCoverage;
                float  _PatchSoftness;
                float  _PatchWarp;
                float  _PatchReflectionSuppression;

                float4 _AlbedoTex_ST;       // Tiling (xy) / Offset (zw) of the albedo texture
                float  _AlbedoStrength;
                float  _AlbedoHue;
                float  _AlbedoSaturation;
                float  _AlbedoValue;
                float  _AlbedoNoiseValue;
                float  _AlbedoNoiseHue;
                float4 _AlbedoScrollSpeed;
                float  _AlbedoBlendScale;
                float  _AlbedoBlendCutoff;
                float  _AlbedoBlendSoftness;
                float  _AlbedoReflectionEffect;
                float4 _AlbedoWarpTex_ST;
                float  _AlbedoWarpAmount;
                float4 _AlbedoWarpSpeed;
                float  _AlbedoPaintChannel;
                float  _AlbedoPaintStrength;
                float  _AlbedoPaintCutoff;
                float  _AlbedoPaintSoftness;
                float  _AlbedoPaintWobble;

                float4 _AlgaeColor;
                float  _AlgaeStrength;
                float  _AlgaeScale;
                float4 _AlgaeSpeed;
                float  _AlgaeCutoff;
                float  _AlgaeSoftness;
                float  _AlgaeReflectionEffect;
                float4 _AlgaeWarpTex_ST;
                float  _AlgaeWarpAmount;
                float4 _AlgaeWarpSpeed;
                float  _AlgaePaintChannel;
                float  _AlgaePaintStrength;
                float  _AlgaePaintCutoff;
                float  _AlgaePaintSoftness;
                float  _AlgaePaintWobble;

                float4 _SkyTiling;
                float4 _SkyScrollSpeed;
                float  _SkyReflectionStrength;

                float _PlaneHeight;
                float _ReflectDistance;
                float _SSRSteps;
                float _SSRThickness;
                float _ReflectionDistortion;
                float _EnvReflectionStrength;
                float _EdgeFadeWidth;

                float _LargeNoiseScale;
                float4 _LargeNoiseSpeed;
                float _LargeNoiseStrength;

                float _SmallNoiseScale;
                float4 _SmallNoiseSpeed;
                float _SmallNoiseStrength;

                float4 _WaveNormalMap_ST;
                float  _WaveNormalStrength;
                float4 _WaveScrollA;
                float4 _WaveScrollB;
                float  _WaveLayerBStrength;
                float  _WaveLayerBScale;
                float  _WaveLayerBRotation;

                float4 _FoamColor;
                float  _FoamDistance;
                float  _FoamSpeed;
                float  _FoamStrokeWidth;
                float  _FoamSoftness;
                float  _FoamContactStrength;
                float  _FoamDistortion;
                float  _FoamNoiseScale;
                float4 _FoamScrollSpeed;

                float _RippleNormalStrength;
                float _RippleFoamStrength;

                float _FoamEdgeRejection;
                float _FoamEdgeThreshold;

                // Lit
                float  _LightingEnabled;
                float  _LightingStrength;
                float  _MinBrightness;
                float  _Smoothness;
                float  _Metallic;
                float  _SpecularOff;
                float  _ReceiveShadowsOff;
                float  _LitNormalStrength;
                float4 _EmissionColor;

            CBUFFER_END

            // ─────────────────────────────────────────────────────────────
            // Ripple system, inlined from WaterRipples.hlsl.
            // Globals uploaded by RippleManager.cs. Kept OUTSIDE the
            // UnityPerMaterial CBUFFER: global arrays set via
            // Shader.SetGlobalVectorArray must not live in UnityPerMaterial
            // or the SRP Batcher rejects the shader.
            // ─────────────────────────────────────────────────────────────
            // ── Global arrays uploaded by RippleManager.cs ────────────────────────────
            // PackA: (originX, originY, originZ, birthTime)
            // PackB: (maxRadius, expandSpeed, strength, ringWidth)
            float4 _RipplePackA[16];
            float4 _RipplePackB[16];
            int _RippleCount;
            float4 _RippleFoamColor;

            // ── Distortion controls uploaded by RippleManager.cs ──────────────────────
            // 0 = perfectly circular ripples (recommended default for a clean stylized
            // look). Push toward 1 only if you want a wobbly/irregular ring shape.
            float _RippleDistortionAmount;
            float _RippleDistortionFrequency;

            // ──────────────────────────────────────────────────────────────────────────
            // Cheap angular noise used to distort each ripple's ring so it isn't a
            // perfect circle. Skipped entirely (returns 0) when distortionAmount is 0,
            // so leaving it at default costs nothing extra for a clean circular look.
            // ──────────────────────────────────────────────────────────────────────────
            float RippleAngularDistortion(float angle, float seed, float currentTime, float amount, float frequency)
            {
                if (amount <= 0.0001)
                    return 0.0;

                float drift = currentTime * 1.0;

                float n =
                      sin(angle * round(frequency) + seed * 20.0 + drift) * 1.00
                    + sin(angle * round(frequency * 1.8) + seed * 33.0 + drift * 1.3) * 0.45
                    + sin(angle * round(frequency * 2.6) + seed * 11.0 + drift * 0.7) * 0.20;

                n /= 1.65;
                return n * amount * 0.25;
            }

            // ──────────────────────────────────────────────────────────────────────────
            // SampleRipples
            //
            // worldPos      : fragment world-space position (use World Position node)
            // currentTime   : Time node's .x (Unity's built-in time)
            //
            // OUT rippleNormal : accumulated tangent-space XY normal offset from all ripples
            // OUT foamMask     : 0..1 foam intensity accumulated from all ripple ring edges
            // ──────────────────────────────────────────────────────────────────────────
            void SampleRipples_float(
                float3 worldPos,
                float currentTime,
                out float2 rippleNormal,
                out float foamMask)
            {
                rippleNormal = float2(0.0, 0.0);
                foamMask = 0.0;

                int rippleCount = min(_RippleCount, 16);

                // |angular distortion| <= amount * 0.25, so a ripple can never reach
                // outside [R*(1-maxStretch) - ringWidth - 0.05 , R*(1+maxStretch) + 0.1].
                float maxStretch = 0.25 * max(_RippleDistortionAmount, 0.0);

                [loop]
                for (int i = 0; i < rippleCount; i++)
                {
                    float4 pA = _RipplePackA[i];
                    float4 pB = _RipplePackB[i];

                    float3 origin = pA.xyz;
                    float birthTime = pA.w;
                    float maxRadius = pB.x;
                    float expandSpeed = pB.y;
                    float strength = pB.z;
                    float ringWidth = pB.w;

                    // Skip dead/uninitialised slots
                    if (strength <= 0.001 || maxRadius <= 0.001)
                        continue;

                    // ── Ripple Age & Radius ──────────────────────────────────────────
                    float age = currentTime - birthTime;
                    float lifetime = maxRadius / expandSpeed;
                    float normalizedAge = saturate(age / lifetime); // 0=born, 1=dead

                    float currentRadius = age * expandSpeed;

                    if (currentRadius <= 0.0 || normalizedAge >= 1.0)
                        continue;

                    // ── Distance from Fragment to Ripple Origin (XZ plane) ──────────
                    float2 toFrag = float2(worldPos.x - origin.x, worldPos.z - origin.z);
                    float dist2 = dot(toFrag, toFrag);

                    // ── Early-out (no visual change): fragment is nowhere near this ring ──
                    float rMax = currentRadius * (1.0 + maxStretch) + 0.1;
                    if (dist2 > rMax * rMax)
                        continue;
                    float rMin = currentRadius * (1.0 - maxStretch) - ringWidth - 0.05;
                    if (rMin > 0.0 && dist2 < rMin * rMin)
                        continue;

                    float dist = sqrt(dist2);

                    // ── Per-ripple distortion seed & distorted radius ────────────────
                    // atan2 is only needed when distortion is actually used.
                    float distortion = 0.0;
                    if (_RippleDistortionAmount > 0.0001)
                    {
                        float angle = atan2(toFrag.y, toFrag.x);
                        float rippleSeed = frac(birthTime * 0.6180339887);
                        distortion = RippleAngularDistortion(
                            angle, rippleSeed, currentTime,
                            _RippleDistortionAmount, _RippleDistortionFrequency);
                    }
                    float distortedRadius = currentRadius * (1.0 + distortion);

                    // ── Ring Mask ────────────────────────────────────────────────────
                    float innerEdge = distortedRadius - ringWidth;
                    float outerEdge = distortedRadius;

                    float ringMask = smoothstep(innerEdge - 0.05, innerEdge, dist)
                                   * (1.0 - smoothstep(outerEdge - 0.05, outerEdge, dist));

                    // ── Age Falloff ──────────────────────────────────────────────────
                    float ageFade = pow(1.0 - normalizedAge, 2.0);

                    // ── Normal Perturbation ──────────────────────────────────────────
                    float2 dir = (dist > 0.001) ? (toFrag / dist) : float2(1, 0);

                    float ringCenter = distortedRadius - ringWidth * 0.5;
                    float ringPhase = (dist - ringCenter) / (ringWidth * 0.5);

                    float sinWave = sin(ringPhase * 3.14159);

                    float2 perturbation = dir * sinWave * ringMask * ageFade * strength * 3.0;
                    rippleNormal += perturbation;

                    // ── Foam at Ring Leading Edge ────────────────────────────────────
                    float foamEdge = distortedRadius - ringWidth * 0.25;
                    float foamBand = smoothstep(foamEdge, distortedRadius, dist)
                                    * (1.0 - smoothstep(distortedRadius, distortedRadius + 0.1, dist));

                    foamMask += (1.0 - foamMask) * saturate(foamBand * ageFade * strength);
                }

                rippleNormal *= rsqrt(1.0 + dot(rippleNormal, rippleNormal) / 2.25);
                foamMask = saturate(foamMask);
            }

            TEXTURECUBE(_SkyCube);
            SAMPLER(sampler_SkyCube);

            TEXTURE2D(_PatchNoiseTex);
            SAMPLER(sampler_PatchNoiseTex);

            TEXTURE2D(_AlbedoTex);
            SAMPLER(sampler_AlbedoTex);

            TEXTURE2D(_AlbedoWarpTex);
            SAMPLER(sampler_AlbedoWarpTex);

            TEXTURE2D(_AlgaeWarpTex);
            SAMPLER(sampler_AlgaeWarpTex);

            TEXTURE2D(_WaveNormalMap);
            SAMPLER(sampler_WaveNormalMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;      // vertex paint
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float4 vertexColor : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3  vertexLighting : TEXCOORD5;
            #endif
            };

            // ---------------------------------------------------------
            // Cheap value-noise, hand-rolled (no texture sample needed).
            // Good enough for painterly distortion; swap for a noise
            // texture later if you want a more "hand painted" look.
            // ---------------------------------------------------------
            float2 Hash2(float2 p)
            {
            #if PW_FAST_NOISE
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy) * 2.0 - 1.0;
            #else
                p = float2(dot(p, float2(127.1, 311.7)),
                           dot(p, float2(269.5, 183.3)));
                return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
            #endif
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = dot(Hash2(i + float2(0,0)), f - float2(0,0));
                float b = dot(Hash2(i + float2(1,0)), f - float2(1,0));
                float c = dot(Hash2(i + float2(0,1)), f - float2(0,1));
                float d = dot(Hash2(i + float2(1,1)), f - float2(1,1));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // ---------------------------------------------------------
            // Anti-tiled patch noise (single texture, no visible repeat):
            //  - a slow, large "macro" sample domain-warps the UVs,
            //  - two crisp layers with different scale / rotation / scroll
            //    direction are switched between by the macro value, so their
            //    repeat periods never line up.
            // Returns the raw noise value (0..1).
            // ---------------------------------------------------------
            // Standard HSV -> RGB (all channels 0..1).
            float3 HSVToRGB(float3 c)
            {
                float4 K = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
                float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
                return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
            }

            // Exact sRGB -> linear (own implementation; the URP helper name
            // differs between Unity versions).
            float3 PW_SRGBToLinear(float3 c)
            {
                float3 lo = c / 12.92;
                float3 hi = pow(max((c + 0.055) / 1.055, 0.0), 2.4);
                return lerp(hi, lo, step(c, 0.04045));
            }

            float2 Rot2(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            float SamplePatchNoise(float2 xz)
            {
                float t = _Time.y;
                // Texture Tiling (xy) and Offset (zw) from the material inspector.
                float2 p = xz * _PatchNoiseTex_ST.xy + _PatchNoiseTex_ST.zw;
                float2 v = _PatchSpeed.xy;

                float macro = SAMPLE_TEXTURE2D(_PatchNoiseTex, sampler_PatchNoiseTex,
                    Rot2(p * 0.137, 0.35) + t * v * 0.3).r;
                float2 warp = (macro - 0.5) * _PatchWarp;

                float a = SAMPLE_TEXTURE2D(_PatchNoiseTex, sampler_PatchNoiseTex,
                    p + t * v + warp).r;
                float b = SAMPLE_TEXTURE2D(_PatchNoiseTex, sampler_PatchNoiseTex,
                    Rot2(p * 0.618, 0.9) + float2(7.13, 3.71) - t * v * 0.7 + warp * 0.7).r;

                return lerp(a, b, smoothstep(0.4, 0.6, macro));
            }

            // ---------------------------------------------------------
            // Texture warp (used by Albedo + Algae, same idea as the patch
            // domain warp). Two scrolling samples give an X and a Y offset.
            // A mid-gray texture returns (0,0) = no warp.
            // ---------------------------------------------------------
            float2 SampleWarp(
                TEXTURE2D_PARAM(tex, samp),
                float2 xz, float4 st, float2 speed, float amount)
            {
                float t = _Time.y;
                float2 p = xz * st.xy + st.zw;

                float a = SAMPLE_TEXTURE2D(tex, samp, p + t * speed).r;
                float b = SAMPLE_TEXTURE2D(tex, samp,
                    Rot2(p * 0.73, 1.1) + float2(5.2, 1.3) - t * speed * 0.7).r;

                return (float2(a, b) - 0.5) * amount;
            }

            // ---------------------------------------------------------
            // Scrolling wave normal map: two layers (second one scaled,
            // rotated and scrolled differently). Returns the world-space
            // XZ tilt of the water surface.
            // ---------------------------------------------------------
            float2 SampleWaveNormal(float2 xz)
            {
                float t = _Time.y;
                float2 p = xz * _WaveNormalMap_ST.xy + _WaveNormalMap_ST.zw;

                float2 uvA = p + t * _WaveScrollA.xy;
                float3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_WaveNormalMap, sampler_WaveNormalMap, uvA));

                float ang = radians(_WaveLayerBRotation);
                float2 uvB = Rot2(p * _WaveLayerBScale, ang) + float2(3.7, 8.1) + t * _WaveScrollB.xy;
                float3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_WaveNormalMap, sampler_WaveNormalMap, uvB));
                // The UVs of layer 2 were rotated, so rotate its normal back into world space.
                float2 nBxy = Rot2(nB.xy, -ang);

                return (nA.xy + nBxy * _WaveLayerBStrength) * _WaveNormalStrength;
            }

            // ---------------------------------------------------------
            // Vertex paint helpers
            // ---------------------------------------------------------
            float GetChannel(float4 c, float ch)
            {
                return ch < 0.5 ? c.r : (ch < 1.5 ? c.g : (ch < 2.5 ? c.b : c.a));
            }

            // Turns a painted vertex value into a wobbly mask. Vertex colors are
            // only smooth gradients, so the wobble is applied where it can show:
            // in the transition zone of the paint (weight peaks at paint = 0.5,
            // is 0 at paint 0 and 1, so unpainted stays clean and fully painted
            // stays solid). The noise passed in is already warped + scrolling.
            float PaintMask(float paint, float noise01, float wobble, float cutoff, float softness)
            {
                paint = saturate(paint);
                float edgeWeight = 4.0 * paint * (1.0 - paint);
                float m = paint + (noise01 - 0.5) * wobble * edgeWeight;
                float lo = max(cutoff - softness, 0.0001);
                float hi = max(min(cutoff + softness, 0.9999), lo + 0.0001);
                return smoothstep(lo, hi, m);
            }

            // ---------------------------------------------------------
            // Projection-agnostic helpers (perspective AND orthographic)
            // ---------------------------------------------------------
            float3 GetViewDirWS(float3 posWS)
            {
                // Perspective: rays fan out from the camera position.
                // Orthographic: every ray is parallel to the camera forward
                // axis, so "position - cameraPos" is NOT the view direction.
                float3 persp = normalize(posWS - GetCameraPositionWS());
                float3 ortho = -UNITY_MATRIX_V[2].xyz;
                return IsPerspectiveProjection() ? persp : ortho;
            }

            float RawDepthToEyeDepth(float rawDepth)
            {
                float eyeDepth;
                UNITY_BRANCH
                if (IsPerspectiveProjection())
                {
                    eyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                }
                else
                {
                    // Orthographic: raw depth is already linear across near..far.
                    #if defined(UNITY_REVERSED_Z)
                        rawDepth = 1.0 - rawDepth;
                    #endif
                    eyeDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                return eyeDepth;
            }

            // LOD-0 point sample: safe inside loops with divergent breaks.
            float LoadRawDepth(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp,
                    UnityStereoTransformScreenSpaceTex(uv), 0).r;
            }

            float2 ClipToScreenUV(float4 c)
            {
                float2 uv = c.xy / c.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif
                return uv;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Shrinks the ray's [0..sMax] range so it stays inside one clip plane
            // (d = distance to the plane, linear along the ray: d0 at start, d1 at end).
            void ClipRayToPlane(float d0, float d1, inout float sMax)
            {
                if (d1 < 0.0)
                {
                    d0 = max(d0, 0.0);
                    sMax = min(sMax, d0 / (d0 - d1));
                }
            }

            // ---------------------------------------------------------
            // Planar reflection by ray-marching the mirrored view ray
            // against the camera depth buffer. (Same result as before.)
            //
            // OPTIMIZED: a straight world ray stays a straight line in
            // homogeneous clip space, so the ray is projected ONCE (start +
            // end) and every step is just a lerp + divide. The old version
            // did 2 matrix transforms per step (+5 more in the refinement).
            // The ray is also clipped to the screen up front, so no steps
            // are spent on the part that would have left the screen.
            // Sample positions are the same as the old loop.
            // ---------------------------------------------------------
            void PlanarReflectionMarch(
                float3 originWS,
                float3 reflDir,
                float2 pixelSeed,
                out float2 hitUV,
                out float hitMask)
            {
                hitUV = float2(0.0, 0.0);
                hitMask = 0.0;

                // Grazing / downward rays cannot reflect scene geometry.
                if (reflDir.y < 0.02)
                    return;

                // Ray endpoints (s = 0 at the water, s = 1 at Max Distance).
                float3 endWS = originWS + reflDir * _ReflectDistance;
                float4 c0 = TransformWorldToHClip(originWS);
                float4 c1 = TransformWorldToHClip(endWS);
                float  vd0 = -TransformWorldToView(originWS).z;   // eye depth along the ray
                float  vd1 = -TransformWorldToView(endWS).z;

                // Clip to the screen rectangle + in front of the camera.
                float sMax = 1.0;
                ClipRayToPlane(c0.w - c0.x, c1.w - c1.x, sMax);
                ClipRayToPlane(c0.w + c0.x, c1.w + c1.x, sMax);
                ClipRayToPlane(c0.w - c0.y, c1.w - c1.y, sMax);
                ClipRayToPlane(c0.w + c0.y, c1.w + c1.y, sMax);
                ClipRayToPlane(c0.w - 1e-4, c1.w - 1e-4, sMax);
                if (sMax <= 0.0)
                    return;

                float4 dc  = c1 - c0;
                float  dvd = vd1 - vd0;

                int   steps0   = max((int)_SSRSteps, 4);
                float invSteps = 1.0 / steps0;
                float jitter   = Hash21(pixelSeed); // hides step banding

                // Only iterate over the part of the ray that is on screen.
                int steps = min(steps0, (int)ceil(steps0 * sMax) + 1);

                float sPrev = 0.0;
                float sHit  = 0.0;
                bool  found = false;

                [loop]
                for (int i = 0; i < steps; i++)
                {
                    float s = (i + 0.55 + jitter * 0.9) * invSteps;
                    if (s > sMax)
                        break; // ray left the screen

                    float2 uv  = ClipToScreenUV(c0 + dc * s);
                    float  raw = LoadRawDepth(uv);
                    float diff = (vd0 + dvd * s) - RawDepthToEyeDepth(raw);

                    // Ray is just behind a visible surface -> candidate hit.
                    if (diff > 0.0 && diff < _SSRThickness)
                    {
                        // Ignore surfaces below the water (seabed etc.).
                        float3 sceneWS = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                        if (sceneWS.y > _PlaneHeight - 0.05)
                        {
                            found = true;
                            sHit = s;
                            break;
                        }
                    }
                    sPrev = s;
                }

                if (!found)
                    return;

                // Binary refinement between last miss and first hit.
                float lo = sPrev;
                float hi = sHit;
                [unroll]
                for (int j = 0; j < 5; j++)
                {
                    float m = 0.5 * (lo + hi);
                    float d = (vd0 + dvd * m)
                            - RawDepthToEyeDepth(LoadRawDepth(ClipToScreenUV(c0 + dc * m)));
                    if (d > 0.0) hi = m; else lo = m;
                }

                float2 finalUV = ClipToScreenUV(c0 + dc * hi);

                float2 edge = smoothstep(0.0, _EdgeFadeWidth, finalUV) *
                              smoothstep(0.0, _EdgeFadeWidth, 1.0 - finalUV);
                float distFade = 1.0 - smoothstep(0.7, 1.0, hi);   // hi is already distance / Max Distance

                hitUV = finalUV;
                hitMask = edge.x * edge.y * distFade;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS);
                OUT.positionCS  = vpi.positionCS;
                OUT.positionWS  = vpi.positionWS;
                OUT.screenPos   = vpi.positionNDC; // xy/w gives screen UV
                OUT.uv          = IN.uv;
                OUT.vertexColor = IN.color;
                OUT.fogFactor   = ComputeFogFactor(vpi.positionCS.z);
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                OUT.vertexLighting = VertexLighting(vpi.positionWS, float3(0.0, 1.0, 0.0));
            #endif
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;

                // ---------------- Depth ----------------
                // RawDepthToEyeDepth handles perspective AND orthographic
                // (see helper above).
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = RawDepthToEyeDepth(sceneRawDepth);
                float surfaceEyeDepth = -TransformWorldToView(IN.positionWS).z;

                // ---------------- Water color ----------------
                float depthDiff = saturate((sceneEyeDepth - surfaceEyeDepth) / max(_DepthFade, 0.0001));
                half3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthDiff);

                half3 surfaceColor = waterColor;

                // ---------------- Wet patches ----------------
                float patchMask = 0.0;
                if (_PatchesEnabled > 0.5)
                {
                    // Soft cloudy patches: a wide smoothstep gives gradual, blended edges.
                    float patchNoise = SamplePatchNoise(IN.positionWS.xz);
                    patchMask = smoothstep(
                        (1.0 - _PatchCoverage) - _PatchSoftness,
                        (1.0 - _PatchCoverage) + _PatchSoftness,
                        patchNoise);

                    // The patch is a tint OF the water color (not a separate flat
                    // color), so it always follows shallow/deep and blends softly.
                    surfaceColor = lerp(waterColor, waterColor * _PatchTint.rgb, patchMask);
                }

                // ---------------- Albedo overlay (noise and/or vertex paint) ----------------
                float albedoMask = 0.0;
                if (_AlbedoEnabled > 0.5 || _AlbedoPaintEnabled > 0.5)
                {
                    // Texture warp, same idea as the patch domain warp.
                    float2 albedoWarp = SampleWarp(
                        TEXTURE2D_ARGS(_AlbedoWarpTex, sampler_AlbedoWarpTex),
                        IN.positionWS.xz, _AlbedoWarpTex_ST, _AlbedoWarpSpeed.xy, _AlbedoWarpAmount);

                    // A grayscale noise texture (Tiling/Offset in world XZ, scrolling)
                    // varies brightness and hue; the color itself comes from HSV.
                    float2 albedoUV = IN.positionWS.xz * _AlbedoTex_ST.xy + _AlbedoTex_ST.zw
                                       + _Time.y * _AlbedoScrollSpeed.z * _AlbedoScrollSpeed.xy
                                       + albedoWarp;
                    float albedoGray = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, albedoUV).r;

                    float albedoHue = frac(_AlbedoHue + (albedoGray - 0.5) * _AlbedoNoiseHue);
                    float albedoVal = _AlbedoValue * lerp(1.0, albedoGray, _AlbedoNoiseValue);
                    half3 albedoRGB = HSVToRGB(float3(albedoHue, _AlbedoSaturation, albedoVal));
                    // HSV is picked like a normal color (sRGB) -> convert for linear projects.
                    #if !defined(UNITY_COLORSPACE_GAMMA)
                        albedoRGB = PW_SRGBToLinear(albedoRGB);
                    #endif

                    float2 albedoBlendUV = IN.positionWS.xz * _AlbedoBlendScale
                                            + _Time.y * _AlbedoScrollSpeed.z * 0.5 * _AlbedoScrollSpeed.xy
                                            + albedoWarp;
                    float albedoBlendNoise = ValueNoise(albedoBlendUV) * 0.5 + 0.5;

                    if (_AlbedoPaintEnabled > 0.5)
                    {
                        // PAINT MODE: only painted areas show. The noise-driven coverage
                        // is ignored; the noise only wobbles/breaks up the painted edge.
                        float albedoPaint = GetChannel(IN.vertexColor, _AlbedoPaintChannel);
                        albedoMask = PaintMask(albedoPaint, albedoBlendNoise,
                            _AlbedoPaintWobble, _AlbedoPaintCutoff, _AlbedoPaintSoftness)
                            * _AlbedoPaintStrength;
                    }
                    else
                    {
                        // NOISE MODE (Albedo switch on, paint switch off)
                        albedoMask = smoothstep(
                            _AlbedoBlendCutoff - _AlbedoBlendSoftness,
                            _AlbedoBlendCutoff + _AlbedoBlendSoftness,
                            albedoBlendNoise) * _AlbedoStrength;
                    }

                    surfaceColor = lerp(surfaceColor, albedoRGB, albedoMask);
                }

                // ---------------- Algae / surface growth (noise and/or vertex paint) ----------------
                float algaeMask = 0.0;
                if (_AlgaeEnabled > 0.5 || _AlgaePaintEnabled > 0.5)
                {
                    float2 algaeWarp = SampleWarp(
                        TEXTURE2D_ARGS(_AlgaeWarpTex, sampler_AlgaeWarpTex),
                        IN.positionWS.xz, _AlgaeWarpTex_ST, _AlgaeWarpSpeed.xy, _AlgaeWarpAmount);

                    float2 algaeUV = IN.positionWS.xz * _AlgaeScale + _Time.y * _AlgaeSpeed.xy
                                      + algaeWarp;
                    float algaeNoise = ValueNoise(algaeUV) * 0.5 + 0.5;

                    if (_AlgaePaintEnabled > 0.5)
                    {
                        // PAINT MODE: only painted areas show (noise only wobbles the edge).
                        float algaePaint = GetChannel(IN.vertexColor, _AlgaePaintChannel);
                        algaeMask = PaintMask(algaePaint, algaeNoise,
                            _AlgaePaintWobble, _AlgaePaintCutoff, _AlgaePaintSoftness)
                            * _AlgaePaintStrength;
                    }
                    else
                    {
                        // NOISE MODE (Algae switch on, paint switch off)
                        algaeMask = smoothstep(
                            _AlgaeCutoff - _AlgaeSoftness,
                            _AlgaeCutoff + _AlgaeSoftness,
                            algaeNoise) * _AlgaeStrength;
                    }

                    surfaceColor = lerp(surfaceColor, _AlgaeColor.rgb, algaeMask);
                }

                // ---------------- Ripples (reflection wobble, ripple foam, lit normal) ----------------
                float2 rippleNormal = float2(0.0, 0.0);
                float rippleFoam = 0.0;
                if (_RippleCount > 0 &&
                    (_ReflectionEnabled > 0.5 || _FoamEnabled > 0.5 || _LightingEnabled > 0.5))
                {
                    SampleRipples_float(IN.positionWS, _Time.y, rippleNormal, rippleFoam);
                }

                // ---------------- Wave normal map (shared by reflections and lighting) ----------------
                // World-space XZ tilt of the surface from the scrolling normal maps.
                float2 waveTilt = float2(0.0, 0.0);
                if (_WaveNormalEnabled > 0.5)
                {
                    waveTilt = SampleWaveNormal(IN.positionWS.xz);
                }

                // ---------------- Matte layers (patches, albedo, algae) ----------------
                // They reduce reflection and smoothness, so bare water reads as wet/shiny.
                float matteMask = saturate(max(
                    patchMask   * _PatchReflectionSuppression,
                    max(albedoMask * _AlbedoReflectionEffect,
                        algaeMask  * _AlgaeReflectionEffect)));

                // ---------------- Foams (computed first: foam is matte and gets lit with the water) ----------------
                float foamMask = 0.0;
                half3 foamTint = _FoamColor.rgb;
                if (_FoamEnabled > 0.5)
                {
                    // ---------------- Intersection Foam (traveling strokes) ----------------
                    // foamGradient is BOUNDED 0..1: 1 right at the contact line,
                    // 0 once the water is deeper than Travel Distance. A tall
                    // submerged mesh cannot re-trigger the pattern further down,
                    // since depth past Travel Distance always reads as 0.
                    float travel = max(_FoamDistance, 0.0001);
                    float intersectDepth = max(sceneEyeDepth - surfaceEyeDepth, 0.0);

                    // Derivative must be taken outside the branch below.
                    float depthScreenDeriv = fwidth(sceneEyeDepth);

                    float intersectionFoam = 0.0;

                    // Open water (nothing within Travel Distance): every term below was
                    // multiplied by nearMask = 0 before, so skipping it changes nothing
                    // and saves the wobble noise + stroke math on most of the water.
                    if (intersectDepth < travel)
                    {
                        // foamGradient is BOUNDED 0..1: 1 right at the contact line,
                        // 0 once the water is deeper than Travel Distance.
                        float foamGradient = 1.0 - saturate(intersectDepth / travel);

                        // Slight wobble so the ring is not a perfectly clean circle.
                        float2 wobbleUV = IN.positionWS.xz * _FoamNoiseScale
                                           + _Time.y * _FoamScrollSpeed.xy;
                        float wobble = ValueNoise(wobbleUV) * 0.65
                                     + ValueNoise(wobbleUV * 2.7 + 13.1) * 0.35;
                        float g = saturate(foamGradient + wobble * _FoamDistortion * 0.15);

                        // Two overlapping strokes, offset half a cycle apart.
                        float halfW = max(_FoamStrokeWidth, 0.0001);

                        [unroll]
                        for (int k = 0; k < 2; k++)
                        {
                            float age = frac(_Time.y * _FoamSpeed + (float)k * 0.5);
                            float ringPos = 1.0 - age;

                            float stroke = 1.0 - smoothstep(halfW * (1.0 - _FoamSoftness), halfW, abs(g - ringPos));
                            float fade = (1.0 - age) * (1.0 - age);

                            intersectionFoam = max(intersectionFoam, stroke * fade);
                        }

                        // Steady foam right at the contact line.
                        float contactFoam = smoothstep(0.85, 1.0, g) * _FoamContactStrength;
                        intersectionFoam = max(intersectionFoam, contactFoam);

                        // ---------------- Silhouette Edge Rejection ----------------
                        float edgeConfidence = 1.0 - saturate(depthScreenDeriv / max(_FoamEdgeThreshold, 0.0001));
                        edgeConfidence = lerp(1.0, edgeConfidence, _FoamEdgeRejection);

                        intersectionFoam *= edgeConfidence;
                    }

                    // ---------------- Foam Composite ----------------
                    float combinedFoam = saturate(
                        max(intersectionFoam, rippleFoam * _RippleFoamStrength));

                    foamTint = lerp(_FoamColor.rgb, _RippleFoamColor.rgb,
                                    saturate(rippleFoam * _RippleFoamStrength - intersectionFoam));
                    foamMask = combinedFoam * _FoamColor.a;
                }

                half3 baseColor = lerp(surfaceColor, foamTint, foamMask);

                // ---------------- Lighting (Lit) ----------------
                half3 litColor = baseColor;
                if (_LightingEnabled > 0.5)
                {
                    // Surface normal: flat water tilted by the wave normal map and ripples.
                    float2 litTilt = (waveTilt + rippleNormal * _RippleNormalStrength) * _LitNormalStrength;
                    float3 normalWS = normalize(float3(litTilt.x, 1.0, litTilt.y));

                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.positionWS;
                    inputData.normalWS = normalWS;
                    inputData.viewDirectionWS = -GetViewDirWS(IN.positionWS);   // surface -> camera (works for ortho too)
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #else
                    inputData.shadowCoord = float4(0.0, 0.0, 0.0, 0.0);
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    inputData.vertexLighting = IN.vertexLighting;
                #else
                    inputData.vertexLighting = half3(0.0, 0.0, 0.0);
                #endif
                    inputData.bakedGI = SampleSH(normalWS);
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    inputData.shadowMask = half4(1.0, 1.0, 1.0, 1.0);

                    SurfaceData surfaceData = (SurfaceData)0;
                    surfaceData.albedo = baseColor;
                    surfaceData.metallic = _Metallic;
                    surfaceData.specular = half3(0.0, 0.0, 0.0);
                    surfaceData.smoothness = _Smoothness * (1.0 - saturate(max(matteMask, foamMask)));
                    surfaceData.occlusion = 1.0;
                    surfaceData.alpha = 1.0;
                    surfaceData.normalTS = half3(0.0, 0.0, 1.0);
                    surfaceData.emission = _EmissionColor.rgb;

                    half3 lit = UniversalFragmentPBR(inputData, surfaceData).rgb;
                    lit = max(lit, baseColor * _MinBrightness);
                    litColor = lerp(baseColor, lit, _LightingStrength);
                }

                half3 finalColor = litColor;

                // ---------------- Reflections ----------------
                // Drawn over the lit surface (a reflection already is scene light, so it is not lit again).
                // Matte layers / foam can cancel the reflection completely; when they do,
                // skip all of the reflection work (the result differs by < 0.4%).
                float reflectionGate = (1.0 - matteMask) * (1.0 - foamMask);
                if (_ReflectionEnabled > 0.5 && reflectionGate > 0.004)
                {
                    // ---------------- Distortion noises ----------------
                    float2 largeUV = IN.positionWS.xz * _LargeNoiseScale
                                      + _Time.y * _LargeNoiseSpeed.xy;
                    float2 smallUV = IN.positionWS.xz * _SmallNoiseScale
                                      + _Time.y * _SmallNoiseSpeed.xy;

                    float2 largeNoise = float2(ValueNoise(largeUV), ValueNoise(largeUV + 17.13));
                    float2 smallNoise = float2(ValueNoise(smallUV), ValueNoise(smallUV + 91.7));

                    float2 distortOffset = largeNoise * _LargeNoiseStrength
                                          + smallNoise * _SmallNoiseStrength;

                    float2 rippleOffset = rippleNormal * _RippleNormalStrength;
                    distortOffset += rippleOffset;

                    // (wave normal map: waveTilt is computed above)

                    // ---------------- Sky reflection (cubemap) ----------------
                    float3 flatNormal = float3(0, 1, 0);
                    float3 viewDir = GetViewDirWS(IN.positionWS);
                    float3 skyReflectDir = reflect(viewDir, flatNormal);

                    float2 skyScroll = _Time.y * _SkyScrollSpeed.z * _SkyScrollSpeed.xy;
                    float3 skySampleDir = skyReflectDir
                        + float3((distortOffset - rippleOffset + skyScroll) * _SkyTiling.xy, 0.0)
                        + float3(rippleOffset.x * _SkyTiling.x, 0.0, rippleOffset.y * _SkyTiling.y)
                        + float3(waveTilt.x, 0.0, waveTilt.y);

                    half4 skyColor = SAMPLE_TEXTURECUBE(_SkyCube, sampler_SkyCube, skySampleDir);

                    // ---------------- Environmental SSR (true mirror) ----------------
                    // Distortion tilts the water NORMAL, so the reflected ray
                    // itself wobbles (instead of just smearing a screen UV).
                    float3 reflNormal = normalize(flatNormal
                        + float3(distortOffset.x, 0.0, distortOffset.y) * _ReflectionDistortion
                        + float3(waveTilt.x, 0.0, waveTilt.y));
                    float3 reflDir = reflect(viewDir, reflNormal);

                    float2 hitUV = float2(0.0, 0.0);
                    float validMask = 0.0;
                    if (_EnvReflectionStrength > 0.001)
                        PlanarReflectionMarch(IN.positionWS, reflDir, IN.positionCS.xy, hitUV, validMask);

                    // Sky is the guaranteed base layer; SSR overlays where the ray hit something.
                    half3 reflectionComposite = skyColor.rgb;
                    if (validMask > 0.0)
                    {
                        // LOD 0: safe inside a divergent branch (the opaque texture has no mips).
                        half3 envReflectionColor = SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp,
                            UnityStereoTransformScreenSpaceTex(hitUV), 0).rgb;
                        reflectionComposite = lerp(skyColor.rgb, envReflectionColor, validMask);
                    }

                    // ---------------- Final combine ----------------
                    float totalReflectionStrength = saturate(_SkyReflectionStrength + _EnvReflectionStrength * validMask);
                    totalReflectionStrength *= reflectionGate;
                    finalColor = lerp(litColor, reflectionComposite, totalReflectionStrength);
                }

                finalColor = MixFog(finalColor, IN.fogFactor);

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
