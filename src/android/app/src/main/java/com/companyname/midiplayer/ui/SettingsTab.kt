package com.companyname.midiplayer.ui

import android.content.Context
import android.net.Uri
import android.provider.OpenableColumns
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts

import androidx.compose.foundation.clickable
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
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.companyname.midiplayer.config.FaderOptions
import com.companyname.midiplayer.config.NoteTriggerOptions
import com.companyname.midiplayer.config.ScrollFaderOptions
import java.io.File
import com.companyname.midiplayer.config.TrackOptions

@Suppress("DEPRECATION")
@Composable
fun SettingsTab(vm: MainViewModel) {
    val config by vm.config.collectAsState()
    val status by vm.settingsStatus.collectAsState()
    val expanded by vm.expandedSections.collectAsState()
    val clipboard = LocalClipboardManager.current
    val trackIds = config.tracks.map { it.id }

    Column(modifier = Modifier.fillMaxSize().padding(10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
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
            item { SectionTitle("Tracks", vm, "Tracks") }
            if (expanded["Tracks"] != false) {
            config.tracks.forEachIndexed { index, track ->
                item(key = "track-${track.id}") {
                    Card(modifier = Modifier.fillMaxWidth()) {
                        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                            Text("Track ${index + 1}")
                            Field("Id", track.id) { vm.updateTrack(track.id) { t -> t.copy(id = it) } }
                            Field("Name", track.name) { vm.updateTrack(track.id) { t -> t.copy(name = it) } }
                            AudioFileField(track.file) { path ->
                                val name = File(path).nameWithoutExtension
                                vm.updateTrack(track.id) { t -> t.copy(file = path, name = name) }
                            }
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
            }

            item { SectionTitle("Faders (track volume)", vm, "Faders", "Faders") }
            if (expanded["Faders"] != false) {
            config.faders.forEachIndexed { index, fader ->
                item(key = "fader-$index") {
                    FaderCard(index, fader, trackIds,
                        onUpdate = { transform -> vm.updateFader(index, transform) },
                        onRemove = { vm.removeFader(index) })
                }
            }
            item { Button(onClick = { vm.addFader() }) { Text("Add fader") } }
            }

            item { SectionTitle("Master faders (all tracks)", vm, "MasterFaders", "MasterFaders") }
            if (expanded["MasterFaders"] != false) {
            config.masterFaders.forEachIndexed { index, fader ->
                item(key = "master-$index") {
                    FaderCard(index, fader, trackIds,
                        onUpdate = { transform -> vm.updateMasterFader(index, transform) },
                        onRemove = { vm.removeMasterFader(index) })
                }
            }
            item { Button(onClick = { vm.addMasterFader() }) { Text("Add master fader") } }
            }

            item { SectionTitle("Note / CC triggers (buttons)", vm, "Triggers", "Triggers") }
            if (expanded["Triggers"] != false) {
            config.noteTriggers.forEachIndexed { index, trigger ->
                item(key = "trigger-$index") {
                    TriggerCard(index, trigger, trackIds,
                        onUpdate = { transform -> vm.updateTrigger(index, transform) },
                        onRemove = { vm.removeTrigger(index) })
                }
            }
            item { Button(onClick = { vm.addTrigger() }) { Text("Add trigger") } }
            }

            item { SectionTitle("Track seek faders", vm, "ScrollFaders", "ScrollFaders") }
            if (expanded["ScrollFaders"] != false) {
            config.scrollFaders.forEachIndexed { index, fader ->
                item(key = "scroll-$index") {
                    ScrollFaderCard(index, fader, trackIds,
                        onUpdate = { transform -> vm.updateScrollFader(index, transform) },
                        onRemove = { vm.removeScrollFader(index) })
                }
            }
            item { Button(onClick = { vm.addScrollFader() }) { Text("Add seek fader") } }
            }
        }
    }
}

@Composable
private fun SectionTitle(
    text: String,
    vm: MainViewModel,
    sectionKey: String,
    learnKey: String? = null,
) {
    val learning by vm.learningSection.collectAsState()
    val expanded by vm.expandedSections.collectAsState()
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        Row(
            modifier = Modifier.weight(1f).clickable { vm.toggleSection(sectionKey) }
                .padding(vertical = 4.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text(if (expanded[sectionKey] != false) "▾" else "▸", color = Color(0xFF9CA3AF), fontSize = 12.sp)
            Text(text, color = Color(0xFFBB86FC), fontSize = 13.sp,
                modifier = Modifier.padding(start = 4.dp))
        }
        if (learnKey != null) {
            Button(onClick = { vm.toggleLearning(learnKey) }, modifier = Modifier.height(28.dp)) {
                Text(if (learning == learnKey) "⏹" else "🎯", fontSize = 11.sp)
            }
        }
    }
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
private fun AudioFileField(current: String, onPicked: (String) -> Unit) {
    val context = LocalContext.current
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.GetContent()) { uri: Uri? ->
        if (uri == null) return@rememberLauncherForActivityResult
        val name = displayName(context, uri) ?: "audio"
        val directory = File(context.filesDir, "audio")
        directory.mkdirs()
        val destination = File(directory, name)
        context.contentResolver.openInputStream(uri)?.use { input ->
            destination.outputStream().use { output -> input.copyTo(output) }
        }
        onPicked(destination.absolutePath)
    }
    Button(onClick = { launcher.launch("audio/*") }, modifier = Modifier.fillMaxWidth()) {
        Text(if (current.length > 28) "…${current.takeLast(28)}" else current.ifEmpty { "Pick audio file" }, fontSize = 11.sp)
    }
}

private fun displayName(context: Context, uri: Uri): String? {
    context.contentResolver.query(uri, null, null, null, null)?.use { cursor ->
        val index = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
        if (index >= 0 && cursor.moveToFirst()) return cursor.getString(index)
    }
    return uri.lastPathSegment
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

@Composable
private fun ScrollFaderCard(
    index: Int,
    fader: ScrollFaderOptions,
    trackIds: List<String>,
    onUpdate: ((ScrollFaderOptions) -> ScrollFaderOptions) -> Unit,
    onRemove: () -> Unit,
) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(modifier = Modifier.padding(10.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Seek fader ${index + 1}", color = Color(0xFFBB86FC), fontSize = 12.sp)
            ChoiceField("Type", listOf("CC", "PitchBend"), fader.type) { selected ->
                onUpdate { it.copy(type = selected) }
            }
            IntField("Channel (0-15, -1 any)", fader.channel) { value ->
                onUpdate { it.copy(channel = value) }
            }
            IntField("CC number", fader.control) { value ->
                onUpdate { it.copy(control = value) }
            }
            ChoiceField("Track", trackIds + "", fader.trackId) { selected ->
                onUpdate { it.copy(trackId = selected) }
            }
            NumberField("Speed", fader.speed) { value ->
                onUpdate { it.copy(speed = value) }
            }
            Button(onClick = onRemove) { Text("Remove seek fader") }
        }
    }
}
