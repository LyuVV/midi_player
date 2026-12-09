package com.companyname.midiplayer.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.Tab
import androidx.compose.material3.TabRow
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.companyname.midiplayer.BuildConfig
import com.companyname.midiplayer.config.NoteTriggerOptions
import kotlinx.coroutines.delay

private val tabs = listOf("Tracks", "MIDI Setup", "MIDI Debug", "Settings")
private val Bg = Color(0xFF0B0E14)
private val CardBg = Color(0xFF1B1F27)
private val TextPrimary = Color(0xFFE5E7EB)
private val TextMuted = Color(0xFF9CA3AF)
private val Accent = Color(0xFFBB86FC)
private val Ok = Color(0xFF4ADE80)
private val Bad = Color(0xFFF87171)

private fun triggerLabel(action: String) = when (action.uppercase()) {
    "PLAY" -> "▶"; "STOP" -> "■"; "HOLD" -> "⏸"; else -> "▶/⏸"
}

@Composable
private fun cardColors() = CardDefaults.cardColors(containerColor = CardBg, contentColor = TextPrimary)

@Composable
fun MainScreen(viewModel: MainViewModel = viewModel()) {
    MidiPlayerTheme {
        var selectedTab by remember { mutableIntStateOf(0) }
        val connected by viewModel.isConnected.collectAsState()
        val battery by viewModel.batteryLevel.collectAsState()

        Column(modifier = Modifier.fillMaxSize().background(Bg)) {
            Row(
                modifier = Modifier.fillMaxWidth().height(28.dp).background(Color(0xFF11141A)).padding(horizontal = 10.dp),
                horizontalArrangement = Arrangement.End,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text("●", color = if (connected) Ok else Bad, fontSize = 12.sp)
                Text(
                    if (connected) "MIDI connected" else "MIDI disconnected",
                    color = TextPrimary, fontSize = 12.sp,
                )
                battery?.let { Text("  $it%", color = TextMuted, fontSize = 12.sp) }
            }

            TabRow(selectedTabIndex = selectedTab) {
                tabs.forEachIndexed { index, title ->
                    Tab(selected = selectedTab == index, onClick = { selectedTab = index },
                        text = { Text(title, color = if (selectedTab == index) Accent else TextMuted, fontSize = 13.sp) })
                }
            }

            if (selectedTab == 1) {
                LaunchedEffect(Unit) {
                    while (true) { viewModel.refreshDevices(); delay(3000) }
                }
            }

            when (selectedTab) {
                0 -> TracksTab(viewModel)
                1 -> SetupTab(viewModel)
                2 -> DebugTab(viewModel)
                3 -> SettingsTab(viewModel)
            }
        }
    }
}

@Composable
private fun TracksTab(vm: MainViewModel) {
    val config by vm.config.collectAsState()
    val volumes by vm.volumes.collectAsState()
    val positions by vm.positions.collectAsState()
    val systemVolume by vm.systemVolume.collectAsState()
    val masterVolume by vm.masterVolume.collectAsState()

    LaunchedEffect(Unit) {
        while (true) { vm.refreshPositions(); delay(120) }
    }

    Column(modifier = Modifier.fillMaxSize().padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text("Tracks", color = TextPrimary, fontSize = 20.sp)
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text("Master", color = TextMuted, fontSize = 12.sp, modifier = Modifier.padding(end = 6.dp))
            Slider(value = masterVolume.toFloat(), onValueChange = { vm.setMasterVolume(it.toDouble()) },
                valueRange = 0f..1f, modifier = Modifier.weight(1f))
            Text("${(masterVolume * 100).toInt()}", color = TextMuted, fontSize = 12.sp)
        }
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text("System", color = TextMuted, fontSize = 12.sp, modifier = Modifier.padding(end = 6.dp))
            Slider(value = systemVolume.toFloat(), onValueChange = { vm.setSystemVolume(it.toDouble()) },
                valueRange = 0f..1f, modifier = Modifier.weight(1f))
        }

        LazyVerticalGrid(
            columns = GridCells.Adaptive(170.dp),
            modifier = Modifier.weight(1f),
            verticalArrangement = Arrangement.spacedBy(6.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            items(config.tracks, key = { it.id }) { track ->
                TrackCard(vm, track, volumes[track.id] ?: track.defaultVolume, positions[track.id] ?: 0f)
            }
        }

        Button(onClick = { vm.stopAll() }, modifier = Modifier.height(34.dp)) { Text("Stop all", fontSize = 12.sp) }
    }
}

