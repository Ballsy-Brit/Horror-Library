#ifndef FROSTED_GLASS_SAMPLE_INCLUDED
#define FROSTED_GLASS_SAMPLE_INCLUDED

// These textures are NOT material properties - FrostedGlassBlurFeature sets them as GLOBAL
// shader textures once per frame (cmd.SetGlobalTexture), so every glass material reads the
// same shared blur chain for free. That's why they're declared directly here instead of being
// exposed Shader Graph properties.
TEXTURE2D(_FrostedBlurLevel0); SAMPLER(sampler_FrostedBlurLevel0);
TEXTURE2D(_FrostedBlurLevel1); SAMPLER(sampler_FrostedBlurLevel1);
TEXTURE2D(_FrostedBlurLevel2); SAMPLER(sampler_FrostedBlurLevel2);
TEXTURE2D(_FrostedBlurLevel3); SAMPLER(sampler_FrostedBlurLevel3);

// NOTE: if you change "Blur Levels" on the Renderer Feature away from 4, add/remove the
// matching TEXTURE2D lines above, extend the if/else chain below, and update the "3.0" scale
// constant (which should always equal blurLevels - 1) so FrostAmount still maps 0..1 across
// the full chain correctly.
void SampleFrostedBlur_float(float2 UV, float FrostAmount, out float3 Out)
{
    // FrostAmount is your one, continuous, per-material control: 0 = sharpest level (level 0,
    // good for windows), 1 = blurriest level (the last level, good for lamp shades). We lerp
    // between the two nearest precomputed levels so it feels like a smooth dial rather than
    // snapping between fixed steps.
    float scaled = saturate(FrostAmount) * 3.0; // 3.0 = (blurLevels - 1)
    int lowerLevel = (int)floor(scaled);
    float t = frac(scaled);

    float3 colA;
    float3 colB;

    // Unrolled rather than indexed, since Shader Graph custom functions can't dynamically
    // index a collection of separate Texture2D objects - with only 4 levels this is cheap
    // and reads clearly.
    if (lowerLevel <= 0)
    {
        colA = SAMPLE_TEXTURE2D(_FrostedBlurLevel0, sampler_FrostedBlurLevel0, UV).rgb;
        colB = SAMPLE_TEXTURE2D(_FrostedBlurLevel1, sampler_FrostedBlurLevel1, UV).rgb;
    }
    else if (lowerLevel == 1)
    {
        colA = SAMPLE_TEXTURE2D(_FrostedBlurLevel1, sampler_FrostedBlurLevel1, UV).rgb;
        colB = SAMPLE_TEXTURE2D(_FrostedBlurLevel2, sampler_FrostedBlurLevel2, UV).rgb;
    }
    else
    {
        colA = SAMPLE_TEXTURE2D(_FrostedBlurLevel2, sampler_FrostedBlurLevel2, UV).rgb;
        colB = SAMPLE_TEXTURE2D(_FrostedBlurLevel3, sampler_FrostedBlurLevel3, UV).rgb;
    }

    Out = lerp(colA, colB, t);
}

// --------------------------------------------------------------------------------------------
// Internal light glow ("lamp behind frosted glass")
//
// Plain PBR only lights the FRONT face of the glass shell, so a point light sitting inside it
// never reads as "diffusing through" - it just looks like a normal specular highlight. This is
// a cheap, non-physical approximation of that diffusion: a wrap-lighting term (lets light "wrap
// around" onto the unlit side of the normal, which is what sells transmission) blended with a
// backlight/transmission term (brightest when the viewer is looking roughly toward the light
// through the surface), attenuated by distance from the light and by Thickness so deep/frosty
// areas glow less than thin ones.
//
// DELIBERATELY NOT using GetAdditionalLight/LIGHT_LOOP here: that path depends on which
// additional-lights subsystem your URP build is using (classic per-object array vs. Forward+/
// clustered), and that's what was breaking compilation. Instead, LightPositionWS/LightColor/
// LightIntensity/LightRange are just plain material inputs - you feed them from a point light in
// your scene via a small sync script (see FrostedGlassLightSync.cs). This has zero dependency on
// URP's internal lighting subsystem, so it can't break across versions/render paths.
float3 ComputeGlowContribution(float3 PositionWS, float3 N, float3 V, float3 lightPos, float3 lightColor,
    float lightIntensity, float lightRange, float wrap, float power)
{
    float3 toLight = lightPos - PositionWS;
    float dist = length(toLight);
    float3 L = toLight / max(dist, 1e-4);

    // Smooth windowed inverse-square falloff: fades to exactly 0 at lightRange instead of an
    // inverse-square tail that never quite reaches zero (which would glow forever at any range).
    float distSqr = dist * dist;
    float rangeSqr = max(lightRange * lightRange, 1e-4);
    float window = saturate(1.0 - (distSqr * distSqr) / (rangeSqr * rangeSqr));
    float atten = (window * window) / (distSqr + 1.0);

    float wrapNdotL = saturate((dot(N, L) + wrap) / (1.0 + wrap));
    float transmission = pow(saturate(dot(-V, L)), power);

    return lightColor * lightIntensity * saturate(wrapNdotL * 0.5 + transmission) * atten;
}

void ComputeFrostedGlow_float(float3 PositionWS, float3 NormalWS, float3 ViewDirWS, float Thickness,
    float3 LightPositionWS, float3 LightColor, float LightIntensity, float LightRange,
    float Wrap, float Power, float Intensity, out float3 Glow)
{
    float thicknessFalloff = exp(-Thickness * 2.0);
    Glow = ComputeGlowContribution(PositionWS, NormalWS, ViewDirWS, LightPositionWS, LightColor,
        LightIntensity, LightRange, Wrap, Power) * thicknessFalloff * Intensity;
}

#endif
