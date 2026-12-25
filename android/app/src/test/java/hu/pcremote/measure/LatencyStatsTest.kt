package hu.pcremote.measure

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class LatencyStatsTest {
    private fun samples(vararg rtts: Double?): List<LatencySample> =
        (List(10) { 1000.0 } + rtts.toList()).mapIndexed { i, r -> LatencySample(i + 1L, r, 1_000L * i) }

    @Test
    fun warmup_isDropped() {
        val s = LatencyStats.summarize(samples(5.0, 7.0))!!
        assertEquals(2, s.n)
        assertEquals(7.0, s.max, 0.0)
    }

    @Test
    fun median_oddAndEven() {
        assertEquals(5.0, LatencyStats.summarize(samples(9.0, 5.0, 1.0))!!.median, 1e-12)
        assertEquals(4.0, LatencyStats.summarize(samples(1.0, 3.0, 5.0, 7.0))!!.median, 1e-12)
    }

    @Test
    fun p95_linearInterpolation_likePandas() {
        val s = LatencyStats.summarize(samples(*(1..20).map { it.toDouble() }.toTypedArray()))!!
        assertEquals(19.05, s.p95, 1e-12)
        assertEquals(10.5, s.median, 1e-12)
    }

    @Test
    fun mean_andSampleStd() {
        val s = LatencyStats.summarize(samples(2.0, 4.0, 4.0, 4.0, 5.0, 5.0, 7.0, 9.0))!!
        assertEquals(5.0, s.mean, 1e-12)
        assertEquals(kotlin.math.sqrt(32.0 / 7.0), s.std, 1e-12)
        assertEquals(2.0, s.min, 0.0)
    }

    @Test
    fun lostSamples_areCountedButNotInStats() {
        val s = LatencyStats.summarize(samples(5.0, null, 7.0, null))!!
        assertEquals(2, s.n)
        assertEquals(2, s.lost)
        assertEquals(6.0, s.mean, 1e-12)
    }

    @Test
    fun noSamplesAfterWarmup_isNull() {
        assertNull(LatencyStats.summarize(samples()))
        assertNull(LatencyStats.summarize(samples(null, null)))
    }

    @Test
    fun singleSample_hasZeroStd() {
        assertEquals(0.0, LatencyStats.summarize(samples(4.0))!!.std, 0.0)
    }

    @Test
    fun csv_matchesSpecFormat_withEmptyLostRtt() {
        val csv = LatencyStats.csv("5GHz", listOf(LatencySample(1, 6.84, 81234567890), LatencySample(2, null, 81254571022)))
        assertEquals("label,seq,rtt_ms,t_send_ns\n5GHz,1,6.840,81234567890\n5GHz,2,,81254571022\n", csv)
    }

    @Test
    fun label_isMadeSafe() {
        assertEquals("2_4_GHz_nappali", LatencyStats.cleanLabel(" 2,4 GHz nappali "))
        assertEquals("meres", LatencyStats.cleanLabel("  "))
        assertEquals("5GHz-hotspot", LatencyStats.cleanLabel("5GHz-hotspot"))
    }
}
