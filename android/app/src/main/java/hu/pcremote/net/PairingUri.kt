package hu.pcremote.net

import java.net.URI
import java.net.URISyntaxException
import java.net.URLDecoder

data class PairingInfo(val hosts: List<String>, val port: Int, val fingerprint: String, val token: String, val pcName: String)

object PairingUri {
    private val IPV4 = Regex("""^((25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(25[0-5]|2[0-4]\d|1?\d?\d)$""")
    private val TOKEN = Regex("""^[A-Za-z0-9_-]{22}$""")
    private const val MAX_HOSTS = 3

    fun parse(raw: String): PairingInfo? {
        val uri = try { URI(raw.trim()) } catch (e: URISyntaxException) { return null }
        if (!uri.scheme.equals("pcremote", ignoreCase = true) || uri.host != "pair") return null
        val query = uri.rawQuery ?: return null
        val params = query.split('&').mapNotNull { part ->
            val i = part.indexOf('=')
            if (i <= 0) null else part.substring(0, i) to decode(part.substring(i + 1))
        }.toMap()

        if (params["v"] != "1") return null
        val hosts = params["h"].orEmpty().split(',').map { it.trim() }.filter { it.isNotEmpty() }
        if (hosts.isEmpty() || hosts.size > MAX_HOSTS || !hosts.all { IPV4.matches(it) }) return null
        val port = params["p"]?.toIntOrNull()?.takeIf { it in 1..65535 } ?: return null
        val fp = Fingerprint.normalize(params["fp"].orEmpty()) ?: return null
        val token = params["t"]?.takeIf { TOKEN.matches(it) } ?: return null
        val name = params["n"].orEmpty().ifBlank { hosts[0] }
        return PairingInfo(hosts, port, fp, token, name)
    }

    // Az URLDecoder a pluszjelet űrlapkódolás szerint szóközzé alakítaná. Itt valódi URI-t olvasunk, ezért a pluszjelet
    // előbb külön megvédjük.
    private fun decode(s: String): String = URLDecoder.decode(s.replace("+", "%2B"), "UTF-8")
}
