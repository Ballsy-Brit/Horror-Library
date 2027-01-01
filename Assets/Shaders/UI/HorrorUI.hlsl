// =====================================================================================================
//  HorrorUI.hlsl  -  one "uber" effect for a mid-2000s survival-horror UI (BioShock-ish grime, CRT, blood)
//  Used inside a UI Shader Graph (Unity 6.3+, URP) through ONE Custom Function node (File mode).
//
//  All the tweakable values are read DIRECTLY from the material properties (Blackboard properties whose
//  Reference names are the _Names below), so the node itself only needs 4 inputs and 2 outputs.
// =====================================================================================================
#ifndef HORROR_UI_INCLUDED
#define HORROR_UI_INCLUDED

// ---- material properties (declared by the Blackboard; do NOT declare them again here) ----
// float  _Intensity, _TintStrength, _Saturation, _Contrast, _Brightness, _Posterize
// float  _GrimeStrength, _GrimeScale
// float  _ScanStrength, _ScanSpacing, _ScanScroll
// float  _RollStrength, _RollSpeed
// float  _GrainStrength, _GrainSize
// float  _FlickerStrength, _FlickerSpeed, _StutterChance
// float  _VignetteStrength, _VignetteRadius, _VignetteSoftness
// float  _PulseStrength, _PulseSpeed
// float  _AlphaMul
// float4 _Tint, _VignetteColor

float HUI_Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float HUI_Noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = HUI_Hash(i);
    float b = HUI_Hash(i + float2(1, 0));
    float c = HUI_Hash(i + float2(0, 1));
    float d = HUI_Hash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float HUI_Fbm(float2 p)
{
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 4; i++)
    {
        v += a * HUI_Noise(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    return v;
}

// Inputs : Color (rgb coming out of the Render Type Branch), Alpha, ScreenUV (Screen Position node, 0-1), Time (Time node > Time)
void HorrorUI_float(float3 Color, float Alpha, float2 ScreenUV, float Time,
                    out float3 OutColor, out float OutAlpha)
{
    float3 c   = Color;
    float2 pix = ScreenUV * _ScreenParams.xy;
    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);

    // 1) Posterize: fewer colour steps = cheap old-engine banding (0 or 1 = off)
    if (_Posterize > 1.5)
        c = floor(c * _Posterize + 0.5) / _Posterize;

    // 2) Colour grade: desaturate, contrast, brightness, multiply tint (sickly green / sepia / blood)
    float luma = dot(c, float3(0.299, 0.587, 0.114));
    c = lerp(luma.xxx, c, _Saturation);
    c = (c - 0.5) * _Contrast + 0.5;
    c *= _Brightness;
    c = lerp(c, c * _Tint.rgb, _TintStrength);

    // 3) Grime / dirt: large blotchy noise that darkens
    float g = smoothstep(0.35, 0.85, HUI_Fbm(pix / max(_GrimeScale, 1.0)));
    c *= 1.0 - _GrimeStrength * g;

    // 4) Scanlines (CRT)
    float s = 0.5 + 0.5 * sin((pix.y / max(_ScanSpacing, 1.0) + Time * _ScanScroll) * 6.2831853);
    c *= 1.0 - _ScanStrength * s;

    // 5) Rolling bar: a bright band travelling down the screen
    float y = frac(ScreenUV.y + Time * _RollSpeed);
    c *= 1.0 + _RollStrength * exp(-y * 12.0);

    // 6) Film grain (animated ~18 fps, so it crawls instead of shimmering)
    float2 gp = floor(pix / max(_GrainSize, 1.0));
    float  gt = floor(Time * 18.0);
    c += (HUI_Hash(gp + gt * 7.13) - 0.5) * _GrainStrength;

    // 7) Failing-light flicker + random short blackouts
    float fl = HUI_Noise(float2(Time * _FlickerSpeed, 3.7));
    float st = step(1.0 - _StutterChance, HUI_Hash(float2(floor(Time * 15.0), 1.3)));
    c *= saturate(1.0 - _FlickerStrength * (fl + st * 0.8));

    // 8) Heartbeat (double thump) that pushes the vignette in and out
    float ph   = frac(Time * _PulseSpeed);
    float beat = exp(-ph * 9.0) + 0.6 * exp(-max(ph - 0.22, 0.0) * 12.0) * step(0.22, ph);

    // 9) Screen vignette in a chosen colour (black = classic, dark red = blood)
    float d = length((ScreenUV - 0.5) * float2(aspect, 1.0));
    float v = smoothstep(_VignetteRadius, _VignetteRadius + max(_VignetteSoftness, 0.001), d);
    v = saturate(v * _VignetteStrength * (1.0 + beat * _PulseStrength));
    c = lerp(c, _VignetteColor.rgb, v);

    // Master blend + alpha
    OutColor = max(lerp(Color, c, _Intensity), 0.0);
    OutAlpha = saturate(Alpha * _AlphaMul);
}

#endif
