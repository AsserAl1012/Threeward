package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.Aead
import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.VaultHeader
import io.github.asseral1012.threeward.sync.Answer
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.file.Path
import kotlinx.serialization.json.Json
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.BeforeEach
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows
import org.junit.jupiter.api.io.TempDir

/** What the phone does with a vault that came in, over Bluetooth or as a file (SyncRules.kt). No phone and no Bluetooth needed. */
class SyncRulesTests {
    @TempDir lateinit var folder: Path
    private val vaultFile get() = folder.resolve("vault.pv").toFile()
    private val beforeFile get() = folder.resolve("before.pv").toFile()
    private val recordsFile get() = folder.resolve("seen.txt").toFile()

    private val key = ByteArray(32) { it.toByte() }
    private val bank = Entry("1", "bank.com", password = "new", updatedAt = 200)
    private val mail = Entry("2", "mail.com", updatedAt = 100)
    private val here = listOf(bank, mail)
    private val now = vault(5, here)
    private var asked: List<String>? = null

    /** A whole vault file, as the computer writes it. */
    private fun vault(revision: Long, entries: List<Entry>, id: String = "vault-a", epoch: Int = 1, key: ByteArray = this.key): ByteArray {
        val header = """{"formatVersion":1,"vaultId":"$id","epoch":$epoch,"revision":$revision}""".toByteArray()
        val body = Aead.seal(key, Json.encodeToString(entries).toByteArray(), header)
        return ByteBuffer.allocate(10 + header.size + body.size).order(ByteOrder.LITTLE_ENDIAN)
            .put("PVLT".toByteArray()).putShort(1).putInt(header.size).put(header).put(body).array()
    }

    @BeforeEach
    fun `The phone has opened number 5`() {
        vaultFile.writeBytes(now)
        recordsFile.writeText(Records().opened(VaultHeader(vaultId = "vault-a", revision = 5)).toText())
    }

    private fun take(sent: ByteArray, recordsFile: File = this.recordsFile, yes: Boolean = false) =
        takeOver(sent, key, vaultFile, recordsFile, here) { lost ->
            asked = lost.map { it.name }
            yes
        }

    private fun assertNothingChanged() {
        assertArrayEquals(now, vaultFile.readBytes())
        assertEquals("vault-a 1 5\n", recordsFile.readText())
    }

    @Test
    fun `a newer vault takes the place of the one here, and its number is remembered`() {
        val newer = vault(6, here + Entry("3", "shop.com"))
        val taken = take(newer)
        assertEquals(Answer.SAVED, taken.answer)
        assertEquals(listOf("bank.com", "mail.com", "shop.com"), taken.entries!!.map { it.name })
        assertArrayEquals(newer, vaultFile.readBytes())
        assertEquals("vault-a 1 6\n", recordsFile.readText())
        assertNull(asked)
    }

    @Test
    fun `the same vault again is fine`() {
        assertEquals(Answer.SAVED, take(now).answer)
        assertNothingChanged()
    }

    @Test
    fun `an old one put back on the stick is not taken, and nobody is asked`() {
        val taken = take(vault(4, listOf(bank)))
        assertEquals(Answer.OLDER, taken.answer)
        assertNull(taken.entries)
        assertNull(asked)
        assertNothingChanged()
    }

    @Test
    fun `another vault, one from before or after a theft, one with another key and a damaged one are refused`() {
        val newer = vault(6, here)
        for (bad in listOf(
            vault(6, here, id = "vault-b"), vault(6, here, epoch = 2), vault(6, here, epoch = 0), vault(6, here, key = ByteArray(32)),
            newer.copyOf().also { it[it.size - 1]++ }, newer.copyOf(newer.size - 1), ByteArray(0), "not a vault at all".toByteArray(),
        )) {
            val taken = take(bad)
            assertEquals(Answer.REFUSED, taken.answer)
            assertTrue(taken.words.startsWith("The vault from your computer was not taken. ") && taken.words.length > 60, taken.words)
            assertNothingChanged()
        }
        assertNull(asked)
    }