@Composable
private fun TrackCard(vm: MainViewModel, track: com.companyname.midiplayer.config.TrackOptions, volume: Double, position: Float) {
    Card(colors = cardColors()) {
        Column(modifier = Modifier.padding(8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(track.name, color = TextPrimary, fontSize = 13.sp, modifier = Modifier.weight(1f))
                Box(modifier = Modifier.size(36.dp, 72.dp)) {
                    Slider(value = volume.toFloat(), onValueChange = { vm.setVolume(track.id, it.toDouble()) },
                        valueRange = 0f..1f, modifier = Modifier.size(72.dp, 36.dp).graphicsLayer { rotationZ = 270f })
                }
            }
            val triggers = vm.config.value.noteTriggers.filter { it.trackId == track.id }
            if (triggers.isNotEmpty()) {
                Row(horizontalArrangement = Arrangement.spacedBy(3.dp)) {
                    triggers.forEach { TriggerChip(vm, it) }
                }
            }
            LinearProgressIndicator({ position }, color = Accent, trackColor = TextMuted,
                modifier = Modifier.fillMaxWidth().height(4.dp))
            Slider(value = position, onValueChange = { vm.seekTrack(track.id, it) },
                valueRange = 0f..1f, modifier = Modifier.height(24.dp))
        }
    }
}

@Composable
private fun TriggerChip(vm: MainViewModel, trigger: NoteTriggerOptions) {
    Button(onClick = {}, modifier = Modifier.height(28.dp).pointerInput(trigger) {
        detectTapGestures(onPress = { vm.triggerDown(trigger); tryAwaitRelease(); vm.triggerUp(trigger) })
    }) { Text(triggerLabel(trigger.action), color = TextPrimary, fontSize = 11.sp) }
}

@Composable
private fun SetupTab(vm: MainViewModel) {
    val devices by vm.devices.collectAsState()
    val selected by vm.selectedDevice.collectAsState()
    val status by vm.status.collectAsState()
    val connected by vm.isConnected.collectAsState()
    val deviceInfo by vm.deviceInfo.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("MIDI Setup", color = TextPrimary, fontSize = 20.sp)
        Card(colors = cardColors()) {
            Column(modifier = Modifier.padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    Button(onClick = { if (connected) vm.disconnect() else vm.connect() }, modifier = Modifier.height(34.dp)) {
                        Text(if (connected) "Disconnect" else "Connect", fontSize = 12.sp)
                    }
                    Button(onClick = { vm.refreshDevices() }, modifier = Modifier.height(34.dp)) { Text("Refresh", fontSize = 12.sp) }
                }
                Text(status, color = TextMuted, fontSize = 12.sp)
                devices.forEach { name ->
                    Text(if (name == selected) "● $name" else "  $name", color = if (name == selected) Accent else TextPrimary,
                        fontSize = 13.sp, modifier = Modifier.fillMaxWidth().clickable { vm.selectDevice(name) }.padding(4.dp))
                }
            }
        }
        Text(deviceInfo.lines().firstOrNull() ?: "", color = TextMuted, fontSize = 11.sp)
    }
}

@Suppress("DEPRECATION")
@Composable
private fun DebugTab(vm: MainViewModel) {
    val events by vm.events.collectAsState()
    val monitoring by vm.monitoringEnabled.collectAsState()
    val clipboard = LocalClipboardManager.current

    Column(modifier = Modifier.fillMaxSize().padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text("MIDI Event Monitor", color = TextPrimary, fontSize = 20.sp)
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            Button(onClick = { vm.setMonitoringEnabled(!monitoring) }, modifier = Modifier.height(32.dp)) {
                Text(if (monitoring) "⏸" else "▶", fontSize = 12.sp)
            }
            Button(onClick = { vm.clearLog() }, modifier = Modifier.height(32.dp)) { Text("🗑", fontSize = 12.sp) }
            Button(onClick = { clipboard.setText(AnnotatedString(vm.diagnosticsText())) }, modifier = Modifier.height(32.dp)) { Text("📋", fontSize = 12.sp) }
            if (BuildConfig.DEBUG) {
                Button(onClick = { vm.injectTestEvents() }, modifier = Modifier.height(32.dp)) { Text("Test", fontSize = 12.sp) }
            }
        }
        Card(colors = CardDefaults.cardColors(containerColor = Color(0xFF11141A), contentColor = TextPrimary),
            modifier = Modifier.weight(1f)) {
            LazyColumn(modifier = Modifier.fillMaxSize().padding(8.dp)) {
                items(events) { line -> Text(line, color = TextPrimary, fontSize = 11.sp) }
            }
        }
        Text("${events.size} events", color = TextMuted, fontSize = 11.sp)
    }
}
