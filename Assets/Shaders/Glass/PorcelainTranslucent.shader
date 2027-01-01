Shader "Custom/PorcelainTranslucent"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (1,1,1,0.5)
        _Alpha("Alpha / Translucency", Range(0,1)) = 0.5

        _FrostAmount("Frost / Blur Amount", Range(0,1)) = 0.5
        [NoScaleOffset] _SurfaceNoise("Surface Noise (bump/frost detail)", 2D) = "gray" {}
        _NoiseStrength("Frost Distortion Strength", Range(0,0.2)) = 0.05

        _Smoothness("Glaze Smoothness", Range(0,1)) = 0.6
        _FresnelPower("Rim / Fresnel Power", Range(0.5,8)) = 3
        _FresnelStrength("Rim Strength", Range(0,3)) = 1.2

        _GlowThroughStrength("Light-Bleed-Through Strength", Range(0,5)) = 1.5
        _SubsurfaceTint("Subsurface Tint", Color) = (1,0.95,0.85,1)

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "PorcelainForward"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_SurfaceNoise); SAMPLER(sampler_SurfaceNoise);

            float4 _BaseColor;
            float _Alpha;
            float _FrostAmount;
            float _NoiseStrength;
            float _Smoothness;
            float _FresnelPower;
            float _FresnelStrength;
            float _GlowThroughStrength;
            float4 _SubsurfaceTint;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float4 screenPos   : TEXCOORD3;
            };

            // ---- Vertex: standard world-space transform, nothing exotic ----
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                return OUT;
            }

            // Cheap "blur": instead of a real multi-tap blur (expensive), we distort the
            // background sample UV using surface noise, then take a handful of offset
            // samples and average them. This reads as frosted diffusion, not a sharp
            // mirror refraction.
            float3 SampleFrostedBackground(float2 screenUV, float2 distortUV, float blurAmount)
            {
                float2 noise = SAMPLE_TEXTURE2D(_SurfaceNoise, sampler_SurfaceNoise, distortUV).rg - 0.5;
                float2 baseOffset = noise * _NoiseStrength * (0.3 + blurAmount);

                float2 taps[5] = {
                    float2(0, 0),
                    float2(1, 0),
                    float2(-1, 0),
                    float2(0, 1),
                    float2(0, -1)
                };

                float3 sum = 0;
                float spread = 0.01 * blurAmount; // small screen-space spread, cheap 5-tap box blur
                [unroll]
                for (int i = 0; i < 5; i++)
                {
                    float2 uv = screenUV + baseOffset + taps[i] * spread;
                    sum += SAMPLE_TEXTURE2D(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv).rgb;
                }
                return sum / 5.0;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - IN.positionWS);

                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float3 background = SampleFrostedBackground(screenUV, IN.uv, _FrostAmount);

                // --- Base porcelain color + background blend ---
                // Alpha here does double duty: it's both the material's own opacity AND
                // how much of the blurred background shows through underneath it.
                float3 tintedBG = background * _BaseColor.rgb;
                float3 surfaceColor = lerp(tintedBG, _BaseColor.rgb, _Alpha);
                float finalAlpha = saturate(_Alpha + (1.0 - _Alpha) * 0.15); // never fully invisible even at low alpha, like real ceramic

                // --- Fresnel rim (sells the glazed ceramic edge highlight) ---
                float fresnel = pow(1.0 - saturate(dot(N, V)), _FresnelPower) * _FresnelStrength;

                // --- Cheap specular glaze highlight from main light ---
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(N, H));
                float specPower = lerp(4.0, 64.0, _Smoothness);
                float spec = pow(NdotH, specPower) * _Smoothness;

                // --- Light-bleed-through / fake subsurface term ---
                // When a light source is roughly BEHIND the surface relative to the
                // viewer (light direction opposes the view direction through the
                // surface), brighten the result — this is what makes a bulb or emissive
                // mesh placed behind the shade visibly glow through it.
                float backLight = saturate(dot(-L, V)) * saturate(dot(N, -L));
                float3 glowThrough = backLight * _GlowThroughStrength * _SubsurfaceTint.rgb * mainLight.color;

                float3 finalColor = surfaceColor
                                   + fresnel * _BaseColor.rgb
                                   + spec * mainLight.color
                                   + glowThrough;

                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
