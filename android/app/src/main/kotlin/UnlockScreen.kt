package io.github.asseral1012.threeward

import android.widget.Toast
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.isSensitiveData
import androidx.compose.ui.semantics.paneTitle
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.fragment.app.FragmentActivity
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.launch

/** First run, then every unlock: choose the vault file, the 12 words, the fingerprint, the PIN. */
@Composable
fun UnlockScreen(vault: PhoneVault, activity: FragmentActivity) {
    // Gone as soon as the app leaves the screen, like everything else lock() clears.
    var phrase by remember(vault.generation) { mutableStateOf("") }
    var pin by remember(vault.generation) { mutableStateOf("") }
    var showPhrase by remember { mutableStateOf(false) }
    var busy by remember { mutableStateOf(false) }
    var confirmForget by remember { mutableStateOf(false) }
    var about by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()
    val scroll = rememberScrollState()
    val focus = LocalFocusManager.current

    fun attempt(work: suspend () -> Unit) {
        if (busy) return // a second tap on the same button
        focus.clearFocus() // closes the keyboard, which would cover the answer
        busy = true
        vault.message = ""
        scope.launch {
            try {
                work()
            } catch (e: Exception) {
                if (e is CancellationException) throw e
                vault.message = e.message ?: e.toString()
                scroll.scrollTo(0) // to where the message is
            } finally {
                busy = false
            }
        }
    }

    // Any file: the backup is a .pv, which Android has no type for. Not a vault is refused by name.
    val pick = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) attempt {
            vault.importVault { activity.contentResolver.openInputStream(uri) ?: throw PhoneException("That file could not be opened.") }
            val next = if (vault.hasFingerprint || vault.hasPin) "" else " Open it with your 12 words."
            Toast.makeText(activity, "The vault file is in.$next", Toast.LENGTH_LONG).show()
        }
    }

    fun openWithWords() {
        val typed = phrase
        attempt {
            vault.openWithPhrase(typed)
            phrase = ""
        }
    }

    fun openWithPin() {
        val typed = pin
        if (typed.length !in PIN_LENGTH) return
        pin = ""
        attempt { vault.openWithPin(typed) }
    }

    fun backToPin() {
        showPhrase = false
        phrase = ""
    }

    // The phone's own Back does what the button on the page does. Without this it closes the app, and that locks the vault.
    BackHandler(vault.choosingWaysIn || showPhrase) { if (vault.choosingWaysIn) vault.choosingWaysIn = false else backToPin() }

    if (about) {
        AboutScreen { about = false }
        return
    }

    // A screen reader says this whenever it changes: what went wrong, or else which page this is.
    val spoken = vault.message.ifEmpty {
        when {
            busy -> "One moment"
            vault.choosingWaysIn -> "What else may open your vault here?" +
                (if (vault.hasFingerprint) " Fingerprint or face is on." else "") + (if (vault.hasPin) " A PIN is on." else "")
            vault.hasVault -> "Locked"
            else -> "No vault on this phone"
        }
    }

    Scaffold { padding ->
        Column(
            Modifier.padding(padding).consumeWindowInsets(padding).fillMaxSize().imePadding().verticalScroll(scroll).padding(24.dp).semantics {
                paneTitle = spoken
                isSensitiveData = true // a message can quote one of the 12 words
            },
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Image(painterResource(R.drawable.ic_launcher_foreground), null, Modifier.size(120.dp))
            Text("Threeward", style = MaterialTheme.typography.headlineLarge)

            // Up here, where it is in view on a small phone too.
            if (vault.message.isNotEmpty()) Text(vault.message, color = MaterialTheme.colorScheme.error, textAlign = TextAlign.Center)

            // A new page after every lock: a text box remembers what was typed in it, and a keyboard's Ctrl+Z brings that back.
            key(vault.generation) { when {
                busy -> {
                    CircularProgressIndicator()
                    Text("One moment...")
                }

                vault.choosingWaysIn -> WaysIn(vault, activity, ::attempt)

                !vault.hasVault -> {
                    Note("Bring your vault over from your computer. Press Back up in Threeward there, then copy that file to this phone.")
                    Button({ pick.launch(arrayOf("*/*")) }) { Text("Choose your vault file") }
                }

                (vault.hasFingerprint || vault.hasPin) && !showPhrase -> {
                    if (vault.hasFingerprint) Button({ attempt { vault.openWithFingerprint(activity) } }) { Text("Unlock with fingerprint or face") }
                    if (vault.hasPin) {
                        PinField("Your PIN", pin, { pin = it }) { openWithPin() }
                        Button({ openWithPin() }, enabled = pin.length in PIN_LENGTH) { Text("Unlock with PIN") }
                    }
                    TextButton({ showPhrase = true }) { Text("Use my 12 words") }
                }

                else -> {
                    Note("Type the 12 words you wrote down when you made the vault, with spaces between them.")
                    OutlinedTextField(
                        // Sensitive: from Android 14 on, only apps that say they are an accessibility tool are told what is typed here.
                        phrase, { phrase = it }, Modifier.fillMaxWidth().semantics { isSensitiveData = true }, label = { Text("Your 12 words") },
                        textStyle = MaterialTheme.typography.bodyLarge.copy(fontFamily = FontFamily.Monospace),
                        minLines = 3,
                        // On a small phone the keyboard covers the button, so its own Go key opens the vault too.
                        keyboardOptions = PrivateKeyboard.copy(imeAction = ImeAction.Go),
                        keyboardActions = KeyboardActions(onGo = { openWithWords() }),
                    )
                    Button({ openWithWords() }) { Text("Open my vault") }
                    if (vault.hasFingerprint || vault.hasPin) TextButton(::backToPin) { Text("Back") }
                }
            } }

            if (!busy && !vault.choosingWaysIn) {
                Spacer(Modifier.height(24.dp))
                // Always there once a vault is: the only way to bring a newer one, and the way out if this one will not open.
                if (vault.hasVault) {
                    TextButton({ pick.launch(arrayOf("*/*")) }) { Text("Bring over a newer vault file") }
                    TextButton({ confirmForget = true }) { Text("Forget this phone", color = MaterialTheme.colorScheme.error) }
                }
                TextButton({ about = true }) { Text("About Threeward") }
            }
        }
    }

    if (confirmForget) {
        AlertDialog(
            onDismissRequest = { confirmForget = false },
            title = { Text("Forget this phone?") },
            text = { Text("This deletes the vault copy, the fingerprint unlock and the PIN from this phone. Your computer, your stick and your 12 words are not touched.") },
            confirmButton = {
                TextButton({
                    confirmForget = false
                    showPhrase = false
                    attempt { vault.forgetThisPhone() }
                }) { Text("Forget", color = MaterialTheme.colorScheme.error) }
            },
            dismissButton = { TextButton({ confirmForget = false }) { Text("Cancel") } },
        )
    }
}

