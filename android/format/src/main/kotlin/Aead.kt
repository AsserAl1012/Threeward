package io.github.asseral1012.threeward.format

import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

/**
 * AES-256-GCM. Every sealed blob is nonce(12) || ciphertext || tag(16), and Java's GCM wants the
 * tag right after the ciphertext - so after the nonce the blob goes in as it is.
 */
object Aead {
    const val KEY_SIZE = 32
    const val NONCE_SIZE = 12
    const val TAG_SIZE = 16

    /** Encrypt, with a fresh random nonce every time. */
    fun seal(key: ByteArray, plaintext: ByteArray, aad: ByteArray): ByteArray {
        val gcm = Cipher.getInstance("AES/GCM/NoPadding")
        gcm.init(Cipher.ENCRYPT_MODE, SecretKeySpec(key, "AES"))
        gcm.updateAAD(aad)
        return gcm.iv + gcm.doFinal(plaintext)
    }

    /** Decrypt. A wrong key, or a changed blob or aad, throws AEADBadTagException (C#: CryptographicException). */
    fun open(key: ByteArray, blob: ByteArray, aad: ByteArray): ByteArray {
        require(key.size == KEY_SIZE) { "Key must be $KEY_SIZE bytes, got ${key.size}." }
        if (blob.size < NONCE_SIZE + TAG_SIZE) throw AEADBadTagException("Sealed blob is too short to be valid.")

        val gcm = Cipher.getInstance("AES/GCM/NoPadding")
        gcm.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), GCMParameterSpec(TAG_SIZE * 8, blob, 0, NONCE_SIZE))
        gcm.updateAAD(aad)
        return gcm.doFinal(blob, NONCE_SIZE, blob.size - NONCE_SIZE)
    }
}
