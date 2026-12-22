package com.insight.truckbrasil.render

import com.google.android.filament.Box
import com.google.android.filament.Engine
import com.google.android.filament.IndexBuffer
import com.google.android.filament.MathUtils
import com.google.android.filament.VertexBuffer
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

data class MeshBuffers(
    val vertexBuffer: VertexBuffer,
    val indexBuffer: IndexBuffer,
    val indexCount: Int,
    val boundingBox: Box
) {
    fun destroy(engine: Engine) {
        engine.destroyVertexBuffer(vertexBuffer)
        engine.destroyIndexBuffer(indexBuffer)
    }
}

/**
 * Generates procedural PBR-ready Filament meshes with packed tangent quaternions,
 * explicit white vertex COLOR, and scaled planar/cylindrical UV0 coordinates.
 */
object ProceduralMeshBuilder {

    fun createBox(
        engine: Engine,
        width: Float,
        height: Float,
        depth: Float,
        uvScaleU: Float = 1f,
        uvScaleV: Float = 1f
    ): MeshBuffers {
        val hx = width * 0.5f
        val hy = height * 0.5f
        val hz = depth * 0.5f

        data class Face(
            val positions: FloatArray,
            val uvs: FloatArray,
            val normal: FloatArray,
            val tangent: FloatArray,
            val bitangent: FloatArray
        )

        val faces = listOf(
            // +Z (Front)
            Face(
                floatArrayOf(-hx, -hy, hz, hx, -hy, hz, hx, hy, hz, -hx, hy, hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(0f, 0f, 1f),
                floatArrayOf(1f, 0f, 0f),
                floatArrayOf(0f, 1f, 0f)
            ),
            // -Z (Back)
            Face(
                floatArrayOf(hx, -hy, -hz, -hx, -hy, -hz, -hx, hy, -hz, hx, hy, -hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(0f, 0f, -1f),
                floatArrayOf(-1f, 0f, 0f),
                floatArrayOf(0f, 1f, 0f)
            ),
            // +X (Left)
            Face(
                floatArrayOf(hx, -hy, hz, hx, -hy, -hz, hx, hy, -hz, hx, hy, hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(1f, 0f, 0f),
                floatArrayOf(0f, 0f, -1f),
                floatArrayOf(0f, 1f, 0f)
            ),
            // -X (Right)
            Face(
                floatArrayOf(-hx, -hy, -hz, -hx, -hy, hz, -hx, hy, hz, -hx, hy, -hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(-1f, 0f, 0f),
                floatArrayOf(0f, 0f, 1f),
                floatArrayOf(0f, 1f, 0f)
            ),
            // +Y (Top)
            Face(
                floatArrayOf(-hx, hy, hz, hx, hy, hz, hx, hy, -hz, -hx, hy, -hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(0f, 1f, 0f),
                floatArrayOf(1f, 0f, 0f),
                floatArrayOf(0f, 0f, -1f)
            ),
            // -Y (Bottom)
            Face(
                floatArrayOf(-hx, -hy, -hz, hx, -hy, -hz, hx, -hy, hz, -hx, -hy, hz),
                floatArrayOf(0f, 0f, uvScaleU, 0f, uvScaleU, uvScaleV, 0f, uvScaleV),
                floatArrayOf(0f, -1f, 0f),
                floatArrayOf(1f, 0f, 0f),
                floatArrayOf(0f, 0f, 1f)
            )
        )

        val vertexCount = faces.size * 4
        val indexCount = faces.size * 6

        val posBuffer = ByteBuffer.allocateDirect(vertexCount * 3 * 4).order(ByteOrder.nativeOrder())
        val tanBuffer = ByteBuffer.allocateDirect(vertexCount * 4 * 4).order(ByteOrder.nativeOrder())
        val uvBuffer = ByteBuffer.allocateDirect(vertexCount * 2 * 4).order(ByteOrder.nativeOrder())
        val idxBuffer = ByteBuffer.allocateDirect(indexCount * 2).order(ByteOrder.nativeOrder())
        val quat = FloatArray(4)

        var baseVertex = 0
        for (face in faces) {
            MathUtils.packTangentFrame(
                face.tangent[0], face.tangent[1], face.tangent[2],
                face.bitangent[0], face.bitangent[1], face.bitangent[2],
                face.normal[0], face.normal[1], face.normal[2],
                quat
            )
            for (v in 0 until 4) {
                posBuffer.putFloat(face.positions[v * 3 + 0])
                posBuffer.putFloat(face.positions[v * 3 + 1])
                posBuffer.putFloat(face.positions[v * 3 + 2])

                tanBuffer.putFloat(quat[0])
                tanBuffer.putFloat(quat[1])
                tanBuffer.putFloat(quat[2])
                tanBuffer.putFloat(quat[3])

                uvBuffer.putFloat(face.uvs[v * 2 + 0])
                uvBuffer.putFloat(face.uvs[v * 2 + 1])
            }
            idxBuffer.putShort((baseVertex + 0).toShort())
            idxBuffer.putShort((baseVertex + 1).toShort())
            idxBuffer.putShort((baseVertex + 2).toShort())
            idxBuffer.putShort((baseVertex + 0).toShort())
            idxBuffer.putShort((baseVertex + 2).toShort())
            idxBuffer.putShort((baseVertex + 3).toShort())
            baseVertex += 4
        }
        posBuffer.flip()
        tanBuffer.flip()
        uvBuffer.flip()
        idxBuffer.flip()

        val vb = buildLitVertexBuffer(engine, vertexCount, posBuffer, tanBuffer, uvBuffer)

        val ib = IndexBuffer.Builder()
            .indexCount(indexCount)
            .bufferType(IndexBuffer.Builder.IndexType.USHORT)
            .build(engine)
        ib.setBuffer(engine, idxBuffer)

        return MeshBuffers(
            vertexBuffer = vb,
            indexBuffer = ib,
            indexCount = indexCount,
            boundingBox = Box(0f, 0f, 0f, hx, hy, hz)
        )
    }

    /**
     * Generates a truck tire/wheel cylinder aligned along the local X axis so it matches
     * Jolt's VehicleConstraint::GetWheelWorldTransform(index, +X, +Y), with outward normals
     * and cylindrical UV0 mapping for tire tread normal maps.
     */
    fun createWheelCylinder(
        engine: Engine,
        radius: Float,
        width: Float,
        segments: Int = 24
    ): MeshBuffers {
        val hw = width * 0.5f

        val positions = ArrayList<Float>()
        val tangents = ArrayList<Float>()
        val uvs = ArrayList<Float>()
        val indices = ArrayList<Short>()
        val quat = FloatArray(4)

        fun pushVertex(
            x: Float, y: Float, z: Float,
            nx: Float, ny: Float, nz: Float,
            tx: Float, ty: Float, tz: Float,
            bx: Float, by: Float, bz: Float,
            u: Float, v: Float
        ) {
            positions.add(x)
            positions.add(y)
            positions.add(z)
            MathUtils.packTangentFrame(tx, ty, tz, bx, by, bz, nx, ny, nz, quat)
            tangents.add(quat[0])
            tangents.add(quat[1])
            tangents.add(quat[2])
            tangents.add(quat[3])
            uvs.add(u)
            uvs.add(v)
        }

        // Side tread quads (outward CCW).
        for (i in 0 until segments) {
            val a0 = (2.0 * PI * i / segments).toFloat()
            val a1 = (2.0 * PI * (i + 1) / segments).toFloat()
            val u0 = (i.toFloat() / segments) * 4.0f
            val u1 = ((i + 1).toFloat() / segments) * 4.0f
            val y0 = cos(a0)
            val z0 = sin(a0)
            val y1 = cos(a1)
            val z1 = sin(a1)
            val base = positions.size / 3

            pushVertex(-hw, y0 * radius, z0 * radius, 0f, y0, z0, 0f, -z0, y0, 1f, 0f, 0f, u0, 0f)
            pushVertex(hw, y0 * radius, z0 * radius, 0f, y0, z0, 0f, -z0, y0, 1f, 0f, 0f, u0, 1f)
            pushVertex(hw, y1 * radius, z1 * radius, 0f, y1, z1, 0f, -z1, y1, 1f, 0f, 0f, u1, 1f)
            pushVertex(-hw, y1 * radius, z1 * radius, 0f, y1, z1, 0f, -z1, y1, 1f, 0f, 0f, u1, 0f)

            indices.add((base + 0).toShort())
            indices.add((base + 2).toShort())
            indices.add((base + 1).toShort())
            indices.add((base + 0).toShort())
            indices.add((base + 3).toShort())
            indices.add((base + 2).toShort())
        }

        // +X and -X sidewalls/caps (outward CCW).
        for (side in intArrayOf(1, -1)) {
            val sx = hw * side
            val nx = side.toFloat()
            val centerIndex = positions.size / 3
            pushVertex(sx, 0f, 0f, nx, 0f, 0f, 0f, 1f, 0f, 0f, 0f, nx, 0.5f, 0.5f)

            for (i in 0 until segments) {
                val a = (2.0 * PI * i / segments).toFloat()
                val cy = cos(a)
                val cz = sin(a)
                pushVertex(sx, cy * radius, cz * radius, nx, 0f, 0f, 0f, 1f, 0f, 0f, 0f, nx, 0.5f + cy * 0.45f, 0.5f + cz * 0.45f)
            }

            for (i in 0 until segments) {
                val next = (i + 1) % segments
                if (side > 0) {
                    indices.add(centerIndex.toShort())
                    indices.add((centerIndex + 1 + i).toShort())
                    indices.add((centerIndex + 1 + next).toShort())
                } else {
                    indices.add(centerIndex.toShort())
                    indices.add((centerIndex + 1 + next).toShort())
                    indices.add((centerIndex + 1 + i).toShort())
                }
            }
        }

        return finalizeMesh(engine, positions, tangents, uvs, indices, Box(0f, 0f, 0f, hw, radius, radius))
    }

    /**
     * Generates a vertical cylinder aligned along local +Y (exhaust stacks, tree trunks, posts).
     */
    fun createCylinderY(
        engine: Engine,
        radius: Float,
        height: Float,
        segments: Int = 16
    ): MeshBuffers {
        val hh = height * 0.5f
        val positions = ArrayList<Float>()
        val tangents = ArrayList<Float>()
        val uvs = ArrayList<Float>()
        val indices = ArrayList<Short>()
        val quat = FloatArray(4)

        fun pushVertex(
            x: Float, y: Float, z: Float,
            nx: Float, ny: Float, nz: Float,
            tx: Float, ty: Float, tz: Float,
            bx: Float, by: Float, bz: Float,
            u: Float, v: Float
        ) {
            positions.add(x)
            positions.add(y)
            positions.add(z)
            MathUtils.packTangentFrame(tx, ty, tz, bx, by, bz, nx, ny, nz, quat)
            tangents.add(quat[0])
            tangents.add(quat[1])
            tangents.add(quat[2])
            tangents.add(quat[3])
            uvs.add(u)
            uvs.add(v)
        }

        for (i in 0 until segments) {
            val a0 = (2.0 * PI * i / segments).toFloat()
            val a1 = (2.0 * PI * (i + 1) / segments).toFloat()
            val x0 = cos(a0)
            val z0 = sin(a0)
            val x1 = cos(a1)
            val z1 = sin(a1)
            val u0 = i.toFloat() / segments
            val u1 = (i + 1).toFloat() / segments
            val base = positions.size / 3

            pushVertex(x0 * radius, -hh, z0 * radius, x0, 0f, z0, -z0, 0f, x0, 0f, 1f, 0f, u0, 0f)
            pushVertex(x1 * radius, -hh, z1 * radius, x1, 0f, z1, -z1, 0f, x1, 0f, 1f, 0f, u1, 0f)
            pushVertex(x1 * radius, hh, z1 * radius, x1, 0f, z1, -z1, 0f, x1, 0f, 1f, 0f, u1, 1f)
            pushVertex(x0 * radius, hh, z0 * radius, x0, 0f, z0, -z0, 0f, x0, 0f, 1f, 0f, u0, 1f)

            indices.add((base + 0).toShort())
            indices.add((base + 2).toShort())
            indices.add((base + 1).toShort())
            indices.add((base + 0).toShort())
            indices.add((base + 3).toShort())
            indices.add((base + 2).toShort())
        }

        // Top and bottom caps.
        for (side in intArrayOf(1, -1)) {
            val sy = hh * side
            val ny = side.toFloat()
            val center = positions.size / 3
            pushVertex(0f, sy, 0f, 0f, ny, 0f, 1f, 0f, 0f, 0f, 0f, -ny, 0.5f, 0.5f)
            for (i in 0 until segments) {
                val a = (2.0 * PI * i / segments).toFloat()
                pushVertex(cos(a) * radius, sy, sin(a) * radius, 0f, ny, 0f, 1f, 0f, 0f, 0f, 0f, -ny, 0.5f, 0.5f)
            }
            for (i in 0 until segments) {
                val next = (i + 1) % segments
                if (side > 0) {
                    indices.add(center.toShort())
                    indices.add((center + 1 + next).toShort())
                    indices.add((center + 1 + i).toShort())
                } else {
                    indices.add(center.toShort())
                    indices.add((center + 1 + i).toShort())
                    indices.add((center + 1 + next).toShort())
                }
            }
        }

        return finalizeMesh(engine, positions, tangents, uvs, indices, Box(0f, 0f, 0f, radius, hh, radius))
    }

    private fun finalizeMesh(
        engine: Engine,
        positions: List<Float>,
        tangents: List<Float>,
        uvs: List<Float>,
        indices: List<Short>,
        boundingBox: Box
    ): MeshBuffers {
        val vertexCount = positions.size / 3
        val indexCount = indices.size

        val posBuffer = ByteBuffer.allocateDirect(positions.size * 4).order(ByteOrder.nativeOrder())
        positions.forEach { posBuffer.putFloat(it) }
        posBuffer.flip()

        val tanBuffer = ByteBuffer.allocateDirect(tangents.size * 4).order(ByteOrder.nativeOrder())
        tangents.forEach { tanBuffer.putFloat(it) }
        tanBuffer.flip()

        val uvBuffer = ByteBuffer.allocateDirect(uvs.size * 4).order(ByteOrder.nativeOrder())
        uvs.forEach { uvBuffer.putFloat(it) }
        uvBuffer.flip()

        val idxBuffer = ByteBuffer.allocateDirect(indexCount * 2).order(ByteOrder.nativeOrder())
        indices.forEach { idxBuffer.putShort(it) }
        idxBuffer.flip()

        val vb = buildLitVertexBuffer(engine, vertexCount, posBuffer, tanBuffer, uvBuffer)
        val ib = IndexBuffer.Builder()
            .indexCount(indexCount)
            .bufferType(IndexBuffer.Builder.IndexType.USHORT)
            .build(engine)
        ib.setBuffer(engine, idxBuffer)

        return MeshBuffers(vb, ib, indexCount, boundingBox)
    }

    /**
     * Filament's gltfio UbershaderProvider declares `requires : [ uv0, uv1, color ]`
     * and multiplies `material.baseColor *= getColor()`. Supplying an explicit white COLOR
     * buffer (plus real UV0) ensures PBR colors and tiled normal/albedo maps render properly.
     */
    private fun buildLitVertexBuffer(
        engine: Engine,
        vertexCount: Int,
        posBuffer: ByteBuffer,
        tanBuffer: ByteBuffer,
        uvBuffer: ByteBuffer
    ): VertexBuffer {
        val colorBuffer = ByteBuffer.allocateDirect(vertexCount * 4).order(ByteOrder.nativeOrder())
        for (i in 0 until vertexCount * 4) {
            colorBuffer.put(0xFF.toByte())
        }
        colorBuffer.flip()

        val vb = VertexBuffer.Builder()
            .vertexCount(vertexCount)
            .bufferCount(4)
            .attribute(VertexBuffer.VertexAttribute.POSITION, 0, VertexBuffer.AttributeType.FLOAT3, 0, 12)
            .attribute(VertexBuffer.VertexAttribute.TANGENTS, 1, VertexBuffer.AttributeType.FLOAT4, 0, 16)
            .attribute(VertexBuffer.VertexAttribute.COLOR, 2, VertexBuffer.AttributeType.UBYTE4, 0, 4)
            .normalized(VertexBuffer.VertexAttribute.COLOR)
            .attribute(VertexBuffer.VertexAttribute.UV0, 3, VertexBuffer.AttributeType.FLOAT2, 0, 8)
            .build(engine)
        vb.setBufferAt(engine, 0, posBuffer)
        vb.setBufferAt(engine, 1, tanBuffer)
        vb.setBufferAt(engine, 2, colorBuffer)
        vb.setBufferAt(engine, 3, uvBuffer)
        return vb
    }
}

/**
 * Merges static boxes and vertical cylinders sharing the same PBR material into a single
 * VertexBuffer + IndexBuffer, cutting draw calls dramatically on mobile GPUs (e.g. Adreno 610).
 */
class MeshBatcher {
    private val positions = ArrayList<Float>()
    private val tangents = ArrayList<Float>()
    private val uvs = ArrayList<Float>()
    private val indices = ArrayList<Int>()
    private val quat = FloatArray(4)

    private var minX = Float.POSITIVE_INFINITY
    private var minY = Float.POSITIVE_INFINITY
    private var minZ = Float.POSITIVE_INFINITY
    private var maxX = Float.NEGATIVE_INFINITY
    private var maxY = Float.NEGATIVE_INFINITY
    private var maxZ = Float.NEGATIVE_INFINITY

    val isEmpty: Boolean
        get() = indices.isEmpty()

    private fun pushVertex(
        x: Float, y: Float, z: Float,
        nx: Float, ny: Float, nz: Float,
        tx: Float, ty: Float, tz: Float,
        bx: Float, by: Float, bz: Float,
        u: Float, v: Float
    ) {
        positions.add(x)
        positions.add(y)
        positions.add(z)
        if (x < minX) minX = x
        if (y < minY) minY = y
        if (z < minZ) minZ = z
        if (x > maxX) maxX = x
        if (y > maxY) maxY = y
        if (z > maxZ) maxZ = z
        MathUtils.packTangentFrame(tx, ty, tz, bx, by, bz, nx, ny, nz, quat)
        tangents.add(quat[0])
        tangents.add(quat[1])
        tangents.add(quat[2])
        tangents.add(quat[3])
        uvs.add(u)
        uvs.add(v)
    }

    fun addBox(
        width: Float,
        height: Float,
        depth: Float,
        cx: Float,
        cy: Float,
        cz: Float,
        uvScaleU: Float = 1f,
        uvScaleV: Float = 1f
    ) {
        val hx = width * 0.5f
        val hy = height * 0.5f
        val hz = depth * 0.5f

        fun face(
            x0: Float, y0: Float, z0: Float,
            x1: Float, y1: Float, z1: Float,
            x2: Float, y2: Float, z2: Float,
            x3: Float, y3: Float, z3: Float,
            nx: Float, ny: Float, nz: Float,
            tx: Float, ty: Float, tz: Float,
            bx: Float, by: Float, bz: Float
        ) {
            val base = positions.size / 3
            pushVertex(cx + x0, cy + y0, cz + z0, nx, ny, nz, tx, ty, tz, bx, by, bz, 0f, 0f)
            pushVertex(cx + x1, cy + y1, cz + z1, nx, ny, nz, tx, ty, tz, bx, by, bz, uvScaleU, 0f)
            pushVertex(cx + x2, cy + y2, cz + z2, nx, ny, nz, tx, ty, tz, bx, by, bz, uvScaleU, uvScaleV)
            pushVertex(cx + x3, cy + y3, cz + z3, nx, ny, nz, tx, ty, tz, bx, by, bz, 0f, uvScaleV)
            indices.add(base)
            indices.add(base + 1)
            indices.add(base + 2)
            indices.add(base)
            indices.add(base + 2)
            indices.add(base + 3)
        }

        // +Z, -Z, +X, -X, +Y, -Y
        face(-hx, -hy, hz, hx, -hy, hz, hx, hy, hz, -hx, hy, hz, 0f, 0f, 1f, 1f, 0f, 0f, 0f, 1f, 0f)
        face(hx, -hy, -hz, -hx, -hy, -hz, -hx, hy, -hz, hx, hy, -hz, 0f, 0f, -1f, -1f, 0f, 0f, 0f, 1f, 0f)
        face(hx, -hy, hz, hx, -hy, -hz, hx, hy, -hz, hx, hy, hz, 1f, 0f, 0f, 0f, 0f, -1f, 0f, 1f, 0f)
        face(-hx, -hy, -hz, -hx, -hy, hz, -hx, hy, hz, -hx, hy, -hz, -1f, 0f, 0f, 0f, 0f, 1f, 0f, 1f, 0f)
        face(-hx, hy, hz, hx, hy, hz, hx, hy, -hz, -hx, hy, -hz, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f, -1f)
        face(-hx, -hy, -hz, hx, -hy, -hz, hx, -hy, hz, -hx, -hy, hz, 0f, -1f, 0f, 1f, 0f, 0f, 0f, 0f, 1f)
    }

    fun addCylinderY(
        radius: Float,
        height: Float,
        cx: Float,
        cy: Float,
        cz: Float,
        segments: Int = 10
    ) {
        val hh = height * 0.5f
        for (i in 0 until segments) {
            val a0 = (2.0 * PI * i / segments).toFloat()
            val a1 = (2.0 * PI * (i + 1) / segments).toFloat()
            val x0 = cos(a0)
            val z0 = sin(a0)
            val x1 = cos(a1)
            val z1 = sin(a1)
            val u0 = i.toFloat() / segments
            val u1 = (i + 1).toFloat() / segments
            val base = positions.size / 3

            pushVertex(cx + x0 * radius, cy - hh, cz + z0 * radius, x0, 0f, z0, -z0, 0f, x0, 0f, 1f, 0f, u0, 0f)
            pushVertex(cx + x1 * radius, cy - hh, cz + z1 * radius, x1, 0f, z1, -z1, 0f, x1, 0f, 1f, 0f, u1, 0f)
            pushVertex(cx + x1 * radius, cy + hh, cz + z1 * radius, x1, 0f, z1, -z1, 0f, x1, 0f, 1f, 0f, u1, 1f)
            pushVertex(cx + x0 * radius, cy + hh, cz + z0 * radius, x0, 0f, z0, -z0, 0f, x0, 0f, 1f, 0f, u0, 1f)

            indices.add(base)
            indices.add(base + 2)
            indices.add(base + 1)
            indices.add(base)
            indices.add(base + 3)
            indices.add(base + 2)
        }

        for (side in intArrayOf(1, -1)) {
            val sy = cy + hh * side
            val ny = side.toFloat()
            val center = positions.size / 3
            pushVertex(cx, sy, cz, 0f, ny, 0f, 1f, 0f, 0f, 0f, 0f, -ny, 0.5f, 0.5f)
            for (i in 0 until segments) {
                val a = (2.0 * PI * i / segments).toFloat()
                pushVertex(cx + cos(a) * radius, sy, cz + sin(a) * radius, 0f, ny, 0f, 1f, 0f, 0f, 0f, 0f, -ny, 0.5f, 0.5f)
            }
            for (i in 0 until segments) {
                val next = (i + 1) % segments
                if (side > 0) {
                    indices.add(center)
                    indices.add(center + 1 + next)
                    indices.add(center + 1 + i)
                } else {
                    indices.add(center)
                    indices.add(center + 1 + i)
                    indices.add(center + 1 + next)
                }
            }
        }
    }

    fun build(engine: Engine): MeshBuffers {
        val vertexCount = positions.size / 3
        val indexCount = indices.size
        val useUint = vertexCount > 65000

        val posBuffer = ByteBuffer.allocateDirect(positions.size * 4).order(ByteOrder.nativeOrder())
        positions.forEach { posBuffer.putFloat(it) }
        posBuffer.flip()

        val tanBuffer = ByteBuffer.allocateDirect(tangents.size * 4).order(ByteOrder.nativeOrder())
        tangents.forEach { tanBuffer.putFloat(it) }
        tanBuffer.flip()

        val uvBuffer = ByteBuffer.allocateDirect(uvs.size * 4).order(ByteOrder.nativeOrder())
        uvs.forEach { uvBuffer.putFloat(it) }
        uvBuffer.flip()

        val colorBuffer = ByteBuffer.allocateDirect(vertexCount * 4).order(ByteOrder.nativeOrder())
        for (i in 0 until vertexCount * 4) {
            colorBuffer.put(0xFF.toByte())
        }
        colorBuffer.flip()

        val vb = VertexBuffer.Builder()
            .vertexCount(vertexCount)
            .bufferCount(4)
            .attribute(VertexBuffer.VertexAttribute.POSITION, 0, VertexBuffer.AttributeType.FLOAT3, 0, 12)
            .attribute(VertexBuffer.VertexAttribute.TANGENTS, 1, VertexBuffer.AttributeType.FLOAT4, 0, 16)
            .attribute(VertexBuffer.VertexAttribute.COLOR, 2, VertexBuffer.AttributeType.UBYTE4, 0, 4)
            .normalized(VertexBuffer.VertexAttribute.COLOR)
            .attribute(VertexBuffer.VertexAttribute.UV0, 3, VertexBuffer.AttributeType.FLOAT2, 0, 8)
            .build(engine)
        vb.setBufferAt(engine, 0, posBuffer)
        vb.setBufferAt(engine, 1, tanBuffer)
        vb.setBufferAt(engine, 2, colorBuffer)
        vb.setBufferAt(engine, 3, uvBuffer)

        val idxBuffer = ByteBuffer.allocateDirect(indexCount * if (useUint) 4 else 2).order(ByteOrder.nativeOrder())
        if (useUint) {
            indices.forEach { idxBuffer.putInt(it) }
        } else {
            indices.forEach { idxBuffer.putShort(it.toShort()) }
        }
        idxBuffer.flip()

        val ib = IndexBuffer.Builder()
            .indexCount(indexCount)
            .bufferType(if (useUint) IndexBuffer.Builder.IndexType.UINT else IndexBuffer.Builder.IndexType.USHORT)
            .build(engine)
        ib.setBuffer(engine, idxBuffer)

        val cx = (minX + maxX) * 0.5f
        val cy = (minY + maxY) * 0.5f
        val cz = (minZ + maxZ) * 0.5f
        val hx = (maxX - minX) * 0.5f
        val hy = (maxY - minY) * 0.5f
        val hz = (maxZ - minZ) * 0.5f
        return MeshBuffers(vb, ib, indexCount, Box(cx, cy, cz, hx, hy, hz))
    }
}
