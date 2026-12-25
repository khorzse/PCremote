package hu.pcremote.input

import hu.pcremote.input.LiveTyping.Companion.SENTINEL
import org.junit.Assert.assertEquals
import org.junit.Test

class LiveTypingTest {
    private val sent = mutableListOf<TextEdit>()
    private val live = LiveTyping { sent += it }

    private fun type(text: String) = live.onFieldChanged(SENTINEL + text)

    @Test
    fun typing_sendsEachChange_andKeepsTheField() {
        assertEquals(SENTINEL + "á", type("á"))
        assertEquals(SENTINEL + "ár", type("ár"))
        assertEquals(listOf(TextEdit(0, "á"), TextEdit(0, "r")), sent)
        assertEquals("ár", live.buffer)
    }

    @Test
    fun deletingTheSentinel_isOneBackspaceOnThePc() {
        assertEquals(SENTINEL, live.onFieldChanged(""))
        assertEquals(listOf(TextEdit(1, "")), sent)
    }

    @Test
    fun deletingPastTheBufferStart_addsOneBackspace() {
        type("ab")
        live.onFieldChanged("a")
        assertEquals(TextEdit(2, ""), sent.last())
    }

    @Test
    fun enter_keepsTheField_andTheBufferStartsAfterIt() {
        type("Első")
        assertEquals(SENTINEL + "Első\nM", type("Első\nM"))
        assertEquals(TextEdit(0, "\nM"), sent.last())
        assertEquals("M", live.buffer)
        type("Első\nMá")
        assertEquals(TextEdit(0, "á"), sent.last())
    }

    // A teszt a SwiftKey- és Gboard-szerű mezőváltozásokat játssza le. Mindkét esetben pontosan egy sortörés mehet ki,
    // a félkész szó pedig nem ismétlődhet meg.
    @Test
    fun enterAfterComposingWord_swiftKeySequence_sendsOnlyTheNewline() {
        for (t in listOf("a", "al", "alm", "alma")) assertEquals(SENTINEL + t, type(t))
        assertEquals(SENTINEL + "alma", type("alma"))
        assertEquals(SENTINEL + "alma\n", type("alma\n"))
        assertEquals(SENTINEL + "alma\n", type("alma\n"))
        assertEquals(listOf("a", "l", "m", "a", "\n").map { TextEdit(0, it) }, sent)
        assertEquals("", live.buffer)
    }

    @Test
    fun enterAfterComposingWord_gboardSequence_sendsOnlyTheNewline() {
        type("alma")
        assertEquals(SENTINEL + "alma\n", type("alma\n"))
        type("alma\nk")
        assertEquals(listOf(TextEdit(0, "alma"), TextEdit(0, "\n"), TextEdit(0, "k")), sent)
    }

    @Test
    fun enterAfterAutocorrect_sendsTheCorrectionAndTheNewline() {
        type("teh")
        type("the\n")
        assertEquals(TextEdit(2, "he\n"), sent.last())
    }

    @Test
    fun backspaceAfterEnter_deletesTheNewlineOnThePc() {
        type("alma\n")
        assertEquals(SENTINEL + "alma", type("alma"))
        assertEquals(TextEdit(1, ""), sent.last())
        assertEquals("alma", live.buffer)
    }

    @Test
    fun reset_afterEnter_makesTheBufferClean() {
        type("alma\n")
        assertEquals(false, live.isClean)
        live.reset()
        assertEquals(true, live.isClean)
        live.onFieldChanged(live.emptyField + "x")
        assertEquals(TextEdit(0, "x"), sent.last())
    }

    @Test
    fun reset_makesTheNextCorrectionStartFresh() {
        type("tükör")
        live.reset()
        assertEquals("", live.buffer)
        live.onFieldChanged(live.emptyField + "x")
        assertEquals(TextEdit(0, "x"), sent.last())
    }

    @Test
    fun withoutReset_aCorrectionWouldDeleteThePreviousWord() {
        type("tükör")
        type("tükö")
        assertEquals(TextEdit(1, ""), sent.last())
    }

    @Test
    fun longInsert_isSplitIntoProtocolSizedParts() {
        type("a".repeat(2500))
        assertEquals(listOf(1000, 1000, 500), sent.map { it.insert.length })
        assertEquals(0, sent.sumOf { it.delete })
    }

    @Test
    fun longDelete_isSplitToo() {
        type("b".repeat(1500))
        sent.clear()
        type("")
        assertEquals(listOf(1000, 500), sent.map { it.delete })
    }
}
