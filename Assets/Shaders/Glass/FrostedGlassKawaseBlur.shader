Shader "Hidden/FrostedGlass/KawaseBlur"
{
    // Minimal Kawase blur: 4 diagonal taps per pass, offset scaled by _KawaseOffset.
    // Cheap (4 samples) but looks smooth over several passes/levels because each level
    // both downsamples AND blurs in the same blit - unlike a single big-radius single-pass
    // blur, this avoids banding/ringing without needing dozens of samples.
    //
    // Requires URP 14+ / Unity 2022.2+ (uses the _BlitTexture pattern that
    // Blitter.BlitCameraTexture expects). This version does NOT include Blit.hlsl -
    // it only includes Common.hlsl (present in essentially every URP/Core RP version)
    // and builds the fullscreen-triangle vertex stage itself, since some URP package
    // installs don't ship Blit.hlsl at the expected path. If you're on an older URP,
    // ask me to convert this to the legacy Blit.shader (_MainTex) pattern instead.

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "KawaseBlur"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Texture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/TextureXR.hlsl"

            // --- Manual fullscreen-triangle vertex stage ---
            // This replaces what Blit.hlsl would normally provide (Attributes,
            // Varyings, Vert, _BlitTexture declaration). GetFullScreenTriangleVertexPosition
            // and GetFullScreenTriangleTexCoord live in Common.hlsl, so this has no
            // dependency on Blit.hlsl at all.

            TEXTURE2D_X(_BlitTexture);
            SAMPLER(sampler_LinearClamp);
            float4 _BlitTexture_TexelSize;
            float4 _BlitScaleBias;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 texcoord   : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                float2 uv = GetFullScreenTriangleTexCoord(input.vertexID);
                output.texcoord = uv * _BlitScaleBias.xy + _BlitScaleBias.zw;
                return output;
            }

            float _KawaseOffset;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 texel = _BlitTexture_TexelSize.xy * _KawaseOffset;

                half4 sum = 0;
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2( texel.x,  texel.y));
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-texel.x,  texel.y));
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2( texel.x, -texel.y));
                sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-texel.x, -texel.y));

                return sum * 0.25;
            }
            ENDHLSL
        }
    }
}
