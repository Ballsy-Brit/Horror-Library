#ifndef WATER_SURFACE_TENSION_INCLUDED
#define WATER_SURFACE_TENSION_INCLUDED

// ── Global data uploaded by WallProximityManager.cs ───────────────────────
// Each segment: xy = start point (XZ), zw = end point (XZ)
float4 _WallSegments[32];
int    _WallSegmentCount;
float  _SurfaceTensionWidth;
float  _SurfaceTensionStrength;

// ──────────────────────────────────────────────────────────────────────────
// Closest point on a 2D line segment to a 2D point, and the distance to it.
// ──────────────────────────────────────────────────────────────────────────
float2 ClosestPointOnSegment(float2 p, float2 a, float2 b)
{
    float2 ab = b - a;
    float t = dot(p - a, ab) / max(dot(ab, ab), 0.0001);
    t = saturate(t);
    return a + ab * t;
}

// ──────────────────────────────────────────────────────────────────────────
// SampleSurfaceTension
//
// worldPos : fragment world-space position
//
// OUT tensionNormal : tangent-space-ish XZ normal tilt, pulling the surface
//                     normal to lean toward the wall as the fragment nears it
// OUT tensionHeight : 0..1 curl intensity, usable for a slight vertex/height
//                     pull if you want actual mesh displacement later
// ──────────────────────────────────────────────────────────────────────────
void SampleSurfaceTension_float(
    float3 worldPos,
    out float2 tensionNormal,
    out float  tensionHeight)
{
    tensionNormal = float2(0.0, 0.0);
    tensionHeight = 0.0;

    if (_SurfaceTensionStrength <= 0.0001 || _SurfaceTensionWidth <= 0.0001)
        return;

    float2 p = worldPos.xz;
    float closestDist = 1e10;
    float2 closestDir = float2(0, 0);

    [loop]
    for (int i = 0; i < _WallSegmentCount; i++)
    {
        float4 seg = _WallSegments[i];

        // Skip empty/unused slots
        if (all(seg == 0.0))
            continue;

        float2 a = seg.xy;
        float2 b = seg.zw;

        float2 closest = ClosestPointOnSegment(p, a, b);
        float2 toWall = closest - p;
        float dist = length(toWall);

        if (dist < closestDist)
        {
            closestDist = dist;
            // Direction the surface should tilt: TOWARD the wall
            closestDir = (dist > 0.0001) ? (toWall / dist) : float2(0, 0);
        }
    }

    if (closestDist > _SurfaceTensionWidth)
        return; // too far from any wall — no effect

    // 0 at the edge of the tension band, 1 right at the wall
    float t = 1.0 - saturate(closestDist / _SurfaceTensionWidth);

    // Smooth falloff curve — sharper curl right near the wall,
    // gentle further out, similar to real meniscus behavior.
    float curl = t * t;

    tensionNormal = closestDir * curl * _SurfaceTensionStrength;
    tensionHeight = curl;
}

#endif