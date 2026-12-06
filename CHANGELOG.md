# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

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