    @Test
    fun `what the copy here has more is named, and only a yes lets it go`() {
        // mail.com is missing. bank.com has an earlier password.
        val parted = vault(9, listOf(bank.copy(password = "old", updatedAt = 199), Entry("3", "shop.com")))

        assertEquals(Answer.REFUSED, take(parted).answer)
        assertEquals(listOf("bank.com", "mail.com"), asked)
        assertNothingChanged()

        assertEquals(Answer.SAVED, take(parted, yes = true).answer)
        assertArrayEquals(parted, vaultFile.readBytes())
        assertEquals("vault-a 1 9\n", recordsFile.readText())
    }

    @Test
    fun `a later version, or one deleted there or here, is nothing lost`() {
        assertEquals(emptyList<Entry>(), lost(here, listOf(bank.copy(updatedAt = 201), mail.copy(name = "", deleted = true, updatedAt = 101))))
        assertEquals(emptyList<Entry>(), lost(listOf(bank, mail.copy(name = "", deleted = true, updatedAt = 150)), here))
    }

    @Test
    fun `a full phone says so, and never remembers a number it has no vault for`() {
        folder.resolve("vault.pv.new").toFile().mkdir() // so the new file cannot be written
        val taken = take(vault(6, here))
        assertEquals(Answer.REFUSED, taken.answer)
        assertNothingChanged()
    }

    @Test
    fun `a sync that is ended while it asks changes nothing`() {
        assertThrows<InterruptedException> {
            takeOver(vault(6, listOf(bank)), key, vaultFile, recordsFile, here) { throw InterruptedException() }
        }
        assertNothingChanged()
    }

    // ---- as a file, brought over by hand ----

    /** Puts [file] there the way PhoneVault.importVault does, and opens it. */
    private fun open(file: ByteArray, replace: (List<Entry>) -> Boolean = { error("It asked.") }): List<String> {
        if (!beforeFile.exists()) writeAtomically(beforeFile, vaultFile.readBytes())
        writeAtomically(vaultFile, file)
        return openCopy(file, key, vaultFile, beforeFile, recordsFile, replace).map { it.name }
    }

    private fun assertTaken(file: ByteArray) {
        assertArrayEquals(file, vaultFile.readBytes())
        assertEquals("vault-a 1 6\n", recordsFile.readText())
        assertFalse(beforeFile.exists())
    }

    @Test
    fun `a newer file opens, and the copy from before goes`() {
        val newer = vault(6, here)
        assertEquals(listOf("bank.com", "mail.com"), open(newer))
        assertTaken(newer)
    }

    @Test
    fun `a file that was cut off brings the copy from before back`() {
        val newer = vault(6, here)
        assertTrue(assertThrows<PhoneException> { open(newer.copyOf(newer.size - 1)) }.message!!.contains("the copy from before is back"))
        assertNothingChanged()
        assertFalse(beforeFile.exists())
    }

    @Test
    fun `a file that lacks what is here asks first, and again if the phone was locked meanwhile`() {
        val less = vault(6, listOf(bank))
        repeat(2) { assertThrows<InterruptedException> { open(less) { throw InterruptedException() } } }

        assertEquals(listOf("bank.com", "mail.com"), open(less) { lost -> asked = lost.map { it.name }; false })
        assertEquals(listOf("mail.com"), asked)
        assertNothingChanged()
        assertFalse(beforeFile.exists())

        assertEquals(listOf("bank.com"), open(less) { true })
        assertTaken(less)
    }

    @Test
    fun `after new words nobody can see what was in the copy from before, so nothing is asked`() {
        vaultFile.writeBytes(vault(5, here, key = ByteArray(32)))
        val less = vault(6, listOf(bank))
        assertEquals(listOf("bank.com"), open(less))
        assertTaken(less)
    }
}
