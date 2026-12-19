package io.github.asseral1012.threeward.format

import java.security.MessageDigest
import java.text.Normalizer

/**
 * The 12-word recovery phrase. Standard BIP-39, English word list.
 * The phone only reads a phrase - the desktop app makes it - so there is no generator here.
 */
object Mnemonic {
    const val DEFAULT_WORD_COUNT = 12
    private val allowedWordCounts = setOf(12, 15, 18, 21, 24)

    /** The 2048 words. The build packs in the Windows app's own copy (src/PassVault.Core/Resources). */
    val wordList: List<String> = Mnemonic::class.java.getResourceAsStream("english.txt")!!
        .use { it.readBytes().decodeToString() }
        .split('\n').map { it.trim() }.filter { it.isNotEmpty() }
        .also { check(it.size == 2048) { "The word list should have 2048 words, it has ${it.size}." } }

    private val index = wordList.withIndex().associate { (i, word) -> word to i }

    /** Turn raw entropy into words. Used by the tests to check the official vectors. */
    fun fromEntropy(entropy: ByteArray): String {
        require(entropy.size % 4 == 0 && entropy.size in 16..32) { "Entropy must be 16, 20, 24, 28 or 32 bytes." }

        val bits = bitsOf(entropy + sha256(entropy))
        val totalBits = entropy.size * 8 * 33 / 32
        return (0 until totalBits step 11).joinToString(" ") { start ->
            wordList[(0 until 11).fold(0) { n, b -> (n shl 1) or (if (bits[start + b]) 1 else 0) }]
        }
    }

    /**
     * Check a typed phrase and hand back its entropy. On failure the PhraseException says exactly
     * what is wrong, so a typo can be fixed instead of a good vault being given up on.
     */
    fun parse(phrase: String): ByteArray {
        val words = normalise(phrase).split(' ').filter { it.isNotEmpty() }
        if (words.size !in allowedWordCounts)
            throw PhraseException("A recovery phrase is $DEFAULT_WORD_COUNT words. You typed ${words.size}.")

        val bits = BooleanArray(words.size * 11)
        words.forEachIndexed { i, word ->
            val n = index[word] ?: throw PhraseException("Word ${i + 1} (\"$word\") is not one of the 2048 words.")
            for (b in 0 until 11) bits[i * 11 + b] = (n shr (10 - b)) and 1 == 1
        }

        val checksumBits = bits.size / 33
        val entropy = ByteArray((bits.size - checksumBits) / 8)
        for (i in 0 until entropy.size * 8) if (bits[i]) entropy[i / 8] = (entropy[i / 8].toInt() or (1 shl (7 - i % 8))).toByte()

        val hashBits = bitsOf(sha256(entropy))
        for (i in 0 until checksumBits) if (bits[entropy.size * 8 + i] != hashBits[i])
            throw PhraseException("Every word is real, but they don't add up - one of them is the wrong word.")

        return entropy
    }

    /**
     * The exact text the key is made from: lowercase, single spaces, no space at either end, NFKD.
     * It must give the same bytes as Mnemonic.Normalise on the C# side, or the right words do not open.
     */
    fun normalise(phrase: String): String {
        // Invisible formatting characters (zero-width space, soft hyphen, byte-order mark) that come
        // along when a phrase is pasted are dropped; anything else blank becomes a space. One UTF-16
        // unit at a time, as C# does it. Kotlin's isWhitespace counts the no-break space; Java's does not.
        val cleaned = StringBuilder(phrase.length)
        for (c in phrase) {
            if (c.category == CharCategory.FORMAT) continue
            cleaned.append(if (c.isWhitespace() || c.isISOControl()) ' ' else c)
        }

        // .NET's ToLowerInvariant: each character on its own (no Greek final sigma), and the dotted
        // capital I (U+0130) is left as it is.
        val lower = buildString {
            cleaned.codePoints().forEach { appendCodePoint(if (it == 0x130) it else Character.toLowerCase(it)) }
        }

        return Normalizer.normalize(lower.split(' ').filter { it.isNotEmpty() }.joinToString(" "), Normalizer.Form.NFKD)
    }

    private fun sha256(bytes: ByteArray) = MessageDigest.getInstance("SHA-256").digest(bytes)

    private fun bitsOf(bytes: ByteArray) = BooleanArray(bytes.size * 8) { (bytes[it / 8].toInt() shr (7 - it % 8)) and 1 == 1 }
}

/** The typed words are not a real phrase. The message is a sentence for the user. */
class PhraseException(message: String) : Exception(message)
