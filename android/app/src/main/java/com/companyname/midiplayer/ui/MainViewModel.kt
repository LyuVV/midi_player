package com.companyname.midiplayer.ui

import android.app.Application
import android.content.Context
import android.media.AudioManager
import android.util.Log
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.companyname.midiplayer.audio.AudioEngine
import com.companyname.midiplayer.config.AppConfig
import com.companyname.midiplayer.config.ConfigStore
import com.companyname.midiplayer.config.FaderOptions
import com.companyname.midiplayer.config.NoteTriggerOptions
import com.companyname.midiplayer.config.TrackOptions
import com.companyname.midiplayer.midi.MidiController
import com.companyname.midiplayer.midi.MidiKind
import com.companyname.midiplayer.midi.MidiMessage
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch

class MainViewModel(application: Application) : AndroidViewModel(application) {
    private val store = ConfigStore(application)
    private val controller = MidiController(application)
    private val audio = AudioEngine(application, store)
    private val audioManager = application.getSystemService(Context.AUDIO_SERVICE) as AudioManager

    private val _config = MutableStateFlow<AppConfig>(AppConfig())
    val config: StateFlow<AppConfig> = _config

    val status: StateFlow<String> = controller.status
    val isConnected: StateFlow<Boolean> = controller.isConnected
    val events: StateFlow<List<String>> = controller.events
    val packetCount: StateFlow<Int> = controller.packetCount
    val deviceInfo: StateFlow<String> = controller.deviceInfo
    val batteryLevel: StateFlow<Int?> = controller.batteryLevel

    private val _devices = MutableStateFlow<List<String>>(emptyList())
    val devices: StateFlow<List<String>> = _devices

    private val _usbDeviceCount = MutableStateFlow(0)
    val usbDeviceCount: StateFlow<Int> = _usbDeviceCount

    private val _selectedDevice = MutableStateFlow<String?>(null)
    val selectedDevice: StateFlow<String?> = _selectedDevice

    private val _volumes = MutableStateFlow<Map<String, Double>>(emptyMap())
    val volumes: StateFlow<Map<String, Double>> = _volumes

    private val _playing = MutableStateFlow<Map<String, Boolean>>(emptyMap())
    val playing: StateFlow<Map<String, Boolean>> = _playing

    private val _settingsText = MutableStateFlow("")
    val settingsText: StateFlow<String> = _settingsText

    private val _settingsStatus = MutableStateFlow("")
    val settingsStatus: StateFlow<String> = _settingsStatus

    private val _systemVolume = MutableStateFlow(
        audioManager.getStreamVolume(AudioManager.STREAM_MUSIC).toDouble() /
            audioManager.getStreamMaxVolume(AudioManager.STREAM_MUSIC).coerceAtLeast(1)
    )
    val systemVolume: StateFlow<Double> = _systemVolume

    fun setSystemVolume(value: Double) {
        val max = audioManager.getStreamMaxVolume(AudioManager.STREAM_MUSIC).coerceAtLeast(1)
        val index = (value.coerceIn(0.0, 1.0) * max).toInt()
        audioManager.setStreamVolume(
            AudioManager.STREAM_MUSIC,
            index,
            AudioManager.FLAG_SHOW_UI,
        )
        _systemVolume.value = index.toDouble() / max
    }

    init {
        applyConfig(runCatching { store.load() }.getOrDefault(AppConfig()))
        refreshDevices()
        viewModelScope.launch {
            controller.incoming.collect { handleMessage(it) }
        }
        viewModelScope.launch {
            controller.status.collect { status ->
                val isError = status.contains("failed", true) ||
                    status.contains("timed out", true) ||
                    status.contains("not connected", true)
                controller.appendEvent(status, isError)
            }
        }
    }

    /** Debug-only helper to verify the whole pipeline without a MIDI controller. */
    fun injectTestEvents() {
        controller.injectTestMessage(MidiMessage(MidiKind.NOTE_ON, 0, 60, 127))
        controller.injectTestMessage(MidiMessage(MidiKind.CONTROL_CHANGE, 0, 7, 110))
        controller.injectTestMessage(MidiMessage(MidiKind.CONTROL_CHANGE, 0, 41, 80))
        controller.injectTestMessage(MidiMessage(MidiKind.PITCH_BEND, 0, 12000, 0))
        controller.injectTestMessage(MidiMessage(MidiKind.NOTE_OFF, 0, 60, 0))
    }

