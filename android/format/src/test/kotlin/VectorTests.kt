package io.github.asseral1012.threeward.format

import javax.crypto.AEADBadTagException
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.long
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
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
