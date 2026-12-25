package hu.pcremote.ui

import android.app.Activity
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.google.mlkit.vision.barcode.common.Barcode
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning
import hu.pcremote.RemoteViewModel
import hu.pcremote.net.ConnState

@Composable
fun PairingScreen(viewModel: RemoteViewModel, modifier: Modifier = Modifier, onBack: (() -> Unit)? = null) {
    val state by viewModel.connState.collectAsState()
    val pairingError by viewModel.pairingError.collectAsState()
    val attempt by viewModel.pairingAttempt.collectAsState()
    val context = LocalContext.current
    val busy = attempt && state is ConnState.Connecting

    if (onBack != null) {
        // Elforgatáskor a képernyő újraépül, de a párosítás nem szakadhat meg. Csak valódi kilépéskor állítjuk vissza
        // az előző PC-t.
        val activity = context as? Activity
        var started by rememberSaveable { mutableStateOf(false) }
        DisposableEffect(Unit) {
            if (!started) { viewModel.startAddPc(); started = true }
            onDispose { if (activity?.isChangingConfigurations != true) viewModel.leaveAddPc() }
        }
        LaunchedEffect(Unit) { viewModel.paired.collect { onBack() } }
    }

    Column(
        modifier = modifier.fillMaxSize().padding(24.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterVertically),
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        if (onBack != null) {
            TextButton(onClick = onBack, modifier = Modifier.align(Alignment.Start)) { Text("‹ Vissza") }
        }
        Text(if (onBack != null) "Új PC párosítása" else "PC távirányító", style = MaterialTheme.typography.headlineMedium)
        Text(
            "A PC tálcaikonján válaszd az „Új eszköz párosítása…” menüpontot, és olvasd be a megjelenő QR-kódot.",
            style = MaterialTheme.typography.bodyLarge
        )
        Button(
            onClick = {
                val options = GmsBarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build()
                GmsBarcodeScanning.getClient(context, options).startScan()
                    .addOnSuccessListener { code -> viewModel.onQrScanned(code.rawValue.orEmpty()) }
                    .addOnFailureListener { e -> viewModel.onPairingError(e.message) }
            },
            enabled = !busy,
            modifier = Modifier.fillMaxWidth().height(56.dp)
        ) { Text("PC párosítása QR-kóddal") }

        if (busy) {
            CircularProgressIndicator()
            Text("Párosítás…")
        }
        val error = pairingError ?: (state as? ConnState.Error)?.message?.takeIf { attempt || onBack == null }
        error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
    }
}
