package io.github.asseral1012.threeward.format

import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.charset.CharacterCodingException
import kotlinx.serialization.Serializable
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json

/** What the vault file says about itself. Readable without unlocking anything. */
@Serializable
data class VaultHeader(
    val formatVersion: Int = VaultFile.FORMAT,
    /** Base64, 16 bytes. Set once when the vault is made, never changes. */
    val vaultId: String = "",
    /** Goes up by one on every re-key after a theft. */
    val epoch: Int = 1,
    /** Goes up by one on every save. */
    val revision: Long = 1,
    val kdf: KdfSettings = KdfSettings.Default,
    val slots: List<KeySlot> = emptyList(),
) {
    /** The one slot of this name. None, or two, is a damaged file. */
    fun slot(name: String): KeySlot =
        slots.singleOrNull { it.name == name } ?: throw VaultFileException(KeyWrap.DAMAGED_VAULT)
}

/**
 * Reading vault.pv. The layout is frozen in DESIGN.md:
 * "PVLT" || formatVersion(2) || headerLength(4) || header || nonce(12) || ciphertext || tag(16)
 */
object VaultFile {
    const val FORMAT = 1
    private const val PREFIX_SIZE = 4 + 2 + 4
    private val magic = "PVLT".toByteArray()

    // Unknown fields are skipped, as System.Text.Json and Swift both do.
    private val json = Json { ignoreUnknownKeys = true }

    fun readHeader(file: ByteArray): VaultHeader = unpack(file).header

    /**
     * Open the vault with the 12 words. Returns the master key. The words are checked first, as the
     * desktop apps do, so a typo is named instead of costing an Argon2 run and a plain "wrong".
     * Words that are a real phrase but not this vault's throw AEADBadTagException.
     */
    fun unlockWithPhrase(file: ByteArray, phrase: String): ByteArray {
        Mnemonic.parse(phrase)
        val header = readHeader(file)
        return KeyWrap.unwrapWithPhrase(header.slot(KeyWrap.RECOVERY_SLOT), phrase, header.vaultId, header.kdf)
    }

    /**
     * Decrypt and read the entries, deleted ones included. Until this has passed, nothing in the
     * header is proven: the epoch and revision are plain text anyone holding the stick can edit.
     */
    fun readEntries(file: ByteArray, masterKey: ByteArray): List<Entry> {
        val parts = unpack(file)
        val plaintext = Aead.open(masterKey, parts.body, parts.headerBytes)
        // No cause passed on: kotlinx's message quotes the decrypted JSON - every password in it.
        return try {
            json.decodeFromString<List<Entry>?>(plaintext.decodeToString()) ?: emptyList()
        } catch (e: SerializationException) {
            throw VaultFileException("This vault file is damaged - the credentials inside could not be read.")
        }
    }

    /** True if this vault is older than one this device has already seen - an old copy put back. */
    fun isRollback(header: VaultHeader, highestEpochSeen: Int, highestRevisionSeen: Long): Boolean =
        header.epoch < highestEpochSeen || (header.epoch == highestEpochSeen && header.revision < highestRevisionSeen)

    private class Parts(val header: VaultHeader, val headerBytes: ByteArray, val body: ByteArray)

    private fun unpack(file: ByteArray): Parts {
        if (file.size < PREFIX_SIZE || !file.copyOfRange(0, 4).contentEquals(magic))
            throw VaultFileException("That is not a Threeward file.")

        val prefix = ByteBuffer.wrap(file, 0, PREFIX_SIZE).order(ByteOrder.LITTLE_ENDIAN)
        val version = prefix.getShort(4).toInt() and 0xFFFF
        if (version != FORMAT)
            throw VaultFileException("This vault was written by a newer version of the app (format $version).")

        val headerLength = prefix.getInt(6).toLong() and 0xFFFFFFFFL
        if (PREFIX_SIZE + headerLength > file.size)
            throw VaultFileException("This vault file is damaged - the header length does not fit.")

        // The header is authenticated as the exact bytes on disk. Never re-encode it first:
        // .NET, Swift and Kotlin do not write identical JSON.
        val end = PREFIX_SIZE + headerLength.toInt()
        val headerBytes = file.copyOfRange(PREFIX_SIZE, end)
        return Parts(readHeaderJson(headerBytes), headerBytes, file.copyOfRange(end, file.size))
    }

    private fun readHeaderJson(bytes: ByteArray): VaultHeader {
        val damaged = "This vault file is damaged - the header could not be read."
        return try {
            json.decodeFromString<VaultHeader>(bytes.decodeToString(throwOnInvalidSequence = true))
        } catch (e: SerializationException) {
            throw VaultFileException(damaged, e)
        } catch (e: CharacterCodingException) {
            throw VaultFileException(damaged, e)
        }
    }
}

/**
 * The file itself is wrong: not a vault, from a newer app, or damaged. The message is a sentence
 * for the user. (C# throws InvalidDataException for these.)
 */
class VaultFileException(message: String, cause: Throwable? = null) : Exception(message, cause)
