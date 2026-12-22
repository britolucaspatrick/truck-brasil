package com.insight.truckbrasil.render

import com.google.android.filament.Box
import com.google.android.filament.Engine
import com.google.android.filament.IndexBuffer
import com.google.android.filament.MathUtils
import com.google.android.filament.VertexBuffer
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.sin

/**
 * Builds curved & elevated 3D highway meshes along [HighwaySpline], banked Serra mountainsides,
 * curved guardrails, automatic yellow/black curve chevrons, and batched crossed-card tropical trees.
 */
object HighwayMeshBuilder {

    private class Builder {
        val positions = ArrayList<Float>()
        val tangents = ArrayList<Float>()
        val uvs = ArrayList<Float>()
        val indices = ArrayList<Int>()
        val quat = FloatArray(4)

        var minX = Float.POSITIVE_INFINITY
        var minY = Float.POSITIVE_INFINITY
        var minZ = Float.POSITIVE_INFINITY
        var maxX = Float.NEGATIVE_INFINITY
        var maxY = Float.NEGATIVE_INFINITY
        var maxZ = Float.NEGATIVE_INFINITY

        fun pushVertex(
            x: Float, y: Float, z: Float,
            nx: Float, ny: Float, nz: Float,
            tx: Float, ty: Float, tz: Float,
            bx: Float, by: Float, bz: Float,
            u: Float, v: Float
        ) {
            positions.add(x); positions.add(y); positions.add(z)
            if (x < minX) minX = x; if (y < minY) minY = y; if (z < minZ) minZ = z
            if (x > maxX) maxX = x; if (y > maxY) maxY = y; if (z > maxZ) maxZ = z
            MathUtils.packTangentFrame(tx, ty, tz, bx, by, bz, nx, ny, nz, quat)
            tangents.add(quat[0]); tangents.add(quat[1]); tangents.add(quat[2]); tangents.add(quat[3])
            uvs.add(u); uvs.add(v)
        }

        fun addQuad(
            ax: Float, ay: Float, az: Float, au: Float, av: Float,
            bx: Float, by: Float, bz: Float, bu: Float, bv: Float,
            cx: Float, cy: Float, cz: Float, cu: Float, cv: Float,
            dx: Float, dy: Float, dz: Float, du: Float, dv: Float,
            nx: Float, ny: Float, nz: Float,
            tx: Float, ty: Float, tz: Float,
            btx: Float, bty: Float, btz: Float
        ) {
            val base = positions.size / 3
            pushVertex(ax, ay, az, nx, ny, nz, tx, ty, tz, btx, bty, btz, au, av)
            pushVertex(bx, by, bz, nx, ny, nz, tx, ty, tz, btx, bty, btz, bu, bv)
            pushVertex(cx, cy, cz, nx, ny, nz, tx, ty, tz, btx, bty, btz, cu, cv)
            pushVertex(dx, dy, dz, nx, ny, nz, tx, ty, tz, btx, bty, btz, du, dv)
            indices.add(base); indices.add(base + 1); indices.add(base + 2)
            indices.add(base); indices.add(base + 2); indices.add(base + 3)
        }

