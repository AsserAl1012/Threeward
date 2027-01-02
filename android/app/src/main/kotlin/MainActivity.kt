package io.github.asseral1012.threeward

import android.app.Application
import android.content.pm.ApplicationInfo
import android.os.Build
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
import kotlinx.coroutines.delay

/** Holds the one PhoneVault: a file still being copied in must not lose it when the screen is closed. */
class App : Application() {
    val vault by lazy { PhoneVault(this) }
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
        // Chat bubbles and other windows that apps lay over the screen go away here: one could be a copy of the PIN box.
        if (Build.VERSION.SDK_INT >= 31) window.setHideOverlayWindows(true)
        // Only apps that say they are an accessibility tool, like a screen reader, can read this screen. Google's checks catch most that lie.
        if (Build.VERSION.SDK_INT >= 34) window.decorView.setAccessibilityDataSensitive(View.ACCESSIBILITY_DATA_SENSITIVE_YES)
        // The phone's password saver never sees the 12 words, so it cannot offer to keep them in its cloud.
        window.decorView.importantForAutofill = View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS
        // Light clock and battery signs, whatever the phone's own theme: the app is always dark.
        SystemBarStyle.dark(android.graphics.Color.TRANSPARENT).let { enableEdgeToEdge(it, it) }
        // Android 8 gives the focus of a text box that goes away to the next one, and that opens the keyboard. Now it finds the page's frame first.
        if (Build.VERSION.SDK_INT < 28) findViewById<View>(android.R.id.content).isFocusableInTouchMode = true
        setContent {
            MaterialTheme(colorScheme = darkColorScheme(primary = Brass, onPrimary = Void, background = Void, surface = Void)) {
                Root(vault, this)
            }
        }
    }

    // Off the screen - the home button, another app, the screen going dark: lock. Turning the phone does not
    // stop the app (configChanges in the manifest).
    override fun onStop() {
        super.onStop()
        vault.lock()
    }

    // Any touch or key press counts as use, for the five-minute lock.
    override fun onUserInteraction() = vault.timer.touch()
}

// The colours of the Threeward website.
private val Brass = Color(0xFFD8A249)
private val Void = Color(0xFF0E0F12)

@Composable
private fun Root(vault: PhoneVault, activity: FragmentActivity) {
    if (vault.isOpen || vault.question != null) { // a question shows names of credentials
        // Five minutes without a touch: lock. Sleeps until the time could be up, then looks again.
        LaunchedEffect(Unit) {
            while (!vault.timer.isUp()) delay(vault.timer.msLeft())
            vault.lock()
        }
    }
    if (vault.isOpen && !vault.choosingWaysIn) VaultScreen(vault) else UnlockScreen(vault, activity)
    vault.question?.let { MayGo(it) }
}
