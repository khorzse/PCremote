package hu.pcremote.net

import android.net.Network
import android.os.SystemClock
import android.util.Log
import hu.pcremote.net.ConnectionPolicy.Heartbeat
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.cancelAndJoin
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.io.BufferedReader
import java.io.BufferedWriter
import java.io.IOException
import java.net.ConnectException
import java.net.InetSocketAddress
import java.net.SocketTimeoutException
import java.net.UnknownHostException
import java.security.cert.CertificateException
import java.util.concurrent.atomic.AtomicLong
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import kotlin.math.ceil

sealed interface Auth {
    data class Pair(val token: String, val deviceId: String, val deviceName: String) : Auth
    data class Hello(val deviceId: String, val secret: String) : Auth
}

data class AuthOk(val host: String, val agentName: String, val secret: String?)

class AuthException(val code: String) : IOException("A PC elutasította: $code")

sealed interface ConnState {
    data object Disconnected : ConnState
    data object Connecting : ConnState
    data class Connected(val agentName: String) : ConnState
    data class Waiting(val seconds: Int, val message: String) : ConnState
    data class Error(val message: String) : ConnState
}

class ConnectionManager(private val scope: CoroutineScope, private val wifi: WifiBinder) {
    private data class Target(val hosts: List<String>, val port: Int, val fingerprint: String, val auth: Auth,
                              val onAuthenticated: suspend (AuthOk) -> Unit)

    private sealed interface Outcome {
        data object ByUser : Outcome
        data class Failed(val error: Exception, val wasConnected: Boolean) : Outcome
    }

    private val _state = MutableStateFlow<ConnState>(ConnState.Disconnected)
    val state: StateFlow<ConnState> = _state.asStateFlow()

    private val _errors = MutableSharedFlow<ErrorMsg>(extraBufferCapacity = 8)
    val errors: SharedFlow<ErrorMsg> = _errors.asSharedFlow()

    private val _lastRttMs = MutableStateFlow<Double?>(null)
    val lastRttMs: StateFlow<Double?> = _lastRttMs.asStateFlow()

    data class Pong(val seq: Long, val ts: Long, val receivedNs: Long)

    private val _pongs = MutableSharedFlow<Pong>(extraBufferCapacity = 1024)
    val pongs: SharedFlow<Pong> = _pongs.asSharedFlow()

    /**
     * Mérés közben csak a mérési PING-ek mehetnek ki. Az életjel és a vezérlőüzenetek szünetelnek, hogy ne torzítsák az
     * RTT-t.
     */
    @Volatile var measuring = false

    private val seq = AtomicLong(0)
    private val control = Any()
    @Volatile private var target: Target? = null
    @Volatile private var foreground = true
    private var supervisor: Job? = null
    @Volatile private var outbox: Channel<Msg>? = null
    @Volatile private var closingByUser = false
    @Volatile private var socket: SSLSocket? = null
    @Volatile private var boundNetwork: Network? = null
    @Volatile private var lastPingNs = 0L
    @Volatile private var pingPendingSinceNs = 0L
    private val moveLock = Any()
    private var accX = 0
    private var accY = 0

    fun nextSeq(): Long = seq.incrementAndGet()

    fun connect(hosts: List<String>, port: Int, fingerprint: String, auth: Auth, onAuthenticated: suspend (AuthOk) -> Unit = {}) {
        synchronized(control) {
            val t = target
            if (t != null && t.hosts == hosts && t.port == port && t.fingerprint == fingerprint && t.auth == auth
                && supervisor?.isActive == true) return
            target = Target(hosts, port, fingerprint, auth, onAuthenticated)
            startSupervisor()
        }
    }

    fun resume() {
        synchronized(control) {
            foreground = true
            if (target != null && supervisor?.isActive != true) startSupervisor()
        }
    }

    fun pause() {
        synchronized(control) {
            foreground = false
            closeGracefully()
        }
    }

    fun retryNow(): Boolean = synchronized(control) {
        if (target == null) return false
        startSupervisor()
        true
    }

