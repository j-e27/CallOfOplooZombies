"""Distant sirens for the ambience: an air-raid siren that winds up and dies, and two two-tone horns
that pass far away. Everything is synthesised, so there is nothing to credit.

    python3 tools/make_sirens.py

Writes mono 44.1 kHz PCM16 WAVs into Resources/Audio and adds the role amb_siren to manifest.json.
"""
import json
import wave
from pathlib import Path

import numpy as np

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "Game/Assets/Oploo/Resources/Audio"


def low(x, cut):
    """Two gentle poles: air eats the treble of anything this far away."""
    f = np.fft.rfft(x)
    hz = np.fft.rfftfreq(len(x), 1 / RATE)
    return np.fft.irfft(f / (1 + (hz / cut) ** 2), len(x))


def far(x, seed, cut=900, wet=1.1):
    """Diffuse echoes from the fields and facades, and a breeze that carries it now and then."""
    rng = np.random.default_rng(seed)
    tail = int(RATE * 2.6)
    t = np.arange(tail) / RATE
    room = rng.standard_normal(tail) * np.exp(-t / .75) * np.minimum(1, t / .05)
    room /= np.sqrt((room ** 2).sum())
    size = len(x) + tail
    echo = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(room, size), size)
    out = np.pad(x, (0, tail)) * .5 + wet * echo
    t = np.arange(size) / RATE
    breeze = 1 + .22 * np.sin(2 * np.pi * .19 * t + seed) + .14 * np.sin(2 * np.pi * .47 * t + 2 * seed)
    out = low(out * breeze, cut)
    fade = np.minimum(1, np.minimum(t / .6, (t[-1] - t) / 1.6)).clip(0)
    out *= fade
    return out * (.7 / np.abs(out).max())


def tone(hz, parts):
    phase = 2 * np.pi * np.cumsum(hz) / RATE
    return sum(a * np.sin(n * phase) for n, a in parts)


def raid():
    """Winds up in four seconds, holds and runs down twice."""
    t = np.arange(int(RATE * 17)) / RATE
    level = np.interp(t, [0, 4, 6.5, 9, 11.6, 13, 17], [0, 1, 1, .52, 1, 1, .12])
    level = np.convolve(np.pad(level, 4410, mode="edge"), np.ones(8821) / 8821, "valid")
    hz = 95 + 325 * level
    horn = tone(hz, [(1, 1), (2, .42), (3, .30), (4, .12), (5, .1)])
    # The second rotor of the siren sits a minor third higher.
    horn += .6 * tone(hz * 1.2, [(1, 1), (2, .4), (3, .25)])
    return horn * level ** 1.4


def passing(seed, seconds, drift):
    """Two alternating tones of an emergency vehicle that drives past in the distance."""
    t = np.arange(int(RATE * seconds)) / RATE
    where = (t / seconds - .5) * 2
    hz = np.where((t / .62).astype(int) % 2 == 0, 440.0, 587.0)
    hz = np.convolve(np.pad(hz, 220, mode="edge"), np.ones(441) / 441, "valid") * (1 - drift * np.tanh(where * 3))
    return tone(hz, [(1, 1), (2, .3), (3, .4), (5, .15)]) * np.exp(-(where * 1.55) ** 2)


def main():
    clips = {"amb_siren_1": far(raid(), 3), "amb_siren_2": far(passing(5, 9.3, .016), 5, 1100),
             "amb_siren_3": far(passing(8, 6.8, -.012), 8, 760)}
    for name, x in clips.items():
        with wave.open(str(OUT / f"{name}.wav"), "wb") as f:
            f.setnchannels(1)
            f.setsampwidth(2)
            f.setframerate(RATE)
            f.writeframes((x * 32767).astype("<i2").tobytes())
        print(name, round(len(x) / RATE, 1), "s")
    path = OUT / "manifest.json"
    text = path.read_text()
    manifest = json.loads(text)
    manifest["roles"]["amb_siren"] = [f"{n}.wav" for n in clips]
    path.write_text(json.dumps(manifest, indent=2) + ("\n" if text.endswith("\n") else ""))


if __name__ == "__main__":
    main()
