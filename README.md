# MidiPlayer

Cross-platform (Windows, Android) audio player for MIDI controllers, built with
.NET 10 and .NET MAUI.

Press an on-screen button (or a MIDI note button) to play an audio track, and
move a MIDI fader (Control Change or Pitch Bend message) to adjust that track's
volume. Several tracks can play at the same time.

## Features

- MIDI input on Windows (WinMM via [DryWetMidi](https://github.com/melanchall/drywetmidi))
  and Android (USB class-compliant MIDI and BLE MIDI)
- MIDI device picker with hot-plug refresh
- Play / Pause / Stop per track, plus on-screen track list
- Per-track volume faders and an optional master fader
- MIDI note or CC triggers with `Play`, `Stop`, `Toggle` and `Hold` actions
- Multiple named profiles (tracks, faders, triggers) switchable at runtime
- **MIDI Debug tab** — a live, human-readable log of incoming MIDI messages
- Configuration in `appsettings.json`; no hard-coded MIDI mappings

## MIDI Debug mode

Open the **MIDI Debug** tab, connect a device on the **MIDI Setup** tab, and
press buttons / move faders. Every message is logged with:

- timestamp, message type and MIDI channel (1-16)
- note names and numbers, CC numbers and common CC names, program numbers
- raw value (0-127, or the full 14-bit value for Pitch Bend) and percentage
- raw MIDI bytes (for example `B0 07 64`) and a hint such as
  `button pressed`, `fader / knob / slider` or `switch / pedal (on/off)`

Example entry:

```text
14:32:05.123  NOTE ON / button   ch 01  note C4 (60)  velocity 100/127 (79%)
                                button pressed  |  raw 90 3C 64
14:32:06.500  CONTROL CHANGE     ch 01  CC 7 (Channel Volume)  value 64/127 (50%)
                                fader / knob / slider  |  raw B0 07 40
```

The log keeps the last 500 lines and provides pause (⏸️/▶️), clear (🗑️),
copy to clipboard (📋) and auto-scroll controls. Connection attempts and
failures (including Android BLE GATT status) are shown in the log as well.
Monitoring is passive — it does not change playback.

If a BLE connection fails with `status 133 (0x85)`, the controller is usually
already connected to another host (for example over USB to a PC) or is not in
its MIDI/BLE mode. Disconnect it from the PC, enable MIDI/DAW mode on the
controller, remove and re-pair the Bluetooth bond if needed, then connect again
from the **MIDI Setup** tab. Messages appear in the debug log only while the
device is connected.

## Requirements

- .NET 10 SDK with the `maui-windows` and `android` workloads
- Windows 10 version 1809 (build 17763) or newer
- Android 6.0 (API 23) or newer with a MIDI-capable device (USB or BLE MIDI)

## Build and test

```bash
# Windows
dotnet build src/MidiPlayer.csproj -f net10.0-windows10.0.19041.0 -c Debug
dotnet run --project src/MidiPlayer.csproj -f net10.0-windows10.0.19041.0

# Android (debug APK)
dotnet build src/MidiPlayer.csproj -f net10.0-android -c Debug

# Unit tests with coverage
dotnet test tests/MidiPlayer.Tests/MidiPlayer.Tests.csproj --collect:"XPlat Code Coverage"
```

CI builds both targets on every push to `main` and on pull requests; tagging a
commit with `v*` creates a GitHub Release with the Windows ZIP and Android APK.

## Configuration

`src/Resources/Raw/appsettings.json` defines tracks, faders and triggers:

```jsonc
{
  "Tracks": [
    {
      "Id": "track1",                   // unique track id
      "Name": "Demo Track 1",           // shown in the UI
      "File": "Audio/demo_track_1.wav", // path to the audio file (see below)
      "Loop": false,                    // loop playback
      "DefaultVolume": 0.8              // volume before any fader move (0..1)
    }
  ],
  "Faders": [
    {
      "Type": "PitchBend",  // "CC" (default) or "PitchBend"
      "Channel": 0,         // MIDI channel 0-15; -1 = any channel
      "Control": 7,         // CC number (7 = channel volume); ignored for PitchBend
      "TrackId": "track1",  // which track this fader controls
      "MinVolume": 0.0,     // optional volume range
      "MaxVolume": 1.0
    }
  ],
  "MasterFaders": [
    { "Type": "PitchBend", "Channel": 3, "MinVolume": 0.0, "MaxVolume": 1.0 }
  ],
  "NoteTriggers": [
    {
      "Type": "Note",   // "Note" (default) or "CC"
      "Channel": 0,     // 0-15; -1 = any channel
      "Note": 60,       // note number (60 = middle C); use "Control" for CC
      "TrackId": "track1",
      "Action": "Toggle" // Play | Stop | Toggle | Hold
    }
  ]
}
```

Fader `Type` defaults to `"CC"`. Use `"PitchBend"` for devices whose sliders
send pitch bend messages (e.g. USB DJ mixers); the 14-bit value (0-16383) is
mapped to the configured volume range. `MasterFaders` scale every track at once.

### Audio files

- **Windows**: paths are relative to the app output folder, or absolute. Add
  files to `src/Resources/Raw/Audio/` and rebuild, or drop them next to the
  executable.
- **Android**: files under `Resources/Raw/` are packaged into the APK and
  copied to the app cache on first launch; rebuild the APK after adding files.
  Audio files can also be picked from the **Settings** tab.

### Profiles

On first launch, the shipped configuration is seeded into the `Default`
profile under `FileSystem.AppDataDirectory/profiles/`. Use the **Settings** tab
to edit tracks, faders and triggers, save with `Save and Apply`, switch
profiles, create a new profile from the current edits, or delete a profile.
The active profile is recorded in `profiles/active.txt`.

### Demo tracks

```bash
python tools/generate_demo_tracks.py
```

## Project layout

```text
src/Core/               Platform-independent MIDI message model and formatter
src/Models/             AppConfig and options classes
src/Services/           AppConfigLoader, MidiService, PlayerController, audio
                        and MIDI provider abstractions
src/Platforms/Windows/  WinMM (DryWetMidi) and WinUI MediaPlayer
src/Platforms/Android/  Android MIDI (USB/BLE) and MediaPlayer
src/ViewModels/         Main, Settings and MIDI Debug view models
src/Resources/Raw/      appsettings.json and audio assets
tests/                  xUnit tests for the MIDI message formatter
tools/                  Demo track generator
```

## License and credits

MIT — see [LICENSE](LICENSE). Third-party notices and bundled font licenses
are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

The application icon and splash artwork were created by the project author.
