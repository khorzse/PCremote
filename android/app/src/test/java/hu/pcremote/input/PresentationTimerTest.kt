package hu.pcremote.input

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class PresentationTimerTest {
    private val min = 60_000L

    @Test
    fun counts_whileRunning_only() {
        val t = PresentationTimer(2)
        t.start(1_000)
        assertEquals(2 * min - 5_000, t.remainingMs(6_000))
        t.pause(6_000)
        assertEquals(2 * min - 5_000, t.remainingMs(100_000))
        t.start(100_000)
        assertEquals(2 * min - 8_000, t.remainingMs(103_000))
    }

    @Test
    fun events_fireOnce_atOneMinuteAndAtEnd() {
        val t = PresentationTimer(2)
        t.start(0)
        assertNull(t.poll(59_000))
        assertEquals(TimerEvent.ONE_MINUTE_LEFT, t.poll(60_000))
        assertNull(t.poll(60_200))
        assertNull(t.poll(119_999))
        assertEquals(TimerEvent.FINISHED, t.poll(120_000))
        assertNull(t.poll(150_000))
    }

    @Test
    fun overtime_isNegativeRemaining_andTimerKeepsRunning() {
        val t = PresentationTimer(1)
        t.start(0)
        assertEquals(-15_000, t.remainingMs(75_000))
        assertTrue(t.isRunning)
    }

    @Test
    fun shortTarget_hasNoOneMinuteWarning() {
        val t = PresentationTimer(1)
        t.start(0)
        assertNull(t.poll(1_000))
        assertNull(t.poll(30_000))
        assertEquals(TimerEvent.FINISHED, t.poll(60_000))
    }

    @Test
    fun bothBoundariesInOnePoll_onlyFinished() {
        val t = PresentationTimer(2)
        t.start(0)
        assertEquals(TimerEvent.FINISHED, t.poll(130_000))
        assertNull(t.poll(131_000))
    }

    @Test
    fun noEvent_whilePausedBeforeBoundary() {
        val t = PresentationTimer(2)
        t.start(0)
        t.pause(50_000)
        assertNull(t.poll(500_000))
    }

    @Test
    fun reset_clearsTime_andEventsCanFireAgain() {
        val t = PresentationTimer(2)
        t.start(0)
        assertEquals(TimerEvent.FINISHED, t.poll(120_000))
        t.reset()
        assertFalse(t.isRunning)
        assertFalse(t.isStarted)
        assertEquals(2 * min, t.remainingMs(999_999))
        t.start(200_000)
        assertEquals(TimerEvent.ONE_MINUTE_LEFT, t.poll(260_000))
    }

    @Test
    fun target_isClampedAndLockedOnceStarted() {
        val t = PresentationTimer(0)
        assertEquals(1 * min, t.targetMs)
        t.setTarget(500)
        assertEquals(180 * min, t.targetMs)
        t.setTarget(5)
        t.start(0)
        t.setTarget(20)
        assertEquals(5 * min, t.targetMs)
        t.pause(1_000)
        t.setTarget(20)
        assertEquals(5 * min, t.targetMs)
        t.reset()
        t.setTarget(20)
        assertEquals(20 * min, t.targetMs)
    }

    @Test
    fun format_roundsRemainingUp_andOvertimeDown() {
        assertEquals("10:00", PresentationTimer.format(10 * min))
        assertEquals("1:00", PresentationTimer.format(59_001))
        assertEquals("0:01", PresentationTimer.format(1))
        assertEquals("0:00", PresentationTimer.format(0))
        assertEquals("+0:00", PresentationTimer.format(-999))
        assertEquals("+0:15", PresentationTimer.format(-15_400))
        assertEquals("+61:05", PresentationTimer.format(-(61 * min + 5_000)))
    }
}
