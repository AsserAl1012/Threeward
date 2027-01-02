package io.github.asseral1012.threeward.sync

import java.io.IOException
import kotlin.random.Random
import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows

/** Both ends of a link, in memory. What one sends reaches the other in pieces of this many bytes. */
class Wire private constructor(private val cut: Int) : Link() {
    private lateinit var other: Wire

    /** Everything this end has sent. */
    var sent = ByteArray(0)

    /** The link drops once this end has sent this many bytes. */
    var dropsAfter = Int.MAX_VALUE

    /** This byte of all that this end sends is changed on its way. */
    var changes = -1

    override fun send(bytes: ByteArray) {
        if (sent.size + bytes.size > dropsAfter) {
            close()
            throw IOException("The link dropped.")
        }
        val at = changes - sent.size
        sent += bytes
        deliver(if (at in bytes.indices) bytes.copyOf().also { it[at] = (it[at] + 1).toByte() } else bytes)
    }

    private fun deliver(bytes: ByteArray) {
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
            for (count in listOf(0, 1, 64, 935, 1, 1999)) got += phone.read(count, soon())
            assertArrayEquals(sent, got)
        }
    }

    @Test
    fun `what came in before the other side went can still be read`() {
        val (computer, phone) = Wire.pair()
        computer.send(byteArrayOf(1, 2, 3))
        computer.close()
        assertArrayEquals(byteArrayOf(1, 2), phone.read(2, soon()))
        repeat(2) { assertThrows<IOException> { phone.read(2, soon()) } }
    }

    @Test
    fun `nobody waits for ever`() {
        val (computer, phone) = Wire.pair()
        computer.send(byteArrayOf(1))
        assertThrows<IOException> { phone.read(2, soon()) }
    }

    private fun soon() = System.nanoTime() + 100_000_000
}
