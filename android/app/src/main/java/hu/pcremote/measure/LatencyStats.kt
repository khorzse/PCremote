package hu.pcremote.measure

import java.util.Locale
import kotlin.math.floor
import kotlin.math.sqrt

data class LatencySample(val seq: Long, val rttMs: Double?, val tSendNs: Long)

data class LatencySummary(
    val n: Int, val lost: Int,
    val median: Double, val mean: Double, val std: Double, val p95: Double, val min: Double, val max: Double
)

/**
 * A telefon ugyanúgy dobja el a tíz bemelegítő mintát, ugyanúgy számolja a mintaszórást és ugyanazzal az
 * interpolációval a percentiliseket, mint a pandas-alapú kiértékelés.
 */
object LatencyStats {
    const val WARMUP = 10

    const val CSV_HEADER = "label,seq,rtt_ms,t_send_ns\n"

    fun summarize(samples: List<LatencySample>): LatencySummary? {
        val kept = samples.drop(WARMUP)
        val values = kept.mapNotNull { it.rttMs }.sorted()
        if (values.isEmpty()) return null
        val mean = values.average()
        val std = if (values.size < 2) 0.0 else sqrt(values.sumOf { (it - mean) * (it - mean) } / (values.size - 1))
        return LatencySummary(
            n = values.size, lost = kept.count { it.rttMs == null },
            median = quantile(values, 0.5), mean = mean, std = std, p95 = quantile(values, 0.95),
            min = values.first(), max = values.last()
        )
    }

    fun quantile(sorted: List<Double>, q: Double): Double {
        val pos = (sorted.size - 1) * q
        val lo = floor(pos).toInt()
        val hi = minOf(lo + 1, sorted.lastIndex)
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo)
    }

    fun csv(label: String, samples: List<LatencySample>): String {
        val safe = cleanLabel(label)
        return buildString {
            append(CSV_HEADER)
            for (s in samples) {
                append(safe).append(',').append(s.seq).append(',')
                s.rttMs?.let { append(String.format(Locale.ROOT, "%.3f", it)) }
                append(',').append(s.tSendNs).append('\n')
            }
        }
    }

    fun cleanLabel(label: String): String =
        label.trim().map { if (it.isLetterOrDigit() || it == '-' || it == '_') it else '_' }.joinToString("").ifEmpty { "meres" }
}
