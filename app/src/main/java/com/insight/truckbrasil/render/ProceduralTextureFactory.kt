package com.insight.truckbrasil.render

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.util.Log
import com.google.android.filament.Engine
import com.google.android.filament.Texture
import com.google.android.filament.TextureSampler
import com.google.android.filament.android.TextureHelper
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.abs
import kotlin.math.exp
import kotlin.math.floor
import kotlin.math.sqrt

class PbrTextureSet(
    val albedo: Texture,
    val normal: Texture,
    val metallicRoughness: Texture? = null,
    val isArm: Boolean = false
) {
    fun destroy(engine: Engine) {
        engine.destroyTexture(albedo)
        engine.destroyTexture(normal)
        metallicRoughness?.let { engine.destroyTexture(it) }
    }
}

/**
 * Loads real photographic CC0 PBR texture sets from `assets/textures/` (Poly Haven ARM layout:
 * R = AO, G = Roughness, B = Metallic) with mipmaps and 8x anisotropic filtering, and provides
 * procedural fallbacks (including tire tread maps).
 */
object ProceduralTextureFactory {

    private const val TAG = "TruckBrasilTex"

    fun loadPbrTextureSetFromAssets(
        context: Context,
        engine: Engine,
        prefix: String
    ): PbrTextureSet? {
        return runCatching {
            val albedo = loadAssetTexture(context, engine, "textures/${prefix}_diff.jpg", Texture.InternalFormat.SRGB8_A8)
                ?: return null
            val normal = loadAssetTexture(context, engine, "textures/${prefix}_nor.jpg", Texture.InternalFormat.RGBA8)
                ?: run {
                    engine.destroyTexture(albedo)
                    return null
                }
            val arm = loadAssetTexture(context, engine, "textures/${prefix}_arm.jpg", Texture.InternalFormat.RGBA8)
            Log.i(TAG, "Loaded photographic PBR texture set: $prefix (arm=${arm != null})")
            PbrTextureSet(
                albedo = albedo,
                normal = normal,
                metallicRoughness = arm,
                isArm = arm != null
            )
        }.onFailure { err ->
            Log.w(TAG, "Failed to load PBR texture set '$prefix' from assets", err)
        }.getOrNull()
    }

    private fun loadAssetTexture(
        context: Context,
        engine: Engine,
        assetPath: String,
        internalFormat: Texture.InternalFormat
    ): Texture? {
        val opts = BitmapFactory.Options().apply {
            inScaled = false
            inPreferredConfig = Bitmap.Config.ARGB_8888
            inPremultiplied = false
        }
        val bitmap = context.assets.open(assetPath).use { stream ->
            BitmapFactory.decodeStream(stream, null, opts)
        } ?: return null

        val tex = Texture.Builder()
            .width(bitmap.width)
            .height(bitmap.height)
            .levels(0xFF)
            .sampler(Texture.Sampler.SAMPLER_2D)
            .format(internalFormat)
            .usage(Texture.Usage.DEFAULT or Texture.Usage.GEN_MIPMAPPABLE)
            .build(engine)
        TextureHelper.setBitmap(engine, tex, 0, bitmap)
        bitmap.recycle()
        tex.generateMipmaps(engine)
        return tex
    }

    fun createTiledSampler(anisotropy: Float = 8.0f): TextureSampler =
        TextureSampler(
            TextureSampler.MinFilter.LINEAR_MIPMAP_LINEAR,
            TextureSampler.MagFilter.LINEAR,
            TextureSampler.WrapMode.REPEAT
        ).apply {
            setAnisotropy(anisotropy)
        }

