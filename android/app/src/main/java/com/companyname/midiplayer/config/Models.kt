package com.companyname.midiplayer.config

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
data class AppConfig(
    @SerialName("SchemaVersion") val schemaVersion: Int = 1,
    @SerialName("Tracks") val tracks: List<TrackOptions> = emptyList(),
    @SerialName("Faders") val faders: List<FaderOptions> = emptyList(),
    @SerialName("MasterFaders") val masterFaders: List<FaderOptions> = emptyList(),
    @SerialName("NoteTriggers") val noteTriggers: List<NoteTriggerOptions> = emptyList(),
    @SerialName("ScrollFaders") val scrollFaders: List<ScrollFaderOptions> = emptyList(),
    @SerialName("ExpandedSections") val expandedSections: Map<String, Boolean> = emptyMap(),
    @SerialName("CardWidth") val cardWidth: Double = 320.0,
    @SerialName("MonitoringEnabled") val monitoringEnabled: Boolean = true,
)

@Serializable
data class ScrollFaderOptions(
    @SerialName("Type") val type: String = "CC",
    @SerialName("Channel") val channel: Int = -1,
    @SerialName("Control") val control: Int = 0,
    @SerialName("TrackId") val trackId: String = "",
    @SerialName("Speed") val speed: Double = 1.0,
)

@Serializable
data class TrackOptions(
    @SerialName("Id") val id: String = "",
    @SerialName("Name") val name: String = "",
    @SerialName("File") val file: String = "",
    @SerialName("Loop") val loop: Boolean = false,
    @SerialName("DefaultVolume") val defaultVolume: Double = 1.0,
)

@Serializable
data class FaderOptions(
    @SerialName("Type") val type: String = "CC",
    @SerialName("Channel") val channel: Int = -1,
    @SerialName("Control") val control: Int = 0,
    @SerialName("TrackId") val trackId: String = "",
    @SerialName("MinVolume") val minVolume: Double = 0.0,
    @SerialName("MaxVolume") val maxVolume: Double = 1.0,
)

@Serializable
data class NoteTriggerOptions(
    @SerialName("Type") val type: String = "Note",
    @SerialName("Channel") val channel: Int = -1,
    @SerialName("Note") val note: Int = 0,
    @SerialName("Control") val control: Int = 0,
    @SerialName("TrackId") val trackId: String = "",
    @SerialName("Action") val action: String = "Toggle",
)
