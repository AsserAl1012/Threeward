package io.github.asseral1012.threeward.sync

import java.io.IOException
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit.NANOSECONDS

/**
 * The other device, as two plain streams of bytes, one each way: over Bluetooth in the app, through memory in
 * the tests. The bytes come in as pieces cut anywhere, and are read as if they had never been cut.
 * Nothing is checked here, so nothing that comes in is to be trusted: DESIGN.md, "Sync".
 */
abstract class Link : AutoCloseable {
    private val pieces = LinkedBlockingQueue<ByteArray>()
    private var piece = ByteArray(0)
    private var used = 0

    /** A piece came in. Called by whatever carries the bytes. */
    fun received(piece: ByteArray) = pieces.put(piece)

    /** No more will come. What came in before can still be read. */
    fun gone() = pieces.put(END)

    /**
     * The next bytes, this many. Throws IOException when they are not all here by [until] (as System.nanoTime
     * counts), or when the other device goes before it has sent them.
     */
    fun read(count: Int, until: Long): ByteArray {
        val bytes = ByteArray(count)
        var have = 0
        while (have < count) {
            if (used == piece.size) {
                piece = pieces.poll(until - System.nanoTime(), NANOSECONDS) ?: throw IOException("The other device took too long.")
                used = 0
                if (piece === END) {
                    gone() // for whoever asks again
                    throw IOException("The other device is gone.")
                }
            }
            val fits = minOf(count - have, piece.size - used)
            piece.copyInto(bytes, have, used, used + fits)
            used += fits
            have += fits
        }
        return bytes
    }

    /** Done when the other device has the bytes. Throws IOException when it is gone. */
    abstract fun send(bytes: ByteArray)

    /** Ends it, for both sides. */
    abstract override fun close()

    private companion object {
        val END = ByteArray(0)
    }
}
