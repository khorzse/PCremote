package hu.pcremote.measure

import android.os.SystemClock
import hu.pcremote.net.ConnState
import hu.pcremote.net.ConnectionManager
import hu.pcremote.net.PingMsg
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

/**
 * A PING-ek rögzített időközönként mennek, a PONG alapján monoton órával számoljuk az RTT-t. Az egy másodpercen belül
 * meg nem érkező válasz elveszett mintának számít.
 */
class LatencyMeasurement(
    private val connection: ConnectionManager,
    private val scope: CoroutineScope,
    private val wifiLockActive: () -> Boolean
) {
    data class Progress(
        val running: Boolean = false, val label: String = "", val total: Int = 0,
        val sent: Int = 0, val received: Int = 0, val lost: Int = 0,
        val samples: List<LatencySample> = emptyList(), val summary: LatencySummary? = null,
        val stoppedReason: String? = null,
        val wifiLock: Boolean = false
    )

    private val _progress = MutableStateFlow(Progress())
    val progress: StateFlow<Progress> = _progress.asStateFlow()

    private var job: Job? = null

    fun start(count: Int, intervalMs: Long, label: String) {
        if (job?.isActive == true) return
        job = scope.launch {
            val samples = ArrayList<LatencySample>(count)
            val sentAt = HashMap<Long, Int>(count * 2)
            val lock = wifiLockActive()
            _progress.value = Progress(running = true, label = label, total = count, wifiLock = lock)
            connection.measuring = true
            var reason: String? = null
            val collector = launch {
                connection.pongs.collect { p ->
                    val rtt = p.receivedNs - p.ts
                    if (rtt > LOST_AFTER_MS * 1_000_000) return@collect
                    synchronized(samples) {
                        val i = sentAt[p.seq] ?: return@collect
                        if (samples[i].rttMs == null) samples[i] = samples[i].copy(rttMs = rtt / 1e6)
                    }
                }
            }
            try {
                for (k in 0 until count) {
                    if (connection.state.value !is ConnState.Connected) { reason = "A kapcsolat megszakadt."; break }
                    val t = now()
                    val seq = connection.nextSeq()
                    synchronized(samples) { sentAt[seq] = samples.size; samples.add(LatencySample(seq, null, t)) }
                    if (!connection.send(PingMsg(seq, t))) { reason = "A PING nem ment ki – nincs kapcsolat."; break }
                    publish(samples, k + 1, count, label, t)
                    delay(intervalMs)
                }
                if (reason == null) delay(LOST_AFTER_MS)
            } finally {
                collector.cancel()
                connection.measuring = false
                val done = synchronized(samples) { samples.toList() }
                _progress.value = Progress(
                    running = false, label = label, total = count, sent = done.size,
                    received = done.count { it.rttMs != null }, lost = done.count { it.rttMs == null },
                    samples = done, summary = LatencyStats.summarize(done), stoppedReason = reason, wifiLock = lock
                )
            }
        }
    }

    fun stop() {
        job?.cancel()
    }

    private fun publish(samples: List<LatencySample>, sent: Int, total: Int, label: String, nowNs: Long) {
        val (received, lost) = synchronized(samples) {
            samples.count { it.rttMs != null } to
                samples.count { it.rttMs == null && nowNs - it.tSendNs > LOST_AFTER_MS * 1_000_000 }
        }
        _progress.value = Progress(running = true, label = label, total = total, sent = sent, received = received, lost = lost)
    }

    private fun now(): Long = SystemClock.elapsedRealtimeNanos()

    private companion object {
        const val LOST_AFTER_MS = 1_000L
    }
}