    fun createAsphaltSet(engine: Engine, size: Int = 512): PbrTextureSet {
        val albedoBuf = allocRgba(size, size)
        val mrBuf = allocRgba(size, size)
        val heights = FloatArray(size * size)

        for (y in 0 until size) {
            val v = y.toFloat() / size
            for (x in 0 until size) {
                val u = x.toFloat() / size

                // Twin highway lane wheel-wear tracks (2 lanes spanning U = 0..1).
                val track1 = gaussian(u, 0.18f, 0.048f) + gaussian(u, 0.34f, 0.048f)
                val track2 = gaussian(u, 0.66f, 0.048f) + gaussian(u, 0.82f, 0.048f)
                val wear = (track1 + track2).coerceIn(0f, 1f)

                val macro = tileNoise(u, v, 6)
                val grain = tileNoise(u, v, 48)
                val fine = hash2((x * 13 + 7) and 0x7FFF, (y * 19 + 3) and 0x7FFF)

                val h = (grain * 0.55f + fine * 0.30f + macro * 0.15f) * (1.0f - wear * 0.35f)
                heights[y * size + x] = h

                // Slight tar patch streaks along the road.
                val crackNoise = abs(tileNoise(u, v, 10) - 0.5f)
                val tarLine = if (crackNoise < 0.012f && macro > 0.52f) 1f else 0f

                val base = 0.21f + macro * 0.07f + grain * 0.06f + (fine - 0.5f) * 0.045f - wear * 0.065f - tarLine * 0.09f
                val r = (base + 0.006f).coerceIn(0.05f, 0.45f)
                val g = base.coerceIn(0.05f, 0.45f)
                val b = (base + 0.008f).coerceIn(0.05f, 0.46f)
                putRgba(albedoBuf, r, g, b)

                // glTF metallic-roughness layout: G = roughness, B = metallic (0).
                val roughness = (0.86f - wear * 0.24f - tarLine * 0.30f + (fine - 0.5f) * 0.08f).coerceIn(0.35f, 0.96f)
                putRgba(mrBuf, 1.0f, roughness, 0.0f)
            }
        }
        albedoBuf.flip()
        mrBuf.flip()

        val normalBuf = buildNormalMap(heights, size, strength = 2.4f)
        return PbrTextureSet(
            albedo = uploadTexture(engine, size, size, albedoBuf, Texture.InternalFormat.SRGB8_A8),
            normal = uploadTexture(engine, size, size, normalBuf, Texture.InternalFormat.RGBA8),
            metallicRoughness = uploadTexture(engine, size, size, mrBuf, Texture.InternalFormat.RGBA8)
        )
    }

    fun createGrassSet(engine: Engine, size: Int = 512): PbrTextureSet {
        val albedoBuf = allocRgba(size, size)
        val heights = FloatArray(size * size)

        for (y in 0 until size) {
            val v = y.toFloat() / size
            for (x in 0 until size) {
                val u = x.toFloat() / size
                val macro = tileNoise(u, v, 4)
                val mid = tileNoise(u, v, 14)
                val fine = tileNoise(u, v, 44)
                val blade = hash2((x * 11 + 5) and 0x7FFF, (y * 23 + 9) and 0x7FFF)

                val dirtMix = ((macro - 0.62f) * 2.4f).coerceIn(0f, 0.65f)
                val greenR = 0.20f + mid * 0.10f + (fine - 0.5f) * 0.06f
                val greenG = 0.38f + mid * 0.14f + (fine - 0.5f) * 0.08f + (blade - 0.5f) * 0.05f
                val greenB = 0.13f + mid * 0.05f + (fine - 0.5f) * 0.04f

                // Typical Brazilian red-earth ("terra roxa") blended organically into the verge.
                val r = lerp(greenR, 0.44f, dirtMix)
                val g = lerp(greenG, 0.27f, dirtMix)
                val b = lerp(greenB, 0.16f, dirtMix)
                putRgba(albedoBuf, r, g, b)

                heights[y * size + x] = mid * 0.45f + fine * 0.35f + blade * 0.20f
            }
        }
        albedoBuf.flip()

        val normalBuf = buildNormalMap(heights, size, strength = 1.9f)
        return PbrTextureSet(
            albedo = uploadTexture(engine, size, size, albedoBuf, Texture.InternalFormat.SRGB8_A8),
            normal = uploadTexture(engine, size, size, normalBuf, Texture.InternalFormat.RGBA8)
        )
    }

