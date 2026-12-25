package hu.pcremote.input

import java.util.Locale

class GyroRecorder(
    private val minCutoff: Double,
    private val beta: Double,
    private val dCutoff: Double,
    private val sensitivity: Float,
    private val filterOn: Boolean,
    private val durationNs: Long = DEFAULT_DURATION_NS
) {
    private val fx = OneEuroFilter(minCutoff, beta, dCutoff)
    private val fz = OneEuroFilter(minCutoff, beta, dCutoff)
    private val rows = StringBuilder(HEADER)
    private var startNs = -1L

    var count = 0; private set

    var finished = false; private set

    fun add(tNs: Long, wx: Float, wz: Float): Boolean {
        if (finished) return false
        if (startNs < 0) startNs = tNs
        if (tNs - startNs >= durationNs) { finished = true; return false }
        val sx = fx.filter(wx.toDouble(), tNs)
        val sz = fz.filter(wz.toDouble(), tNs)
        rows.append(String.format(Locale.ROOT, "%.6f,%d,%.6f,%.6f,%.6f,%.6f,%.4f,%.4f,%.4f,%.2f,%d\n",
            (tNs - startNs) / 1e9, tNs, wx, wz, sx, sz, minCutoff, beta, dCutoff, sensitivity, if (filterOn) 1 else 0))
        count++
        return true
    }

    fun csv(): String = rows.toString()

    companion object {
        const val DEFAULT_DURATION_NS = 10_000_000_000L

        const val HEADER = "t_s,t_ns,wx_raw,wz_raw,wx_filt,wz_filt,min_cutoff,beta,d_cutoff,sensitivity,filter_on\n"
    }
}
