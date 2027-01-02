package io.github.asseral1012.threeward

import android.content.Context
import android.os.Build
import android.os.SystemClock
import android.provider.Settings
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.fragment.app.FragmentActivity
import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.KeyWrap
import io.github.asseral1012.threeward.format.Mnemonic
import io.github.asseral1012.threeward.format.VaultFile
import io.github.asseral1012.threeward.sync.ComputerSync
import java.io.File
import java.io.FileOutputStream
import java.io.InputStream
import java.nio.file.Files
import java.nio.file.StandardCopyOption
import javax.crypto.AEADBadTagException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.job
import kotlinx.coroutines.runInterruptible
import kotlinx.coroutines.withContext

/**
 * The phone's copy of the vault and the ways into it.
 *
 * Version 1 only reads. Changes are made on the computer and brought over by a sync, or by importing
 * the vault file again, which skips the whole question of merging two edits.
 *
 * Everything lives in one folder in noBackupFilesDir: never in a cloud backup, never moved to a new phone.
 */
class PhoneVault(private val app: Context) {
    private val folder = File(app.noBackupFilesDir, "vault")
    private val vaultFile = File(folder, "vault.pv")

    /** The copy from before the last import, kept until the new one has opened. */
    private val beforeFile = File(folder, "before.pv")
    private val recordsFile = File(folder, "seen.txt")
    private val fingerprint = FingerprintKey(File(folder, "master-key.bin"))
    private val pin = PinKey(File(folder, "pin.txt"), PinChipKey)

    var entries by mutableStateOf(emptyList<Entry>()); private set
    var isOpen by mutableStateOf(false); private set
    var hasVault by mutableStateOf(vaultFile.exists()); private set
    var hasFingerprint by mutableStateOf(fingerprint.isSetUp); private set
    var hasPin by mutableStateOf(pin.isSetUp); private set
    var search by mutableStateOf("")

    /** What went wrong, for the unlock screen. It is here because it can quote a word that was typed, and lock() clears that too. */
    var message by mutableStateOf("")

    /**
     * Right after the 12 words opened the vault, and only then: fingerprint and PIN can be set up or changed.
     * Someone who gets hold of the open phone cannot add a way in of their own.
     */
    var choosingWaysIn by mutableStateOf(false)

    val timer = LockTimer(SystemClock::elapsedRealtime)

    private var masterKey: ByteArray? = null

    /**
     * Bumped by lock(). An unlock still working checks it, so it cannot open a vault that was locked meanwhile.
     * The unlock screen throws away what was typed when it changes.
     */
    var generation by mutableIntStateOf(0); private set

    // ---- bringing a vault over from the computer ----

    /** Copy in a vault file the person picked. Refuses one that is not a vault, another vault, or an older copy. */
    suspend fun importVault(open: () -> InputStream) = try {
        withContext(Dispatchers.IO) {
            val incoming = open().use { readVaultFile(it) }
            val header = VaultFile.readHeader(incoming)
            if (records().isOlder(header)) throw PhoneException(
                "This is an older copy of your vault than one this phone has already opened. An old copy would quietly " +
                    "undo password changes, so it was not brought in. Make a new backup on your computer and use that one. " +
                    "If you are sure this is your newest one, press Forget this phone, then bring it over again.",
            )

            // The copy here may be damaged, and that is one reason to bring a new one: then any vault will do.
            val current = if (vaultFile.exists()) runCatching { VaultFile.readHeader(vaultFile.readBytes()) }.getOrNull() else null
            if (current != null && current.vaultId != header.vaultId) throw PhoneException(
                "That is a different vault than the one on this phone. To use it here, press Forget this phone first.",
            )
            // Re-keyed after a theft: it has a new master key, so fingerprint and PIN no longer fit.
            if (current?.epoch != header.epoch) {
                fingerprint.forget()
                pin.forget()
            }

            folder.mkdirs()
            // Only opening the new file shows whether all of it arrived. Until then the old one stays.
            if (current != null && !beforeFile.exists()) writeAtomically(beforeFile, vaultFile.readBytes())
            writeAtomically(vaultFile, incoming)
        }
    } finally {
        hasVault = vaultFile.exists()
        look()
    }

    /** What waits for a computer, or for an answer. lock() ends it: the screen it belongs to does not hear of a lock before it is shown again. */
    private var waiting: Job? = null

    /** A vault that came in lacks something of the one here. The app asks about it, and bringing it in waits for the answer. */
    var question by mutableStateOf<Question?>(null); private set

    /** Blocks until there is an answer, or until [waiting] ends. */
    private fun mayGo(lost: List<Entry>) = try {
        Question(lost).also { question = it }.goOn.get()
    } finally {
        question = null
    }

    /**
     * Waits for a computer with this vault open and takes the vault it sends: DESIGN.md, "Sync". [coming] is called on another
     * thread and hears how much of it is here, 0 % while somebody still has to press Allow there.
     */
    suspend fun syncFromComputer(coming: (percent: Int) -> Unit): Unit = coroutineScope {
        waiting = coroutineContext.job
        val here = entries
        val phone = Settings.Global.getString(app.contentResolver, Settings.Global.DEVICE_NAME).orEmpty().ifBlank { Build.MODEL }
        lateinit var taken: Taken
        withMasterKey { key ->
            runInterruptible(Dispatchers.IO) {
                BluetoothServer(app).use { bluetooth ->
                    ComputerSync(bluetooth::accept, key, phone).run(coming) { sent ->
                        taken = takeOver(sent, key, vaultFile, recordsFile, here, ::mayGo)
                        taken.answer
                    }
                }
            }
        }
        entries = taken.entries ?: throw PhoneException(taken.words)
    }

    // ---- the ways in ----

