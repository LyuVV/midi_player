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
import androidx.lifecycle.viewmodel.compose.viewModel
import com.companyname.midiplayer.BuildConfig
import com.companyname.midiplayer.config.NoteTriggerOptions
import kotlinx.coroutines.delay

private val tabs = listOf("Tracks", "MIDI Setup", "MIDI Debug", "Settings")
private val CardColor = Color(0xFF161A22)
private val StrokeColor = Color(0xFF333844)

private fun triggerLabel(action: String) = when (action.uppercase()) {
    "PLAY" -> "▶"
    "STOP" -> "■"
    "HOLD" -> "⏸"
    else -> "▶/⏸"
}

@Composable
fun MainScreen(viewModel: MainViewModel = viewModel()) {
    MidiPlayerTheme {
        var selectedTab by remember { mutableIntStateOf(0) }
        val connected by viewModel.isConnected.collectAsState()
        val battery by viewModel.batteryLevel.collectAsState()

        Column(modifier = Modifier.fillMaxSize().background(MaterialTheme.colorScheme.background)) {
            Row(
                modifier = Modifier.fillMaxWidth().background(Color(0xFF11141A)).padding(horizontal = 12.dp, vertical = 6.dp),
                horizontalArrangement = Arrangement.End,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text("●", color = if (connected) Color(0xFF4ADE80) else Color(0xFFF87171))
                Text(if (connected) "Connected" else "Not connected")
                battery?.let { Text("  Battery: $it%", color = Color(0xFF9CA3AF)) }
            }

            TabRow(selectedTabIndex = selectedTab) {
                tabs.forEachIndexed { index, title ->
                    Tab(selected = selectedTab == index, onClick = { selectedTab = index }, text = { Text(title) })
                }
            }

            if (selectedTab == 1) {
                LaunchedEffect(Unit) {
                    while (true) {
                        viewModel.refreshDevices()
                        delay(3000)
                    }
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
        while (true) {
            vm.refreshPositions()
            delay(100)
        }
    }

    Column(modifier = Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text("Tracks", style = MaterialTheme.typography.headlineMedium)

        Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Master volume: ${(masterVolume * 100).toInt()}%", style = MaterialTheme.typography.bodySmall)
            Slider(value = masterVolume.toFloat(), onValueChange = { vm.setMasterVolume(it.toDouble()) }, valueRange = 0f..1f)
            LinearProgressIndicator({ masterVolume.toFloat() }, modifier = Modifier.fillMaxWidth().height(6.dp))
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text("System volume", style = MaterialTheme.typography.bodySmall)
                Slider(
                    value = systemVolume.toFloat(),
                    onValueChange = { vm.setSystemVolume(it.toDouble()) },
                    valueRange = 0f..1f,
                    modifier = Modifier.weight(1f),
                )
            }
        }

        LazyVerticalGrid(
            columns = GridCells.Adaptive(220.dp),
            modifier = Modifier.weight(1f),
            verticalArrangement = Arrangement.spacedBy(8.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            items(config.tracks, key = { it.id }) { track ->
                TrackCard(vm, track, volumes[track.id] ?: track.defaultVolume, positions[track.id] ?: 0f)
            }
        }

        Button(onClick = { vm.stopAll() }) { Text("Stop all") }
    }
}

@Composable
private fun TrackCard(vm: MainViewModel, track: com.companyname.midiplayer.config.TrackOptions, volume: Double, position: Float) {
    Card(colors = CardDefaults.cardColors(containerColor = CardColor)) {
        Column(modifier = Modifier.padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(track.name, modifier = Modifier.weight(1f), style = MaterialTheme.typography.titleMedium)
                Box(modifier = Modifier.size(40.dp, 100.dp)) {
                    Slider(
                        value = volume.toFloat(),
                        onValueChange = { vm.setVolume(track.id, it.toDouble()) },
                        valueRange = 0f..1f,
                        modifier = Modifier.size(100.dp, 40.dp).graphicsLayer { rotationZ = 270f },
                    )
                }
            }
            Text("${(volume * 100).toInt()}%", style = MaterialTheme.typography.bodySmall)
            val triggers = vm.config.value.noteTriggers.filter { it.trackId == track.id }
            if (triggers.isNotEmpty()) {
                Row(horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    triggers.forEach { trigger -> TriggerChip(vm, trigger) }
                }
            }
            LinearProgressIndicator({ position }, modifier = Modifier.fillMaxWidth().height(6.dp))
            Slider(
                value = position,
                onValueChange = { vm.seekTrack(track.id, it) },
                valueRange = 0f..1f,
            )
        }
    }
}

@Composable
private fun TriggerChip(vm: MainViewModel, trigger: NoteTriggerOptions) {
    Button(
        onClick = {},
        modifier = Modifier.pointerInput(trigger) {
            detectTapGestures(onPress = {
                vm.triggerDown(trigger)
                tryAwaitRelease()
                vm.triggerUp(trigger)
            })
        },
    ) { Text(triggerLabel(trigger.action)) }
}

@Composable
private fun SetupTab(vm: MainViewModel) {
    val devices by vm.devices.collectAsState()
    val selected by vm.selectedDevice.collectAsState()
    val status by vm.status.collectAsState()
    val connected by vm.isConnected.collectAsState()
    val usbCount by vm.usbDeviceCount.collectAsState()
    val packetCount by vm.packetCount.collectAsState()
    val deviceInfo by vm.deviceInfo.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text("MIDI Setup", style = MaterialTheme.typography.headlineMedium)
        Card(colors = CardDefaults.cardColors(containerColor = CardColor)) {
            Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Button(onClick = { vm.connect() }, enabled = !connected) { Text(if (connected) "Connected" else "Connect") }
                    Button(onClick = { vm.refreshDevices() }) { Text("Refresh") }
                }
                Text(status, style = MaterialTheme.typography.bodyMedium)
                Text("USB MIDI devices: $usbCount  |  Raw MIDI packets: $packetCount", style = MaterialTheme.typography.bodySmall)
                devices.forEach { name ->
                    Text(
                        if (name == selected) "● $name" else "  $name",
                        modifier = Modifier.fillMaxWidth().clickable { vm.selectDevice(name) }.padding(8.dp),
                        color = if (name == selected) Color(0xFFBB86FC) else Color.White,
                    )
                }
            }
        }
        Card(colors = CardDefaults.cardColors(containerColor = CardColor)) {
            Column(modifier = Modifier.padding(12.dp)) {
                Text("Device information", style = MaterialTheme.typography.titleSmall)
                Text(deviceInfo, style = MaterialTheme.typography.bodySmall)
            }
        }
    }
}

