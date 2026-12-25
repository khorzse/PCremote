package hu.pcremote.input

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class OneEuroFilterTest {
    private val step = 20_000_000L

    @Test
    fun constantInput_givesConstantOutput() {
        val f = OneEuroFilter(minCutoff = 1.0, beta = 0.5)
        for (i in 0..100) assertEquals(0.7, f.filter(0.7, i * step), 1e-12)
    }

    @Test
    fun step_responseIsMonotonic_andConverges() {
        val f = OneEuroFilter(minCutoff = 1.0, beta = 0.0)
        f.filter(0.0, 0)
        var prev = 0.0
        for (i in 1..200) {
            val y = f.filter(1.0, i * step)
            assertTrue("$i. minta: $y < $prev", y >= prev)
            assertTrue(y <= 1.0)
            prev = y
        }
        assertEquals(1.0, prev, 1e-3)
    }

    @Test
    fun higherBeta_followsStepFaster() {
        val slow = OneEuroFilter(minCutoff = 1.0, beta = 0.0)
        val fast = OneEuroFilter(minCutoff = 1.0, beta = 1.0)
        slow.filter(0.0, 0); fast.filter(0.0, 0)
        var s = 0.0; var q = 0.0
        for (i in 1..5) { s = slow.filter(1.0, i * step); q = fast.filter(1.0, i * step) }
        assertTrue("beta=1: $q, beta=0: $s", q > s)
    }

    @Test
    fun lowerMinCutoff_smoothsNoiseMore() {
        fun swing(minCutoff: Double): Double {
            val f = OneEuroFilter(minCutoff = minCutoff, beta = 0.0)
            f.filter(0.0, 0)
            var lo = Double.MAX_VALUE; var hi = -Double.MAX_VALUE
            for (i in 1..300) {
                val y = f.filter(if (i % 2 == 0) 0.05 else -0.05, i * step)
                if (i > 200) { lo = minOf(lo, y); hi = maxOf(hi, y) }
            }
            return hi - lo
        }
        assertTrue(swing(0.3) < swing(3.0))
    }

    @Test
    fun nonIncreasingTimestamp_returnsPreviousValue() {
        val f = OneEuroFilter()
        f.filter(0.0, 1_000)
        val y = f.filter(5.0, 1_000)
        assertEquals(0.0, y, 0.0)
    }

    @Test
    fun reset_makesNextSampleTheStartValue() {
        val f = OneEuroFilter()
        f.filter(0.0, 0)
        f.filter(1.0, step)
        f.reset()
        assertEquals(3.0, f.filter(3.0, 2 * step), 0.0)
    }
}
