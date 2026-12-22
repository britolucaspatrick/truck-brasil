package com.insight.truckbrasil.sim

import java.io.Closeable
import kotlin.math.abs

enum class CameraMode(val label: String) {
    CHASE("Perseguição"),
    CAB("Cabine"),
    ORBIT("Externa");

    fun next(): CameraMode = when (this) {
        CHASE -> CAB
        CAB -> ORBIT
        ORBIT -> CHASE
    }

    companion object {
        fun fromName(name: String?): CameraMode =
            entries.firstOrNull { it.name == name } ?: CHASE
    }
}

data class VehicleInput(
    val throttle: Float = 0f,
    val steering: Float = 0f,
    val brake: Float = 0f,
    val handbrake: Boolean = false,
    val engineRunning: Boolean = true
) {
    fun clamped(): VehicleInput = VehicleInput(
        throttle = throttle.coerceIn(-1f, 1f),
        steering = steering.coerceIn(-1f, 1f),
        brake = brake.coerceIn(0f, 1f),
        handbrake = handbrake,
        engineRunning = engineRunning
    )
}

data class TelemetrySnapshot(
    val speedKmh: Float = 0f,
    val rpm: Float = 600f,
    val gear: Int = 0,
    val throttle: Float = 0f,
    val brake: Float = 0f,
    val steering: Float = 0f,
    val engineRunning: Boolean = true,
    val fuelPercent: Float = 100f,
    val airPressureBar: Float = 8.5f
) {
    val gearLabel: String
        get() = when {
            gear < 0 -> "R"
            gear == 0 -> "N"
            else -> gear.toString()
        }

    val rpmNormalized: Float
        get() = (rpm / MAX_DISPLAY_RPM).coerceIn(0f, 1f)

    val displaySpeedKmh: Int
        get() = abs(speedKmh).toInt()

    companion object {
        const val BUFFER_SIZE = 9
        const val MAX_DISPLAY_RPM = 2200f

        fun fromFloatArray(buffer: FloatArray): TelemetrySnapshot {
            require(buffer.size >= BUFFER_SIZE) {
                "Telemetry buffer must have at least $BUFFER_SIZE elements, got ${buffer.size}"
            }
            return TelemetrySnapshot(
                speedKmh = buffer[0],
                rpm = buffer[1],
                gear = buffer[2].toInt(),
                throttle = buffer[3],
                brake = buffer[4],
                steering = buffer[5],
                engineRunning = buffer[6] > 0.5f,
                fuelPercent = buffer[7],
                airPressureBar = buffer[8]
            )
        }
    }
}

/**
 * Zero-allocation JNI bridge into the C++20 native simulation engine (Jolt Physics + EnTT + Oboe).
 */
class NativeSimBridge : Closeable {

    companion object {
        const val POSE_ENTITY_COUNT = 14 // 1 tractor + 6 wheels + 1 trailer + 6 wheels
        const val FLOATS_PER_POSE = 7    // pos(3) + quat(4)
        const val POSE_BUFFER_SIZE = POSE_ENTITY_COUNT * FLOATS_PER_POSE

        init {
            System.loadLibrary("trucksim")
        }
    }

    private var nativeHandle: Long = nativeCreate()

    val poseBuffer: FloatArray = FloatArray(POSE_BUFFER_SIZE)
    val telemetryBuffer: FloatArray = FloatArray(TelemetrySnapshot.BUFFER_SIZE)

    @Volatile
    var isClosed: Boolean = false
        private set

    fun startAudio() {
        val handle = nativeHandle
        if (handle != 0L) nativeStartAudio(handle)
    }

    fun stopAudio() {
        val handle = nativeHandle
        if (handle != 0L) nativeStopAudio(handle)
    }

    fun setAudioEnabled(enabled: Boolean) {
        val handle = nativeHandle
        if (handle != 0L) nativeSetAudioEnabled(handle, enabled)
    }

    fun setInput(input: VehicleInput) {
        val handle = nativeHandle
        if (handle == 0L) return
        val clamped = input.clamped()
        nativeSetInput(
            handle,
            clamped.throttle,
            clamped.steering,
            clamped.brake,
            clamped.handbrake,
            clamped.engineRunning
        )
    }

    fun step(deltaSeconds: Float) {
        val handle = nativeHandle
        if (handle != 0L) {
            nativeStep(handle, deltaSeconds)
        }
    }

    fun readPoses(): Int {
        val handle = nativeHandle
        if (handle == 0L) return 0
        return nativeReadPoses(handle, poseBuffer)
    }

    fun readTelemetry(): TelemetrySnapshot {
        val handle = nativeHandle
        if (handle == 0L) return TelemetrySnapshot()
        val count = nativeReadTelemetry(handle, telemetryBuffer)
        return if (count >= TelemetrySnapshot.BUFFER_SIZE) {
            TelemetrySnapshot.fromFloatArray(telemetryBuffer)
        } else {
            TelemetrySnapshot()
        }
    }

    override fun close() {
        if (isClosed) return
        isClosed = true
        val handle = nativeHandle
        nativeHandle = 0L
        if (handle != 0L) {
            nativeDestroy(handle)
        }
    }

    private external fun nativeCreate(): Long
    private external fun nativeDestroy(handle: Long)
    private external fun nativeStartAudio(handle: Long)
    private external fun nativeStopAudio(handle: Long)
    private external fun nativeSetAudioEnabled(handle: Long, enabled: Boolean)
    private external fun nativeSetInput(
        handle: Long,
        throttle: Float,
        steering: Float,
        brake: Float,
        handbrake: Boolean,
        engineRunning: Boolean
    )
    private external fun nativeStep(handle: Long, deltaSeconds: Float)
    private external fun nativeReadPoses(handle: Long, outPoses: FloatArray): Int
    private external fun nativeReadTelemetry(handle: Long, outTelemetry: FloatArray): Int
}
