package io.github.asseral1012.threeward

import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.KeyWrap
import io.github.asseral1012.threeward.format.VaultFile
import io.github.asseral1012.threeward.format.VaultHeader
import io.github.asseral1012.threeward.sync.Answer
import java.io.File
import java.nio.file.Files
import java.util.concurrent.CompletableFuture
import javax.crypto.AEADBadTagException

// What the phone does with a vault that came in, over Bluetooth or as a file: DESIGN.md, "Sync" and "A phone's copy of the
// vault". Kept free of Android, like Rules.kt, so the tests run on any PC (SyncRulesTests).

/** What became of it: the answer for the computer, and what is in it if it was taken, or else why it was not. */
class Taken(val answer: Answer, val entries: List<Entry>?, val words: String = "")

/** These are missing in a vault that came in, or older there. May they go? */
class Question(val lost: List<Entry>) {
    val goOn = CompletableFuture<Boolean>()
}

/** Credentials here that [coming] lacks, or has an earlier version of. One that was deleted here and comes back is nothing lost. */
fun lost(here: List<Entry>, coming: List<Entry>): List<Entry> {
    val there = coming.groupBy { it.id }
    return here.filter { mine -> !mine.deleted && there[mine.id].orEmpty().none { it.updatedAt >= mine.updatedAt } }
}

/**
 * The credentials in [file], which is what [vaultFile] has in it. The copy from before the last file that came in is still
 * there as [beforeFile]. It comes back if the new one is damaged, or if [replace] says no to what would be lost with it.
 */
fun openCopy(
    file: ByteArray, masterKey: ByteArray, vaultFile: File, beforeFile: File, recordsFile: File, replace: (lost: List<Entry>) -> Boolean,
): List<Entry> {
    val coming = try {
        VaultFile.readEntries(file, masterKey)
    } catch (e: Exception) {
        if (!beforeFile.exists()) throw if (e is AEADBadTagException) PhoneException(KeyWrap.DAMAGED_VAULT) else e
        moveOver(beforeFile, vaultFile)
        throw PhoneException(
            "The vault file you brought over is damaged, so the copy from before is back. Bring the file over again. " +
                "If that file had new 12 words, the copy from before still opens with the old ones.",
        )
    }
    if (beforeFile.exists()) {
        // After a re-key the copy from before no longer opens, and then there is nothing to compare.
        val here = runCatching { VaultFile.readEntries(beforeFile.readBytes(), masterKey) }.getOrDefault(emptyList())
        val lost = lost(here, coming)
        if (lost.isNotEmpty() && !replace(lost)) {
            moveOver(beforeFile, vaultFile)
            return here
        }
        Files.delete(beforeFile.toPath()) // first, because the record below may need its room
    }
    remember(VaultFile.readHeader(file), recordsFile)
    return coming
}

/** Only for a vault that has opened: that proves its header. And only if it is newer: a phone with no space left must still open its vault. */
private fun remember(header: VaultHeader, recordsFile: File) {
    val seen = Records.read(recordsFile)
    val now = seen.opened(header)
    if (now !== seen) writeAtomically(recordsFile, now.toText().toByteArray())
}

/**
 * Checks the vault the computer [sent] and puts it in the place of [vaultFile], which has the credentials in [here].
 * [replace] hears which of them would be lost, and says whether to go on.
 */
fun takeOver(
    sent: ByteArray, masterKey: ByteArray, vaultFile: File, recordsFile: File, here: List<Entry>, replace: (lost: List<Entry>) -> Boolean,
): Taken = try {
    val header = VaultFile.readHeader(sent)
    val coming = VaultFile.readEntries(sent, masterKey)
    val current = VaultFile.readHeader(vaultFile.readBytes())
    if (header.vaultId != current.vaultId || header.epoch != current.epoch) throw PhoneException("It is a different vault than the one on this phone.")

    val lost = lost(here, coming)
    if (Records.read(recordsFile).isOlder(header)) {
        Taken(
            Answer.OLDER, null,
            "The vault on your computer is older than one this phone has already opened. Somebody may have put an old copy back on " +
                "the stick. It would quietly undo password changes, so nothing has changed on this phone.",
        )
    } else if (lost.isNotEmpty() && !replace(lost)) {
        Taken(Answer.REFUSED, null, "Nothing has changed on this phone.")
    } else {
        // The vault first. The other way round, being stopped in between would make the copy here look like an old one put back.
        writeAtomically(vaultFile, sent)
        remember(header, recordsFile)
        Taken(Answer.SAVED, coming)
    }
} catch (e: InterruptedException) {
    throw e // the sync was ended, by a lock for example
} catch (e: Exception) {
    Taken(Answer.REFUSED, null, "The vault from your computer was not taken. " + if (e is AEADBadTagException) KeyWrap.DAMAGED_VAULT else e.message)
}