@Suppress("DEPRECATION")
@Composable
private fun DebugTab(vm: MainViewModel) {
    val events by vm.events.collectAsState()
    val monitoring by vm.monitoringEnabled.collectAsState()
    val status by vm.status.collectAsState()
    val clipboard = LocalClipboardManager.current

    Column(modifier = Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Text("MIDI Event Monitor", style = MaterialTheme.typography.headlineMedium)
        Text(status, style = MaterialTheme.typography.bodySmall)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { vm.setMonitoringEnabled(!monitoring) }) { Text(if (monitoring) "⏸" else "▶") }
            Button(onClick = { vm.clearLog() }) { Text("🗑") }
            Button(onClick = { clipboard.setText(AnnotatedString(vm.diagnosticsText())) }) { Text("📋") }
            if (BuildConfig.DEBUG) {
                Button(onClick = { vm.injectTestEvents() }) { Text("Test") }
            }
        }
        Card(
            colors = CardDefaults.cardColors(containerColor = Color(0xFF11141A)),
            modifier = Modifier.weight(1f),
        ) {
            LazyColumn(modifier = Modifier.fillMaxSize().padding(10.dp)) {
                items(events) { line -> Text(line, style = MaterialTheme.typography.bodySmall) }
            }
        }
        Text("Total: ${events.size}", style = MaterialTheme.typography.bodySmall, color = Color(0xFF9CA3AF))
    }
}
