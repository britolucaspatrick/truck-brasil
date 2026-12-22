package com.insight.truckbrasil

import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.lifecycleScope
import com.insight.truckbrasil.data.PreferencesRepository
import com.insight.truckbrasil.render.FilamentSceneRenderer
import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.NativeSimBridge
import com.insight.truckbrasil.sim.TelemetrySnapshot
import com.insight.truckbrasil.sim.VehicleInput
import com.insight.truckbrasil.ui.TruckSimScreen
import com.insight.truckbrasil.ui.theme.TruckBrasilTheme
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {

    private lateinit var simBridge: NativeSimBridge
    private lateinit var sceneRenderer: FilamentSceneRenderer
    private lateinit var preferencesRepository: PreferencesRepository

    private var telemetryState by mutableStateOf(TelemetrySnapshot())
    private var fpsState by mutableIntStateOf(0)
    private var cameraModeState by mutableStateOf(CameraMode.CHASE)
    private var audioEnabledState by mutableStateOf(true)
    private var handbrakeState by mutableStateOf(false)
    private var engineRunningState by mutableStateOf(true)

    private var steerLeftPressed = false
    private var steerRightPressed = false
    private var throttlePressed = false
    private var brakePressed = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        hideSystemBars()

        preferencesRepository = PreferencesRepository(applicationContext)
        simBridge = NativeSimBridge()
        sceneRenderer = FilamentSceneRenderer(
            context = this,
            simBridge = simBridge,
            onHudUpdate = { snapshot, fps ->
                telemetryState = snapshot
                fpsState = fps
            }
        )

        lifecycleScope.launch {
            val saved = preferencesRepository.preferences.first()
            audioEnabledState = saved.audioEnabled
            cameraModeState = saved.cameraMode
            sceneRenderer.cameraMode = saved.cameraMode
            simBridge.setAudioEnabled(saved.audioEnabled)
        }

        pushVehicleInput()

        setContent {
            TruckBrasilTheme {
                TruckSimScreen(
                    renderer = sceneRenderer,
                    telemetry = telemetryState,
                    fps = fpsState,
                    cameraMode = cameraModeState,
                    engineRunning = engineRunningState,
                    audioEnabled = audioEnabledState,
                    handbrakeOn = handbrakeState,
                    onCycleCamera = {
                        val next = cameraModeState.next()
                        cameraModeState = next
                        sceneRenderer.cameraMode = next
                        lifecycleScope.launch { preferencesRepository.setCameraMode(next) }
                    },
                    onToggleEngine = {
                        engineRunningState = !engineRunningState
                        pushVehicleInput()
                    },
                    onToggleAudio = {
                        val next = !audioEnabledState
                        audioEnabledState = next
                        simBridge.setAudioEnabled(next)
                        lifecycleScope.launch { preferencesRepository.setAudioEnabled(next) }
                    },
                    onToggleHandbrake = {
                        handbrakeState = !handbrakeState
                        pushVehicleInput()
                    },
                    onSteerLeftChanged = {
                        steerLeftPressed = it
                        pushVehicleInput()
                    },
                    onSteerRightChanged = {
                        steerRightPressed = it
                        pushVehicleInput()
                    },
                    onThrottleChanged = {
                        throttlePressed = it
                        pushVehicleInput()
                    },
                    onBrakeChanged = {
                        brakePressed = it
                        pushVehicleInput()
                    }
                )
            }
        }
    }

    override fun onResume() {
        super.onResume()
        hideSystemBars()
        simBridge.startAudio()
        sceneRenderer.resume()
    }

    override fun onPause() {
        sceneRenderer.pause()
        simBridge.stopAudio()
        super.onPause()
    }

    override fun onDestroy() {
        sceneRenderer.destroy()
        simBridge.close()
        super.onDestroy()
    }

    private fun pushVehicleInput() {
        val steering = when {
            steerLeftPressed && !steerRightPressed -> -1f
            steerRightPressed && !steerLeftPressed -> 1f
            else -> 0f
        }
        val throttle = if (throttlePressed) 1f else 0f
        val brake = if (brakePressed) 1f else 0f
        simBridge.setInput(
            VehicleInput(
                throttle = throttle,
                steering = steering,
                brake = brake,
                handbrake = handbrakeState,
                engineRunning = engineRunningState
            )
        )
    }

    private fun hideSystemBars() {
        val controller = WindowCompat.getInsetsController(window, window.decorView)
        controller.systemBarsBehavior =
            WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        controller.hide(WindowInsetsCompat.Type.systemBars())
    }
}