        fun build(engine: Engine): MeshBuffers {
            val vc = positions.size / 3
            val ic = indices.size
            val useUint = vc > 65000

            val posBuf = ByteBuffer.allocateDirect(positions.size * 4).order(ByteOrder.nativeOrder())
            positions.forEach { posBuf.putFloat(it) }
            posBuf.flip()

            val tanBuf = ByteBuffer.allocateDirect(tangents.size * 4).order(ByteOrder.nativeOrder())
            tangents.forEach { tanBuf.putFloat(it) }
            tanBuf.flip()

            val uvBuf = ByteBuffer.allocateDirect(uvs.size * 4).order(ByteOrder.nativeOrder())
            uvs.forEach { uvBuf.putFloat(it) }
            uvBuf.flip()

            val colBuf = ByteBuffer.allocateDirect(vc * 4).order(ByteOrder.nativeOrder())
            for (i in 0 until vc * 4) colBuf.put(0xFF.toByte())
            colBuf.flip()

            val vb = VertexBuffer.Builder()
                .vertexCount(vc)
                .bufferCount(4)
                .attribute(VertexBuffer.VertexAttribute.POSITION, 0, VertexBuffer.AttributeType.FLOAT3, 0, 12)
                .attribute(VertexBuffer.VertexAttribute.TANGENTS, 1, VertexBuffer.AttributeType.FLOAT4, 0, 16)
                .attribute(VertexBuffer.VertexAttribute.COLOR, 2, VertexBuffer.AttributeType.UBYTE4, 0, 4)
                .normalized(VertexBuffer.VertexAttribute.COLOR)
                .attribute(VertexBuffer.VertexAttribute.UV0, 3, VertexBuffer.AttributeType.FLOAT2, 0, 8)
                .build(engine)
            vb.setBufferAt(engine, 0, posBuf)
            vb.setBufferAt(engine, 1, tanBuf)
            vb.setBufferAt(engine, 2, colBuf)
            vb.setBufferAt(engine, 3, uvBuf)

            val idxBuf = ByteBuffer.allocateDirect(ic * if (useUint) 4 else 2).order(ByteOrder.nativeOrder())
            if (useUint) indices.forEach { idxBuf.putInt(it) } else indices.forEach { idxBuf.putShort(it.toShort()) }
            idxBuf.flip()

            val ib = IndexBuffer.Builder()
                .indexCount(ic)
                .bufferType(if (useUint) IndexBuffer.Builder.IndexType.UINT else IndexBuffer.Builder.IndexType.USHORT)
                .build(engine)
            ib.setBuffer(engine, idxBuf)

            val box = Box(
                (minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f,
                (maxX - minX) * 0.5f, (maxY - minY) * 0.5f, (maxZ - minZ) * 0.5f
            )
            return MeshBuffers(vb, ib, ic, box)
        }
    }

    /** Continuous curved strip (used for asphalt deck, dirt shoulders, and white lines). */
    fun buildCurvedRibbon(
        engine: Engine,
        latLeft: Float,
        latRight: Float,
        yOffset: Float,
        uScale: Float,
        vTileMeters: Float,
        stepS: Float = 6.0f
    ): MeshBuffers {
        val b = Builder()
        val count = ((HighwaySpline.END_S - HighwaySpline.START_S) / stepS).toInt()
        for (i in 0 until count) {
            val s0 = HighwaySpline.START_S + i * stepS
            val s1 = s0 + stepS
            val p0 = HighwaySpline.sample(s0)
            val p1 = HighwaySpline.sample(s1)
            val v0 = s0 / vTileMeters
            val v1 = s1 / vTileMeters

            val ax = p0.x + p0.lx * latRight; val ay = p0.y + yOffset; val az = p0.z + p0.lz * latRight
            val bx = p1.x + p1.lx * latRight; val by = p1.y + yOffset; val bz = p1.z + p1.lz * latRight
            val cx = p1.x + p1.lx * latLeft;  val cy = p1.y + yOffset; val cz = p1.z + p1.lz * latLeft
            val dx = p0.x + p0.lx * latLeft;  val dy = p0.y + yOffset; val dz = p0.z + p0.lz * latLeft

            // Upward CCW winding (+Y): (a, b, c) & (a, c, d)
            b.addQuad(
                ax, ay, az, 0f, v0,
                bx, by, bz, 0f, v1,
                cx, cy, cz, uScale, v1,
                dx, dy, dz, uScale, v0,
                p0.ux, p0.uy, p0.uz,
                p0.lx, 0f, p0.lz,
                p0.tx, p0.ty, p0.tz
            )
        }
        return b.build(engine)
    }

