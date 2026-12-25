package hu.pcremote.net

import java.security.MessageDigest

object Fingerprint {
    fun of(der: ByteArray): String =
        MessageDigest.getInstance("SHA-256").digest(der).joinToString("") { "%02x".format(it) }

    fun normalize(input: String): String? {
        val s = input.filterNot { it == ':' || it.isWhitespace() }.lowercase()
        return if (s.length == 64 && s.all { it in '0'..'9' || it in 'a'..'f' }) s else null
    }
}
