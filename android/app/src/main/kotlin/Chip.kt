package io.github.asseral1012.threeward

import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.security.keystore.StrongBoxUnavailableException
import java.security.KeyStore
import javax.crypto.KeyGenerator
import javax.crypto.Mac
import javax.crypto.SecretKey

// The phone's security chip (Android Keystore). Its keys never leave it: an app can only ask it to use them.

private const val ANDROID_KEYSTORE = "AndroidKeyStore"

/** The key of this name in the chip, or null if there is none. */
fun chipKey(name: String) = keyStore().getKey(name, null) as SecretKey?

/** A new key, replacing any old one of the same name. In StrongBox, a separate security chip, when the phone has one. */
fun newChipKey(algorithm: String, spec: KeyGenParameterSpec.Builder): SecretKey {
    fun make() = KeyGenerator.getInstance(algorithm, ANDROID_KEYSTORE).run {
        init(spec.build())
        generateKey()
    }
    if (Build.VERSION.SDK_INT >= 28) {
        try {
            spec.setIsStrongBoxBacked(true)
            return make()
        } catch (e: StrongBoxUnavailableException) {
            // No StrongBox on this phone: the main chip's secure part holds it instead.
            spec.setIsStrongBoxBacked(false)
        }
    }
    return make()
}

fun forgetChipKey(name: String) = keyStore().run { if (containsAlias(name)) deleteEntry(name) }

private fun keyStore() = KeyStore.getInstance(ANDROID_KEYSTORE).apply { load(null) }

/** The chip's part in the PIN: HMAC-SHA256 with a key only the chip knows. */
object PinChipKey : PinChip {
    private const val NAME = "threeward-pin"

    override fun newKey() {
        val spec = KeyGenParameterSpec.Builder(NAME, KeyProperties.PURPOSE_SIGN)
        // Only while the phone is unlocked. Before Android 15 this had bugs that keep the owner out too.
        if (Build.VERSION.SDK_INT >= 35) spec.setUnlockedDeviceRequired(true)
        newChipKey(KeyProperties.KEY_ALGORITHM_HMAC_SHA256, spec)
    }

    override fun answer(question: ByteArray): ByteArray? = chipKey(NAME)?.let { key ->
        Mac.getInstance("HmacSHA256").run {
            init(key)
            doFinal(question)
        }
    }

    override fun forget() = forgetChipKey(NAME)
}