    /** Dashed yellow DNIT centerline stripes hugging every Serra curve and slope. */
    fun buildCurvedDashedCenterline(engine: Engine, stepS: Float = 10.0f): MeshBuffers {
        val b = Builder()
        var s = HighwaySpline.START_S + 4.0f
        while (s < HighwaySpline.END_S - 6.0f) {
            val p0 = HighwaySpline.sample(s)
            val p1 = HighwaySpline.sample(s + 3.8f)
            val hw = 0.11f
            val yOff = 0.025f
            // Upward CCW winding (+Y)
            b.addQuad(
                p0.x - p0.lx * hw, p0.y + yOff, p0.z - p0.lz * hw, 0f, 0f,
                p1.x - p1.lx * hw, p1.y + yOff, p1.z - p1.lz * hw, 0f, 1f,
                p1.x + p1.lx * hw, p1.y + yOff, p1.z + p1.lz * hw, 1f, 1f,
                p0.x + p0.lx * hw, p0.y + yOff, p0.z + p0.lz * hw, 1f, 0f,
                p0.ux, p0.uy, p0.uz,
                p0.lx, 0f, p0.lz,
                p0.tx, p0.ty, p0.tz
            )
            s += stepS
        }
        return b.build(engine)
    }

    /**
     * Curved Serra hillsides flanking both sides of the highway so the road sits naturally
     * inside rolling Brazilian mountains instead of a flat infinite sheet.
     */
    fun buildSerraHillsides(engine: Engine, stepS: Float = 12.0f): MeshBuffers {
        val b = Builder()
        val count = ((HighwaySpline.END_S - HighwaySpline.START_S) / stepS).toInt()
        val offsets = floatArrayOf(7.6f, 16.0f, 34.0f, 70.0f, 130.0f, 220.0f)
        val heights = floatArrayOf(-0.08f, 0.55f, 3.8f, 14.0f, 28.0f, 52.0f)

        for (side in floatArrayOf(1f, -1f)) {
            for (i in 0 until count) {
                val s0 = HighwaySpline.START_S + i * stepS
                val s1 = s0 + stepS
                val p0 = HighwaySpline.sample(s0)
                val p1 = HighwaySpline.sample(s1)

                for (k in 0 until offsets.size - 1) {
                    val d0 = offsets[k] * side
                    val d1 = offsets[k + 1] * side
                    val wave00 = if (k == 0) 0f else (sin(s0 * 0.017f + side * 1.4f + k * 0.9f) * 0.35f + 0.65f)
                    val wave10 = if (k == 0) 0f else (sin(s1 * 0.017f + side * 1.4f + k * 0.9f) * 0.35f + 0.65f)
                    val wave01 = sin(s0 * 0.017f + side * 1.4f + (k + 1) * 0.9f) * 0.35f + 0.65f
                    val wave11 = sin(s1 * 0.017f + side * 1.4f + (k + 1) * 0.9f) * 0.35f + 0.65f

                    val h00 = heights[k] * wave00
                    val h10 = heights[k] * wave10
                    val h01 = heights[k + 1] * wave01
                    val h11 = heights[k + 1] * wave11

                    val u0 = offsets[k] / 18f
                    val u1 = offsets[k + 1] / 18f
                    val v0 = s0 / 18f
                    val v1 = s1 / 18f

                    val ax = p0.x + p0.lx * d0; val ay = p0.y + h00; val az = p0.z + p0.lz * d0
                    val bx = p0.x + p0.lx * d1; val by = p0.y + h01; val bz = p0.z + p0.lz * d1
                    val cx = p1.x + p1.lx * d1; val cy = p1.y + h11; val cz = p1.z + p1.lz * d1
                    val dx = p1.x + p1.lx * d0; val dy = p1.y + h10; val dz = p1.z + p1.lz * d0

                    if (side > 0f) {
                        // Left (+X) side upward CCW: (a, d, c, b)
                        b.addQuad(
                            ax, ay, az, u0, v0,
                            dx, dy, dz, u0, v1,
                            cx, cy, cz, u1, v1,
                            bx, by, bz, u1, v0,
                            -p0.lx * 0.3f, 0.95f, -p0.lz * 0.3f,
                            p0.lx, 0.25f, p0.lz,
                            p0.tx, p0.ty, p0.tz
                        )
                    } else {
                        // Right (-X) side upward CCW: (a, b, c, d)
                        b.addQuad(
                            ax, ay, az, u0, v0,
                            bx, by, bz, u1, v0,
                            cx, cy, cz, u1, v1,
                            dx, dy, dz, u0, v1,
                            p0.lx * 0.3f, 0.95f, p0.lz * 0.3f,
                            p0.lx, -0.25f, p0.lz,
                            p0.tx, p0.ty, p0.tz
                        )
                    }
                }
            }
        }
        return b.build(engine)
    }

