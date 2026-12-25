package hu.pcremote.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import hu.pcremote.RemoteViewModel
import hu.pcremote.input.PresentationTimer
import hu.pcremote.net.ConnState
import hu.pcremote.net.SlideAction

@Composable
fun PresentationScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val timer by viewModel.timerUi.collectAsState()
    val connected = state is ConnState.Connected
    val haptic = rememberHaptic()
    KeepScreenOn()

    val press: (SlideAction) -> Unit = { haptic(); viewModel.slide(it) }

    Column(
        modifier = modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        ControlTopBar(state, onBack)
        Column(Modifier.padding(horizontal = 12.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            ButtonRow {
                BigButton("◀ Vissza", connected, height = 160) { press(SlideAction.PREV) }
                BigButton("Előre ▶", connected, height = 160) { press(SlideAction.NEXT) }
            }
            ButtonRow {
                BigButton("Indítás", connected) { press(SlideAction.START) }
                BigButton("Fekete", connected) { press(SlideAction.BLACK) }
                BigButton("Kilépés", connected) { press(SlideAction.END) }
            }
            TimerCard(
                timer = timer,
                onTarget = viewModel::setTimerTarget,
                onStartPause = { haptic(); if (timer.running) viewModel.pauseTimer() else viewModel.startTimer() },
                onReset = { haptic(); viewModel.resetTimer() }
            )
        }
    }
}

@Composable
private fun TimerCard(timer: hu.pcremote.TimerUi, onTarget: (Int) -> Unit, onStartPause: () -> Unit, onReset: () -> Unit) {
    var minutesText by remember { mutableStateOf(timer.targetMinutes.toString()) }
    LaunchedEffect(timer.started) { if (!timer.started) minutesText = timer.targetMinutes.toString() }

    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Text("Időzítő", style = MaterialTheme.typography.titleMedium)
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                OutlinedTextField(
                    value = minutesText,
                    onValueChange = { s ->
                        minutesText = s.filter(Char::isDigit).take(3)
                        minutesText.toIntOrNull()?.let(onTarget)
                    },
                    enabled = !timer.started,
                    label = { Text("Célidő (perc)") },
                    singleLine = true,
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                    modifier = Modifier.width(140.dp)
                )
                Text(
                    timer.text,
                    fontSize = 48.sp, fontFamily = FontFamily.Monospace,
                    color = if (timer.overtime) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface
                )
            }
            Text(
                "${PresentationTimer.MIN_MINUTES}–${PresentationTimer.MAX_MINUTES} perc; rezgés 1 perccel a vége előtt és a végén.",
                style = MaterialTheme.typography.bodySmall
            )
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Button(onClick = onStartPause, modifier = Modifier.weight(1f)) { Text(if (timer.running) "Szünet" else "Start") }
                OutlinedButton(onClick = onReset, enabled = timer.started, modifier = Modifier.weight(1f)) { Text("Nullázás") }
            }
        }
    }
}
