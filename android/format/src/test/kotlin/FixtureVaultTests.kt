package io.github.asseral1012.threeward.format

import javax.crypto.AEADBadTagException
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.long
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/**
 * Opens tests/fixture-vault.pv - a real vault written by the Windows app, the same file the C# and
 * Swift tests open. Its data is made up and its phrase is public on purpose.
 */
class FixtureVaultTests {
    private val vault = Shared.fixtureVault
    private val info = Shared.fixture
    private val phrase = info.text("phrase")

    companion object {
        // Argon2id takes a moment, so the right words are run once for the whole class.
        private val masterKey by lazy { VaultFile.unlockWithPhrase(Shared.fixtureVault, Shared.fixture.text("phrase")) }
    }

    @Test
    fun `The header says what the fixture file says it should`() {
        val header = VaultFile.readHeader(vault)

        assertEquals(VaultFile.FORMAT, header.formatVersion)
        assertEquals(info.text("vaultId"), header.vaultId)
        assertEquals(info.getValue("epoch").jsonPrimitive.int, header.epoch)
        assertEquals(info.getValue("revision").jsonPrimitive.long, header.revision)
        assertEquals(KdfSettings.Default, header.kdf)
        assertEquals(KeyWrap.RECOVERY_SLOT, header.slot(KeyWrap.RECOVERY_SLOT).name)
    }

    @Test
    fun `Every credential comes back exactly`() {
        val entries = VaultFile.readEntries(vault, masterKey)
        val expected = info.getValue("entries").jsonArray.map { it.jsonObject }

        assertEquals(expected.size, entries.size)
        for ((entry, want) in entries.zip(expected)) {
            fun orNull(name: String) = want.getValue(name).takeIf { it != JsonNull }?.jsonPrimitive?.content

            assertEquals(want.text("id"), entry.id)
            assertEquals(want.text("name"), entry.name)
            assertEquals(orNull("username"), entry.username)
            assertEquals(orNull("email"), entry.email)
            assertEquals(orNull("password"), entry.password)
            assertEquals(orNull("notes"), entry.notes)
            assertEquals(want.getValue("updatedAt").jsonPrimitive.long, entry.updatedAt)
            assertEquals(want.getValue("deleted").jsonPrimitive.boolean, entry.deleted)
        }

        assertEquals("second line\nwith a newline", entries.single { it.name == "bank.example" }.notes)
        assertEquals(1, entries.count { it.deleted })
    }

    @Test
    fun `Messy typing and pasted invisible characters still open it`() {
        // Capitals, extra spaces, a tab, a no-break space, and the invisible characters a phrase
        // picks up when it is copied out of a web page or a document.
        val messy = "\uFEFF  " + phrase.uppercase().replace(" ", " \u200B\u00A0\t") + "\u00AD\n"

        assertEquals(phrase, Mnemonic.normalise(messy))
        assertEquals(masterKey.toHex(), VaultFile.unlockWithPhrase(vault, messy).toHex())
    }

    @Test
    fun `A wrong phrase is refused`() {
        // A real 12-word phrase, just not this vault's.
        val other = "zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo zoo wrong"
        Mnemonic.parse(other)
        assertThrows<AEADBadTagException> { VaultFile.unlockWithPhrase(vault, other) }

        // A typo is named before any key is made.
        val typo = phrase.replace("buffalo", "bufalo")
        assertEquals("Word 4 (\"bufalo\") is not one of the 2048 words.",
            assertThrows<PhraseException> { VaultFile.unlockWithPhrase(vault, typo) }.message)
    }

    @Test
    fun `A damaged file is refused`() {
        fun refused(file: ByteArray, says: String) =
            assertTrue(assertThrows<VaultFileException> { VaultFile.readHeader(file) }.message!!.contains(says))

        refused("hello, not a vault".toByteArray(), "not a Threeward file")
        refused(vault.copyOf(8), "not a Threeward file")
        refused(vault.copyOf().also { it[4] = 2 }, "newer version of the app (format 2)")
        refused(vault.copyOf(200), "header length does not fit")
        refused(vault.copyOf().also { it[10] = 'x'.code.toByte() }, "header could not be read")

        // A recovery slot that cannot even be read is a damaged file, never "wrong words".
        val badSalt = edit(vault, "\"salt\":\"4", "\"salt\":\"!")
        assertEquals(KeyWrap.DAMAGED_VAULT,
            assertThrows<VaultFileException> { VaultFile.unlockWithPhrase(badSalt, phrase) }.message)

        // One changed byte in the body, or in the header it is sealed with, and it will not open.
        assertThrows<AEADBadTagException> { VaultFile.readEntries(vault.copyOf().also { it[it.size - 20]++ }, masterKey) }
        assertThrows<AEADBadTagException> { VaultFile.readEntries(edit(vault, "\"epoch\":1", "\"epoch\":9"), masterKey) }
        assertThrows<AEADBadTagException> { VaultFile.readEntries(edit(vault, "\"memoryKiB\":65536", "\"memoryKiB\":8    "), masterKey) }
    }

    @Test
    fun `An old copy put back is spotted`() {
        val header = VaultFile.readHeader(vault) // epoch 1, revision 2

        assertTrue(VaultFile.isRollback(header, highestEpochSeen = 1, highestRevisionSeen = 3))
        assertFalse(VaultFile.isRollback(header, highestEpochSeen = 1, highestRevisionSeen = 2))
        assertFalse(VaultFile.isRollback(header, highestEpochSeen = 1, highestRevisionSeen = 1))
        assertTrue(VaultFile.isRollback(header, highestEpochSeen = 2, highestRevisionSeen = 0))
    }

    /** The file with one piece of its header text swapped for another of the same length. */
    private fun edit(file: ByteArray, from: String, to: String): ByteArray {
        require(from.length == to.length)
        val text = String(file, Charsets.ISO_8859_1)
        val at = text.indexOf(from).also { require(it >= 0) }
        return (text.substring(0, at) + to + text.substring(at + from.length)).toByteArray(Charsets.ISO_8859_1)
    }
}
