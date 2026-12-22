package com.insight.truckbrasil.render

import android.content.Context
import android.util.Log
import com.google.android.filament.Engine
import com.google.android.filament.IndirectLight
import com.google.android.filament.Skybox
import com.google.android.filament.Texture
import com.google.android.filament.utils.HDRLoader
import com.google.android.filament.utils.IBLPrefilterContext
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.min
import kotlin.math.pow
import kotlin.math.sin
import kotlin.math.sqrt

enum class TimeOfDay(val label: String) {
    DAY("Dia"),
    SUNSET("Tarde"),
    NIGHT("Noite");

    fun next(): TimeOfDay = when (this) {
        DAY -> SUNSET
        SUNSET -> NIGHT
        NIGHT -> DAY
    }

    companion object {
        fun fromName(name: String?): TimeOfDay =
            entries.firstOrNull { it.name == name } ?: DAY
    }
}

data class LightingConfig(
    val sunDirection: FloatArray,
    val sunColor: FloatArray,
    val sunIntensity: Float,
    val iblIntensity: Float,
    val irradianceRgb: FloatArray,
    val skyboxIntensity: Float,
    val exposureAperture: Float,
    val exposureShutter: Float,
    val exposureIso: Float,
    val fogColor: FloatArray,
    val fogDensity: Float,
    val fogDistance: Float,
    val fogMaxOpacity: Float,
    val bloomEnabled: Boolean,
    val bloomStrength: Float,
    val headlightsOn: Boolean
)

class SceneEnvironment(
    val timeOfDay: TimeOfDay,
    val skybox: Skybox,
    val indirectLight: IndirectLight,
    private val skyboxCubemap: Texture,
    private val reflectionsCubemap: Texture,
    val config: LightingConfig
) {
    fun destroy(engine: Engine) {
        engine.destroyIndirectLight(indirectLight)
        engine.destroySkybox(skybox)
        engine.destroyTexture(reflectionsCubemap)
        engine.destroyTexture(skyboxCubemap)
    }
}

/**
 * Generates procedural equirectangular sky panoramas with sun/moon disc, atmospheric scattering
 * gradient, and multi-octave clouds, then converts & prefilters them on the GPU via Filament's
 * [IBLPrefilterContext] for realistic skybox & metallic/clearcoat reflections.
 */
object EnvironmentFactory {

    private const val TAG = "TruckBrasilEnv"
    private const val EQUIRECT_WIDTH = 512
    private const val EQUIRECT_HEIGHT = 256

    private fun hdriAssetPath(timeOfDay: TimeOfDay): String = when (timeOfDay) {
        TimeOfDay.DAY -> "env/day.hdr"
        TimeOfDay.SUNSET -> "env/sunset.hdr"
        TimeOfDay.NIGHT -> "env/night.hdr"
    }

    fun configFor(timeOfDay: TimeOfDay): LightingConfig = when (timeOfDay) {
        TimeOfDay.DAY -> LightingConfig(
            sunDirection = normalize(0.42f, -0.76f, 0.49f),
            sunColor = floatArrayOf(1.0f, 0.96f, 0.90f),
            sunIntensity = 110_000f,
            iblIntensity = 24_000f,
            irradianceRgb = floatArrayOf(0.76f, 0.84f, 0.96f),
            skyboxIntensity = 26_000f,
            exposureAperture = 16.0f,
            exposureShutter = 1.0f / 125.0f,
            exposureIso = 100.0f,
            fogColor = floatArrayOf(0.62f, 0.74f, 0.88f),
            fogDensity = 0.0020f,
            fogDistance = 50.0f,
            fogMaxOpacity = 0.62f,
            bloomEnabled = false,
            bloomStrength = 0.08f,
            headlightsOn = false
        )

        TimeOfDay.SUNSET -> LightingConfig(
            sunDirection = normalize(0.72f, -0.20f, 0.66f),
            sunColor = floatArrayOf(1.0f, 0.60f, 0.30f),
            sunIntensity = 72_000f,
            iblIntensity = 18_000f,
            irradianceRgb = floatArrayOf(0.88f, 0.56f, 0.38f),
            skyboxIntensity = 22_000f,
            exposureAperture = 11.0f,
            exposureShutter = 1.0f / 125.0f,
            exposureIso = 100.0f,
            fogColor = floatArrayOf(0.82f, 0.50f, 0.34f),
            fogDensity = 0.0030f,
            fogDistance = 32.0f,
            fogMaxOpacity = 0.74f,
            bloomEnabled = true,
            bloomStrength = 0.14f,
            headlightsOn = true
        )

        TimeOfDay.NIGHT -> LightingConfig(
            sunDirection = normalize(-0.40f, -0.62f, 0.67f),
            sunColor = floatArrayOf(0.50f, 0.64f, 0.94f),
            sunIntensity = 3_800f,
            iblIntensity = 2_800f,
            irradianceRgb = floatArrayOf(0.14f, 0.20f, 0.36f),
            skyboxIntensity = 2_600f,
            exposureAperture = 16.0f,
            exposureShutter = 1.0f / 125.0f,
            exposureIso = 100.0f,
            fogColor = floatArrayOf(0.025f, 0.04f, 0.085f),
            fogDensity = 0.0038f,
            fogDistance = 26.0f,
            fogMaxOpacity = 0.80f,
            bloomEnabled = true,
            bloomStrength = 0.16f,
            headlightsOn = true
        )
    }

