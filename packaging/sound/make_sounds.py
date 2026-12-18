#!/usr/bin/env python3
"""
Builds MicMute's feedback sounds from code: 16-bit mono WAVs for the app and MP3s for the website.
Needs only Python; the MP3s also need ffmpeg (skipped with a warning when it's missing).

    python3 packaging/sound/make_sounds.py [--preview DIR]

Two families, so the mode can be told apart by ear:
- Toggle (mute/unmute): a soft two-note chime on a wooden bar, with a short room tail.
  Unmute rises (C5 to G5); mute falls and sits lower (E5 to A4).
- Push-to-talk (ptt_on/ptt_off): a short rounded blip that's quick enough to hear on every press.
  On glides up (E5 to B5), off glides down.
"""
import argparse
import math
import random
import shutil
import struct
import subprocess
import sys
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
APP_DIR = ROOT / "src/MicMute.Core/Resources/Sounds"
WEB_DIR = ROOT / "website/public/sounds"

RATE = 48000  # the usual mixer rate on Windows and PipeWire, so nothing gets resampled
PEAK = 0.45  # about -7 dBFS, as loud as the 1.x sounds


def note(name: str) -> float:
    """Frequency of a note like 'A5' or 'C#6' (A4 = 440 Hz)."""
    names = {"C": -9, "D": -7, "E": -5, "F": -4, "G": -2, "A": 0, "B": 2}
    letter, rest = name[0], name[1:]
    shift = 0
    while rest and rest[0] in "#b":
        shift += 1 if rest[0] == "#" else -1
        rest = rest[1:]
    semis = names[letter] + shift + (int(rest) - 4) * 12
    return 440.0 * 2 ** (semis / 12)


def envelope(t: float, attack: float, decay: float) -> float:
    """Raised-cosine attack (no click), then exponential decay with time constant `decay`."""
    if t < attack:
        return 0.5 - 0.5 * math.cos(math.pi * t / attack)
    return math.exp(-(t - attack) / decay)


def mix(length: float, *parts: tuple[float, list[float]]) -> list[float]:
    """Places each (offset seconds, samples) part on a silent track of `length` seconds."""
    track = [0.0] * int(length * RATE)
    for offset, samples in parts:
        start = int(offset * RATE)
        for i, s in enumerate(samples):
            if start + i < len(track):
                track[start + i] += s
    return track


def finish(samples: list[float], gain_db: float = 0.0, fade: float = 0.015) -> list[float]:
    """Normalizes to PEAK (plus `gain_db`) and fades the last `fade` seconds so the tail ends on silence."""
    top = (max(abs(s) for s in samples) or 1.0) / 10 ** (gain_db / 20)
    fade = int(fade * RATE)
    out = []
    for i, s in enumerate(samples):
        gain = PEAK / top
        left = len(samples) - i
        if left < fade:
            gain *= left / fade
        out.append(s * gain)
    return out


def lowpass(samples: list[float], cutoff: float) -> list[float]:
    """One-pole low-pass: takes the edge off the upper overtones."""
    a = 1 - math.exp(-2 * math.pi * cutoff / RATE)
    y = 0.0
    out = []
    for s in samples:
        y += a * (s - y)
        out.append(y)
    return out


def room(samples: list[float]) -> list[float]:
    """A few soft, darkened early reflections: enough to sound like a room, too short to smear."""
    taps = [(0.019, 0.16), (0.031, 0.12), (0.047, 0.09), (0.067, 0.06), (0.089, 0.04)]
    out = list(samples)
    dark = lowpass(samples, 2500)
    for delay, gain in taps:
        start = int(delay * RATE)
        for i, s in enumerate(dark):
            if start + i < len(out):
                out[start + i] += gain * s
    return out


