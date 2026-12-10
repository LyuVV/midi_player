# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.3.0] - 2026-12-10

### Added

- MIDI "add mode" in Settings: each section (faders, master faders, triggers,
  seek faders) has a 🎯 button that captures the next played button / moved
  control and adds it without duplicates. Available on desktop and Android.
- Collapsible Settings sections on Android with state saved in
  `ExpandedSections`.

### Changed

- Uniform, compact track action buttons on Android with accessibility labels.

## [1.2.0] - 2026-12-10

### Fixed

- Android BLE MIDI: restored the proven single-characteristic subscription
  (no MTU change, no keepalive), so the SMC-Mixer now streams events over BLE.
- Hold buttons on both platforms correctly play while held and stop on release.
- Play buttons work without a MIDI device connected.
- Desktop track playback restarts from the beginning after reaching the end.

### Added

- Real RMS waveforms decoded with MediaCodec on Android; seek slider layered
  over the waveform.
- Track cards show their number and a ⏯ button when no MIDI triggers exist.
- System file picker for audio paths, encoder seek fader editor and detailed
  GATT diagnostics for BLE troubleshooting.

### Changed

- Compact, readable Android UI with uniform icon buttons and a shorter tab bar.
- Repository reorganized into `src/`, `test/` and `shared/`; CI switched to
  Node 24-compatible actions and a working Android SDK setup.

## [1.1.0] - 2026-12-10

### Added

- System volume slider on Windows (NAudio endpoint) and Android (`STREAM_MUSIC`).
- Application icon on desktop and real launcher icons on Android.
- Window title now includes the application version.
- Track cards flow horizontally and wrap to the next row; their width is
  adjustable with − / ➕ buttons. Volume is horizontal, in one row with the
  track's trigger buttons.

### Removed

- The frozen .NET MAUI app and its unused fonts/splash assets were deleted from
  the repository; shared assets now live under `shared/`.
- Debug `Seek: ...` overlay on the Tracks tab.

### Changed

- Master volume now has a slider and its level meter works for MP3 tracks by
  using the generated waveform instead of WAV-only RMS data.
- Hold buttons play while held and stop on release, both from MIDI and from the
  UI. Press/release are handled at the window level with `handledEventsToo` so
  the button's own click logic cannot swallow or duplicate them.
- Track card width and the monitoring on/off state are saved in the profile.
- All tabs follow the Tracks tab style, and all Settings sections have equal
  width. Window no longer has a minimum width.
- Track card width is saved to the profile immediately when changed.

### Added

- MIDI connection status indicator (dot + text) in the top bar of both apps,
  with battery level when the BLE device exposes the standard battery service.
- Device information card on the MIDI Setup tab (name, transport, raw packets,
  battery and device properties where available).
- Android parity: master volume slider, per-trigger buttons with Hold press /
  release, encoder seek faders with speed, master faders and persisted
  monitoring state.
- Android UI now mirrors the desktop layout: top status bar, four tabs with the
  same headers, adaptive grid of compact track cards with vertical volume and
  seek progress, and card-style sections in Settings.
- Android visual pass: readable light text on dark cards, explicit colors for
  all text, smaller paddings/fonts and removal of redundant diagnostics from
  the Track/Setup screens for compact phone layout.
- Android: no duplicate page headers, shorter tab bar, tabs renamed to MIDI /
  Debug, master+system volume on one row, horizontal volume with buttons,
  connection status next to Stop all.
- Android waveforms are now decoded from the audio files with MediaCodec (real
  RMS data); the seek slider is layered directly over the waveform, like the
  desktop app.
- Android Hold buttons use a plain pressable surface so press/release events are
  not swallowed by Button. Track selection for faders/triggers/seek faders uses
  dropdowns again; the audio file path in Settings → Tracks is chosen with a
  system file picker dialog. Seek faders can be edited there too.

- New `desktop/` Avalonia application for Windows with shared `Core` library,
  NAudio/WASAPI playback, track list, MIDI Setup, MIDI Debug and JSON profile
  settings. Self-contained `win-x64` publish for GitHub Releases.
- Native Android app in `android/` (Kotlin + Jetpack Compose): tracks, MIDI
  Setup (USB + BLE), MIDI Debug and JSON settings; debug APK and release AAB
  build successfully.
- Android debug builds: detailed `MidiDebug` logcat output, a raw MIDI packet
  counter on the MIDI Setup tab, and a Test button that injects synthetic MIDI
  events without hardware.
