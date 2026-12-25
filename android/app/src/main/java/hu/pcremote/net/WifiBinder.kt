package hu.pcremote.net

import android.content.Context
import android.net.ConnectivityManager
import android.net.Network
import android.net.NetworkCapabilities
import android.net.NetworkRequest
import android.net.wifi.WifiManager
import java.io.IOException
import java.net.Socket

/**
 * A socketet a helyi Wi-Fi-hálózathoz kötjük, hogy internet nélküli Wi-Fi mellett se a mobilnetet válassza a rendszer.
 * Élő kapcsolatnál opcionálisan alacsony késleltetésű Wi-Fi-zár is működik.
 */
class WifiBinder(context: Context) {
    private val connectivity = context.getSystemService(ConnectivityManager::class.java)
    private val lock = context.getSystemService(WifiManager::class.java)
        .createWifiLock(WifiManager.WIFI_MODE_FULL_LOW_LATENCY, "pcremote")
        .apply { setReferenceCounted(false) }

    @Volatile var current: Network? = null; private set

    var onAvailable: (() -> Unit)? = null

    var onLost: ((Network) -> Unit)? = null

    private val callback = object : ConnectivityManager.NetworkCallback() {
        override fun onAvailable(network: Network) {
            current = network
            onAvailable?.invoke()
        }

        override fun onLost(network: Network) {
            if (current == network) current = null
            onLost?.invoke(network)
        }
    }

    fun start() {
        val request = NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI).build()
        connectivity.registerNetworkCallback(request, callback)
    }

    fun bind(socket: Socket): Network? {
        val network = current ?: return null
        return try {
            network.bindSocket(socket)
            network
        } catch (e: IOException) {
            null
        }
    }

    @Volatile private var wanted = false
    @Volatile private var enabled = true

    val lowLatencyActive: Boolean get() = lock.isHeld

    fun setLowLatencyEnabled(on: Boolean) {
        enabled = on
        if (on && wanted) lock.acquire() else if (!on && lock.isHeld) lock.release()
    }

    fun acquireLowLatency() { wanted = true; if (enabled && !lock.isHeld) lock.acquire() }

    fun releaseLowLatency() { wanted = false; if (lock.isHeld) lock.release() }
}
