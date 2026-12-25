package hu.pcremote.net

import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import javax.net.ssl.X509TrustManager

/**
 * A kliens kizárólag a QR-kódban kapott ujjlenyomatú tanúsítványt fogadja el. Eltéréskor a TLS-kézfogás még az
 * alkalmazásadatok elküldése előtt megszakad.
 */
class PinnedTrustManager(private val expectedFp: String) : X509TrustManager {
    override fun checkServerTrusted(chain: Array<out X509Certificate>?, authType: String?) {
        val leaf = chain?.firstOrNull() ?: throw CertificateException("Üres tanúsítványlánc")
        if (Fingerprint.of(leaf.encoded) != expectedFp) throw CertificateException("Ismeretlen PC-tanúsítvány")
    }

    override fun checkClientTrusted(chain: Array<out X509Certificate>?, authType: String?) =
        throw CertificateException("Nem támogatott")

    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
}
