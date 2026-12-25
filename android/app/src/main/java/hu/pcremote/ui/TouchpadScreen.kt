package hu.pcremote.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.input.pointer.PointerInputScope
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.dp
import hu.pcremote.RemoteViewModel
import hu.pcremote.input.Touch
import hu.pcremote.input.TouchpadAction
import hu.pcremote.input.TouchpadMapper
import hu.pcremote.net.ClickAction
import hu.pcremote.net.ConnState
import hu.pcremote.net.MouseButton

private val TAP_SLOP = 10.dp

private val SCROLL_STEP = 40.dp

@Composable
fun TouchpadScreen(viewModel: RemoteViewModel, onBack: () -> Unit, modifier: Modifier = Modifier) {
    val state by viewModel.connState.collectAsState()
    val density = LocalDensity.current
    val mapper = remember(density) {
        with(density) { TouchpadMapper(tapSlopPx = TAP_SLOP.toPx(), scrollStepPx = SCROLL_STEP.toPx()) }
    }
    val settings by viewModel.settings.collectAsState()
    mapper.sensitivity = settings.touchpadSensitivity
    mapper.naturalScroll = settings.naturalScroll

    KeepScreenOn()
    val haptic = rememberHaptic()

    SwallowSystemBack()
    val sideMargin = controlSideMargin()
    var keyboardOpen by rememberSaveable { mutableStateOf(false) }

    Column(
        modifier = modifier.fillMaxSize().imePadding().padding(vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        ControlTopBar(state, onBack) { KeyboardToggle(keyboardOpen) { keyboardOpen = !keyboardOpen } }

        Box(
            modifier = Modifier
                .weight(1f)
                .fillMaxWidth()
                .edgeGestureExclusion()
                .padding(horizontal = sideMargin)
        ) {
            Box(
                modifier = Modifier
                    .fillMaxSize()
                    .clip(RoundedCornerShape(16.dp))
                    .background(MaterialTheme.colorScheme.surfaceVariant)
                    .pointerInput(mapper) {
                        touchpadGestures(mapper) { action ->
                            when (action) {
                                is TouchpadAction.Move -> viewModel.move(action.dx, action.dy)
                                TouchpadAction.LeftClick -> { haptic(); viewModel.click(MouseButton.LEFT, ClickAction.CLICK) }
                                TouchpadAction.RightClick -> { haptic(); viewModel.click(MouseButton.RIGHT, ClickAction.CLICK) }
                                is TouchpadAction.Scroll -> viewModel.scroll(action.notches)
                            }
                        }
                    },
                contentAlignment = Alignment.Center
            ) {
                Text("Érintőpad", color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }

        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp).height(72.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp)
        ) {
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

        LiveKeyboard(viewModel, keyboardOpen, { keyboardOpen = it }, enabled = state is ConnState.Connected)
    }
}

private suspend fun PointerInputScope.touchpadGestures(
    mapper: TouchpadMapper,
    onAction: (TouchpadAction) -> Unit
) = awaitPointerEventScope {
    while (true) {
        val event = awaitPointerEvent()
        val touches = event.changes.filter { it.pressed }.map { Touch(it.id.value, it.position.x, it.position.y) }
        val t = event.changes.maxOf { it.uptimeMillis }
        event.changes.forEach { it.consume() }
        mapper.onEvent(touches, t).forEach(onAction)
    }
}
