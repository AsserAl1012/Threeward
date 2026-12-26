package io.github.asseral1012.threeward.format

import java.util.Base64
import javax.crypto.AEADBadTagException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.decodeFromJsonElement
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.long
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/**
 * Every check of tests/vectors.json the C# VectorTests make, against the same file. These are what
 * catch the apps drifting apart, which you would otherwise only find out during a real recovery.
 */
class VectorTests {
    private val v = Shared.vectors

    @Test
    fun `Kdf settings still match the frozen ones`() {
        val k = v.getValue("kdf").jsonObject
        val d = KdfSettings.Default

        assertEquals(k.text("algo"), d.algo)
        assertEquals(k.getValue("iterations").jsonPrimitive.int, d.iterations)
        assertEquals(k.getValue("memoryKiB").jsonPrimitive.int, d.memoryKiB)
        assertEquals(k.getValue("parallelism").jsonPrimitive.int, d.parallelism)
        assertEquals(k.getValue("outputBytes").jsonPrimitive.int, d.outputBytes)
        // The number the iPhone hands libsodium, which wants bytes, not KiB.
        assertEquals(k.getValue("memoryBytesForLibsodium").jsonPrimitive.long, d.memoryKiB * 1024L)
    }

    @Test
    fun `Official BIP-39 vectors still pass`() {
        val cases = v.getValue("mnemonic").jsonArray
        assertTrue(cases.isNotEmpty())

        for (case in cases.map { it.jsonObject }) {
            assertArrayEquals(hex(case.text("entropyHex")), Mnemonic.parse(case.text("phrase")))
        }
    }

    @Test
    fun `Phrase is cleaned up the same way on every platform`() {
        val cases = v.getValue("normalise").jsonArray
        assertTrue(cases.isNotEmpty())
        for (case in cases.map { it.jsonObject })
            assertEquals(case.text("output"), Mnemonic.normalise(case.text("input")))
    }

    @Test
    fun `Phrases open or are refused with the same words everywhere`() {
        val cases = v.getValue("phrases").jsonArray
        assertTrue(cases.isNotEmpty())

        for (case in cases.map { it.jsonObject }) {
            val phrase = case.text("phrase")
            if ("entropyHex" in case) assertArrayEquals(hex(case.text("entropyHex")), Mnemonic.parse(phrase))
            else assertEquals(case.text("error"), assertThrows<PhraseException> { Mnemonic.parse(phrase) }.message)
        }
    }

    @Test
    fun `Argon2 settings outside the limits are a damaged file`() {
        val limits = v.getValue("kdfLimits").jsonObject
        assertEquals(KdfSettings.MAX_ITERATIONS, limits.getValue("maxIterations").jsonPrimitive.int)
        assertEquals(KdfSettings.MAX_MEMORY_KIB, limits.getValue("maxMemoryKiB").jsonPrimitive.int)

        val base64 = Base64.getEncoder()
        val slot = KeySlot(
            KeyWrap.RECOVERY_SLOT,
            base64.encodeToString(ByteArray(KdfSettings.SALT_SIZE)),
            base64.encodeToString(ByteArray(Aead.NONCE_SIZE + Aead.KEY_SIZE + Aead.TAG_SIZE)),
        )

        for (case in limits.getValue("cases").jsonArray.map { it.jsonObject }) {
            val kdf = Json.decodeFromJsonElement<KdfSettings>(case.getValue("kdf"))
            val canTry = case.getValue("canTry").jsonPrimitive.boolean

            assertEquals(canTry, KeyWrap.canTry(slot, KeyWrap.RECOVERY_SLOT, kdf), kdf.toString())

            // Refused where the slot is tried, as a damaged file, before Argon2 runs.
            if (!canTry) assertEquals(KeyWrap.DAMAGED_VAULT,
                assertThrows<VaultFileException> { KeyWrap.unwrapWithPhrase(slot, "any words", "vault", kdf) }.message)
        }
    }

    @Test
    fun `Argon2id gives the same key as the frozen vector`() {
        val a = v.getValue("argon2id").jsonObject
        val key = Kdf.derive(hex(a.text("secretHex")), hex(a.text("saltHex")), KdfSettings.Default)

        assertEquals(a.text("expectedKeyHex"), key.toHex())
    }

    @Test
    fun `A blob sealed by the frozen vector still opens`() {
        val a = v.getValue("aead").jsonObject
        val key = hex(a.text("keyHex"))
        val blob = hex(a.text("blobHex"))
        val aad = a.text("aadUtf8").toByteArray()

        assertEquals(a.text("plaintextUtf8"), Aead.open(key, blob, aad).decodeToString())

        // What seal makes opens too, and never twice the same: every blob has its own nonce.
        val sealed = Aead.seal(key, "hello".toByteArray(), aad)
        assertEquals("hello", Aead.open(key, sealed, aad).decodeToString())
        assertFalse(sealed.contentEquals(Aead.seal(key, "hello".toByteArray(), aad)))

        // And nothing else opens it: another key, another aad, one changed byte.
        assertThrows<AEADBadTagException> { Aead.open(key.copyOf().also { it[0]++ }, blob, aad) }
        assertThrows<AEADBadTagException> { Aead.open(key, blob, "pv1:slot:recovery:other".toByteArray()) }
        assertThrows<AEADBadTagException> { Aead.open(key, blob.copyOf().also { it[20]++ }, aad) }
    }

    @Test
    fun `Pin input and key match the frozen vector`() {
        // The phone has no USB secret, so it never makes this input itself. DESIGN.md's layout is
        // checked here, then Argon2id over those exact bytes - one more Argon2 check.
        val p = v.getValue("pinSlot").jsonObject
        val input = hex(p.text("usbSecretHex")) + hex(p.text("deviceSecretHex")) + p.text("pin").toByteArray(Charsets.US_ASCII)

        assertEquals(p.text("pinInputHex"), input.toHex())
        assertEquals(p.text("expectedKeyHex"), Kdf.derive(input, hex(p.text("saltHex")), KdfSettings.Default).toHex())
    }
}
