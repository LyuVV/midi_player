"""Generate simple demo audio tracks (WAV) referenced by the app configuration.

Usage: python tools/generate_demo_tracks.py
Output: Resources/Raw/Audio/demo_track_*.wav
"""

import math
import struct
import wave
from pathlib import Path

SAMPLE_RATE = 44100
FADE_SECONDS = 0.02
OUTPUT_DIR = Path(__file__).resolve().parents[1] / "Resources" / "Raw" / "Audio"


def write_track(path: Path, notes_hz: list[float], note_seconds: float, repeats: int, amplitude: float = 0.45) -> None:
    """Write a mono 16-bit WAV with a sequence of sine-wave notes."""
    total_seconds = len(notes_hz) * note_seconds * repeats
    total_frames = int(SAMPLE_RATE * total_seconds)
    fade_frames = int(SAMPLE_RATE * FADE_SECONDS)

    frames = bytearray()
    for i in range(total_frames):
        t = i / SAMPLE_RATE
        note_index = int(t // note_seconds) % len(notes_hz)
        frequency = notes_hz[note_index]
        envelope = 1.0
        if i < fade_frames:
            envelope = i / fade_frames
        elif i >= total_frames - fade_frames:
            envelope = (total_frames - i) / fade_frames
        sample = amplitude * envelope * math.sin(2.0 * math.pi * frequency * t)
        frames.extend(struct.pack("<h", int(32767 * sample)))

    with wave.open(str(path), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(SAMPLE_RATE)
        file.writeframes(bytes(frames))


def main() -> None:
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    tracks = {
        "demo_track_1.wav": ([261.63, 329.63, 392.00, 523.25], 0.25, 8),
        "demo_track_2.wav": ([392.00, 440.00, 493.88], 0.35, 6),
        "demo_track_3.wav": ([196.00, 246.94], 0.5, 8),
    }
    for name, (notes, note_seconds, repeats) in tracks.items():
        write_track(OUTPUT_DIR / name, notes, note_seconds, repeats)
        print(f"Generated {OUTPUT_DIR / name}")


if __name__ == "__main__":
    main()
