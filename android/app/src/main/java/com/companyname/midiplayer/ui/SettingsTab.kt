package com.companyname.midiplayer.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.companyname.midiplayer.config.FaderOptions
import com.companyname.midiplayer.config.NoteTriggerOptions
import com.companyname.midiplayer.config.TrackOptions

@Suppress("DEPRECATION")
@Composable
fun SettingsTab(vm: MainViewModel) {
    val config by vm.config.collectAsState()
    val status by vm.settingsStatus.collectAsState()
    val clipboard = LocalClipboardManager.current
    val trackIds = config.tracks.map { it.id }

    Column(modifier = Modifier.fillMaxSize().padding(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("Settings", color = Color(0xFFE5E7EB), fontSize = 20.sp)
        Card(colors = CardDefaults.cardColors(containerColor = Color(0xFF1B1F27), contentColor = Color(0xFFE5E7EB))) {
            Column(modifier = Modifier.padding(8.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                    Button(onClick = { vm.saveSettings() }, modifier = Modifier.height(32.dp)) { Text("Save", fontSize = 12.sp) }
                    Button(onClick = { clipboard.setText(AnnotatedString(vm.exportConfig())) }, modifier = Modifier.height(32.dp)) { Text("Export", fontSize = 12.sp) }
                    Button(onClick = { vm.resetToDefault() }, modifier = Modifier.height(32.dp)) { Text("Reset", fontSize = 12.sp) }
                }
                Text(status, color = Color(0xFF9CA3AF), fontSize = 11.sp)
            }
        }

        LazyColumn(
            modifier = Modifier.weight(1f),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            item { SectionTitle("Tracks") }
            config.tracks.forEachIndexed { index, track ->
                item(key = "track-${track.id}") {
                    Card(modifier = Modifier.fillMaxWidth()) {
                        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                            Text("Track ${index + 1}")
                            Field("Id", track.id) { vm.updateTrack(track.id) { t -> t.copy(id = it) } }
                            Field("Name", track.name) { vm.updateTrack(track.id) { t -> t.copy(name = it) } }
                            Field("Audio file", track.file) { vm.updateTrack(track.id) { t -> t.copy(file = it) } }
                            NumberField("Default volume (0-1)", track.defaultVolume) { value ->
                                vm.updateTrack(track.id) { t -> t.copy(defaultVolume = value) }
                            }
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                Text("Loop", modifier = Modifier.weight(1f))
                                Switch(checked = track.loop, onCheckedChange = { checked ->
                                    vm.updateTrack(track.id) { t -> t.copy(loop = checked) }
                                })
                            }
                            Button(onClick = { vm.removeTrack(track.id) }) { Text("Remove track") }
                        }
                    }
                }
            }
            item { Button(onClick = { vm.addTrack() }) { Text("Add track") } }

            item { SectionTitle("Faders (track volume)") }
            config.faders.forEachIndexed { index, fader ->
                item(key = "fader-$index") {
                    FaderCard(index, fader, trackIds,
                        onUpdate = { transform -> vm.updateFader(index, transform) },
                        onRemove = { vm.removeFader(index) })
                }
            }
            item { Button(onClick = { vm.addFader() }) { Text("Add fader") } }

            item { SectionTitle("Master faders (all tracks)") }
            config.masterFaders.forEachIndexed { index, fader ->
                item(key = "master-$index") {
                    FaderCard(index, fader, trackIds,
                        onUpdate = { transform -> vm.updateMasterFader(index, transform) },
                        onRemove = { vm.removeMasterFader(index) })
                }
            }
            item { Button(onClick = { vm.addMasterFader() }) { Text("Add master fader") } }

            item { SectionTitle("Note / CC triggers (buttons)") }
            config.noteTriggers.forEachIndexed { index, trigger ->
                item(key = "trigger-$index") {
                    TriggerCard(index, trigger, trackIds,
                        onUpdate = { transform -> vm.updateTrigger(index, transform) },
                        onRemove = { vm.removeTrigger(index) })
                }
            }
            item { Button(onClick = { vm.addTrigger() }) { Text("Add trigger") } }
        }
    }
}

