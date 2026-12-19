package io.github.asseral1012.threeward.format

import kotlinx.serialization.Serializable
import org.bouncycastle.crypto.generators.Argon2BytesGenerator
import org.bouncycastle.crypto.params.Argon2Parameters

/**
 * Argon2id settings, read from the vault header rather than fixed in the code.
 * Memory is in KiB, as in the header and on Windows (Konscious). Bouncy Castle takes KiB too.
 * Only libsodium, on the iPhone, wants bytes.
 */
@Serializable
data class KdfSettings(
    val algo: String,
    val iterations: Int,
    val memoryKiB: Int,
    val parallelism: Int,
    val outputBytes: Int,
) {
    companion object {
        const val SALT_SIZE = 16

        /** 64 MiB, 3 passes, one lane. Parallelism must stay 1 for libsodium on the iPhone. */
        val Default = KdfSettings("argon2id", 3, 65536, 1, 32)
    }
}

object Kdf {
    fun derive(secret: ByteArray, salt: ByteArray, s: KdfSettings): ByteArray {
        require(s.algo == "argon2id") { "Unknown key derivation algorithm: ${s.algo}" }
        require(salt.size == KdfSettings.SALT_SIZE) { "Salt must be ${KdfSettings.SALT_SIZE} bytes." }
        require(s.parallelism == 1) { "Parallelism must be 1 so iOS can reproduce the key." }

        val settings = Argon2Parameters.Builder(Argon2Parameters.ARGON2_id)
            .withVersion(Argon2Parameters.ARGON2_VERSION_13)
            .withIterations(s.iterations)
            .withMemoryAsKB(s.memoryKiB)
            .withParallelism(s.parallelism)
            .withSalt(salt)
            .build()

        val key = ByteArray(s.outputBytes)
        Argon2BytesGenerator().apply { init(settings) }.generateBytes(secret, key)
        return key
    }
}
