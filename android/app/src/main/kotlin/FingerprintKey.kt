package io.github.asseral1012.threeward

import android.content.Context
import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyPermanentlyInvalidatedException
import android.security.keystore.KeyProperties
import android.security.keystore.StrongBoxUnavailableException
import androidx.biometric.BiometricManager
import androidx.biometric.BiometricManager.Authenticators.BIOMETRIC_STRONG
import androidx.biometric.BiometricPrompt
import androidx.fragment.app.FragmentActivity
import java.io.File
import java.nio.file.Files
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException
import kotlinx.coroutines.suspendCancellableCoroutine

/**
 * The master key, locked in [file] by a key that lives in the phone's security chip (Android
 * Keystore) and that only a strong fingerprint or face can use, once per unlock. The phone's own
 * PIN or pattern cannot use it: thieves watch people type those.
 */
class FingerprintKey(private val file: File) {
    val isSetUp get() = file.exists()

    /** Ask for a fingerprint, then lock the master key away. False if the person turned the prompt down. */
    suspend fun save(activity: FragmentActivity, masterKey: ByteArray): Boolean {
        val cipher = Cipher.getInstance(AES_GCM).apply { init(Cipher.ENCRYPT_MODE, newChipKey()) }
        if (!authenticate(activity, cipher, "Turn on fingerprint unlock")) return false
        writeAtomically(file, cipher.iv + cipher.doFinal(masterKey))
        return true
    }

    /** Ask for a fingerprint, then unlock the master key. Null if the person turned the prompt down. */
    suspend fun load(activity: FragmentActivity): ByteArray? {
        val saved = file.readBytes()
        val key = keyStore().getKey(ALIAS, null) as SecretKey? ?: run {
            forget()
            throw PhoneException("Fingerprint unlock is no longer set up on this phone. Use your 12 words, then turn it back on.")
        }
        val cipher = Cipher.getInstance(AES_GCM)
        try {
            cipher.init(Cipher.DECRYPT_MODE, key, GCMParameterSpec(128, saved, 0, IV_SIZE))
        } catch (e: KeyPermanentlyInvalidatedException) {
            // Android destroys the chip's key when a fingerprint or face is added, or the screen lock is removed.
            forget()
            throw PhoneException(
                "A fingerprint or face was added to this phone, or its screen lock was changed, so fingerprint unlock " +
                    "was switched off to keep your vault safe. Use your 12 words, then turn it back on.",
            )
        }
        if (!authenticate(activity, cipher, "Open Threeward")) return null
        return cipher.doFinal(saved, IV_SIZE, saved.size - IV_SIZE)
    }

    fun forget() {
        Files.deleteIfExists(file.toPath())
        keyStore().run { if (containsAlias(ALIAS)) deleteEntry(ALIAS) }
    }

    /** Shows Android's fingerprint prompt. True once it accepts a fingerprint or face, which unlocks [cipher] for one use. */
    private suspend fun authenticate(activity: FragmentActivity, cipher: Cipher, title: String): Boolean =
        suspendCancellableCoroutine { done ->
            val prompt = BiometricPrompt(
                activity,
                object : BiometricPrompt.AuthenticationCallback() {
                    override fun onAuthenticationSucceeded(result: BiometricPrompt.AuthenticationResult) = done.resume(true)

                    override fun onAuthenticationError(code: Int, text: CharSequence) {
                        val turnedDown = code == BiometricPrompt.ERROR_NEGATIVE_BUTTON ||
                            code == BiometricPrompt.ERROR_USER_CANCELED || code == BiometricPrompt.ERROR_CANCELED
                        // Android's own words for these two say to use the screen lock, which never opens Threeward.
                        val sentence = when (code) {
                            BiometricPrompt.ERROR_LOCKOUT -> "Too many wrong tries. Wait 30 seconds, or use your 12 words."
                            BiometricPrompt.ERROR_LOCKOUT_PERMANENT ->
                                "Too many wrong tries, so this phone has turned its reader off. It comes back on when you " +
                                    "unlock the phone itself with its own PIN. Your 12 words work now."
                            else -> text.toString()
                        }
                        if (turnedDown) done.resume(false) else done.resumeWithException(PhoneException(sentence))
                    }
                },
            )
            val info = BiometricPrompt.PromptInfo.Builder()
                .setTitle(title)
                .setNegativeButtonText("Cancel")
                .setAllowedAuthenticators(BIOMETRIC_STRONG)
                .build()
            prompt.authenticate(info, BiometricPrompt.CryptoObject(cipher))
            done.invokeOnCancellation { prompt.cancelAuthentication() }
        }

    /** A new AES key in the chip, replacing any old one. StrongBox (a separate security chip) when the phone has one. */
    private fun newChipKey(): SecretKey {
        fun make(strongBox: Boolean): SecretKey {
            val spec = KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                // A strong fingerprint or face for every single use - never the phone's PIN, pattern or password.
                .setUserAuthenticationRequired(true)
                .apply { if (Build.VERSION.SDK_INT >= 30) setUserAuthenticationParameters(0, KeyProperties.AUTH_BIOMETRIC_STRONG) }
                // Someone who adds their own finger to your unlocked phone does not get your vault.
                .setInvalidatedByBiometricEnrollment(true)
                .apply { if (strongBox && Build.VERSION.SDK_INT >= 28) setIsStrongBoxBacked(true) }
                .build()
            return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, ANDROID_KEYSTORE).run {
                init(spec)
                generateKey()
            }
        }
        if (Build.VERSION.SDK_INT >= 28) {
            try {
                return make(strongBox = true)
            } catch (e: StrongBoxUnavailableException) {
                // No StrongBox on this phone: the main chip's secure part holds it instead.
            }
        }
        return make(strongBox = false)
    }

    companion object {
        private const val ALIAS = "threeward-master-key"
        private const val ANDROID_KEYSTORE = "AndroidKeyStore"
        private const val AES_GCM = "AES/GCM/NoPadding"
        private const val IV_SIZE = 12

        /** True if this phone has a strong fingerprint or face reader with at least one set up. */
        fun canUse(context: Context) =
            BiometricManager.from(context).canAuthenticate(BIOMETRIC_STRONG) == BiometricManager.BIOMETRIC_SUCCESS

        private fun keyStore() = KeyStore.getInstance(ANDROID_KEYSTORE).apply { load(null) }
    }
}
