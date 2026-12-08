# MidiPlayer

MIDI controller player: press a controller button to play an audio track, move a
fader to change its volume. The repository contains a shared C# core, an
Avalonia desktop app for Windows (Linux/macOS planned), and a native Android app.

> The former .NET MAUI app is kept under `src/` as a legacy reference and is no
> longer built by CI. New development happens in `core/`, `desktop/` and
> `android/`.

## Architecture

| Directory | Purpose |
|---|---|
| `src/Core` (referenced as `core` below) | Platform-independent C# library: config models/profiles, MIDI messages and formatter, player controller, audio interface |
| `desktop/` | Avalonia UI, Windows MIDI via DryWetMidi, audio via NAudio/WASAPI |
| `android/` | Native Kotlin + Jetpack Compose app (Google Play / RuStore) |
| `src/` | Legacy MAUI app (frozen) |
| `tools/` | Demo track generator |

The core has no UI dependencies and is unit-tested. Platform apps provide only
adapters: `IMidiInputProvider`, `IAudioTrackPlayer` and `IAppEnvironment`.

## Desktop (Windows)

Requirements: .NET 10 SDK, Windows 10 1809+.

```bash
# Run
dotnet run --project desktop/MidiPlayer.Desktop.csproj -c Debug

# Self-contained ZIP-ready publish
dotnet publish desktop/MidiPlayer.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/windows
```

The published folder is ready to zip and distribute from GitHub Releases; no
installer or store package is required.

Desktop features: track list with play/pause, volume and an RMS waveform
progress bar per track; master fader; MIDI Setup tab with device picker (e.g.
`SMC-Mixer`); MIDI Debug tab with a live text log; and a structured Settings tab
where tracks, faders, master faders, triggers and track-scroll faders can be
added/removed/edited with dropdowns for types and actions (no raw JSON editing
required). Audio files can be picked with the **Browse…** button. Profiles can
be created, switched, deleted, exported to the clipboard and reset to the
shipped defaults. Every Settings section is an expander and its collapsed state
is saved in the profile.

Track seek faders work with rotary encoders: they use the **direction and tick
rate** of CC/Pitch Bend changes, not the absolute value. A base step of 1% of
the track is scaled by the fader's `Speed` (default `1`) and by how fast the
encoder is turned, so slow turns are fine and fast turns jump further. Seeking
works while playing, while paused and before the track has been started —
playback then begins from the scrubbed position. Use `Control` for CC faders and
channel `0-15` (or `-1` for any); invalid channels are normalized on load.

The waveform is draggable: click or drag it to scrub a track with the mouse,
even before playback or while paused. The track list does not highlight items
on click.

In Settings, picking or typing an audio file updates the track path and fills
the Name with the file name without extension; the Name remains editable and
the fields refresh immediately. All tracks show a waveform, including MP3
files, and every configured trigger is shown as its own button on the track.
Each seek fader has a **Learn** button: click it, then move the real encoder —
its CC number and channel are captured automatically.
The Tracks tab shows the last seek result. The MIDI Debug tab has a Test button
that injects synthetic messages for verification without hardware.

## MIDI Debug mode

The Debug tab shows every incoming message as text: timestamp, event type,
channel (1-16), note/CC code and name, value with percentage, raw MIDI bytes and
a hint such as `button pressed` or `fader / knob / slider`. Connection attempts
and failures are logged too.

```text
14:32:05.123  NOTE ON / button   ch 01  note C4 (60)  velocity 100/127 (79%)
                                button pressed  |  raw 90 3C 64
```

Controls: pause (⏸/▶), clear (🗑), copy (📋), auto-scroll. The log keeps the
last 500 lines. Monitoring is passive.

## Android

The native Android app lives in `android/` (Kotlin + Jetpack Compose). It
targets Android 6.0 (API 23)+ and `targetSdk 36`, meets current Google Play
requirements, and uses the same JSON config schema as the desktop app.