    suspend fun openWithPhrase(phrase: String) {
        Mnemonic.parse(phrase) // names a typo at once, before the slow part
        val g = generation
        val (file, key) = withContext(Dispatchers.Default) {
            val file = vaultFile.readBytes()
            try {
                file to VaultFile.unlockWithPhrase(file, phrase)
            } catch (e: AEADBadTagException) {
                throw PhoneException("Those 12 words are a valid phrase, but they do not open this vault.")
            }
        }
        finishOpening(file, key, g)
        if (isOpen) choosingWaysIn = true
    }

    suspend fun openWithFingerprint(activity: FragmentActivity) {
        val g = generation
        val key = try {
            fingerprint.load(activity) ?: return
        } finally {
            look() // gone if the phone's fingerprints changed
        }
        finishOpening(withContext(Dispatchers.IO) { vaultFile.readBytes() }, key, g)
    }

    suspend fun openWithPin(typed: String) {
        val g = generation
        val (file, key) = try {
            withContext(Dispatchers.Default) {
                val file = vaultFile.readBytes()
                file to pin.load(typed, VaultFile.readHeader(file).vaultId)
            }
        } finally {
            look() // gone after the tenth wrong one
        }
        finishOpening(file, key, g)
    }

    suspend fun turnOnFingerprint(activity: FragmentActivity) = withMasterKey { fingerprint.save(activity, it) }

    suspend fun turnOnPin(chosen: String) {
        pinProblem(chosen)?.let { throw PhoneException(it) }
        withMasterKey { key ->
            withContext(Dispatchers.Default) { pin.save(chosen, key, VaultFile.readHeader(vaultFile.readBytes()).vaultId) }
        }
    }

    fun turnOffFingerprint() {
        fingerprint.forget()
        look()
    }

    fun turnOffPin() {
        pin.forget()
        look()
    }

    /** Works on a copy: lock() wipes masterKey in place, and that must not turn what is being saved into zeros. */
    private suspend fun withMasterKey(save: suspend (ByteArray) -> Unit) {
        val key = masterKey?.copyOf() ?: throw PhoneException("Open the vault with your 12 words first.")
        try {
            save(key)
        } finally {
            key.fill(0)
            look()
        }
    }

    /** Look again at which ways in there are. */
    private fun look() {
        hasFingerprint = fingerprint.isSetUp
        hasPin = pin.isSetUp
    }

    fun lock() {
        waiting?.cancel()
        generation++
        masterKey?.fill(0)
        masterKey = null
        entries = emptyList()
        search = ""
        message = ""
        isOpen = false
        choosingWaysIn = false
    }

    /** Delete everything this app keeps. The computer, the stick and the 12 words are not touched. */
    fun forgetThisPhone() {
        lock()
        fingerprint.forget()
        pin.forget()
        val gone = folder.deleteRecursively()
        hasVault = vaultFile.exists()
        look()
        if (!gone) throw PhoneException("Not everything could be deleted. Uninstall Threeward to remove the rest.")
    }

    // ---- plumbing ----

    private suspend fun finishOpening(file: ByteArray, key: ByteArray, g: Int): Unit = coroutineScope {
        waiting = coroutineContext.job
        coroutineContext.job.invokeOnCompletion { if (masterKey !== key) key.fill(0) } // it did not open, or was locked meanwhile
        timer.touch()
        val loaded = runInterruptible(Dispatchers.Default) {
            val loaded = try {
                VaultFile.readEntries(file, key)
            } catch (e: Exception) {
                if (!beforeFile.exists()) throw if (e is AEADBadTagException) PhoneException(KeyWrap.DAMAGED_VAULT) else e
                moveOver(beforeFile, vaultFile)
                throw PhoneException(
                    "The vault file you brought over is damaged, so the copy from before is back. Bring the file over again. " +
                        "If that file had new 12 words, the copy from before still opens with the old ones.",
                )
            }
            // All of it arrived. Does it have everything the copy from before has? After a re-key that one no longer opens, and
            // then there is nothing to compare.
            val before = if (beforeFile.exists()) runCatching { VaultFile.readEntries(beforeFile.readBytes(), key) }.getOrNull().orEmpty() else emptyList()
            val lost = lost(before, loaded)
            if (lost.isNotEmpty() && !mayGo(lost)) {
                moveOver(beforeFile, vaultFile)
                return@runInterruptible before
            }
            // The old copy can go. First, because the record below may need its room.
            Files.deleteIfExists(beforeFile.toPath())
            // Only now, with the body open, is the header proven genuine - so only now is it recorded. And only
            // when it is newer: a phone with no space left must still open its vault.
            val seen = records()
            val now = seen.opened(VaultFile.readHeader(file))
            if (now !== seen) writeAtomically(recordsFile, now.toText().toByteArray())
            loaded
        }
        // Locked while that was working: throw the result away rather than open an app that has left the screen.
        if (g != generation) return@coroutineScope
        masterKey = key
        entries = loaded
        isOpen = true
    }

    private fun records() = Records.read(recordsFile)
}

/** Write the whole file or nothing: being killed halfway leaves the old file, never half a new one. */
fun writeAtomically(file: File, bytes: ByteArray) {
    val temp = File(file.path + ".new")
    FileOutputStream(temp).use {
        it.write(bytes)
        it.fd.sync()
    }
    moveOver(temp, file)
}

private fun moveOver(from: File, to: File) {
    Files.move(from.toPath(), to.toPath(), StandardCopyOption.REPLACE_EXISTING, StandardCopyOption.ATOMIC_MOVE)
    // The new name has to reach the disk as well, or a forced restart brings back the old file: a PIN count with fewer tries on it.
    FileOutputStream(to, true).use { it.fd.sync() }
}
