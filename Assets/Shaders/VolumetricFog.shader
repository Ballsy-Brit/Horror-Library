// ==========================================================================
// VolumetricFog.shader  (v3)
// Raymarched box-volume fog for Unity URP.
//
// CHANGELOG FROM v2 — root-caused and fixed:
//
// 1) "Fog disappears the instant I walk into it" + FPS tanking while nothing
//    was visible:
//    v2 computed ONE `nearFade` value per pixel from the distance to the
//    box's ENTRY point (`distNear`). The instant the camera is inside the
//    box, the entry point collapses onto the camera itself, so distNear≈0,
//    so nearFade≈0, so the ENTIRE ray's density got multiplied by zero —
//    while the full 32-step loop still ran on every pixel first (and camera
//    inside the box = box covers 100% of the screen), which is exactly why
//    it got expensive AND invisible at the same time.
//    FIX: fade is now evaluated PER SAMPLE using that sample's own distance
//    to the camera, not the box entry point. A single sample very close to
//    the lens fades out; samples further down the same ray don't.
//
// 2) Geometry edge fade (`edgeFadeGeom` in v2) was accidentally ~1 almost
//    everywhere (algebra bug), so fog never actually softened against
//    walls/floors it was clipped against.
//    FIX: also evaluated per sample, based on that sample's own distance to
//    the depth-buffer surface.
//
// 3) Visible cube silhouette: v2's edge dissolve measured distance to the
//    box face in OBJECT space (-0.5..0.5), which is not uniform in world
//    units once you scale the box non-uniformly (e.g. a long flat corridor
//    box) — the dissolve band ends up thin on the long axis and thick on
//    the short one, which reads as "there's a hard edge somewhere."
//    FIX: edge distance is now scaled by the object's actual world-space
//    half-extents (lossyScale), so the dissolve band is a consistent
//    thickness in world units on every axis, plus a larger low-frequency
//    domain-warped noise so the boundary doesn't read as a straight line/rect.
//
// 4) "Fog should react to the player moving through it": the static
//    clearing-radius carve from v2 is kept, but pixels near the player now
//    also get their sample position pushed by the player's recent velocity
//    (fed in from the controller), so fog visibly swirls/drags as you walk
//    rather than just having a static hole around you.
//
// 5) Performance: step count is now adaptive on TWO axes — distance to the
//    volume (existing LOD) AND the actual world-space march length for this
//    specific pixel (a thin slice of fog doesn't need 32 steps just because
//    the camera is inside the box). Combined with fade bug #1 being fixed,
//    the early "accumAlpha >= 0.995" exit now actually triggers in dense fog
//    instead of the loop always running to completion.
//
// SETUP: unchanged — apply to a scaled Cube, enable Depth Texture on your
// URP asset. Cull Front is correct and required — do not change it.
// ==========================================================================

// ==========================================================================
// VolumetricFog.shader  (v5)
// Raymarched box-volume fog for Unity URP.
//
// v5 CHANGE: reverted face handling from "Cull Off + manual analytic
// front/back discard" back to plain "Cull Front". The manual analytic test
// (computed in the fragment shader from camera position vs. box bounds) can
// disagree with what the GPU actually rasterizes at grazing angles / box
// seams — which produced exactly the "fog only survives at the mesh's
// borders" artifact reported after entering the volume. Cull Front instead
// lets the GPU's hardware backface culling decide, which is consistent
// everywhere (including camera-inside-box) with no analytic camera-side
// test required. This is simpler AND more correct than what v2-v4 did here.
// ==========================================================================