def mallet(freq: float, length: float, decay: float) -> list[float]:
    """A wooden bar rather than a metal one: the tuned bar's 1 : 3.9 : 9.2 overtones, kept quiet."""
    partials = [  # ratio, level, decay factor
        (1.00, 1.00, 1.00),
        (2.00, 0.08, 0.45),
        (3.93, 0.05, 0.25),
        (9.20, 0.012, 0.10),
    ]
    out = []
    for i in range(int(length * RATE)):
        t = i / RATE
        s = 0.0
        for ratio, level, factor in partials:
            s += level * envelope(t, 0.006, decay * factor) * math.sin(2 * math.pi * freq * ratio * t)
        out.append(s)
    return lowpass(out, 5000)


def chime(first: str, second: str, gain_db: float = 0.0) -> list[float]:
    """
    Two notes 90 ms apart; the second rings longer, so it's the one that's remembered. Both ring to
    the end of the track: cutting one off early clicks, and so do its echoes.
    """
    a, b = note(first), note(second)
    return finish(room(mix(
        0.64,
        (0.000, mallet(a, 0.64, 0.100)),
        (0.090, [0.9 * s for s in mallet(b, 0.55, 0.150)]),
    )), gain_db, fade=0.05)


def blip(start: float, end: float, length: float, decay: float) -> list[float]:
    """
    A short tone that glides from `start` to `end` Hz, with a soft 5 ms tick in front so it reads as
    a key press rather than a test tone.
    """
    noise = random.Random(7)
    tick = lowpass([noise.uniform(-1, 1) * (1 - i / (0.005 * RATE)) for i in range(int(0.005 * RATE))], 2200)
    out = []
    phase = 0.0
    for i in range(int(length * RATE)):
        t = i / RATE
        # Exponential glide: an even pitch movement to the ear, settling in the first 40 ms.
        freq = end + (start - end) * math.exp(-t / 0.018)
        phase += 2 * math.pi * freq / RATE
        s = math.sin(phase) + 0.20 * math.sin(2 * phase) + 0.06 * math.sin(3 * phase)
        out.append(envelope(t, 0.004, decay) * s)
    for i, s in enumerate(tick):
        out[i] += 1.2 * s
    return lowpass(out, 3500)


def build() -> dict[str, list[float]]:
    return {
        # Toggle: C5 up to G5 for live; muted falls from E5 to A4, lower as well as downward.
        "unmute": chime("C5", "G5"),
        "mute": chime("E5", "A4", gain_db=1.5),  # lower notes sound quieter at the same peak
        # Push-to-talk: E5 and B5, the same fifth, as a single rounded glide.
        "ptt_on": finish(mix(0.16, (0.0, blip(note("E5"), note("B5"), 0.16, 0.050))), gain_db=0.8),
        "ptt_off": finish(mix(0.16, (0.0, [0.9 * s for s in blip(note("B5"), note("E5"), 0.16, 0.045)])), gain_db=0.4),
    }


def write_wav(path: Path, samples: list[float]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", round(max(-1.0, min(1.0, s)) * 32767)) for s in samples))


def write_mp3(wav: Path, mp3: Path) -> None:
    mp3.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-y", "-i", str(wav), "-codec:a", "libmp3lame", "-q:a", "4", str(mp3)],
        check=True,
    )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--preview", type=Path, help="write the WAVs to this folder instead of the app and website")
    args = parser.parse_args()

    sounds = build()
    if args.preview:
        for name, samples in sounds.items():
            write_wav(args.preview / f"{name}.wav", samples)
        print(f"Wrote {len(sounds)} sounds to {args.preview}")
        return

    for name, samples in sounds.items():
        write_wav(APP_DIR / f"{name}.wav", samples)

    if shutil.which("ffmpeg"):
        for name in sounds:
            write_mp3(APP_DIR / f"{name}.wav", WEB_DIR / f"{name}.mp3")
    else:
        print("ffmpeg not found: the website's MP3s were not updated", file=sys.stderr)

    print(f"Wrote {len(sounds)} sounds to {APP_DIR.relative_to(ROOT)} and {WEB_DIR.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
