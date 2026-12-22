#pragma once

#include <algorithm>
#include <cmath>

namespace trucksim::physics {

struct SplineSample {
    float x = 0.0f;
    float y = 0.0f;
    float z = 0.0f;
    float tx = 0.0f;
    float ty = 0.0f;
    float tz = 1.0f;
    float lx = 1.0f; // Horizontal left (+X when moving +Z in right-handed +Y up coords)
    float lz = 0.0f;
    float ux = 0.0f;
    float uy = 1.0f;
    float uz = 0.0f;
};

/**
 * Deterministic parametric centerline for the BR-116 Serra highway.
 *
 * Must remain mathematically identical to `HighwaySpline.kt` so the Jolt MeshShape
 * collider and Filament PBR road/terrain/guardrail/sign meshes align to the millimeter.
 */
namespace HighwaySpline {

constexpr float kStartS = -60.0f;
constexpr float kEndS = 1800.0f;

inline float smoothstep(float edge0, float edge1, float x) {
    const float t = std::clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
    return t * t * (3.0f - 2.0f * t);
}

inline void positionAt(float s, float& outX, float& outY, float& outZ) {
    // Keep launch zone (s <= 40m) strictly flat & straight so tractor + semi-trailer spawn cleanly.
    const float blend = smoothstep(40.0f, 140.0f, s);
    const float ds = std::max(0.0f, s - 40.0f);

    // Sweeping Serra S-curves with gentle radii (>= ~100m).
    const float x = blend * (
        std::sin(ds * 0.0085f) * 34.0f +
        std::sin(ds * 0.0036f + 0.7f) * 26.0f
    );

    // Realistic Serra climb and descent up to ~+22m elevation.
    const float y = blend * (
        (1.0f - std::cos(ds * 0.0060f)) * 10.5f +
        std::sin(ds * 0.0115f) * 2.2f
    );

    outX = x;
    outY = y;
    outZ = s;
}

inline SplineSample sample(float s) {
    SplineSample out;
    positionAt(s, out.x, out.y, out.z);

    constexpr float eps = 0.5f;
    float x0, y0, z0, x1, y1, z1;
    positionAt(s - eps, x0, y0, z0);
    positionAt(s + eps, x1, y1, z1);

    float tx = x1 - x0;
    float ty = y1 - y0;
    float tz = z1 - z0;
    const float tLen = std::max(1e-5f, std::sqrt(tx * tx + ty * ty + tz * tz));
    tx /= tLen;
    ty /= tLen;
    tz /= tLen;

    // Horizontal left = normalize(worldUp(0,1,0) x tangent) = (tz, 0, -tx)
    float lx = tz;
    float lz = -tx;
    const float lLen = std::max(1e-5f, std::sqrt(lx * lx + lz * lz));
    lx /= lLen;
    lz /= lLen;

    // Up = tangent x left
    float ux = ty * lz;
    float uy = tz * lx - tx * lz;
    float uz = -ty * lx;
    const float uLen = std::max(1e-5f, std::sqrt(ux * ux + uy * uy + uz * uz));
    ux /= uLen;
    uy /= uLen;
    uz /= uLen;

    out.tx = tx; out.ty = ty; out.tz = tz;
    out.lx = lx; out.lz = lz;
    out.ux = ux; out.uy = uy; out.uz = uz;
    return out;
}

} // namespace HighwaySpline

} // namespace trucksim::physics