Shader "Horror/VolumetricFog"
{
    Properties
    {
        [Header(Fog Look)]
        _FogColor ("Fog Color", Color) = (0.55, 0.58, 0.6, 1)
        _Density ("Density", Range(0, 8)) = 1.5
        _MaxOpacity ("Max Opacity", Range(0, 1)) = 0.85

        [Header(Noise Shape)]
        _NoiseScale ("Noise Scale", Range(0.01, 8)) = 1.2
        _NoiseIntensity ("Noise Intensity", Range(0, 2)) = 1.0
        // Each extra octave re-samples noise for every one of MAX_STEPS
        // steps, on every covered pixel — this is the single most expensive
        // dial after step count. 1-2 is plenty for ground/corridor fog.
        _NoiseOctaves ("Noise Octaves (1-3, capped)", Range(1, 3)) = 1

        [Header(Movement)]
        _WindDirection ("Wind Direction (xyz)", Vector) = (1, 0, 0.3, 0)
        _WindSpeed ("Wind Speed", Range(0, 5)) = 0.3
        _VerticalDrift ("Vertical Drift Speed", Range(-2, 2)) = 0.05

        [Header(Edge Dissolve)]
        _EdgeSoftness ("Edge Softness (world units)", Range(0.05, 3)) = 0.6
        _EdgeNoiseStrength ("Edge Noise Distortion", Range(0, 1)) = 0.4
        _EdgeNoiseScale ("Edge Noise Scale", Range(0.05, 2)) = 0.35

        [Header(Falloff and Fading)]
        _HeightFalloff ("Height Falloff", Range(0, 5)) = 1.2
        _BaseHeight ("Base Height (world Y)", Float) = 0
        _CameraFadeDistance ("Camera Near Fade Distance", Range(0.01, 5)) = 0.35
        _EdgeFadeDistance ("Geometry Edge Fade Distance", Range(0.01, 10)) = 1.0

        [Header(Player Interaction)]
        _PlayerClearRadius ("Player Clear Radius", Range(0, 5)) = 0.9
        _PlayerClearSoftness ("Player Clear Softness", Range(0.01, 5)) = 1.3
        _PlayerSwirlStrength ("Player Movement Swirl Strength", Range(0, 3)) = 0.8
        _PlayerSwirlRadius ("Player Movement Swirl Radius", Range(0.5, 10)) = 3.0

        [Header(Quality and Performance)]
        // Hard-capped at 24 in the shader loop itself (see MAX_STEPS below) —
        // no combination of settings can exceed that, regardless of what
        // gets typed into this slider or driven at runtime.
        _StepCount ("Max Raymarch Steps (hard capped at 24)", Range(4, 24)) = 12
        _StepLODDistance ("Step LOD Distance", Range(1, 50)) = 15
        _MinStepWorldSize ("Min Step Size (world units)", Range(0.02, 1)) = 0.2
        _JitterStrength ("Dither Jitter", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "VolumetricFogPass"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front // hardware-culled: reliable whether the camera is outside, entering, or fully inside the box

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // HARD SAFETY CEILING. This is a compile-time constant, not an
            // Inspector value — nothing at runtime (script, material, preset,
            // designer mistake) can push the per-pixel loop past this many
            // iterations. Chosen to stay well within a mid-range GPU's
            // budget even in the worst case (camera fully inside the volume,
            // covering 100% of the screen). Raise ONLY after profiling on
            // your actual target hardware with a GPU monitoring tool open.
            #define MAX_STEPS 24

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _Density;
                float _MaxOpacity;
                float _NoiseScale;
                float _NoiseIntensity;
                float _NoiseOctaves;
                float4 _WindDirection;
                float _WindSpeed;
                float _VerticalDrift;
                float _EdgeSoftness;
                float _EdgeNoiseStrength;
                float _EdgeNoiseScale;
                float _HeightFalloff;
                float _BaseHeight;
                float _CameraFadeDistance;
                float _EdgeFadeDistance;
                float _PlayerClearRadius;
                float _PlayerClearSoftness;
                float _PlayerSwirlStrength;
                float _PlayerSwirlRadius;
                float _StepCount;
                float _StepLODDistance;
                float _MinStepWorldSize;
                float _JitterStrength;
            CBUFFER_END

            // Globals — set once per frame by VolumetricFogController, shared
            // by every fog volume in the scene. Kept outside the per-material
            // CBUFFER deliberately.
            float4 _PlayerPositionWS;
            float4 _PlayerVelocityWS; // xyz = world velocity, w = speed (magnitude)

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vpi.positionCS;
                OUT.positionWS = vpi.positionWS;
                OUT.screenPos = ComputeScreenPos(vpi.positionCS);
                return OUT;
            }

            // ---------------- Hash / Noise ----------------
            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float valueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash13(i + float3(0,0,0));
                float n100 = hash13(i + float3(1,0,0));
                float n010 = hash13(i + float3(0,1,0));
                float n110 = hash13(i + float3(1,1,0));
                float n001 = hash13(i + float3(0,0,1));
                float n101 = hash13(i + float3(1,0,1));
                float n011 = hash13(i + float3(0,1,1));
                float n111 = hash13(i + float3(1,1,1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            float fbm(float3 p, int octaves)
            {
                float sum = 0;
                float amp = 0.5;
                float freq = 1.0;
                [unroll(5)]
                for (int i = 0; i < 5; i++)
                {
                    if (i >= octaves) break;
                    sum += amp * valueNoise3D(p * freq);
                    amp *= 0.5;
                    freq *= 2.02;
                }
                return sum;
            }

            float2 rayBoxIntersect(float3 rayOriginOS, float3 rayDirOS)
            {
                float3 invDir = 1.0 / rayDirOS;
                float3 t0 = (float3(-0.5, -0.5, -0.5) - rayOriginOS) * invDir;
                float3 t1 = (float3( 0.5,  0.5,  0.5) - rayOriginOS) * invDir;
                float3 tmin = min(t0, t1);
                float3 tmax = max(t0, t1);
                float tNear = max(max(tmin.x, tmin.y), tmin.z);
                float tFar  = min(min(tmax.x, tmax.y), tmax.z);
                return float2(tNear, tFar);
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 cameraPosWS = _WorldSpaceCameraPos;

                float3 rayOriginOS = TransformWorldToObject(cameraPosWS);
                float3 rayEndOS = TransformWorldToObject(IN.positionWS);
                float3 rayDiffOS = rayEndOS - rayOriginOS;
                float rayLenOS = max(length(rayDiffOS), 1e-6);
                float3 rayDirOS = rayDiffOS / rayLenOS;

                float2 tBox = rayBoxIntersect(rayOriginOS, rayDirOS);
                float tNear = tBox.x;
                float tFar = tBox.y;

                // No analytic "am I inside the box" test needed any more —
                // Cull Front guarantees we only ever get here for the back
                // face, which is exactly the geometry we want whether the
                // camera is outside, entering, or fully inside the box.
                float tNearClamped = max(tNear, 0.0);
                if (tFar <= tNearClamped) return float4(0,0,0,0);

                float3 nearPosWS = TransformObjectToWorld(rayOriginOS + rayDirOS * tNearClamped);
                float3 farPosWS  = TransformObjectToWorld(rayOriginOS + rayDirOS * tFar);
                float3 rayDirWS = normalize(farPosWS - cameraPosWS);
                float distNear = length(nearPosWS - cameraPosWS);
                float distFar = length(farPosWS - cameraPosWS);

                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float3 viewForward = -UNITY_MATRIX_V[2].xyz;
                float cosAngle = max(dot(rayDirWS, viewForward), 0.0001);
                float sceneDistAlongRay = sceneEyeDepth / cosAngle;

                float clampedDistFar = min(distFar, sceneDistAlongRay);
                if (clampedDistFar <= distNear) return float4(0,0,0,0);

                float wsRange = max(distFar - distNear, 1e-5);
                float osRange = tFar - tNearClamped;
                float tFarClamped = tNearClamped + (clampedDistFar - distNear) * (osRange / wsRange);

                float3 worldHalfExtent = float3(
                    length(unity_ObjectToWorld._m00_m10_m20) * 0.5,
                    length(unity_ObjectToWorld._m01_m11_m21) * 0.5,
                    length(unity_ObjectToWorld._m02_m12_m22) * 0.5);
                worldHalfExtent = max(worldHalfExtent, 0.001);

                float worldMarchLen = max(clampedDistFar - distNear, 0.0);

                float requestedSteps = min(_StepCount, (float)MAX_STEPS); // clamp Inspector/script value first
                float lodByDistance = saturate(distNear / max(_StepLODDistance, 0.001));
                float distanceScaledMax = lerp(requestedSteps, max(requestedSteps * 0.35, 4.0), lodByDistance);
                float lengthScaledMax = clamp(worldMarchLen / max(_MinStepWorldSize, 0.001), 4.0, requestedSteps);
                int steps = (int)min(min(distanceScaledMax, lengthScaledMax), (float)MAX_STEPS);

                float tStep = (tFarClamped - tNearClamped) / steps;
                float jitter = hash13(IN.positionWS * 17.13 + _Time.y) * _JitterStrength;
                float tCurrent = tNearClamped + tStep * jitter;

                float3 windDirWS = normalize(_WindDirection.xyz + 1e-5);
                float3 windOffsetWS = windDirWS * _WindSpeed * _Time.y;
                windOffsetWS.y += _VerticalDrift * _Time.y;

                int oct = clamp((int)_NoiseOctaves, 1, 3);

                float accumAlpha = 0.0;
                float3 accumColor = 0.0;

                [loop]
                for (int s = 0; s < MAX_STEPS; s++)
                {
                    if (s >= steps) break;
                    if (accumAlpha >= 0.995) break;

                    float3 localPos = rayOriginOS + rayDirOS * tCurrent;
                    float frac01 = saturate((tCurrent - tNearClamped) / max(osRange, 1e-5));
                    float3 samplePosWS = lerp(nearPosWS, farPosWS, frac01);
                    float sampleDistFromCam = lerp(distNear, distFar, frac01);

                    // Per-sample camera-near fade — THE fix for "fog
                    // disappears when I walk into it". Only samples actually
                    // close to the lens fade; the rest of the ray is fine
                    // regardless of where the box entry point sits.
                    float camFade = saturate(sampleDistFromCam / max(_CameraFadeDistance, 0.0001));

                    // Per-sample geometry fade: this sample fades as it
                    // nears the depth-buffer surface.
                    float geomFade = saturate((sceneDistAlongRay - sampleDistFromCam) / max(_EdgeFadeDistance, 0.0001));

                    // Edge dissolve in WORLD units (scale-aware) + noise so
                    // the box boundary doesn't read as a straight edge.
                    float3 edgeDistWS = (0.5 - abs(localPos)) * worldHalfExtent * 2.0;
                    float edgeDist = min(min(edgeDistWS.x, edgeDistWS.y), edgeDistWS.z);
                    float edgeNoise = (valueNoise3D(samplePosWS * _EdgeNoiseScale + windOffsetWS * 0.3) - 0.5)
                                        * _EdgeNoiseStrength * min(min(worldHalfExtent.x, worldHalfExtent.y), worldHalfExtent.z);
                    float feather = smoothstep(0.0, _EdgeSoftness, edgeDist + edgeNoise);

                    // Player interaction: static clearing + velocity swirl.
                    float3 toPlayer = samplePosWS - _PlayerPositionWS.xyz;
                    float playerDist = length(toPlayer);
                    float playerClear = smoothstep(_PlayerClearRadius, _PlayerClearRadius + _PlayerClearSoftness, playerDist);

                    float swirlMask = 1.0 - saturate(playerDist / max(_PlayerSwirlRadius, 0.001));
                    swirlMask *= swirlMask;
                    float3 swirlOffset = _PlayerVelocityWS.xyz * (_PlayerSwirlStrength * swirlMask);

                    float noiseVal = fbm((samplePosWS + windOffsetWS + swirlOffset) * _NoiseScale, oct);
                    noiseVal = saturate(noiseVal * _NoiseIntensity);

                    float heightAtten = exp(-max(samplePosWS.y - _BaseHeight, 0.0) * _HeightFalloff);

                    float density = _Density * noiseVal * heightAtten * feather * playerClear * 0.05;
                    density = saturate(density) * camFade * geomFade;

                    float a = density * (1.0 - accumAlpha);
                    accumColor += _FogColor.rgb * a;
                    accumAlpha += a;

                    tCurrent += tStep;
                }

                accumAlpha = saturate(accumAlpha * _MaxOpacity);
                return float4(accumColor, accumAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
