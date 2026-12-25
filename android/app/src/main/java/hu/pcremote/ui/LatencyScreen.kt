package hu.pcremote.ui

import android.content.Context
import android.content.Intent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import hu.pcremote.RemoteViewModel
import hu.pcremote.measure.LatencyMeasurement
import hu.pcremote.measure.LatencyStats
import hu.pcremote.net.ConnState
import java.io.File
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

@Composable
fun LatencyScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val p by viewModel.latency.progress.collectAsState()
    val context = LocalContext.current
    KeepScreenOn()

    var countText by rememberSaveable { mutableStateOf("500") }
    var intervalText by rememberSaveable { mutableStateOf("20") }
    var label by rememberSaveable { mutableStateOf("5GHz") }
    val count = countText.toIntOrNull()?.takeIf { it in MIN_COUNT..MAX_COUNT }
    val interval = intervalText.toLongOrNull()?.takeIf { it in MIN_INTERVAL..MAX_INTERVAL }
    val connected = state is ConnState.Connected

    Column(
        modifier = modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ControlTopBar(state, onBack)
        Column(Modifier.padding(horizontal = 12.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                NumberField("Mintaszám", countText, { countText = it }, !p.running, count == null, Modifier.weight(1f))
                NumberField("Időköz (ms)", intervalText, { intervalText = it }, !p.running, interval == null, Modifier.weight(1f))
            }
            OutlinedTextField(
                value = label, onValueChange = { label = it.take(32) }, enabled = !p.running,
                label = { Text("Címke (például 5GHz)") }, singleLine = true, modifier = Modifier.fillMaxWidth()
            )
            Text("Mintaszám $MIN_COUNT–$MAX_COUNT, időköz $MIN_INTERVAL–$MAX_INTERVAL ms. Mérés előtt: a telefon és a PC egy helyiségben, a többi alkalmazás bezárva.",
                style = MaterialTheme.typography.bodySmall)

            if (p.running) {
                OutlinedButton(onClick = viewModel.latency::stop, modifier = Modifier.fillMaxWidth()) { Text("Leállítás") }
                LinearProgressIndicator(progress = { p.sent / p.total.coerceAtLeast(1).toFloat() }, modifier = Modifier.fillMaxWidth())
                Text("Elküldve: ${p.sent}/${p.total}   Megjött: ${p.received}   Elveszett: ${p.lost}")
            } else {
                Button(
                    onClick = { viewModel.latency.start(count!!, interval!!, LatencyStats.cleanLabel(label)) },
                    enabled = connected && count != null && interval != null,
                    modifier = Modifier.fillMaxWidth()
                ) { Text("Indítás") }
            }

            if (!p.running && p.samples.isNotEmpty()) ResultCard(p, context)
        }
    }
}

@Composable
private fun ResultCard(p: LatencyMeasurement.Progress, context: Context) {
    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Eredmény – ${p.label}", style = MaterialTheme.typography.titleMedium)
            p.stoppedReason?.let { Text("Leállt: $it", color = MaterialTheme.colorScheme.error) }
            val s = p.summary
            if (s == null) {
                Text("Nincs kiértékelhető minta (az első ${LatencyStats.WARMUP} bemelegítés).")
            } else {
                Text("n = ${s.n} (az első ${LatencyStats.WARMUP} bemelegítés nélkül), elveszett: ${s.lost}")
                Text(fmt("Medián: %.2f ms   p95: %.2f ms", s.median, s.p95), style = MaterialTheme.typography.titleMedium)
                Text(fmt("Átlag: %.2f ms   Szórás: %.2f ms", s.mean, s.std))
                Text(fmt("Min.: %.2f ms   Max.: %.2f ms", s.min, s.max))
            }
            Text("Wi-Fi-zár (alacsony késleltetés): ${if (p.wifiLock) "be" else "ki"}", style = MaterialTheme.typography.bodySmall)
            Button(onClick = { shareCsv(context, p) }, modifier = Modifier.fillMaxWidth()) { Text("CSV megosztása") }
        }
    }
}

@Composable
private fun NumberField(label: String, value: String, onChange: (String) -> Unit, enabled: Boolean, error: Boolean, modifier: Modifier) {
    OutlinedTextField(
        value = value, onValueChange = { onChange(it.filter(Char::isDigit).take(5)) }, enabled = enabled, isError = error,
        label = { Text(label) }, singleLine = true, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
        modifier = modifier
    )
}

private fun shareCsv(context: Context, p: LatencyMeasurement.Progress) {
    val dir = File(context.cacheDir, "latency").apply { mkdirs() }
    val name = "meres_${p.label}_" + SimpleDateFormat("yyyyMMdd_HHmmss", Locale.ROOT).format(Date()) + ".csv"
    val file = File(dir, name).apply { writeText(LatencyStats.csv(p.label, p.samples)) }
    val uri = FileProvider.getUriForFile(context, context.packageName + ".share", file)
    val send = Intent(Intent.ACTION_SEND).apply {
        type = "text/csv"
        putExtra(Intent.EXTRA_STREAM, uri)
        putExtra(Intent.EXTRA_SUBJECT, name)
        addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
    }
    context.startActivity(Intent.createChooser(send, "Mérés megosztása"))
}

private fun fmt(pattern: String, vararg args: Double) = String.format(Locale.ROOT, pattern, *args.toTypedArray())

private const val MIN_COUNT = 20
private const val MAX_COUNT = 5000
private const val MIN_INTERVAL = 5L
private const val MAX_INTERVAL = 1000L