    /** Continuous curved metallic W-beam guardrails and vertical posts on both shoulders. */
    fun buildCurvedGuardrails(engine: Engine, stepS: Float = 8.0f): MeshBuffers {
        val b = Builder()
        val lat = 7.75f
        val count = ((HighwaySpline.END_S - HighwaySpline.START_S) / stepS).toInt()
        for (side in floatArrayOf(1f, -1f)) {
            for (i in 0 until count) {
                val s0 = HighwaySpline.START_S + i * stepS
                val s1 = s0 + stepS
                val p0 = HighwaySpline.sample(s0)
                val p1 = HighwaySpline.sample(s1)
                val ax = p0.x + p0.lx * (lat * side)
                val az = p0.z + p0.lz * (lat * side)
                val bx = p1.x + p1.lx * (lat * side)
                val bz = p1.z + p1.lz * (lat * side)
                val yBot = 0.50f
                val yTop = 0.86f
                // Road-facing side & outer side (double-sided ribbon look).
                b.addQuad(
                    ax, p0.y + yBot, az, 0f, 0f,
                    bx, p1.y + yBot, bz, 1f, 0f,
                    bx, p1.y + yTop, bz, 1f, 1f,
                    ax, p0.y + yTop, az, 0f, 1f,
                    -p0.lx * side, 0f, -p0.lz * side,
                    p0.tx, p0.ty, p0.tz,
                    0f, 1f, 0f
                )
                b.addQuad(
                    bx, p1.y + yBot, bz, 0f, 0f,
                    ax, p0.y + yBot, az, 1f, 0f,
                    ax, p0.y + yTop, az, 1f, 1f,
                    bx, p1.y + yTop, bz, 0f, 1f,
                    p0.lx * side, 0f, p0.lz * side,
                    -p0.tx, -p0.ty, -p0.tz,
                    0f, 1f, 0f
                )

                // Guardrail post every 16m.
                if ((i and 1) == 0) {
                    val pw = 0.08f
                    val px = ax + p0.lx * (0.08f * side)
                    val pz = az + p0.lz * (0.08f * side)
                    b.addQuad(
                        px - p0.tx * pw, p0.y - 0.1f, pz - p0.tz * pw, 0f, 0f,
                        px + p0.tx * pw, p0.y - 0.1f, pz + p0.tz * pw, 1f, 0f,
                        px + p0.tx * pw, p0.y + 0.9f, pz + p0.tz * pw, 1f, 1f,
                        px - p0.tx * pw, p0.y + 0.9f, pz - p0.tz * pw, 0f, 1f,
                        -p0.lx * side, 0f, -p0.lz * side,
                        p0.tx, 0f, p0.tz,
                        0f, 1f, 0f
                    )
                }
            }
        }
        return b.build(engine)
    }

