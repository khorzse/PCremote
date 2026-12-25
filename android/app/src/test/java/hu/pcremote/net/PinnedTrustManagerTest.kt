package hu.pcremote.net

import org.junit.Assert.assertEquals
import org.junit.Test
import java.security.cert.CertificateException
import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate

class PinnedTrustManagerTest {
    private val cert: X509Certificate = javaClass.getResourceAsStream("/test-cert.pem")!!.use {
        CertificateFactory.getInstance("X.509").generateCertificate(it) as X509Certificate
    }

    private val fp = "c795b842b12accb6d195af84793bfdc749101847acfc9718724a620d18cf21c7"

    @Test
    fun fingerprint_matchesOpenssl() {
        assertEquals(fp, Fingerprint.of(cert.encoded))
    }

    @Test
    fun matchingFingerprint_isAccepted() {
        PinnedTrustManager(fp).checkServerTrusted(arrayOf(cert), "ECDHE_ECDSA")
    }

    @Test(expected = CertificateException::class)
    fun differentFingerprint_isRejected() {
        val other = fp.dropLast(1) + "0"
        PinnedTrustManager(other).checkServerTrusted(arrayOf(cert), "ECDHE_ECDSA")
    }

    @Test(expected = CertificateException::class)
    fun emptyChain_isRejected() {
        PinnedTrustManager(fp).checkServerTrusted(emptyArray(), "ECDHE_ECDSA")
    }

    @Test(expected = CertificateException::class)
    fun clientCertificates_areNeverTrusted() {
        PinnedTrustManager(fp).checkClientTrusted(arrayOf(cert), "ECDHE_ECDSA")
    }
}
