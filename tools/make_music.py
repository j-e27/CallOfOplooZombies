"""Compose and render the original Call of Oploo Zombies score.

Everything here is synthesised from scratch (no samples, no quoted melodies), so the
music belongs to the project. Loops are rendered on a circular buffer: note tails and
reverb wrap round to the start, which makes them seamless. mus_night, mus_battle and
mus_frenzy share length and tempo so the game can fade between them bar for bar.

    pip install numpy scipy        (ffmpeg with libvorbis on PATH)
    python tools/make_music.py [name ...]
"""
import subprocess
import sys
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = Path(__file__).resolve().parents[1] / "Game/Assets/Oploo/Resources/Audio"
NAMES = {n: i for i, n in enumerate("C C# D Eb E F F# G Ab A Bb B".split())}


def hz(note):
    return 440 * 2 ** ((NAMES[note[:-1]] + 12 * (int(note[-1]) + 1) - 69) / 12)


def times(seconds):
    return np.arange(int(seconds * SR)) / SR


def shape(n, attack, release):
    e = np.ones(n)
    a, r = min(n, max(1, int(attack * SR))), min(n, max(1, int(release * SR)))
    e[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    e[n - r:] *= np.cos(np.linspace(0, np.pi / 2, r)) ** 2
    return e


def band(x, low=None, high=None, order=2):
    if low and high:
        sos = butter(order, [low, high], "band", fs=SR, output="sos")
    elif low:
        sos = butter(order, low, "high", fs=SR, output="sos")
    else:
        sos = butter(order, high, "low", fs=SR, output="sos")
    return sosfilt(sos, x, axis=0)


class Track:
    """Stereo buffer in beats. Loops wrap, one-shots carry a silent tail."""

    def __init__(self, bpm, beats, seed, loop=True):
        self.beat = 60 / bpm
        self.loop = loop
        self.n = int(round(beats * self.beat * SR))
        self.dry = np.zeros((self.n, 2))
        self.wet = np.zeros((self.n, 2))
        self.rng = np.random.default_rng(seed)

    def add(self, beat, sound, gain=1.0, pan=0.0, send=.3):
        if sound.ndim == 1:
            angle = (pan + 1) * np.pi / 4
            sound = np.stack([sound * np.cos(angle), sound * np.sin(angle)], 1) * 1.2
        at = int(round(beat * self.beat * SR))
        if self.loop:
            where = (at + np.arange(len(sound))) % self.n
            np.add.at(self.dry, where, sound * gain)
            np.add.at(self.wet, where, sound * gain * send)
        else:
            sound = sound[:max(0, self.n - at)] * gain
            self.dry[at:at + len(sound)] += sound
            self.wet[at:at + len(sound)] += sound * send

    def render(self, rms_db, room=3.2, dark=3600, lean=0):
        n = int(room * 1.6 * SR)
        t = np.arange(n) / SR
        ir = self.rng.standard_normal((n, 2)) * np.exp(-6.9 * t / room)[:, None]
        ir = band(ir, 140, dark)
        ir[:int(.018 * SR)] = 0
        ir /= np.sqrt((ir ** 2).sum(0))
        size = self.n if self.loop else self.n + n
        if self.loop:  # fold the tail so it can be convolved in place
            fold = np.zeros((self.n, 2))
            for i in range(0, n, self.n):
                part = ir[i:i + self.n]
                fold[:len(part)] += part
            ir = fold
        wet = np.fft.irfft(np.fft.rfft(self.wet, size, axis=0) * np.fft.rfft(ir, size, axis=0), size, axis=0)
        mix = self.dry + wet[:self.n]
        twice = band(np.concatenate([mix, mix]) if self.loop else mix, 28)
        if lean:  # keep the drums readable on laptop speakers and out of the way of gunfire
            twice = band(twice, lean, order=1)
        mix = twice[-self.n:]
        mix *= 10 ** (rms_db / 20) / np.sqrt(np.mean(mix ** 2))
        mix = np.tanh(mix * 1.1) / 1.1
        peak = np.abs(mix).max()
        if peak > .84:
            mix *= .84 / peak
        if not self.loop:
            mix[-int(.8 * SR):] *= np.linspace(1, 0, int(.8 * SR))[:, None] ** 2
        return mix


# ---------------------------------------------------------------- instruments

def saw(f, t, phase=0.0, partials=None):
    """Band-limited saw by additive synthesis."""
    top = partials or int(min(40, 9000 / f))
    out = np.zeros(len(t))
    for k in range(1, top + 1):
        out += np.sin(2 * np.pi * k * f * t + phase * k) / k
    return out * .6


def organ(rng, f, seconds, bright=.6):
    """Church organ: flue ranks slightly out of tune, a little wind and a tremulant."""
    t = times(seconds + .5)
    out = np.zeros((len(t), 2))
    for ratio, level in ((.5, .55), (1, 1), (1.5, .16), (2, .6), (3, .22 * bright), (4, .3 * bright), (6, .1 * bright), (8, .12 * bright)):
        for side in (0, 1):
            f1 = f * ratio * (1 + rng.normal(0, .0011))
            wobble = .0016 * np.sin(2 * np.pi * (4.7 + side * .3) * t + rng.uniform(0, 6))
            out[:, side] += level * np.sin(2 * np.pi * f1 * t + 2 * np.pi * f1 * wobble / 30 + rng.uniform(0, 6))
    out += band(rng.standard_normal((len(t), 2)), 900, 3800) * .012
    return out * shape(len(t), .09, .5)[:, None] * .22


def strings(rng, f, seconds, attack=1.2, release=1.4, bright=1500, tremolo=0.0):
    t = times(seconds + release)
    out = np.zeros((len(t), 2))
    for v in range(6):
        drift = f * (1 + rng.normal(0, .0035))
        vib = .0035 * np.sin(2 * np.pi * rng.uniform(4.4, 5.6) * t + rng.uniform(0, 6)) / 5
        voice = saw(drift, t + vib, rng.uniform(0, 6), int(min(22, 5000 / f)))
        out[:, v % 2] += voice
        out[:, 1 - v % 2] += voice * .35
    out = band(out, 90, bright)
    e = shape(len(t), attack, release)
    if tremolo:
        e = e * (.55 + .45 * np.abs(np.sin(np.pi * tremolo * t)))
    return out * e[:, None] * .13


def choir(rng, f, seconds, attack=1.6, release=2.0):
    """Wordless low 'ooh/aah': many voices through slowly opening vowel formants."""
    t = times(seconds + release)
    out = np.zeros((len(t), 2))
    for v in range(8):
        pitch = f * (1 + rng.normal(0, .005))
        vib = .012 * np.sin(2 * np.pi * rng.uniform(4.6, 6) * t + rng.uniform(0, 6)) / 6
        out[:, v % 2] += saw(pitch, t + vib * .5, rng.uniform(0, 6), int(min(26, 4000 / f)))
    voiced = np.zeros_like(out)
    for centre, width, gain in ((430, 110, 1), (820, 150, .7), (2500, 350, .16)):
        voiced += band(out, centre - width, centre + width) * gain
    voiced += band(rng.standard_normal((len(t), 2)), 1500, 5000) * .02
    return voiced * shape(len(t), attack, release)[:, None] * .4


def music_box(rng, f, ring=2.4):
    t = times(ring)
    f *= 1 + rng.normal(0, .0016)
    out = np.zeros(len(t))
    for ratio, level, decay in ((1, 1, 1.0), (2.003, .32, .6), (3.01, .1, .35), (6.27, .22, .09), (9.4, .08, .05)):
        if f * ratio < 15000:
            out += level * np.sin(2 * np.pi * f * ratio * t) * np.exp(-t / (decay * ring * .3))
    out[:300] += band(rng.standard_normal(300), 2500) * np.linspace(.12, 0, 300)
    return out * shape(len(t), .001, .2) * .4


def barrel_organ(rng, f, seconds):
    """Fairground pipes: hollow odd harmonics, breathy attack, slightly sour tuning."""
    t = times(seconds + .06)
    out = np.zeros(len(t))
    for detune in (1.0, 1.0065):
        for k, level in ((1, 1), (2, .28), (3, .5), (5, .2), (7, .08)):
            out += level * np.sin(2 * np.pi * f * detune * k * t + .05 * np.sin(2 * np.pi * 6.5 * t))
    chiff = band(rng.standard_normal(len(t)), 1800, 5200) * np.exp(-t / .018) * 1.1
    return (out + chiff) * shape(len(t), .012, .05) * .2


def bell(rng, f, ring=7.0):
    t = times(ring)
    out = np.zeros((len(t), 2))
    for ratio, level, decay in ((.5, .8, 1), (1, 1, .75), (1.19, .7, .6), (1.5, .4, .5), (2, .7, .42),
                                (2.51, .3, .28), (2.66, .25, .25), (3.01, .25, .2), (4.1, .18, .12), (5.4, .12, .08)):
        for side in (0, 1):
            out[:, side] += level * np.sin(2 * np.pi * f * ratio * (1 + rng.normal(0, .0007)) * t + rng.uniform(0, 6)) * np.exp(-t * 3 / (ring * decay))
    return out * shape(len(t), .002, .5)[:, None] * .22


def war_drum(rng, f=62, power=1.0, ring=1.1):
    t = times(ring)
    pitch = f * (1 + 1.1 * np.exp(-t / .022))
    skin = np.sin(2 * np.pi * np.cumsum(pitch) / SR) * np.exp(-t / (.22 * ring))
    over = np.sin(2 * np.pi * np.cumsum(pitch * 1.59) / SR) * np.exp(-t / .09) * .45
    slap = band(rng.standard_normal(len(t)), 300, 2600) * np.exp(-t / .028) * 1.5 * power
    room = band(rng.standard_normal(len(t)), 80, 420) * np.exp(-t / .16) * .8
    return np.tanh((skin + over + slap + room) * 1.3 * power) * .8 * shape(len(t), .001, .2)


def tick(rng, low=4500, decay=.03):
    t = times(.16)
    return band(rng.standard_normal(len(t)), low) * np.exp(-t / decay) * .5


def anvil(rng, f=310, ring=1.6):
    t = times(ring)
    out = sum(np.sin(2 * np.pi * f * r * t + rng.uniform(0, 6)) * np.exp(-t / d) * g for r, d, g in
              ((1, .5, .5), (1.71, .42, .6), (2.38, .3, .5), (3.83, .2, .45), (5.19, .12, .4), (7.7, .06, .3)))
    return np.tanh(out + band(rng.standard_normal(len(t)), 2000) * np.exp(-t / .012)) * .35 * shape(len(t), .001, .2)


def bass(rng, f, seconds, bite=900):
    t = times(seconds + .08)
    raw = saw(f, t, 0, 24) + saw(f * 1.004, t, 1, 24) + .7 * np.sin(2 * np.pi * f * t)
    closed, opened = band(raw, high=190), band(raw, high=bite)
    e = np.exp(-t / .13)
    return np.tanh((closed * (1 - e) + opened * e) * 1.4) * shape(len(t), .004, .08) * .4


def brass(rng, f, seconds, attack=.05):
    t = times(seconds + .35)
    raw = sum(saw(f * d, t, rng.uniform(0, 6), int(min(30, 6000 / f))) for d in (.996, 1, 1.0045))
    e = shape(len(t), attack, .35)
    swell = np.clip(t / max(.12, seconds * .4), 0, 1)
    out = band(raw, high=420) * (1 - swell) + band(raw, high=1900) * swell
    return np.tanh(out * .9) * e * .36


def drone(rng, n, f):
    """Loopable bed: every partial and noise component completes whole cycles in n."""
    t = np.arange(n) / SR
    span = n / SR
    out = np.zeros((n, 2))
    for ratio, level in ((1, 1), (1.5, .28), (2, .42), (3, .12), (4.02, .07)):
        for side in (0, 1):
            whole = round((f * ratio + rng.uniform(-.25, .25)) * span) / span
            slow = 1 + .4 * np.sin(2 * np.pi * rng.integers(2, 7) / span * t + rng.uniform(0, 6))
            out[:, side] += level * slow * np.sin(2 * np.pi * whole * t + rng.uniform(0, 6))
    freq = np.fft.rfftfreq(n, 1 / SR)
    air = rng.standard_normal((len(freq), 2)) + 1j * rng.standard_normal((len(freq), 2))
    air *= (np.exp(-((np.log2(np.maximum(freq, 1) / 330)) / 1.1) ** 2) / np.sqrt(np.maximum(freq, 20)))[:, None]
    wind = np.fft.irfft(air, n, axis=0)
    wind *= (1 + .7 * np.sin(2 * np.pi * 3 / span * t))[:, None] / wind.std()
    return out * .1 + wind * .05


def rise(rng, seconds, low=200, high=3000):
    """Reversed-cymbal style swell into a downbeat."""
    t = times(seconds)
    u = t / seconds
    noise = rng.standard_normal((len(t), 2))
    out = band(noise, low, 900) * (1 - u)[:, None] + band(noise, 900, high) * u[:, None]
    return out * (u ** 3)[:, None] * .5


# ------------------------------------------------------------------ the score

CHORDS = {
    "Dm": ["D3", "A3", "D4", "F4"], "Bb": ["Bb2", "F3", "D4", "F4"], "Gm": ["G2", "G3", "Bb3", "D4"],
    "A": ["A2", "E3", "A3", "C#4"], "A7": ["A2", "G3", "C#4", "E4"], "F": ["F2", "F3", "A3", "C4"],
    "Eb": ["Eb3", "G3", "Bb3", "Eb4"], "DmA": ["A2", "F3", "A3", "D4"], "Bdim": ["B2", "F3", "Ab3", "D4"],
}


def menu():
    """Slow waltz: a tired music box over the Sint Matthias organ."""
    s = Track(66, 96, 1899)
    chords = "Dm Dm Bb Gm DmA A Dm A7 Dm F Gm Bb Eb A7 Dm Dm".split()
    tune = [
        [("D5", 0), ("F5", 1), ("A5", 2)], [("G5", 0), ("F5", 2)], [("E5", 0), ("F5", 1), ("D5", 2)], [("A4", 0)],
        [("Bb4", 0), ("D5", 1), ("F5", 2)], [("E5", 0), ("D5", 2)], [("G5", 0), ("Bb5", 1.5), ("A5", 2)], [("G5", 0), ("D5", 2)],
        [("F5", 0), ("E5", 1), ("D5", 2)], [("A5", 0)], [("C#5", 0), ("E5", 1), ("A5", 2)], [("G5", 0), ("E5", 2)],
        [("F5", 0), ("D5", 2)], [("D5", 0), ("A4", 1)], [("C#5", 0), ("E5", 1), ("G5", 2)], [("Bb5", 0), ("A5", 1)],
        [("D6", 0), ("A5", 1), ("F5", 2)], [("G5", 0), ("A5", 2)], [("C6", 0), ("A5", 1), ("F5", 2)], [("E5", 0), ("F5", 2)],
        [("Bb5", 0), ("G5", 1), ("D5", 2)], [("G5", 0), ("Bb5", 2)], [("D6", 0), ("Bb5", 1.5), ("A5", 2)], [("F5", 0)],
        [("Eb5", 0), ("G5", 1), ("Bb5", 2)], [("Eb6", 0), ("D6", 2)], [("C#6", 0), ("A5", 1), ("G5", 2)], [("E5", 0), ("C#5", 2)],
        [("D5", 0), ("F5", 1), ("A5", 2)], [("D6", 0)], [("A5", 0), ("F5", 1)], [("D5", 0)],
    ]
    s.dry += drone(s.rng, s.n, hz("D2")) * .7
    for i, name in enumerate(chords):
        beat, notes = i * 6, CHORDS[name]
        late = i >= 8
        for j, note in enumerate(notes):
            s.add(beat, organ(s.rng, hz(note), 6 * s.beat - .1, .75 if late else .3), .34 if late else .2, 0, .6)
        for bar in (0, 3):
            for k, note in ((1, notes[1]), (2, notes[2])):
                s.add(beat + bar + k + s.rng.normal(0, .012), music_box(s.rng, hz(note) * 2, 1.5), .15, -.35, .5)
        if late:
            for note in notes[2:]:
                s.add(beat, choir(s.rng, hz(note), 6 * s.beat - 1), .3, 0, .7)
    for bar, notes in enumerate(tune):
        for note, at in notes:
            drag = .02 * bar % .05 + s.rng.normal(0, .014)  # worn mechanism
            s.add(bar * 3 + at + drag, music_box(s.rng, hz(note), 3), .52, .2, .55)
    for beat in (0, 24, 48, 72):
        s.add(beat, bell(s.rng, hz("D3"), 9), .34, .4, .8)
    return s.render(-21, 4.2)


NIGHT = "Dm Dm Bb Dm Eb Dm Gm A".split()  # four bars each


def night():
    """Between rounds and quiet stretches: drone, breath and a half-remembered tune."""
    s = Track(100, 128, 41)
    s.dry += drone(s.rng, s.n, hz("D2"))
    for i, name in enumerate(NIGHT):
        notes = CHORDS[name]
        for note in notes[1:3]:
            s.add(i * 16, strings(s.rng, hz(note), 16 * s.beat - 1, 3.2, 3, 950), .42, 0, .6)
        if i % 2:
            s.add(i * 16 + 2, choir(s.rng, hz(notes[2]), 9 * s.beat, 2.6, 3), .5, 0, .9)
    motif = [(6, "A4"), (7.5, "F4"), (8, "E4"), (10, "D4")]
    for start, lift in ((0, 1), (32, 1), (64, 1.0595), (96, 1)):
        for at, note in motif:
            s.add(start + at, music_box(s.rng, hz(note) * 2 * lift, 4), .3, s.rng.uniform(-.5, .5), .9)
    for beat in (13, 45, 58, 91, 109, 122):
        s.add(beat, anvil(s.rng, s.rng.uniform(140, 260), 3), .1, s.rng.uniform(-.9, .9), 2.4)
    return s.render(-23, 5, 2600)


def battle():
    """The horde is close: war drums and a grinding bass, locked to the night bed."""
    s = Track(100, 128, 77)
    roots = {"Dm": "D2", "Bb": "Bb1", "Eb": "Eb2", "Gm": "G1", "A": "A1"}
    for bar in range(32):
        beat, root = bar * 4, hz(roots[NIGHT[bar // 4]])
        fill = bar % 8 == 7
        for at, power in ((0, 1), (1.5, .55), (2.5, .8), (3.5, .4)):
            s.add(beat + at, war_drum(s.rng, 58, power), .8 * power, -.12, .28)
        for at, power in ((1, .45), (3, .6)):
            s.add(beat + at, war_drum(s.rng, 96, power, .6), .5, .3, .4)
        if fill:
            for k in range(8):
                s.add(beat + 2 + k * .25, war_drum(s.rng, 84 + 7 * k, .4 + .07 * k, .5), .5, -.5 + k * .14, .4)
            s.add(beat + 4 - 2.4 / s.beat, rise(s.rng, 2.4), .3, 0, .4)
        for k in range(8):
            step = (1, 1, 1, 1.2, 1, 1, 1.0595, 1)[k]  # root, minor third, flat second
            s.add(beat + k * .5, bass(s.rng, root * step, .42 * s.beat, 1100 if k in (0, 3, 6) else 600), .5 if k % 2 == 0 else .38, 0, .08)
        for k in range(8):
            s.add(beat + k * .5 + .25, tick(s.rng, 5200, .018), .13, .5 if k % 2 else -.5, .25)
        if bar % 4 == 0:
            s.add(beat, anvil(s.rng, 196, 2.2), .3, .35, .8)
    return s.render(-20, 2.2, lean=130)


def frenzy():
    """Deep trouble: racing strings, low brass and a snapping offbeat on top of battle."""
    s = Track(100, 128, 113)
    pattern = [0, 0, 7, 0, 8, 0, 7, 3, 0, 0, 7, 0, 8, 7, 3, 1]
    roots = {"Dm": "D4", "Bb": "Bb3", "Eb": "Eb4", "Gm": "G3", "A": "A3"}
    for bar in range(32):
        beat, name = bar * 4, NIGHT[bar // 4]
        root = hz(roots[name])
        for k, step in enumerate(pattern):
            loud = .62 if k % 4 == 0 else .4
            s.add(beat + k * .25, strings(s.rng, root * 2 ** (step / 12), .1, .012, .09, 2800), loud, 0, .3)
        if bar % 2 == 0:
            for note in CHORDS[name][:3]:
                s.add(beat, brass(s.rng, hz(note), 1.4 * s.beat, .03), .36, -.2, .5)
                s.add(beat + 5.5, brass(s.rng, hz(note) * (1.0595 if bar % 4 else 1), 2 * s.beat, .3), .32, .2, .5)
        for at in (1, 3):
            s.add(beat + at, band(tick(s.rng, 900, .05), high=6500), .5, .1, .7)
        if bar % 8 >= 6:
            for note in ("A5", "Bb5"):
                s.add(beat, strings(s.rng, hz(note), 3.6 * s.beat, .4, .3, 5000, 11), .2, 0, .6)
    return s.render(-21, 2.4, 5000)


def sparrows():
    """Sparrow round: fast toms, tritone organ stabs and a tolling bell."""
    s = Track(132, 128, 666)
    s.dry += drone(s.rng, s.n, hz("D2")) * .8
    for bar in range(32):
        beat = bar * 4
        for k in range(16):
            accent = k in (0, 3, 6, 10, 12)
            if accent or s.rng.random() < .3:
                s.add(beat + k * .25, war_drum(s.rng, 66 if accent else 104, .85 if accent else .3, .55), .62 if accent else .28, -.3 if k % 2 else .3, .22)
        shift = (1, 1, 1.0595, 1.4142)[bar // 2 % 4]
        for k in range(8):
            s.add(beat + k * .5, bass(s.rng, hz("D2") * shift * (.5 if k % 4 == 0 else 1), .3 * s.beat, 1500), .42, 0, .1)
        if bar % 4 == 0:
            for note in ("D3", "Ab3", "D4", "F4"):
                s.add(beat, organ(s.rng, hz(note), 1.6 * s.beat, 1), .5, 0, .6)
            s.add(beat, bell(s.rng, hz("Ab3"), 5), .34, .4, .6)
        if bar % 4 == 2:
            for note in ("B2", "F3", "Ab3"):
                s.add(beat + 1.5, brass(s.rng, hz(note), 2 * s.beat, .1), .34, -.3, .5)
        if bar % 8 >= 4:
            for k in range(16):
                step = (12, 13, 12, 18, 12, 13, 15, 13)[k % 8]
                s.add(beat + k * .25, strings(s.rng, hz("D3") * 2 ** (step / 12), .07, .01, .07, 3000), .36, 0, .3)
        if bar % 8 == 7:
            s.add(beat + 4 - 1.8 / s.beat, rise(s.rng, 1.8), .4, 0, .4)
    return s.render(-20, 2.4, 4200, lean=100)


def over():
    """Game over: the organ finishes the waltz without the music box."""
    s = Track(54, 24, 1944, loop=False)
    s.add(0, war_drum(s.rng, 46, 1, 2.6), .9, 0, .7)
    for beat, name, length in ((0, "Dm", 3), (3, "Bb", 3), (6, "Gm", 3), (9, "A7", 3), (12, "Dm", 7)):
        for note in CHORDS[name]:
            s.add(beat, organ(s.rng, hz(note), length * s.beat - .05, .9), .5, 0, .7)
            if beat >= 6:
                s.add(beat, choir(s.rng, hz(note), length * s.beat - 1, 1, 1.6), .3, 0, .7)
    for beat, note in ((0, "A4"), (2, "F4"), (3, "D4"), (5, "F4"), (6, "G4"), (8, "D4"), (9, "E4"), (11, "C#4"), (12, "D4")):
        s.add(beat, organ(s.rng, hz(note) * 2, 1.9 * s.beat, .5), .36, .1, .7)
    for beat in (12, 15, 18):
        s.add(beat, bell(s.rng, hz("D3"), 8), .6 - .03 * (beat - 12), .3, .8)
    return s.render(-18, 4.5)


def sting(bpm, beats, seed):
    return Track(bpm, beats, seed, loop=False)


def round_start():
    s = sting(100, 12, 5)
    s.add(0, rise(s.rng, 1.2), .6, 0, .5)
    for note in ("D2", "D3", "A3", "Eb4"):
        s.add(2, brass(s.rng, hz(note), 2.4, .04), .5, 0, .6)
    for note in ("D4", "Eb4", "A4"):
        s.add(2, choir(s.rng, hz(note), 2.2, .3, 2), .5, 0, .9)
    s.add(2, war_drum(s.rng, 48, 1, 2), 1, 0, .6)
    s.add(4.5, war_drum(s.rng, 54, .7, 1.4), .6, 0, .6)
    s.add(2, bell(s.rng, hz("D3"), 6), .6, .2, .8)
    return s.render(-17, 3.4)


def round_end():
    s = sting(100, 13, 6)
    s.add(0, war_drum(s.rng, 50, .8, 1.8), .6, 0, .6)
    for beat, name, length in ((0, "Gm", 2), (2, "A", 2), (4, "Dm", 4.5)):
        for note in CHORDS[name]:
            s.add(beat, organ(s.rng, hz(note), length * s.beat, .6), .4, 0, .7)
            s.add(beat, strings(s.rng, hz(note), length * s.beat, .2, 1, 1700), .3, 0, .5)
    for beat, note in ((0, "Bb4"), (1, "D5"), (2, "C#5"), (3, "E5"), (4, "D5"), (5, "A4"), (6, "D5")):
        s.add(beat, music_box(s.rng, hz(note) * 2, 3), .45, .2, .7)
    s.add(4, bell(s.rng, hz("D3"), 6), .4, .3, .8)
    return s.render(-19, 3.4)


def sparrow_start():
    s = sting(100, 13, 13)
    s.add(0, rise(s.rng, 2.1, 120, 4200), .8, 0, .5)
    for note in ("D2", "Ab2", "D3", "F3", "B3"):
        s.add(3.5, organ(s.rng, hz(note), 2.6, 1), .6, 0, .7)
        s.add(3.5, brass(s.rng, hz(note), 2.2, .03), .36, 0, .6)
    s.add(3.5, war_drum(s.rng, 42, 1, 2.6), 1.1, 0, .7)
    for k in range(6):
        s.add(5.5 + k * .33, war_drum(s.rng, 66 + 4 * k, .5, .6), .5, -.4 + .15 * k, .5)
    s.add(3.5, bell(s.rng, hz("Ab3"), 6), .5, 0, .8)
    return s.render(-16, 3.6)


def tune_sting(notes, bpm, beats, seed, chords=(), voice=barrel_organ):
    s = sting(bpm, beats, seed)
    for at, note, length in notes:
        sound = voice(s.rng, hz(note), length * s.beat) if voice is barrel_organ else voice(s.rng, hz(note), 2)
        s.add(at, sound, .6, .1, .35)
    for at, chord, length in chords:
        for note in chord:
            s.add(at, barrel_organ(s.rng, hz(note), length * s.beat), .28, -.25, .35)
    return s.render(-19, 1.4, 5000)


def perk():
    """Kermis organ flourish when a drink goes down."""
    oom, pah = ("F3", "C4"), ("A3", "C4", "F4")
    dom = ("Bb3", "E4", "G4")
    return tune_sting([(0, "C5", .45), (.5, "F5", .45), (1, "A5", .45), (1.5, "C6", .9), (2.5, "Bb5", .4), (3, "G5", .45),
                       (3.5, "E5", .45), (4, "F5", .3), (4.33, "A5", .3), (4.66, "C6", .3), (5, "F6", 1)], 176, 9, 21,
                      [(0, oom, .4), (.5, pah, .3), (1, pah, .3), (1.5, oom, .4), (2, pah, .3), (3, dom, .3), (3.5, dom, .3), (4, oom, .4), (5, pah, .9)])


def box_roll():
    """4.5 seconds of music box while the weapon box spins, slowing into the reveal."""
    s = sting(120, 11.5, 31)
    run = "D5 F5 A5 D6 C#6 A5 E5 A5 Bb5 G5 D5 G5 A5 F5 D5 F5 E5 G5 Bb5 D6 C#6 A5 G5 E5".split()
    at = 0.0
    for i, note in enumerate(run):
        s.add(at, music_box(s.rng, hz(note), 1.8), .55, .5 * np.sin(i), .4)
        if i % 3 == 0:
            s.add(at, music_box(s.rng, hz(note) / 2, 1.8), .35, -.2, .4)
        at += (.27 + .013 * i)
    for note in ("D5", "A5", "D6", "F6"):
        s.add(9, music_box(s.rng, hz(note), 3), .5, 0, .6)
    return s.render(-20, 1.6, 6000)


def box_move():
    """The box leaves: the tune winds down and goes flat."""
    s = sting(100, 8, 32)
    for i, note in enumerate("D6 A5 F5 D5 Ab4 D4".split()):
        s.add(.45 * i + .06 * i * i, music_box(s.rng, hz(note) * (1 - .012 * i), 2.6), .6, .3 - .1 * i, .5)
    for note in ("D2", "Ab2", "B2"):
        s.add(3.6, brass(s.rng, hz(note), 1.2, .05), .5, 0, .6)
    return s.render(-19, 2.2)


def power_up(notes, chord, seed, low="D2"):
    s = sting(120, 5.5, seed)
    for i, note in enumerate(notes):
        s.add(i * .25, music_box(s.rng, hz(note), 2.2), .5, .3, .5)
        s.add(i * .25, brass(s.rng, hz(note) / 2, .1, .01), .22, -.2, .4)
    at = len(notes) * .25
    for note in chord:
        s.add(at, brass(s.rng, hz(note), .9, .03), .34, 0, .5)
        s.add(at, choir(s.rng, hz(note), .8, .08, 1), .5, 0, .7)
    s.add(at, war_drum(s.rng, 52, .9, 1.2), .8, 0, .4)
    s.add(at, bass(s.rng, hz(low), .8), .4, 0, .2)
    return s.render(-18, 1.8, 5000)


LOOPS = {"mus_menu": menu, "mus_night": night, "mus_battle": battle, "mus_frenzy": frenzy, "mus_sparrows": sparrows}
SHOTS = {
    "mus_over": over, "mus_round_start": round_start, "mus_round_end": round_end, "mus_sparrow_start": sparrow_start,
    "mus_perk": perk, "mus_box_roll": box_roll, "mus_box_move": box_move,
    # In NightWatch.Prize order: insta-kill, double points, nuke, max ammo, carpenter.
    "mus_prize_1": lambda: power_up(("D5", "Ab5", "D6"), ("D3", "F3", "Ab3"), 51),
    "mus_prize_2": lambda: power_up(("F5", "A5", "C6", "F6"), ("F3", "A3", "C4"), 52, "F2"),
    "mus_prize_3": lambda: power_up(("Eb5", "D5", "Ab4"), ("D3", "Eb3", "A3"), 53),
    "mus_prize_4": lambda: power_up(("D5", "G5", "B5", "D6"), ("G3", "B3", "D4"), 54, "G2"),
    "mus_prize_5": lambda: power_up(("Bb4", "D5", "F5", "Bb5"), ("Bb2", "F3", "D4"), 55, "Bb1"),
}


def save(name, mix):
    path = OUT / f"{name}.ogg"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-c:a", "libvorbis", "-q:a", "5", str(path)],
                   input=mix.astype("<f4").tobytes(), check=True)
    print(f"{name:16s} {len(mix) / SR:6.2f}s peak {np.abs(mix).max():.2f} rms {20 * np.log10(np.sqrt(np.mean(mix ** 2))):.1f} dB")


if __name__ == "__main__":
    everything = {**LOOPS, **SHOTS}
    for name in sys.argv[1:] or everything:
        save(name, everything[name]())
