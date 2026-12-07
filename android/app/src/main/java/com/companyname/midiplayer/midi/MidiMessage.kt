package com.companyname.midiplayer.midi

enum class MidiKind { NOTE_OFF, NOTE_ON, CONTROL_CHANGE, PROGRAM_CHANGE, PITCH_BEND }

data class MidiMessage(val kind: MidiKind, val channel: Int, val value1: Int, val value2: Int)

private val noteNames = arrayOf("C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B")

private val controlNames = mapOf(
    0 to "Bank Select", 1 to "Modulation", 7 to "Channel Volume", 10 to "Pan",
    11 to "Expression", 20 to "General Purpose 5", 21 to "General Purpose 6",
    22 to "General Purpose 7", 41 to "Undefined", 64 to "Sustain Pedal",
    91 to "Reverb", 93 to "Chorus", 120 to "All Sound Off", 123 to "All Notes Off",
)

object MidiFormatter {
    fun short(m: MidiMessage): String = when (m.kind) {
        MidiKind.CONTROL_CHANGE -> "CC ${m.value1} ch ${m.channel + 1} val ${m.value2}"
        MidiKind.NOTE_ON -> "NoteOn ${m.value1} ch ${m.channel + 1} vel ${m.value2}"
        MidiKind.NOTE_OFF -> "NoteOff ${m.value1} ch ${m.channel + 1}"
        MidiKind.PROGRAM_CHANGE -> "ProgramChange ${m.value1} ch ${m.channel + 1}"
        MidiKind.PITCH_BEND -> "PitchBend ch ${m.channel + 1} val ${m.value1}"
    }

    fun detailed(m: MidiMessage): String {
        val ch = m.channel + 1
        val d1 = m.value1 and 0x7F
        val d2 = m.value2 and 0x7F
        val (type, detail, hint, status) = when (m.kind) {
            MidiKind.NOTE_ON -> if (m.value2 > 0) {
                arrayOf(
                    "NOTE ON / button",
                    "note ${noteName(m.value1)} (${m.value1})  velocity ${m.value2}/127",
                    "button pressed",
                    "90",
                )
            } else {
                arrayOf(
                    "NOTE OFF / button",
                    "note ${noteName(m.value1)} (${m.value1})  silent note off",
                    "button released",
                    "90",
                )
            }
            MidiKind.NOTE_OFF -> arrayOf(
                "NOTE OFF / button",
                "note ${noteName(m.value1)} (${m.value1})  release velocity ${m.value2}/127",
                "button released",
                "80",
            )
            MidiKind.CONTROL_CHANGE -> arrayOf(
                "CONTROL CHANGE",
                "CC ${m.value1} (${controlNames[m.value1] ?: "undefined"})  value ${m.value2}/127",
                "fader / knob / slider",
                "B0",
            )
            MidiKind.PROGRAM_CHANGE -> arrayOf(
                "PROGRAM CHANGE",
                "program / preset ${m.value1}",
                "patch change",
                "C0",
            )
            MidiKind.PITCH_BEND -> arrayOf(
                "PITCH BEND",
                "14-bit value ${m.value1}/16383",
                "fader / slider (14-bit)",
                "E0",
            )
        }
        val raw = if (m.kind == MidiKind.PROGRAM_CHANGE) {
            "%02X %02X".format(status.toInt(16) or m.channel, d1)
        } else {
            "%02X %02X %02X".format(status.toInt(16) or m.channel, d1, d2)
        }
        return "$type  ch %02d  $detail\n            $hint  |  raw $raw".format(ch)
    }

    private fun noteName(note: Int): String {
        val n = note.coerceIn(0, 127)
        return "${noteNames[n % 12]}${n / 12 - 1}"
    }
}
