package hu.pcremote

import android.app.Application
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.ProcessLifecycleOwner
import hu.pcremote.data.PairingStore
import hu.pcremote.data.SettingsStore
import hu.pcremote.net.ConnectionManager
import hu.pcremote.net.WifiBinder
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

class RemoteApp : Application() {
    val appScope = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    val pairingStore by lazy { PairingStore(this) }

    val settingsStore by lazy { SettingsStore(this) }

    val wifi by lazy { WifiBinder(this) }

    val connection by lazy { ConnectionManager(appScope, wifi) }

    override fun onCreate() {
        super.onCreate()
        wifi.onAvailable = { connection.onNetworkAvailable() }
        wifi.onLost = { network -> connection.onNetworkLost(network) }
        wifi.start()
        appScope.launch { settingsStore.settings.collect { wifi.setLowLatencyEnabled(it.lowLatencyWifi) } }
        ProcessLifecycleOwner.get().lifecycle.addObserver(LifecycleEventObserver { _, event ->
            when (event) {
                Lifecycle.Event.ON_START -> connection.resume()
                Lifecycle.Event.ON_STOP -> connection.pause()
                else -> Unit
            }
        })
    }
}
