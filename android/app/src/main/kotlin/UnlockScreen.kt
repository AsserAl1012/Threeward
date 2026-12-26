package io.github.asseral1012.threeward

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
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
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.fragment.app.FragmentActivity
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.launch

/** First run, then every unlock: choose the vault file, the 12 words, the fingerprint. */
@Composable
fun UnlockScreen(vault: PhoneVault, activity: FragmentActivity) {
    var phrase by remember { mutableStateOf("") }
    var showPhrase by remember { mutableStateOf(false) }
    var message by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var confirmForget by remember { mutableStateOf(false) }
    val scope = rememberCoroutineScope()

    fun attempt(work: suspend () -> Unit) {
        busy = true
        message = ""
        scope.launch {
            try {
                work()
            } catch (e: Exception) {
                if (e is CancellationException) throw e
                message = e.message ?: e.toString()
            } finally {
                busy = false
            }
        }
    }

    // Any file: the backup is a .pv, which Android has no type for. Not a vault is refused by name.
    val pick = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) attempt {
            vault.importVault { activity.contentResolver.openInputStream(uri) ?: throw PhoneException("That file could not be opened.") }
        }
    }

    fun openWithWords() {
        val typed = phrase
        attempt {
            vault.openWithPhrase(typed)
            phrase = ""
        }
    }

    Scaffold { padding ->
        Column(
            Modifier.padding(padding).fillMaxSize().imePadding().verticalScroll(rememberScrollState()).padding(24.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Image(painterResource(R.drawable.ic_launcher_foreground), null, Modifier.size(120.dp))
            Text("Threeward", style = MaterialTheme.typography.headlineLarge)

            when {
                busy -> {
                    CircularProgressIndicator()
                    Text("Opening...")
                }

                vault.offerFingerprint -> {
                    Text("Use fingerprint or face from now on", style = MaterialTheme.typography.titleMedium)
                    Note("Then you only need your 12 words if the fingerprints or faces on this phone change. The phone's own PIN never opens your vault.")
                    Button({ attempt { vault.turnOnFingerprint(activity) } }) { Text("Turn it on") }
                    TextButton({ vault.offerFingerprint = false }) { Text("Not now") }
                }

                !vault.hasVault -> {
                    Note("Bring your vault over from your computer. Press Back up in Threeward there, then copy that file to this phone.")
                    Button({ pick.launch(arrayOf("*/*")) }) { Text("Choose your vault file") }
                }

                vault.hasFingerprint && !showPhrase -> {
                    Button({ attempt { vault.openWithFingerprint(activity) } }) { Text("Unlock with fingerprint or face") }
                    TextButton({ showPhrase = true }) { Text("Use my 12 words") }
                }

                else -> {
                    Note("Type the 12 words you wrote down when you made the vault, with spaces between them.")
                    OutlinedTextField(
                        phrase, { phrase = it }, Modifier.fillMaxWidth(), label = { Text("Your 12 words") },
                        textStyle = MaterialTheme.typography.bodyLarge.copy(fontFamily = FontFamily.Monospace),
                        minLines = 3,
                        // On a small phone the keyboard covers the button, so its own Go key opens the vault too.
                        keyboardOptions = PrivateKeyboard.copy(imeAction = ImeAction.Go),
                        keyboardActions = KeyboardActions(onGo = { openWithWords() }),
                    )
                    Button({ openWithWords() }) { Text("Open my vault") }
                    if (vault.hasFingerprint) TextButton({ showPhrase = false }) { Text("Back to fingerprint") }
                }
            }

            if (message.isNotEmpty()) Text(message, color = MaterialTheme.colorScheme.error, textAlign = TextAlign.Center)

            // Always there once a vault is: the only way to bring a newer one, and the way out if this one will not open.
            if (!busy && vault.hasVault && !vault.offerFingerprint) {
                Spacer(Modifier.height(24.dp))
                TextButton({ pick.launch(arrayOf("*/*")) }) { Text("Bring over a newer vault file") }
                TextButton({ confirmForget = true }) { Text("Forget this phone", color = MaterialTheme.colorScheme.error) }
            }
        }
    }

    if (confirmForget) {
        AlertDialog(
            onDismissRequest = { confirmForget = false },
            title = { Text("Forget this phone?") },
            text = { Text("This deletes the vault copy and fingerprint unlock from this phone. Your computer, your stick and your 12 words are not touched.") },
            confirmButton = {
                TextButton({
                    confirmForget = false
                    phrase = ""
                    showPhrase = false
                    attempt { vault.forgetThisPhone() }
                }) { Text("Forget", color = MaterialTheme.colorScheme.error) }
            },
            dismissButton = { TextButton({ confirmForget = false }) { Text("Cancel") } },
        )
    }
}

/** A password keyboard: most keyboards then neither suggest what is typed nor learn it. */
val PrivateKeyboard = KeyboardOptions(KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = KeyboardType.Password)

@Composable
private fun Note(text: String) =
    Text(text, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant, textAlign = TextAlign.Center)