    fun disconnect() {
        synchronized(control) {
            target = null
            closeGracefully()
        }
    }

    fun onNetworkAvailable() {
        synchronized(control) {
            if (foreground && target != null && _state.value !is ConnState.Connected) startSupervisor()
        }
    }

    fun onNetworkLost(network: Network) {
        if (boundNetwork == network) runCatching { socket?.close() }
    }

    fun send(msg: Msg): Boolean {
        if (measuring && msg !is PingMsg) return false
        return outbox?.trySend(msg)?.isSuccess == true
    }

    fun queueMove(dx: Int, dy: Int) {
        if (outbox == null || measuring) return
        synchronized(moveLock) { accX += dx; accY += dy }
    }

    /**
     * Kattintás vagy görgetés előtt kiürítjük a MOVE-gyűjtőt, így a művelet biztosan a kurzor legutolsó helyén
     * történik.
     */
    fun click(button: MouseButton, action: ClickAction): Boolean = synchronized(moveLock) {
        flushMoveLocked()
        send(ClickMsg(nextSeq(), button, action))
    }

    fun scroll(dy: Int, dx: Int = 0): Boolean = synchronized(moveLock) {
        flushMoveLocked()
        send(ScrollMsg(nextSeq(), dy, dx))
    }

    fun ping(): Boolean = send(PingMsg(nextSeq(), now()))

    private fun closeGracefully() {
        val box = outbox
        if (box != null) {
            closingByUser = true
            box.trySend(ByeMsg)
            box.close()
        } else {
            supervisor?.cancel()
            supervisor = null
        }
        _state.value = ConnState.Disconnected
    }

    private fun startSupervisor() {
        val old = supervisor
        supervisor = scope.launch(Dispatchers.IO) {
            old?.cancelAndJoin()
            var attempt = 0
            while (isActive) {
                val t = target ?: break
                if (!foreground) break
                when (val outcome = runOnce(t)) {
                    Outcome.ByUser -> break
                    is Outcome.Failed -> {
                        val message = describe(outcome.error)
                        // Sikertelen párosítás után nem próbálkozunk automatikusan újra. Ha a token még érvényes és nem
                        // használták fel, ugyanaz a QR-kód kézzel újra beolvasható; új kód csak lejárt, felhasznált
                        // vagy egyébként érvénytelen tokennél szükséges.
                        if (ConnectionPolicy.isFatal(outcome.error) || target?.auth is Auth.Pair) {
                            _state.value = ConnState.Error(message)
                            break
                        }
                        if (target == null || !foreground) break
                        if (outcome.wasConnected) attempt = 0
                        waitBeforeRetry(ConnectionPolicy.retryDelayMs(attempt++), message)
                    }
                }
            }
        }
    }

    private suspend fun waitBeforeRetry(delayMs: Long, message: String) {
        var left = delayMs
        while (left > 0) {
            _state.value = ConnState.Waiting(ceil(left / 1000.0).toInt(), message)
            val step = minOf(left, 1_000L)
            delay(step)
            left -= step
        }
    }

