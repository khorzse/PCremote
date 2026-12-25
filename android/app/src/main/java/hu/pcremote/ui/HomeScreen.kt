package hu.pcremote.ui

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Card
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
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
import hu.pcremote.RemoteViewModel
import hu.pcremote.data.Pairing
import hu.pcremote.net.ConnState
import hu.pcremote.net.MediaAction

enum class HomeTarget { TOUCHPAD, AIR_MOUSE, KEYBOARD, MEDIA, PRESENTATION, SETTINGS, ADD_PC }

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun HomeScreen(viewModel: RemoteViewModel, onOpen: (HomeTarget) -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val connected = state is ConnState.Connected
    val haptic = rememberHaptic()
    val pairing = viewModel.pairingState.collectAsState().value as? PairingState.Paired
    var showPcs by remember { mutableStateOf(false) }
    var confirmSwitch by remember { mutableStateOf<Pairing?>(null) }

    Column(
        modifier = modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text("PC távirányító", style = MaterialTheme.typography.titleLarge, modifier = Modifier.weight(1f))
            TextButton(onClick = { onOpen(HomeTarget.SETTINGS) }) { Text("⚙") }
        }

        Card(Modifier.fillMaxWidth().clickable { showPcs = true }) {
            Row(Modifier.padding(16.dp), verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    pairing?.let { Text(pcName(it.active), style = MaterialTheme.typography.titleMedium) }
                    Text(
                        statusText(state),
                        color = if (state is ConnState.Error) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
                    )
                }
                Text("▾", style = MaterialTheme.typography.titleMedium, modifier = Modifier.padding(horizontal = 8.dp))
                if (state is ConnState.Disconnected || state is ConnState.Error || state is ConnState.Waiting) {
                    OutlinedButton(onClick = viewModel::retryNow) { Text("Újra") }
                }
            }
        }

        ButtonRow {
            BigButton("Érintőpad", true, height = 96) { onOpen(HomeTarget.TOUCHPAD) }
            BigButton("Légegér", true, height = 96) { onOpen(HomeTarget.AIR_MOUSE) }
        }
        ButtonRow {
            BigButton("Billentyűzet", true, height = 96) { onOpen(HomeTarget.KEYBOARD) }
            BigButton("Média", true, height = 96) { onOpen(HomeTarget.MEDIA) }
        }
        ButtonRow {
            BigButton("Prezentáció", true, height = 96) { onOpen(HomeTarget.PRESENTATION) }
        }

        Text("Hangerő", style = MaterialTheme.typography.titleMedium)
        ButtonRow {
            BigButton("–", connected) { haptic(); viewModel.media(MediaAction.VOL_DOWN) }
            BigButton("Némítás", connected) { haptic(); viewModel.media(MediaAction.MUTE) }
            BigButton("+", connected) { haptic(); viewModel.media(MediaAction.VOL_UP) }
        }
    }

    if (showPcs && pairing != null) {
        ModalBottomSheet(onDismissRequest = { showPcs = false }) {
            Column(Modifier.padding(horizontal = 16.dp).padding(bottom = 24.dp)) {
                Text("Párosított PC-k", style = MaterialTheme.typography.titleMedium, modifier = Modifier.padding(bottom = 8.dp))
                for (pc in pairing.all) {
                    val active = pc.fingerprint == pairing.active.fingerprint
                    Row(
                        Modifier.fillMaxWidth().clickable {
                            showPcs = false
                            if (!active) { if (viewModel.isMeasuring) confirmSwitch = pc else viewModel.switchPc(pc.fingerprint) }
                        }.padding(vertical = 12.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(Modifier.weight(1f)) {
                            Text(pcName(pc), style = MaterialTheme.typography.bodyLarge)
                            Text(pcAddress(pc), style = MaterialTheme.typography.bodySmall)
                        }
                        if (active) Text("✓ aktív", color = MaterialTheme.colorScheme.primary)
                    }
                    HorizontalDivider()
                }
                TextButton(onClick = { showPcs = false; onOpen(HomeTarget.ADD_PC) }, modifier = Modifier.padding(top = 8.dp)) {
                    Text("+ Új PC párosítása")
                }
            }
        }
    }

    confirmSwitch?.let { pc ->
        AlertDialog(
            onDismissRequest = { confirmSwitch = null },
            title = { Text("Váltás: ${pcName(pc)}") },
            text = { Text("Fut egy késleltetésmérés; a váltás leállítja. Az eddigi minták megmaradnak.") },
            confirmButton = { TextButton(onClick = { confirmSwitch = null; viewModel.switchPc(pc.fingerprint) }) { Text("Váltás") } },
            dismissButton = { TextButton(onClick = { confirmSwitch = null }) { Text("Mégse") } }
        )
    }
}

internal fun pcName(pc: Pairing): String = pc.agentName.ifBlank { pc.hosts.firstOrNull() ?: "?" }

internal fun pcAddress(pc: Pairing): String = "${pc.hosts.firstOrNull() ?: "?"}:${pc.port}"
