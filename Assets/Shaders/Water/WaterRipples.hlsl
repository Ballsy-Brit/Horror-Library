#ifndef WATER_RIPPLES_INCLUDED
#define WATER_RIPPLES_INCLUDED

// ── Global arrays uploaded by RippleManager.cs ────────────────────────────
// PackA: (originX, originY, originZ, birthTime)
// PackB: (maxRadius, expandSpeed, strength, ringWidth)
float4 _RipplePackA[16];
float4 _RipplePackB[16];
int _RippleCount;
float4 _RippleFoamColor;

// ── Distortion controls uploaded by RippleManager.cs ──────────────────────
// 0 = perfectly circular ripples. 1 = strongly irregular ("flower-like").
float _RippleDistortionAmount;
// Number of lobes/bumps around the ring's circumference. Lower = gentler,
// blob-like asymmetry. Higher = more petals, more flower-like.
float _RippleDistortionFrequency;

// ──────────────────────────────────────────────────────────────────────────
// Cheap angular noise used to distort each ripple's ring so it isn't a
// perfect circle. Three layers at related frequencies avoid a single clean
// sine lobe pattern while still being controllable by amount/frequency.
// The seed comes from each ripple's birthTime, so every ripple gets a
// unique wobble without needing extra per-ripple data from the CPU.
// ──────────────────────────────────────────────────────────────────────────
float RippleAngularDistortion(float angle, float seed, float currentTime, float amount, float frequency)
{
    if (amount <= 0.0001)
        return 0.0;

    // Slow phase drift over time so the wobble seems to roll outward
    // instead of staying locked to world space.
    float drift = currentTime * 1.0;

    // Three octaves around the base frequency, weighted so the base
    // frequency dominates the silhouette and the higher ones just add
    // subtle irregularity rather than competing lobes.
    float n =
          sin(angle * frequency + seed * 20.0 + drift) * 1.00
        + sin(angle * frequency * 1.8 + seed * 33.0 + drift * 1.3) * 0.45
        + sin(angle * frequency * 2.6 + seed * 11.0 + drift * 0.7) * 0.20;

    // Normalize so the combined amplitude is roughly bounded to ±1
    // regardless of frequency, then scale by amount. The extra 0.25 cap
    // keeps even amount=1 from folding the ring back on itself.
    n /= 1.65;
    return n * amount * 0.25;
}

// ──────────────────────────────────────────────────────────────────────────
// SampleRipples
//
// worldPos      : fragment world-space position (use positionWS from Varyings)
// currentTime   : _TimeParameters.x (Unity's built-in time)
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

    [loop]
    for (int i = 0; i < _RippleCount; i++)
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
        float lifetime = maxRadius / expandSpeed; // seconds until ring reaches maxRadius
        float normalizedAge = saturate(age / lifetime); // 0=born, 1=dead

        float currentRadius = age * expandSpeed;

        // Skip if ring hasn't started or has fully expanded
        if (currentRadius <= 0.0 || normalizedAge >= 1.0)
            continue;

        // ── Distance from Fragment to Ripple Origin (XZ plane) ──────────
        float2 toFrag = float2(worldPos.x - origin.x, worldPos.z - origin.z);
        float dist = length(toFrag);
        float angle = atan2(toFrag.y, toFrag.x);

        // ── Per-ripple distortion seed & distorted radius ────────────────
        float rippleSeed = frac(birthTime * 0.6180339887); // golden-ratio frac for decorrelation
        float distortion = RippleAngularDistortion(
            angle, rippleSeed, currentTime,
            _RippleDistortionAmount, _RippleDistortionFrequency);
        float distortedRadius = currentRadius * (1.0 + distortion);

        // ── Ring Mask ────────────────────────────────────────────────────
        // Create a smooth narrow band around the current (distorted) ring radius.
        // Outer edge = distortedRadius, inner edge = distortedRadius - ringWidth
        float innerEdge = distortedRadius - ringWidth;
        float outerEdge = distortedRadius;

        // smoothstep ramps: rise on inner edge, fall on outer edge
        float ringMask = smoothstep(innerEdge - 0.05, innerEdge, dist)
                       * (1.0 - smoothstep(outerEdge - 0.05, outerEdge, dist));

        // ── Age Falloff ──────────────────────────────────────────────────
        // Ripple fades as it expands. Quadratic falloff looks natural.
        float ageFade = pow(1.0 - normalizedAge, 2.0);

        // ── Normal Perturbation ──────────────────────────────────────────
        // The normal points OUTWARD from the ripple center in XZ.
        // We compute the gradient direction and scale it by the ring mask.
        float2 dir = (dist > 0.001) ? (toFrag / dist) : float2(1, 0);

        // Oscillation: the ring has a sine wave inside it (leading crest + trailing trough)
        // dist relative to ring center: 0=center, 1=outer, -1=inner
        float ringCenter = distortedRadius - ringWidth * 0.5;
        float ringPhase = (dist - ringCenter) / (ringWidth * 0.5); // -1..1 within band

        // sin gives us a crest at phase=0 (ring center) → outward normals tilt toward crest
        float sinWave = sin(ringPhase * 3.14159);

        float2 perturbation = dir * sinWave * ringMask * ageFade * strength * 3.0;
        rippleNormal += perturbation;

        // ── Foam at Ring Leading Edge ────────────────────────────────────
        // Foam appears at the outermost 25% of the (distorted) ring width
        float foamEdge = distortedRadius - ringWidth * 0.25;
        float foamBand = smoothstep(foamEdge, distortedRadius, dist)
                        * (1.0 - smoothstep(distortedRadius, distortedRadius + 0.1, dist));

        foamMask = max(foamMask, foamBand * ageFade * strength);
    }

    // Clamp accumulated normal to prevent extreme distortion with many overlapping ripples
    rippleNormal = clamp(rippleNormal, -1.5, 1.5);
    foamMask = saturate(foamMask);
}

#endif