    fun createTireTreadSet(engine: Engine, size: Int = 256): PbrTextureSet {
        val albedoBuf = allocRgba(size, size)
        val heights = FloatArray(size * size)

        for (y in 0 until size) {
            val v = y.toFloat() / size // across tread width
            for (x in 0 until size) {
                val u = x.toFloat() / size // around wheel circumference

                // 4 circumferential rain grooves + staggered tread lugs.
                val groove =
                    gaussian(v, 0.22f, 0.025f) +
                    gaussian(v, 0.41f, 0.022f) +
                    gaussian(v, 0.59f, 0.022f) +
                    gaussian(v, 0.78f, 0.025f)
                val lugPhase = ((u * 24f + if (v > 0.5f) 0.5f else 0f) % 1f)
                val lateralCut = if (lugPhase < 0.16f && v > 0.08f && v < 0.92f) 1f else 0f
                val depth = (groove + lateralCut * 0.75f).coerceIn(0f, 1f)

                val micro = hash2((x * 17 + 3) and 0x7FFF, (y * 29 + 11) and 0x7FFF) * 0.05f
                heights[y * size + x] = 1.0f - depth + micro

                // Subtle road dust settled inside deep grooves.
                val c = lerp(0.11f, 0.19f, depth) + (micro - 0.025f)
                putRgba(albedoBuf, c + 0.01f, c + 0.005f, c)
            }
        }
        albedoBuf.flip()

        val normalBuf = buildNormalMap(heights, size, strength = 4.0f)
        return PbrTextureSet(
            albedo = uploadTexture(engine, size, size, albedoBuf, Texture.InternalFormat.SRGB8_A8),
            normal = uploadTexture(engine, size, size, normalBuf, Texture.InternalFormat.RGBA8)
        )
    }

