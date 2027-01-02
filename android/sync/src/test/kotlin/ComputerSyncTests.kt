package io.github.asseral1012.threeward.sync

import java.io.IOException
import java.nio.ByteBuffer
import java.util.concurrent.CompletableFuture
import java.util.concurrent.ExecutionException
import kotlin.concurrent.thread
import kotlin.random.Random
import kotlinx.serialization.json.jsonObject
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/** The phone's side of the sync, with pretend computers in memory: good ones, wrong ones and broken ones. */
class ComputerSyncTests {
    private val key = Random.nextBytes(32)
    private val vault = Random.nextBytes(10_000)
    private val heard = mutableListOf<Int>()
    private var taken: ByteArray? = null

    /** Syncs with the computers behind these links, one after the other. Then no other comes. */
    private fun phone(
        vararg links: Link, key: ByteArray = this.key, name: String = "Pixel 8", privateKey: ByteArray? = null, answer: Answer = Answer.SAVED,
    ): Answer {
        val waiting = ArrayDeque(links.toList())
        val accept = { waiting.removeFirstOrNull() ?: throw IOException("No other computer comes.") }
        // Long enough for a busy computer too.
        return ComputerSync(accept, key, name, toProve = 3_000_000_000, toAnswer = 5_000_000_000, privateKey)
            .run({ heard += it }, { taken = it; answer })
    }

    /** What the computer apps do, without any of their care. Gives the phone's name and its answer. */
    private fun computer(
        link: Link, key: ByteArray = this.key, vault: ByteArray = this.vault, size: Int = vault.size, privateKey: ByteArray? = null,
    ): CompletableFuture<Pair<String, Byte>> = CompletableFuture.supplyAsync {
        val until = System.nanoTime() + 30_000_000_000
        val noise = Noise(Noise.hkdf(key, null, "pv1:sync".toByteArray(), 32), "pv1:sync".toByteArray() + 1, privateKey)
        link.send(byteArrayOf(1) + noise.say(ByteArray(0)))
        val version = link.read(1, until)[0]
        if (version != 1.toByte()) throw IOException("The phone says $version.")
        val name = noise.hear(link.read(112, until)).decodeToString().trimEnd('\u0000')
        link.send(noise.seal(ByteArray(0)))
        link.send(noise.seal(ByteBuffer.allocate(4).putInt(size).array()))
        for (at in vault.indices step 4096) link.send(noise.seal(vault.copyOfRange(at, minOf(at + 4096, vault.size))))
        name to noise.open(link.read(17, until))[0]
    }

    private fun nothingCame(vararg links: Link) {
        assertThrows<IOException> { phone(*links) }
        assertNull(taken)
    }

    @Test
    fun `one whole sync goes over byte for byte as the shared file says`() {
        val file = shared.getValue("sync").jsonObject
        val vault = ByteArray(file.text("vaultSize").toInt()) { (it % 251).toByte() }
        val (computer, phone) = Wire.pair()
        val said = computer(computer, file.hex("masterKey"), vault, privateKey = file.hex("computerPrivateKey"))
        assertEquals(Answer.SAVED, phone(phone, key = file.hex("masterKey"), name = file.text("name"), privateKey = file.hex("phonePrivateKey")))

        assertArrayEquals(vault, taken)
        assertEquals(file.text("name") to 1.toByte(), said.get())
        assertArrayEquals(file.hex("computerSends"), computer.sent)
        assertArrayEquals(file.hex("phoneSends"), phone.sent)
        assertEquals(listOf(0, 81, 100), heard)
    }

    @Test
    fun `a vault of any size arrives whole`() {
        for (size in listOf(0, 1, 4096, 4097)) {
            val (computer, phone) = Wire.pair(512)
            computer(computer, vault = vault.copyOf(size))
            phone(phone)
            assertArrayEquals(vault.copyOf(size), taken)
        }
    }

    @Test
    fun `the computer hears what became of it`() {
        for (answer in Answer.entries) {
            val (computer, phone) = Wire.pair()
            val said = computer(computer)
            assertEquals(answer, phone(phone, answer = answer))
            assertEquals(answer.code, said.get().second)
        }
        assertEquals(listOf<Byte>(1, 2, 3), Answer.entries.map { it.code })
    }

    @Test
    fun `a long name is cut at a whole character`() {
        for ((name, expected) in mapOf("é".repeat(40) to "é".repeat(32), "a" + "é".repeat(40) to "a" + "é".repeat(31), "😀".repeat(20) to "😀".repeat(16), "" to "")) {
            val (computer, phone) = Wire.pair()
            val said = computer(computer)
            phone(phone, name = name)
            assertEquals(expected, said.get().first)
        }
    }

    @Test
    fun `goes past every wrong computer to the right one`() {
        val links = List(6) { Wire.pair() }
        val stranger = computer(links[0].first, key = Random.nextBytes(32)) // another vault
        links[1].first.send(byteArrayOf(9) + ByteArray(48)) // another version
        links[2].first.send(byteArrayOf(1) + Random.nextBytes(48)) // rubbish
        links[3].first.close() // gone at once
        // links[4] never says anything
        val mine = computer(links[5].first)

        assertEquals(Answer.SAVED, phone(*links.map { it.second }.toTypedArray()))
        assertArrayEquals(vault, taken)
        assertEquals("Pixel 8" to 1.toByte(), mine.get())
        assertTrue(assertThrows<ExecutionException> { stranger.get() }.message!!.contains("The phone says 0."))
        assertEquals(listOf("0", "1", "0", "", ""), links.take(5).map { it.second.sent.joinToString() }) // and they got no more than that
    }

    @Test
    fun `an old recording proves nothing`() {
        val (computer, phone) = Wire.pair()
        computer(computer)
        phone(phone)

        taken = null
        heard.clear()
        val (recording, again) = Wire.pair()
        recording.send(computer.sent)
        nothingCame(again)
        assertTrue(heard.isEmpty())
    }

    @Test
    fun `a changed byte in the proof ends it`() {
        for (at in listOf(0, 1, 48, 49, 64)) { // the version, the computer's public key, the first message, the third one
            val (computer, phone) = Wire.pair()
            computer.changes = at
            computer(computer)
            nothingCame(phone)
            assertTrue(heard.isEmpty())
        }
    }

    @Test
    fun `a changed byte in the vault ends it`() {
        for (at in listOf(65, 85, 85 + 4112, 85 + 10_047)) { // its length, its first byte, its second message, its last byte
            val (computer, phone) = Wire.pair()
            computer.changes = at
            computer(computer)
            nothingCame(phone)
            assertEquals(0, heard.first())
            heard.clear()
        }
    }

    @Test
    fun `half a vault is none`() {
        for (after in listOf(65, 85, 85 + 4112)) {
            val (computer, phone) = Wire.pair()
            computer.dropsAfter = after
            computer(computer)
            nothingCame(phone)
        }
    }

    @Test
    fun `no vault is bigger than 16 MiB`() {
        for (size in listOf((16 shl 20) + 1, Int.MAX_VALUE, -1)) {
            val (computer, phone) = Wire.pair()
            computer(computer, size = size)
            nothingCame(phone)
        }
    }

    @Test
    fun `cancel ends it at once`() {
        val (_, phone) = Wire.pair()
        val ended = CompletableFuture<Throwable>()
        val waiting = thread { runCatching { ComputerSync({ phone }, key, "Pixel 8").run({}, { Answer.SAVED }) }.onFailure(ended::complete) }
        Thread.sleep(50)
        waiting.interrupt()
        assertTrue(ended.get(10, java.util.concurrent.TimeUnit.SECONDS) is InterruptedException)
    }
}
