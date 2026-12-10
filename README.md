# MidiPlayer

Cross-platform MIDI controller player: press a controller button to play an
audio track, move a fader to change its volume, use an encoder to scrub through
a track. Built as a shared C# core plus a Windows desktop app and a native
Android app.

## Repository layout

| Path | Purpose |
|---|---|
| `src/core/` | Platform-independent .NET 10 library: config models, profiles, MIDI messages/formatter, player controller, audio interface |
| `src/desktop/` | Avalonia UI for Windows (Linux/macOS can be added later) |
| `src/android/` | Native Kotlin + Jetpack Compose app for Google Play / RuStore |
| `shared/` | Default `appsettings.json`, demo audio and source icon |
| `test/` | xUnit tests for the core |
| `src/tools/` | Demo audio generator |

The core has no UI dependencies. Platform apps provide only adapters:
`IMidiInputProvider`, `IAudioTrackPlayer` and `IAppEnvironment`.

## Build and run

```bash
# Unit tests
dotnet test test/MidiPlayer.Tests/MidiPlayer.Tests.csproj -c Release

# Windows (self-contained, ZIP-ready)
dotnet publish src/desktop/MidiPlayer.Desktop.csproj -c Release -r win-x64 \
  --self-contained true -o artifacts/windows

# Android (JDK 21, Android SDK platform 36)
cd src/android
./gradlew assembleDebug    # debug APK
./gradlew bundleRelease    # unsigned AAB; sign with your own key for stores
```

CI runs tests, publishes the Windows build and builds the Android AAB. Tagging a
commit with `v*` creates a GitHub Release with both artifacts.

## Features

- MIDI device picker with hot-plug refresh and a connection-status indicator.
- Live MIDI Debug log: event type, channel, note/CC code and name, value,
  raw bytes and a human-readable hint. A **Test** button injects synthetic
  events without hardware (debug builds only).
- Per-track volume faders and a master fader; system volume slider.
- Note/CC triggers with `Play`, `Stop`, `Toggle` and `Hold` actions.
- Encoder-based track seeking: direction and tick rate drive a small relative
  step, scaled by a per-fader `Speed`. Seeking works while playing, paused or
  before first playback.
- RMS waveform per track with a draggable seek overlay (MP3 supported).
- Structured Settings for tracks, faders, master faders, triggers and seek
  faders, including a Learn button that captures the real encoder's CC/channel.
  Sections are collapsible, and their state is saved in the profile.
- Profiles stored under the app data directory (`profiles/*.json`, `active.txt`).

## Configuration

`shared/appsettings.json` is the default profile, seeded into both apps on first
launch. The same schema is used everywhere:

```jsonc
{
  "SchemaVersion": 1,
  "Tracks": [
    { "Id": "track1", "Name": "Demo Track 1", "File": "Audio/demo_track_1.wav",
      "Loop": false, "DefaultVolume": 0.8 }
  ],
  "Faders": [
    { "Type": "CC", "Channel": 0, "Control": 7, "TrackId": "track1" }
  ],
  "MasterFaders": [],
  "NoteTriggers": [
    { "Type": "CC", "Channel": 0, "Control": 20, "TrackId": "track1", "Action": "Toggle" }
  ],
  "ScrollFaders": [],
  "ExpandedSections": { "Tracks": true },
  "CardWidth": 320
}
```

Channels are **0-based** (`0` = MIDI channel 1, `-1` = any); invalid values are
normalized on load. Cyrillic look-alike characters in `Type`/`Action` (e.g. `СС`)
are normalized to Latin as well.

BLE MIDI uses the standard BLE MIDI service UUID. If a BLE connection fails with
`status 133` or times out, the controller is probably still connected to another
host or is not in MIDI mode. USB MIDI works via `MidiManager` on Android and
WinMM on Windows.

### Tested controller

Development was done with the **M-VAVE SMC-Mixer**: 8 endless 360° encoders,
8 touch-sensitive faders and 43 assignable buttons, over USB-C or BLE.

- It has **DAW** and **User** modes, switched by holding Shift and pressing
  Left/Right. The shipped profile is tuned for DAW mode. BLE MIDI data is only
  produced in DAW mode — if the debug log shows the connection but no packets,
  switch the device to DAW mode and disconnect it from the PC.
- The encoders are *relative* (endless), which is why seek faders use the
  direction and rate of changes rather than the absolute CC value.
- In DAW mode the faders also emit a touch CC in addition to the volume CC, so
  one physical fader can feed both a volume fader and a seek fader.
- Windows BLE requires an external BLE MIDI driver; on Android the app connects
  to the device directly over BLE GATT. USB MIDI works on both platforms.
- The device signals low battery by blinking the Shift button; it does not
  necessarily expose the standard BLE battery service, so the battery indicator
  in the app shows `n/a` if the service is absent.
- Firmware V013 added fader touch CCs and fixed duplicate MIDI ports when
  several M-VAVE devices are connected to the same computer.

Demo audio: `python src/tools/generate_demo_tracks.py`.

## License and credits

MIT — see [LICENSE](LICENSE), [CHANGELOG.md](CHANGELOG.md) and
[THIRD_PARTY_NOTICES.md](docs/THIRD_PARTY_NOTICES.md). The application icon was
created by the project author.
