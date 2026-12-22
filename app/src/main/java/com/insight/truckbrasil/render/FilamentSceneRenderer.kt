package com.insight.truckbrasil.render

import android.content.Context
import android.view.Choreographer
import android.view.Surface
import android.view.SurfaceView
import com.google.android.filament.Camera
import com.google.android.filament.ColorGrading
import com.google.android.filament.Engine
import com.google.android.filament.EntityManager
import com.google.android.filament.LightManager
import com.google.android.filament.MaterialInstance
import com.google.android.filament.RenderableManager
import com.google.android.filament.Renderer
import com.google.android.filament.Scene
import com.google.android.filament.SwapChain
import com.google.android.filament.TextureSampler
import com.google.android.filament.ToneMapper
import com.google.android.filament.View
import com.google.android.filament.Viewport
import com.google.android.filament.android.DisplayHelper
import com.google.android.filament.android.UiHelper
import com.google.android.filament.gltfio.MaterialProvider
import com.google.android.filament.gltfio.UbershaderProvider
import com.google.android.filament.utils.Utils
import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.NativeSimBridge
import com.insight.truckbrasil.sim.TelemetrySnapshot
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.exp
import kotlin.math.sin

/**
 * Realistic Google Filament PBR renderer (Vulkan with automatic OpenGL ES 3.0 fallback).
 *
 * Features:
 * - GPU-prefiltered equirectangular skybox & IBL metallic/clearcoat reflections
 * - Procedural tiled PBR texture sets (albedo + normal + metallic-roughness) with 8x anisotropy
 * - ACES tone mapping, 3-cascade shadow maps, atmospheric horizon fog, and subtle bloom
 * - Day / Sunset / Night lighting cycle with live SPOT headlight beams
 * - Automatic `gltfio` `.glb` truck loading with high-detail clearcoat PBR 6x4 fallback
 */
