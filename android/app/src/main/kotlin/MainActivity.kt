package io.github.asseral1012.threeward

import android.app.Application
import android.content.pm.ApplicationInfo
import android.os.Bundle
import android.view.View
import android.view.WindowManager
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.graphics.Color
import androidx.fragment.app.FragmentActivity
import androidx.lifecycle.DefaultLifecycleObserver
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.ProcessLifecycleOwner
import kotlinx.coroutines.delay

/** Holds the one PhoneVault, so turning the phone sideways does not lose it. */
class App : Application() {
    lateinit var vault: PhoneVault
        private set

    override fun onCreate() {
        super.onCreate()
        vault = PhoneVault(this)
        // The app left the screen - the home button, another app, the screen turning off: lock.
        ProcessLifecycleOwner.get().lifecycle.addObserver(
            object : DefaultLifecycleObserver {
                override fun onStop(owner: LifecycleOwner) = vault.lock()
            },
        )
    }
}

// A FragmentActivity because Android's fingerprint prompt needs one.
class MainActivity : FragmentActivity() {
    private val vault get() = (application as App).vault

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // No screenshots, no screen recording, and a blank card in the recent apps list. Debug builds
        // leave it off, only so play-test screenshots work (android/README.md says so too).
        if (applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE == 0) {
            window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        }
        // The phone's password saver never sees the 12 words, so it cannot offer to keep them in its cloud.
        window.decorView.importantForAutofill = View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS
        // Light clock and battery signs, whatever the phone's own theme: the app is always dark.
        SystemBarStyle.dark(android.graphics.Color.TRANSPARENT).let { enableEdgeToEdge(it, it) }
        setContent {
            MaterialTheme(colorScheme = darkColorScheme(primary = Brass, onPrimary = Void, background = Void, surface = Void)) {
                Root(vault, this)
            }
        }
    }

    // Any touch or key press counts as use, for the five-minute lock.
    override fun onUserInteraction() = vault.timer.touch()
}

// The colours of the Threeward website.
private val Brass = Color(0xFFD8A249)
private val Void = Color(0xFF0E0F12)

@Composable
private fun Root(vault: PhoneVault, activity: FragmentActivity) {
    if (vault.isOpen) {
        // Five minutes without a touch: lock. Sleeps until the time could be up, then looks again.
        LaunchedEffect(Unit) {
            while (!vault.timer.isUp()) delay(vault.timer.msLeft())
            vault.lock()
        }
    }
    if (vault.isOpen && !vault.offerFingerprint) VaultScreen(vault) else UnlockScreen(vault, activity)
}
