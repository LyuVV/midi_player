package com.companyname.midiplayer.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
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
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.companyname.midiplayer.BuildConfig
import com.companyname.midiplayer.config.NoteTriggerOptions
import kotlinx.coroutines.delay
import kotlin.math.abs
import kotlin.math.sin

private val tabs = listOf("Tracks", "MIDI", "Debug", "Settings")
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
                modifier = Modifier.fillMaxWidth().height(26.dp).background(Color(0xFF11141A)).padding(horizontal = 10.dp),
                horizontalArrangement = Arrangement.End,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text("●", color = if (connected) Ok else Bad, fontSize = 11.sp)
                Text(if (connected) "Connected" else "Not connected", color = TextPrimary, fontSize = 11.sp)
                battery?.let { Text("  $it%", color = TextMuted, fontSize = 11.sp) }
            }

            Box(modifier = Modifier.height(40.dp)) {
                TabRow(selectedTabIndex = selectedTab) {
                    tabs.forEachIndexed { index, title ->
                        Tab(selected = selectedTab == index, onClick = { selectedTab = index },
                            text = { Text(title, color = if (selectedTab == index) Accent else TextMuted, fontSize = 12.sp) })
                    }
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
    val connected by vm.isConnected.collectAsState()
    val waveforms by vm.waveforms.collectAsState()
    val playing by vm.playing.collectAsState()

    LaunchedEffect(Unit) {
        while (true) { vm.refreshPositions(); delay(120) }
    }

    Column(modifier = Modifier.fillMaxSize().padding(8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text("Master", color = TextMuted, fontSize = 11.sp)
            Slider(value = masterVolume.toFloat(), onValueChange = { vm.setMasterVolume(it.toDouble()) },
                valueRange = 0f..1f, modifier = Modifier.weight(1f))
            Text("System", color = TextMuted, fontSize = 11.sp)
            Slider(value = systemVolume.toFloat(), onValueChange = { vm.setSystemVolume(it.toDouble()) },
                valueRange = 0f..1f, modifier = Modifier.weight(1f))
        }

        LazyVerticalGrid(
            columns = GridCells.Adaptive(180.dp),
            modifier = Modifier.weight(1f),
            verticalArrangement = Arrangement.spacedBy(6.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            itemsIndexed(config.tracks, key = { _, track -> track.id }) { index, track ->
                TrackCard(vm, track, index + 1, volumes[track.id] ?: track.defaultVolume,
                    positions[track.id] ?: 0f, waveforms[track.id] ?: FloatArray(0),
                    playing[track.id] == true)
            }
        }

        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(if (connected) "Connected" else "Not connected", color = if (connected) Ok else Bad,
                fontSize = 11.sp, modifier = Modifier.weight(1f))
            Button(onClick = { vm.stopAll() }, modifier = Modifier.height(30.dp)) { Text("Stop all", fontSize = 11.sp) }
        }
    }
}

@Composable
private fun TrackCard(
    vm: MainViewModel,
    track: com.companyname.midiplayer.config.TrackOptions,
    number: Int,
    volume: Double,
    position: Float,
    samples: FloatArray,
    isPlaying: Boolean,
) {
    Card(colors = cardColors()) {
        Column(modifier = Modifier.padding(8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(
                    "$number", color = Accent, fontSize = 12.sp,
                    modifier = Modifier.border(1.dp, Accent).padding(horizontal = 4.dp, vertical = 1.dp),
                )
                Text(track.name, color = TextPrimary, fontSize = 13.sp, modifier = Modifier.weight(1f))
            }
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                Slider(value = volume.toFloat(), onValueChange = { vm.setVolume(track.id, it.toDouble()) },
                    valueRange = 0f..1f, modifier = Modifier.weight(1f))
                val triggers = vm.config.value.noteTriggers.filter { it.trackId == track.id }
                if (triggers.isEmpty()) {
                    TrackActionButton("⏯", active = isPlaying, description = "Play or pause") {
                        vm.togglePlay(track.id)
                    }
                } else {
                    triggers.forEach { trigger -> TriggerButton(vm, trigger) }
                }
            }
            Box(modifier = Modifier.fillMaxWidth().height(28.dp)) {
                Waveform(samples, position, seed = track.id.hashCode())
                Slider(
                    value = position,
                    onValueChange = { vm.seekTrack(track.id, it) },
                    valueRange = 0f..1f,
                    modifier = Modifier.fillMaxSize().graphicsLayer { alpha = 0.01f },
                )
            }
        }
    }
}

@Composable
private fun Waveform(samples: FloatArray, position: Float, seed: Int) {
    Canvas(modifier = Modifier.fillMaxWidth().height(28.dp)) {
        val bars = 48
        val step = size.width / bars
        for (i in 0 until bars) {
            val source = if (samples.isEmpty()) {
                (0.25f + abs(sin((i + seed) * 1.37f)) * 0.75f)
            } else {
                val index = (i.toFloat() / bars * samples.size).toInt().coerceIn(0, samples.size - 1)
                samples[index].coerceIn(0.08f, 1f)
            }
            val height = source * size.height
            drawRect(
                color = if (i.toFloat() / bars <= position) Accent else TextMuted,
                topLeft = Offset(i * step, (size.height - height) / 2),
                size = Size(step * 0.65f, height),
            )
        }
    }
}

