package hu.pcremote.net

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class FingerprintTest {
    private val fp = "c795b842b12accb6d195af84793bfdc749101847acfc9718724a620d18cf21c7"

    @Test
    fun plainLowercase_isKept() {
        assertEquals(fp, Fingerprint.normalize(fp))
    }

    @Test
    fun colonsSpacesAndUppercase_areNormalized() {
        val messy = " " + fp.uppercase().chunked(2).joinToString(":") + "\n"
        assertEquals(fp, Fingerprint.normalize(messy))
    }

    @Test
    fun wrongLength_isRejected() {
        assertNull(Fingerprint.normalize(fp.dropLast(1)))
        assertNull(Fingerprint.normalize(fp + "0"))
    }

    @Test
    fun nonHexCharacter_isRejected() {
        assertNull(Fingerprint.normalize(fp.dropLast(1) + "g"))
    }
}
