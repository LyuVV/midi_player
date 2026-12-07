package com.companyname.midiplayer.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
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
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.companyname.midiplayer.BuildConfig

private val tabs = listOf("Tracks", "MIDI Setup", "MIDI Debug", "Settings")

@Composable
fun MainScreen(viewModel: MainViewModel = viewModel()) {
    MidiPlayerTheme {
        var selectedTab by remember { mutableIntStateOf(0) }
        Column(modifier = Modifier.fillMaxSize().background(MaterialTheme.colorScheme.background)) {
            TabRow(selectedTabIndex = selectedTab) {
                tabs.forEachIndexed { index, title ->
                    Tab(
                        selected = selectedTab == index,
                        onClick = { selectedTab = index },
                        text = { Text(title) },
                    )
                }
            }
            if (selectedTab == 1) {
                LaunchedEffect(Unit) {
                    while (true) {
                        viewModel.refreshDevices()
                        kotlinx.coroutines.delay(3000)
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
    val playing by vm.playing.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(16.dp)) {
        LazyColumn(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            items(config.tracks, key = { it.id }) { track ->
                Card(modifier = Modifier.fillMaxWidth()) {
                    Column(modifier = Modifier.padding(12.dp)) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Text(track.name, modifier = Modifier.weight(1f), style = MaterialTheme.typography.titleMedium)
                            Button(onClick = { vm.togglePlay(track.id) }) {
                                Text(if (playing[track.id] == true) "⏸" else "▶")
                            }
                        }
                        Slider(
                            value = (volumes[track.id] ?: track.defaultVolume).toFloat(),
                            onValueChange = { vm.setVolume(track.id, it.toDouble()) },
                            valueRange = 0f..1f,
                        )
                        Text("Volume: ${((volumes[track.id] ?: track.defaultVolume) * 100).toInt()}%")
                    }
                }
            }
        }
        Button(onClick = { vm.stopAll() }, modifier = Modifier.padding(top = 8.dp)) { Text("Stop all") }
    }
}

@Composable
private fun SetupTab(vm: MainViewModel) {
    val devices by vm.devices.collectAsState()
    val selected by vm.selectedDevice.collectAsState()
    val status by vm.status.collectAsState()
    val connected by vm.isConnected.collectAsState()
    val usbCount by vm.usbDeviceCount.collectAsState()
    val packetCount by vm.packetCount.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(status, style = MaterialTheme.typography.bodyMedium)
        Text("USB MIDI devices: $usbCount  |  Raw MIDI packets: $packetCount", style = MaterialTheme.typography.bodySmall)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { vm.refreshDevices() }) { Text("Refresh") }
            if (connected) {
                Button(onClick = { vm.disconnect() }) { Text("Disconnect") }
            } else {
                Button(onClick = { vm.connect() }) { Text("Connect") }
            }
        }
        LazyColumn(verticalArrangement = Arrangement.spacedBy(4.dp)) {
            items(devices) { name ->
                Card(modifier = Modifier.fillMaxWidth().clickable { vm.selectDevice(name) }) {
                    Text(
                        if (name == selected) "● $name" else "  $name",
                        modifier = Modifier.padding(12.dp),
                    )
                }
            }
        }
    }
}

@Suppress("DEPRECATION")
@Composable
private fun DebugTab(vm: MainViewModel) {
    val events by vm.events.collectAsState()
    val clipboard = LocalClipboardManager.current

    Column(modifier = Modifier.fillMaxSize().padding(16.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = { vm.clearLog() }) { Text("🗑") }
            Button(onClick = { clipboard.setText(AnnotatedString(vm.diagnosticsText())) }) { Text("📋") }
            if (BuildConfig.DEBUG) {
                Button(onClick = { vm.injectTestEvents() }) { Text("Test") }
            }
        }
        LazyColumn(modifier = Modifier.fillMaxSize().padding(top = 8.dp)) {
            items(events) { line ->
                Text(line, style = MaterialTheme.typography.bodySmall)
            }
        }
    }
}

@Composable
private fun SettingsTab(vm: MainViewModel) {
    val text by vm.settingsText.collectAsState()
    val status by vm.settingsStatus.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        OutlinedTextField(
            value = text,
            onValueChange = { vm.updateSettingsText(it) },
            modifier = Modifier.fillMaxWidth().weight(1f),
            label = { Text("Profile JSON") },
        )
        Button(onClick = { vm.saveSettings(text) }) { Text("Save and Apply") }
        Text(status)
    }
}
