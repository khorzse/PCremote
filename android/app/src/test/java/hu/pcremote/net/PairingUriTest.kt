package hu.pcremote.net

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class PairingUriTest {
    private val fp = "ab".repeat(32)
    private val token = "q9XAbCdEfGhIjKlMnOp_-w"

    private fun uri(
        v: String = "1", h: String = "192.168.1.10,10.0.0.5", p: String = "47800",
        f: String = fp, t: String = token, n: String = "DESKTOP-KH"
    ) = "pcremote://pair?v=$v&h=$h&p=$p&fp=$f&t=$t&n=$n"

    @Test
    fun validCode_isParsed() {
        assertEquals(
            PairingInfo(listOf("192.168.1.10", "10.0.0.5"), 47800, fp, token, "DESKTOP-KH"),
            PairingUri.parse(uri())
        )
    }

    @Test
    fun pcName_isUrlDecoded_andPlusIsKept() {
        assertEquals("Ház PC+1", PairingUri.parse(uri(n = "H%C3%A1z%20PC+1"))?.pcName)
    }

    @Test
    fun fingerprint_isNormalizedToLowercase() {
        assertEquals(fp, PairingUri.parse(uri(f = fp.uppercase()))?.fingerprint)
    }

    @Test
    fun missingName_fallsBackToFirstHost() {
        assertEquals("192.168.1.10", PairingUri.parse(uri(n = ""))?.pcName)
    }

    @Test
    fun invalidCodes_areRejected() {
        val bad = listOf(
            "https://example.com/?v=1",
            "pcremote://other?v=1&h=1.2.3.4&p=1&fp=$fp&t=$token",
            uri(v = "2"),
            uri(h = ""),
            uri(h = "1.2.3.4,5.6.7.8,9.9.9.9,10.10.10.10"),
            uri(h = "pc.local"),
            uri(h = "256.1.1.1"),
            uri(p = "0"), uri(p = "70000"), uri(p = "x"),
            uri(f = "abc"),
            uri(t = "rovid"), uri(t = "$token=="),
            "nem uri ^^",
            ""
        )
        for (b in bad) assertNull(b, PairingUri.parse(b))
    }
}
