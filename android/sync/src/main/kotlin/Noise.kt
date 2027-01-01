package io.github.asseral1012.threeward.sync

import java.nio.ByteBuffer
import java.security.GeneralSecurityException
import java.security.MessageDigest
import java.security.SecureRandom
import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import org.bouncycastle.crypto.digests.SHA256Digest
import org.bouncycastle.crypto.generators.HKDFBytesGenerator
import org.bouncycastle.crypto.params.HKDFParameters
import org.bouncycastle.math.ec.rfc7748.X25519

/**
 * How two devices that hold the same secret key prove that to each other, and seal what they say after it:
 * the Noise handshake NNpsk0. It is a published one (noiseprotocol.org, revision 34), followed step by step
 * and tested against public values: tests/sync-vectors.json. The short names are the ones in its description.
 *
 * [privateKey] is for the tests only. Otherwise there is a new one for every connection.
 */
class Noise(psk: ByteArray, prologue: ByteArray, privateKey: ByteArray? = null) {
    private val private = privateKey?.copyOf() ?: ByteArray(KEY_SIZE).also(SecureRandom()::nextBytes)
    private val public = ByteArray(KEY_SIZE).also { X25519.scalarMultBase(private, 0, it, 0) }
    private var h = "Noise_NNpsk0_25519_AESGCM_SHA256".toByteArray() // 32 bytes long, so it is not hashed
    private var ck = h
    private var theirPublic: ByteArray? = null
    private var said = false
    private var handshake: Sealer
    private lateinit var mine: Sealer
    private lateinit var theirs: Sealer

    init {
        mixHash(prologue)
        val (next, hash, key) = keys(psk, 3) // psk: MixKeyAndHash
        ck = next
        mixHash(hash)
        handshake = Sealer(key)
    }

    /** This side's message of the handshake, with something to say in it. The one who starts says it first. */
    fun say(payload: ByteArray): ByteArray {
        mixPublic(public)
        said = true
        if (theirPublic != null) mixKey(agree())
        val box = handshake.seal(payload, h)
        mixHash(box)
        if (theirPublic != null) split(started = false)
        return public + box
    }

    /** The other side's message of the handshake. GeneralSecurityException when it does not hold the same key. */
    fun hear(message: ByteArray): ByteArray {
        if (message.size < KEY_SIZE + TAG) throw AEADBadTagException("This is no handshake.")
        theirPublic = message.copyOf(KEY_SIZE).also(::mixPublic)
        if (said) mixKey(agree())
        val box = message.copyOfRange(KEY_SIZE, message.size)
        val payload = handshake.open(box, h)
        mixHash(box)
        if (said) split(started = true)
        return payload
    }

    /** After the handshake. Every message has the next number in it, so none can be left out, repeated or moved. */
    fun seal(message: ByteArray): ByteArray = mine.seal(message, ByteArray(0))

    fun open(box: ByteArray): ByteArray = theirs.open(box, ByteArray(0))

    private fun mixHash(data: ByteArray) {
        h = MessageDigest.getInstance("SHA-256").digest(h + data)
    }

    private fun mixPublic(key: ByteArray) { // e, in a handshake with a psk
        mixHash(key)
        mixKey(key)
    }

    private fun mixKey(input: ByteArray) {
        val (next, key) = keys(input, 2)
        ck = next
        handshake = Sealer(key)
    }

    private fun agree(): ByteArray { // ee
        val shared = ByteArray(KEY_SIZE)
        val usable = X25519.calculateAgreement(private, 0, theirPublic, 0, shared, 0)
        private.fill(0) // so nobody can open a recording of this later
        return if (usable) shared else throw GeneralSecurityException("That is no usable public key.")
    }

    private fun split(started: Boolean) {
        val (starter, other) = keys(ByteArray(0), 2).map(::Sealer)
        mine = if (started) starter else other
        theirs = if (started) other else starter
    }

    private fun keys(input: ByteArray, count: Int): List<ByteArray> {
        val all = hkdf(input, ck, ByteArray(0), count * KEY_SIZE)
        return List(count) { all.copyOfRange(it * KEY_SIZE, (it + 1) * KEY_SIZE) }
    }

    /** One key, and the number of its next message. */
    private class Sealer(private val key: ByteArray) {
        private var n = 0L

        fun seal(plain: ByteArray, ad: ByteArray) = run(Cipher.ENCRYPT_MODE, plain, ad)

        fun open(box: ByteArray, ad: ByteArray) = run(Cipher.DECRYPT_MODE, box, ad)

        private fun run(mode: Int, input: ByteArray, ad: ByteArray): ByteArray {
            val gcm = Cipher.getInstance("AES/GCM/NoPadding")
            gcm.init(mode, SecretKeySpec(key, "AES"), GCMParameterSpec(TAG * 8, ByteBuffer.allocate(12).putLong(4, n++).array()))
            gcm.updateAAD(ad)
            return gcm.doFinal(input)
        }
    }

    companion object {
        /** The length of a public key, and what a message grows by when it is sealed. */
        const val KEY_SIZE = 32
        const val TAG = 16

        fun hkdf(key: ByteArray, salt: ByteArray?, info: ByteArray, size: Int) = ByteArray(size).also {
            HKDFBytesGenerator(SHA256Digest()).apply { init(HKDFParameters(key, salt, info)) }.generateBytes(it, 0, size)
        }
    }
}
