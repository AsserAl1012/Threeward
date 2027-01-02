package io.github.asseral1012.threeward.sync

import java.io.File
import java.security.GeneralSecurityException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/** What every app must say, byte for byte: the one file that C# and Swift read too. */
val shared: JsonObject = Json.parseToJsonElement(File("../../tests/sync-vectors.json").readText()).jsonObject

fun JsonObject.text(name: String) = getValue(name).jsonPrimitive.content

fun JsonObject.hex(name: String) = text(name).chunked(2).map { it.toInt(16).toByte() }.toByteArray()

/** The sync's handshake against values that others made: tests/sync-vectors.json says where they are from. */
class NoiseTests {
    private val public = shared.getValue("noise").jsonObject

    private fun side(privateKey: String) = Noise(public.hex("psk"), public.hex("prologue"), public.hex(privateKey))

    @Test
    fun `says and hears what the public values say`() {
        val starter = side("starterPrivateKey")
        val other = side("otherPrivateKey")
        val messages = public.getValue("messages").jsonArray.map { it.jsonObject }
        assertEquals(6, messages.size)
        messages.forEachIndexed { number, message ->
            val (from, to) = if (number % 2 == 0) starter to other else other to starter
            val payload = message.hex("payload")
            val sent = if (number < 2) from.say(payload) else from.seal(payload)
            assertArrayEquals(message.hex("sent"), sent)
            assertArrayEquals(payload, if (number < 2) to.hear(sent) else to.open(sent))
        }
    }

    @Test
    fun `another key does not open the handshake`() {
        val starter = Noise(ByteArray(32), ByteArray(0))
        val other = Noise(ByteArray(32).also { it[31] = 1 }, ByteArray(0))
        assertThrows<GeneralSecurityException> { other.hear(starter.say(ByteArray(0))) }
    }

    @Test
    fun `nothing too short gets through`() {
        for (size in listOf(0, 31, 32, 47))
            assertThrows<GeneralSecurityException> { Noise(ByteArray(32), ByteArray(0)).hear(ByteArray(size)) }
    }
}
