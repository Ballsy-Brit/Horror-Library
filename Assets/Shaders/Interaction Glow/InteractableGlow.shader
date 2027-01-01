// Additive "rim glow" overlay. It is NOT meant to be put on your object's materials.
// InteractableGlow.cs draws it as an extra pass on top of the object's own mesh,
// so keys / doors / paper keep their original materials untouched.
//
// Works in the Built-in pipeline and in URP (unlit pass, no LightMode tag). Not for HDRP.
Shader "Practice3D/Interactable Glow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.4, 0.8, 1, 1)
        _Intensity ("Intensity", Range(0, 10)) = 1
        _RimPower ("Rim Power (higher = thinner edge)", Range(0.1, 10)) = 3
        _Fill ("Flat Fill (glow on faces, not only edges)", Range(0, 1)) = 0.15
        _Inflate ("Inflate (world units, grows the silhouette)", Range(0, 0.05)) = 0.003
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GLOW"
            Blend One One          // additive
            ZWrite Off
            ZTest LEqual           // walls still hide the glow
            Cull Back
            Offset -1, -1          // avoids z-fighting with the surface underneath

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _GlowColor;
            float _Intensity;
            float _RimPower;
            float _Fill;
            float _Inflate;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos  : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wnrm : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wnrm = normalize(UnityObjectToWorldNormal(v.normal));
                wpos += wnrm * _Inflate;
                o.wpos = wpos;
                o.wnrm = wnrm;
                o.pos = mul(UNITY_MATRIX_VP, float4(wpos, 1.0));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.wnrm);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.wpos);
                float rim = pow(1.0 - saturate(dot(n, viewDir)), _RimPower);
                float g = saturate(rim + _Fill);
                return fixed4(_GlowColor.rgb * (_Intensity * g), 1.0);
            }
            ENDCG
        }
    }
}
