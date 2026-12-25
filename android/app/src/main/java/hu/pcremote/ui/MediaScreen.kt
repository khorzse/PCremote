package hu.pcremote.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import hu.pcremote.RemoteViewModel
import hu.pcremote.net.ConnState
import hu.pcremote.net.MediaAction

@Composable
fun MediaScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val connected = state is ConnState.Connected
    val haptic = rememberHaptic()
    KeepScreenOn()

    val press: (MediaAction) -> Unit = { haptic(); viewModel.media(it) }

    Column(
        modifier = modifier.fillMaxSize().padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        ControlTopBar(state, onBack)
        Column(Modifier.padding(horizontal = 12.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            Text("Lejátszás", style = MaterialTheme.typography.titleMedium)
            ButtonRow {
                BigButton("⏮ Előző", connected) { press(MediaAction.PREV) }
                BigButton("⏯ Lejátszás / Szünet", connected) { press(MediaAction.PLAY_PAUSE) }
                BigButton("⏭ Következő", connected) { press(MediaAction.NEXT) }
            }
            ButtonRow {
                BigButton("⏹ Stop", connected) { press(MediaAction.STOP) }
            }
            Text("Hangerő", style = MaterialTheme.typography.titleMedium)
            ButtonRow {
                BigButton("–", connected) { press(MediaAction.VOL_DOWN) }
                BigButton("Némítás", connected) { press(MediaAction.MUTE) }
                BigButton("+", connected) { press(MediaAction.VOL_UP) }
            }
        }
    }
}
