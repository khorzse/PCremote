package hu.pcremote.measure

import org.junit.Assert.assertEquals
import org.junit.Test
import java.io.File
import java.util.Locale

/**
 * A teszt csak a Kotlin LatencyStats eredményét számolja újra. Ezt egy korábbi, pandas 3.1.0-val futtatott kiértékelés
 * beégetett referenciaértékeihez hasonlítja két tizedes pontossággal; az analyze.py a teszt futásakor nem indul el,
 * ezért annak későbbi módosításait ez az ellenőrzés nem követi.
 */
class LatencyCrossCheckTest {
    private fun load(): List<LatencySample> =
        File("../../tools/latency/testdata/meres_teszt.csv").readLines().drop(1).map { line ->
            val f = line.split(',')
            LatencySample(f[1].toLong(), f[2].ifEmpty { null }?.toDouble(), f[3].toLong())
        }

    @Test
    fun sampleCsv_matchesAnalyzePy() {
        val s = LatencyStats.summarize(load())!!
        assertEquals(188, s.n)
        assertEquals(2, s.lost)
        assertEquals("5.46", r(s.median))
        assertEquals("7.12", r(s.mean))
        assertEquals("7.60", r(s.std))
        assertEquals("9.42", r(s.p95))
        assertEquals("4.00", r(s.min))
        assertEquals("59.46", r(s.max))
    }

    private fun r(x: Double) = String.format(Locale.ROOT, "%.2f", x)
}
