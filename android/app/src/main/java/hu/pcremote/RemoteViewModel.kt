package hu.pcremote

import android.app.Application
import android.os.Build
import android.os.SystemClock
import android.os.VibrationEffect
import android.os.Vibrator
import android.os.VibratorManager
import android.provider.Settings as AndroidSettings
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import hu.pcremote.data.Pairing
import hu.pcremote.data.Settings
import hu.pcremote.input.AirMouse
import hu.pcremote.input.LiveTyping
import hu.pcremote.measure.LatencyMeasurement
import hu.pcremote.input.PresentationTimer
import hu.pcremote.input.TimerEvent
import hu.pcremote.net.Auth
import hu.pcremote.net.ClickAction
import hu.pcremote.net.ConnState
import hu.pcremote.net.EditMsg
import hu.pcremote.net.ErrorMsg
import hu.pcremote.net.KeyModifier
import hu.pcremote.net.KeyMsg
import hu.pcremote.net.MAX_TEXT_LENGTH
import hu.pcremote.net.MediaAction
import hu.pcremote.net.MediaMsg
import hu.pcremote.net.MouseButton
import hu.pcremote.net.PairingUri
import hu.pcremote.net.SlideAction
import hu.pcremote.net.SlideMsg
import hu.pcremote.net.TextMode
import hu.pcremote.net.TextMsg
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

class RemoteViewModel(application: Application) : AndroidViewModel(application) {
    private val app = application as RemoteApp

    val connState: StateFlow<ConnState> = app.connection.state

    val pcErrors: SharedFlow<ErrorMsg> = app.connection.errors

    val lastRttMs: StateFlow<Double?> = app.connection.lastRttMs

    val pairingState: StateFlow<PairingState> = app.pairingStore.pairings
        .map { l -> l.active?.let { PairingState.Paired(it, l.items) } ?: PairingState.None }
        .stateIn(viewModelScope, SharingStarted.Eagerly, PairingState.Loading)

    private val _pairingError = MutableStateFlow<String?>(null)
    val pairingError: StateFlow<String?> = _pairingError.asStateFlow()

    private val _pairingAttempt = MutableStateFlow(false)
    val pairingAttempt: StateFlow<Boolean> = _pairingAttempt.asStateFlow()

    private val _paired = MutableSharedFlow<String>(extraBufferCapacity = 1)
    val paired: SharedFlow<String> = _paired.asSharedFlow()

    private var addSucceeded = false

    init {
        viewModelScope.launch {
            val first = pairingState.first { it != PairingState.Loading }
            if (first is PairingState.Paired && app.connection.state.value !is ConnState.Connected
                && app.connection.state.value !is ConnState.Connecting) connectSaved()
        }
    }

    fun onQrScanned(raw: String) {
        val info = PairingUri.parse(raw)
        if (info == null) {
            _pairingError.value = "Ez nem a PC távirányító párosító kódja."
            return
        }
        _pairingError.value = null
        _pairingAttempt.value = true
        resetLiveTyping()
        viewModelScope.launch {
            val auth = Auth.Pair(info.token, app.pairingStore.deviceId(), deviceName())
            app.connection.connect(info.hosts, info.port, info.fingerprint, auth) { ok ->
                val hosts = listOf(ok.host) + (info.hosts - ok.host)
                app.pairingStore.save(Pairing(hosts, info.port, info.fingerprint, ok.secret!!, ok.agentName))
                addSucceeded = true
                _paired.tryEmit(info.fingerprint)
            }
        }
    }

    fun onPairingError(message: String?) {
        _pairingError.value = message ?: "A kódolvasó nem indult el."
    }

    fun startAddPc() {
        addSucceeded = false
        _pairingAttempt.value = false
        _pairingError.value = null
    }

    fun leaveAddPc() {
        _pairingAttempt.value = false
        _pairingError.value = null
        if (!addSucceeded) connectSaved()
    }

    fun connectSaved() {
        val p = (pairingState.value as? PairingState.Paired)?.active ?: return
        connectTo(p)
    }

    private fun connectTo(p: Pairing) {
        viewModelScope.launch {
            val auth = Auth.Hello(app.pairingStore.deviceId(), p.secret)
            app.connection.connect(p.hosts, p.port, p.fingerprint, auth) { ok -> app.pairingStore.preferHost(p.fingerprint, ok.host) }
        }
    }

    fun retryNow() {
        if (!app.connection.retryNow()) connectSaved()
    }

    val isMeasuring: Boolean get() = latency.progress.value.running

    fun switchPc(fingerprint: String) {
        val st = pairingState.value as? PairingState.Paired ?: return
        if (st.active.fingerprint == fingerprint) return
        val target = st.all.firstOrNull { it.fingerprint == fingerprint } ?: return
        resetLiveTyping()
        latency.stop()
        app.connection.disconnect()
        viewModelScope.launch { app.pairingStore.setActive(fingerprint) }
        connectTo(target)
    }

    fun forgetPc(fingerprint: String) {
        val st = pairingState.value as? PairingState.Paired ?: return
        val wasActive = st.active.fingerprint == fingerprint
        if (wasActive) {
            resetLiveTyping()
            latency.stop()
            app.connection.disconnect()
        }
        viewModelScope.launch {
            val next = app.pairingStore.forget(fingerprint)
            if (wasActive) next.active?.let(::connectTo)
        }
    }

    fun disconnect() = app.connection.disconnect()

