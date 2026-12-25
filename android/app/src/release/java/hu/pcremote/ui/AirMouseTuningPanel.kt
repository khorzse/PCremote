package hu.pcremote.ui

import androidx.compose.runtime.Composable
import hu.pcremote.input.AirMouse

@Composable
fun rememberAirMouseTuning(airMouse: AirMouse): AirMouseTuning = AirMouseTuning { _, _, _ -> }

@Composable
fun AirMouseTuningPanel(tuning: AirMouseTuning, airMouse: AirMouse) = Unit
