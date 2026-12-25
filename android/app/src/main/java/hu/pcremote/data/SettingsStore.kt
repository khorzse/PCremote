package hu.pcremote.data

import android.content.Context
import androidx.datastore.preferences.core.MutablePreferences
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.floatPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import hu.pcremote.net.TextMode
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map

private val Context.settingsDataStore by preferencesDataStore(name = "settings")

class SettingsStore(private val context: Context) {
    val settings: Flow<Settings> = context.settingsDataStore.data.map(::read)

    suspend fun update(change: (Settings) -> Settings) {
        context.settingsDataStore.edit { p -> write(p, change(read(p)).clamped()) }
    }

    private fun read(p: Preferences): Settings {
        val d = Settings()
        return Settings(
            touchpadSensitivity = p[TOUCHPAD] ?: d.touchpadSensitivity,
            airMouseSensitivity = p[AIR_MOUSE] ?: d.airMouseSensitivity,
            airMouseFilter = p[FILTER] ?: d.airMouseFilter,
            naturalScroll = p[NATURAL_SCROLL] ?: d.naturalScroll,
            textMode = if (p[TEXT_MODE] == TextMode.TYPE.name) TextMode.TYPE else TextMode.PASTE,
            lowLatencyWifi = p[LOW_LATENCY] ?: d.lowLatencyWifi,
            keyboardLive = p[KEYBOARD_LIVE] ?: d.keyboardLive
        ).clamped()
    }

    private fun write(p: MutablePreferences, s: Settings) {
        p[TOUCHPAD] = s.touchpadSensitivity
        p[AIR_MOUSE] = s.airMouseSensitivity
        p[FILTER] = s.airMouseFilter
        p[NATURAL_SCROLL] = s.naturalScroll
        p[TEXT_MODE] = s.textMode.name
        p[LOW_LATENCY] = s.lowLatencyWifi
        p[KEYBOARD_LIVE] = s.keyboardLive
    }

    private companion object {
        val TOUCHPAD = floatPreferencesKey("touchpad_sensitivity")
        val AIR_MOUSE = floatPreferencesKey("air_mouse_sensitivity")
        val FILTER = booleanPreferencesKey("air_mouse_filter")
        val NATURAL_SCROLL = booleanPreferencesKey("natural_scroll")
        val TEXT_MODE = stringPreferencesKey("text_mode")
        val LOW_LATENCY = booleanPreferencesKey("low_latency_wifi")
        val KEYBOARD_LIVE = booleanPreferencesKey("keyboard_live")
    }
}
