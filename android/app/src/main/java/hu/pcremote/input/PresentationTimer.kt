package hu.pcremote.input

import kotlin.math.abs

enum class TimerEvent { ONE_MINUTE_LEFT, FINISHED }

class PresentationTimer(targetMinutes: Int = DEFAULT_MINUTES) {
    var targetMs: Long = minutesToMs(targetMinutes); private set

    private var elapsedBeforeMs = 0L
    private var startedAtMs: Long? = null
    private var warned = false
    private var finished = false

    val isRunning: Boolean get() = startedAtMs != null

    val isStarted: Boolean get() = isRunning || elapsedBeforeMs > 0

    fun setTarget(minutes: Int) {
        if (!isStarted) targetMs = minutesToMs(minutes)
    }

    fun start(nowMs: Long) {
        if (startedAtMs == null) startedAtMs = nowMs
    }

    fun pause(nowMs: Long) {
        val s = startedAtMs ?: return
        elapsedBeforeMs += nowMs - s
        startedAtMs = null
    }

    fun reset() {
        elapsedBeforeMs = 0; startedAtMs = null; warned = false; finished = false
    }

    fun elapsedMs(nowMs: Long): Long = elapsedBeforeMs + (startedAtMs?.let { nowMs - it } ?: 0)

    fun remainingMs(nowMs: Long): Long = targetMs - elapsedMs(nowMs)

    /**
     * A lejárat ellenőrzése megelőzi az egyperces figyelmeztetést. Így egy későn lefutó ellenőrzésnél nem rezeg kétszer
     * egymás után.
     */
    fun poll(nowMs: Long): TimerEvent? {
        val left = remainingMs(nowMs)
        if (!finished && left <= 0) {
            finished = true; warned = true
            return TimerEvent.FINISHED
        }
        if (!warned && targetMs > ONE_MINUTE_MS && left <= ONE_MINUTE_MS) {
            warned = true
            return TimerEvent.ONE_MINUTE_LEFT
        }
        return null
    }

    companion object {
        const val DEFAULT_MINUTES = 10

        const val MIN_MINUTES = 1
        const val MAX_MINUTES = 180

        private const val ONE_MINUTE_MS = 60_000L

        private fun minutesToMs(minutes: Int): Long = minutes.coerceIn(MIN_MINUTES, MAX_MINUTES) * ONE_MINUTE_MS

        fun format(remainingMs: Long): String {
            val overtime = remainingMs < 0
            val totalSec = if (overtime) abs(remainingMs) / 1000 else (remainingMs + 999) / 1000
            val text = "%d:%02d".format(totalSec / 60, totalSec % 60)
            return if (overtime) "+$text" else text
        }
    }
}
