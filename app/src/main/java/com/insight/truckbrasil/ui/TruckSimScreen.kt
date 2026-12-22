package com.insight.truckbrasil.ui

import android.view.SurfaceView
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.viewinterop.AndroidView
import com.insight.truckbrasil.render.FilamentSceneRenderer
import com.insight.truckbrasil.render.TimeOfDay
import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.TelemetrySnapshot

@Composable
fun TruckSimScreen(
    renderer: FilamentSceneRenderer,
    telemetry: TelemetrySnapshot,
    fps: Int,
    cameraMode: CameraMode,
    timeOfDay: TimeOfDay,
    engineRunning: Boolean,
    audioEnabled: Boolean,
    handbrakeOn: Boolean,
    exitHintVisible: Boolean,
    onCycleCamera: () -> Unit,
    onCycleTimeOfDay: () -> Unit,
    onToggleEngine: () -> Unit,
    onToggleAudio: () -> Unit,
    onToggleHandbrake: () -> Unit,
    onSteerLeftChanged: (Boolean) -> Unit,
    onSteerRightChanged: (Boolean) -> Unit,
    onThrottleChanged: (Boolean) -> Unit,
    onBrakeChanged: (Boolean) -> Unit
) {
    Box(modifier = Modifier.fillMaxSize()) {
        AndroidView(
            modifier = Modifier.fillMaxSize(),
            factory = { context ->
                SurfaceView(context).also { surfaceView ->
                    renderer.attachTo(surfaceView)
                }
            }
        )

        HudOverlay(
            telemetry = telemetry,
            fps = fps,
            cameraMode = cameraMode,
            timeOfDay = timeOfDay,
            engineRunning = engineRunning,
            audioEnabled = audioEnabled,
            handbrakeOn = handbrakeOn,
            exitHintVisible = exitHintVisible,
            onCycleCamera = onCycleCamera,
            onCycleTimeOfDay = onCycleTimeOfDay,
            onToggleEngine = onToggleEngine,
            onToggleAudio = onToggleAudio,
            onToggleHandbrake = onToggleHandbrake,
            onSteerLeftChanged = onSteerLeftChanged,
            onSteerRightChanged = onSteerRightChanged,
            onThrottleChanged = onThrottleChanged,
            onBrakeChanged = onBrakeChanged
        )
    }
}
