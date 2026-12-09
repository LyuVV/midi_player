package com.companyname.midiplayer.audio

import android.media.MediaCodec
import android.media.MediaExtractor
import android.media.MediaFormat
import kotlin.math.sqrt

// Decodes audio to PCM with MediaCodec and builds a 200-bar RMS waveform.
object WaveformLoader {
    private const val BARS = 200

    fun load(path: String): FloatArray {
        val totals = FloatArray(BARS)
        val extractor = MediaExtractor()
        var codec: MediaCodec? = null

        try {
            extractor.setDataSource(path)
            var trackIndex = -1
            var format: MediaFormat? = null
            var mime = ""

            for (i in 0 until extractor.trackCount) {
                val candidate = extractor.getTrackFormat(i)
                val candidateMime = candidate.getString(MediaFormat.KEY_MIME) ?: ""
                if (candidateMime.startsWith("audio/")) {
                    trackIndex = i
                    format = candidate
                    mime = candidateMime
                    break
                }
            }
            if (trackIndex < 0 || format == null) return FloatArray(BARS)

            extractor.selectTrack(trackIndex)
            val durationUs = format.getLong(MediaFormat.KEY_DURATION).coerceAtLeast(1L)
            codec = MediaCodec.createDecoderByType(mime)
            codec.configure(format, null, null, 0)
            codec.start()

            val info = MediaCodec.BufferInfo()
            var inputDone = false
            var outputDone = false

            while (!outputDone) {
                if (!inputDone) {
                    val inputIndex = codec.dequeueInputBuffer(10_000)
                    if (inputIndex >= 0) {
                        val input = codec.getInputBuffer(inputIndex)
                        if (input != null) {
                            val size = extractor.readSampleData(input, 0)
                            if (size < 0) {
                                codec.queueInputBuffer(
                                    inputIndex, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM,
                                )
                                inputDone = true
                            } else {
                                codec.queueInputBuffer(inputIndex, 0, size, extractor.sampleTime, 0)
                                extractor.advance()
                            }
                        }
                    }
                }

                when (val outputIndex = codec.dequeueOutputBuffer(info, 10_000)) {
                    in 0..Int.MAX_VALUE -> {
                        if (info.size > 0 && info.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG == 0) {
                            val buffer = codec.getOutputBuffer(outputIndex)
                            if (buffer != null) {
                                buffer.position(info.offset)
                                buffer.limit(info.offset + info.size)

                                var sum = 0.0
                                var count = 0
                                while (buffer.remaining() >= 2) {
                                    val sample = buffer.short.toInt() / 32768.0
                                    sum += sample * sample
                                    count++
                                }
                                if (count > 0) {
                                    val rms = sqrt(sum / count).toFloat()
                                    val bucket = (info.presentationTimeUs.toDouble() / durationUs * BARS)
                                        .toInt().coerceIn(0, BARS - 1)
                                    totals[bucket] = maxOf(totals[bucket], rms)
                                }
                            }
                        }
                        codec.releaseOutputBuffer(outputIndex, false)
                        if (info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0) outputDone = true
                    }
                    MediaCodec.INFO_OUTPUT_FORMAT_CHANGED -> Unit
                    MediaCodec.INFO_TRY_AGAIN_LATER -> Unit
                }
            }
        } catch (e: Exception) {
            android.util.Log.e("WaveformLoader", "Failed to decode $path", e)
        } finally {
            try { codec?.stop() } catch (_: Exception) {}
            try { codec?.release() } catch (_: Exception) {}
            try { extractor.release() } catch (_: Exception) {}
        }

        val max = totals.maxOrNull() ?: 0f
        return if (max <= 0f) FloatArray(BARS) else FloatArray(BARS) { (totals[it] / max).coerceIn(0f, 1f) }
    }
}