    fun refreshDevices() {
        _usbDeviceCount.value = controller.usbDeviceCount()
        _devices.value = controller.deviceNames()
        if (_selectedDevice.value !in _devices.value) {
            _selectedDevice.value = _devices.value.firstOrNull()
        }
    }

    fun selectDevice(name: String) {
        _selectedDevice.value = name
    }

    fun connect() {
        val name = _selectedDevice.value
        if (name.isNullOrBlank()) {
            _settingsStatus.value = "Select a MIDI device first."
            return
        }
        controller.connect(name)
    }

    fun disconnect() = controller.disconnect()

    fun togglePlay(id: String) {
        if (!controller.isConnected.value) return
        if (audio.isPlaying(id)) audio.pause(id) else audio.play(id)
        refreshPlaying()
    }

    fun setVolume(id: String, value: Double) {
        _volumes.value = _volumes.value + (id to value)
        audio.setVolume(id, value)
    }

    fun stopAll() {
        audio.stopAll()
        refreshPlaying()
    }

    fun clearLog() = controller.clearLog()

    fun diagnosticsText(): String = buildString {
        appendLine("Status: ${status.value} (connected=${isConnected.value})")
        appendLine("USB MIDI devices: ${usbDeviceCount.value}")
        appendLine("Raw MIDI packets: ${packetCount.value}")
        appendLine("Devices: ${devices.value.joinToString(", ")}")
        appendLine("--- events ---")
        append(events.value.takeLast(40).joinToString("\n"))
    }

    fun updateSettingsText(text: String) {
        _settingsText.value = text
    }

    fun saveSettings(text: String = store.serialize(_config.value)) {
        runCatching { store.save(text) }
            .onSuccess { config ->
                applyConfig(config)
                _settingsStatus.value = "Saved and applied."
            }
            .onFailure { _settingsStatus.value = "Save failed: ${it.message}" }
    }

    fun exportConfig(): String = store.serialize(_config.value)

    fun importConfig(text: String) {
        runCatching { store.parse(text) }
            .onSuccess { config ->
                modifyConfig { config }
                _settingsStatus.value = "Imported. Press Save and Apply."
            }
            .onFailure { _settingsStatus.value = "Import failed: ${it.message}" }
    }

    fun resetToDefault() {
        runCatching { store.resetToDefault() }
            .onSuccess { config ->
                applyConfig(config)
                val saved = store.save(exportConfig())
                applyConfig(saved)
                _settingsStatus.value = "Default profile restored."
            }
            .onFailure { _settingsStatus.value = "Reset failed: ${it.message}" }
    }

    private fun modifyConfig(transform: (AppConfig) -> AppConfig) {
        val updated = transform(_config.value)
        _config.value = updated
        _settingsText.value = store.serialize(updated)
    }

    fun updateTrack(id: String, transform: (TrackOptions) -> TrackOptions) =
        modifyConfig { config -> config.copy(tracks = config.tracks.map { if (it.id == id) transform(it) else it }) }

    fun addTrack() {
        val id = "track${_config.value.tracks.size + 1}"
        modifyConfig { config ->
            config.copy(tracks = config.tracks + TrackOptions(id = id, name = id, file = "Audio/$id.wav"))
        }
    }

    fun removeTrack(id: String) = modifyConfig { config ->
        config.copy(
            tracks = config.tracks.filter { it.id != id },
            faders = config.faders.map { if (it.trackId == id) it.copy(trackId = "") else it },
            noteTriggers = config.noteTriggers.map { if (it.trackId == id) it.copy(trackId = "") else it },
        )
    }

    fun updateFader(index: Int, transform: (FaderOptions) -> FaderOptions) =
        modifyConfig { config -> config.copy(faders = config.faders.mapIndexed { i, f -> if (i == index) transform(f) else f }) }

    fun addFader() = modifyConfig { config ->
        config.copy(faders = config.faders + FaderOptions(channel = 0, type = "CC"))
    }

    fun removeFader(index: Int) = modifyConfig { config ->
        config.copy(faders = config.faders.filterIndexed { i, _ -> i != index })
    }

    fun updateMasterFader(index: Int, transform: (FaderOptions) -> FaderOptions) =
        modifyConfig { config -> config.copy(masterFaders = config.masterFaders.mapIndexed { i, f -> if (i == index) transform(f) else f }) }

    fun addMasterFader() = modifyConfig { config ->
        config.copy(masterFaders = config.masterFaders + FaderOptions(channel = 0, type = "PitchBend"))
    }