    fun buildEnvironment(context: Context, engine: Engine, timeOfDay: TimeOfDay): SceneEnvironment {
        val cfg = configFor(timeOfDay)
        val equirectTexture = loadRealHdri(context, engine, timeOfDay)
            ?: createProceduralEquirectTexture(engine, timeOfDay, cfg)

        val prefilterContext = IBLPrefilterContext(engine)
        val equirectToCube = IBLPrefilterContext.EquirectangularToCubemap(prefilterContext)
        val specularFilter = IBLPrefilterContext.SpecularFilter(prefilterContext)

        val skyboxCubemap = equirectToCube.run(equirectTexture)
        val reflectionsCubemap = specularFilter.run(skyboxCubemap)

        specularFilter.destroy()
        equirectToCube.destroy()
        prefilterContext.destroy()
        engine.destroyTexture(equirectTexture)

        val skybox = Skybox.Builder()
            .environment(skyboxCubemap)
            .intensity(cfg.skyboxIntensity)
            .build(engine)

        val indirectLight = IndirectLight.Builder()
            .reflections(reflectionsCubemap)
            .irradiance(1, cfg.irradianceRgb)
            .intensity(cfg.iblIntensity)
            .build(engine)

        return SceneEnvironment(
            timeOfDay = timeOfDay,
            skybox = skybox,
            indirectLight = indirectLight,
            skyboxCubemap = skyboxCubemap,
            reflectionsCubemap = reflectionsCubemap,
            config = cfg
        )
    }

    private fun loadRealHdri(context: Context, engine: Engine, timeOfDay: TimeOfDay): Texture? {
        val path = hdriAssetPath(timeOfDay)
        return runCatching {
            val bytes = context.assets.open(path).use { it.readBytes() }
            val buffer = ByteBuffer.allocateDirect(bytes.size).order(ByteOrder.nativeOrder())
            buffer.put(bytes)
            buffer.flip()
            val texture = HDRLoader.createTexture(engine, buffer, HDRLoader.Options())
            if (texture != null) {
                Log.i(TAG, "Loaded photographic Poly Haven HDRI: $path (${bytes.size / 1024} KB)")
            }
            texture
        }.onFailure { err ->
            Log.w(TAG, "Failed to load HDRI $path, using procedural sky fallback", err)
        }.getOrNull()
    }

    private fun createProceduralEquirectTexture(
        engine: Engine,
        timeOfDay: TimeOfDay,
        cfg: LightingConfig
    ): Texture {
        val equirectPixels = generateEquirectangularSky(timeOfDay, cfg)
        val equirectTexture = Texture.Builder()
            .width(EQUIRECT_WIDTH)
            .height(EQUIRECT_HEIGHT)
            .levels(0xFF)
            .sampler(Texture.Sampler.SAMPLER_2D)
            .format(Texture.InternalFormat.SRGB8_A8)
            .usage(Texture.Usage.DEFAULT or Texture.Usage.GEN_MIPMAPPABLE)
            .build(engine)
        equirectTexture.setImage(
            engine,
            0,
            Texture.PixelBufferDescriptor(equirectPixels, Texture.Format.RGBA, Texture.Type.UBYTE)
        )
        equirectTexture.generateMipmaps(engine)
        return equirectTexture
    }

