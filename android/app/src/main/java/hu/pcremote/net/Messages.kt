package hu.pcremote.net

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

const val DEFAULT_PORT = 47800

val json = Json { classDiscriminator = "type"; ignoreUnknownKeys = true; encodeDefaults = true }

@Serializable sealed interface Msg

const val PROTOCOL_VERSION = 1

@Serializable @SerialName("PAIR") data class PairMsg(val token: String, val deviceId: String, val deviceName: String, val proto: Int = PROTOCOL_VERSION) : Msg

@Serializable @SerialName("HELLO") data class HelloMsg(val deviceId: String, val secret: String, val proto: Int = PROTOCOL_VERSION) : Msg

@Serializable @SerialName("PAIR_OK") data class PairOkMsg(val secret: String, val agentName: String) : Msg

@Serializable @SerialName("HELLO_OK") data class HelloOkMsg(val agentName: String, val proto: Int = PROTOCOL_VERSION) : Msg

@Serializable @SerialName("PING") data class PingMsg(val seq: Long, val ts: Long) : Msg

@Serializable @SerialName("PONG") data class PongMsg(val seq: Long, val ts: Long) : Msg

@Serializable @SerialName("ERROR") data class ErrorMsg(val code: String, val message: String = "") : Msg

@Serializable enum class MouseButton { @SerialName("left") LEFT, @SerialName("right") RIGHT, @SerialName("middle") MIDDLE }

@Serializable enum class ClickAction { @SerialName("click") CLICK, @SerialName("double") DOUBLE, @SerialName("down") DOWN, @SerialName("up") UP }

@Serializable @SerialName("MOVE") data class MoveMsg(val seq: Long, val dx: Int, val dy: Int) : Msg

@Serializable @SerialName("CLICK") data class ClickMsg(val seq: Long, val button: MouseButton, val action: ClickAction) : Msg

@Serializable @SerialName("SCROLL") data class ScrollMsg(val seq: Long, val dy: Int, val dx: Int = 0) : Msg

/**
 * A szöveghatár UTF-16 kódegységben értendő, mert a Kotlin és a C# sztringhossza is így számol. A nagyobb üzenetet az
 * ügynök elutasítja.
 */
const val MAX_TEXT_LENGTH = 1000

@Serializable enum class TextMode { @SerialName("paste") PASTE, @SerialName("type") TYPE }

@Serializable @SerialName("TEXT") data class TextMsg(val seq: Long, val text: String, val mode: TextMode = TextMode.PASTE) : Msg

const val MAX_EDIT_DELETE = 1000

@Serializable @SerialName("EDIT") data class EditMsg(val seq: Long, val del: Int, val text: String) : Msg

@Serializable enum class KeyModifier { CTRL, SHIFT, ALT, WIN }

@Serializable @SerialName("KEY") data class KeyMsg(val seq: Long, val key: String, val mods: List<KeyModifier> = emptyList()) : Msg

@Serializable enum class MediaAction { PLAY_PAUSE, NEXT, PREV, STOP, VOL_UP, VOL_DOWN, MUTE }

@Serializable @SerialName("MEDIA") data class MediaMsg(val seq: Long, val action: MediaAction) : Msg

@Serializable enum class SlideAction { NEXT, PREV, BLACK, START, END }

@Serializable @SerialName("SLIDE") data class SlideMsg(val seq: Long, val action: SlideAction) : Msg

const val AUTH_FAILED = "AUTH_FAILED"
const val TOKEN_INVALID = "TOKEN_INVALID"
const val PROTO_MISMATCH = "PROTO_MISMATCH"
const val NOT_AUTHENTICATED = "NOT_AUTHENTICATED"

const val PASTE_TIMEOUT = "PASTE_TIMEOUT"

@Serializable @SerialName("BYE") data object ByeMsg : Msg

fun encode(m: Msg): String = json.encodeToString(Msg.serializer(), m) + "\n"

fun decode(line: String): Msg = json.decodeFromString(Msg.serializer(), line)
