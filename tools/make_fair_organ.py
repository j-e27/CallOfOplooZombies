"""The barrel organ of the children's carousel: eight bars of a small waltz in a minor key, written
for this game, played on pipes that nobody has tuned for years. It loops without a seam.

    python3 tools/make_fair_organ.py

Writes a mono 44.1 kHz PCM16 WAV into Resources/Audio and adds the role fair_organ to manifest.json.
"""
import json
import wave
from pathlib import Path

import numpy as np

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "Game/Assets/Oploo/Resources/Audio"
BEAT = .56

# Semitones above A3 for every beat of three; None is a missing pipe. Two notes share a beat.
TUNE = [[12, 15, 19], [(20, 19), 17, 15], [14, 17, 20], [(19, 17), 16, 14],
        [15, 19, 24], [(23, 24), 20, None], [17, (15, 14), 11], [12, None, 12]]
CHORDS = [(0, 3, 7), (5, 8, 12), (7, 11, 14), (7, 11, 14), (0, 3, 7), (5, 8, 12), (7, 11, 14), (0, 3, 7)]


def pipe(note, seconds, rng, bright=1.0):
    """A wooden flute pipe with a hiss at the start, wind that wavers and its own wrong pitch."""
    t = np.arange(int(RATE * seconds)) / RATE
    wrong = rng.normal(0, .16)
    hz = 220 * 2 ** ((note + wrong) / 12)
    waver = 1 + .006 * np.sin(2 * np.pi * (4.7 + rng.random()) * t + rng.random() * 6) - .02 * np.exp(-t / .03)
    phase = 2 * np.pi * np.cumsum(hz * waver) / RATE
    tone = np.sin(phase) + .34 * bright * np.sin(2 * phase) + .22 * bright * np.sin(3 * phase) + .07 * np.sin(5 * phase)
    # Two ranks that beat against each other.
    tone += .55 * np.sin(phase * 1.011 + 1)
    hiss = np.convolve(rng.standard_normal(len(t)), np.ones(9) / 9, "same") * (.5 * np.exp(-t / .025) + .035)
    level = np.minimum(1, t / .018) * np.minimum(1, (seconds - t) / .07).clip(0)
    return (tone + hiss) * level


def main():
    rng = np.random.default_rng(1927)
    total = int(RATE * BEAT * 3 * len(TUNE))
    mix = np.zeros(total)

    def add(sound, at, gain):
        # What sounds on past the end comes in again at the start.
        start = int(at * RATE)
        np.add.at(mix, (start + np.arange(len(sound))) % total, sound * gain)

    for bar, notes in enumerate(TUNE):
        for beat, note in enumerate(notes):
            # The drum of the organ is worn, so no beat is quite on time.
            at = (bar * 3 + beat) * BEAT + max(0, rng.normal(.012, .016))
            if isinstance(note, tuple):
                for k, half in enumerate(note):
                    add(pipe(half, BEAT * .52, rng), at + k * BEAT / 2, .5)
            elif note is not None:
                add(pipe(note, BEAT * 1.02, rng), at, .5)
            chord = CHORDS[bar]
            if beat == 0:
                add(pipe(chord[0] - 12, BEAT * .9, rng, .6), at, .55)
            else:
                for tone in chord[1:]:
                    add(pipe(tone, BEAT * .42, rng, .5), at, .2)
    # The horn is small and the sound comes from under a canvas roof.
    f = np.fft.rfft(mix)
    hz = np.fft.rfftfreq(total, 1 / RATE)
    f *= (hz / 170) ** 2 / (1 + (hz / 170) ** 2) / (1 + (hz / 2600) ** 2)
    t = np.arange(int(RATE * .9)) / RATE
    room = np.zeros(total)
    room[:len(t)] = rng.standard_normal(len(t)) * np.exp(-t / .16)
    room /= np.sqrt((room ** 2).sum())
    x = np.fft.irfft(f * (1 + .5 * np.fft.rfft(room)), total)
    x *= .7 / np.abs(x).max()
    with wave.open(str(OUT / "fair_organ_1.wav"), "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((x * 32767).astype("<i2").tobytes())
    print("fair_organ_1", round(total / RATE, 1), "s, seam", round(abs(x[0] - x[-1]), 4))
    path = OUT / "manifest.json"
    text = path.read_text()
    manifest = json.loads(text)
    manifest["roles"]["fair_organ"] = ["fair_organ_1.wav"]
    path.write_text(json.dumps(manifest, indent=2) + ("\n" if text.endswith("\n") else ""))


if __name__ == "__main__":
    main()
