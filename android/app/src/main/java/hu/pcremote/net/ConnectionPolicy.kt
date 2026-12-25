package hu.pcremote.net

import java.security.cert.CertificateException
import kotlin.math.min

object ConnectionPolicy {
    /**
     * Az újracsatlakozás először gyors, majd 4 másodpercnél megáll a várakozás növelése. Így rövid kimaradás után hamar
     * helyreáll, tartós hibánál pedig nem terheli feleslegesen a hálózatot.
     */
    private val RETRY_DELAYS_MS = longArrayOf(500, 1_000, 2_000, 4_000)

    const val PING_EVERY_NS = 2_000_000_000L

    const val DEAD_AFTER_NS = 5_000_000_000L

    enum class Heartbeat { NONE, SEND_PING, DEAD }

    fun retryDelayMs(attempt: Int): Long = RETRY_DELAYS_MS[min(attempt.coerceAtLeast(0), RETRY_DELAYS_MS.lastIndex)]

    /**
     * Azokat a hibákat tekintjük végzetesnek, amelyeken az ismétlés nem segít: hibás tanúsítvány, titok,
     * protokollverzió vagy token. Az ellenőrzés a teljes kivételláncot bejárja.
     */
    fun isFatal(e: Throwable): Boolean = generateSequence(e) { it.cause }.any {
        it is CertificateException || (it is AuthException && it.code in setOf(AUTH_FAILED, PROTO_MISMATCH, TOKEN_INVALID))
    }

    /**
     * A kapcsolat halálát a legrégebbi megválaszolatlan PING kora alapján döntjük el. Az újabb PING-ek nem indítják
     * újra ezt az öt másodperces határt.
     */
    fun heartbeat(nowNs: Long, lastPingNs: Long, pendingSinceNs: Long): Heartbeat = when {
        pendingSinceNs != 0L && nowNs - pendingSinceNs > DEAD_AFTER_NS -> Heartbeat.DEAD
        nowNs - lastPingNs >= PING_EVERY_NS -> Heartbeat.SEND_PING
        else -> Heartbeat.NONE
    }
}
