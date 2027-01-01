// ==========================================================================
// HeightFogVolume.shader
// Cheap analytic height/depth fog. NO raymarch loop — one exp() evaluation
// per pixel, period. This is the "ambient haze" layer; the actual visible
// moving fog look comes from FogParticles (a Shuriken Particle System) —
// see README. Apply this to the same box you used before if you want a
// constant base haze; it's cheap enough to not worry about at all.
// ==========================================================================
Shader "Horror/HeightFogVolume"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.55, 0.58, 0.6, 1)
        _Density ("Density", Range(0, 2)) = 0.35
        _HeightFalloff ("Height Falloff", Range(0, 5)) = 1.0
        _BaseHeight ("Base Height (world Y)", Float) = 0
        _NoiseScale ("Subtle Noise Scale", Range(0.01, 2)) = 0.15
        _NoiseStrength ("Subtle Noise Strength", Range(0, 1)) = 0.25
        _ScrollSpeed ("Noise Scroll Speed", Range(0, 2)) = 0.05
        _MaxOpacity ("Max Opacity", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Front // back-face only, robust whether camera is inside or outside — see fog volume notes

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _Density;
                float _HeightFalloff;
                float _BaseHeight;
                float _NoiseScale;
                float _NoiseStrength;
                float _ScrollSpeed;
                float _MaxOpacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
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

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 camPos = _WorldSpaceCameraPos;
                float3 toFrag = IN.positionWS - camPos;
                float dist = length(toFrag);
                float3 rayDir = toFrag / max(dist, 1e-5);

                // --- Analytic ray/box intersection (local space) -----------------
                // This is the actual fix for the "visible cube" problem. Instead of
                // fogging everything from the camera to whatever's behind the box
                // (which makes the box's screen silhouette a hard on/off boundary),
                // we find exactly where the ray enters and exits the box mesh and
                // only integrate fog over that inside segment. A box's entry/exit
                // segment length shrinks continuously to zero as the ray approaches
                // the true silhouette edge — so the fog fades itself out smoothly
                // right at the mesh boundary, with no separate edge-fade hack needed.
                float3 originOS = mul(unity_WorldToObject, float4(camPos, 1.0)).xyz;
                float3 dirOS = mul((float3x3)unity_WorldToObject, rayDir);
                float3 invDirOS = 1.0 / (dirOS + 1e-8);

                float3 t1 = (float3(-0.5, -0.5, -0.5) - originOS) * invDirOS;
                float3 t2 = (float3( 0.5,  0.5,  0.5) - originOS) * invDirOS;
                float3 tMin3 = min(t1, t2);
                float3 tMax3 = max(t1, t2);
                float tNear = max(max(tMin3.x, tMin3.y), tMin3.z);
                float tFar  = min(min(tMax3.x, tMax3.y), tMax3.z);

                // Ray misses the box (shouldn't normally happen since we're only
                // shading the box's own back faces, but guards grazing/edge cases).
                if (tFar <= tNear || tFar <= 0.0) return float4(0, 0, 0, 0);

                tNear = max(tNear, 0.0); // camera may be inside the box

                // Clamp the exit point to whatever's behind the fog (walls/floor) —
                // still just one depth-texture sample, no loop follows it.
                float2 uv = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(uv);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float3 viewFwd = -UNITY_MATRIX_V[2].xyz;
                float cosA = max(dot(rayDir, viewFwd), 0.0001);
                float sceneDist = sceneEyeDepth / cosA;
                tFar = min(tFar, sceneDist);

                float thickness = tFar - tNear;
                if (thickness <= 0.0001) return float4(0, 0, 0, 0);

                // Closed-form exponential height fog integral along the in-box
                // segment (Sébastien Hillaire's analytic approximation) — O(1),
                // no stepping required to get a physically plausible falloff.
                float3 startPos = camPos + rayDir * tNear;
                float3 endPos   = camPos + rayDir * tFar;
                float heightAtStart = startPos.y - _BaseHeight;
                float heightAtEnd   = endPos.y - _BaseHeight;
                float k = _HeightFalloff;
                float avgFactor;
                if (abs(heightAtEnd - heightAtStart) < 0.001)
                {
                    avgFactor = exp(-k * max(heightAtStart, 0.0));
                }
                else
                {
                    float a = exp(-k * max(heightAtStart, 0.0));
                    float b = exp(-k * max(heightAtEnd, 0.0));
                    avgFactor = (a - b) / (k * (heightAtEnd - heightAtStart) + 1e-5);
                    avgFactor = abs(avgFactor);
                }

                float fogAmount = 1.0 - exp(-_Density * thickness * avgFactor);

                // One cheap noise sample (not a loop, not fbm) just to break
                // up flat uniformity a little.
                float3 noiseSampleP = endPos * _NoiseScale + float3(0, 0, _Time.y * _ScrollSpeed);
                float n = hash13(floor(noiseSampleP));
                fogAmount *= lerp(1.0, 0.7 + 0.6 * n, _NoiseStrength);

                fogAmount = saturate(fogAmount) * _MaxOpacity;
                return float4(_FogColor.rgb, fogAmount);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
