package hu.pcremote.ui

import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.isImeVisible
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.TextFieldValue
import androidx.compose.ui.unit.dp
import hu.pcremote.RemoteViewModel
import hu.pcremote.input.LiveTyping
import hu.pcremote.net.KeyModifier

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun LiveKeyboard(
    viewModel: RemoteViewModel, open: Boolean, onOpenChange: (Boolean) -> Unit, enabled: Boolean,
    barWhenClosed: Boolean = false
) {
    val focus = remember { FocusRequester() }
    val keyboard = LocalSoftwareKeyboardController.current
    val haptic = rememberHaptic()
    var field by remember { mutableStateOf(emptyField()) }
    val resets by viewModel.liveResets.collectAsState()

    LaunchedEffect(resets) { field = emptyField() }

    LaunchedEffect(open) {
        if (open) { focus.requestFocus(); keyboard?.show() }
        else { keyboard?.hide(); viewModel.resetLiveTyping() }
    }

    val imeVisible = WindowInsets.isImeVisible
    var seenVisible by remember { mutableStateOf(false) }
    LaunchedEffect(imeVisible, open) {
        if (open && imeVisible) seenVisible = true
        if (open && seenVisible && !imeVisible) { seenVisible = false; onOpenChange(false) }
        if (!open) seenVisible = false
    }

    DisposableEffect(Unit) { onDispose { viewModel.resetLiveTyping() } }

    BasicTextField(
        value = field,
        onValueChange = { v ->
            val normalized = viewModel.onLiveField(v.text)
            // Gépelés közben megtartjuk a billentyűzettől kapott mezőállapotot, hogy a félkész szó összetétele ne
            // vesszen el. Új értéket csak pufferürítéskor vagy eltűnt jelölőnél írunk vissza.
            field = if (normalized == v.text) v.copy(selection = TextRange(v.text.length))
                    else TextFieldValue(normalized, TextRange(normalized.length))
        },
        enabled = enabled,
        keyboardOptions = KeyboardOptions(
            capitalization = KeyboardCapitalization.Sentences, autoCorrectEnabled = true,
            keyboardType = KeyboardType.Text, imeAction = ImeAction.None
        ),
        modifier = Modifier.size(1.dp).alpha(0f).focusRequester(focus)
    )

    if (open || barWhenClosed) SpecialKeyBar(enabled) { key, mods -> haptic(); viewModel.key(key, *mods) }
}

private fun emptyField() = TextFieldValue(LiveTyping.SENTINEL, TextRange(LiveTyping.SENTINEL.length))

@Composable
fun SpecialKeyBar(enabled: Boolean, onKey: (String, Array<out KeyModifier>) -> Unit) {
    val keys = listOf(
        "Esc" to ("ESC" to emptyArray<KeyModifier>()), "Tab" to ("TAB" to emptyArray()),
        "Enter" to ("ENTER" to emptyArray()), "⌫" to ("BACKSPACE" to emptyArray()), "Del" to ("DELETE" to emptyArray()),
        "←" to ("LEFT" to emptyArray()), "↑" to ("UP" to emptyArray()), "↓" to ("DOWN" to emptyArray()),
        "→" to ("RIGHT" to emptyArray()), "Ctrl+C" to ("C" to arrayOf(KeyModifier.CTRL)),
        "Ctrl+V" to ("V" to arrayOf(KeyModifier.CTRL)), "Win" to ("WIN" to emptyArray()),
        "Alt+Tab" to ("TAB" to arrayOf(KeyModifier.ALT))
    )
    Row(
        Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()).padding(horizontal = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(6.dp)
    ) {
        for ((label, k) in keys) {
            OutlinedButton(onClick = { onKey(k.first, k.second) }, enabled = enabled,
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 6.dp)) { Text(label, maxLines = 1) }
        }
    }
}

@Composable
fun KeyboardToggle(open: Boolean, onToggle: () -> Unit) {
    TextButton(onClick = onToggle) { Text(if (open) "⌨ Bezár" else "⌨ Billentyűzet") }
}
