package hu.pcremote.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Slider
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import hu.pcremote.PairingState
import hu.pcremote.data.Pairing
import hu.pcremote.RemoteViewModel
import hu.pcremote.data.Settings
import hu.pcremote.net.TextMode
import java.util.Locale

@Composable
fun SettingsScreen(
    viewModel: RemoteViewModel, onBack: () -> Unit, onOpenLatency: () -> Unit, onAddPc: () -> Unit,
    modifier: Modifier = Modifier
) {
    val state by viewModel.connState.collectAsState()
    val s by viewModel.settings.collectAsState()
    val pairing = viewModel.pairingState.collectAsState().value as? PairingState.Paired
    var askForget by remember { mutableStateOf<Pairing?>(null) }

    Column(
        modifier = modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ControlTopBar(state, onBack)
        Column(Modifier.padding(horizontal = 12.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Section("Párosított PC-k") {
                for (pc in pairing?.all.orEmpty()) {
                    val active = pc.fingerprint == pairing?.active?.fingerprint
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text(pcName(pc) + if (active) " (aktív)" else "", style = MaterialTheme.typography.titleMedium)
                            Text(pcAddress(pc))
                        }
                        TextButton(onClick = { askForget = pc }) { Text("Elfelejtés") }
                    }
                }
                OutlinedButton(onClick = onAddPc) { Text("+ Új PC párosítása") }
            }
            Section("Érintőpad") {
                SensitivitySlider("Érzékenység", s.touchpadSensitivity) { v -> viewModel.updateSettings { it.copy(touchpadSensitivity = v) } }
                Text("Görgetési irány", style = MaterialTheme.typography.bodyMedium)
                Choice("Természetes (lefelé húzás = felfelé görgetés)", s.naturalScroll) { viewModel.updateSettings { it.copy(naturalScroll = true) } }
                Choice("Fordított", !s.naturalScroll) { viewModel.updateSettings { it.copy(naturalScroll = false) } }
            }
            Section("Légegér") {
                SensitivitySlider("Érzékenység", s.airMouseSensitivity) { v -> viewModel.updateSettings { it.copy(airMouseSensitivity = v) } }
                Toggle("1€ szűrő (remegéscsillapítás)", s.airMouseFilter) { on -> viewModel.updateSettings { it.copy(airMouseFilter = on) } }
            }
            Section("Szövegküldés") {
                Choice("Beillesztés (gyors, ajánlott)", s.textMode == TextMode.PASTE) { viewModel.updateSettings { it.copy(textMode = TextMode.PASTE) } }
                Choice("Gépelés (jelszóhoz; nem használja a vágólapot)", s.textMode == TextMode.TYPE) { viewModel.updateSettings { it.copy(textMode = TextMode.TYPE) } }
            }
            Section("Hálózat") {
                Toggle("Alacsony késleltetésű Wi-Fi", s.lowLatencyWifi) { on -> viewModel.updateSettings { it.copy(lowLatencyWifi = on) } }
            }
            Section("Mérés") {
                OutlinedButton(onClick = onOpenLatency) { Text("Mérés megnyitása") }
            }
        }
    }

    askForget?.let { pc ->
        AlertDialog(
            onDismissRequest = { askForget = null },
            title = { Text("PC elfelejtése: ${pcName(pc)}") },
            text = { Text("A telefon elfelejti ezt a PC-t; ha újra használni akarod, újra párosítani kell a QR-kóddal.") },
            confirmButton = { TextButton(onClick = { askForget = null; viewModel.forgetPc(pc.fingerprint) }) { Text("Elfelejtés") } },
            dismissButton = { TextButton(onClick = { askForget = null }) { Text("Mégse") } }
        )
    }
}

@Composable
private fun Section(title: String, content: @Composable () -> Unit) {
    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(title, style = MaterialTheme.typography.titleMedium)
            content()
        }
    }
}

@Composable
private fun SensitivitySlider(label: String, value: Float, onChange: (Float) -> Unit) {
    var local by remember(value) { mutableStateOf(value) }
    Text(String.format(Locale.ROOT, "%s: %.1f", label, local), style = MaterialTheme.typography.bodyMedium)
    Slider(
        value = local, onValueChange = { local = it },
        onValueChangeFinished = { onChange((local * 10).let(Math::round) / 10f) },
        valueRange = Settings.MIN_SENSITIVITY..Settings.MAX_SENSITIVITY, steps = 24
    )
}

@Composable
private fun Toggle(label: String, checked: Boolean, onChange: (Boolean) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Text(label, modifier = Modifier.weight(1f))
        Switch(checked = checked, onCheckedChange = onChange)
    }
}

@Composable
private fun Choice(label: String, selected: Boolean, onSelect: () -> Unit) {
    Row(Modifier.fillMaxWidth().selectable(selected = selected, onClick = onSelect), verticalAlignment = Alignment.CenterVertically) {
        RadioButton(selected = selected, onClick = onSelect)
        Text(label)
    }
}
