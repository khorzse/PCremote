package hu.pcremote.ui

import android.content.Intent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import hu.pcremote.input.AirMouse
import hu.pcremote.input.GyroRecorder
import java.io.File
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

class DebugAirMouseTuning : AirMouseTuning {
    var recorder by mutableStateOf<GyroRecorder?>(null)
    var recorded by mutableIntStateOf(0)
    var finishedCsv by mutableStateOf<String?>(null)

    override fun onSample(tNs: Long, wx: Float, wz: Float) {
        val r = recorder ?: return
        if (r.add(tNs, wx, wz)) { recorded = r.count; return }
        if (r.finished) { finishedCsv = r.csv(); recorder = null }
    }
}

@Composable
fun rememberAirMouseTuning(airMouse: AirMouse): AirMouseTuning = remember { DebugAirMouseTuning() }

@Composable
fun AirMouseTuningPanel(tuning: AirMouseTuning, airMouse: AirMouse) {
    val t = tuning as DebugAirMouseTuning
    val context = LocalContext.current
    var open by remember { mutableStateOf(false) }
    val (mc0, b0, _) = airMouse.filterParams
    var minCutoff by remember { mutableFloatStateOf(mc0.toFloat()) }
    var beta by remember { mutableFloatStateOf(b0.toFloat()) }
    var sensitivity by remember { mutableFloatStateOf(airMouse.sensitivity) }
    var filterOn by remember { mutableStateOf(airMouse.useFilter) }

    LaunchedEffect(t.finishedCsv) {
        val csv = t.finishedCsv ?: return@LaunchedEffect
        val dir = File(context.cacheDir, "airmouse").apply { mkdirs() }
        val name = "legeger_" + SimpleDateFormat("yyyyMMdd_HHmmss", Locale.ROOT).format(Date()) + ".csv"
        val file = File(dir, name).apply { writeText(csv) }
        val uri = FileProvider.getUriForFile(context, context.packageName + ".debugfiles", file)
        val send = Intent(Intent.ACTION_SEND).apply {
            type = "text/csv"
            putExtra(Intent.EXTRA_STREAM, uri)
            putExtra(Intent.EXTRA_SUBJECT, name)
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        context.startActivity(Intent.createChooser(send, "Minták megosztása").addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        t.finishedCsv = null
    }

    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            TextButton(onClick = { open = !open }) { Text(if (open) "▾ Hangolás (debug)" else "▸ Hangolás (debug)") }
            if (!open) return@Column

            Row(verticalAlignment = Alignment.CenterVertically) {
                Text("1€ szűrő", modifier = Modifier.weight(1f))
                Switch(checked = filterOn, onCheckedChange = { filterOn = it; airMouse.useFilter = it })
            }
            Labeled("minCutoff: %.2f Hz".format(Locale.ROOT, minCutoff)) {
                Slider(value = minCutoff, onValueChange = {
                    minCutoff = it; airMouse.setFilterParams(it.toDouble(), beta.toDouble())
                }, valueRange = 0.1f..5f)
            }
            Labeled("beta: %.3f".format(Locale.ROOT, beta)) {
                Slider(value = beta, onValueChange = {
                    beta = it; airMouse.setFilterParams(minCutoff.toDouble(), it.toDouble())
                }, valueRange = 0f..2f)
            }
            Labeled("Érzékenység: %.2f (G = %.0f px/rad)".format(Locale.ROOT, sensitivity, AirMouse.GAIN_PX_PER_RAD * sensitivity)) {
                Slider(value = sensitivity, onValueChange = { sensitivity = it; airMouse.sensitivity = it }, valueRange = 0.5f..3f)
            }

            val recording = t.recorder != null
            Button(
                onClick = {
                    t.recorded = 0
                    t.recorder = GyroRecorder(minCutoff.toDouble(), beta.toDouble(), airMouse.filterParams.third, sensitivity, filterOn)
                },
                enabled = !recording,
                modifier = Modifier.fillMaxWidth()
            ) { Text(if (recording) "Rögzítés… ${t.recorded} minta" else "Minták rögzítése (10 s)") }
            Text(
                "A rögzítés a kuplungtól függetlenül fut; a szűrt oszlop a rögzítés indításakor beállított paraméterekkel készül.",
                style = MaterialTheme.typography.bodySmall
            )
        }
    }
}

@Composable
private fun Labeled(label: String, content: @Composable () -> Unit) {
    Column {
        Text(label, style = MaterialTheme.typography.bodyMedium)
        content()
    }
}
