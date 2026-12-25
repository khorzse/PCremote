package hu.pcremote.data

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Test

class PairingListTest {
    private fun pc(fp: String, name: String = "PC-$fp", hosts: List<String> = listOf("192.168.0.$fp")) =
        Pairing(hosts, 47800, fp, "titok-$fp", name)

    private val a = pc("1")
    private val b = pc("2")
    private val c = pc("3")

    @Test
    fun empty_hasNoActive() {
        assertNull(PairingList().active)
    }

    @Test
    fun upsert_newPc_isAddedAtTheEnd_andBecomesActive() {
        val l = PairingList().upsert(a).upsert(b)
        assertEquals(listOf(a, b), l.items)
        assertEquals(b, l.active)
    }

    @Test
    fun upsert_sameFingerprint_replacesInPlace_noDuplicate() {
        val repaired = pc("1", name = "PC-1-uj", hosts = listOf("10.0.0.5"))
        val l = PairingList().upsert(a).upsert(b).upsert(repaired)
        assertEquals(listOf(repaired, b), l.items)
        assertEquals(repaired, l.active)
    }

    @Test
    fun remove_inactive_keepsActive() {
        val l = PairingList().upsert(a).upsert(b).upsert(c).setActive("2").remove("3")
        assertEquals(listOf(a, b), l.items)
        assertEquals(b, l.active)
    }

    @Test
    fun remove_active_firstRemainingBecomesActive() {
        val l = PairingList().upsert(a).upsert(b).upsert(c).remove("3")
        assertEquals(a, l.active)
        assertEquals("1", l.activeFingerprint)
    }

    @Test
    fun remove_last_leavesEmptyList() {
        val l = PairingList().upsert(a).remove("1")
        assertEquals(emptyList<Pairing>(), l.items)
        assertNull(l.active)
        assertNull(l.activeFingerprint)
    }

    @Test
    fun remove_unknown_changesNothing() {
        val l = PairingList().upsert(a).upsert(b)
        assertEquals(l, l.remove("9"))
    }

    @Test
    fun setActive_switchesBetweenPcs() {
        val l = PairingList().upsert(a).upsert(b).setActive("1")
        assertEquals(a, l.active)
        assertEquals(b, l.setActive("2").active)
    }

    @Test
    fun setActive_unknown_returnsSameList() {
        val l = PairingList().upsert(a)
        assertSame(l, l.setActive("9"))
    }

    @Test
    fun active_fallsBackToFirst_whenFingerprintMissing() {
        assertEquals(a, PairingList(listOf(a, b), activeFingerprint = "9").active)
    }

    @Test
    fun preferHost_movesHostForward_onlyForThatPc() {
        val multi = pc("1", hosts = listOf("192.168.0.10", "10.0.0.10"))
        val l = PairingList().upsert(multi).upsert(b).preferHost("1", "10.0.0.10")
        assertEquals(listOf("10.0.0.10", "192.168.0.10"), l.items[0].hosts)
        assertEquals(b, l.items[1])
        assertEquals("2", l.activeFingerprint)
    }

    @Test
    fun fromLegacy_singlePairing_becomesTheActiveOne() {
        assertEquals(PairingList(listOf(a), "1"), PairingList.fromLegacy(a))
        assertEquals(PairingList(), PairingList.fromLegacy(null))
    }

    @Test
    fun json_roundTrip_keepsAccentedNamesAndActive() {
        val l = PairingList().upsert(pc("1", name = "Árvíztűrő-PC")).upsert(b).setActive("1")
        assertEquals(l, PairingList.decode(l.encode()))
    }

    @Test
    fun decode_missingOrCorrupt_givesEmptyList() {
        assertEquals(PairingList(), PairingList.decode(null))
        assertEquals(PairingList(), PairingList.decode("nem json"))
    }
}
