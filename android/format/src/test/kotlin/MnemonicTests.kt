package io.github.asseral1012.threeward.format

import org.junit.jupiter.api.Assertions.assertArrayEquals
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.assertThrows
import org.junit.jupiter.params.ParameterizedTest
import org.junit.jupiter.params.provider.ValueSource

/** The 12 words, checked and cleaned up the way the C# MnemonicTests expect. */
class MnemonicTests {
    @Test
    fun `The word list is the full BIP-39 list`() {
        assertEquals(2048, Mnemonic.wordList.size)
        assertEquals("abandon", Mnemonic.wordList.first())
        assertEquals("zoo", Mnemonic.wordList.last())
    }

    @Test
    fun `Each kind of mistake is named`() {
        fun problem(phrase: String) = assertThrows<PhraseException> { Mnemonic.parse(phrase) }.message

        assertEquals("A recovery phrase is 12 words. You typed 3.", problem("abandon abandon about"))

        val words = (List(11) { "abandon" } + "about").toMutableList()   // all-zero entropy
        assertEquals("Word 7 (\"banananana\") is not one of the 2048 words.",
            problem(words.toMutableList().also { it[6] = "banananana" }.joinToString(" ")))

        // Every word is in the list, so only the checksum can catch this.
        assertEquals("Every word is real, but they don't add up - one of them is the wrong word.",
            problem(words.also { it[3] = "ability" }.joinToString(" ")))
    }

    /**
     * .NET's NFKD throws for these, which once crashed the Windows unlock screen; Java's lets them
     * through. Either way the word is named, like any wrong word. Half a surrogate pair cannot go in
     * tests/vectors.json (.NET will not read it from JSON), so it is checked here, as in C#.
     */
    @ParameterizedTest
    @ValueSource(chars = ['\uD800', '\uDC00', '\uFFFE'])
    fun `Text NFKD cannot take is named as a wrong word, not a crash`(unit: Char) {
        val word = "ab${unit}out"
        assertEquals("Word 12 (\"$word\") is not one of the 2048 words.",
            assertThrows<PhraseException> { Mnemonic.parse((List(11) { "abandon" } + word).joinToString(" ")) }.message)
    }

    @Test
    fun `Pasted invisible characters are dropped and every kind of blank is a space`() {
        // Byte-order mark, zero-width space, soft hyphen: dropped. No-break space (which Java's
        // isWhitespace misses), narrow no-break space, line separator, NEL, form feed: a space.
        assertEquals("abandon abandon about", Mnemonic.normalise("\uFEFFabandon\u200B abandon\u00A0about\u00AD"))
        assertEquals("a b c d e f", Mnemonic.normalise("a\u202Fb\u2028c\u0085d\u000Ce\u2007f"))
        // Dropped, not turned into a space: a zero-width space alone does not split two words (as in C#).
        assertEquals("abandonabout", Mnemonic.normalise("abandon\u200Babout"))
    }

    @Test
    fun `Lowercasing matches dotnet ToLowerInvariant`() {
        assertEquals("σσ", Mnemonic.normalise("ΣΣ"))          // no Greek final-sigma rule
        assertEquals("I\u0307", Mnemonic.normalise("\u0130")) // dotted capital I stays, then NFKD splits it
        assertEquals("fi", Mnemonic.normalise("ﬁ"))           // NFKD after lowercasing
    }

    @Test
    fun `Base64 is read the way dotnet reads it`() {
        assertArrayEquals(byteArrayOf(65), KeyWrap.base64("QQ=="))
        assertArrayEquals(byteArrayOf(65), KeyWrap.base64("Q Q\r\n=\t="))
        assertArrayEquals(byteArrayOf(65), KeyWrap.base64("QR==")) // leftover bits are ignored
        assertNull(KeyWrap.base64("QQ"))                          // padding is required
        assertNull(KeyWrap.base64("QQ==\u000B"))                  // only space, tab, CR and LF are skipped
        assertNull(KeyWrap.base64("-_8="))                        // not the URL-safe alphabet
    }
}
