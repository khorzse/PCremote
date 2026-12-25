package hu.pcremote.input

import kotlin.math.abs
import kotlin.math.min

/**
 * A telefon elfordulását a megfelelő giroszkóptengelyekből számítjuk, a kis értékeket holtsáv szűri, az érzékenység
 * pedig képpont/radián erősítést ad. A levágott törtrész megmarad a következő mintára.
 */
class AirMouse(var sensitivity: Float = DEFAULT_SENSITIVITY, var useFilter: Boolean = true) {
    private val fx = OneEuroFilter(DEFAULT_MIN_CUTOFF, DEFAULT_BETA)
    private val fz = OneEuroFilter(DEFAULT_MIN_CUTOFF, DEFAULT_BETA)
    private var tPrev = 0L
    private var remX = 0.0
    private var remY = 0.0

    fun setFilterParams(minCutoff: Double, beta: Double) {
        fx.minCutoff = minCutoff; fx.beta = beta
        fz.minCutoff = minCutoff; fz.beta = beta
    }

    val filterParams: Triple<Double, Double, Double> get() = Triple(fx.minCutoff, fx.beta, fx.dCutoff)

    fun onGyro(wx: Float, wz: Float, tNs: Long): Pair<Int, Int> {
        if (tPrev == 0L) { tPrev = tNs; return 0 to 0 }
        // A túl nagy mintaközt 50 ms-nál levágjuk, hogy egy késve érkező szenzorcsomag ne rántsa el a kurzort.
        val dt = min((tNs - tPrev) / 1e9, MAX_DT_S)
        tPrev = tNs
        if (dt <= 0) return 0 to 0
        val ox = dead(if (useFilter) fx.filter(wx.toDouble(), tNs) else wx.toDouble())
        val oz = dead(if (useFilter) fz.filter(wz.toDouble(), tNs) else wz.toDouble())
        val g = GAIN_PX_PER_RAD * sensitivity
        val mx = -oz * dt * g + remX
        val my = -ox * dt * g + remY
        val ix = mx.toInt(); val iy = my.toInt()
        remX = mx - ix; remY = my - iy
        return ix to iy
    }

    fun release() { tPrev = 0L; remX = 0.0; remY = 0.0; fx.reset(); fz.reset() }

    private fun dead(w: Double) = if (abs(w) < DEAD_ZONE) 0.0 else w

    companion object {
        /**
         * Ezek kézi hangolással kialakított alapértékek. Más telefon szenzora eltérhet, ezért az érzékenység
         * felhasználói beállítás marad.
         */
        const val DEFAULT_MIN_CUTOFF = 1.0
        const val DEFAULT_BETA = 0.5
        const val DEFAULT_SENSITIVITY = 2f
        const val DEAD_ZONE = 0.02
        const val GAIN_PX_PER_RAD = 1500.0
        const val MAX_DT_S = 0.05
    }
}
