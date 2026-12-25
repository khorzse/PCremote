package hu.pcremote.net

import org.junit.Assert.assertEquals
import org.junit.Test

class MessagesTest {
    @Test
    fun ping_encodesWithTypeFirstAndNewline() {
        assertEquals("{\"type\":\"PING\",\"seq\":1,\"ts\":123}\n", encode(PingMsg(1, 123)))
    }

    @Test
    fun bye_encodesAsTypeOnly() {
        assertEquals("{\"type\":\"BYE\"}\n", encode(ByeMsg))
    }

    @Test
    fun pong_decodesAndIgnoresUnknownFields() {
        assertEquals(PongMsg(50, 81234567890), decode("{\"type\":\"PONG\",\"seq\":50,\"ts\":81234567890,\"extra\":1}"))
    }

    @Test
    fun error_decodes() {
        assertEquals(ErrorMsg("UNSUPPORTED", "x"), decode("{\"type\":\"ERROR\",\"code\":\"UNSUPPORTED\",\"message\":\"x\"}"))
    }

    @Test
    fun roundTrip_keepsValues() {
        val m = PingMsg(42, Long.MAX_VALUE)
        assertEquals(m, decode(encode(m).trimEnd()))
    }

    @Test
    fun move_encodesAsInSpec() {
        assertEquals("{\"type\":\"MOVE\",\"seq\":42,\"dx\":12,\"dy\":-3}\n", encode(MoveMsg(42, 12, -3)))
    }

    @Test
    fun click_encodesLowercaseButtonAndAction() {
        assertEquals(
            "{\"type\":\"CLICK\",\"seq\":43,\"button\":\"left\",\"action\":\"click\"}\n",
            encode(ClickMsg(43, MouseButton.LEFT, ClickAction.CLICK))
        )
        assertEquals(
            "{\"type\":\"CLICK\",\"seq\":44,\"button\":\"right\",\"action\":\"down\"}\n",
            encode(ClickMsg(44, MouseButton.RIGHT, ClickAction.DOWN))
        )
    }

    @Test
    fun click_roundTrip() {
        for (b in MouseButton.entries) for (a in ClickAction.entries) {
            val m = ClickMsg(1, b, a)
            assertEquals(m, decode(encode(m).trimEnd()))
        }
    }

    @Test
    fun scroll_encodesAsInSpec_withDxDefaultZero() {
        assertEquals("{\"type\":\"SCROLL\",\"seq\":44,\"dy\":-1,\"dx\":0}\n", encode(ScrollMsg(44, -1)))
    }

    @Test
    fun text_encodesAccentsUnescaped() {
        assertEquals(
            "{\"type\":\"TEXT\",\"seq\":45,\"text\":\"Árvíztűrő tükörfúrógép\",\"mode\":\"paste\"}\n",
            encode(TextMsg(45, "Árvíztűrő tükörfúrógép"))
        )
    }

    @Test
    fun text_typeMode_encodesLowercase() {
        assertEquals(
            "{\"type\":\"TEXT\",\"seq\":2,\"text\":\"x\",\"mode\":\"type\"}\n",
            encode(TextMsg(2, "x", TextMode.TYPE))
        )
    }

    @Test
    fun text_newlineAndQuote_areEscapedOnOneLine() {
        val line = encode(TextMsg(1, "a\"b\nc"))
        assertEquals("{\"type\":\"TEXT\",\"seq\":1,\"text\":\"a\\\"b\\nc\",\"mode\":\"paste\"}\n", line)
        assertEquals(TextMsg(1, "a\"b\nc"), decode(line.trimEnd()))
    }

    @Test
    fun edit_encodesAsInSpec() {
        assertEquals("{\"type\":\"EDIT\",\"seq\":45,\"del\":3,\"text\":\"ök \"}\n", encode(EditMsg(45, 3, "ök ")))
    }

    @Test
    fun edit_newlineAndEmptyText_roundTrip() {
        val enter = encode(EditMsg(1, 0, "\n"))
        assertEquals("{\"type\":\"EDIT\",\"seq\":1,\"del\":0,\"text\":\"\\n\"}\n", enter)
        assertEquals(EditMsg(1, 0, "\n"), decode(enter.trimEnd()))
        assertEquals(EditMsg(2, 1, ""), decode(encode(EditMsg(2, 1, "")).trimEnd()))
    }

    @Test
    fun key_encodesAsInSpec() {
        assertEquals(
            "{\"type\":\"KEY\",\"seq\":46,\"key\":\"C\",\"mods\":[\"CTRL\"]}\n",
            encode(KeyMsg(46, "C", listOf(KeyModifier.CTRL)))
        )
    }

    @Test
    fun key_withoutMods_sendsEmptyList() {
        assertEquals("{\"type\":\"KEY\",\"seq\":1,\"key\":\"ENTER\",\"mods\":[]}\n", encode(KeyMsg(1, "ENTER")))
    }

    @Test
    fun media_encodesAsInSpec() {
        assertEquals("{\"type\":\"MEDIA\",\"seq\":47,\"action\":\"VOL_UP\"}\n", encode(MediaMsg(47, MediaAction.VOL_UP)))
        assertEquals("{\"type\":\"MEDIA\",\"seq\":1,\"action\":\"PLAY_PAUSE\"}\n", encode(MediaMsg(1, MediaAction.PLAY_PAUSE)))
    }

    @Test
    fun slide_encodesAsInSpec() {
        assertEquals("{\"type\":\"SLIDE\",\"seq\":48,\"action\":\"NEXT\"}\n", encode(SlideMsg(48, SlideAction.NEXT)))
    }

    @Test
    fun mediaAndSlide_roundTripAllActions() {
        for (a in MediaAction.entries) assertEquals(MediaMsg(1, a), decode(encode(MediaMsg(1, a)).trimEnd()))
        for (a in SlideAction.entries) assertEquals(SlideMsg(1, a), decode(encode(SlideMsg(1, a)).trimEnd()))
    }

    @Test
    fun pairAndHello_encodeAsInSpec_withProto() {
        assertEquals(
            "{\"type\":\"PAIR\",\"token\":\"q9X\",\"deviceId\":\"3f1c\",\"deviceName\":\"Pixel 8\",\"proto\":1}\n",
            encode(PairMsg("q9X", "3f1c", "Pixel 8"))
        )
        assertEquals(
            "{\"type\":\"HELLO\",\"deviceId\":\"3f1c\",\"secret\":\"Zx\",\"proto\":1}\n",
            encode(HelloMsg("3f1c", "Zx"))
        )
    }

    @Test
    fun pairOkAndHelloOk_decode() {
        assertEquals(PairOkMsg("Zx", "DESKTOP-KH"), decode("{\"type\":\"PAIR_OK\",\"secret\":\"Zx\",\"agentName\":\"DESKTOP-KH\"}"))
        assertEquals(HelloOkMsg("DESKTOP-KH", 1), decode("{\"type\":\"HELLO_OK\",\"agentName\":\"DESKTOP-KH\",\"proto\":1}"))
    }

    @Test(expected = IllegalArgumentException::class)
    fun unknownType_throws() {
        decode("{\"type\":\"FOO\"}")
    }

    @Test(expected = IllegalArgumentException::class)
    fun invalidJson_throws() {
        decode("nem json")
    }
}