```bash
cd android
./gradlew assembleDebug    # debug APK
./gradlew bundleRelease    # unsigned AAB for Google Play / RuStore
```

Requires JDK 21 and Android SDK platform 36. Verification here: debug APK
installed and launched on a real device; release AAB builds successfully. For
Play/RuStore you still need to sign the AAB with your own upload key.

The Tracks tab has master-volume and system-volume sliders (Windows default
output endpoint / Android `STREAM_MUSIC`). Compact track cards flow horizontally
and wrap to the next row; their width is adjustable with the − / ➕ buttons and
is saved in the profile, and each card has a vertical volume slider. The window
title shows the application version. Both platforms use the project icon.

The MIDI Debug monitoring on/off button is also persisted in the profile. All
tabs use the same visual style, and Settings sections share the same width.

The Settings tab is a structured editor: tracks, faders, master faders and
note/CC triggers can be added, removed and edited with dropdowns for types and
actions, so Cyrillic look-alike typos like `СС` instead of `CC` are impossible.
The shipped config is copied from the desktop profile; config values are also
normalized on load. Export copies the JSON to the clipboard, Reset restores
the desktop defaults.

USB MIDI uses `android.media.midi.MidiManager`; BLE MIDI uses GATT with the
standard BLE MIDI service UUID. Bluetooth permissions `BLUETOOTH_CONNECT` and
`BLUETOOTH_SCAN` are requested at startup. Debug builds print detailed
`MidiDebug` lines to logcat (device ports, raw bytes, matched faders/triggers)
and show a **Test** button on the MIDI Debug tab that injects synthetic note/CC/
pitch-bend events — useful for verifying audio and mapping without a controller.
The button is excluded from release builds.

Messages appear only while a MIDI device is connected to the phone. A bonded
Bluetooth device in the list does not mean it is currently connectable. If a
BLE connection fails with `status 133 (0x85)` or times out, the controller is
usually already connected to another host (e.g. USB to a PC) or is not in
MIDI/DAW mode.

## Configuration

`appsettings.json` defines tracks, faders and triggers. The same schema is used
by both apps (`schemaVersion: 1`):

```jsonc
{
  "SchemaVersion": 1,
  "Tracks": [
    {
      "Id": "track1",
      "Name": "Demo Track 1",
      "File": "Audio/demo_track_1.wav",
      "Loop": false,
      "DefaultVolume": 0.8
    }
  ],
  "Faders": [
    { "Type": "PitchBend", "Channel": 0, "TrackId": "track1" }
  ],
  "MasterFaders": [
    { "Type": "PitchBend", "Channel": 3 }
  ],
  "NoteTriggers": [
    { "Type": "CC", "Channel": 0, "Control": 20, "TrackId": "track1", "Action": "Toggle" }
  ]
}
```

Fader `Type` defaults to `CC`; `PitchBend` maps the 14-bit value 0-16383 to the
configured volume range. Triggers support `Play`, `Stop`, `Toggle`, `Hold`.

**Channels are 0-based**: `0` means MIDI channel 1, `-1` means any channel.
The shipped profile is tuned for the SMC-Mixer: CC 7 → track 1, CC 41 → track 2,
Pitch Bend → track 3, CC 20/21/22 → track buttons. If your controller sends
different codes, use the MIDI Debug tab to find them and edit the JSON in the
Settings tab.

Profiles are stored in the app data directory under `profiles/<name>.json`;
`active.txt` selects the active one. Settings can be edited as JSON in the
desktop app, or as a separate Android implementation.

Demo WAV files: `python tools/generate_demo_tracks.py`.

## Tests

```bash
dotnet test tests/MidiPlayer.Tests/MidiPlayer.Tests.csproj -c Release --collect:"XPlat Code Coverage"
```

## License and credits

MIT — see [LICENSE](LICENSE), [CHANGELOG.md](CHANGELOG.md) and
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The application icon and
splash artwork were created by the project author.
