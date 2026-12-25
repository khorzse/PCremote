package hu.pcremote.ui

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import hu.pcremote.RemoteViewModel
import hu.pcremote.net.ClickAction
import hu.pcremote.net.ConnState
import hu.pcremote.net.MouseButton
import java.util.concurrent.atomic.AtomicBoolean

@Composable
fun AirMouseScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val context = LocalContext.current
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    val airMouse = viewModel.airMouse
    val tuning = rememberAirMouseTuning(airMouse)
    val haptic = rememberHaptic()
    val clutch = remember { AtomicBoolean(false) }
    val sensorManager = remember { context.getSystemService(Context.SENSOR_SERVICE) as SensorManager }
    val gyro = remember { sensorManager.getDefaultSensor(Sensor.TYPE_GYROSCOPE) }

    KeepScreenOn()
    SwallowSystemBack()

    DisposableEffect(lifecycle, gyro) {
        val listener = object : SensorEventListener {
            override fun onSensorChanged(e: SensorEvent) {
                val wx = e.values[0]; val wz = e.values[2]
                tuning.onSample(e.timestamp, wx, wz)
                if (!clutch.get()) return
                val (dx, dy) = airMouse.onGyro(wx, wz, e.timestamp)
                if (dx != 0 || dy != 0) viewModel.move(dx, dy)
            }
            override fun onAccuracyChanged(sensor: Sensor?, accuracy: Int) = Unit
        }
        val observer = LifecycleEventObserver { _, event ->
            when (event) {
                Lifecycle.Event.ON_RESUME -> gyro?.let { sensorManager.registerListener(listener, it, SensorManager.SENSOR_DELAY_GAME) }
                Lifecycle.Event.ON_PAUSE -> { sensorManager.unregisterListener(listener); clutch.set(false); airMouse.release() }
                else -> Unit
            }
        }
        lifecycle.addObserver(observer)
        onDispose {
            lifecycle.removeObserver(observer)
            sensorManager.unregisterListener(listener)
            clutch.set(false)
            airMouse.release()
        }
    }

    var keyboardOpen by rememberSaveable { mutableStateOf(false) }

    Column(
        modifier = modifier.fillMaxSize().imePadding().padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ControlTopBar(state, onBack) { KeyboardToggle(keyboardOpen) { keyboardOpen = !keyboardOpen } }
        val scroll = rememberScrollState()
        Column(
            Modifier.weight(1f).then(if (keyboardOpen) Modifier else Modifier.verticalScroll(scroll))
                .padding(horizontal = 12.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            if (gyro == null) {
                Text("Ezen a telefonon nincs giroszkóp, a légegér nem használható.", color = MaterialTheme.colorScheme.error)
            } else {
                if (!keyboardOpen) Text(
                    "Tartsd a telefont képernyővel felfelé, a tetejét a monitor felé, mint egy tévé-távirányítót.",
                    style = MaterialTheme.typography.bodyMedium
                )
                HoldButton(
                    "Tartsd a mozgatáshoz",
                    if (keyboardOpen) Modifier.fillMaxWidth().weight(1f).heightIn(min = 140.dp)
                    else Modifier.fillMaxWidth().height(220.dp),
                    onPress = { haptic(); airMouse.release(); clutch.set(true) },
                    onRelease = { clutch.set(false); airMouse.release() }
                )
            }
            Row(Modifier.fillMaxWidth().height(72.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                HoldButton(
                    "Bal", Modifier.weight(1f).fillMaxHeight(),
                    onPress = { haptic(); viewModel.click(MouseButton.LEFT, ClickAction.DOWN) },
                    onRelease = { viewModel.click(MouseButton.LEFT, ClickAction.UP) }
                )
                HoldButton(
                    "Jobb", Modifier.weight(1f).fillMaxHeight(),
                    onPress = { haptic(); viewModel.click(MouseButton.RIGHT, ClickAction.DOWN) },
                    onRelease = { viewModel.click(MouseButton.RIGHT, ClickAction.UP) }
                )
            }
            if (gyro != null && !keyboardOpen) AirMouseTuningPanel(tuning, airMouse)
        }

        LiveKeyboard(viewModel, keyboardOpen, { keyboardOpen = it }, enabled = state is ConnState.Connected)
    }
}