@Composable
private fun TrackActionButton(
    label: String,
    active: Boolean = false,
    description: String = label,
    onClick: () -> Unit,
) {
    Button(
        onClick = onClick,
        modifier = Modifier.height(30.dp).semantics { contentDescription = description },
        colors = ButtonDefaults.buttonColors(
            containerColor = if (active) Color(0xFF3B2A5A) else Color(0xFF2A2F3A),
            contentColor = if (active) Accent else TextPrimary,
        ),
        contentPadding = PaddingValues(horizontal = 10.dp, vertical = 2.dp),
        shape = RoundedCornerShape(6.dp),
    ) { Text(label, fontSize = 12.sp) }
}

@Composable
private fun TriggerButton(vm: MainViewModel, trigger: NoteTriggerOptions) {
    val label = triggerLabel(trigger.action)
    if (!trigger.action.equals("Hold", true)) {
        TrackActionButton(label, description = "Trigger $label") {
            vm.triggerDown(trigger)
            vm.triggerUp(trigger)
        }
        return
    }

    Box(
        modifier = Modifier.height(30.dp)
            .background(Color(0xFF2A2F3A), RoundedCornerShape(6.dp))
            .border(1.dp, Color(0xFF4B5563), RoundedCornerShape(6.dp))
            .pointerInput(trigger) {
                detectTapGestures(onPress = {
                    vm.triggerDown(trigger)
                    tryAwaitRelease()
                    vm.triggerUp(trigger)
                })
            }
            .padding(horizontal = 10.dp)
            .semantics { contentDescription = "Hold trigger" },
        contentAlignment = Alignment.Center,
    ) { Text(label, color = Accent, fontSize = 12.sp) }
}

@Composable
private fun SetupTab(vm: MainViewModel) {
    val devices by vm.devices.collectAsState()
    val selected by vm.selectedDevice.collectAsState()
    val status by vm.status.collectAsState()
    val connected by vm.isConnected.collectAsState()
    val deviceInfo by vm.deviceInfo.collectAsState()

    Column(modifier = Modifier.fillMaxSize().padding(8.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Card(colors = cardColors()) {
            Column(modifier = Modifier.padding(8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    Button(onClick = { if (connected) vm.disconnect() else vm.connect() }, modifier = Modifier.height(30.dp)) {
                        Text(if (connected) "Disconnect" else "Connect", fontSize = 11.sp)
                    }
                    Button(onClick = { vm.refreshDevices() }, modifier = Modifier.height(30.dp)) { Text("Refresh", fontSize = 11.sp) }
                }
                Text(status, color = TextMuted, fontSize = 11.sp)
                devices.forEach { name ->
                    Text(if (name == selected) "● $name" else "  $name", color = if (name == selected) Accent else TextPrimary,
                        fontSize = 12.sp, modifier = Modifier.fillMaxWidth().clickable { vm.selectDevice(name) }.padding(4.dp))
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
    val connected by vm.isConnected.collectAsState()
    val packets by vm.packetCount.collectAsState()
    val clipboard = LocalClipboardManager.current

    Column(modifier = Modifier.fillMaxSize().padding(8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            Button(onClick = { vm.setMonitoringEnabled(!monitoring) }, modifier = Modifier.height(30.dp)) {
                Text(if (monitoring) "⏸" else "▶", fontSize = 12.sp)
            }
            Button(onClick = { vm.clearLog() }, modifier = Modifier.height(30.dp)) { Text("🗑", fontSize = 12.sp) }
            Button(onClick = { clipboard.setText(AnnotatedString(vm.diagnosticsText())) }, modifier = Modifier.height(30.dp)) { Text("📋", fontSize = 12.sp) }
            if (BuildConfig.DEBUG) {
                Button(onClick = { vm.injectTestEvents() }, modifier = Modifier.height(30.dp)) { Text("Test", fontSize = 12.sp) }
            }
        }
        Card(colors = CardDefaults.cardColors(containerColor = Color(0xFF11141A), contentColor = TextPrimary),
            modifier = Modifier.weight(1f)) {
            LazyColumn(modifier = Modifier.fillMaxSize().padding(6.dp)) {
                items(events) { line -> Text(line, color = TextPrimary, fontSize = 11.sp) }
            }
        }
        if (connected && packets == 0) {
            Text(
                "No MIDI data received. Check device mode: hold Shift + Left/Right to switch to DAW mode, and disconnect it from the PC.",
                color = Color(0xFFFBBF24), fontSize = 11.sp,
            )
        }
        Text("${events.size} events", color = TextMuted, fontSize = 11.sp)
    }
}