    /** Automatically places Brazilian yellow/black Serra curve-warning signs along sharp bends. */
    fun buildCurveChevrons(engine: Engine): Pair<MeshBuffers, MeshBuffers> {
        val yellow = Builder()
        val black = Builder()
        var s = 80.0f
        while (s < HighwaySpline.END_S - 40.0f) {
            val k = HighwaySpline.horizontalCurvature(s)
            if (abs(k) > 0.032f) {
                val p = HighwaySpline.sample(s)
                // Outside of the curve.
                val side = if (k > 0f) -1f else 1f
                val cx = p.x + p.lx * (8.4f * side)
                val cz = p.z + p.lz * (8.4f * side)
                val cy = p.y + 1.35f
                val hw = 0.42f
                val hh = 0.50f
                val nx = -p.tx; val nz = -p.tz
                yellow.addQuad(
                    cx - p.lx * hw, cy - hh, cz - p.lz * hw, 0f, 0f,
                    cx + p.lx * hw, cy - hh, cz + p.lz * hw, 1f, 0f,
                    cx + p.lx * hw, cy + hh, cz + p.lz * hw, 1f, 1f,
                    cx - p.lx * hw, cy + hh, cz - p.lz * hw, 0f, 1f,
                    nx, 0f, nz,
                    p.lx, 0f, p.lz,
                    0f, 1f, 0f
                )
                // Dark post.
                val pw = 0.06f
                black.addQuad(
                    cx - p.lx * pw, p.y, cz - p.lz * pw, 0f, 0f,
                    cx + p.lx * pw, p.y, cz + p.lz * pw, 1f, 0f,
                    cx + p.lx * pw, cy - hh, cz + p.lz * pw, 1f, 1f,
                    cx - p.lx * pw, cy - hh, cz - p.lz * pw, 0f, 1f,
                    nx, 0f, nz,
                    p.lx, 0f, p.lz,
                    0f, 1f, 0f
                )
                // Bold dark stripe band across sign face.
                black.addQuad(
                    cx - p.lx * (hw * 0.5f) - p.tx * 0.02f, cy - 0.14f, cz - p.lz * (hw * 0.5f) - p.tz * 0.02f, 0f, 0f,
                    cx + p.lx * (hw * 0.5f) - p.tx * 0.02f, cy - 0.14f, cz + p.lz * (hw * 0.5f) - p.tz * 0.02f, 1f, 0f,
                    cx + p.lx * (hw * 0.5f) - p.tx * 0.02f, cy + 0.14f, cz + p.lz * (hw * 0.5f) - p.tz * 0.02f, 1f, 1f,
                    cx - p.lx * (hw * 0.5f) - p.tx * 0.02f, cy + 0.14f, cz - p.lz * (hw * 0.5f) - p.tz * 0.02f, 0f, 1f,
                    nx, 0f, nz,
                    p.lx, 0f, p.lz,
                    0f, 1f, 0f
                )
            }
            s += 28.0f
        }
        return yellow.build(engine) to black.build(engine)
    }

    /**
     * Places 160+ varied organic crossed-card tropical trees along both sides of the curved
     * Serra highway in 1 single GPU draw call.
     */
    fun buildCrossedTreeCards(engine: Engine): MeshBuffers {
        val b = Builder()
        var s = -20.0f
        var idx = 0
        while (s < HighwaySpline.END_S - 60.0f) {
            val p = HighwaySpline.sample(s)
            for (side in floatArrayOf(1f, -1f)) {
                idx++
                val h1 = hash(idx * 17 + 3)
                val h2 = hash(idx * 29 + 7)
                val h3 = hash(idx * 43 + 11)
                val lat = (11.5f + h1 * 18.0f) * side
                val tx = p.x + p.lx * lat
                val tz = p.z + p.lz * lat
                // Approximate hillside height so trunks plant firmly into the sloped Serra ground.
                val hillApprox = ((abs(lat) - 7.6f) / 8.4f).coerceIn(0f, 4.0f) * 0.72f
                val ty = p.y + hillApprox - 0.15f

                val treeHeight = 6.5f + h2 * 5.2f
                val treeHalfWidth = treeHeight * (0.42f + h3 * 0.14f)
                val baseAngle = h1 * PI.toFloat()

                // Two orthogonal vertical cards per tree -> solid volumetric silhouette from every angle.
                for (card in 0..1) {
                    val ang = baseAngle + card * (PI.toFloat() * 0.5f)
                    val rx = cos(ang)
                    val rz = sin(ang)
                    val nx = -rz
                    val nz = rx

                    b.addQuad(
                        tx - rx * treeHalfWidth, ty, tz - rz * treeHalfWidth, 0f, 1f,
                        tx + rx * treeHalfWidth, ty, tz + rz * treeHalfWidth, 1f, 1f,
                        tx + rx * treeHalfWidth, ty + treeHeight, tz + rz * treeHalfWidth, 1f, 0f,
                        tx - rx * treeHalfWidth, ty + treeHeight, tz - rz * treeHalfWidth, 0f, 0f,
                        nx, 0.2f, nz,
                        rx, 0f, rz,
                        0f, 1f, 0f
                    )
                }
            }
            s += 22.0f
        }
        return b.build(engine)
    }

    private fun hash(n: Int): Float {
        var x = n * 374761393
        x = (x xor (x ushr 13)) * 1274126177
        x = x xor (x ushr 16)
        return (x and 0x7FFFFFFF).toFloat() / 2147483647.0f
    }
}
