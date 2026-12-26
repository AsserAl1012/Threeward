package io.github.asseral1012.threeward.format

import java.util.Base64
import kotlinx.serialization.Serializable

/**
 * One locked-away copy of the master key - one per way in. Its name is stored in the header, and
 * each unlock opens exactly the slot it expects. We never loop over slots trying each one.
 */
@Serializable
data class KeySlot(
    val name: String = "",
    /** Base64, 16 bytes. */
    val salt: String = "",
    /** Base64 of nonce(12) || ciphertext || tag(16). */
    val blob: String = "",
)

object KeyWrap {
    const val RECOVERY_SLOT = "recovery"

    const val DAMAGED_VAULT =
        "This vault file is damaged, so it cannot be opened. Another copy of it - the one on your stick, " +
            "the spare copy on your PC, or a backup file - plus your 12 words will get everything back."

    /** Open the recovery slot with the 12 words. Returns the master key. */
    fun unwrapWithPhrase(slot: KeySlot, phrase: String, vaultId: String, kdf: KdfSettings): ByteArray =
        unwrap(slot, RECOVERY_SLOT, Mnemonic.normalise(phrase).toByteArray(), "pv1:slot:recovery:$vaultId".toByteArray(), kdf)

    /**
     * Whether a key could open this slot at all: the right name, a base64 salt of 16 bytes, a base64
     * blob long enough for a nonce and a tag, and Argon2 settings inside DESIGN.md's limits that give
     * an AES key. The same test as KeyWrap.CanTry in C#.
     */
    fun canTry(slot: KeySlot, expected: String, kdf: KdfSettings): Boolean =
        slot.name == expected &&
            kdf.algo == "argon2id" && kdf.parallelism == 1 && kdf.outputBytes == Aead.KEY_SIZE &&
            kdf.iterations in 1..KdfSettings.MAX_ITERATIONS && kdf.memoryKiB in 8..KdfSettings.MAX_MEMORY_KIB &&
            base64(slot.salt)?.size == KdfSettings.SALT_SIZE &&
            (base64(slot.blob)?.size ?: 0) >= Aead.NONCE_SIZE + Aead.TAG_SIZE

    /**
     * A slot that fails canTry is a damaged file, said in plain words before any key is made - never
     * the AEADBadTagException that wrong words give.
     */
    private fun unwrap(slot: KeySlot, expected: String, secret: ByteArray, aad: ByteArray, kdf: KdfSettings): ByteArray {
        if (!canTry(slot, expected, kdf)) throw VaultFileException(DAMAGED_VAULT)

        val key = Kdf.derive(secret, base64(slot.salt)!!, kdf)
        try {
            return Aead.open(key, base64(slot.blob)!!, aad)
        } finally {
            key.fill(0)
        }
    }

    /**
     * Base64 read the way .NET's Convert.FromBase64String reads it, so a slot that opens on Windows
     * opens here: spaces, tabs and line breaks are skipped, and the padding must be there.
     * Null if it is not base64.
     */
    internal fun base64(text: String): ByteArray? {
        val clean = text.filterNot { it == ' ' || it == '\t' || it == '\r' || it == '\n' }
        if (clean.length % 4 != 0) return null
        return try {
            Base64.getDecoder().decode(clean)
        } catch (e: IllegalArgumentException) {
            null
        }
    }
}
