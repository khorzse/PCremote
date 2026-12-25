package hu.pcremote.data

import hu.pcremote.net.TextMode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class SettingsTest {
    @Test
    fun defaults_matchSpec() {
        val s = Settings()
        assertEquals(1.0f, s.touchpadSensitivity)
        assertEquals(2.0f, s.airMouseSensitivity)
        assertTrue(s.airMouseFilter)
        assertTrue(s.naturalScroll)
        assertEquals(TextMode.PASTE, s.textMode)
        assertTrue(s.lowLatencyWifi)
    }

    @Test
    fun clamped_keepsSensitivityBetween05And30() {
        val s = Settings(touchpadSensitivity = 0.1f, airMouseSensitivity = 9f).clamped()
        assertEquals(0.5f, s.touchpadSensitivity)
        assertEquals(3.0f, s.airMouseSensitivity)
        assertEquals(Settings(touchpadSensitivity = 1.7f), Settings(touchpadSensitivity = 1.7f).clamped())
    }
}
