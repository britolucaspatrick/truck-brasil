package com.insight.truckbrasil.render

import kotlin.math.cos
import kotlin.math.max
import kotlin.math.sin
import kotlin.math.sqrt

data class SplineSample(
    val x: Float,
    val y: Float,
    val z: Float,
    val tx: Float,
    val ty: Float,
    val tz: Float,
    val lx: Float,
    val lz: Float,
    val ux: Float,
    val uy: Float,
    val uz: Float
)

/**
 * Deterministic parametric centerline for the BR-116 Serra highway.
 *
 * Matches `app/src/main/cpp/physics/HighwaySpline.h` identically so the Filament PBR
 * road/terrain/guardrail/sign meshes align precisely with the Jolt Physics MeshShape collider.
 */
object HighwaySpline {

    const val START_S = -60.0f
    const val END_S = 1800.0f

    private fun smoothstep(edge0: Float, edge1: Float, x: Float): Float {
        val t = ((x - edge0) / (edge1 - edge0)).coerceIn(0f, 1f)
        return t * t * (3f - 2f * t)
    }

    fun positionAt(s: Float): Triple<Float, Float, Float> {
        val blend = smoothstep(40.0f, 140.0f, s)
        val ds = max(0.0f, s - 40.0f)

        val x = blend * (
            sin(ds * 0.0085f) * 34.0f +
                sin(ds * 0.0036f + 0.7f) * 26.0f
            )

        val y = blend * (
            (1.0f - cos(ds * 0.0060f)) * 10.5f +
                sin(ds * 0.0115f) * 2.2f
            )

        return Triple(x, y, s)
    }

    fun sample(s: Float): SplineSample {
        val (x, y, z) = positionAt(s)
        val eps = 0.5f
        val (x0, y0, z0) = positionAt(s - eps)
        val (x1, y1, z1) = positionAt(s + eps)

        var tx = x1 - x0
        var ty = y1 - y0
        var tz = z1 - z0
        val tLen = max(1e-5f, sqrt(tx * tx + ty * ty + tz * tz))
        tx /= tLen
        ty /= tLen
        tz /= tLen

        var lx = tz
        var lz = -tx
        val lLen = max(1e-5f, sqrt(lx * lx + lz * lz))
        lx /= lLen
        lz /= lLen

        var ux = ty * lz
        var uy = tz * lx - tx * lz
        var uz = -ty * lx
        val uLen = max(1e-5f, sqrt(ux * ux + uy * uy + uz * uz))
        ux /= uLen
        uy /= uLen
        uz /= uLen

        return SplineSample(x, y, z, tx, ty, tz, lx, lz, ux, uy, uz)
    }

    /** Approximate signed horizontal curvature (rad/m) used to place Serra curve chevron signs. */
    fun horizontalCurvature(s: Float): Float {
        val a = sample(s - 4.0f)
        val b = sample(s + 4.0f)
        // Positive when curving left (+X), negative when curving right (-X).
        return (b.tx - a.tx) * a.tz - (b.tz - a.tz) * a.tx
    }
}
