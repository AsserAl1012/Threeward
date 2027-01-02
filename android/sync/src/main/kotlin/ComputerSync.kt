package io.github.asseral1012.threeward.sync

import java.io.IOException
import java.nio.ByteBuffer
import java.security.GeneralSecurityException

/** What became of the vault that came in. The computer tells the person. */
enum class Answer(val code: Byte) { SAVED(1), OLDER(2), REFUSED(3) }

/**
 * The phone's side of a sync: answers one computer after the other until one proves that it holds the same
 * master key, and takes the vault from that one. What goes over, and why: DESIGN.md, "Sync".
 *
 * The times are in nanoseconds. [privateKey] is for the tests only.
 */
class ComputerSync(
    private val accept: () -> Link,
    masterKey: ByteArray,
    name: String,
    private val toProve: Long = 10_000_000_000,
    private val toAnswer: Long = 120_000_000_000,
    private val privateKey: ByteArray? = null,
) {
    private val psk = Noise.hkdf(masterKey, null, "pv1:sync".toByteArray(), 32)
    private val name = padded(name)

    /**
     * Comes back once a vault has come in and [take] has said what became of it. [take] checks it, asks the
     * person if it has to, and writes it. [coming] hears how much of it is here: 0 % while somebody still has to
     * press Allow on the computer. IOException, with words for the person, when nothing came of it.
     */
    fun run(coming: (percent: Int) -> Unit, take: (vault: ByteArray) -> Answer): Answer {
        while (true) accept().use { link ->
            val noise = meet(link) ?: return@use
            coming(0)
            val answer = take(receive(link, noise, coming))
            try {
                link.send(noise.seal(byteArrayOf(answer.code)))
            } catch (_: IOException) {
                // Then the computer tells the person to look here, and here it says how it went.
            }
            return answer
        }
    }

    /**
     * Both sides prove that they hold the same key. Null when that fails, whatever the reason is: it was not
     * your computer then, and the next one gets its turn.
     */
    private fun meet(link: Link): Noise? {
        val until = System.nanoTime() + toProve
        return try {
            val first = link.read(1 + Noise.KEY_SIZE + Noise.TAG, until)
            val noise = Noise(psk, "pv1:sync".toByteArray() + VERSION, privateKey)
            if (first[0] != VERSION) {
                link.send(byteArrayOf(VERSION))
                null
            } else if (!noise.hears(first.copyOfRange(1, first.size))) {
                link.send(byteArrayOf(0))
                null
            } else {
                link.send(byteArrayOf(VERSION) + noise.say(name))
                noise.open(link.read(Noise.TAG, until))
                noise
            }
        } catch (_: IOException) {
            null
        } catch (_: GeneralSecurityException) {
            null
        }
    }

    private fun Noise.hears(message: ByteArray) = try {
        hear(message)
        true
    } catch (_: GeneralSecurityException) {
        false
    }

    private fun receive(link: Link, noise: Noise, coming: (Int) -> Unit): ByteArray {
        fun next(size: Int) = noise.open(link.read(size + Noise.TAG, System.nanoTime() + toAnswer))
        try {
            val size = ByteBuffer.wrap(next(4)).int
            if (size !in 0..MAX_SIZE) throw IOException("No vault is that big: $size.")
            val vault = ByteArray(size)
            for (at in 0 until size step PIECE_SIZE) {
                next(minOf(PIECE_SIZE, size - at)).copyInto(vault, at)
                coming((100L * (at + PIECE_SIZE) / size).toInt().coerceAtMost(100))
            }
            return vault
        } catch (e: Exception) {
            if (e !is IOException && e !is GeneralSecurityException) throw e
            throw IOException("The computer did not send the vault, so nothing has changed on this phone.", e)
        }
    }

    private companion object {
        const val VERSION: Byte = 1
        const val NAME_SIZE = 64
        const val PIECE_SIZE = 4096
        const val MAX_SIZE = 16 shl 20

        /** Cut at a whole character, with zeros after it. */
        fun padded(name: String): ByteArray {
            var fits = name
            while (fits.toByteArray().size > NAME_SIZE) fits = fits.dropLast(if (fits.last().isLowSurrogate()) 2 else 1)
            return fits.toByteArray().copyOf(NAME_SIZE)
        }
    }
}
