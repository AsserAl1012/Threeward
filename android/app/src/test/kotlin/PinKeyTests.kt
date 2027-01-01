package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.KdfSettings
import java.io.File
import java.security.ProviderException
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec
import kotlin.random.Random
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertThrows
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir

/** The PIN (PinKey.kt), with a stand-in for the phone's security chip. No phone needed. */
class PinKeyTests {
    @TempDir
    lateinit var folder: File
    private val file get() = File(folder, "pin.txt")

    /** Answers like the real chip, with a key the test can look at. */
    private class FakeChip : PinChip {
        var key: ByteArray? = null
        var onAnswer = {}

        override fun newKey() {
            key = Random.nextBytes(32)
        }

        override fun answer(question: ByteArray): ByteArray? {
            onAnswer()
            return key?.let { Mac.getInstance("HmacSHA256").run { init(SecretKeySpec(it, "HmacSHA256")); doFinal(question) } }
        }

        override fun forget() {
            key = null
        }
    }

    private val chip = FakeChip()
    private val masterKey = Random.nextBytes(32)

    /** As if the app was started again. Argon2 at its lightest: this is about the tries, not what one costs. */
    private fun start(chip: PinChip = this.chip) = PinKey(file, chip, KdfSettings("argon2id", 1, 8, 1, 32))

    private fun PinKey.refuses(pin: String, vaultId: String = "vault-a") =
        assertThrows(PhoneException::class.java) { load(pin, vaultId) }.message!!

    private fun setUp() = start().save("482913", masterKey, "vault-a")

    @Test
    fun `the right PIN gives the master key back`() {
        assertFalse(start().isSetUp)
        setUp()
        assertTrue(start().isSetUp)
        assertArrayEquals(masterKey, start().load("482913", "vault-a"))
    }

    @Test
    fun `the tenth wrong PIN in a row deletes the PIN and the chip's key, and starting the app again helps nobody`() {
        setUp()
        for (left in 9 downTo 1) assertTrue("After $left more" in start().refuses("482914"))
        assertTrue(start().isSetUp)

        assertTrue("tenth" in start().refuses("482914"))
        assertFalse(start().isSetUp)
        assertNull(chip.key)
    }

    @Test
    fun `the right PIN starts the count again`() {
        setUp()
        repeat(9) { start().refuses("000000") }
        assertArrayEquals(masterKey, start().load("482913", "vault-a"))
        assertTrue("After 9 more" in start().refuses("000000"))
    }

    @Test
    fun `a try is written down before the chip is asked, so closing the app in the middle wins nothing back`() {
        setUp()
        var written = ""
        chip.onAnswer = { written = file.readText().substringBefore(' ') }
        start().refuses("000000")
        assertEquals("1", written)
        start().refuses("000000")
        assertEquals("2", written)
    }

    @Test
    fun `closed in the middle of the tenth try, or a damaged file - the PIN is over`() {
        for (left in listOf("10 AAAA AAAA", "", "nonsense", "1 not/base64! AAAA")) {
            setUp()
            file.writeText(left)
            assertFalse(start().isSetUp, left)
            assertNull(chip.key, left)
        }
    }

    @Test
    fun `the file is worth nothing with another phone's chip, or for another vault`() {
        setUp()
        val otherPhone = FakeChip().apply { newKey() }
        assertTrue("Wrong PIN" in start(otherPhone).refuses("482913"))
        assertTrue("Wrong PIN" in start().refuses("482913", "vault-b"))
    }

    @Test
    fun `a chip that lost its key ends the PIN instead of calling it wrong`() {
        setUp()
        chip.key = null
        assertTrue("no longer works" in start().refuses("482913"))
        assertFalse(start().isSetUp)
    }

    @Test
    fun `a chip that gives no answer judged no PIN, so it costs no try`() {
        setUp()
        chip.onAnswer = { throw ProviderException("busy") }
        repeat(12) { assertTrue("did not count" in start().refuses("482913")) }
        chip.onAnswer = {}
        assertTrue("After 9 more" in start().refuses("000000"))
        assertArrayEquals(masterKey, start().load("482913", "vault-a"))
    }

    @Test
    fun `which PINs are taken is the same on both phones`() {
        val pins = Json.parseToJsonElement(File("../../tests/vectors.json").readText()).jsonObject.getValue("phonePins").jsonObject
        for (case in pins.getValue("cases").jsonArray.map { it.jsonObject }) {
            val typed = case.getValue("typed").jsonPrimitive.content
            assertEquals(case.getValue("digits").jsonPrimitive.content, digits(typed))
            assertEquals(case.getValue("ok").jsonPrimitive.boolean, pinProblem(digits(typed)) == null, typed)
        }
    }
}
