// Throwaway, for play-tests only: what the phone says in a sync, without a phone. This is the app's own code.
// The bytes that Bluetooth would carry go over stdin and stdout, in frames: a letter, 4 bytes length, the bytes.
package io.github.asseral1012.threeward.sync

import java.io.DataInputStream
import java.io.DataOutputStream
import java.io.File
import java.util.concurrent.LinkedBlockingQueue
import kotlin.concurrent.thread
import kotlin.system.exitProcess

private val out = DataOutputStream(System.out.buffered())

private fun frame(kind: Char, bytes: ByteArray = ByteArray(0)) = synchronized(out) {
    out.writeByte(kind.code)
    out.writeInt(bytes.size)
    out.write(bytes)
    out.flush()
}

private class Pipe : Link() {
    override fun send(bytes: ByteArray) = frame('D', bytes)
    override fun close() = frame('C')
}

/** The master key in hex, the phone's name, its answer, and the file for the vault. */
fun main(args: Array<String>) {
    val computers = LinkedBlockingQueue<Pipe>()
    thread(isDaemon = true) {
        val from = DataInputStream(System.`in`.buffered())
        var now: Pipe? = null
        while (true) {
            val kind = from.read()
            if (kind < 0) exitProcess(0)
            val bytes = ByteArray(from.readInt()).also { from.readFully(it) }
            when (kind.toChar()) {
                'O' -> now = Pipe().also { computers.put(it) }
                'D' -> now?.received(bytes)
                'C' -> now?.gone()
            }
        }
    }
    val key = args[0].chunked(2).map { it.toInt(16).toByte() }.toByteArray()
    try {
        val answer = ComputerSync(computers::take, key, args[1]).run(
            coming = { frame('S', "$it %".toByteArray()) },
            take = { File(args[3]).writeBytes(it); Answer.valueOf(args[2]) },
        )
        frame('E', answer.name.toByteArray())
    } catch (e: Exception) {
        frame('E', (e.message ?: e.toString()).toByteArray())
    }
}
