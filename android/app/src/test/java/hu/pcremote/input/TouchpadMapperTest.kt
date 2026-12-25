package hu.pcremote.input

import hu.pcremote.input.TouchpadAction.LeftClick
import hu.pcremote.input.TouchpadAction.Move
import hu.pcremote.input.TouchpadAction.RightClick
import hu.pcremote.input.TouchpadAction.Scroll
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class TouchpadMapperTest {
    private fun mapper(sensitivity: Float = 1f) = TouchpadMapper(sensitivity, tapSlopPx = 25f, scrollStepPx = 100f)

    private fun TouchpadMapper.one(x: Float, y: Float, t: Long) = onEvent(listOf(Touch(1, x, y)), t)
    private fun TouchpadMapper.two(y1: Float, y2: Float, t: Long, x2: Float = 300f) =
        onEvent(listOf(Touch(1, 100f, y1), Touch(2, x2, y2)), t)
    private fun TouchpadMapper.up(t: Long) = onEvent(emptyList(), t)

    private fun List<TouchpadAction>.moveSum() =
        filterIsInstance<Move>().fold(0 to 0) { (sx, sy), m -> (sx + m.dx) to (sy + m.dy) }

    @Test
    fun slowMovement_hasGainOne() {
        val m = mapper()
        var sum = 0
        repeat(100) { sum += m.map(0.1f, 0f, 10f).first }
        assertNear(10, sum, 1)
    }

    @Test
    fun fastMovement_gainIsCappedAtTwoAndHalf() {
        assertEquals(250 to 0, mapper().map(100f, 0f, 1f))
    }

    @Test
    fun gain_staysBetweenOneAndTwoAndHalf() {
        for (speed in listOf(0.01f, 0.5f, 1f, 1.5f, 3f, 50f)) {
            val dx = speed * 16f
            val out = mapper().map(dx, 0f, 16f).first.toFloat()
            assertTrue("sebesség $speed: $out", out >= (dx - 1f) && out <= dx * 2.5f)
        }
    }

    @Test
    fun sensitivity_scalesOutput() {
        assertEquals(500 to 0, mapper(2f).map(100f, 0f, 1f))
    }

    @Test
    fun fraction_isNotLost() {
        val m = mapper()
        var sx = 0; var sy = 0
        repeat(50) { val (x, y) = m.map(0.4f, -0.4f, 100f); sx += x; sy += y }
        assertNear(20, sx, 1)
        assertNear(-20, sy, 1)
    }

    @Test
    fun drag_movesCursorOnceOutsideTapSlop() {
        val m = mapper()
        m.one(100f, 100f, 0)
        assertEquals(listOf(Move(250, 0)), m.one(200f, 100f, 10))
        assertEquals(listOf(Move(0, -250)), m.one(200f, 0f, 20))
    }

    @Test
    fun quickTouch_isLeftClick_withoutCursorMovement() {
        val m = mapper()
        val out = m.one(100f, 100f, 1000) + m.one(105f, 103f, 1050) + m.up(1150)
        assertEquals(listOf(LeftClick), out)
    }

    @Test
    fun twoQuickTaps_areTwoLeftClicks() {
        val m = mapper()
        val out = m.one(100f, 100f, 0) + m.up(80) + m.one(102f, 101f, 200) + m.up(280)
        assertEquals(listOf(LeftClick, LeftClick), out)
    }

    @Test
    fun longTouch_isNotTap() {
        val m = mapper()
        m.one(100f, 100f, 1000)
        assertEquals(emptyList<TouchpadAction>(), m.up(1200))
    }

    @Test
    fun slowSmallMove_isHeldThenReleasedAfter200ms() {
        val m = mapper()
        m.one(100f, 100f, 0)
        assertEquals(emptyList<TouchpadAction>(), m.one(105f, 100f, 100))
        val out = m.one(110f, 100f, 200)
        assertEquals(10, out.moveSum().first)
        assertEquals(listOf(Move(5, 0)), m.one(115f, 100f, 300))
    }

    @Test
    fun heldMove_isReleasedOnLift_ifNotTap() {
        val m = mapper()
        m.one(100f, 100f, 0)
        m.one(108f, 100f, 150)
        assertEquals(listOf(Move(8, 0)), m.up(250))
    }

    @Test
    fun movedTouch_isNotTap_evenIfItReturns() {
        val m = mapper()
        m.one(100f, 100f, 1000)
        m.one(140f, 100f, 1050)
        m.one(100f, 100f, 1100)
        assertTrue(m.up(1150).none { it is LeftClick })
    }

    @Test
    fun newGesture_resetsRemainder() {
        val m = mapper()
        m.one(0f, 0f, 0)
        m.one(30.6f, 0f, 30000)
        m.up(30001)
        m.one(0f, 0f, 40000)
        assertEquals(listOf(Move(30, 0)), m.one(30.6f, 0f, 70000))
    }

    @Test
    fun twoFingerTap_isRightClick() {
        val m = mapper()
        val out = m.one(100f, 500f, 0) + m.two(500f, 500f, 20) + m.two(503f, 498f, 120) + m.one(100f, 503f, 180) + m.up(220)
        assertEquals(listOf(RightClick), out)
    }

    @Test
    fun slowTwoFingerTap_isNothing() {
        val m = mapper()
        m.two(500f, 500f, 0)
        assertEquals(emptyList<TouchpadAction>(), m.up(400))
    }

    @Test
    fun twoFingerDragDown_scrollsUp_withRemainder() {
        val m = mapper()
        m.two(500f, 500f, 0)
        val out = m.two(560f, 560f, 50) + m.two(650f, 650f, 100) + m.two(730f, 730f, 150) + m.up(400)
        assertEquals(listOf(Scroll(1), Scroll(1)), out)
    }

    @Test
    fun reversedScroll_flipsDirection() {
        val m = mapper().apply { naturalScroll = false }
        m.two(500f, 500f, 0)
        assertEquals(listOf(Scroll(-2)), m.two(720f, 720f, 50))
    }

    @Test
    fun twoFingerDragUp_scrollsDown_andNoClick() {
        val m = mapper()
        m.two(500f, 500f, 0)
        val out = m.two(280f, 280f, 50) + m.up(100)
        assertEquals(listOf(Scroll(-2)), out)
    }

    @Test
    fun twoFingers_doNotMoveCursor_andDropHeldMove() {
        val m = mapper()
        val out = m.one(100f, 500f, 0) + m.one(110f, 500f, 30) + m.two(500f, 500f, 40) + m.two(500f, 520f, 80, x2 = 380f)
        assertEquals(0 to 0, out.moveSum())
    }

    @Test
    fun afterTwoFingers_remainingFingerDoesNotMoveCursor() {
        val m = mapper()
        m.two(500f, 500f, 0)
        m.two(700f, 700f, 100)
        val out = m.onEvent(listOf(Touch(2, 300f, 700f)), 150) + m.onEvent(listOf(Touch(2, 600f, 900f)), 200) + m.up(250)
        assertEquals(emptyList<TouchpadAction>(), out)
    }

    @Test
    fun threeFingerTap_isNothing() {
        val m = mapper()
        m.onEvent(listOf(Touch(1, 100f, 500f), Touch(2, 300f, 500f), Touch(3, 500f, 500f)), 0)
        assertEquals(emptyList<TouchpadAction>(), m.up(100))
    }

    private fun assertNear(expected: Int, actual: Int, delta: Int) =
        assertTrue("várt: $expected ± $delta, kapott: $actual", kotlin.math.abs(expected - actual) <= delta)
}
