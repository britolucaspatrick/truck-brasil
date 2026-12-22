package com.insight.truckbrasil.data

import android.content.Context
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import com.insight.truckbrasil.render.TimeOfDay
import com.insight.truckbrasil.sim.CameraMode
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map

private val Context.simDataStore: DataStore<Preferences> by preferencesDataStore(name = "truck_brasil_prefs")

data class SimulatorPreferences(
    val audioEnabled: Boolean = true,
    val cameraMode: CameraMode = CameraMode.CHASE,
    val timeOfDay: TimeOfDay = TimeOfDay.DAY
)

class PreferencesRepository(private val context: Context) {

    private object Keys {
        val AUDIO_ENABLED = booleanPreferencesKey("audio_enabled")
        val CAMERA_MODE = stringPreferencesKey("camera_mode")
        val TIME_OF_DAY = stringPreferencesKey("time_of_day")
    }

    val preferences: Flow<SimulatorPreferences> = context.simDataStore.data.map { prefs ->
        SimulatorPreferences(
            audioEnabled = prefs[Keys.AUDIO_ENABLED] ?: true,
            cameraMode = CameraMode.fromName(prefs[Keys.CAMERA_MODE]),
            timeOfDay = TimeOfDay.fromName(prefs[Keys.TIME_OF_DAY])
        )
    }

    suspend fun setAudioEnabled(enabled: Boolean) {
        context.simDataStore.edit { prefs ->
            prefs[Keys.AUDIO_ENABLED] = enabled
        }
    }

    suspend fun setCameraMode(mode: CameraMode) {
        context.simDataStore.edit { prefs ->
            prefs[Keys.CAMERA_MODE] = mode.name
        }
    }

    suspend fun setTimeOfDay(mode: TimeOfDay) {
        context.simDataStore.edit { prefs ->
            prefs[Keys.TIME_OF_DAY] = mode.name
        }
    }
}