    /**
     * Generates a 512x512 RGBA alpha-cutout Brazilian Atlantic Forest / Ipê tree silhouette
     * (gnarled trunk + forked branches + dense layered leaf clusters with sunlit highlights).
     * Used on crossed vertical billboard cards to replace blocky cylinder trees at 1 draw call.
     */
    fun createTropicalTreeAtlas(engine: Engine, size: Int = 512): PbrTextureSet {
        val pixels = IntArray(size * size) // ARGB8888
        val heights = FloatArray(size * size)

        fun setPx(x: Int, y: Int, r: Int, g: Int, b: Int, a: Int, h: Float) {
            if (x < 0 || x >= size || y < 0 || y >= size) return
            val idx = y * size + x
            pixels[idx] = (a.coerceIn(0, 255) shl 24) or
                (r.coerceIn(0, 255) shl 16) or
                (g.coerceIn(0, 255) shl 8) or
                b.coerceIn(0, 255)
            heights[idx] = h
        }

        // Draw gnarled trunk and main forks using thick tapered segments (bottom y = size-1).
        fun drawBranch(x0: Float, y0: Float, x1: Float, y1: Float, r0: Float, r1: Float) {
            val steps = ((abs(x1 - x0) + abs(y1 - y0)) * 1.4f).toInt().coerceAtLeast(1)
            for (s in 0..steps) {
                val t = s.toFloat() / steps
                val cx = lerp(x0, x1, t)
                val cy = lerp(y0, y1, t)
                val rad = lerp(r0, r1, t)
                val minX = (cx - rad - 1).toInt()
                val maxX = (cx + rad + 1).toInt()
                val minY = (cy - rad - 1).toInt()
                val maxY = (cy + rad + 1).toInt()
                for (py in minY..maxY) {
                    for (px in minX..maxX) {
                        val dx = px - cx
                        val dy = py - cy
                        if (dx * dx + dy * dy <= rad * rad) {
                            val shade = (0.55f + 0.45f * (-dx / (rad + 0.1f))).coerceIn(0.3f, 1.0f)
                            val bark = hash2((px * 7 + 3) and 0x7FFF, (py * 11 + 5) and 0x7FFF) * 0.18f
                            val rr = ((76f + bark * 55f) * shade).toInt()
                            val gg = ((52f + bark * 40f) * shade).toInt()
                            val bb = ((34f + bark * 28f) * shade).toInt()
                            setPx(px, py, rr, gg, bb, 255, 0.42f + bark * 0.25f)
                        }
                    }
                }
            }
        }

        val cx = size * 0.5f
        drawBranch(cx, size.toFloat() - 1f, cx - 6f, size * 0.50f, size * 0.048f, size * 0.030f)
        drawBranch(cx - 5f, size * 0.58f, cx - size * 0.17f, size * 0.38f, size * 0.025f, size * 0.011f)
        drawBranch(cx - 4f, size * 0.56f, cx + size * 0.16f, size * 0.36f, size * 0.024f, size * 0.010f)
        drawBranch(cx - 6f, size * 0.50f, cx + size * 0.03f, size * 0.28f, size * 0.020f, size * 0.008f)
        drawBranch(cx - size * 0.12f, size * 0.44f, cx - size * 0.24f, size * 0.29f, size * 0.014f, size * 0.006f)
        drawBranch(cx + size * 0.11f, size * 0.42f, cx + size * 0.24f, size * 0.26f, size * 0.014f, size * 0.006f)

        // Draw dense layered organic leaf clusters (back-to-front shaded underside -> sunlit crown).
        data class Cluster(val x: Float, val y: Float, val r: Float, val sun: Float)
        val clusters = listOf(
            // Lower shaded canopy pockets
            Cluster(0.30f, 0.47f, 0.16f, 0.18f),
            Cluster(0.50f, 0.46f, 0.17f, 0.22f),
            Cluster(0.70f, 0.46f, 0.16f, 0.20f),
            Cluster(0.22f, 0.38f, 0.14f, 0.30f),
            Cluster(0.78f, 0.37f, 0.14f, 0.28f),
            // Mid lush volume
            Cluster(0.34f, 0.36f, 0.17f, 0.48f),
            Cluster(0.52f, 0.34f, 0.18f, 0.52f),
            Cluster(0.67f, 0.34f, 0.16f, 0.50f),
            Cluster(0.28f, 0.27f, 0.14f, 0.65f),
            Cluster(0.73f, 0.27f, 0.14f, 0.62f),
            // Upper sunlit crown
            Cluster(0.41f, 0.23f, 0.15f, 0.78f),
            Cluster(0.59f, 0.22f, 0.15f, 0.80f),
            Cluster(0.49f, 0.16f, 0.13f, 0.94f),
            Cluster(0.36f, 0.17f, 0.10f, 0.86f),
            Cluster(0.63f, 0.17f, 0.10f, 0.88f)
        )

        var seed = 0
        for (cl in clusters) {
            seed++
            val clx = cl.x * size
            val cly = cl.y * size
            val clr = cl.r * size
            val subLeaves = 22
            for (k in 0 until subLeaves) {
                val h1 = hash2(seed * 31 + k * 7, k * 19 + 11)
                val h2 = hash2(seed * 43 + k * 13, k * 23 + 3)
                val h3 = hash2(seed * 53 + k * 17, k * 29 + 7)
                val ang = h1 * 6.2831853f
                val dist = kotlin.math.sqrt(h2) * clr * 0.88f
                val lx = clx + kotlin.math.cos(ang) * dist
                val ly = cly + kotlin.math.sin(ang) * dist * 0.82f
                val lr = clr * (0.20f + h3 * 0.22f)

                val minX = (lx - lr - 1).toInt()
                val maxX = (lx + lr + 1).toInt()
                val minY = (ly - lr - 1).toInt()
                val maxY = (ly + lr + 1).toInt()
                val tone = (cl.sun * 0.75f + (1f - ly / size) * 0.35f + (h3 - 0.5f) * 0.18f).coerceIn(0.12f, 1.0f)

                for (py in minY..maxY) {
                    for (px in minX..maxX) {
                        val dx = (px - lx) / lr
                        val dy = (py - ly) / lr
                        val jitter = hash2((px * 3 + seed) and 0x7FFF, (py * 5 + k) and 0x7FFF) * 0.28f
                        if (dx * dx + dy * dy + jitter <= 1.05f) {
                            val r = lerp(24f, 92f, tone).toInt()
                            val g = lerp(58f, 152f, tone).toInt()
                            val b = lerp(18f, 52f, tone).toInt()
                            setPx(px, py, r, g, b, 255, 0.55f + tone * 0.42f)
                        }
                    }
                }
            }
        }

        val albedoBuf = allocRgba(size, size)
        for (i in 0 until size * size) {
            val argb = pixels[i]
            val a = (argb ushr 24) and 0xFF
            val r = (argb ushr 16) and 0xFF
            val g = (argb ushr 8) and 0xFF
            val b = argb and 0xFF
            albedoBuf.put(r.toByte())
            albedoBuf.put(g.toByte())
            albedoBuf.put(b.toByte())
            albedoBuf.put(a.toByte())
        }
        albedoBuf.flip()

        val normalBuf = buildNormalMap(heights, size, strength = 2.6f)
        return PbrTextureSet(
            albedo = uploadTexture(engine, size, size, albedoBuf, Texture.InternalFormat.SRGB8_A8),
            normal = uploadTexture(engine, size, size, normalBuf, Texture.InternalFormat.RGBA8)
        )
    }