/** Right after the 12 words opened the vault: what else may open it on this phone. */
@Composable
private fun WaysIn(vault: PhoneVault, activity: FragmentActivity, attempt: (suspend () -> Unit) -> Unit) {
    var pin by remember { mutableStateOf("") }
    var again by remember { mutableStateOf("") }

    Text("What else may open your vault here?", style = MaterialTheme.typography.titleMedium, textAlign = TextAlign.Center)
    Note("Your 12 words always do, and you can change this each time you use them. The phone's own PIN or pattern never does.")

    if (vault.hasFingerprint) {
        IsOn("Fingerprint or face is on", vault::turnOffFingerprint)
    } else if (FingerprintKey.canUse(activity)) {
        Button({ attempt { vault.turnOnFingerprint(activity) } }) { Text("Use fingerprint or face") }
    }

    if (vault.hasPin) {
        IsOn("A PIN is on", vault::turnOffPin)
    } else {
        fun usePin() {
            val (first, second) = pin to again
            pin = ""
            again = ""
            attempt {
                if (first != second) throw PhoneException("Those two PINs are not the same.")
                vault.turnOnPin(first)
            }
        }
        PinField("A new PIN, 6 to 12 digits", pin, { pin = it })
        PinField("The same PIN again", again, { again = it }) { usePin() }
        Button({ usePin() }, enabled = pin.isNotEmpty() && again.isNotEmpty()) { Text("Use this PIN") }
    }

    TextButton({ vault.choosingWaysIn = false }) { Text(if (vault.hasFingerprint || vault.hasPin) "Done" else "Not now") }
}

@Composable
private fun IsOn(what: String, turnOff: () -> Unit) = Row(verticalAlignment = Alignment.CenterVertically) {
    Text(what, Modifier.weight(1f, fill = false)) // the button first: with big text there may not be room for both on one line
    TextButton(turnOff) { Text("Turn off") }
}

/** Digits only, shown as dots. The keyboard's Go key does the same as the button below; without one it goes to the next box. */
@Composable
private fun PinField(label: String, pin: String, onChange: (String) -> Unit, onGo: (() -> Unit)? = null) = OutlinedTextField(
    pin, { onChange(digits(it).take(PIN_LENGTH.last)) }, Modifier.fillMaxWidth(), label = { Text(label) },
    singleLine = true,
    visualTransformation = PasswordVisualTransformation(),
    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword, imeAction = if (onGo == null) ImeAction.Next else ImeAction.Go),
    keyboardActions = KeyboardActions(onGo = { onGo?.invoke() }),
)

/** A password keyboard: most keyboards then neither suggest what is typed nor learn it. */
val PrivateKeyboard = KeyboardOptions(KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = KeyboardType.Password)

@Composable
private fun Note(text: String) =
    Text(text, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant, textAlign = TextAlign.Center)
