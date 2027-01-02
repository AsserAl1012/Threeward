package io.github.asseral1012.threeward

import android.Manifest.permission.BLUETOOTH_ADVERTISE
import android.Manifest.permission.BLUETOOTH_CONNECT
import android.app.Activity
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothManager
import android.content.Intent
import android.os.Build
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.isSensitiveData
import androidx.compose.ui.semantics.paneTitle
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import io.github.asseral1012.threeward.format.Entry
import java.util.concurrent.CompletableFuture
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/** The computer's vault lacks these. The sync waits for the answer. */
private class Question(val lost: List<Entry>) {
    val goOn = CompletableFuture<Boolean>()
}

/** Gets the newest vault from the computer over Bluetooth. Starts by itself, and ends when this page goes: DESIGN.md, "Sync". */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SyncScreen(vault: PhoneVault, onBack: () -> Unit) {
    BackHandler(onBack = onBack)
    val adapter = LocalContext.current.getSystemService(BluetoothManager::class.java)?.adapter
    val scope = rememberCoroutineScope()
    var tries by remember { mutableIntStateOf(0) }
    var percent by remember { mutableIntStateOf(-1) } // -1 until a computer has proved that it has this vault open
    var question by remember { mutableStateOf<Question?>(null) }
    var done by remember { mutableStateOf(false) }
    var problem by remember { mutableStateOf("") }
    // Your computer going on with it counts as use: the five-minute lock must not cut off a big vault.
    LaunchedEffect(percent) { vault.timer.touch() }

    fun sync() {
        scope.launch {
            try {
                vault.syncFromComputer({ percent = it }) { lost -> Question(lost).also { question = it }.goOn.get() }
                done = true
            } catch (e: Exception) {
                if (e is CancellationException) throw e
                problem = e.message ?: e.toString()
            }
        }
    }

    val switchOn = rememberLauncherForActivityResult(ActivityResultContracts.StartActivityForResult()) {
        if (it.resultCode == Activity.RESULT_OK) sync() else problem = "Bluetooth is off on this phone."
    }
    val askFirst = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { given ->
        if (given.containsValue(false)) problem = "Threeward may not use Bluetooth. Allow it \"Nearby devices\" in your phone's settings."
        else if (adapter?.isEnabled == false) switchOn.launch(Intent(BluetoothAdapter.ACTION_REQUEST_ENABLE))
        else sync()
    }

    // Once for each number, so two quick taps on "Try again" do not start two.
    LaunchedEffect(tries) { askFirst.launch(if (Build.VERSION.SDK_INT >= 31) arrayOf(BLUETOOTH_ADVERTISE, BLUETOOTH_CONNECT) else emptyArray()) }

    fun tryAgain() {
        problem = ""
        percent = -1
        tries++
    }

    val goingOn = !done && problem.isEmpty()
    val says = problem.ifEmpty {
        when {
            done -> "This phone has the newest vault now."
            percent < 0 -> "Press Sync phone in Threeward on your computer."
            percent == 0 -> "Press Allow on your computer."
            else -> "Getting your vault..."
        }
    }
    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Sync") },
                navigationIcon = { TextButton(onBack) { Text("Back") } },
                actions = { TextButton({ vault.lock() }) { Text("Lock") } },
            )
        },
    ) { padding ->
        Column(
            // Awake, because a phone that switches its screen off locks the vault, and that ends the sync.
            (if (goingOn) Modifier.keepScreenOn() else Modifier).padding(padding).fillMaxSize().verticalScroll(rememberScrollState())
                .padding(24.dp).semantics { paneTitle = says }, // a screen reader says it whenever it changes
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(24.dp),
        ) {
            val colour = if (problem.isEmpty()) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.error
            Text(says, color = colour, style = MaterialTheme.typography.titleLarge, textAlign = TextAlign.Center)
            when {
                done -> Button(onBack) { Text("Done") }
                problem.isNotEmpty() -> Button(::tryAgain) { Text("Try again") }
                percent > 0 -> LinearProgressIndicator({ percent / 100f }, Modifier.fillMaxWidth())
                else -> CircularProgressIndicator()
            }
        }
    }

    question?.let { asked ->
        fun answer(goOn: Boolean) {
            question = null
            asked.goOn.complete(goOn)
        }
        val names = asked.lost.map { it.name }
        AlertDialog(
            onDismissRequest = { answer(false) },
            modifier = Modifier.semantics { isSensitiveData = true },
            title = { Text("Your computer's vault has less") },
            text = {
                Text(
                    "This phone has something that is missing there, or older there: " + names.take(5).joinToString(", ") +
                        (if (names.size > 5) " and ${names.size - 5} more" else "") + ". If you take the computer's vault, that is gone from this phone.",
                )
            },
            confirmButton = { TextButton({ answer(true) }) { Text("Take it anyway", color = MaterialTheme.colorScheme.error) } },
            dismissButton = { TextButton({ answer(false) }) { Text("Keep this one") } },
        )
    }
}