class FilamentSceneRenderer(
    context: Context,
    private val simBridge: NativeSimBridge,
    private val onHudUpdate: (TelemetrySnapshot, Int) -> Unit
) {

    private val appContext: Context = context.applicationContext

    companion object {
        init {
            Utils.init()
        }
    }

    private val uiHelper = UiHelper(UiHelper.ContextErrorPolicy.DONT_CHECK)
    private val displayHelper = DisplayHelper(context)
    private val choreographer = Choreographer.getInstance()

    private val engine: Engine = Engine.create()
    private val renderer: Renderer = engine.createRenderer()
    private val scene: Scene = engine.createScene()
    private val view: View = engine.createView()
    private val cameraEntity: Int = EntityManager.get().create()
    private val camera: Camera = engine.createCamera(cameraEntity)
    private val materialProvider: UbershaderProvider = UbershaderProvider(engine)
    private val gltfTruckLoader = GltfTruckLoader(context, engine, materialProvider)
    private val colorGrading: ColorGrading = ColorGrading.Builder()
        .toneMapper(ToneMapper.ACES())
        .build(engine)

    private var swapChain: SwapChain? = null
    private var isRunning = false
    private var isDestroyed = false

    private var lastFrameNanos = 0L
    private var hudAccumSeconds = 0f
    private var fpsFrames = 0
    private var fpsAccumSeconds = 0f
    private var currentFps = 0
    private var orbitAngle = 0.65f
    private var chaseCamInitialized = false
    private var smoothEyeX = 0.0
    private var smoothEyeY = 4.0
    private var smoothEyeZ = -10.5

    @Volatile
    var cameraMode: CameraMode = CameraMode.CHASE

    @Volatile
    private var pendingTimeOfDay: TimeOfDay? = null
    private var currentEnvironment: SceneEnvironment? = null
    private var activeTimeOfDay: TimeOfDay = TimeOfDay.DAY

    // Preallocated math buffers (zero per-frame allocations).
    private val transformMatrix = FloatArray(16)
    private val gltfLocalMatrix = FloatArray(16)
    private val rotatedForward = FloatArray(3)
    private val rotatedUp = FloatArray(3)
    private val rotatedLeft = FloatArray(3)

    // Filament entities & resources for cleanup.
    private val createdEntities = mutableListOf<Int>()
    private val createdMeshes = mutableListOf<MeshBuffers>()
    private val createdMaterials = mutableListOf<MaterialInstance>()
    private val createdTextureSets = mutableListOf<PbrTextureSet>()
    private val tiledSampler: TextureSampler = ProceduralTextureFactory.createTiledSampler(anisotropy = 8.0f)
    private val clampSampler: TextureSampler = TextureSampler(
        TextureSampler.MinFilter.LINEAR_MIPMAP_LINEAR,
        TextureSampler.MagFilter.LINEAR,
        TextureSampler.WrapMode.CLAMP_TO_EDGE
    )

    private var asphaltTextures: PbrTextureSet? = null
    private var grassTextures: PbrTextureSet? = null
    private var tireTextures: PbrTextureSet? = null
    private var treeTextures: PbrTextureSet? = null

    private var chassisEntity = 0
    private val wheelEntities = IntArray(6)
    private var trailerEntity = 0
    private val trailerWheelEntities = IntArray(6)
    private var customTruckAsset: LoadedTruckAsset? = null
    private var sunEntity = 0
    private var headlightLeftEntity = 0
    private var headlightRightEntity = 0

    private var headlightMaterial: MaterialInstance? = null
    private var brakeLightMaterial: MaterialInstance? = null
    private var clearanceLightMaterial: MaterialInstance? = null
    private var lastBrakeActive = false

    private val frameCallback = object : Choreographer.FrameCallback {
        override fun doFrame(frameTimeNanos: Long) {
            if (!isRunning || isDestroyed) return
            choreographer.postFrameCallback(this)

            pendingTimeOfDay?.let { mode ->
                pendingTimeOfDay = null
                applyEnvironment(mode)
            }

            val dt = if (lastFrameNanos == 0L) {
                1f / 60f
            } else {
                ((frameTimeNanos - lastFrameNanos) / 1_000_000_000.0).toFloat().coerceIn(0f, 0.05f)
            }
            lastFrameNanos = frameTimeNanos

            simBridge.step(dt)
            syncTransformsFromSim()
            updateHeadlightsAndSignals()
            updateCamera(dt)

            val sc = swapChain ?: return
            if (renderer.beginFrame(sc, frameTimeNanos)) {
                renderer.render(view)
                renderer.endFrame()
            }

            fpsFrames++
            fpsAccumSeconds += dt
            if (fpsAccumSeconds >= 0.5f) {
                currentFps = (fpsFrames / fpsAccumSeconds).toInt()
                fpsFrames = 0
                fpsAccumSeconds = 0f
            }

            hudAccumSeconds += dt
            if (hudAccumSeconds >= 0.066f) { // ~15 Hz HUD update keeps Compose lightweight
                hudAccumSeconds = 0f
                onHudUpdate(simBridge.readTelemetry(), currentFps)
            }
        }
    }

    init {
        configureView()
        createLights()
        applyEnvironment(TimeOfDay.DAY)
        buildTextures()
        buildEnvironment()
        buildTruckOrLoadGltf()
    }

    fun setTimeOfDay(timeOfDay: TimeOfDay) {
        if (timeOfDay == activeTimeOfDay && pendingTimeOfDay == null) return
        pendingTimeOfDay = timeOfDay
    }

    fun attachTo(surfaceView: SurfaceView) {
        uiHelper.renderCallback = object : UiHelper.RendererCallback {
            override fun onNativeWindowChanged(surface: Surface) {
                swapChain?.let { engine.destroySwapChain(it) }
                swapChain = engine.createSwapChain(surface)
                displayHelper.attach(renderer, surfaceView.display)
            }

            override fun onDetachedFromSurface() {
                displayHelper.detach()
                swapChain?.let {
                    engine.destroySwapChain(it)
                    swapChain = null
                }
            }

            override fun onResized(width: Int, height: Int) {
                if (width <= 0 || height <= 0) return
                view.viewport = Viewport(0, 0, width, height)
                val aspect = width.toDouble() / height.toDouble()
                camera.setProjection(52.0, aspect, 0.25, 1400.0, Camera.Fov.VERTICAL)
            }
        }
        uiHelper.attachTo(surfaceView)
    }

    fun resume() {
        if (isDestroyed || isRunning) return
        isRunning = true
        lastFrameNanos = 0L
        choreographer.postFrameCallback(frameCallback)
    }

    fun pause() {
        isRunning = false
        choreographer.removeFrameCallback(frameCallback)
    }

    fun destroy() {
        if (isDestroyed) return
        pause()
        isDestroyed = true
        uiHelper.detach()
        displayHelper.detach()

        swapChain?.let {
            engine.destroySwapChain(it)
            swapChain = null
        }

        gltfTruckLoader.destroy(scene)

        createdEntities.forEach {
            scene.remove(it)
            engine.destroyEntity(it)
            EntityManager.get().destroy(it)
        }
        intArrayOf(sunEntity, headlightLeftEntity, headlightRightEntity).forEach { entity ->
            if (entity != 0) {
                scene.remove(entity)
                engine.destroyEntity(entity)
                EntityManager.get().destroy(entity)
            }
        }
        createdMaterials.forEach { engine.destroyMaterialInstance(it) }
        createdMeshes.forEach { it.destroy(engine) }
        createdTextureSets.forEach { it.destroy(engine) }
        currentEnvironment?.destroy(engine)
        currentEnvironment = null
        materialProvider.destroy()
        engine.destroyColorGrading(colorGrading)

        engine.destroyView(view)
        engine.destroyScene(scene)
        engine.destroyRenderer(renderer)
        engine.destroyCameraComponent(cameraEntity)
        EntityManager.get().destroy(cameraEntity)
        engine.destroy()
    }

    private fun configureView() {
        view.camera = camera
        view.scene = scene
        view.isPostProcessingEnabled = true
        view.antiAliasing = View.AntiAliasing.FXAA
        view.colorGrading = colorGrading

        // Dynamic resolution scaling keeps mid-range GPUs (e.g. Adreno 610) close to 60 FPS.
        val dynRes = View.DynamicResolutionOptions().apply {
            enabled = true
            minScale = 0.68f
            maxScale = 0.85f
            homogeneousScaling = true
            quality = View.QualityLevel.MEDIUM
        }
        view.setDynamicResolutionOptions(dynRes)
    }

    private fun createLights() {
        sunEntity = EntityManager.get().create()
        val shadowOptions = LightManager.ShadowOptions().apply {
            mapSize = 1024
            shadowCascades = 2
            shadowFar = 90.0f
            constantBias = 0.001f
            normalBias = 1.0f
        }
        LightManager.Builder(LightManager.Type.DIRECTIONAL)
            .color(1.0f, 0.96f, 0.90f)
            .intensity(115_000f)
            .direction(0.42f, -0.76f, 0.49f)
            .castShadows(true)
            .shadowOptions(shadowOptions)
            .build(engine, sunEntity)
        scene.addEntity(sunEntity)

        // Real SPOT headlights dynamically updated from truck chassis pose at sunset/night.
        headlightLeftEntity = createHeadlightSpot()
        headlightRightEntity = createHeadlightSpot()
        scene.addEntity(headlightLeftEntity)
        scene.addEntity(headlightRightEntity)
    }

    private fun createHeadlightSpot(): Int {
        val entity = EntityManager.get().create()
        LightManager.Builder(LightManager.Type.SPOT)
            .color(1.0f, 0.93f, 0.78f)
            .intensity(0f)
            .falloff(95.0f)
            .spotLightCone((18.0 * PI / 180.0).toFloat(), (38.0 * PI / 180.0).toFloat())
            .position(0f, 1.5f, 3.5f)
            .direction(0f, -0.14f, 1f)
            .castShadows(false)
            .build(engine, entity)
        return entity
    }

    private fun applyEnvironment(mode: TimeOfDay) {
        activeTimeOfDay = mode
        val previous = currentEnvironment
        val next = EnvironmentFactory.buildEnvironment(appContext, engine, mode)
        currentEnvironment = next
        scene.skybox = next.skybox
        scene.indirectLight = next.indirectLight
        previous?.destroy(engine)

        val cfg = next.config
        val lm = engine.lightManager
        val sunInst = lm.getInstance(sunEntity)
        if (sunInst != 0) {
            lm.setDirection(sunInst, cfg.sunDirection[0], cfg.sunDirection[1], cfg.sunDirection[2])
            lm.setColor(sunInst, cfg.sunColor[0], cfg.sunColor[1], cfg.sunColor[2])
            lm.setIntensity(sunInst, cfg.sunIntensity)
        }

        camera.setExposure(cfg.exposureAperture, cfg.exposureShutter, cfg.exposureIso)

        val fog = View.FogOptions().apply {
            enabled = true
            distance = cfg.fogDistance
            cutOffDistance = 1200.0f
            maximumOpacity = cfg.fogMaxOpacity
            density = cfg.fogDensity
            color[0] = cfg.fogColor[0]
            color[1] = cfg.fogColor[1]
            color[2] = cfg.fogColor[2]
            fogColorFromIbl = false
        }
        view.setFogOptions(fog)

        val bloom = View.BloomOptions().apply {
            enabled = cfg.bloomEnabled
            strength = cfg.bloomStrength
            resolution = 120
            levels = 3
            threshold = true
            highlight = 12.0f
        }
        view.setBloomOptions(bloom)

        val headIntensity = when (mode) {
            TimeOfDay.DAY -> 0f
            TimeOfDay.SUNSET -> 220_000f
            TimeOfDay.NIGHT -> 4_800_000f
        }
        val leftInst = lm.getInstance(headlightLeftEntity)
        val rightInst = lm.getInstance(headlightRightEntity)
        if (leftInst != 0) lm.setIntensity(leftInst, headIntensity)
        if (rightInst != 0) lm.setIntensity(rightInst, headIntensity)

        setEmissiveStrength(headlightMaterial, if (cfg.headlightsOn) 24f else 0.4f)
        setEmissiveStrength(clearanceLightMaterial, if (cfg.headlightsOn) 16f else 1.2f)
    }

    private fun buildTextures() {
        asphaltTextures = (
            ProceduralTextureFactory.loadPbrTextureSetFromAssets(appContext, engine, "asphalt")
                ?: ProceduralTextureFactory.createAsphaltSet(engine, size = 512)
            ).also { createdTextureSets.add(it) }

        grassTextures = (
            ProceduralTextureFactory.loadPbrTextureSetFromAssets(appContext, engine, "grass")
                ?: ProceduralTextureFactory.createGrassSet(engine, size = 512)
            ).also { createdTextureSets.add(it) }

        tireTextures = ProceduralTextureFactory.createTireTreadSet(engine, size = 256).also {
            createdTextureSets.add(it)
        }

        treeTextures = ProceduralTextureFactory.createTropicalTreeAtlas(engine, size = 512).also {
            createdTextureSets.add(it)
        }
    }

    private fun createPbrMaterial(
        r: Float,
        g: Float,
        b: Float,
        metallic: Float,
        roughness: Float,
        textures: PbrTextureSet? = null,
        clearCoat: Float = 0f,
        clearCoatRoughness: Float = 0.08f,
        emissiveR: Float = 0f,
        emissiveG: Float = 0f,
        emissiveB: Float = 0f,
        emissiveStrength: Float = 0f,
        alphaMask: Boolean = false,
        doubleSided: Boolean = false
    ): MaterialInstance {
        val key = MaterialProvider.MaterialKey().apply {
            unlit = false
            alphaMode = if (alphaMask) 1 else 0 // 0 = OPAQUE, 1 = MASK
            this.doubleSided = doubleSided
            hasBaseColorTexture = textures != null
            baseColorUV = 0
            hasNormalTexture = textures != null
            normalUV = 0
            hasMetallicRoughnessTexture = textures?.metallicRoughness != null
            metallicRoughnessUV = 0
            hasOcclusionTexture = textures?.isArm == true
            aoUV = 0
            hasClearCoat = clearCoat > 0.01f
        }
        val uvMap = IntArray(8) { 0 }
        val instance = requireNotNull(materialProvider.createMaterialInstance(key, uvMap, null, null)) {
            "Failed to create Filament ubershader PBR material"
        }

        instance.setParameter("baseColorFactor", r, g, b, 1.0f)
        instance.setParameter("metallicFactor", metallic)
        instance.setParameter("roughnessFactor", roughness)

        if (alphaMask) {
            instance.setMaskThreshold(0.45f)
        }
        if (doubleSided) {
            instance.setDoubleSided(true)
        }

        val sampler = if (alphaMask) clampSampler else tiledSampler
        if (textures != null) {
            instance.setParameter("baseColorIndex", 0)
            instance.setParameter("baseColorMap", textures.albedo, sampler)
            instance.setParameter("normalIndex", 0)
            instance.setParameter("normalMap", textures.normal, sampler)
            setOptionalFloat(instance, "normalScale", 1.0f)

            val mr = textures.metallicRoughness
            if (mr != null) {
                instance.setParameter("metallicRoughnessIndex", 0)
                instance.setParameter("metallicRoughnessMap", mr, sampler)
                if (textures.isArm) {
                    instance.setParameter("aoIndex", 0)
                    instance.setParameter("occlusionMap", mr, sampler)
                    setOptionalFloat(instance, "aoStrength", 0.85f)
                }
            } else {
                instance.setParameter("metallicRoughnessIndex", -1)
            }
        }

        if (clearCoat > 0.01f) {
            setOptionalFloat(instance, "clearCoatFactor", clearCoat)
            setOptionalFloat(instance, "clearCoatRoughnessFactor", clearCoatRoughness)
        }

        if (emissiveStrength > 0f || emissiveR > 0f || emissiveG > 0f || emissiveB > 0f) {
            if (instance.material.hasParameter("emissiveFactor")) {
                instance.setParameter("emissiveFactor", emissiveR, emissiveG, emissiveB)
            }
            setOptionalFloat(instance, "emissiveStrength", emissiveStrength)
        }

        createdMaterials.add(instance)
        return instance
    }

    private fun setOptionalFloat(instance: MaterialInstance, name: String, value: Float) {
        if (instance.material.hasParameter(name)) {
            instance.setParameter(name, value)
        }
    }

    private fun setEmissiveStrength(instance: MaterialInstance?, strength: Float) {
        if (instance != null && instance.material.hasParameter("emissiveStrength")) {
            instance.setParameter("emissiveStrength", strength)
        }
    }

    private fun spawnBox(
        width: Float,
        height: Float,
        depth: Float,
        material: MaterialInstance,
        x: Float,
        y: Float,
        z: Float,
        parentEntity: Int = 0,
        castShadows: Boolean = true,
        receiveShadows: Boolean = true,
        uvScaleU: Float = 1f,
        uvScaleV: Float = 1f
    ): Int {
        val mesh = ProceduralMeshBuilder.createBox(engine, width, height, depth, uvScaleU, uvScaleV)
        createdMeshes.add(mesh)
        return spawnMesh(mesh, material, x, y, z, parentEntity, castShadows, receiveShadows)
    }

    private fun spawnMesh(
        mesh: MeshBuffers,
        material: MaterialInstance,
        x: Float,
        y: Float,
        z: Float,
        parentEntity: Int = 0,
        castShadows: Boolean = true,
        receiveShadows: Boolean = true
    ): Int {
        val entity = EntityManager.get().create()
        RenderableManager.Builder(1)
            .boundingBox(mesh.boundingBox)
            .material(0, material)
            .geometry(0, RenderableManager.PrimitiveType.TRIANGLES, mesh.vertexBuffer, mesh.indexBuffer, 0, mesh.indexCount)
            .castShadows(castShadows)
            .receiveShadows(receiveShadows)
            .build(engine, entity)

        val tm = engine.transformManager
        tm.create(entity)
        val ti = tm.getInstance(entity)
        val mat = floatArrayOf(
            1f, 0f, 0f, 0f,
            0f, 1f, 0f, 0f,
            0f, 0f, 1f, 0f,
            x, y, z, 1f
        )
        tm.setTransform(ti, mat)

        if (parentEntity != 0) {
            val pi = tm.getInstance(parentEntity)
            if (pi != 0) {
                tm.setParent(ti, pi)
            }
        }

        scene.addEntity(entity)
        createdEntities.add(entity)
        return entity
    }

    private fun buildEnvironment() {
        val grassMat = createPbrMaterial(0.88f, 0.96f, 0.82f, 0.0f, 1.0f, textures = grassTextures)
        val asphaltMat = createPbrMaterial(0.82f, 0.82f, 0.84f, 0.0f, 1.0f, textures = asphaltTextures)
        val dirtShoulderMat = createPbrMaterial(0.42f, 0.30f, 0.19f, 0.0f, 0.94f)
        val yellowLineMat = createPbrMaterial(0.95f, 0.74f, 0.06f, 0.0f, 0.55f)
        val whiteLineMat = createPbrMaterial(0.92f, 0.92f, 0.90f, 0.0f, 0.58f)
        val darkSignMat = createPbrMaterial(0.11f, 0.11f, 0.12f, 0.10f, 0.82f)
        val guardrailMat = createPbrMaterial(0.76f, 0.78f, 0.80f, 0.82f, 0.32f)
        val gantryGreenMat = createPbrMaterial(0.05f, 0.42f, 0.20f, 0.10f, 0.45f)
        val treeMat = createPbrMaterial(
            1.0f, 1.0f, 1.0f, 0.0f, 0.86f,
            textures = treeTextures,
            alphaMask = true,
            doubleSided = true
        )

        // Continuous curved & elevated BR-116 Serra asphalt road (matches Jolt MeshShape identically).
        val asphaltMesh = HighwayMeshBuilder.buildCurvedRibbon(
            engine, latLeft = 5.5f, latRight = -5.5f, yOffset = 0.01f, uScale = 2.0f, vTileMeters = 6.2f, stepS = 6.0f
        ).also { createdMeshes.add(it) }
        spawnMesh(asphaltMesh, asphaltMat, 0f, 0f, 0f, castShadows = false)

        // Dirt/gravel shoulders hugging both edges of the curved highway.
        val shoulderLeft = HighwayMeshBuilder.buildCurvedRibbon(
            engine, latLeft = 7.9f, latRight = 5.5f, yOffset = 0.0f, uScale = 1.0f, vTileMeters = 10.0f, stepS = 6.0f
        ).also { createdMeshes.add(it) }
        val shoulderRight = HighwayMeshBuilder.buildCurvedRibbon(
            engine, latLeft = -5.5f, latRight = -7.9f, yOffset = 0.0f, uScale = 1.0f, vTileMeters = 10.0f, stepS = 6.0f
        ).also { createdMeshes.add(it) }
        spawnMesh(shoulderLeft, dirtShoulderMat, 0f, 0f, 0f, castShadows = false)
        spawnMesh(shoulderRight, dirtShoulderMat, 0f, 0f, 0f, castShadows = false)

        // Rolling Brazilian Serra hillsides rising naturally from both shoulders.
        val hillsMesh = HighwayMeshBuilder.buildSerraHillsides(engine, stepS = 12.0f)
            .also { createdMeshes.add(it) }
        spawnMesh(hillsMesh, grassMat, 0f, 0f, 0f, castShadows = false)

        // Curved white shoulder lines & dashed yellow DNIT centerline.
        val whiteLeft = HighwayMeshBuilder.buildCurvedRibbon(
            engine, latLeft = 5.12f, latRight = 4.94f, yOffset = 0.025f, uScale = 1.0f, vTileMeters = 12.0f, stepS = 6.0f
        ).also { createdMeshes.add(it) }
        val whiteRight = HighwayMeshBuilder.buildCurvedRibbon(
            engine, latLeft = -4.94f, latRight = -5.12f, yOffset = 0.025f, uScale = 1.0f, vTileMeters = 12.0f, stepS = 6.0f
        ).also { createdMeshes.add(it) }
        spawnMesh(whiteLeft, whiteLineMat, 0f, 0f, 0f, castShadows = false)
        spawnMesh(whiteRight, whiteLineMat, 0f, 0f, 0f, castShadows = false)

        val yellowCenter = HighwayMeshBuilder.buildCurvedDashedCenterline(engine, stepS = 10.0f)
            .also { createdMeshes.add(it) }
        spawnMesh(yellowCenter, yellowLineMat, 0f, 0f, 0f, castShadows = false)

        // Launch-zone speed bump ("lombada") matching PhysicsWorld.cpp (z = 28m).
        val bumpYellow = MeshBatcher()
        val bumpDark = MeshBatcher()
        for (s in -3..3) {
            if ((s and 1) == 0) bumpYellow.addBox(1.4f, 0.22f, 2.2f, s * 1.45f, 0.0f, 28.0f)
            else bumpDark.addBox(1.4f, 0.22f, 2.2f, s * 1.45f, 0.0f, 28.0f)
        }
        spawnMesh(bumpYellow.build(engine).also { createdMeshes.add(it) }, yellowLineMat, 0f, 0f, 0f, castShadows = false)
        spawnMesh(bumpDark.build(engine).also { createdMeshes.add(it) }, darkSignMat, 0f, 0f, 0f, castShadows = false)

        // Curved W-beam guardrails + posts along both highway edges (1 draw call).
        val guardrails = HighwayMeshBuilder.buildCurvedGuardrails(engine, stepS = 8.0f)
            .also { createdMeshes.add(it) }
        spawnMesh(guardrails, guardrailMat, 0f, 0f, 0f, castShadows = false)

        // Automatic Brazilian yellow/black chevron curve warning signs along sharp Serra bends.
        val (chevronYellow, chevronBlack) = HighwayMeshBuilder.buildCurveChevrons(engine)
        createdMeshes.add(chevronYellow)
        createdMeshes.add(chevronBlack)
        spawnMesh(chevronYellow, yellowLineMat, 0f, 0f, 0f, castShadows = false)
        spawnMesh(chevronBlack, darkSignMat, 0f, 0f, 0f, castShadows = false)

        // DNIT green overhead highway gantry sign at s = 52m (straight launch approach).
        val gantryZ = 52.0f
        val gantryMetal = MeshBatcher().apply {
            addCylinderY(0.22f, 7.2f, 8.2f, 3.6f, gantryZ, segments = 10)
            addCylinderY(0.22f, 7.2f, -8.2f, 3.6f, gantryZ, segments = 10)
            addBox(16.8f, 0.36f, 0.36f, 0f, 6.85f, gantryZ)
        }
        spawnMesh(gantryMetal.build(engine).also { createdMeshes.add(it) }, guardrailMat, 0f, 0f, 0f, castShadows = false)
        spawnBox(6.8f, 1.75f, 0.16f, gantryGreenMat, 0f, 6.95f, gantryZ - 0.22f, castShadows = false)
        val gantryBorder = MeshBatcher().apply {
            addBox(6.95f, 0.12f, 0.20f, 0f, 7.82f, gantryZ - 0.22f)
            addBox(6.95f, 0.12f, 0.20f, 0f, 6.08f, gantryZ - 0.22f)
        }
        spawnMesh(gantryBorder.build(engine).also { createdMeshes.add(it) }, whiteLineMat, 0f, 0f, 0f, castShadows = false)

        // 160+ organic alpha-cutout tropical trees along the curved Serra (1 single draw call!).
        val treesMesh = HighwayMeshBuilder.buildCrossedTreeCards(engine)
            .also { createdMeshes.add(it) }
        spawnMesh(treesMesh, treeMat, 0f, 0f, 0f, castShadows = false)
    }

    private fun buildTruckOrLoadGltf() {
        // Always keep an invisible/logical chassis anchor driven by Jolt Physics slot 0.
        val gltf = gltfTruckLoader.tryLoad(scene)
        if (gltf != null) {
            customTruckAsset = gltf
            chassisEntity = EntityManager.get().create()
            val tm = engine.transformManager
            tm.create(chassisEntity)
            val chassisInst = tm.getInstance(chassisEntity)
            val assetRootInst = tm.getInstance(gltf.rootEntity)
            if (chassisInst != 0 && assetRootInst != 0) {
                tm.setParent(assetRootInst, chassisInst)
                // Apply uniform normalization scale & vertical alignment inside chassis space.
                val s = gltf.scale
                gltfLocalMatrix[0] = s; gltfLocalMatrix[1] = 0f; gltfLocalMatrix[2] = 0f; gltfLocalMatrix[3] = 0f
                gltfLocalMatrix[4] = 0f; gltfLocalMatrix[5] = s; gltfLocalMatrix[6] = 0f; gltfLocalMatrix[7] = 0f
                gltfLocalMatrix[8] = 0f; gltfLocalMatrix[9] = 0f; gltfLocalMatrix[10] = s; gltfLocalMatrix[11] = 0f
                gltfLocalMatrix[12] = 0f; gltfLocalMatrix[13] = gltf.offsetY; gltfLocalMatrix[14] = 0f; gltfLocalMatrix[15] = 1f
                tm.setTransform(assetRootInst, gltfLocalMatrix)
            }
            createdEntities.add(chassisEntity)
            if (gltf.wheelEntities != null) {
                for (i in wheelEntities.indices) {
                    wheelEntities[i] = gltf.wheelEntities[i]
                }
            }
            return
        }

        // High-detail PBR fallback 6x4 tractor using Clear Coat paint, real chrome reflections, and textured tires.
        val chassisSteelMat = createPbrMaterial(0.18f, 0.20f, 0.23f, 0.65f, 0.42f)
        val cabBluePaintMat = createPbrMaterial(
            0.05f, 0.28f, 0.72f,
            metallic = 0.35f, roughness = 0.24f,
            clearCoat = 0.90f, clearCoatRoughness = 0.08f
        )
        val cabWhitePaintMat = createPbrMaterial(
            0.90f, 0.92f, 0.94f,
            metallic = 0.15f, roughness = 0.22f,
            clearCoat = 0.75f, clearCoatRoughness = 0.10f
        )
        val darkTrimMat = createPbrMaterial(0.10f, 0.11f, 0.12f, 0.15f, 0.58f)
        val glassMat = createPbrMaterial(0.05f, 0.10f, 0.14f, 0.72f, 0.06f, clearCoat = 1.0f, clearCoatRoughness = 0.04f)
        val chromeMat = createPbrMaterial(0.92f, 0.94f, 0.96f, 0.92f, 0.12f)
        val tireMat = createPbrMaterial(1.0f, 1.0f, 1.0f, 0.0f, 0.90f, textures = tireTextures)

        val headMat = createPbrMaterial(
            1.0f, 0.96f, 0.85f, 0.05f, 0.12f,
            emissiveR = 1.0f, emissiveG = 0.94f, emissiveB = 0.76f, emissiveStrength = 0.4f
        ).also { headlightMaterial = it }

        val brakeMat = createPbrMaterial(
            0.85f, 0.08f, 0.06f, 0.05f, 0.20f,
            emissiveR = 1.0f, emissiveG = 0.08f, emissiveB = 0.05f, emissiveStrength = 2.2f
        ).also { brakeLightMaterial = it }

        val amberMat = createPbrMaterial(
            1.0f, 0.62f, 0.05f, 0.05f, 0.20f,
            emissiveR = 1.0f, emissiveG = 0.58f, emissiveB = 0.04f, emissiveStrength = 1.2f
        ).also { clearanceLightMaterial = it }

        // Root chassis entity synced directly from Jolt Physics slot 0.
        chassisEntity = spawnBox(2.25f, 0.50f, 7.0f, chassisSteelMat, 0f, 1.55f, 0f)

        // Batched dark trim undercarriage (frame rails, axles, mudguards, mudflaps, steps, sun visor, grille, mirrors).
        val darkTrimBatch = MeshBatcher().apply {
            addBox(0.32f, 0.46f, 6.6f, 0.65f, -0.35f, 0f)
            addBox(0.32f, 0.46f, 6.6f, -0.65f, -0.35f, 0f)
            addBox(2.15f, 0.22f, 0.26f, 0f, -0.78f, 2.35f)
            addBox(2.15f, 0.24f, 0.30f, 0f, -0.78f, -1.25f)
            addBox(2.15f, 0.24f, 0.30f, 0f, -0.78f, -2.55f)
            addBox(0.46f, 0.22f, 2.65f, 1.12f, -0.22f, -1.90f)
            addBox(0.46f, 0.22f, 2.65f, -1.12f, -0.22f, -1.90f)
            addBox(0.44f, 0.50f, 0.06f, 1.12f, -0.58f, -3.22f)
            addBox(0.44f, 0.50f, 0.06f, -1.12f, -0.58f, -3.22f)
            addBox(0.32f, 0.48f, 1.05f, 1.24f, -0.25f, 2.15f)
            addBox(0.32f, 0.48f, 1.05f, -1.24f, -0.25f, 2.15f)
            addBox(2.46f, 0.14f, 0.38f, 0f, 2.52f, 3.45f)
            addBox(1.86f, 0.96f, 0.10f, 0f, 0.88f, 3.36f)
            addBox(0.28f, 0.06f, 0.06f, 1.32f, 2.15f, 2.95f)
            addBox(0.28f, 0.06f, 0.06f, -1.32f, 2.15f, 2.95f)
            addBox(0.18f, 0.54f, 0.14f, 1.46f, 1.94f, 2.95f)
            addBox(0.18f, 0.54f, 0.14f, -1.46f, 1.94f, 2.95f)
        }
        spawnMesh(darkTrimBatch.build(engine).also { createdMeshes.add(it) }, darkTrimMat, 0f, 0f, 0f, parentEntity = chassisEntity)
        spawnBox(2.50f, 0.54f, 0.38f, chassisSteelMat, 0f, -0.28f, 3.30f, parentEntity = chassisEntity)

        // Sculpted Clear-Coat cab-over body with white highway livery stripe.
        spawnBox(2.48f, 2.35f, 2.65f, cabBluePaintMat, 0f, 1.45f, 2.05f, parentEntity = chassisEntity)
        val whiteCabBatch = MeshBatcher().apply {
            addBox(2.52f, 0.30f, 2.68f, 0f, 1.15f, 2.05f)
            addBox(2.40f, 0.52f, 1.35f, 0f, 2.82f, 1.65f)
        }
        spawnMesh(whiteCabBatch.build(engine).also { createdMeshes.add(it) }, cabWhitePaintMat, 0f, 0f, 0f, parentEntity = chassisEntity)

        // Amber roof clearance marker lights (batched into 1 draw call).
        val amberBatch = MeshBatcher().apply {
            for (x in floatArrayOf(-0.85f, -0.42f, 0f, 0.42f, 0.85f)) {
                addBox(0.14f, 0.08f, 0.08f, x, 2.68f, 3.36f)
            }
        }
        spawnMesh(amberBatch.build(engine).also { createdMeshes.add(it) }, amberMat, 0f, 0f, 0f, parentEntity = chassisEntity, castShadows = false)

        // Reflective dark tinted windshield & side cab windows (batched into 1 draw call).
        val glassBatch = MeshBatcher().apply {
            addBox(2.26f, 0.88f, 0.10f, 0f, 1.98f, 3.36f)
            addBox(0.08f, 0.78f, 1.10f, 1.24f, 1.98f, 2.55f)
            addBox(0.08f, 0.78f, 1.10f, -1.24f, 1.98f, 2.55f)
        }
        spawnMesh(glassBatch.build(engine).also { createdMeshes.add(it) }, glassMat, 0f, 0f, 0f, parentEntity = chassisEntity, castShadows = false)

        // Chrome grille slats, bumper, exhaust stacks & fifth wheel batched into 1 draw call.
        val chromeBatch = MeshBatcher().apply {
            for (gy in floatArrayOf(0.60f, 0.78f, 0.96f, 1.14f)) {
                addBox(1.74f, 0.06f, 0.12f, 0f, gy, 3.38f)
            }
            addBox(2.54f, 0.40f, 0.24f, 0f, 0.18f, 3.46f)
            addCylinderY(0.08f, 2.75f, 1.18f, 1.55f, 0.58f, segments = 12)
            addCylinderY(0.08f, 2.75f, -1.18f, 1.55f, 0.58f, segments = 12)
            addBox(1.12f, 0.18f, 1.16f, 0f, 0.34f, -1.85f)
        }
        spawnMesh(chromeBatch.build(engine).also { createdMeshes.add(it) }, chromeMat, 0f, 0f, 0f, parentEntity = chassisEntity)

        // Emissive headlights (batched).
        val headBatch = MeshBatcher().apply {
            addBox(0.46f, 0.24f, 0.08f, 0.92f, 0.50f, 3.40f)
            addBox(0.46f, 0.24f, 0.08f, -0.92f, 0.50f, 3.40f)
        }
        spawnMesh(headBatch.build(engine).also { createdMeshes.add(it) }, headMat, 0f, 0f, 0f, parentEntity = chassisEntity, castShadows = false)

        // Cylindrical aluminum fuel tanks along frame rails.
        val tankMesh = ProceduralMeshBuilder.createWheelCylinder(engine, 0.28f, 1.55f, segments = 14)
        createdMeshes.add(tankMesh)
        val tankLeft = spawnMesh(tankMesh, chromeMat, 1.18f, -0.08f, 0.10f, parentEntity = chassisEntity)
        val tankRight = spawnMesh(tankMesh, chromeMat, -1.18f, -0.08f, 0.10f, parentEntity = chassisEntity)
        val rotY90 = floatArrayOf(
            0f, 0f, -1f, 0f,
            0f, 1f, 0f, 0f,
            1f, 0f, 0f, 0f,
            1.18f, -0.08f, 0.10f, 1f
        )
        val tm = engine.transformManager
        tm.setTransform(tm.getInstance(tankLeft), rotY90)
        rotY90[12] = -1.18f
        tm.setTransform(tm.getInstance(tankRight), rotY90)

        // Rear emissive brake lights (batched).
        val brakeBatch = MeshBatcher().apply {
            addBox(0.46f, 0.22f, 0.08f, 0.90f, 0.08f, -3.52f)
            addBox(0.46f, 0.22f, 0.08f, -0.90f, 0.08f, -3.52f)
        }
        spawnMesh(brakeBatch.build(engine).also { createdMeshes.add(it) }, brakeMat, 0f, 0f, 0f, parentEntity = chassisEntity, castShadows = false)

        // 6 independent tires textured with tread albedo + normal map, plus reflective chrome rims & hubs.
        val wheelMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.52f, width = 0.32f, segments = 24)
        val rimMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.30f, width = 0.34f, segments = 20)
        val hubMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.13f, width = 0.38f, segments = 12)
        createdMeshes.addAll(listOf(wheelMesh, rimMesh, hubMesh))

        for (i in wheelEntities.indices) {
            wheelEntities[i] = spawnMesh(wheelMesh, tireMat, 0f, 0.52f, 0f)
            spawnMesh(rimMesh, chromeMat, 0f, 0f, 0f, parentEntity = wheelEntities[i], castShadows = false)
            spawnMesh(hubMesh, darkTrimMat, 0f, 0f, 0f, parentEntity = wheelEntities[i], castShadows = false)
        }

        buildSemiTrailer(tireMat, chromeMat, darkTrimMat, cabBluePaintMat, cabWhitePaintMat, brakeMat, amberMat)
    }

    private fun buildSemiTrailer(
        tireMat: MaterialInstance,
        chromeMat: MaterialInstance,
        darkTrimMat: MaterialInstance,
        stripeBlueMat: MaterialInstance,
        boxWhiteMat: MaterialInstance,
        brakeMat: MaterialInstance,
        amberMat: MaterialInstance
    ) {
        val stripeGreenMat = createPbrMaterial(0.06f, 0.48f, 0.20f, 0.15f, 0.30f, clearCoat = 0.7f)
        val stripeYellowMat = createPbrMaterial(0.95f, 0.74f, 0.08f, 0.10f, 0.32f)

        // Root cargo semi-trailer entity ("Carreta Baú", 11.2m) synced from Jolt Physics slot 7.
        trailerEntity = spawnBox(2.46f, 2.52f, 11.2f, boxWhiteMat, 0f, 2.68f, -6.75f)

        // Brazilian transport livery stripes (blue + green + yellow) + corrugated side ribs.
        spawnBox(2.49f, 0.32f, 11.1f, stripeBlueMat, 0f, -0.35f, 0f, parentEntity = trailerEntity)
        spawnBox(2.50f, 0.14f, 11.1f, stripeGreenMat, 0f, -0.58f, 0f, parentEntity = trailerEntity)
        spawnBox(2.50f, 0.09f, 11.1f, stripeYellowMat, 0f, -0.70f, 0f, parentEntity = trailerEntity)

        val ribsAndFrame = MeshBatcher().apply {
            // Vertical aluminum reinforcement ribs along both cargo sides.
            var z = -5.1f
            while (z <= 5.1f) {
                addBox(0.05f, 2.48f, 0.08f, 1.24f, 0f, z)
                addBox(0.05f, 2.48f, 0.08f, -1.24f, 0f, z)
                z += 1.275f
            }
            // Aluminum rear doors border & locking bars.
            addBox(0.08f, 2.38f, 0.08f, 0.30f, 0f, -5.62f)
            addBox(0.08f, 2.38f, 0.08f, -0.30f, 0f, -5.62f)
            addBox(2.42f, 0.18f, 0.20f, 0f, -1.62f, -5.56f) // Rear underrun bumper bar
        }
        spawnMesh(ribsAndFrame.build(engine).also { createdMeshes.add(it) }, chromeMat, 0f, 0f, 0f, parentEntity = trailerEntity, castShadows = false)

        // Undercarriage rails, landing gear legs, side underrun guards, mudguards, and rear axle beams.
        val trailerUnder = MeshBatcher().apply {
            addBox(0.28f, 0.36f, 10.6f, 0.65f, -1.42f, -0.1f)
            addBox(0.28f, 0.36f, 10.6f, -0.65f, -1.42f, -0.1f)
            // Landing gear legs (retracted under front section).
            addBox(0.16f, 0.78f, 0.16f, 0.96f, -1.52f, 2.3f)
            addBox(0.16f, 0.78f, 0.16f, -0.96f, -1.52f, 2.3f)
            // Side underrun protection bars ("protetor lateral").
            addBox(0.06f, 0.12f, 3.8f, 1.18f, -1.52f, 0.0f)
            addBox(0.06f, 0.12f, 3.8f, -1.18f, -1.52f, 0.0f)
            addBox(0.06f, 0.12f, 3.8f, 1.18f, -1.80f, 0.0f)
            addBox(0.06f, 0.12f, 3.8f, -1.18f, -1.80f, 0.0f)
            // Rear 3-axle fenders & axle housings.
            addBox(0.46f, 0.22f, 4.0f, 1.12f, -1.24f, -3.55f)
            addBox(0.46f, 0.22f, 4.0f, -1.12f, -1.24f, -3.55f)
            addBox(2.15f, 0.22f, 0.26f, 0f, -1.72f, -2.25f)
            addBox(2.15f, 0.22f, 0.26f, 0f, -1.72f, -3.55f)
            addBox(2.15f, 0.22f, 0.26f, 0f, -1.72f, -4.85f)
            // Mudflap behind rear axle.
            addBox(2.36f, 0.56f, 0.06f, 0f, -1.68f, -5.42f)
        }
        spawnMesh(trailerUnder.build(engine).also { createdMeshes.add(it) }, darkTrimMat, 0f, 0f, 0f, parentEntity = trailerEntity)

        // Rear CONTRAN reflective red/white bumper tape & dynamic emissive brake lights.
        val rearLights = MeshBatcher().apply {
            addBox(0.54f, 0.20f, 0.08f, 0.86f, -1.36f, -5.62f)
            addBox(0.54f, 0.20f, 0.08f, -0.86f, -1.36f, -5.62f)
            // Upper rear brake/position markers.
            addBox(0.18f, 0.12f, 0.08f, 1.08f, 1.16f, -5.62f)
            addBox(0.18f, 0.12f, 0.08f, -1.08f, 1.16f, -5.62f)
        }
        spawnMesh(rearLights.build(engine).also { createdMeshes.add(it) }, brakeMat, 0f, 0f, 0f, parentEntity = trailerEntity, castShadows = false)

        val sideMarkers = MeshBatcher().apply {
            for (z in floatArrayOf(-4.5f, -1.5f, 1.5f, 4.5f)) {
                addBox(0.06f, 0.08f, 0.14f, 1.24f, -1.16f, z)
                addBox(0.06f, 0.08f, 0.14f, -1.24f, -1.16f, z)
            }
        }
        spawnMesh(sideMarkers.build(engine).also { createdMeshes.add(it) }, amberMat, 0f, 0f, 0f, parentEntity = trailerEntity, castShadows = false)

        // 6 independent rolling trailer wheels synced from Jolt Physics slots 8..13.
        val tWheelMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.50f, width = 0.32f, segments = 20)
        val tRimMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.28f, width = 0.34f, segments = 16)
        val tHubMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.12f, width = 0.38f, segments = 10)
        createdMeshes.addAll(listOf(tWheelMesh, tRimMesh, tHubMesh))
        for (i in trailerWheelEntities.indices) {
            trailerWheelEntities[i] = spawnMesh(tWheelMesh, tireMat, 0f, 0.50f, -9f)
            spawnMesh(tRimMesh, chromeMat, 0f, 0f, 0f, parentEntity = trailerWheelEntities[i], castShadows = false)
            spawnMesh(tHubMesh, darkTrimMat, 0f, 0f, 0f, parentEntity = trailerWheelEntities[i], castShadows = false)
        }
    }

    private fun syncTransformsFromSim() {
        val count = simBridge.readPoses()
        if (count < NativeSimBridge.POSE_ENTITY_COUNT) return

        val poses = simBridge.poseBuffer
        val tm = engine.transformManager

        // Slot 0: tractor chassis.
        writePoseToMatrix(poses, 0, transformMatrix)
        val chassisInstance = tm.getInstance(chassisEntity)
        if (chassisInstance != 0) {
            tm.setTransform(chassisInstance, transformMatrix)
        }

        // Slots 1..6: tractor wheels.
        val gltf = customTruckAsset
        if (gltf == null || gltf.wheelEntities != null) {
            for (i in wheelEntities.indices) {
                if (wheelEntities[i] == 0) continue
                writePoseToMatrix(poses, (i + 1) * NativeSimBridge.FLOATS_PER_POSE, transformMatrix)
                val wi = tm.getInstance(wheelEntities[i])
                if (wi != 0) {
                    tm.setTransform(wi, transformMatrix)
                }
            }
        }

        // Slot 7: semi-trailer body.
        if (trailerEntity != 0) {
            writePoseToMatrix(poses, 7 * NativeSimBridge.FLOATS_PER_POSE, transformMatrix)
            val ti = tm.getInstance(trailerEntity)
            if (ti != 0) {
                tm.setTransform(ti, transformMatrix)
            }
        }

        // Slots 8..13: 6 semi-trailer wheels.
        for (i in trailerWheelEntities.indices) {
            if (trailerWheelEntities[i] == 0) continue
            writePoseToMatrix(poses, (8 + i) * NativeSimBridge.FLOATS_PER_POSE, transformMatrix)
            val wi = tm.getInstance(trailerWheelEntities[i])
            if (wi != 0) {
                tm.setTransform(wi, transformMatrix)
            }
        }
    }

    private fun updateHeadlightsAndSignals() {
        val poses = simBridge.poseBuffer
        val cx = poses[0]
        val cy = poses[1]
        val cz = poses[2]
        val qx = poses[3]
        val qy = poses[4]
        val qz = poses[5]
        val qw = poses[6]

        rotateVector(qx, qy, qz, qw, 0f, 0f, 1f, rotatedForward)
        rotateVector(qx, qy, qz, qw, 0f, 1f, 0f, rotatedUp)
        rotateVector(qx, qy, qz, qw, 1f, 0f, 0f, rotatedLeft)

        val lm = engine.lightManager
        val dirX = rotatedForward[0] - rotatedUp[0] * 0.14f
        val dirY = rotatedForward[1] - rotatedUp[1] * 0.14f
        val dirZ = rotatedForward[2] - rotatedUp[2] * 0.14f

        val leftInst = lm.getInstance(headlightLeftEntity)
        if (leftInst != 0) {
            lm.setPosition(
                leftInst,
                cx + rotatedLeft[0] * 0.92f + rotatedUp[0] * 0.50f + rotatedForward[0] * 3.50f,
                cy + rotatedLeft[1] * 0.92f + rotatedUp[1] * 0.50f + rotatedForward[1] * 3.50f,
                cz + rotatedLeft[2] * 0.92f + rotatedUp[2] * 0.50f + rotatedForward[2] * 3.50f
            )
            lm.setDirection(leftInst, dirX, dirY, dirZ)
        }

        val rightInst = lm.getInstance(headlightRightEntity)
        if (rightInst != 0) {
            lm.setPosition(
                rightInst,
                cx - rotatedLeft[0] * 0.92f + rotatedUp[0] * 0.50f + rotatedForward[0] * 3.50f,
                cy - rotatedLeft[1] * 0.92f + rotatedUp[1] * 0.50f + rotatedForward[1] * 3.50f,
                cz - rotatedLeft[2] * 0.92f + rotatedUp[2] * 0.50f + rotatedForward[2] * 3.50f
            )
            lm.setDirection(rightInst, dirX, dirY, dirZ)
        }

        // Dynamic brake light glow when braking.
        val brakeActive = simBridge.telemetryBuffer[4] > 0.1f
        if (brakeActive != lastBrakeActive) {
            lastBrakeActive = brakeActive
            setEmissiveStrength(brakeLightMaterial, if (brakeActive) 18.0f else 2.2f)
        }
    }

    private fun updateCamera(dt: Float) {
        val poses = simBridge.poseBuffer
        val cx = poses[0]
        val cy = poses[1]
        val cz = poses[2]

        when (cameraMode) {
            CameraMode.CHASE -> {
                val targetEyeX = cx - rotatedForward[0] * 17.5
                val targetEyeY = cy + 5.6
                val targetEyeZ = cz - rotatedForward[2] * 17.5
                if (!chaseCamInitialized) {
                    smoothEyeX = targetEyeX
                    smoothEyeY = targetEyeY
                    smoothEyeZ = targetEyeZ
                    chaseCamInitialized = true
                } else {
                    val alpha = 1.0 - exp((-7.0f * dt).toDouble())
                    smoothEyeX += (targetEyeX - smoothEyeX) * alpha
                    smoothEyeY += (targetEyeY - smoothEyeY) * alpha
                    smoothEyeZ += (targetEyeZ - smoothEyeZ) * alpha
                }
                camera.lookAt(
                    smoothEyeX, smoothEyeY, smoothEyeZ,
                    cx + rotatedForward[0] * 2.5, cy + 1.8, cz + rotatedForward[2] * 2.5,
                    0.0, 1.0, 0.0
                )
            }

            CameraMode.CAB -> {
                // Left-hand driver view positioned just ahead of the opaque windshield plane.
                val eyeX = cx + rotatedLeft[0] * 0.58 + rotatedUp[0] * 2.15 + rotatedForward[0] * 3.45
                val eyeY = cy + rotatedLeft[1] * 0.58 + rotatedUp[1] * 2.15 + rotatedForward[1] * 3.45
                val eyeZ = cz + rotatedLeft[2] * 0.58 + rotatedUp[2] * 2.15 + rotatedForward[2] * 3.45
                camera.lookAt(
                    eyeX, eyeY, eyeZ,
                    eyeX + rotatedForward[0] * 40.0 - rotatedUp[0] * 1.4,
                    eyeY + rotatedForward[1] * 40.0 - rotatedUp[1] * 1.4,
                    eyeZ + rotatedForward[2] * 40.0 - rotatedUp[2] * 1.4,
                    rotatedUp[0].toDouble(), rotatedUp[1].toDouble(), rotatedUp[2].toDouble()
                )
            }

            CameraMode.ORBIT -> {
                orbitAngle += dt * 0.35f
                val dist = 16.5
                val eyeX = cx + sin(orbitAngle.toDouble()) * dist
                val eyeY = cy + 4.4
                val eyeZ = cz + cos(orbitAngle.toDouble()) * dist
                camera.lookAt(
                    eyeX, eyeY, eyeZ,
                    cx.toDouble(), cy + 1.5, cz.toDouble() - 3.0,
                    0.0, 1.0, 0.0
                )
            }
        }
    }

    private fun writePoseToMatrix(poses: FloatArray, offset: Int, out: FloatArray) {
        val px = poses[offset + 0]
        val py = poses[offset + 1]
        val pz = poses[offset + 2]
        val x = poses[offset + 3]
        val y = poses[offset + 4]
        val z = poses[offset + 5]
        val w = poses[offset + 6]

        val xx = x * x
        val yy = y * y
        val zz = z * z
        val xy = x * y
        val xz = x * z
        val yz = y * z
        val wx = w * x
        val wy = w * y
        val wz = w * z

        out[0] = 1f - 2f * (yy + zz)
        out[1] = 2f * (xy + wz)
        out[2] = 2f * (xz - wy)
        out[3] = 0f

        out[4] = 2f * (xy - wz)
        out[5] = 1f - 2f * (xx + zz)
        out[6] = 2f * (yz + wx)
        out[7] = 0f

        out[8] = 2f * (xz + wy)
        out[9] = 2f * (yz - wx)
        out[10] = 1f - 2f * (xx + yy)
        out[11] = 0f

        out[12] = px
        out[13] = py
        out[14] = pz
        out[15] = 1f
    }

    private fun rotateVector(
        qx: Float, qy: Float, qz: Float, qw: Float,
        vx: Float, vy: Float, vz: Float,
        out: FloatArray
    ) {
        val tx = 2f * (qy * vz - qz * vy)
        val ty = 2f * (qz * vx - qx * vz)
        val tz = 2f * (qx * vy - qy * vx)
        out[0] = vx + qw * tx + (qy * tz - qz * ty)
        out[1] = vy + qw * ty + (qz * tx - qx * tz)
        out[2] = vz + qw * tz + (qx * ty - qy * tx)
    }
}
