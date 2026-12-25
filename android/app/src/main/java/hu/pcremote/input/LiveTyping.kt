package hu.pcremote.input

/**
 * A láthatatlan jelölő miatt üres mezőnél is érzékelhető a Backspace. A puffer csak addig használható javításra, amíg
 * biztosan ugyanaz a szöveg áll a PC kurzora előtt.
 */
class LiveTyping(private val send: (TextEdit) -> Unit) {
    private var current: String = SENTINEL

    val buffer: String get() = current.substring(maxOf(current.lastIndexOf('\n') + 1, SENTINEL.length))

    val isClean: Boolean get() = current == SENTINEL

    val emptyField: String get() = SENTINEL

    fun onFieldChanged(newField: String): String {
        if (newField.startsWith(SENTINEL)) {
            val edit = TextDiff.between(current, newField)
            emit(edit.delete, edit.insert)
            current = newField
        } else {
            // Ha a jelölő eltűnik, a törlés túlfutott a mező elején, ezért a PC-re még egy Backspace megy. Ezután
            // visszatesszük a jelölőt, hogy a következő törlés is érzékelhető legyen.
            val old = current.substring(SENTINEL.length)
            val text = newField.replace(SENTINEL, "")
            val edit = TextDiff.between(old, text)
            emit(edit.delete + if (old.startsWith(text)) 1 else 0, edit.insert)
            current = SENTINEL + text
        }
        return current
    }

    fun reset() {
        current = SENTINEL
    }

    // Az EDIT korlátjánál nagyobb változást több üzenetre bontjuk. A vágási pontot úgy választjuk meg, hogy egy
    // kétrészes Unicode-karakter se szakadjon ketté.
    private fun emit(delete: Int, insert: String) {
        var del = delete
        while (del > MAX_PART) { send(TextEdit(MAX_PART, "")); del -= MAX_PART }
        var rest = insert
        do {
            var cut = minOf(MAX_PART, rest.length)
            if (cut < rest.length && Character.isHighSurrogate(rest[cut - 1])) cut--
            val part = TextEdit(del, rest.substring(0, cut))
            if (!part.isEmpty) send(part)
            del = 0
            rest = rest.substring(cut)
        } while (rest.isNotEmpty())
    }

    companion object {
        const val SENTINEL = "​"

        const val MAX_PART = 1000
    }
}
