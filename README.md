# MidiPlayer

Cross-platform (Windows, Android) audio player for MIDI controllers, built with
.NET 10 and .NET MAUI.

Press an on-screen button (or a MIDI note button) to play an audio track, and
move a MIDI fader (Control Change message) to adjust that track's volume.

## Features

- MIDI input via [DryWetMidi](https://github.com/melanchall/drywetmidi)
  (Windows WinMM / Android MIDI API)
- MIDI device picker with hot-plug refresh
- Play / Pause / Stop per track; multiple tracks play simultaneously
- Volume control per track via MIDI faders (CC messages)
- Optional **master fader** (`MasterFaders`) that scales the volume of all tracks at once
- Optional MIDI note triggers that play/stop/toggle tracks
- **Multiple profiles**: named configurations (tracks, faders, triggers) switchable
  at runtime from the Settings tab; stored under the app data directory
  (`profiles/*.json`)
- Track list, volume and configuration are read from `appsettings.json`
  (no hard-coded strings)

## Requirements

- .NET 10 SDK with workloads: `maui-windows`, `android`
- Windows: Windows 10 1809+
- Android: Android 7.0 (API 24)+, MIDI-capable device (USB class-compliant or
  Bluetooth LE MIDI)

## Build

```bash
# Windows
dotnet build -f net10.0-windows10.0.19041.0

# Android (produces a debug APK)
dotnet build -f net10.0-android
```

Run the Windows app:

```bash
dotnet run -f net10.0-windows10.0.19041.0
```

## Configuration

`Resources/Raw/appsettings.json` defines tracks, faders and note triggers:

```jsonc
{
  "Tracks": [
    {
      "Id": "track1",                 // unique track id
      "Name": "Demo Track 1",         // shown in the UI
      "File": "Audio/demo_track_1.wav", // path to the audio file (see below)
      "Loop": false,                  // loop playback
      "DefaultVolume": 0.8            // volume before any fader move (0..1)
    }
  ],
  "Faders": [
    {
      "Type": "PitchBend",  // "CC" (default) or "PitchBend"
      "Channel": 0,      // MIDI channel (0-15); -1 = any channel
      "Control": 7,      // CC number (7 = channel volume); ignored for PitchBend
      "TrackId": "track1",   // which track this fader controls
      "MinVolume": 0.0,  // optional volume range
      "MaxVolume": 1.0
    }
  ],
  "MasterFaders": [
    {
      "Type": "PitchBend",  // controls the overall volume of every track
      "Channel": 3,
      "MinVolume": 0.0,
      "MaxVolume": 1.0
    }
  ],
  "NoteTriggers": [
    {
      "Channel": 0,      // -1 = any channel
      "Note": 60,        // MIDI note number (60 = middle C)
      "TrackId": "track1",
      "Action": "Toggle" // Play | Stop | Toggle
    }
  ]
}
```

Fader `Type` is `"CC"` by default. Use `"PitchBend"` for devices whose sliders
send pitch bend messages (e.g. USB DJ mixers); the 14-bit value (0-16383) is
mapped to volume 0-100%.

The `MasterFaders` section lets one fader control the overall volume of every
track at once.

### Audio files

- **Windows**: the app reads files relative to its output folder (or any
  absolute path). Add your music to `Resources/Raw/Audio/` and rebuild, or drop
  files next to the executable.
- **Android**: files in `Resources/Raw/` are packaged into the APK assets and
  copied to the app cache on first launch. Rebuild the APK after adding files.

### Configuration storage and profiles

The configuration is stored as named profiles under the app data directory
(`FileSystem.AppDataDirectory/profiles/<name>.json`, plus `active.txt` pointing
to the active profile). On first launch the shipped `appsettings.json` is seeded
into the `Default` profile.

Use the **Settings** tab to edit tracks, faders and note triggers, to save
changes (`Save and Apply`), to switch profiles, to create a new profile from the
current edits (`Create`) and to delete a profile (`Delete`). The active profile
file can also be edited manually while the app is closed.

### Demo tracks

`tools/generate_demo_tracks.py` generates the three demo WAV files:

```bash
python tools/generate_demo_tracks.py
```

## How to use

1. Start the app, pick your MIDI device in the dropdown and press **Connect**.
2. Press a track's **Play** button (or send the configured MIDI note).
3. Move the configured MIDI fader — the track volume follows it.

## Project layout

```
Models/                 AppConfig, TrackOptions, FaderOptions, NoteTriggerOptions
Services/               AppConfigLoader, MidiService, PlayerController,
                        IAudioTrackPlayer + factory, TrackPathResolver
Platforms/Windows/      WinRT MediaPlayer implementation
Platforms/Android/      Android.Media.MediaPlayer implementation
ViewModels/             MainPageViewModel, TrackViewModel, RelayCommand
Resources/Raw/          appsettings.json + audio assets
tools/                  demo track generator
```