    private suspend fun runOnce(t: Target): Outcome {
        _state.value = ConnState.Connecting
        closingByUser = false
        val (s, host) = try {
            openFirst(t.hosts, t.port, t.fingerprint)
        } catch (e: Exception) {
            if (e is CancellationException) throw e
            return Outcome.Failed(e, wasConnected = false)
        }

        val channel = Channel<Msg>(64)
        var connected = false
        socket = s
        try {
            val reader = s.inputStream.bufferedReader(Charsets.UTF_8)
            val writer = s.outputStream.bufferedWriter(Charsets.UTF_8)
            val ok = authenticate(s, reader, writer, host, t.auth)
            t.onAuthenticated(ok)
            retargetAfter(t, ok)
            currentCoroutineContext().ensureActive()
            lastPingNs = now()
            pingPendingSinceNs = 0L
            synchronized(moveLock) { accX = 0; accY = 0 }
            outbox = channel
            connected = true
            wifi.acquireLowLatency()
            _state.value = ConnState.Connected(ok.agentName)
            coroutineScope {
                // A blokkoló readLine nem áll meg a korutin törlésétől. Leálláskor ezért bezárjuk a socketet, ami
                // megszakítja az olvasást is.
                launch { try { awaitCancellation() } finally { s.close() } }
                launch { writeLoop(s, writer, channel) }
                launch { heartbeatLoop() }
                launch { moveLoop() }
                readLoop(reader)
                throw IOException("A PC bontotta a kapcsolatot")
            }
        } catch (e: Exception) {
            if (e is CancellationException) throw e
            return if (closingByUser) Outcome.ByUser else Outcome.Failed(e, connected)
        } finally {
            outbox = null
            socket = null
            boundNetwork = null
            channel.close()
            wifi.releaseLowLatency()
            runCatching { s.close() }
            if (closingByUser) _state.value = ConnState.Disconnected
        }
    }

    private fun retargetAfter(t: Target, ok: AuthOk) {
        synchronized(control) {
            if (target !== t) return
            val hosts = listOf(ok.host) + (t.hosts - ok.host)
            val auth = when (val a = t.auth) {
                is Auth.Pair -> Auth.Hello(a.deviceId, ok.secret ?: return)
                is Auth.Hello -> a
            }
            target = t.copy(hosts = hosts, auth = auth, onAuthenticated = {})
        }
    }

    // A PC címeit sorban próbáljuk ki. Ha egyik sem működik, a tanúsítványhiba fontosabb az egyszerű hálózati hibánál,
    // mert újrapárosítást igényel.
    private fun openFirst(hosts: List<String>, port: Int, fingerprint: String): kotlin.Pair<SSLSocket, String> {
        var certError: Exception? = null
        var last: Exception = IOException("Nincs cím a PC-hez")
        for (host in hosts) {
            try {
                return openSocket(host, port, fingerprint) to host
            } catch (e: IOException) {
                last = e
                if (generateSequence<Throwable>(e) { it.cause }.any { it is CertificateException }) certError = e
            }
        }
        throw certError ?: last
    }

    private fun authenticate(socket: SSLSocket, reader: BufferedReader, writer: BufferedWriter, host: String, auth: Auth): AuthOk {
        writer.write(encode(when (auth) {
            is Auth.Pair -> PairMsg(auth.token, auth.deviceId, auth.deviceName)
            is Auth.Hello -> HelloMsg(auth.deviceId, auth.secret)
        }))
        writer.flush()
        socket.soTimeout = AUTH_TIMEOUT_MS
        val line = reader.readLine() ?: throw IOException("A PC bontotta a kapcsolatot")
        socket.soTimeout = 0
        return when (val msg = try { decode(line) } catch (e: IllegalArgumentException) { null }) {
            is PairOkMsg -> AuthOk(host, msg.agentName, msg.secret)
            is HelloOkMsg -> AuthOk(host, msg.agentName, null)
            is ErrorMsg -> throw AuthException(msg.code)
            else -> throw IOException("Váratlan válasz a PC-ről")
        }
    }

    // A socket a helyi Wi-Fi-hálózathoz kötődik, a PC-t a rögzített tanúsítvány-ujjlenyomat azonosítja. A
    // Nagle-algoritmust kikapcsoljuk, hogy a kis vezérlőüzenetek ne várakozzanak.
    private fun openSocket(host: String, port: Int, fingerprint: String): SSLSocket {
        val ctx = SSLContext.getInstance("TLSv1.3").apply { init(null, arrayOf(PinnedTrustManager(fingerprint)), null) }
        val s = ctx.socketFactory.createSocket() as SSLSocket
        try {
            boundNetwork = wifi.bind(s)
            s.enabledProtocols = arrayOf("TLSv1.3")
            s.tcpNoDelay = true
            s.connect(InetSocketAddress(host, port), CONNECT_TIMEOUT_MS)
            s.soTimeout = HANDSHAKE_TIMEOUT_MS
            s.startHandshake()
            s.soTimeout = 0
            return s
        } catch (e: Exception) {
            s.close()
            throw e
        }
    }