    private fun deviceName(): String {
        val custom = try {
            AndroidSettings.Global.getString(app.contentResolver, AndroidSettings.Global.DEVICE_NAME)
        } catch (e: Exception) {
            null
        }
        return custom?.trim()?.takeIf { it.isNotEmpty() } ?: "${Build.MANUFACTURER} ${Build.MODEL}".trim()
    }

    fun ping() = app.connection.ping()

    fun move(dx: Int, dy: Int) {
        resetLiveTyping()
        app.connection.queueMove(dx, dy)
    }

    fun click(button: MouseButton, action: ClickAction) {
        resetLiveTyping()
        app.connection.click(button, action)
    }

    fun scroll(notches: Int) {
        resetLiveTyping()
        app.connection.scroll(notches)
    }

    fun sendText(text: String, forceType: Boolean = false): Boolean {
        if (text.isEmpty() || text.length > MAX_TEXT_LENGTH) return false
        resetLiveTyping()
        val mode = if (forceType) TextMode.TYPE else settings.value.textMode
        return app.connection.send(TextMsg(app.connection.nextSeq(), text, mode))
    }

    fun key(key: String, vararg mods: KeyModifier): Boolean {
        resetLiveTyping()
        return app.connection.send(KeyMsg(app.connection.nextSeq(), key, mods.toList()))
    }

    // Ha egy EDIT nem kerül a küldési sorba, a telefon puffere már nem biztos, hogy egyezik a PC-n lévő szöveggel.
    // Ilyenkor ürítjük, és tiszta állapotból folytatjuk.
    private var editLost = false

    private val liveTyping = LiveTyping { e ->
        if (!app.connection.send(EditMsg(app.connection.nextSeq(), e.delete, e.insert))) editLost = true
    }

    private val _liveResets = MutableStateFlow(0)
    val liveResets: StateFlow<Int> = _liveResets.asStateFlow()

    private val _liveText = MutableStateFlow("")
    val liveText: StateFlow<String> = _liveText.asStateFlow()

    fun onLiveField(field: String): String {
        editLost = false
        val result = liveTyping.onFieldChanged(field)
        if (editLost) { resetLiveTyping(); return liveTyping.emptyField }
        _liveText.value = liveTyping.buffer
        return result
    }

    fun resetLiveTyping() {
        if (liveTyping.isClean && _liveText.value.isEmpty()) return
        liveTyping.reset()
        _liveText.value = ""
        _liveResets.value++
    }

    val airMouse = AirMouse()

    val latency = LatencyMeasurement(app.connection, viewModelScope) { app.wifi.lowLatencyActive }

    val settings: StateFlow<Settings> = app.settingsStore.settings
        .stateIn(viewModelScope, SharingStarted.Eagerly, Settings())

    init {
        viewModelScope.launch {
            settings.collect { s ->
                airMouse.sensitivity = s.airMouseSensitivity
                airMouse.useFilter = s.airMouseFilter
            }
        }
    }

    fun updateSettings(change: (Settings) -> Settings) {
        viewModelScope.launch { app.settingsStore.update(change) }
    }

    fun media(action: MediaAction) = app.connection.send(MediaMsg(app.connection.nextSeq(), action))

    fun slide(action: SlideAction): Boolean {
        resetLiveTyping()
        return app.connection.send(SlideMsg(app.connection.nextSeq(), action))
    }

    private val timer = PresentationTimer()
    private var tickJob: Job? = null
    private val _timerUi = MutableStateFlow(timerSnapshot())
    val timerUi: StateFlow<TimerUi> = _timerUi.asStateFlow()

    fun setTimerTarget(minutes: Int) { timer.setTarget(minutes); refreshTimer() }

    fun startTimer() {
        timer.start(now())
        tickJob?.cancel()
        tickJob = viewModelScope.launch {
            while (isActive) {
                refreshTimer()
                timer.poll(now())?.let(::vibrate)
                delay(TIMER_TICK_MS)
            }
        }
    }

    fun pauseTimer() { timer.pause(now()); tickJob?.cancel(); refreshTimer() }

    fun resetTimer() { timer.reset(); tickJob?.cancel(); refreshTimer() }

    private fun now(): Long = SystemClock.elapsedRealtime()

    private fun refreshTimer() { _timerUi.value = timerSnapshot() }

    private fun timerSnapshot(): TimerUi {
        val left = timer.remainingMs(now())
        return TimerUi(PresentationTimer.format(left), timer.isRunning, timer.isStarted, left < 0, (timer.targetMs / 60_000).toInt())
    }

    private val vibrator: Vibrator by lazy {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) app.getSystemService(VibratorManager::class.java).defaultVibrator
        else @Suppress("DEPRECATION") app.getSystemService(Vibrator::class.java)
    }

    private fun vibrate(event: TimerEvent) {
        val effect = when (event) {
            TimerEvent.ONE_MINUTE_LEFT -> VibrationEffect.createOneShot(500, VibrationEffect.DEFAULT_AMPLITUDE)
            TimerEvent.FINISHED -> VibrationEffect.createWaveform(longArrayOf(0, 150, 120, 150, 120, 150), -1)
        }
        vibrator.vibrate(effect)
    }

    private companion object {
        const val TIMER_TICK_MS = 200L
    }
}

data class TimerUi(val text: String, val running: Boolean, val started: Boolean, val overtime: Boolean, val targetMinutes: Int)

sealed interface PairingState {
    data object Loading : PairingState
    data object None : PairingState
    data class Paired(val active: Pairing, val all: List<Pairing>) : PairingState
}
