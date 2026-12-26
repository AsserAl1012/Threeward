package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.VaultHeader
import java.io.ByteArrayInputStream
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertSame
import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

/** The app's own rules (Rules.kt). No phone needed. */
class RulesTests {
    private fun header(epoch: Int, revision: Long, id: String = "vault-a") = VaultHeader(vaultId = id, epoch = epoch, revision = revision)

    // ---- which vault copies are let in ----

    @Test
    fun `a phone that has opened nothing lets any copy in`() {
        assertFalse(Records().isOlder(header(1, 1)))
    }

    @Test
    fun `an older revision or an older epoch is refused, the same or newer is let in`() {
        val records = Records().opened(header(2, 10))
        assertTrue(records.isOlder(header(2, 9)))
        assertTrue(records.isOlder(header(1, 50)))
        assertFalse(records.isOlder(header(2, 10)))
        assertFalse(records.isOlder(header(2, 11)))
        assertFalse(records.isOlder(header(3, 1)))
    }

    @Test
    fun `each vault is judged by its own record, so swapping vaults cannot sneak an old copy back`() {
        val records = Records().opened(header(1, 10, "vault-a")).opened(header(1, 2, "vault-b"))
        assertFalse(records.isOlder(header(1, 5, "vault-b")))
        assertTrue(records.isOlder(header(1, 5, "vault-a")))
    }

    @Test
    fun `opening an older copy never lowers the record`() {
        val records = Records().opened(header(2, 10))
        assertSame(records, records.opened(header(2, 3)))
        assertSame(records, records.opened(header(1, 99)))
        assertSame(records, records.opened(header(2, 10)))
    }

    @Test
    fun `the record file reads back what was written`() {
        val records = Records().opened(header(2, 10, "dGVzdA==")).opened(header(1, 3, "b3RoZXI="))
        val back = Records.parse(records.toText())
        assertEquals(records.toText(), back.toText())
        assertTrue(back.isOlder(header(2, 9, "dGVzdA==")))
        assertEquals("", Records.parse("").toText())
    }

    @Test
    fun `a damaged record file says so instead of letting everything in`() {
        for (bad in listOf("vault-a 2", "vault-a two 10", "vault-a 2 10 extra")) {
            assertThrows(PhoneException::class.java) { Records.parse(bad) }
        }
    }

    // ---- reading the picked file ----

    @Test
    fun `a file up to the limit is read whole, one past it is refused`() {
        val bytes = ByteArray(200_000) { it.toByte() }
        assertTrue(bytes.contentEquals(readVaultFile(ByteArrayInputStream(bytes), limit = 200_000)))
        val e = assertThrows(PhoneException::class.java) { readVaultFile(ByteArrayInputStream(bytes), limit = 199_999) }
        assertEquals("That file is far too big to be a Threeward vault.", e.message)
    }

    // ---- the five-minute lock ----

    @Test
    fun `the lock comes five minutes after the last touch, not the first`() {
        var now = 1_000L
        val timer = LockTimer({ now })
        assertEquals(300_000, timer.msLeft())

        now += 240_000
        timer.touch()
        now += 299_999
        assertFalse(timer.isUp())
        assertEquals(1, timer.msLeft())

        now += 1
        assertTrue(timer.isUp())
        now += 60_000
        assertEquals(0, timer.msLeft())
    }

    // ---- the list ----

    @Test
    fun `search matches name, login and notes in any case, hides deleted entries, and sorts A to Z`() {
        val entries = listOf(
            Entry(name = "zebra.com", username = "me"),
            Entry(name = "Apple", email = "x@mail.test"),
            Entry(name = "bank", notes = "Joint account"),
            Entry(name = "gone.com", deleted = true),
        )
        assertEquals(listOf("Apple", "bank", "zebra.com"), shown(entries, "").map { it.name })
        assertEquals(listOf("Apple"), shown(entries, " MAIL.test ").map { it.name })
        assertEquals(listOf("bank"), shown(entries, "joint").map { it.name })
        assertEquals(emptyList<Entry>(), shown(entries, "gone"))
        assertEquals("me", entries[0].who)
        assertEquals("x@mail.test", entries[1].who)
        assertEquals("", entries[2].who)
    }
}
