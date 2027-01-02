package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.VaultFile
import io.github.asseral1012.threeward.format.VaultHeader
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.InputStream

// The app's own rules, kept free of Android so the tests run on any PC (RulesTests).

/** Something went wrong, said in a sentence for the person holding the phone. */
class PhoneException(message: String) : Exception(message)

/**
 * The newest epoch and revision of each vault this phone has opened. Only opening a vault proves
 * its header is genuine, so only opening raises them: a copy with an edited header never opens,
 * and so can never make the real copies look old.
 */
class Records(private val seen: Map<String, Pair<Int, Long>> = emptyMap()) {

    /** True for an older copy of a vault this phone has opened - an old copy put back. */
    fun isOlder(header: VaultHeader): Boolean {
        val (epoch, revision) = seen[header.vaultId] ?: return false
        return VaultFile.isRollback(header, epoch, revision)
    }

    /** After the vault with this header opened: remember it if it is the newest copy yet. */
    fun opened(header: VaultHeader): Records {
        val (epoch, revision) = seen[header.vaultId] ?: (0 to 0L)
        val newer = header.epoch > epoch || (header.epoch == epoch && header.revision > revision)
        return if (newer) Records(seen + (header.vaultId to (header.epoch to header.revision))) else this
    }

    /** One line per vault: "vaultId epoch revision". */
    fun toText() = seen.entries.joinToString("") { (id, at) -> "$id ${at.first} ${at.second}\n" }

    companion object {
        fun read(file: File) = if (file.exists()) parse(file.readText()) else Records()

        fun parse(text: String) = Records(
            text.lines().filter { it.isNotBlank() }.associate { line ->
                val parts = line.split(' ')
                val epoch = parts.getOrNull(1)?.toIntOrNull()
                val revision = parts.getOrNull(2)?.toLongOrNull()
                if (parts.size != 3 || epoch == null || revision == null)
                    throw PhoneException("This phone's record of your vault is damaged. Use Forget this phone, then bring your vault over again.")
                parts[0] to (epoch to revision)
            },
        )
    }
}

/** Read a picked file, but stop at [limit] bytes: a video picked by mistake must not use up all the memory. */
fun readVaultFile(input: InputStream, limit: Int = 64 shl 20): ByteArray {
    val out = ByteArrayOutputStream()
    val buffer = ByteArray(64 shl 10)
    while (true) {
        val n = input.read(buffer)
        if (n < 0) return out.toByteArray()
        out.write(buffer, 0, n)
        if (out.size() > limit) throw PhoneException("That file is far too big to be a Threeward vault.")
    }
}

/** Locks after five minutes without a touch. The clock is passed in, so a test can move time on. */
class LockTimer(private val now: () -> Long, private val timeoutMs: Long = 5 * 60_000L) {
    private var lastUse = now()

    fun touch() {
        lastUse = now()
    }

    fun msLeft() = (lastUse + timeoutMs - now()).coerceAtLeast(0)

    fun isUp() = msLeft() == 0L
}

val PIN_LENGTH = 6..12

/** The digits in what was typed, as 0 to 9. An Arabic keypad types other characters for them, and they mean the same. */
fun digits(typed: String) = typed.map { Character.digit(it, 10) }.filter { it >= 0 }.joinToString("")

/** Why a new PIN will not do, or null if it will. A thief has ten tries, so the PINs tried first are not taken. */
fun pinProblem(pin: String): String? {
    val steps = pin.zipWithNext { a, b -> b - a }.toSet()
    return when {
        pin.length !in PIN_LENGTH -> "A PIN is ${PIN_LENGTH.first} to ${PIN_LENGTH.last} digits."
        pin.toSet().size < 4 || steps == setOf(1) || steps == setOf(-1) ->
            "Too easy to guess. Use at least 4 different digits, and not a run like 123456."
        else -> null
    }
}

/** Who a login is for, for the list on screen. */
val Entry.who get() = username ?: email ?: ""

/** What the list shows: no deleted entries, only those matching the search, A to Z. */
fun shown(entries: List<Entry>, search: String): List<Entry> {
    val needle = search.trim()
    return entries
        .filter { !it.deleted && listOfNotNull(it.name, it.username, it.email, it.notes).any { field -> field.contains(needle, ignoreCase = true) } }
        .sortedWith(compareBy(String.CASE_INSENSITIVE_ORDER) { it.name })
}