    fun removeMasterFader(index: Int) = modifyConfig { config ->
        config.copy(masterFaders = config.masterFaders.filterIndexed { i, _ -> i != index })
    }

    fun updateTrigger(index: Int, transform: (NoteTriggerOptions) -> NoteTriggerOptions) =
        modifyConfig { config -> config.copy(noteTriggers = config.noteTriggers.mapIndexed { i, t -> if (i == index) transform(t) else t }) }

    fun addTrigger() = modifyConfig { config ->
        config.copy(noteTriggers = config.noteTriggers + NoteTriggerOptions(channel = 0, note = 60, control = 0))
    }

    fun removeTrigger(index: Int) = modifyConfig { config ->
        config.copy(noteTriggers = config.noteTriggers.filterIndexed { i, _ -> i != index })
    }

    private fun applyConfig(config: AppConfig) {
        _config.value = config
        audio.configure(config)
        _volumes.value = config.tracks.associate { it.id to it.defaultVolume.coerceIn(0.0, 1.0) }
        _playing.value = config.tracks.associate { it.id to false }
        _settingsText.value = store.serialize(config)
    }

    private fun refreshPlaying() {
        _playing.value = _config.value.tracks.associate { it.id to audio.isPlaying(it.id) }
    }

    private fun handleMessage(message: MidiMessage) {
        val config = _config.value
        Log.d(TAG, "handle ${com.companyname.midiplayer.midi.MidiFormatter.short(message)}; faders=${config.faders.size} triggers=${config.noteTriggers.size}")
        when (message.kind) {
            MidiKind.CONTROL_CHANGE -> {
                config.faders
                    .filter { matchesCc(it, message) }
                    .forEach { applyFader(it, message.value2 / 127.0) }
                config.noteTriggers
                    .filter { it.type.equals("CC", true) && matchesChannel(it.channel, message.channel) && it.control == message.value1 }
                    .forEach { trigger(it, message.value2 > 0) }
            }
            MidiKind.PITCH_BEND -> config.faders
                .filter { it.type.equals("PitchBend", true) && matchesChannel(it.channel, message.channel) }
                .forEach { applyFader(it, message.value1 / 16383.0) }
            MidiKind.NOTE_ON -> if (message.value2 > 0) {
                config.noteTriggers
                    .filter { it.type.equals("Note", true) && matchesChannel(it.channel, message.channel) && it.note == message.value1 }
                    .forEach { trigger(it, true) }
            }
            MidiKind.NOTE_OFF -> config.noteTriggers
                .filter { it.type.equals("Note", true) && matchesChannel(it.channel, message.channel) && it.note == message.value1 }
                .forEach { trigger(it, false) }
            MidiKind.PROGRAM_CHANGE -> Unit
        }
    }

    private fun matchesCc(fader: FaderOptions, message: MidiMessage) =
        fader.type.equals("CC", true) &&
            matchesChannel(fader.channel, message.channel) &&
            fader.control == message.value1

    private fun matchesChannel(configured: Int, actual: Int) = configured < 0 || configured == actual

    private fun applyFader(fader: FaderOptions, value: Double) {
        if (fader.trackId.isBlank() || !audio.hasTrack(fader.trackId)) {
            Log.w(TAG, "fader ignored: track='${fader.trackId}' exists=${audio.hasTrack(fader.trackId)}")
            return
        }
        val volume = fader.minVolume + value * (fader.maxVolume - fader.minVolume)
        Log.d(TAG, "fader ${fader.trackId} -> $volume")
        setVolume(fader.trackId, volume)
    }

    private fun trigger(trigger: NoteTriggerOptions, pressed: Boolean) {
        Log.d(TAG, "trigger ${trigger.action} track=${trigger.trackId} pressed=$pressed")
        if (!pressed && !trigger.action.equals("Hold", true)) return
        when (trigger.action.uppercase()) {
            "HOLD" -> if (pressed) audio.play(trigger.trackId) else audio.pause(trigger.trackId)
            "PLAY" -> audio.play(trigger.trackId)
            "STOP" -> audio.stop(trigger.trackId)
            else -> if (audio.isPlaying(trigger.trackId)) audio.pause(trigger.trackId) else audio.play(trigger.trackId)
        }
        refreshPlaying()
    }

    override fun onCleared() {
        audio.close()
        controller.close()
        super.onCleared()
    }

    companion object {
        private const val TAG = "MidiDebug"
    }
}
