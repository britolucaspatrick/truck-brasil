package com.insight.truckbrasil

import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.TelemetrySnapshot
import com.insight.truckbrasil.sim.VehicleInput
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class TelemetrySnapshotTest {

    @Test
    fun parsesTelemetryBufferAccurately() {
        val raw = floatArrayOf(
            78.4f,   // speedKmh
            1520f,   // rpm
            9f,      // gear
            0.75f,   // throttle
            0.0f,    // brake
            -0.35f,  // steering
            1.0f,    // engineRunning
            84.5f,   // fuelPercent
            8.2f     // airPressureBar
        )

        val snapshot = TelemetrySnapshot.fromFloatArray(raw)

        assertEquals(78.4f, snapshot.speedKmh, 0.001f)
        assertEquals(78, snapshot.displaySpeedKmh)
        assertEquals(1520f, snapshot.rpm, 0.001f)
        assertEquals(9, snapshot.gear)
        assertEquals("9", snapshot.gearLabel)
        assertEquals(0.75f, snapshot.throttle, 0.001f)
        assertEquals(0.0f, snapshot.brake, 0.001f)
        assertEquals(-0.35f, snapshot.steering, 0.001f)
        assertTrue(snapshot.engineRunning)
        assertEquals(84.5f, snapshot.fuelPercent, 0.001f)
        assertEquals(8.2f, snapshot.airPressureBar, 0.001f)
    }

    @Test
    fun formatsSpecialGearLabelsAndClampsRpm() {
        assertEquals("R", TelemetrySnapshot(gear = -1).gearLabel)
        assertEquals("N", TelemetrySnapshot(gear = 0).gearLabel)
        assertEquals("12", TelemetrySnapshot(gear = 12).gearLabel)
        assertEquals(0.0f, TelemetrySnapshot(rpm = -100f).rpmNormalized, 0.001f)
        assertEquals(1.0f, TelemetrySnapshot(rpm = 3500f).rpmNormalized, 0.001f)
        assertFalse(TelemetrySnapshot.fromFloatArray(FloatArray(9) { 0f }).engineRunning)
    }

    @Test(expected = IllegalArgumentException::class)
    fun rejectsTooShortTelemetryBuffer() {
        TelemetrySnapshot.fromFloatArray(FloatArray(4))
    }

    @Test
    fun clampsVehicleInputRanges() {
        val clamped = VehicleInput(
            throttle = 2.5f,
            steering = -3.0f,
            brake = 1.8f,
            handbrake = true,
            engineRunning = true
        ).clamped()

        assertEquals(1.0f, clamped.throttle, 0.001f)
        assertEquals(-1.0f, clamped.steering, 0.001f)
        assertEquals(1.0f, clamped.brake, 0.001f)
        assertTrue(clamped.handbrake)
    }

    @Test
    fun cyclesCameraModesInOrder() {
        assertEquals(CameraMode.CAB, CameraMode.CHASE.next())
        assertEquals(CameraMode.ORBIT, CameraMode.CAB.next())
        assertEquals(CameraMode.CHASE, CameraMode.ORBIT.next())
        assertEquals(CameraMode.CHASE, CameraMode.fromName("UNKNOWN"))
    }
}