    private fun generateEquirectangularSky(timeOfDay: TimeOfDay, cfg: LightingConfig): ByteBuffer {
        val buffer = ByteBuffer.allocateDirect(EQUIRECT_WIDTH * EQUIRECT_HEIGHT * 4)
            .order(ByteOrder.nativeOrder())

        // Point TOWARD the sun/moon disc (opposite of directional light travel vector).
        val sunX = -cfg.sunDirection[0]
        val sunY = -cfg.sunDirection[1]
        val sunZ = -cfg.sunDirection[2]

        for (y in 0 until EQUIRECT_HEIGHT) {
            val v = (y + 0.5f) / EQUIRECT_HEIGHT
            val theta = v * PI.toFloat() // 0 = zenith, pi = nadir
            val sinT = sin(theta)
            val cosT = cos(theta)

            for (x in 0 until EQUIRECT_WIDTH) {
                val u = (x + 0.5f) / EQUIRECT_WIDTH
                val phi = (u - 0.5f) * (2.0f * PI.toFloat())
                val dx = sinT * cos(phi)
                val dy = cosT
                val dz = sinT * sin(phi)

                val sunDot = max(0f, dx * sunX + dy * sunY + dz * sunZ)

                var r: Float
                var g: Float
                var b: Float

                if (dy >= 0f) {
                    val h = dy.pow(0.55f)
                    when (timeOfDay) {
                        TimeOfDay.DAY -> {
                            r = lerp(0.76f, 0.20f, h)
                            g = lerp(0.84f, 0.48f, h)
                            b = lerp(0.95f, 0.88f, h)
                            // Soft horizon haze & sun Mie glow.
                            val mie = sunDot.pow(8f) * 0.35f
                            val disc = smoothstep(0.9965f, 0.9992f, sunDot) * 1.4f
                            r += mie * 1.0f + disc
                            g += mie * 0.92f + disc * 0.95f
                            b += mie * 0.72f + disc * 0.82f
                            // Procedural fair-weather clouds.
                            val cloudCoordX = dx / (dy + 0.22f) * 1.35f + 3.1f
                            val cloudCoordZ = dz / (dy + 0.22f) * 1.35f + 1.7f
                            val cloudDensity = smoothstep(0.48f, 0.78f, fbm(cloudCoordX, cloudCoordZ))
                            val cloudAlpha = cloudDensity * smoothstep(0.02f, 0.28f, dy) * 0.82f
                            val cloudBright = 0.88f + 0.12f * sunDot
                            r = lerp(r, cloudBright * 0.98f, cloudAlpha)
                            g = lerp(g, cloudBright * 0.98f, cloudAlpha)
                            b = lerp(b, cloudBright * 1.00f, cloudAlpha)
                        }

                        TimeOfDay.SUNSET -> {
                            r = lerp(0.95f, 0.18f, h)
                            g = lerp(0.48f, 0.24f, h)
                            b = lerp(0.24f, 0.48f, h)
                            val mie = sunDot.pow(5f) * 0.65f
                            val disc = smoothstep(0.994f, 0.9985f, sunDot) * 1.5f
                            r += mie * 1.0f + disc
                            g += mie * 0.56f + disc * 0.70f
                            b += mie * 0.20f + disc * 0.30f
                            // Warm sunset-lit clouds.
                            val cloudCoordX = dx / (dy + 0.20f) * 1.25f + 5.2f
                            val cloudCoordZ = dz / (dy + 0.20f) * 1.25f + 2.4f
                            val cloudDensity = smoothstep(0.45f, 0.76f, fbm(cloudCoordX, cloudCoordZ))
                            val cloudAlpha = cloudDensity * smoothstep(0.02f, 0.24f, dy) * 0.72f
                            r = lerp(r, lerp(0.46f, 1.0f, sunDot.pow(1.4f)), cloudAlpha)
                            g = lerp(g, lerp(0.30f, 0.62f, sunDot.pow(1.4f)), cloudAlpha)
                            b = lerp(b, lerp(0.36f, 0.36f, sunDot.pow(1.4f)), cloudAlpha)
                        }

                        TimeOfDay.NIGHT -> {
                            r = lerp(0.08f, 0.015f, h)
                            g = lerp(0.11f, 0.025f, h)
                            b = lerp(0.18f, 0.065f, h)
                            val moonGlow = sunDot.pow(16f) * 0.32f
                            val moonDisc = smoothstep(0.9975f, 0.9994f, sunDot) * 0.85f
                            r += moonGlow * 0.7f + moonDisc * 0.9f
                            g += moonGlow * 0.8f + moonDisc * 0.94f
                            b += moonGlow * 1.0f + moonDisc * 1.0f
                            // Subtle crisp starfield.
                            val starHash = hash2(x * 13 + 7, y * 17 + 3)
                            if (starHash > 0.9965f && dy > 0.08f) {
                                val brightness = (starHash - 0.9965f) / 0.0035f
                                r += brightness * 0.85f
                                g += brightness * 0.90f
                                b += brightness * 1.0f
                            }
                        }
                    }
                } else {
                    // Ground hemisphere bounce light for believable reflections on undersides/chrome.
                    val gBlend = (-dy).coerceIn(0f, 1f).pow(0.6f)
                    when (timeOfDay) {
                        TimeOfDay.DAY -> {
                            r = lerp(0.55f, 0.19f, gBlend)
                            g = lerp(0.60f, 0.25f, gBlend)
                            b = lerp(0.62f, 0.15f, gBlend)
                        }
                        TimeOfDay.SUNSET -> {
                            r = lerp(0.62f, 0.16f, gBlend)
                            g = lerp(0.36f, 0.14f, gBlend)
                            b = lerp(0.22f, 0.10f, gBlend)
                        }
                        TimeOfDay.NIGHT -> {
                            r = lerp(0.06f, 0.02f, gBlend)
                            g = lerp(0.07f, 0.02f, gBlend)
                            b = lerp(0.10f, 0.03f, gBlend)
                        }
                    }
                }

                buffer.put((r.coerceIn(0f, 1f) * 255f).toInt().toByte())
                buffer.put((g.coerceIn(0f, 1f) * 255f).toInt().toByte())
                buffer.put((b.coerceIn(0f, 1f) * 255f).toInt().toByte())
                buffer.put(0xFF.toByte())
            }
        }
        buffer.flip()
        return buffer
    }

