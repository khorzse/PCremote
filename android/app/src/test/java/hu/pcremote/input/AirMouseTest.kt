package hu.pcremote.input

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class AirMouseTest {
    private val step = 20_000_000L

    private fun AirMouse.run(wx: Float, wz: Float, n: Int, start: Long = 1L): Pair<Int, Int> {
        var sx = 0; var sy = 0
        for (i in 0 until n) {
            val (dx, dy) = onGyro(wx, wz, start + i * step)
            sx += dx; sy += dy
        }
        return sx to sy
    }

    @Test
    fun insideDeadZone_noMovement() {
        val m = AirMouse(sensitivity = 1f, useFilter = false)
        assertEquals(0 to 0, m.run(0.019f, -0.019f, 100))
        val filtered = AirMouse(useFilter = true)
        assertEquals(0 to 0, filtered.run(0.015f, 0.015f, 100))
    }

    @Test
    fun axes_yawMovesHorizontally_pitchVertically_withSpecSigns() {
        val m = AirMouse(sensitivity = 1f, useFilter = false)
        val (x, y) = m.run(0f, 0.5f, 11)
        assertEquals(-150, x)
        assertEquals(0, y)
        m.release()
        val (x2, y2) = m.run(-0.5f, 0f, 11)
        assertEquals(0, x2)
        assertEquals(150, y2)
    }

    @Test
    fun fraction_isNotLost() {
        val m = AirMouse(sensitivity = 1f, useFilter = false)
        val (x, _) = m.run(0f, -0.05f, 101)
        assertEquals(150, x)
    }

    @Test
    fun sensitivity_scalesGain() {
        val m = AirMouse(sensitivity = 2f, useFilter = false)
        assertEquals(300 to 0, m.run(0f, -0.5f, 11))
    }

    @Test
    fun longGap_isClampedTo50ms() {
        val m = AirMouse(sensitivity = 1f, useFilter = false)
        m.onGyro(0f, -1f, 1L)
        val (x, _) = m.onGyro(0f, -1f, 1L + 2_000_000_000L)
        assertEquals(75, x)
    }

    @Test
    fun release_resetsStartAndRemainder() {
        val m = AirMouse(sensitivity = 1f, useFilter = false)
        m.run(0f, -0.05f, 2)
        m.release()
        assertEquals(0 to 0, m.onGyro(0f, -0.05f, 10 * step))
        assertEquals(1 to 0, m.onGyro(0f, -0.05f, 11 * step))
    }

    @Test
    fun filter_smoothsJitter_comparedToRaw() {
        fun travel(useFilter: Boolean): Int {
            val m = AirMouse(sensitivity = 1f, useFilter = useFilter).apply { setFilterParams(minCutoff = 0.5, beta = 0.0) }
            var total = 0
            for (i in 0..200) total += kotlin.math.abs(m.onGyro(0f, if (i % 2 == 0) 0.1f else -0.1f, 1L + i * step).first)
            return total
        }
        assertTrue(travel(true) < travel(false))
    }

    @Test
    fun defaults_areTheTunedValues() {
        val m = AirMouse()
        assertEquals(Triple(1.0, 0.5, 1.0), m.filterParams)
        assertEquals(2f, m.sensitivity)
        assertTrue(m.useFilter)
    }

    @Test
    fun setFilterParams_appliesToBothAxes() {
        val m = AirMouse()
        m.setFilterParams(0.4, 0.2)
        assertEquals(Triple(0.4, 0.2, 1.0), m.filterParams)
    }
}
