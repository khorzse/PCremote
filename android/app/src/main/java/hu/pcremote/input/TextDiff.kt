package hu.pcremote.input

data class TextEdit(val delete: Int, val insert: String) {
    val isEmpty: Boolean get() = delete == 0 && insert.isEmpty()
}

/**
 * A régi és az új szöveg közös elejét tartjuk meg, a maradékot töröljük és újraírjuk. A számolás egész
 * Unicode-kódpontokkal dolgozik, hogy egy emoji se sérüljön.
 */
object TextDiff {
    fun between(old: String, new: String): TextEdit {
        val max = minOf(old.length, new.length)
        var p = 0
        while (p < max && old[p] == new[p]) p++
        if (p > 0 && Character.isHighSurrogate(old[p - 1])) p--
        val removed = old.substring(p)
        return TextEdit(removed.codePointCount(0, removed.length), new.substring(p))
    }
}
