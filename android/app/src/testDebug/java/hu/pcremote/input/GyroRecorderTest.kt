package hu.pcremote.input

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class GyroRecorderTest {
    private val step = 20_000_000L

    @Test
    fun stopsAfterDuration() {
        val r = GyroRecorder(1.0, 0.0, 1.0, 1f, true, durationNs = 100_000_000L)
        var i = 0
        while (r.add(1_000L + i * step, 0.1f, 0.2f)) i++
        assertEquals(5, r.count)
        assertTrue(r.finished)
        assertFalse(r.add(1_000L + 99 * step, 0f, 0f))
    }

    @Test
    fun csv_hasHeader_dotDecimals_andParameters() {
        val r = GyroRecorder(0.5, 0.25, 1.0, 1.5f, false)
        r.add(5_000_000_000L, 0.125f, -0.5f)
        val lines = r.csv().trimEnd().lines()
        assertEquals(GyroRecorder.HEADER.trimEnd(), lines[0])
        assertEquals("0.000000,5000000000,0.125000,-0.500000,0.125000,-0.500000,0.5000,0.2500,1.0000,1.50,0", lines[1])
    }

    @Test
    fun filteredColumn_matchesOneEuroFilter() {
        val r = GyroRecorder(1.0, 0.0, 1.0, 1f, true)
        val input = listOf(0.0f, 1.0f, 1.0f, 1.0f)
        input.forEachIndexed { i, w -> r.add(i * step + 1, w, 0f) }
        val last = r.csv().trimEnd().lines().last().split(',')
        val expected = OneEuroFilter(1.0, 0.0, 1.0).let { g -> input.mapIndexed { i, w -> g.filter(w.toDouble(), i * step + 1) }.last() }
        assertEquals(expected, last[4].toDouble(), 1e-6)
    }
}
