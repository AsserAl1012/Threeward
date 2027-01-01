package io.github.asseral1012.threeward

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.paneTitle
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp

/** Which version this is, and whose work is inside. The licences ask for their texts to go with every copy. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AboutScreen(onBack: () -> Unit) {
    BackHandler(onBack = onBack)
    val context = LocalContext.current
    val lines = remember {
        val version = context.packageManager.getPackageInfo(context.packageName, 0).versionName
        listOf("Version $version", "") + context.assets.open("NOTICES.txt").reader().readLines()
    }
    Scaffold(
        topBar = { TopAppBar(title = { Text("About Threeward") }, navigationIcon = { TextButton(onBack) { Text("Back") } }) },
    ) { padding ->
        LazyColumn(Modifier.padding(padding).semantics { paneTitle = "About Threeward" }, contentPadding = PaddingValues(16.dp)) {
            items(lines) { Text(it, style = MaterialTheme.typography.bodyMedium) }
        }
    }
}
