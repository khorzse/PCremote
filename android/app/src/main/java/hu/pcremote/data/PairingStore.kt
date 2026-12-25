package hu.pcremote.data

import android.content.Context
import androidx.datastore.preferences.core.MutablePreferences
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import java.util.UUID

private val Context.dataStore by preferencesDataStore(name = "pairing")

class PairingStore(private val context: Context) {
    val pairings: Flow<PairingList> = context.dataStore.data.map(::read)

    suspend fun deviceId(): String {
        context.dataStore.data.first()[DEVICE_ID]?.let { return it }
        val id = UUID.randomUUID().toString()
        context.dataStore.edit { if (it[DEVICE_ID] == null) it[DEVICE_ID] = id }
        return context.dataStore.data.first()[DEVICE_ID]!!
    }

    suspend fun save(pairing: Pairing) = update { it.upsert(pairing) }

    suspend fun setActive(fingerprint: String) = update { it.setActive(fingerprint) }

    suspend fun preferHost(fingerprint: String, host: String) = update { it.preferHost(fingerprint, host) }

    suspend fun forget(fingerprint: String): PairingList = update { it.remove(fingerprint) }

    private suspend fun update(change: (PairingList) -> PairingList): PairingList {
        var result = PairingList()
        context.dataStore.edit { prefs ->
            result = change(read(prefs))
            prefs[PCS] = result.encode()
            removeLegacy(prefs)
        }
        return result
    }

    private fun read(p: Preferences): PairingList =
        p[PCS]?.let(PairingList::decode) ?: PairingList.fromLegacy(legacy(p))

    private fun legacy(p: Preferences): Pairing? {
        val secret = p[SECRET] ?: return null
        return Pairing(
            hosts = p[HOSTS].orEmpty().split(',').filter { it.isNotBlank() },
            port = p[PORT] ?: return null,
            fingerprint = p[FINGERPRINT] ?: return null,
            secret = secret,
            agentName = p[AGENT_NAME].orEmpty()
        )
    }

    private fun removeLegacy(p: MutablePreferences) {
        p.remove(HOSTS); p.remove(PORT); p.remove(FINGERPRINT); p.remove(SECRET); p.remove(AGENT_NAME)
    }

    private companion object {
        val DEVICE_ID = stringPreferencesKey("device_id")
        val PCS = stringPreferencesKey("pcs")
        val HOSTS = stringPreferencesKey("hosts")
        val PORT = intPreferencesKey("port")
        val FINGERPRINT = stringPreferencesKey("fingerprint")
        val SECRET = stringPreferencesKey("secret")
        val AGENT_NAME = stringPreferencesKey("agent_name")
    }
}
