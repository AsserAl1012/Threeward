package io.github.asseral1012.threeward.sync

import java.io.IOException
import kotlin.random.Random
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/** Both ends of a link, in memory. What one sends reaches the other in pieces of this many bytes. */
class Wire private constructor(private val cut: Int) : Link() {
    private lateinit var other: Wire

    override fun send(bytes: ByteArray) {
        for (at in bytes.indices step cut) other.received(bytes.copyOfRange(at, minOf(at + cut, bytes.size)))
    }

    override fun close() {
        gone()
        other.gone()
    }

    companion object {
        /** The computer's end, then the phone's. */
        fun pair(cut: Int = 20): Pair<Wire, Wire> {
            val computer = Wire(cut)
            val phone = Wire(cut)
            computer.other = phone
            phone.other = computer
            return computer to phone
        }
    }
}

class LinkTests {
    @Test
    fun `where the pieces are cut means nothing`() {
        for (cut in listOf(1, 20, 512, 5000)) {
            val (computer, phone) = Wire.pair(cut)
            val sent = Random.nextBytes(3000)
            computer.send(sent.copyOf(1000))
            computer.send(sent.copyOfRange(1000, 3000))
            var got = ByteArray(0)
            for (count in listOf(0, 1, 64, 935, 1, 1999)) got += phone.read(count, 100)
            assertArrayEquals(sent, got)
        }
    }

    @Test
    fun `what came in before the other side went can still be read`() {
        val (computer, phone) = Wire.pair()
        computer.send(byteArrayOf(1, 2, 3))
        computer.close()
        assertArrayEquals(byteArrayOf(1, 2), phone.read(2, 100))
        repeat(2) { assertThrows<IOException> { phone.read(2, 100) } }
    }

    @Test
    fun `silence ends the waiting`() {
        val (computer, phone) = Wire.pair()
        computer.send(byteArrayOf(1))
        assertThrows<IOException> { phone.read(2, 100) }
    }
}
