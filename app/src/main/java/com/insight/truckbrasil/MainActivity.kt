package com.insight.truckbrasil

import android.os.Bundle
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.OnBackPressedCallback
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
import com.insight.truckbrasil.render.TimeOfDay
import com.insight.truckbrasil.sim.CameraMode
import com.insight.truckbrasil.sim.NativeSimBridge
import com.insight.truckbrasil.sim.TelemetrySnapshot
import com.insight.truckbrasil.sim.VehicleInput
import com.insight.truckbrasil.ui.TruckSimScreen
import com.insight.truckbrasil.ui.theme.TruckBrasilTheme
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {

    private lateinit var simBridge: NativeSimBridge
    private lateinit var sceneRenderer: FilamentSceneRenderer
    private lateinit var preferencesRepository: PreferencesRepository

    private var telemetryState by mutableStateOf(TelemetrySnapshot())
    private var fpsState by mutableIntStateOf(0)
    private var cameraModeState by mutableStateOf(CameraMode.CHASE)
    private var timeOfDayState by mutableStateOf(TimeOfDay.DAY)
    private var audioEnabledState by mutableStateOf(true)
    private var handbrakeState by mutableStateOf(false)
    private var engineRunningState by mutableStateOf(true)
    private var exitHintVisibleState by mutableStateOf(false)
    private var lastBackPressMs = 0L
    private var exitHintJob: Job? = null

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
            timeOfDayState = saved.timeOfDay
            sceneRenderer.cameraMode = saved.cameraMode
            sceneRenderer.setTimeOfDay(saved.timeOfDay)
            simBridge.setAudioEnabled(saved.audioEnabled)
        }

        pushVehicleInput()

        onBackPressedDispatcher.addCallback(
            this,
            object : OnBackPressedCallback(true) {
                override fun handleOnBackPressed() {
                    val now = System.currentTimeMillis()
                    if (now - lastBackPressMs < 2000L) {
                        finish()
                    } else {
                        lastBackPressMs = now
                        exitHintVisibleState = true
                        exitHintJob?.cancel()
                        exitHintJob = lifecycleScope.launch {
                            delay(2000L)
                            exitHintVisibleState = false
                        }
                    }
                }
            }
        )

        setContent {
            TruckBrasilTheme {
                TruckSimScreen(
                    renderer = sceneRenderer,
                    telemetry = telemetryState,
                    fps = fpsState,
                    cameraMode = cameraModeState,
                    timeOfDay = timeOfDayState,
                    engineRunning = engineRunningState,
                    audioEnabled = audioEnabledState,
                    handbrakeOn = handbrakeState,
                    exitHintVisible = exitHintVisibleState,
                    onCycleCamera = {
                        val next = cameraModeState.next()
                        cameraModeState = next
                        sceneRenderer.cameraMode = next
                        lifecycleScope.launch { preferencesRepository.setCameraMode(next) }
                    },
                    onCycleTimeOfDay = {
                        val next = timeOfDayState.next()
                        timeOfDayState = next
                        sceneRenderer.setTimeOfDay(next)
                        lifecycleScope.launch { preferencesRepository.setTimeOfDay(next) }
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

    override fun dispatchTouchEvent(ev: MotionEvent): Boolean {
        // Prevent right-click / mouse Back button forwarded by scrcpy from triggering system back.
        val blockedButtons = MotionEvent.BUTTON_SECONDARY or
            MotionEvent.BUTTON_BACK or
            MotionEvent.BUTTON_STYLUS_PRIMARY
        if ((ev.buttonState and blockedButtons) != 0) {
            return true
        }
        return super.dispatchTouchEvent(ev)
    }

    override fun dispatchGenericMotionEvent(ev: MotionEvent): Boolean {
        val blockedButtons = MotionEvent.BUTTON_SECONDARY or
            MotionEvent.BUTTON_BACK or
            MotionEvent.BUTTON_STYLUS_PRIMARY
        if ((ev.buttonState and blockedButtons) != 0) {
            return true
        }
        return super.dispatchGenericMotionEvent(ev)
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        when (keyCode) {
            KeyEvent.KEYCODE_W, KeyEvent.KEYCODE_DPAD_UP -> {
                throttlePressed = true
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_S, KeyEvent.KEYCODE_DPAD_DOWN -> {
                brakePressed = true
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_A, KeyEvent.KEYCODE_DPAD_LEFT -> {
                steerLeftPressed = true
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_D, KeyEvent.KEYCODE_DPAD_RIGHT -> {
                steerRightPressed = true
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_SPACE -> {
                if (event.repeatCount == 0) {
                    handbrakeState = !handbrakeState
                    pushVehicleInput()
                }
                return true
            }
            KeyEvent.KEYCODE_C -> {
                if (event.repeatCount == 0) {
                    val next = cameraModeState.next()
                    cameraModeState = next
                    sceneRenderer.cameraMode = next
                    lifecycleScope.launch { preferencesRepository.setCameraMode(next) }
                }
                return true
            }
            KeyEvent.KEYCODE_E -> {
                if (event.repeatCount == 0) {
                    engineRunningState = !engineRunningState
                    pushVehicleInput()
                }
                return true
            }
            KeyEvent.KEYCODE_T -> {
                if (event.repeatCount == 0) {
                    val next = timeOfDayState.next()
                    timeOfDayState = next
                    sceneRenderer.setTimeOfDay(next)
                    lifecycleScope.launch { preferencesRepository.setTimeOfDay(next) }
                }
                return true
            }
        }
        return super.onKeyDown(keyCode, event)
    }

    override fun onKeyUp(keyCode: Int, event: KeyEvent): Boolean {
        when (keyCode) {
            KeyEvent.KEYCODE_W, KeyEvent.KEYCODE_DPAD_UP -> {
                throttlePressed = false
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_S, KeyEvent.KEYCODE_DPAD_DOWN -> {
                brakePressed = false
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_A, KeyEvent.KEYCODE_DPAD_LEFT -> {
                steerLeftPressed = false
                pushVehicleInput()
                return true
            }
            KeyEvent.KEYCODE_D, KeyEvent.KEYCODE_DPAD_RIGHT -> {
                steerRightPressed = false
                pushVehicleInput()
                return true
            }
        }
        return super.onKeyUp(keyCode, event)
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
