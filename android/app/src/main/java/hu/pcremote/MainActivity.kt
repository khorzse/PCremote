package hu.pcremote

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Scaffold
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import hu.pcremote.ui.AirMouseScreen
import hu.pcremote.ui.HomeScreen
import hu.pcremote.ui.HomeTarget
import hu.pcremote.ui.KeyboardScreen
import hu.pcremote.ui.LatencyScreen
import hu.pcremote.ui.MediaScreen
import hu.pcremote.ui.PairingScreen
import hu.pcremote.ui.PresentationScreen
import hu.pcremote.ui.SettingsScreen
import hu.pcremote.ui.TouchpadScreen
import hu.pcremote.ui.theme.PcRemoteTheme
import kotlinx.serialization.Serializable

@Serializable data object HomeRoute

@Serializable data object TouchpadRoute

@Serializable data object AirMouseRoute

@Serializable data object KeyboardRoute

@Serializable data object MediaRoute

@Serializable data object PresentationRoute

@Serializable data object SettingsRoute

@Serializable data object LatencyRoute

@Serializable data object PairingRoute

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            PcRemoteTheme {
                val vm: RemoteViewModel = viewModel()
                val pairing by vm.pairingState.collectAsState()
                Scaffold(modifier = Modifier.fillMaxSize()) { innerPadding ->
                    // Ezzel jelezzük a belső elemeknek, hogy a Scaffold már figyelembe vette a rendszersávokat, így a
                    // billentyűzet megjelenésekor nem keletkezik dupla alsó margó.
                    val content = Modifier.padding(innerPadding).consumeWindowInsets(innerPadding)
                    when (pairing) {
                        PairingState.Loading -> Unit
                        PairingState.None -> PairingScreen(vm, content)
                        is PairingState.Paired -> {
                            val nav = rememberNavController()
                            NavHost(nav, startDestination = HomeRoute, modifier = content) {
                                composable<HomeRoute> {
                                    HomeScreen(vm, onOpen = { target ->
                                        when (target) {
                                            HomeTarget.TOUCHPAD -> nav.navigate(TouchpadRoute)
                                            HomeTarget.KEYBOARD -> nav.navigate(KeyboardRoute)
                                            HomeTarget.MEDIA -> nav.navigate(MediaRoute)
                                            HomeTarget.PRESENTATION -> nav.navigate(PresentationRoute)
                                            HomeTarget.AIR_MOUSE -> nav.navigate(AirMouseRoute)
                                            HomeTarget.SETTINGS -> nav.navigate(SettingsRoute)
                                            HomeTarget.ADD_PC -> nav.navigate(PairingRoute)
                                        }
                                    })
                                }
                                composable<TouchpadRoute> { TouchpadScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<AirMouseRoute> { AirMouseScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<KeyboardRoute> { KeyboardScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<MediaRoute> { MediaScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<PresentationRoute> { PresentationScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<SettingsRoute> {
                                    SettingsScreen(
                                        vm, onBack = { nav.popBackStack() }, onOpenLatency = { nav.navigate(LatencyRoute) },
                                        onAddPc = { nav.navigate(PairingRoute) }
                                    )
                                }
                                composable<LatencyRoute> { LatencyScreen(vm, onBack = { nav.popBackStack() }) }
                                composable<PairingRoute> { PairingScreen(vm, onBack = { nav.popBackStack() }) }
                            }
                        }
                    }
                }
            }
        }
    }
}
