package hu.pcremote.data

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/**
 * A párosítási titok titkosítás nélkül kerül a DataStore-fájlba. Mivel az alkalmazás mentése engedélyezett, és a
 * mentési szabályok nem zárják ki ezt a fájlt, az automatikus mentéssel vagy eszközátvitellel a titok kikerülhet a
 * telefonról; rootolt vagy kompromittált eszközön szintén hozzáférhető lehet.
 */
@Serializable
data class Pairing(val hosts: List<String>, val port: Int, val fingerprint: String, val secret: String, val agentName: String)

@Serializable
data class PairingList(val items: List<Pairing> = emptyList(), val activeFingerprint: String? = null) {
    val active: Pairing? get() = items.firstOrNull { it.fingerprint == activeFingerprint } ?: items.firstOrNull()

    fun upsert(pairing: Pairing): PairingList {
        val i = items.indexOfFirst { it.fingerprint == pairing.fingerprint }
        val next = if (i >= 0) items.toMutableList().also { it[i] = pairing } else items + pairing
        return PairingList(next, pairing.fingerprint)
    }

    fun remove(fingerprint: String): PairingList {
        val next = items.filterNot { it.fingerprint == fingerprint }
        val keep = activeFingerprint != fingerprint && next.any { it.fingerprint == activeFingerprint }
        return PairingList(next, if (keep) activeFingerprint else next.firstOrNull()?.fingerprint)
    }

    fun setActive(fingerprint: String): PairingList =
        if (items.any { it.fingerprint == fingerprint }) copy(activeFingerprint = fingerprint) else this

    fun preferHost(fingerprint: String, host: String): PairingList = copy(items = items.map { p ->
        if (p.fingerprint == fingerprint && host in p.hosts) p.copy(hosts = listOf(host) + (p.hosts - host)) else p
    })

    fun encode(): String = JSON.encodeToString(this)

    companion object {
        private val JSON = Json { ignoreUnknownKeys = true }

        fun decode(text: String?): PairingList =
            text?.let { runCatching { JSON.decodeFromString<PairingList>(it) }.getOrNull() } ?: PairingList()

        fun fromLegacy(pairing: Pairing?): PairingList =
            if (pairing == null) PairingList() else PairingList(listOf(pairing), pairing.fingerprint)
    }
}
