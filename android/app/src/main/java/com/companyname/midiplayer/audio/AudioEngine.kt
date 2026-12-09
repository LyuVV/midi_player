package com.companyname.midiplayer.audio

import android.content.Context
import android.util.Log
import androidx.media3.common.MediaItem
import androidx.media3.common.Player
import androidx.media3.exoplayer.ExoPlayer
import com.companyname.midiplayer.config.AppConfig
import com.companyname.midiplayer.config.ConfigStore
import java.io.File

class AudioEngine(private val context: Context, private val store: ConfigStore) {
    private val players = mutableMapOf<String, ExoPlayer>()
    private var masterVolume = 1.0
    private val baseVolumes = mutableMapOf<String, Double>()
    private val paths = mutableMapOf<String, String>()
    private val waveforms = mutableMapOf<String, FloatArray>()

    fun configure(config: AppConfig) {
        close()
        config.tracks.forEach { track ->
            runCatching {
                val path = store.resolveAudio(track.file)
                paths[track.id] = path
                val player = ExoPlayer.Builder(context).build()
                player.setMediaItem(MediaItem.fromUri(File(path).toURI().toString()))
                player.repeatMode = if (track.loop) Player.REPEAT_MODE_ONE else Player.REPEAT_MODE_OFF
                baseVolumes[track.id] = track.defaultVolume.coerceIn(0.0, 1.0)
                player.volume = (baseVolumes[track.id]!! * masterVolume).toFloat()
                player.prepare()
                players[track.id] = player
                Log.d(TAG, "loaded ${track.id} from $path")
            }.onFailure { Log.e(TAG, "failed to load ${track.id}", it) }
        }
    }

    fun play(id: String) {
        players[id]?.let { player ->
            if (player.playbackState == Player.STATE_ENDED) player.seekTo(0)
            player.play()
        }
    }

    fun pause(id: String) {
        players[id]?.pause()
    }

    fun stop(id: String) {
        players[id]?.let { player ->
            player.stop()
            player.prepare()
        }
    }

    fun stopAll() = players.keys.toList().forEach { stop(it) }

    fun setVolume(id: String, value: Double) {
        val clamped = value.coerceIn(0.0, 1.0)
        baseVolumes[id] = clamped
        players[id]?.volume = (clamped * masterVolume).toFloat()
    }

    fun setMasterVolume(value: Double) {
        masterVolume = value.coerceIn(0.0, 1.0)
        players.forEach { (id, player) ->
            player.volume = ((baseVolumes[id] ?: 1.0) * masterVolume).toFloat()
        }
    }

    fun setPosition(id: String, positionMs: Long) {
        players[id]?.seekTo(positionMs.coerceIn(0, (players[id]?.duration ?: 0L).coerceAtLeast(0L)))
    }

    fun getDuration(id: String): Long = players[id]?.duration?.coerceAtLeast(0L) ?: 0L

    fun positionMs(id: String): Long = players[id]?.currentPosition?.coerceAtLeast(0L) ?: 0L

    fun getWaveform(id: String): FloatArray =
        waveforms.getOrPut(id) { paths[id]?.let { WaveformLoader.load(it) } ?: FloatArray(200) }

    fun isPlaying(id: String): Boolean = players[id]?.isPlaying ?: false

    fun hasTrack(id: String): Boolean = players.containsKey(id)

    companion object {
        private const val TAG = "MidiDebug"
    }

    fun close() {
        players.values.forEach { it.release() }
        players.clear()
        baseVolumes.clear()
        paths.clear()
        waveforms.clear()
    }
}
