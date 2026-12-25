package hu.pcremote.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.systemGestures
import androidx.compose.foundation.systemGestureExclusion
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.composed
import androidx.compose.ui.geometry.Rect
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import kotlin.math.max

private val MAX_EXCLUSION = 200.dp

private val MIN_SIDE_MARGIN = 16.dp

/**
 * Az Érintőpad és a Légegér képernyőn a rendszer vissza gesztusát szándékosan elnyeljük. Kilépni csak a saját Vissza
 * gombbal lehet, így egy erős széli húzás nem zárja be a vezérlést.
 */
@Composable
fun SwallowSystemBack() {
    BackHandler(enabled = true) { }
}

/**
 * Az alsó, legfeljebb 200 dp magas sávban a szélről induló húzást az alkalmazás kapja meg. A kivétel csak teljes
 * szélességű elemnél ér el a rendszer gesztussávjáig.
 */
fun Modifier.edgeGestureExclusion(band: Dp = MAX_EXCLUSION): Modifier = composed {
    val bandPx = with(LocalDensity.current) { band.coerceAtMost(MAX_EXCLUSION).toPx() }
    systemGestureExclusion { coords ->
        val h = coords.size.height.toFloat()
        Rect(0f, max(0f, h - bandPx), coords.size.width.toFloat(), h)
    }
}

@Composable
fun controlSideMargin(): Dp {
    val density = LocalDensity.current
    val direction = LocalLayoutDirection.current
    val gestures = WindowInsets.systemGestures
    val edge = with(density) {
        max(gestures.getLeft(density, direction), gestures.getRight(density, direction)).toDp()
    }
    return if (edge > MIN_SIDE_MARGIN) edge else MIN_SIDE_MARGIN
}
