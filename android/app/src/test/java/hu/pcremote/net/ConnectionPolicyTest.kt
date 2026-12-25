package hu.pcremote.net

import hu.pcremote.net.ConnectionPolicy.Heartbeat
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException
import java.net.ConnectException
import java.net.SocketTimeoutException
import java.security.cert.CertificateException
import javax.net.ssl.SSLHandshakeException

class ConnectionPolicyTest {
    private val s = 1_000_000_000L

    @Test
    fun retryDelays_followSpec_thenStayAt4s() {
        assertEquals(listOf(500L, 1_000L, 2_000L, 4_000L, 4_000L, 4_000L), (0..5).map(ConnectionPolicy::retryDelayMs))
        assertEquals(500L, ConnectionPolicy.retryDelayMs(-1))
    }

    @Test
    fun fatalErrors_areAuthProtoTokenAndFingerprint() {
        assertTrue(ConnectionPolicy.isFatal(AuthException(AUTH_FAILED)))
        assertTrue(ConnectionPolicy.isFatal(AuthException(PROTO_MISMATCH)))
        assertTrue(ConnectionPolicy.isFatal(AuthException(TOKEN_INVALID)))
        assertTrue(ConnectionPolicy.isFatal(SSLHandshakeException("x").apply { initCause(CertificateException("Ismeretlen PC")) }))
    }

    @Test
    fun transientErrors_areRetried() {
        assertFalse(ConnectionPolicy.isFatal(SocketTimeoutException()))
        assertFalse(ConnectionPolicy.isFatal(ConnectException()))
        assertFalse(ConnectionPolicy.isFatal(IOException("A PC bontotta a kapcsolatot")))
        assertFalse(ConnectionPolicy.isFatal(AuthException(NOT_AUTHENTICATED)))
    }

    @Test
    fun heartbeat_pingsEvery2s_evenWhileOtherTrafficFlows() {
        assertEquals(Heartbeat.NONE, ConnectionPolicy.heartbeat(10 * s, lastPingNs = 9 * s, pendingSinceNs = 0))
        assertEquals(Heartbeat.SEND_PING, ConnectionPolicy.heartbeat(11 * s, lastPingNs = 9 * s, pendingSinceNs = 0))
    }

    @Test
    fun heartbeat_deadAfter5sWithoutPong_measuredFromOldestUnansweredPing() {
        assertEquals(Heartbeat.SEND_PING, ConnectionPolicy.heartbeat(12 * s, lastPingNs = 10 * s, pendingSinceNs = 8 * s))
        assertEquals(Heartbeat.SEND_PING, ConnectionPolicy.heartbeat(13 * s, lastPingNs = 10 * s, pendingSinceNs = 8 * s))
        assertEquals(Heartbeat.DEAD, ConnectionPolicy.heartbeat(13 * s + 1, lastPingNs = 12 * s, pendingSinceNs = 8 * s))
    }

    @Test
    fun heartbeat_afterPong_isAliveAgain() {
        assertEquals(Heartbeat.NONE, ConnectionPolicy.heartbeat(20 * s, lastPingNs = 19 * s, pendingSinceNs = 0))
    }
}