    private fun buildNormalMap(heights: FloatArray, size: Int, strength: Float): ByteBuffer {
        val out = allocRgba(size, size)
        for (y in 0 until size) {
            val yUp = (y - 1 + size) % size
            val yDn = (y + 1) % size
            for (x in 0 until size) {
                val xL = (x - 1 + size) % size
                val xR = (x + 1) % size
                val dx = (heights[y * size + xR] - heights[y * size + xL]) * strength
                val dy = (heights[yDn * size + x] - heights[yUp * size + x]) * strength
                var nx = -dx
                var ny = -dy
                var nz = 1.0f
                val invLen = 1.0f / sqrt(nx * nx + ny * ny + nz * nz)
                nx *= invLen
                ny *= invLen
                nz *= invLen
                putRgba(out, nx * 0.5f + 0.5f, ny * 0.5f + 0.5f, nz * 0.5f + 0.5f)
            }
        }
        out.flip()
        return out
    }

    private fun uploadTexture(
        engine: Engine,
        width: Int,
        height: Int,
        pixels: ByteBuffer,
        internalFormat: Texture.InternalFormat
    ): Texture {
        val tex = Texture.Builder()
            .width(width)
            .height(height)
            .levels(0xFF)
            .sampler(Texture.Sampler.SAMPLER_2D)
            .format(internalFormat)
            .usage(Texture.Usage.DEFAULT or Texture.Usage.GEN_MIPMAPPABLE)
            .build(engine)
        tex.setImage(
            engine,
            0,
            Texture.PixelBufferDescriptor(pixels, Texture.Format.RGBA, Texture.Type.UBYTE)
        )
        tex.generateMipmaps(engine)
        return tex
    }

    private fun allocRgba(w: Int, h: Int): ByteBuffer =
        ByteBuffer.allocateDirect(w * h * 4).order(ByteOrder.nativeOrder())

    private fun putRgba(buf: ByteBuffer, r: Float, g: Float, b: Float) {
        buf.put((r.coerceIn(0f, 1f) * 255f).toInt().toByte())
        buf.put((g.coerceIn(0f, 1f) * 255f).toInt().toByte())
        buf.put((b.coerceIn(0f, 1f) * 255f).toInt().toByte())
        buf.put(0xFF.toByte())
    }

    private fun gaussian(x: Float, center: Float, width: Float): Float {
        val d = (x - center) / width
        return exp(-d * d)
    }

    private fun lerp(a: Float, b: Float, t: Float): Float = a + (b - a) * t

    private fun hash2(ix: Int, iy: Int): Float {
        var n = ix * 374761393 + iy * 668265263
        n = (n xor (n ushr 13)) * 1274126177
        n = n xor (n ushr 16)
        return (n and 0x7FFFFFFF).toFloat() / 2147483647.0f
    }

    private fun tileNoise(u: Float, v: Float, period: Int): Float {
        val x = u * period
        val y = v * period
        val ix0 = floor(x).toInt()
        val iy0 = floor(y).toInt()
        val fx = x - ix0
        val fy = y - iy0
        val ux = fx * fx * (3f - 2f * fx)
        val uy = fy * fy * (3f - 2f * fy)
        val x0 = ((ix0 % period) + period) % period
        val y0 = ((iy0 % period) + period) % period
        val x1 = (x0 + 1) % period
        val y1 = (y0 + 1) % period
        val a = hash2(x0, y0)
        val b = hash2(x1, y0)
        val c = hash2(x0, y1)
        val d = hash2(x1, y1)
        return lerp(lerp(a, b, ux), lerp(c, d, ux), uy)
    }
}
