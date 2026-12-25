package hu.pcremote.data

import hu.pcremote.input.AirMouse
import hu.pcremote.net.TextMode

data class Settings(
    val touchpadSensitivity: Float = 1.0f,
    val airMouseSensitivity: Float = AirMouse.DEFAULT_SENSITIVITY,
    val airMouseFilter: Boolean = true,
    val naturalScroll: Boolean = true,
    val textMode: TextMode = TextMode.PASTE,
    val lowLatencyWifi: Boolean = true,
    val keyboardLive: Boolean = true
) {
    fun clamped(): Settings = copy(
        touchpadSensitivity = touchpadSensitivity.coerceIn(MIN_SENSITIVITY, MAX_SENSITIVITY),
        airMouseSensitivity = airMouseSensitivity.coerceIn(MIN_SENSITIVITY, MAX_SENSITIVITY)
    )

    companion object {
        const val MIN_SENSITIVITY = 0.5f
        const val MAX_SENSITIVITY = 3.0f
    }
}
