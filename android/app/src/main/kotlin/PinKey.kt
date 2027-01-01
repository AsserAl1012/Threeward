package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.Aead
import io.github.asseral1012.threeward.format.Kdf
import io.github.asseral1012.threeward.format.KdfSettings
import java.io.File
import java.nio.file.Files
import java.security.SecureRandom
import java.util.Base64
import javax.crypto.AEADBadTagException

// Kept free of Android, like Rules.kt, so the tests run on any PC (PinKeyTests).

/** What a PIN needs from the phone's security chip. PinChipKey (Chip.kt) is the real one. */
interface PinChip {
    /** A new key in the chip, replacing any old one. */
    fun newKey()

    /** Always the same answer to the same question, and nobody can work it out without this chip. Null if it has no key. */
    fun answer(question: ByteArray): ByteArray?

    fun forget()
}

/**
 * A PIN as a way in: DESIGN.md, "The phone's own PIN slot". The master key, locked in [file] by the PIN and
 * the phone's security chip together, so every guess has to be made on this phone. Chips do not count wrong
 * guesses for an app, so this does.
 */
class PinKey(private val file: File, private val chip: PinChip, private val kdf: KdfSettings = KdfSettings.Default) {
    private class Slot(val tries: Int, val salt: ByteArray, val blob: ByteArray)

    init {
        if (isSetUp && read() == null) forget()
    }

    val isSetUp get() = file.exists()

    fun save(pin: String, masterKey: ByteArray, vaultId: String) {
        forget()
        chip.newKey()
        val salt = ByteArray(KdfSettings.SALT_SIZE).also { SecureRandom().nextBytes(it) }
        write(Slot(0, salt, Aead.seal(key(pin, salt), masterKey, aad(vaultId))))
    }

    /** The master key. The tenth wrong PIN in a row deletes the PIN. */
    fun load(pin: String, vaultId: String): ByteArray {
        val slot = read() ?: throw PhoneException(GONE)
        // Written down before the try, so closing the app in the middle of it wins nothing back.
        write(Slot(slot.tries + 1, slot.salt, slot.blob))

        val masterKey = try {
            Aead.open(key(pin, slot.salt), slot.blob, aad(vaultId))
        } catch (e: AEADBadTagException) {
            val left = MAX_TRIES - slot.tries - 1
            if (left > 0) throw PhoneException("Wrong PIN. After $left more wrong ${if (left == 1) "try" else "tries"} the PIN is deleted.")
            forget()
            throw PhoneException("That was the tenth wrong PIN in a row, so the PIN is deleted. Use your 12 words, then choose a new one.")
        } catch (e: PhoneException) {
            throw e
        } catch (e: Exception) {
            write(slot) // no answer from the chip, so no PIN was judged: this was not a try
            throw PhoneException("This phone's security chip gave no answer, so that did not count as a try. If it keeps doing this, use your 12 words. ($e)")
        }
        write(Slot(0, slot.salt, slot.blob))
        return masterKey
    }

    fun forget() {
        Files.deleteIfExists(file.toPath())
        chip.forget()
    }

    private fun key(pin: String, salt: ByteArray) = chip.answer(Kdf.derive(pin.toByteArray(), salt, kdf)) ?: run {
        forget()
        throw PhoneException(GONE)
    }

    private fun aad(vaultId: String) = "pv1:slot:phone-pin:$vaultId".toByteArray()

    /** One line: "tries salt blob", the last two in base64. */
    private fun write(slot: Slot) =
        Base64.getEncoder().run { writeAtomically(file, "${slot.tries} ${encodeToString(slot.salt)} ${encodeToString(slot.blob)}".toByteArray()) }

    /** Null if this PIN is over: a damaged file, or the app was closed in the middle of the tenth try. */
    private fun read(): Slot? = runCatching {
        val (tries, salt, blob) = file.readText().split(' ')
        Base64.getDecoder().run { Slot(tries.toInt(), decode(salt), decode(blob)) }
    }.getOrNull()?.takeIf { it.tries < MAX_TRIES }

    companion object {
        const val MAX_TRIES = 10
        private const val GONE = "The PIN no longer works on this phone. Use your 12 words, then choose a new one."
    }
}