    private fun readLoop(reader: BufferedReader) {
        while (true) {
            val line = reader.readLine() ?: return
            val msg = try {
                decode(line)
            } catch (e: IllegalArgumentException) {
                continue
            }
            when (msg) {
                is PongMsg -> {
                    val t = now()
                    pingPendingSinceNs = 0L
                    _lastRttMs.value = (t - msg.ts) / 1e6
                    _pongs.tryEmit(Pong(msg.seq, msg.ts, t))
                }
                is ErrorMsg -> {
                    Log.w(TAG, "Hiba a PC-ről: ${msg.code}")
                    _errors.tryEmit(msg)
                }
                else -> Unit
            }
        }
    }

    private suspend fun writeLoop(socket: SSLSocket, out: BufferedWriter, channel: Channel<Msg>) {
        for (msg in channel) {
            out.write(encode(msg))
            out.flush()
            if (msg is PingMsg) {
                val t = now()
                lastPingNs = t
                if (pingPendingSinceNs == 0L) pingPendingSinceNs = t
            }
        }
        socket.close()
    }

    private suspend fun heartbeatLoop() {
        while (true) {
            delay(250)
            val t = now()
            when (ConnectionPolicy.heartbeat(t, lastPingNs, pingPendingSinceNs)) {
                Heartbeat.DEAD -> throw IOException("Nem jön válasz a PC-ről")
                Heartbeat.SEND_PING -> if (!measuring) { lastPingNs = t; send(PingMsg(nextSeq(), t)) }
                Heartbeat.NONE -> Unit
            }
        }
    }

    // Az egymás után érkező kis elmozdulásokat 8 ms-onként egy MOVE üzenetbe vonjuk össze. Ez csökkenti az
    // üzenetszámot, miközben a hozzáadott késés kicsi marad.
    private suspend fun moveLoop() {
        while (true) {
            delay(MOVE_INTERVAL_MS)
            synchronized(moveLock) { flushMoveLocked() }
        }
    }

    private fun flushMoveLocked() {
        if (accX != 0 || accY != 0) send(MoveMsg(nextSeq(), accX, accY))
        accX = 0; accY = 0
    }

    private fun describe(e: Throwable): String {
        val causes = generateSequence(e) { it.cause }.toList()
        return when {
            causes.any { it is AuthException } -> when ((causes.first { it is AuthException } as AuthException).code) {
                AUTH_FAILED -> "A PC nem ismeri fel ezt a telefont – párosítsd újra (fogaskerék → PC elfelejtése)."
                TOKEN_INVALID -> "A QR-kód lejárt vagy már felhasznált – kérj új kódot a PC-n."
                PROTO_MISMATCH -> "A PC és az alkalmazás verziója nem egyezik."
                else -> "A PC elutasította a kapcsolatot."
            }
            causes.any { it is CertificateException } -> "Ismeretlen PC-tanúsítvány – az ujjlenyomat nem egyezik. Ha a PC-n újra lett telepítve az ügynök, párosítsd újra."
            causes.any { it is SocketTimeoutException } -> "Időtúllépés – fut az ügynök, és jó a cím?"
            causes.any { it is ConnectException } -> "A PC nem fogadja a kapcsolatot – fut az ügynök?"
            causes.any { it is UnknownHostException } -> "Ismeretlen cím"
            else -> e.message ?: e.javaClass.simpleName
        }
    }

    private fun now(): Long = SystemClock.elapsedRealtimeNanos()

    private companion object {
        const val TAG = "ConnectionManager"
        const val CONNECT_TIMEOUT_MS = 3000
        const val HANDSHAKE_TIMEOUT_MS = 5000
        const val AUTH_TIMEOUT_MS = 5000
        const val MOVE_INTERVAL_MS = 8L
    }
}