- Android BLE connection now times out with an explicit hint instead of
  staying in "Connecting..." indefinitely; USB devices take priority over
  bonded BLE devices with the same name; API 33+ characteristic callbacks and
  MTU negotiation are supported.
- Android Settings tab is now a structured editor for tracks, faders, master
  faders and triggers (with type/action dropdowns) instead of a raw JSON text
  box; Export/Reset actions added. Default config is copied from the desktop
  profile.
- Config values are normalized for accidentally typed Cyrillic look-alike
  characters (e.g. `СС` → `CC`).
- Desktop Settings tab is now a structured editor for tracks, faders, master
  faders, triggers and track-scroll faders with dropdowns for types/actions;
  audio files can be picked with a Browse button; profiles can be exported to
  the clipboard and reset to the shipped defaults. All sections are expandable
  and their state is saved in the profile.
- Tracks tab shows a per-track RMS waveform with playback position.
- Track seek faders (CC/Pitch Bend) scrub the playback position of a chosen
  track independently, relative to the current position and without stopping
  playback; the settings editor now has the CC number field and invalid MIDI
  channels are normalized.
- Choosing or entering an audio file in Settings updates the track path and
  derives the track name from the file name without extension (still editable).
- New tracks always appear in the UI with a progress bar even before their
  audio file is loaded. Waveforms are generated for MP3 and other NAudio
  formats, not only WAV.
- All triggers configured for a track are shown as separate buttons in the
  Tracks tab.
- Track model now notifies the UI when Name/File change, so file picks and path
  edits refresh the Settings fields immediately.
- Debug tab has a Test button that injects synthetic MIDI events (including
  seek-fader values); the Tracks tab shows the last seek result.
- Waveform scrubbing now uses a standard Slider overlaid on the waveform, so
  clicks and drags land exactly where the mouse is released. The scrubbed
  position is stored and applied again when playback starts, and position sync
  resumes automatically after the drag even if PointerReleased is missed.
  The track list scrolls again and track items no longer get a blue selection.
- Track seek faders now interpret input as encoder ticks: direction and change
  rate drive a small relative step instead of the absolute value. Seeking works
  before playback and while paused; playback starts from the scrubbed position.
- A Learn button captures the real encoder's CC number and channel into a seek
  fader.
- Each seek fader has a `Speed` multiplier (default 1) for step size; invalid
  values are normalized on load.
- Core library now contains config/profiles, MIDI services, audio interface and
  player controller; platform apps provide only adapters.
- Unit tests for config loading, profile management, track path resolution and
  volume control.

### Changed

- Architecture: MAUI app under `src/` is frozen legacy; CI now builds/tests the
  new core and publishes the Avalonia desktop app.
- Configuration has an explicit `schemaVersion`.

### Fixed

- Volume now responds to both the UI sliders and MIDI faders: the slider is
  wired to `PlayerController.SetVolume` and the shipped profile uses 0-based
  MIDI channels matching SMC-Mixer (CC 7 / CC 41 / Pitch Bend).
- Playback can be restarted after pause/stop/end without an app restart; the
  WASAPI player rewinds at the end and recreates its output after Stop.
- Windows startup crash: the MIDI Debug flush timer no longer starts before the
  MAUI main thread is available.
- BLE diagnostics: connection attempts and failures (including GATT status) are
  now shown in the debug log; BLE connection timeout increased to 30 s.

### Added

- MIDI Debug tab: a passive monitor that shows each incoming message as text
  with event type, channel, note/CC code, value, human-readable name, raw
  bytes and a timestamp. Includes pause, clear, copy-to-clipboard, auto-scroll
  and message counters.
- Unit tests for the MIDI message formatter with code-coverage collection.
- MIT license, third-party notices and changelog.

### Changed

- MIDI event descriptions moved into a platform-independent `MidiPlayer.Core`
  library shared by the app and the tests.
- Android minimum version raised to API 23 (required by the Android MIDI API);
  unused manifest permissions removed.
- README updated and CI release packaging fixed to work on Linux runners.

### Fixed

- Compiled-binding and nullability warnings in Windows/Android builds.
- Android connection errors are now reported to the event log.

## [1.0.0] - 2026-12-06

### Added

- Initial .NET MAUI player for Windows and Android.
- MIDI device discovery/connection (WinMM via DryWetMidi, Android USB MIDI and
  BLE MIDI), track playback, per-track and master faders, note/CC triggers,
  configurable profiles and demo tracks.