@Composable
private fun SectionTitle(text: String) {
    Text(text, color = Color(0xFFBB86FC), fontSize = 13.sp, modifier = Modifier.padding(top = 4.dp))
}

@Composable
private fun Field(label: String, value: String, onChange: (String) -> Unit) {
    OutlinedTextField(
        value = value,
        onValueChange = onChange,
        label = { Text(label) },
        singleLine = true,
        modifier = Modifier.fillMaxWidth(),
    )
}

@Composable
private fun NumberField(label: String, value: Double, onChange: (Double) -> Unit) {
    OutlinedTextField(
        value = value.toString(),
        onValueChange = { onChange(it.toDoubleOrNull() ?: 0.0) },
        label = { Text(label) },
        singleLine = true,
        modifier = Modifier.fillMaxWidth(),
    )
}

@Composable
private fun IntField(label: String, value: Int, onChange: (Int) -> Unit) {
    OutlinedTextField(
        value = value.toString(),
        onValueChange = { onChange(it.toIntOrNull() ?: 0) },
        label = { Text(label) },
        singleLine = true,
        modifier = Modifier.fillMaxWidth(),
    )
}

@Composable
private fun ChoiceField(label: String, options: List<String>, selected: String, onSelect: (String) -> Unit) {
    var expanded by remember { mutableStateOf(false) }
    Box(modifier = Modifier.fillMaxWidth()) {
        OutlinedTextField(
            value = selected,
            onValueChange = {},
            readOnly = true,
            label = { Text(label) },
            trailingIcon = {
                IconButton(onClick = { expanded = true }) { Text("▾") }
            },
            modifier = Modifier.fillMaxWidth(),
        )
        DropdownMenu(expanded = expanded, onDismissRequest = { expanded = false }) {
            options.forEach { option ->
                DropdownMenuItem(
                    text = { Text(option.ifEmpty { "(none)" }) },
                    onClick = { onSelect(option); expanded = false },
                )
            }
        }
    }
}

@Composable
private fun FaderCard(
    index: Int,
    fader: FaderOptions,
    trackIds: List<String>,
    onUpdate: ((FaderOptions) -> FaderOptions) -> Unit,
    onRemove: () -> Unit,
) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Fader ${index + 1}")
            ChoiceField("Type", listOf("CC", "PitchBend"), fader.type) { selected ->
                onUpdate { it.copy(type = selected) }
            }
            IntField("Channel (0-15, -1=any)", fader.channel) { onUpdate { f -> f.copy(channel = it) } }
            IntField("CC number", fader.control) { onUpdate { f -> f.copy(control = it) } }
            ChoiceField("Track", trackIds + "", fader.trackId) { onUpdate { f -> f.copy(trackId = it) } }
            NumberField("Min volume", fader.minVolume) { onUpdate { f -> f.copy(minVolume = it) } }
            NumberField("Max volume", fader.maxVolume) { onUpdate { f -> f.copy(maxVolume = it) } }
            Button(onClick = onRemove) { Text("Remove fader") }
        }
    }
}

@Composable
private fun TriggerCard(
    index: Int,
    trigger: NoteTriggerOptions,
    trackIds: List<String>,
    onUpdate: ((NoteTriggerOptions) -> NoteTriggerOptions) -> Unit,
    onRemove: () -> Unit,
) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Trigger ${index + 1}")
            ChoiceField("Type", listOf("Note", "CC"), trigger.type) { selected ->
                onUpdate { it.copy(type = selected) }
            }
            IntField("Channel (0-15, -1=any)", trigger.channel) { value ->
                onUpdate { t -> t.copy(channel = value) }
            }
            IntField("Note number", trigger.note) { value ->
                onUpdate { t -> t.copy(note = value) }
            }
            IntField("CC number", trigger.control) { value ->
                onUpdate { t -> t.copy(control = value) }
            }
            ChoiceField("Track", trackIds + "", trigger.trackId) { selected ->
                onUpdate { it.copy(trackId = selected) }
            }
            ChoiceField("Action", listOf("Toggle", "Play", "Stop", "Hold"), trigger.action) { selected ->
                onUpdate { it.copy(action = selected) }
            }
            Button(onClick = onRemove) { Text("Remove trigger") }
        }
    }
}