    private fun normalize(x: Float, y: Float, z: Float): FloatArray {
        val len = sqrt(x * x + y * y + z * z)
        return floatArrayOf(x / len, y / len, z / len)
    }

    private fun lerp(a: Float, b: Float, t: Float): Float = a + (b - a) * t

    private fun smoothstep(edge0: Float, edge1: Float, x: Float): Float {
        val t = ((x - edge0) / (edge1 - edge0)).coerceIn(0f, 1f)
        return t * t * (3f - 2f * t)
    }

    private fun hash2(ix: Int, iy: Int): Float {
        var n = ix * 374761393 + iy * 668265263
        n = (n xor (n ushr 13)) * 1274126177
        n = n xor (n ushr 16)
        return (n and 0x7FFFFFFF).toFloat() / 2147483647.0f
    }

    private fun valueNoise(x: Float, y: Float): Float {
        val ix = kotlin.math.floor(x).toInt()
        val iy = kotlin.math.floor(y).toInt()
        val fx = x - ix
        val fy = y - iy
        val ux = fx * fx * (3f - 2f * fx)
        val uy = fy * fy * (3f - 2f * fy)
        val a = hash2(ix, iy)
        val b = hash2(ix + 1, iy)
        val c = hash2(ix, iy + 1)
        val d = hash2(ix + 1, iy + 1)
        return lerp(lerp(a, b, ux), lerp(c, d, ux), uy)
    }

    private fun fbm(x: Float, y: Float): Float {
        var sum = 0f
        var amp = 0.5f
        var freq = 1f
        for (i in 0 until 4) {
            sum += amp * valueNoise(x * freq, y * freq)
            freq *= 2.05f
            amp *= 0.5f
        }
        return min(1f, sum)
    }
}
