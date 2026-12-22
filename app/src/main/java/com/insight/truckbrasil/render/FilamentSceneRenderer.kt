package com.insight.truckbrasil.render

import android.content.Context
import android.view.Choreographer
import android.view.Surface
import android.view.SurfaceView
import com.google.android.filament.Camera
import com.google.android.filament.Colors
import com.google.android.filament.Engine
import com.google.android.filament.EntityManager
import com.google.android.filament.IndirectLight
import com.google.android.filament.LightManager
import com.google.android.filament.MaterialInstance
import com.google.android.filament.RenderableManager
import com.google.android.filament.Renderer
import com.google.android.filament.Scene
import com.google.android.filament.Skybox
import com.google.android.filament.SwapChain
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
import kotlin.math.cos
import kotlin.math.exp
import kotlin.math.sin

/**
 * Native Google Filament PBR renderer (Vulkan with automatic OpenGL ES 3.0 fallback).
 *
 * Syncs entity transforms directly from [NativeSimBridge] (Jolt Physics + EnTT) using
 * preallocated float arrays to avoid per-frame GC churn.
 */
class FilamentSceneRenderer(
    context: Context,
    private val simBridge: NativeSimBridge,
    private val onHudUpdate: (TelemetrySnapshot, Int) -> Unit
) {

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

    private var swapChain: SwapChain? = null
    private var attachedSurfaceView: SurfaceView? = null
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

    // Preallocated math buffers (zero per-frame allocations).
    private val transformMatrix = FloatArray(16)
    private val rotatedForward = FloatArray(3)
    private val rotatedUp = FloatArray(3)
    private val rotatedLeft = FloatArray(3)

    // Filament entities & resources for cleanup.
    private val createdEntities = mutableListOf<Int>()
    private val createdMeshes = mutableListOf<MeshBuffers>()
    private val createdMaterials = mutableListOf<MaterialInstance>()

    private var chassisEntity = 0
    private val wheelEntities = IntArray(6)
    private var sunEntity = 0
    private var skybox: Skybox? = null
    private var indirectLight: IndirectLight? = null

    private val frameCallback = object : Choreographer.FrameCallback {
        override fun doFrame(frameTimeNanos: Long) {
            if (!isRunning || isDestroyed) return
            choreographer.postFrameCallback(this)

            val dt = if (lastFrameNanos == 0L) {
                1f / 60f
            } else {
                ((frameTimeNanos - lastFrameNanos) / 1_000_000_000.0).toFloat().coerceIn(0f, 0.05f)
            }
            lastFrameNanos = frameTimeNanos

            simBridge.step(dt)
            syncTransformsFromSim()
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
        buildEnvironment()
        buildTruck()
    }

    fun attachTo(surfaceView: SurfaceView) {
        attachedSurfaceView = surfaceView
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
                camera.setProjection(52.0, aspect, 0.25, 1200.0, Camera.Fov.VERTICAL)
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

        createdEntities.forEach {
            scene.remove(it)
            engine.destroyEntity(it)
            EntityManager.get().destroy(it)
        }
        if (sunEntity != 0) {
            scene.remove(sunEntity)
            engine.destroyEntity(sunEntity)
            EntityManager.get().destroy(sunEntity)
        }
        createdMaterials.forEach { engine.destroyMaterialInstance(it) }
        createdMeshes.forEach { it.destroy(engine) }
        indirectLight?.let { engine.destroyIndirectLight(it) }
        skybox?.let { engine.destroySkybox(it) }
        materialProvider.destroy()

        engine.destroyView(view)
        engine.destroyScene(scene)
        engine.destroyRenderer(renderer)
        engine.destroyCameraComponent(cameraEntity)
        EntityManager.get().destroy(cameraEntity)
        engine.destroy()
    }

    private fun configureView() {
        // Bright Brazilian daytime sky.
        skybox = Skybox.Builder()
            .color(0.28f, 0.56f, 0.92f, 1.0f)
            .build(engine)
        scene.skybox = skybox

        // Ambient sky irradiance (IBL) prevents shadowed and back-facing surfaces from turning black.
        indirectLight = IndirectLight.Builder()
            .irradiance(1, floatArrayOf(0.72f, 0.78f, 0.88f))
            .intensity(18_000f)
            .build(engine)
        scene.indirectLight = indirectLight

        view.camera = camera
        view.scene = scene
        view.isPostProcessingEnabled = true
        view.antiAliasing = View.AntiAliasing.FXAA

        // True Sunny-16 exposure for rich, non-washed-out daylight colors and crisp shadows.
        camera.setExposure(16.0f, 1.0f / 125.0f, 100.0f)

        // Warm tropical sunlight shining from above and behind-right onto the truck and highway.
        sunEntity = EntityManager.get().create()
        val sunColor = Colors.cct(5800f, null)
        LightManager.Builder(LightManager.Type.DIRECTIONAL)
            .color(sunColor[0], sunColor[1], sunColor[2])
            .intensity(115_000f)
            .direction(0.38f, -0.78f, 0.49f)
            .castShadows(true)
            .build(engine, sunEntity)
        scene.addEntity(sunEntity)
    }

    private fun createPbrMaterial(
        r: Float,
        g: Float,
        b: Float,
        metallic: Float,
        roughness: Float
    ): MaterialInstance {
        val key = MaterialProvider.MaterialKey().apply {
            unlit = false
            alphaMode = 0 // OPAQUE
            hasBaseColorTexture = false
            hasMetallicRoughnessTexture = false
            hasNormalTexture = false
        }
        val uvMap = IntArray(8)
        val instance = requireNotNull(materialProvider.createMaterialInstance(key, uvMap, null, null)) {
            "Failed to create Filament ubershader PBR material"
        }
        instance.setParameter("baseColorFactor", r, g, b, 1.0f)
        instance.setParameter("metallicFactor", metallic)
        instance.setParameter("roughnessFactor", roughness)
        createdMaterials.add(instance)
        return instance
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
        receiveShadows: Boolean = true
    ): Int {
        val mesh = ProceduralMeshBuilder.createBox(engine, width, height, depth)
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
        val grassMat = createPbrMaterial(0.22f, 0.46f, 0.16f, 0.0f, 0.92f)
        val asphaltMat = createPbrMaterial(0.14f, 0.15f, 0.16f, 0.0f, 0.85f)
        val yellowLineMat = createPbrMaterial(0.95f, 0.76f, 0.10f, 0.0f, 0.60f)
        val whiteLineMat = createPbrMaterial(0.92f, 0.92f, 0.90f, 0.0f, 0.60f)
        val bumpMat = createPbrMaterial(0.90f, 0.66f, 0.08f, 0.0f, 0.75f)
        val signPostMat = createPbrMaterial(0.70f, 0.72f, 0.75f, 0.25f, 0.40f)
        val treeTrunkMat = createPbrMaterial(0.36f, 0.24f, 0.14f, 0.0f, 0.94f)
        val treeFoliageMat = createPbrMaterial(0.15f, 0.48f, 0.14f, 0.0f, 0.88f)

        // Wide tropical terrain floor.
        spawnBox(800f, 0.2f, 1600f, grassMat, 0f, -0.14f, 200f, castShadows = false)

        // Two-lane Brazilian highway asphalt ribbon along +Z.
        spawnBox(11.0f, 0.08f, 1600f, asphaltMat, 0f, -0.02f, 200f, castShadows = false)

        // Shoulder white lines.
        spawnBox(0.18f, 0.02f, 1600f, whiteLineMat, -5.0f, 0.025f, 200f, castShadows = false)
        spawnBox(0.18f, 0.02f, 1600f, whiteLineMat, 5.0f, 0.025f, 200f, castShadows = false)

        // Dashed yellow centerline (DNIT highway style).
        val stripeMesh = ProceduralMeshBuilder.createBox(engine, 0.22f, 0.02f, 3.8f)
        createdMeshes.add(stripeMesh)
        for (z in -20..300 step 10) {
            spawnMesh(stripeMesh, yellowLineMat, 0f, 0.025f, z.toFloat(), castShadows = false)
        }

        // Physical speed bumps ("lombadas") aligned with Jolt PhysicsWORLD positions.
        spawnBox(11.2f, 0.24f, 2.2f, bumpMat, 0f, 0.0f, 32.0f)
        spawnBox(11.2f, 0.24f, 2.2f, bumpMat, 0f, 0.0f, 75.0f)

        // Roadside km markers & simple trees for speed perception.
        val postMesh = ProceduralMeshBuilder.createBox(engine, 0.14f, 1.5f, 0.14f)
        val trunkMesh = ProceduralMeshBuilder.createBox(engine, 0.45f, 3.2f, 0.45f)
        val crownMesh = ProceduralMeshBuilder.createBox(engine, 3.2f, 2.8f, 3.2f)
        createdMeshes.addAll(listOf(postMesh, trunkMesh, crownMesh))

        for (z in 10..260 step 25) {
            spawnMesh(postMesh, signPostMat, 7.0f, 0.75f, z.toFloat())
            spawnMesh(trunkMesh, treeTrunkMat, -12.0f - (z % 7), 1.6f, z.toFloat())
            spawnMesh(crownMesh, treeFoliageMat, -12.0f - (z % 7), 4.0f, z.toFloat())
            spawnMesh(trunkMesh, treeTrunkMat, 12.5f + (z % 5), 1.6f, (z + 12).toFloat())
            spawnMesh(crownMesh, treeFoliageMat, 12.5f + (z % 5), 4.0f, (z + 12).toFloat())
        }
    }

    private fun buildTruck() {
        // Keep metallicFactor <= 0.25 while no cubemap reflections are bound so diffuse IBL lights every surface.
        val chassisSteelMat = createPbrMaterial(0.22f, 0.24f, 0.28f, 0.25f, 0.48f)
        val cabBlueMat = createPbrMaterial(0.09f, 0.36f, 0.82f, 0.18f, 0.30f)
        val cabWhiteMat = createPbrMaterial(0.92f, 0.94f, 0.96f, 0.10f, 0.32f)
        val grilleMat = createPbrMaterial(0.14f, 0.15f, 0.17f, 0.20f, 0.50f)
        val glassMat = createPbrMaterial(0.14f, 0.25f, 0.36f, 0.10f, 0.15f)
        val chromeMat = createPbrMaterial(0.76f, 0.79f, 0.83f, 0.25f, 0.22f)
        val tireMat = createPbrMaterial(0.11f, 0.11f, 0.12f, 0.0f, 0.86f)
        val headlightMat = createPbrMaterial(0.98f, 0.95f, 0.82f, 0.05f, 0.15f)
        val brakeLightMat = createPbrMaterial(0.90f, 0.12f, 0.10f, 0.05f, 0.25f)

        // Root chassis entity synced directly from Jolt Physics slot 0.
        chassisEntity = spawnBox(2.25f, 0.50f, 7.0f, chassisSteelMat, 0f, 1.55f, 0f)

        // Undercarriage frame rails, axles & rear fenders so chassis seats solidly onto the 6 tires.
        spawnBox(0.32f, 0.45f, 6.6f, grilleMat, 0.65f, -0.35f, 0f, parentEntity = chassisEntity)
        spawnBox(0.32f, 0.45f, 6.6f, grilleMat, -0.65f, -0.35f, 0f, parentEntity = chassisEntity)
        spawnBox(2.15f, 0.22f, 0.26f, grilleMat, 0f, -0.78f, 2.35f, parentEntity = chassisEntity)
        spawnBox(2.15f, 0.24f, 0.30f, grilleMat, 0f, -0.78f, -1.25f, parentEntity = chassisEntity)
        spawnBox(2.15f, 0.24f, 0.30f, grilleMat, 0f, -0.78f, -2.55f, parentEntity = chassisEntity)
        // Rear tandem fenders/mudguards.
        spawnBox(0.46f, 0.22f, 2.65f, grilleMat, 1.12f, -0.22f, -1.90f, parentEntity = chassisEntity)
        spawnBox(0.46f, 0.22f, 2.65f, grilleMat, -1.12f, -0.22f, -1.90f, parentEntity = chassisEntity)
        // Front bumper lower skirt.
        spawnBox(2.50f, 0.55f, 0.38f, chassisSteelMat, 0f, -0.28f, 3.30f, parentEntity = chassisEntity)
        // Side steps under cab doors.
        spawnBox(0.32f, 0.48f, 1.05f, grilleMat, 1.24f, -0.25f, 2.15f, parentEntity = chassisEntity)
        spawnBox(0.32f, 0.48f, 1.05f, grilleMat, -1.24f, -0.25f, 2.15f, parentEntity = chassisEntity)

        // Cab-over Brazilian highway tractor body (child of chassisEntity).
        spawnBox(2.48f, 2.35f, 2.65f, cabBlueMat, 0f, 1.45f, 2.05f, parentEntity = chassisEntity)
        // White side/front livery stripe.
        spawnBox(2.52f, 0.32f, 2.68f, cabWhiteMat, 0f, 1.15f, 2.05f, parentEntity = chassisEntity)
        // Roof fairing spoiler.
        spawnBox(2.40f, 0.52f, 1.35f, cabWhiteMat, 0f, 2.82f, 1.65f, parentEntity = chassisEntity)
        // Windshield.
        spawnBox(2.26f, 0.88f, 0.12f, glassMat, 0f, 1.98f, 3.36f, parentEntity = chassisEntity)
        // Front grille & chrome bumper.
        spawnBox(1.80f, 0.95f, 0.10f, grilleMat, 0f, 0.88f, 3.36f, parentEntity = chassisEntity)
        spawnBox(2.52f, 0.42f, 0.22f, chromeMat, 0f, 0.18f, 3.45f, parentEntity = chassisEntity)
        // Headlights.
        spawnBox(0.42f, 0.24f, 0.08f, headlightMat, 0.92f, 0.50f, 3.40f, parentEntity = chassisEntity)
        spawnBox(0.42f, 0.24f, 0.08f, headlightMat, -0.92f, 0.50f, 3.40f, parentEntity = chassisEntity)
        // Side mirrors (left = +X, right = -X).
        spawnBox(0.18f, 0.52f, 0.14f, grilleMat, 1.42f, 1.95f, 2.95f, parentEntity = chassisEntity)
        spawnBox(0.18f, 0.52f, 0.14f, grilleMat, -1.42f, 1.95f, 2.95f, parentEntity = chassisEntity)
        // Twin vertical exhaust stacks behind cab.
        spawnBox(0.14f, 2.65f, 0.14f, chromeMat, 1.16f, 1.55f, 0.58f, parentEntity = chassisEntity)
        spawnBox(0.14f, 2.65f, 0.14f, chromeMat, -1.16f, 1.55f, 0.58f, parentEntity = chassisEntity)
        // Rear fifth-wheel coupling plate ("quinta-roda") ready for Phase 2 trailers.
        spawnBox(1.10f, 0.18f, 1.15f, chromeMat, 0f, 0.34f, -1.85f, parentEntity = chassisEntity)
        // Rear brake lights.
        spawnBox(0.42f, 0.24f, 0.08f, brakeLightMat, 0.90f, 0.08f, -3.52f, parentEntity = chassisEntity)
        spawnBox(0.42f, 0.24f, 0.08f, brakeLightMat, -0.90f, 0.08f, -3.52f, parentEntity = chassisEntity)
        // Dual fuel tanks mounted along the frame rails.
        spawnBox(0.55f, 0.58f, 1.55f, chromeMat, 1.18f, -0.05f, 0.10f, parentEntity = chassisEntity)
        spawnBox(0.55f, 0.58f, 1.55f, chromeMat, -1.18f, -0.05f, 0.10f, parentEntity = chassisEntity)

        // 6 independent wheel entities synced directly from Jolt Physics slots 1..6.
        val wheelMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.52f, width = 0.32f)
        val rimMesh = ProceduralMeshBuilder.createWheelCylinder(engine, radius = 0.30f, width = 0.35f)
        createdMeshes.addAll(listOf(wheelMesh, rimMesh))
        for (i in wheelEntities.indices) {
            wheelEntities[i] = spawnMesh(wheelMesh, tireMat, 0f, 0.52f, 0f)
            spawnMesh(rimMesh, chromeMat, 0f, 0f, 0f, parentEntity = wheelEntities[i], castShadows = false)
        }
    }

    private fun syncTransformsFromSim() {
        val count = simBridge.readPoses()
        if (count < NativeSimBridge.POSE_ENTITY_COUNT) return

        val poses = simBridge.poseBuffer
        val tm = engine.transformManager

        // Slot 0: chassis.
        writePoseToMatrix(poses, 0, transformMatrix)
        val chassisInstance = tm.getInstance(chassisEntity)
        if (chassisInstance != 0) {
            tm.setTransform(chassisInstance, transformMatrix)
        }

        // Slots 1..6: wheels.
        for (i in wheelEntities.indices) {
            writePoseToMatrix(poses, (i + 1) * NativeSimBridge.FLOATS_PER_POSE, transformMatrix)
            val wi = tm.getInstance(wheelEntities[i])
            if (wi != 0) {
                tm.setTransform(wi, transformMatrix)
            }
        }
    }

    private fun updateCamera(dt: Float) {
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
        // In right-handed +Y up / +Z forward coordinates, +X is LEFT.
        rotateVector(qx, qy, qz, qw, 1f, 0f, 0f, rotatedLeft)

        when (cameraMode) {
            CameraMode.CHASE -> {
                val targetEyeX = cx - rotatedForward[0] * 10.5
                val targetEyeY = cy + 4.0
                val targetEyeZ = cz - rotatedForward[2] * 10.5
                if (!chaseCamInitialized) {
                    smoothEyeX = targetEyeX
                    smoothEyeY = targetEyeY
                    smoothEyeZ = targetEyeZ
                    chaseCamInitialized = true
                } else {
                    val alpha = 1.0 - exp((-8.0f * dt).toDouble())
                    smoothEyeX += (targetEyeX - smoothEyeX) * alpha
                    smoothEyeY += (targetEyeY - smoothEyeY) * alpha
                    smoothEyeZ += (targetEyeZ - smoothEyeZ) * alpha
                }
                camera.lookAt(
                    smoothEyeX, smoothEyeY, smoothEyeZ,
                    cx + rotatedForward[0] * 4.0, cy + 1.5, cz + rotatedForward[2] * 4.0,
                    0.0, 1.0, 0.0
                )
            }

            CameraMode.CAB -> {
                // Left-hand driver view positioned just ahead of the opaque windshield plane so view is unobstructed.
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
                orbitAngle += dt * 0.45f
                val dist = 12.5
                val eyeX = cx + sin(orbitAngle.toDouble()) * dist
                val eyeY = cy + 3.8
                val eyeZ = cz + cos(orbitAngle.toDouble()) * dist
                camera.lookAt(
                    eyeX, eyeY, eyeZ,
                    cx.toDouble(), cy + 1.2, cz.toDouble(),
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

        // Column-major 4x4 matrix expected by Filament TransformManager.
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
