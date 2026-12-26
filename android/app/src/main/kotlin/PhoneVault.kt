package io.github.asseral1012.threeward

import android.content.Context
import android.os.SystemClock
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.fragment.app.FragmentActivity
import io.github.asseral1012.threeward.format.Entry
import io.github.asseral1012.threeward.format.KeyWrap
import io.github.asseral1012.threeward.format.Mnemonic
import io.github.asseral1012.threeward.format.VaultFile
import java.io.File
import java.io.FileOutputStream
import java.io.InputStream
import java.nio.file.Files
import java.nio.file.StandardCopyOption
import javax.crypto.AEADBadTagException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/**
 * The phone's copy of the vault and the ways into it.
 *
 * Version 1 only reads. Changes are made on the computer and brought over by importing the vault
 * file again, which skips the whole question of merging two edits.
 *
 * Everything lives in one folder in noBackupFilesDir: never in a cloud backup, never moved to a new phone.
 */
class PhoneVault(private val app: Context) {
    private val folder = File(app.noBackupFilesDir, "vault")
    private val vaultFile = File(folder, "vault.pv")
    private val recordsFile = File(folder, "seen.txt")
    private val fingerprint = FingerprintKey(File(folder, "master-key.bin"))

    var entries by mutableStateOf(emptyList<Entry>()); private set
    var isOpen by mutableStateOf(false); private set
    var hasVault by mutableStateOf(vaultFile.exists()); private set
    var hasFingerprint by mutableStateOf(fingerprint.isSetUp); private set
    var search by mutableStateOf("")

    /** Set after the 12 words open the vault on a phone that could use a fingerprint but does not yet. */
    var offerFingerprint by mutableStateOf(false)

    val timer = LockTimer(SystemClock::elapsedRealtime)

    private var masterKey: ByteArray? = null

    /** Bumped by lock(). An unlock still working checks it, so it cannot open a vault that was locked meanwhile. */
    private var generation = 0

    // ---- bringing a vault over from the computer ----

    /** Copy in a vault file the person picked. Refuses one that is not a vault, or an older copy of one opened here. */
    suspend fun importVault(open: () -> InputStream) {
        withContext(Dispatchers.IO) {
            val incoming = open().use { readVaultFile(it) }
            val header = VaultFile.readHeader(incoming)
            if (records().isOlder(header)) throw PhoneException(
                "This is an older copy of your vault than one this phone has already opened. An old copy would quietly " +
                    "undo password changes, so it was not brought in. Make a new backup on your computer and use that one.",
            )

            // A different vault, or one re-keyed after a theft, has a new master key: the fingerprint key no longer fits.
            // The copy here may be damaged - that is one reason to bring a new one - so a header it cannot read counts as different.
            val current = if (vaultFile.exists()) runCatching { VaultFile.readHeader(vaultFile.readBytes()) }.getOrNull() else null
            if (current == null || current.vaultId != header.vaultId || current.epoch != header.epoch) fingerprint.forget()

            folder.mkdirs()
            writeAtomically(vaultFile, incoming)
        }
        hasVault = true
        hasFingerprint = fingerprint.isSetUp
    }

    // ---- the two ways in ----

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
        if (isOpen) offerFingerprint = !hasFingerprint && FingerprintKey.canUse(app)
    }

    suspend fun openWithFingerprint(activity: FragmentActivity) {
        val g = generation
        val key = try {
            fingerprint.load(activity) ?: return
        } finally {
            hasFingerprint = fingerprint.isSetUp // gone if the phone's fingerprints changed
        }
        finishOpening(withContext(Dispatchers.IO) { vaultFile.readBytes() }, key, g)
    }

    /** "Use fingerprint or face from now on", once the 12 words have opened the vault. */
    suspend fun turnOnFingerprint(activity: FragmentActivity) {
        // A copy: lock() wipes masterKey in place, and that must not turn what is saved into zeros.
        val key = masterKey?.copyOf() ?: throw PhoneException("Open the vault with your 12 words first.")
        try {
            if (fingerprint.save(activity, key)) offerFingerprint = false
        } finally {
            key.fill(0)
            hasFingerprint = fingerprint.isSetUp
        }
    }

    fun lock() {
        generation++
        masterKey?.fill(0)
        masterKey = null
        entries = emptyList()
        search = ""
        isOpen = false
        offerFingerprint = false
    }

    /** Delete everything this app keeps. The computer, the stick and the 12 words are not touched. */
    fun forgetThisPhone() {
        lock()
        fingerprint.forget()
        val gone = folder.deleteRecursively()
        hasVault = vaultFile.exists()
        hasFingerprint = fingerprint.isSetUp
        if (!gone) throw PhoneException("Not everything could be deleted. Uninstall Threeward to remove the rest.")
    }

    // ---- plumbing ----

    private suspend fun finishOpening(file: ByteArray, key: ByteArray, g: Int) {
        val loaded = withContext(Dispatchers.Default) {
            val loaded = try {
                VaultFile.readEntries(file, key)
            } catch (e: AEADBadTagException) {
                throw PhoneException(KeyWrap.DAMAGED_VAULT)
            }
            // Only now, with the body open, is the header proven genuine - so only now is it recorded.
            writeAtomically(recordsFile, records().opened(VaultFile.readHeader(file)).toText().toByteArray())
            loaded
        }
        // Locked while that was working: throw the result away rather than open an app that has left the screen.
        if (g != generation) {
            key.fill(0)
            return
        }
        masterKey = key
        entries = loaded
        isOpen = true
        timer.touch()
    }

    private fun records() = if (recordsFile.exists()) Records.parse(recordsFile.readText()) else Records()
}

/** Write the whole file or nothing: being killed halfway leaves the old file, never half a new one. */
fun writeAtomically(file: File, bytes: ByteArray) {
    val temp = File(file.path + ".new")
    FileOutputStream(temp).use {
        it.write(bytes)
        it.fd.sync()
    }
    Files.move(temp.toPath(), file.toPath(), StandardCopyOption.REPLACE_EXISTING, StandardCopyOption.ATOMIC_MOVE)
}
