package hu.pcremote.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedCard
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import hu.pcremote.RemoteViewModel
import hu.pcremote.net.ConnState
import hu.pcremote.net.KeyModifier
import hu.pcremote.net.MAX_TEXT_LENGTH
import hu.pcremote.net.PASTE_TIMEOUT

@Composable
fun KeyboardScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val connected = state is ConnState.Connected
    val settings by viewModel.settings.collectAsState()
    val haptic = rememberHaptic()
    KeepScreenOn()

    val press: (String, Array<out KeyModifier>) -> Unit = { key, mods -> haptic(); viewModel.key(key, *mods) }

    Column(
        modifier = modifier.fillMaxSize().imePadding().padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ControlTopBar(state, onBack)
        SingleChoiceSegmentedButtonRow(Modifier.fillMaxWidth().padding(horizontal = 12.dp)) {
            SegmentedButton(
                selected = settings.keyboardLive, onClick = { viewModel.updateSettings { it.copy(keyboardLive = true) } },
                shape = SegmentedButtonDefaults.itemShape(0, 2)
            ) { Text("Élő") }
            SegmentedButton(
                selected = !settings.keyboardLive, onClick = { viewModel.updateSettings { it.copy(keyboardLive = false) } },
                shape = SegmentedButtonDefaults.itemShape(1, 2)
            ) { Text("Szöveg küldése") }
        }
        if (settings.keyboardLive) LivePane(viewModel, connected) else ComposePane(viewModel, connected, press, haptic)
    }
}

@Composable
private fun ColumnScope.LivePane(viewModel: RemoteViewModel, connected: Boolean) {
    var open by rememberSaveable { mutableStateOf(true) }
    val text by viewModel.liveText.collectAsState()
    var error by remember { mutableStateOf<String?>(null) }

    LaunchedEffect(Unit) {
        viewModel.pcErrors.collect { e -> if (e.code == PASTE_TIMEOUT) error = "Egy változás nem ment át: a PC-n nem történt beillesztés." }
    }

    Column(
        Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = 12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        Text(
            "Gépelj: a szöveg azonnal megjelenik a PC-n, ahol a kurzor áll. A javaslatok, az automatikus javítás és a " +
                "Backspace is átmegy. Kattintás vagy speciális gomb után a javítás új szövegtől indul.",
            style = MaterialTheme.typography.bodyMedium
        )
        OutlinedCard(Modifier.fillMaxWidth().heightIn(min = 56.dp)) {
            Text(
                text.ifEmpty { "…" }, maxLines = 3, style = MaterialTheme.typography.bodyLarge,
                modifier = Modifier.padding(12.dp)
            )
        }
        error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        if (!open) Button(onClick = { open = true; error = null }, enabled = connected, modifier = Modifier.fillMaxWidth()) {
            Text("Billentyűzet megnyitása")
        }
    }
    LiveKeyboard(viewModel, open, { open = it }, enabled = connected, barWhenClosed = true)
}

@Composable
private fun ColumnScope.ComposePane(
    viewModel: RemoteViewModel, connected: Boolean, press: (String, Array<out KeyModifier>) -> Unit, haptic: () -> Unit
) {
    // A beírt szöveg csak memóriában él, nem kerül mentett Activity-állapotba. Ez jelszó esetén fontosabb, mint hogy
    // elforgatás után megmaradjon a félkész szöveg.
    var text by remember { mutableStateOf("") }
    var password by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }
    var lastSent by remember { mutableStateOf("") }

    LaunchedEffect(Unit) {
        viewModel.pcErrors.collect { e ->
            if (e.code == PASTE_TIMEOUT) {
                error = "A szöveg nem ment át: a PC-n nem történt beillesztés."
                if (text.isEmpty()) text = lastSent
            }
        }
    }

    Column(
        Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = 12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        OutlinedTextField(
            value = text,
            onValueChange = { text = limitText(it); error = null },
            label = { Text(if (password) "Jelszó a PC-re" else "Szöveg a PC-re") },
            minLines = if (password) 1 else 3, maxLines = if (password) 1 else 6, singleLine = password,
            visualTransformation = if (password) PasswordVisualTransformation() else VisualTransformation.None,
            keyboardOptions = if (password) KeyboardOptions(keyboardType = KeyboardType.Password, autoCorrectEnabled = false)
                              else KeyboardOptions.Default,
            supportingText = { Text("${text.length}/$MAX_TEXT_LENGTH", modifier = Modifier.fillMaxWidth(), textAlign = TextAlign.End) },
            modifier = Modifier.fillMaxWidth()
        )
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Switch(checked = password, onCheckedChange = { password = it; text = ""; error = null })
            Text("Jelszó (rejtett, javaslatok és vágólap nélkül)", style = MaterialTheme.typography.bodyMedium)
        }
        error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
        Button(
            onClick = {
                haptic()
                if (viewModel.sendText(text, forceType = password)) { lastSent = if (password) "" else text; text = "" }
                else error = "Nem sikerült elküldeni – nincs kapcsolat."
            },
            enabled = connected && text.isNotEmpty(),
            modifier = Modifier.fillMaxWidth()
        ) { Text("Küldés") }
        KeyGrid(connected, press)
    }
}

@Composable
private fun KeyGrid(connected: Boolean, press: (String, Array<out KeyModifier>) -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        KeyRow {
            KeyButton("Esc", connected) { press("ESC", emptyArray()) }
            KeyButton("Tab", connected) { press("TAB", emptyArray()) }
            KeyButton("Enter", connected) { press("ENTER", emptyArray()) }
            KeyButton("⌫", connected) { press("BACKSPACE", emptyArray()) }
            KeyButton("Del", connected) { press("DELETE", emptyArray()) }
        }
        KeyRow {
            KeyButton("←", connected) { press("LEFT", emptyArray()) }
            KeyButton("↑", connected) { press("UP", emptyArray()) }
            KeyButton("↓", connected) { press("DOWN", emptyArray()) }
            KeyButton("→", connected) { press("RIGHT", emptyArray()) }
            KeyButton("Win", connected) { press("WIN", emptyArray()) }
        }
        KeyRow {
            KeyButton("Alt+Tab", connected) { press("TAB", arrayOf(KeyModifier.ALT)) }
            KeyButton("Ctrl+C", connected) { press("C", arrayOf(KeyModifier.CTRL)) }
            KeyButton("Ctrl+V", connected) { press("V", arrayOf(KeyModifier.CTRL)) }
        }
    }
}

// A hosszkorlát feletti részt levágjuk, de ha a vágás egy emoji két UTF-16 fele közé esne, az első felét is elhagyjuk.
private fun limitText(s: String): String {
    if (s.length <= MAX_TEXT_LENGTH) return s
    val cut = s.take(MAX_TEXT_LENGTH)
    return if (cut.last().isHighSurrogate()) cut.dropLast(1) else cut
}

@Composable
private fun KeyRow(content: @Composable RowScope.() -> Unit) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp), content = content)
}

@Composable
private fun RowScope.KeyButton(label: String, enabled: Boolean, onClick: () -> Unit) {
    OutlinedButton(
        onClick = onClick, enabled = enabled,
        contentPadding = PaddingValues(horizontal = 4.dp, vertical = 12.dp),
        modifier = Modifier.weight(1f)
    ) { Text(label, maxLines = 1) }
}
