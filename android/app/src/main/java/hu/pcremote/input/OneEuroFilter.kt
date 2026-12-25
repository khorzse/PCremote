package hu.pcremote.input

import kotlin.math.PI
import kotlin.math.abs

/**
 * A szűrő lassú mozgásnál erősebben simít, gyors mozgásnál pedig nagyobb vágási frekvenciával csökkenti a késést. Nem
 * növekvő időbélyegnél az előző eredményt tartjuk meg.
 */
class OneEuroFilter(var minCutoff: Double = 1.0, var beta: Double = 0.0, var dCutoff: Double = 1.0) {
    private var xPrev = Double.NaN
    private var dxPrev = 0.0
    private var tPrev = 0L

    private fun alpha(cutoff: Double, dt: Double): Double {
        val tau = 1.0 / (2 * PI * cutoff)
        return 1.0 / (1.0 + tau / dt)
    }

    fun filter(x: Double, tNs: Long): Double {
        if (xPrev.isNaN()) { xPrev = x; tPrev = tNs; return x }
        val dt = (tNs - tPrev) / 1e9
        if (dt <= 0) return xPrev
        tPrev = tNs
        val ad = alpha(dCutoff, dt)
        val edx = ad * ((x - xPrev) / dt) + (1 - ad) * dxPrev
        dxPrev = edx
        val a = alpha(minCutoff + beta * abs(edx), dt)
        xPrev = a * x + (1 - a) * xPrev
        return xPrev
    }

    fun reset() { xPrev = Double.NaN; dxPrev = 0.0 }
}
