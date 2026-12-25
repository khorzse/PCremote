package hu.pcremote.input

import kotlin.math.max
import kotlin.math.min
import kotlin.math.sqrt

data class Touch(val id: Long, val x: Float, val y: Float)

sealed interface TouchpadAction {
    data class Move(val dx: Int, val dy: Int) : TouchpadAction
    data object LeftClick : TouchpadAction
    data object RightClick : TouchpadAction
    data class Scroll(val notches: Int) : TouchpadAction
}

class TouchpadMapper(
    var sensitivity: Float = 1.0f,
    var naturalScroll: Boolean = true,
    private val tapSlopPx: Float,
    private val scrollStepPx: Float = 4 * tapSlopPx
) {
    private enum class Mode { IDLE, ONE, TWO, DONE }

    private var mode = Mode.IDLE
    private var startT = 0L
    private var maxFingers = 0
    private var moved = false
    private val starts = HashMap<Long, Pair<Float, Float>>()

    private var trackedId = 0L
    private var lastX = 0f; private var lastY = 0f; private var lastT = 0L
    private var remX = 0f; private var remY = 0f
    private var committed = false
    private var pendX = 0; private var pendY = 0

    private var scrollIds = 0L to 0L
    private var lastCy = 0f
    private var scrollRem = 0f

    /**
     * A sebességfüggő gyorsítási tényező 1 és 2,5 között változik, ezt még megszorozzuk a 0,5–3,0 között állítható
     * érzékenységgel. A teljes erősítés így 0,5 és 7,5 közé eshet. A képpont alatti maradékot továbbvisszük, különben
     * az apró mozdulatok elvesznének.
     */
    fun map(dxPx: Float, dyPx: Float, dtMs: Float): Pair<Int, Int> {
        val speed = sqrt(dxPx * dxPx + dyPx * dyPx) / max(dtMs, 1f)
        val gain = sensitivity * (1f + 1.5f * min(speed / 1.5f, 1f))
        val fx = dxPx * gain + remX; val fy = dyPx * gain + remY
        val ix = fx.toInt(); val iy = fy.toInt()
        remX = fx - ix; remY = fy - iy
        return ix to iy
    }

    fun onEvent(touches: List<Touch>, tMs: Long): List<TouchpadAction> {
        if (touches.isEmpty()) return if (mode == Mode.IDLE) emptyList() else end(tMs)
        if (mode == Mode.IDLE) begin(tMs)

        maxFingers = max(maxFingers, touches.size)
        for (t in touches) {
            val (sx, sy) = starts.getOrPut(t.id) { t.x to t.y }
            val dx = t.x - sx; val dy = t.y - sy
            if (dx * dx + dy * dy >= tapSlopPx * tapSlopPx) moved = true
        }

        return when (mode) {
            Mode.IDLE, Mode.ONE -> if (touches.size >= 2) startScroll(touches) else oneFinger(touches[0], tMs)
            Mode.TWO -> if (touches.size < 2) { mode = Mode.DONE; emptyList() } else twoFingers(touches)
            Mode.DONE -> emptyList()
        }
    }

    private fun begin(tMs: Long) {
        startT = tMs; maxFingers = 0; moved = false; starts.clear()
        trackedId = Long.MIN_VALUE; remX = 0f; remY = 0f
        committed = false; pendX = 0; pendY = 0
    }

    // A kisebb elmozdulást addig nem küldjük ki, amíg el nem dől, hogy húzás vagy koppintás történik. Így a kattintás
    // alatt nem remeg el a kurzor.
    private fun oneFinger(t: Touch, tMs: Long): List<TouchpadAction> {
        if (mode != Mode.ONE || t.id != trackedId) {
            if (mode == Mode.ONE) { mode = Mode.DONE; return emptyList() }
            mode = Mode.ONE; trackedId = t.id
            lastX = t.x; lastY = t.y; lastT = tMs
            return emptyList()
        }
        val (dx, dy) = map(t.x - lastX, t.y - lastY, (tMs - lastT).toFloat())
        lastX = t.x; lastY = t.y; lastT = tMs
        pendX += dx; pendY += dy
        if (!committed && (moved || tMs - startT >= TAP_MAX_MS)) committed = true
        return if (committed) flushPending() else emptyList()
    }

    private fun flushPending(): List<TouchpadAction> {
        if (pendX == 0 && pendY == 0) return emptyList()
        val move = TouchpadAction.Move(pendX, pendY)
        pendX = 0; pendY = 0
        return listOf(move)
    }

    private fun startScroll(touches: List<Touch>): List<TouchpadAction> {
        mode = Mode.TWO
        pendX = 0; pendY = 0
        scrollIds = touches[0].id to touches[1].id
        lastCy = centroidY(touches) ?: 0f
        scrollRem = 0f
        return emptyList()
    }

    // Görgetésnél a két ujj középpontjának függőleges elmozdulását gyűjtjük. A teljes rovátkák kimennek, a maradék
    // megmarad a következő eseményre.
    private fun twoFingers(touches: List<Touch>): List<TouchpadAction> {
        val cy = centroidY(touches) ?: run { mode = Mode.DONE; return emptyList() }
        scrollRem += cy - lastCy
        lastCy = cy
        val notches = (scrollRem / scrollStepPx).toInt()
        if (notches == 0) return emptyList()
        scrollRem -= notches * scrollStepPx
        return listOf(TouchpadAction.Scroll(if (naturalScroll) notches else -notches))
    }

    private fun centroidY(touches: List<Touch>): Float? {
        val a = touches.firstOrNull { it.id == scrollIds.first } ?: return null
        val b = touches.firstOrNull { it.id == scrollIds.second } ?: return null
        return (a.y + b.y) / 2
    }

    // A kattintás csak az összes ujj felemelésekor dönthető el, mert ekkor ismert a gesztus hossza és teljes
    // elmozdulása.
    private fun end(tMs: Long): List<TouchpadAction> {
        val duration = tMs - startT
        val result = when {
            maxFingers == 1 && !moved && duration < TAP_MAX_MS -> listOf(TouchpadAction.LeftClick)
            maxFingers == 1 -> flushPending()
            maxFingers == 2 && !moved && duration < TWO_FINGER_TAP_MAX_MS -> listOf(TouchpadAction.RightClick)
            else -> emptyList()
        }
        mode = Mode.IDLE
        return result
    }

    private companion object {
        const val TAP_MAX_MS = 200L
        const val TWO_FINGER_TAP_MAX_MS = 300L
    }
}
