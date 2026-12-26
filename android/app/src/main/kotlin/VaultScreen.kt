package io.github.asseral1012.threeward

import android.app.AlarmManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.ClipDescription
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.PersistableBundle
import android.os.SystemClock
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.ListItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import io.github.asseral1012.threeward.format.Entry
import kotlinx.coroutines.delay

/** The open vault: search, the list, and one credential at a time. Read only. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun VaultScreen(vault: PhoneVault) {
    var open by remember { mutableStateOf<Entry?>(null) }
    var note by remember { mutableStateOf("") }
    val context = LocalContext.current
    val copy = { what: String, value: String ->
        copySecret(context, value)
        note = "$what copied - the clipboard clears within a minute"
    }
    LaunchedEffect(note) {
        delay(4000)
        note = ""
    }

    val entry = open
    if (entry != null) BackHandler { open = null }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text(entry?.name ?: "Threeward", maxLines = 1, overflow = TextOverflow.Ellipsis) },
                navigationIcon = { if (entry != null) TextButton({ open = null }) { Text("Back") } },
                actions = { TextButton({ vault.lock() }) { Text("Lock") } },
            )
        },
        bottomBar = {
            if (note.isNotEmpty()) {
                Text(note, Modifier.fillMaxWidth().navigationBarsPadding().padding(12.dp), MaterialTheme.colorScheme.primary, textAlign = TextAlign.Center)
            }
        },
    ) { padding ->
        Column(Modifier.padding(padding)) {
            if (entry == null) EntryList(vault) { open = it } else EntryDetails(entry, copy)
        }
    }
}

@Composable
private fun EntryList(vault: PhoneVault, onOpen: (Entry) -> Unit) {
    val list = shown(vault.entries, vault.search)
    OutlinedTextField(
        vault.search, { vault.search = it }, Modifier.fillMaxWidth().padding(horizontal = 16.dp),
        placeholder = { Text("Search your credentials") },
        singleLine = true,
        keyboardOptions = PrivateKeyboard,
    )
    if (list.isEmpty()) {
        Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            Text(if (vault.search.isBlank()) "Nothing saved yet" else "Nothing matches that", color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    } else {
        LazyColumn {
            items(list) { entry ->
                ListItem(
                    headlineContent = { Text(entry.name) },
                    supportingContent = entry.who.ifEmpty { null }?.let { who -> { Text(who) } },
                    modifier = Modifier.clickable { onOpen(entry) },
                )
            }
        }
    }
}

@Composable
private fun EntryDetails(entry: Entry, copy: (String, String) -> Unit) {
    var showPassword by remember(entry.id) { mutableStateOf(false) }
    Column(Modifier.verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
        entry.username?.ifEmpty { null }?.let { Field("Username", it) { TextButton({ copy("Username", it) }) { Text("Copy") } } }
        entry.email?.ifEmpty { null }?.let { Field("Email", it) { TextButton({ copy("Email", it) }) { Text("Copy") } } }
        entry.password?.ifEmpty { null }?.let { password ->
            Field("Password", if (showPassword) password else "\u2022".repeat(10), monospace = true) {
                TextButton({ showPassword = !showPassword }) { Text(if (showPassword) "Hide" else "Show") }
                TextButton({ copy("Password", password) }) { Text("Copy") }
            }
        }
        entry.notes?.ifEmpty { null }?.let { Field("Notes", it) {} }
        Text(
            "Read only on the phone. Change credentials on your computer, then bring the vault file over again.",
            style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
    }
}

@Composable
private fun Field(label: String, value: String, monospace: Boolean = false, buttons: @Composable RowScope.() -> Unit) {
    Column {
        Text(label, style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(value, Modifier.weight(1f), fontFamily = if (monospace) FontFamily.Monospace else null)
            buttons()
        }
    }
}

/** Copy, marked as sensitive, and have it wiped again within a minute. */
private fun copySecret(context: Context, value: String) {
    val clip = ClipData.newPlainText("Threeward", value)
    // Keeps it out of the copy preview on screen and out of keyboard suggestions. Android 13 named
    // the flag; keyboards on older phones read the same name.
    clip.description.extras = PersistableBundle().apply {
        putBoolean(if (Build.VERSION.SDK_INT >= 33) ClipDescription.EXTRA_IS_SENSITIVE else "android.content.extra.IS_SENSITIVE", true)
    }
    context.getSystemService(ClipboardManager::class.java).setPrimaryClip(clip)

    // An alarm, not a timer in the app: Android freezes an app soon after it leaves the screen, timers and
    // all, and the password would stay. It goes off after 30 to 53 seconds: only alarm clocks may ask for an
    // exact time. Copying again moves it, so nothing is wiped too early.
    context.getSystemService(AlarmManager::class.java).set(
        AlarmManager.ELAPSED_REALTIME_WAKEUP, SystemClock.elapsedRealtime() + 30_000,
        PendingIntent.getBroadcast(context, 0, Intent(context, ClearClipboard::class.java), PendingIntent.FLAG_IMMUTABLE),
    )
}

/**
 * The time is up: wipe the clipboard, whatever is in it. Android hides it from an app that is not on
 * screen, so there is no telling, and a password left there is worse than wiping something copied since.
 */
class ClearClipboard : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val clipboard = context.getSystemService(ClipboardManager::class.java)
        if (Build.VERSION.SDK_INT >= 28) clipboard.clearPrimaryClip() else clipboard.setPrimaryClip(ClipData.newPlainText("", ""))
    }
}
