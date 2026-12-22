package com.insight.truckbrasil.render

import android.content.Context
import android.util.Log
import com.google.android.filament.Engine
import com.google.android.filament.EntityManager
import com.google.android.filament.Scene
import com.google.android.filament.gltfio.AssetLoader
import com.google.android.filament.gltfio.FilamentAsset
import com.google.android.filament.gltfio.MaterialProvider
import com.google.android.filament.gltfio.ResourceLoader
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import kotlin.math.max

data class LoadedTruckAsset(
    val asset: FilamentAsset,
    val rootEntity: Int,
    val wheelEntities: IntArray?,
    val scale: Float,
    val offsetY: Float
)

/**
 * Loads a real glTF 2.0 (`.glb`) truck model via Filament's `gltfio` when available.
 *
 * Lookup order:
 * 1. External app files: `/sdcard/Android/data/com.insight.truckbrasil/files/models/truck.glb`
 *    (allows pushing updated Blender exports via `adb push` without recompiling).
 * 2. Bundled APK assets: `app/src/main/assets/models/truck.glb`.
 *
 * If the model contains named wheel nodes (`wheel_fl`, `wheel_fr`, `wheel_rl1`, `wheel_rr1`,
 * `wheel_rl2`, `wheel_rr2`), they are returned so Jolt Physics wheel poses drive them directly.
 */
class GltfTruckLoader(
    private val context: Context,
    private val engine: Engine,
    materialProvider: MaterialProvider
) {

    companion object {
        private const val TAG = "TruckBrasilGltf"
        private const val MODEL_RELATIVE_PATH = "models/truck.glb"
        private const val TARGET_TRUCK_LENGTH_M = 7.0f

        private val WHEEL_NODE_NAMES = arrayOf(
            "wheel_fl", "wheel_fr",
            "wheel_rl1", "wheel_rr1",
            "wheel_rl2", "wheel_rr2"
        )
    }

    private val assetLoader = AssetLoader(engine, materialProvider, EntityManager.get())
    private val resourceLoader = ResourceLoader(engine)
    private var loadedAsset: FilamentAsset? = null

    fun tryLoad(scene: Scene): LoadedTruckAsset? {
        val bytes = readModelBytes() ?: run {
            Log.i(TAG, "No custom truck.glb found; using high-detail PBR fallback tractor.")
            return null
        }

        val buffer = ByteBuffer.allocateDirect(bytes.size).order(ByteOrder.nativeOrder())
        buffer.put(bytes)
        buffer.flip()

        val asset = assetLoader.createAsset(buffer) ?: run {
            Log.w(TAG, "Failed to parse truck.glb via gltfio AssetLoader.")
            return null
        }

        resourceLoader.loadResources(asset)
        asset.releaseSourceData()
        scene.addEntities(asset.entities)
        loadedAsset = asset

        val bounds = asset.boundingBox
        val halfExtent = bounds.halfExtent
        val maxHorizExtent = max(halfExtent[0] * 2f, halfExtent[2] * 2f)
        val scale = if (maxHorizExtent > 0.1f) {
            TARGET_TRUCK_LENGTH_M / maxHorizExtent
        } else {
            1.0f
        }
        val minY = bounds.center[1] - halfExtent[1]
        val offsetY = -minY * scale - 0.95f

        val namedWheels = WHEEL_NODE_NAMES.map { asset.getFirstEntityByName(it) }
        val wheelEntities = if (namedWheels.all { it != 0 }) {
            namedWheels.toIntArray()
        } else {
            null
        }

        Log.i(
            TAG,
            "Loaded truck.glb (${asset.entities.size} entities, scale=%.3f, offsetY=%.3f, wheels=%s)".format(
                scale,
                offsetY,
                wheelEntities != null
            )
        )

        return LoadedTruckAsset(
            asset = asset,
            rootEntity = asset.root,
            wheelEntities = wheelEntities,
            scale = scale,
            offsetY = offsetY
        )
    }

    fun destroy(scene: Scene) {
        loadedAsset?.let { asset ->
            scene.removeEntities(asset.entities)
            assetLoader.destroyAsset(asset)
            loadedAsset = null
        }
        resourceLoader.destroy()
        assetLoader.destroy()
    }

    private fun readModelBytes(): ByteArray? {
        val externalDir = context.getExternalFilesDir("models")
        if (externalDir != null) {
            val externalFile = File(externalDir, "truck.glb")
            if (externalFile.exists() && externalFile.isFile && externalFile.length() > 0L) {
                Log.i(TAG, "Loading external truck model: ${externalFile.absolutePath}")
                return runCatching { externalFile.readBytes() }.getOrNull()
            }
        }

        return runCatching {
            context.assets.open(MODEL_RELATIVE_PATH).use { it.readBytes() }
        }.getOrNull()
    }
}
