package hu.pcremote.input

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class TextDiffTest {
    @Test
    fun append_isInsertOnly() = assertEquals(TextEdit(0, "ő"), TextDiff.between("Árvíztűr", "Árvíztűrő"))

    @Test
    fun backspace_isDeleteOnly() = assertEquals(TextEdit(1, ""), TextDiff.between("tükör", "tükö"))

    @Test
    fun autocorrect_replacesTheWord() =
        assertEquals(TextEdit(11, "ükörfúrógép "), TextDiff.between("Ez egy tukorfurogep", "Ez egy tükörfúrógép "))

    @Test
    fun accentChange_deletesFromTheChangedCharacter() =
        assertEquals(TextEdit(2, "őr"), TextDiff.between("tükor", "tükőr"))

    @Test
    fun suggestionAccepted_addsTheRestOfTheWord() =
        assertEquals(TextEdit(0, "fúrógép "), TextDiff.between("Árvíztűrő tükör", "Árvíztűrő tükörfúrógép "))

    @Test
    fun emoji_isOneDeleteAndNeverSplit() {
        assertEquals(TextEdit(1, "😃"), TextDiff.between("a😀", "a😃"))
        assertEquals(TextEdit(1, ""), TextDiff.between("a😀", "a"))
    }

    @Test
    fun newline_isPartOfTheInsert() = assertEquals(TextEdit(0, "\nM"), TextDiff.between("Első sor", "Első sor\nM"))

    @Test
    fun noChange_isEmpty() = assertTrue(TextDiff.between("azonos", "azonos").isEmpty)

    @Test
    fun applyingTheEdit_givesTheNewText() {
        val pairs = listOf("" to "abc", "abc" to "", "tukor" to "tükör", "a😀b" to "a😃", "Árvíz\nx" to "Árvíz\ny")
        for ((old, new) in pairs) {
            val e = TextDiff.between(old, new)
            var kept = old
            repeat(e.delete) { kept = kept.substring(0, kept.offsetByCodePoints(kept.length, -1)) }
            assertEquals("$old → $new", new, kept + e.insert)
        }
    }
}
