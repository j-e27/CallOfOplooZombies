"""Build the layered sound effects from synthesis, the CC0 recordings in Resources/Audio and
the CC0 field recordings in tools/audio_sources (not shipped with the game).

Outputs mono 44.1 kHz PCM16 WAVs next to the recordings and adds their roles to manifest.json.
Recorded sources are only read, never changed; CREDITS.md lists which ones each output uses.

    pip install numpy scipy
    python tools/make_sfx.py       (ffmpeg on PATH)
    python tools/make_sfx.py ray   only the Ray Gun
    python tools/make_sfx.py wind  only the Klap v/d molenwiek
    python tools/make_sfx.py birds only the hell mussen and the mussenvoer
    python tools/make_sfx.py pigs  only the zombie farmer and his pigs
    python tools/make_sfx.py throwables   only the flashbangs and smoke of PvP
    python tools/make_sfx.py glass only the windows
    python tools/make_sfx.py more  only the guns of MORE, MORE_TOO and MORE_POOR
"""
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import resample_poly

from make_music import OUT, SR, anvil, band, shape, tick, times

RNG = np.random.default_rng(20261223)
ROLES = {}
SOURCES = Path(__file__).resolve().parent / "audio_sources"


# -------------------------------------------------------------------- helpers

def load(name, pitch=1.0, trim=True):
    rate, data = wavfile.read(OUT / f"{name}.wav")
    assert rate == SR and data.ndim == 1
    x = data / 32768
    if trim:  # start on the transient, not on the pre-roll of the recording
        first = np.argmax(np.abs(x) > .16 * np.abs(x).max())
        x = x[max(0, first - 60):]
    return x if pitch == 1 else resample_poly(x, 1000, int(1000 * pitch))


def rec(name, pitch=1.0, seconds=None, low=None, high=None):
    """A field recording at unit loudness, starting on its first sound."""
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(SOURCES / f"{name}.ogg"), "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, "<f4").astype(float)
    x = x[max(0, np.argmax(np.abs(x) > .1 * np.abs(x).max()) - 60):]
    if pitch != 1:
        x = resample_poly(x, 1000, int(1000 * pitch))
    if low or high:
        x = band(x, low, high)
    if seconds and len(x) > seconds * SR:
        x = x[:int(seconds * SR)] * shape(int(seconds * SR), .0002, seconds * .3)
    return x / loudest(x)


def noise(n):
    return RNG.standard_normal(n)


def mix(*layers):
    """layers: (sound, gain, start seconds)"""
    n = max(int(at * SR) + len(x) for x, _, at in layers)
    out = np.zeros(n)
    for x, gain, at in layers:
        i = int(at * SR)
        out[i:i + len(x)] += x * gain
    return out


def loudest(x):
    n = min(len(x), int(.05 * SR))
    power = np.convolve(x ** 2, np.ones(n) / n, "valid")
    return np.sqrt(power.max())


def save(role, *variants, level=-14, loop=False, first=1):
    """Match the loudest 50 ms across variants so no take jumps out, then limit softly."""
    ROLES[role] = [f"{role}_{i}.wav" for i in range(1, first) if (OUT / f"{role}_{i}.wav").exists()]
    for i, x in enumerate(variants, first):
        x = np.asarray(x, float)
        x = x * 10 ** (level / 20) / loudest(x)
        x = np.where(np.abs(x) > .6, np.sign(x) * (.6 + .34 * np.tanh((np.abs(x) - .6) / .34)), x)
        if not loop:
            x = x * shape(len(x), .0004, min(.06, len(x) / SR / 4))
        name = f"{role}_{i}.wav"
        wavfile.write(OUT / name, SR, (np.clip(x, -1, 1) * 32767).astype("<i2"))
        ROLES[role].append(name)


def burst(seconds, decay, low=None, high=None, attack=.0005):
    t = times(seconds)
    return band(noise(len(t)), low, high) * np.exp(-t / decay) * shape(len(t), attack, .01)


def ring(freqs, decays, seconds, spread=.004):
    t = times(seconds)
    return sum(np.sin(2 * np.pi * f * (1 + RNG.normal(0, spread)) * t + RNG.uniform(0, 6)) * np.exp(-t / d) for f, d in zip(freqs, decays))


def whoosh(seconds, low, high, peak=.45, width=.2):
    t = times(seconds)
    u = t / seconds
    centre = np.exp(-((u - peak) / width) ** 2)
    x = noise(len(t))
    return (band(x, low, low * 2.4) * (1 - centre) + band(x, low * 2, high) * centre) * centre * shape(len(t), .01, .03)


def loopable(make, seconds, fade=.6):
    """Equal-power crossfade of the end into the start."""
    x = make(seconds + fade + .01)
    n, k = int(seconds * SR), int(fade * SR)
    out = x[:n].copy()
    r = np.linspace(0, np.pi / 2, k)
    out[:k] = x[:k] * np.sin(r) + x[n:n + k] * np.cos(r)
    return out


def thunder(seconds, power=1.0):
    t = times(seconds)
    roll = 1 + .8 * np.interp(t, np.linspace(0, seconds, 24), RNG.uniform(-1, 1, 24))
    return band(noise(len(t)), 30, 260) * np.exp(-t / (seconds * .3)) * roll * power


def wood(pitch=1.0, decay=.035):
    freqs = np.array([196, 342, 571, 905, 1480]) * pitch
    return mix((ring(freqs, [decay * k for k in (1.7, 1.3, 1, .7, .4)], .3), .5, 0), (burst(.12, .008, 500, 5000), 1.1, 0))


def splinter(pitch=1.0):
    """A dry board giving way: a few cracks, then debris."""
    layers = [(wood(pitch, .05), 1, 0), (burst(.2, .03, 900, 7000), 1.2, 0)]
    for _ in range(7):
        layers.append((burst(.05, RNG.uniform(.003, .009), 1200, 8000), RNG.uniform(.3, .9), RNG.uniform(.01, .13)))
    for _ in range(4):
        layers.append((wood(pitch * RNG.uniform(1.2, 1.9), .02), RNG.uniform(.12, .35), RNG.uniform(.14, .42)))
    return mix(*layers)


# ----------------------------------------------------------------------- guns
# One recording per weapon, so a magazine no longer switches between different guns
# shot by shot. A shared noise "slam" and tail give every class the same body, and the
# three takes only differ in pitch, brightness and tail.

GUNS = {  # source recording, pitch, slam, tail seconds, extra top end
    "op12": ("gun_pistol_1", 1.00, .55, .32, .2), "spark": ("gun_smg_3", 1.08, .5, .22, .25),
    "cinder": ("gun_shotgun_1", 1.00, .9, .55, .1), "vespers": ("gun_rifle_1", 1.04, .6, .38, .2),
    "eclipse": ("gun_lmg_1", .96, .8, .42, .3), "k12": ("gun_pistol_3", 1.06, .6, .32, .15),
    "wolf": ("gun_pistol_2", .84, 1.0, .5, .2), "duin": ("gun_smg_3", 1.2, .4, .2, .35),
    "brak": ("gun_rifle_2", .97, .75, .42, .15), "peel": ("gun_rifle_2", 1.1, .55, .34, .25),
    "donder": ("gun_shotgun_2", .9, 1.0, .6, .1), "reiger": ("gun_sniper_1", .88, 1.0, 1.1, .25),
    "msmc": ("gun_smg_3", .97, .65, .26, .2),
}
MORE = {  # the same, added later: with their own random numbers, so that nothing above changes
    "vijf": ("gun_pistol_3", 1.18, .5, .28, .3), "trom": ("gun_smg_3", .84, .85, .3, .1),
    "galm": ("gun_rifle_1", 1.12, .6, .34, .25), "valk": ("gun_rifle_2", .86, .95, .5, .15),
    "eik": ("gun_rifle_1", .88, .9, .52, .2), "storm": ("gun_shotgun_1", 1.12, .95, .5, .15),
    "hamer": ("gun_lmg_1", 1.08, .7, .36, .3), "kanon": ("gun_sniper_1", .76, 1.1, 1.2, .2),
}
MORE_TOO = {
    "kort": ("gun_smg_3", .94, .7, .24, .12), "zwerm": ("gun_smg_3", 1.22, .5, .2, .3),
    "dubbel": ("gun_shotgun_2", .84, 1.15, .75, .12), "oud": ("gun_rifle_2", .94, .75, .34, .12),
    "schar": ("gun_rifle_2", .80, .9, .42, .22), "haan": ("gun_rifle_1", 1.2, .55, .26, .3),
    "zaag": ("gun_lmg_1", 1.2, .6, .24, .22), "sperwer": ("gun_sniper_1", .98, .9, .8, .25),
}
MORE_POOR = {
    "haak": ("gun_pistol_3", .92, .6, .3, .2), "zak": ("gun_pistol_1", 1.24, .35, .2, .3),
    "pijp": ("gun_smg_3", .78, .6, .2, .08), "prik": ("gun_smg_3", 1.34, .35, .16, .3),
    "licht": ("gun_rifle_1", 1.04, .6, .3, .16), "boer": ("gun_sniper_1", 1.14, .8, .75, .3),
}


def gun(source, pitch, slam, tail, top):
    takes = []
    for i in range(3):
        k = pitch * (1, 1.018, .984)[i]
        shot = load(source, k)
        shot = shot[:int((.2 + tail * 1.6) * SR)]
        shot = shot * shape(len(shot), .0002, .12)
        punch = burst(.18, .032 + .02 * slam, 85, 420, .001)  # noise, never a pitched thump
        crack = burst(.05, .004, 2600 + 300 * i)
        air = burst(tail * 2.6, tail, 260, 1500, .02)
        takes.append(np.tanh(mix((shot / loudest(shot), .34, 0), (punch / loudest(punch), .2 * slam, 0),
                                 (crack / loudest(crack), .12 * top * 2, 0), (air / loudest(air), .045, .012)) * 1.5))
    return takes


def packed():
    t = times(.42)
    f = 2400 * np.exp(-t / .07) + 240
    zap = np.sin(2 * np.pi * np.cumsum(f) / SR + 2.2 * np.sin(2 * np.pi * np.cumsum(f * 1.41) / SR))
    return zap * np.exp(-t / .09) + burst(.42, .1, 3000, 9000) * .5


# ------------------------------------------------------------------- creatures

def growl(source, pitch, seconds, rough=31):
    x = load(source, pitch, False)
    x = np.tile(x, int(np.ceil(seconds * SR / len(x))))[:int(seconds * SR)]
    t = np.arange(len(x)) / SR
    rattle = .55 + .45 * np.sin(2 * np.pi * rough * t + 3 * np.sin(2 * np.pi * 2.3 * t))
    x = np.tanh(band(x, 70, 2600) / loudest(x) * 1.2) * rattle
    return (x + band(x, 70, 300) * .8) * shape(len(x), .08, .22)


def snarl(pitch, seconds):
    """The recorded dog growl is half a second long: chain overlapping, slightly retuned passes."""
    n = int(seconds * SR)
    out, at = np.zeros(n + SR), 0
    while at < n:
        x = rec("dog_growl", pitch * RNG.uniform(.95, 1.05))
        x = x * shape(len(x), .06, .1)
        out[at:at + len(x)] += x[:len(out) - at]
        at += int(len(x) - .09 * SR)
    return out[:n] * shape(n, .05, .25)


def zombie_death(source, pitch):
    x = load(source, pitch, False)
    t = np.arange(len(x)) / SR
    sag = np.interp(np.cumsum(1 - .28 * t / t[-1]), np.arange(len(x)), x)  # slows as the breath leaves
    gurgle = band(noise(len(x)), 250, 900) * (.5 + .5 * np.sin(2 * np.pi * 17 * t)) * np.exp(-t / .5) * .12
    return (sag / loudest(sag) * .3 + gurgle) * shape(len(x), .01, .4)


# ---------------------------------------------------------------------- build

def build():
    for key, spec in GUNS.items():
        save("gun_" + key, *gun(*spec), level=-7.5)
    save("gun_packed", packed(), level=-15)

    def boom(k):
        shot = load("gun_shotgun_1", .52 * k)
        layers = [(shot / loudest(shot), .4, 0), (burst(.9, .13, 45, 340, .002) * 1, .55, 0), (thunder(2.4), .5, .03),
                  (burst(.08, .01, 1800), .5, 0)]
        for _ in range(14):
            layers.append((burst(.06, RNG.uniform(.004, .02), 700, 6000), RNG.uniform(.03, .12), RNG.uniform(.25, 1.3)))
        real = rec("explosion", k, 2.8)
        return np.tanh(mix((mix(*layers), 1, 0), (real, .42, 0)) * 1.5)
    save("explosion", boom(1), boom(1.08), boom(.94), level=-6)
    t = times(4.2)
    nuke = mix((whoosh(1.0, 90, 2200, .9, .3), 1.4, 0), (boom(.7), 1.6, .8), (thunder(3.4, 1.4), .9, .8),
               (ring([1870, 2412], [.9, .7], 3), .03, .85), (rec("explosion", .74), .5, .8), (rec("thunder", .8, 3.2), .3, 1.1))
    save("nuke", nuke[:len(t)], level=-7)

    # Grenade and lure handling
    pin = mix((ring([3150, 4480, 6900], [.03, .05, .02], .25), .5, 0), (burst(.05, .004, 2500), .8, 0), (ring([2600, 5230], [.06, .03], .3), .45, .13), (burst(.04, .006, 1800), .6, .13))
    save("nade_pin", pin, level=-22)
    save("throw", whoosh(.34, 260, 2600), whoosh(.3, 300, 3000, .4), level=-24)
    save("nade_bounce", *[mix((ring(np.array([890, 1630, 2870, 4100]) * k, [.05, .04, .025, .015], .25), .35, 0), (burst(.06, .008, 300, 3000), 1, 0)) for k in (1, 1.12, .9)], level=-19)

    # Knife and body work
    save("knife_swing", *[mix((whoosh(.24, 500 * k, 5200 * k, .42, .17), 1, 0), (ring([5200 * k, 7400 * k], [.05, .03], .2), .02, .05)) for k in (1, 1.13, .9)], level=-20)
    flesh = [load(f"hit_flesh_{i}") for i in (1, 2, 3)]
    save("knife_hit", *[mix((f / loudest(f), .35, .012), (burst(.09, .014, 120, 900), .8, 0), (burst(.03, .003, 3000), .3, 0)) for f in flesh], level=-14)
    save("body_fall", *[mix((burst(.2, .035, 70, 420, .003), 1.2, 0), (burst(.25, .05, 500, 2600, .01), .22, .02), (burst(.16, .03, 80, 380, .004), .6, d)) for d in (.13, .19, .1)], level=-17)
    save("land", *[mix((burst(.16, .024, 90, 480, .002), 1.1, 0), (burst(.12, .02, 900, 4200, .004), .3, .01), (load(f"step_gravel_{i}"), .7, 0)) for i in (3, 4)], level=-19)
    save("gun_raise", *[mix((whoosh(.2, 400, 2400, .4, .25), .3, 0), (burst(.05, .006, 1200, 6000), .7, .09), (ring([1450 * k, 2900 * k], [.02, .012], .1), .25, .09), (burst(.04, .005, 1600, 7000), .5, .17)) for k in (1, 1.17)], level=-23)
    save("dry_fire", mix((burst(.03, .002, 1800), 1, 0), (ring([1900, 3350], [.012, .008], .08), .4, 0), (burst(.03, .003, 900, 5000), .4, .035)), level=-22)
    shell = load("reload_magin_1", 1.25)
    save("reload_shell", *[mix((shell[:int(.16 * SR)] / loudest(shell), .25, 0), (burst(.05, .006, 700 * k, 4200), .5, .03), (ring([1230 * k], [.02], .1), .15, .05)) for k in (1, 1.1, .92)], level=-20)

    # Boards, doors, impacts
    def snapped(crack, debris, k):
        return mix((rec(crack, k, .75), .3, 0), (splinter(k), .28, 0), (rec(debris, k), .13, .2))
    save("board_break", snapped("crack_1", "wood_falling_1", 1), snapped("crack_4", "wood_falling_3", .92),
         snapped("crack_5", "wood_falling_4", 1.05), snapped("crack_6", "wood_falling_1", .96), level=-13)

    def nailed(k):
        layers = [(rec("wood_slam_01", k), .26, 0)]
        for i, at in enumerate((.12, .27)):
            layers += [(rec(f"wood_hammer_0{i + 1}", k), .26, at), (rec("hammer_04", k * 1.05), .09, at)]
        return mix(*layers)
    save("board_fit", nailed(1), nailed(1.08), nailed(.93), level=-16)
    rattle = [(anvil(RNG, RNG.uniform(240, 420), .5), RNG.uniform(.2, .5), RNG.uniform(.3, 1.0)) for _ in range(6)]
    creak_t = times(1.1)
    f = 170 + 60 * np.sin(2 * np.pi * .8 * creak_t) + 25 * np.sin(2 * np.pi * 3.1 * creak_t)
    stick = np.maximum(0, np.sin(2 * np.pi * np.cumsum(f) / SR)) ** 9
    creak = band(stick * (1 + .5 * noise(len(stick))), 400, 3200) * shape(len(stick), .1, .3)
    save("gate_open", mix((rec("metal_open_01"), .24, 0), (rec("wood_squeak_01", .72), .15, .25), (creak, .25, .3), (rec("wood_slam_03", .85), .3, 1.0), (rec("metal_slam_01", .9), .22, 1.02), *[(x, g * .3, at) for x, g, at in rattle]), level=-13)
    save("impact_wood", *[mix((rec(f"wood_cracking_{i}", k), .2, 0), (wood(k, .03), .35, 0), (rec("wood_hammer_02", k), .12, 0)) for i, k in ((2, 1.1), (4, 1), (2, .9))], level=-16)
    save("impact_dirt", *[mix((burst(.14, .02 * k, 120, 900), 1, 0), (burst(.3, .06, 1500, 6000, .004), .12, .02)) for k in (1, 1.3, .8)], level=-17)

    # Power, loops, water
    hum_t = times(2.8)
    spin = np.cumsum(np.interp(hum_t, [0, 1.6, 2.8], [18, 100, 100])) / SR
    hum = sum(np.sin(2 * np.pi * spin * k) / k for k in (1, 2, 3, 5, 7)) * np.interp(hum_t, [0, .5, 2, 2.8], [0, .5, 1, 0])
    save("power_on", mix((rec("switch_on", .7), .5, 0), (rec("metal_slam_01", .8), .25, 0), (band(hum, 60, 1800), .22, .15), (arc(.5), .3, .22), (rec("machine_1") * np.minimum(1, times(20)[:len(rec("machine_1"))] / 1.6), .1, .3))[:int(3.4 * SR)] * shape(int(3.4 * SR), .0005, 1.2), level=-11)
    save("electric", arc(.32), arc(.22), arc(.42), level=-17)

    def generator(seconds):
        n = int(seconds * SR)
        return rec("machine_1")[:n] * .2 + rec("machine_4", .9)[:n] * .08
    save("generator_loop", loopable(generator, 4), level=-20, loop=True)

    def rain(seconds):
        return rec("rain", low=160)[:int(seconds * SR)]
    save("rain_loop", loopable(rain, 14, 1.2), level=-24, loop=True)

    def fire(seconds):
        n = int(seconds * SR)
        t = np.arange(n) / SR
        flicker = 1 + .5 * band(noise(n), high=6) / .012
        x = band(noise(n), 60, 420) * .22 * np.clip(flicker, .3, 2.5) + band(noise(n), 900, 5000) * .02
        # The fireplace recording is short, so overlap random stretches of it.
        real = rec("fire", low=110)
        size = int(1.6 * SR)
        window = np.sin(np.linspace(0, np.pi, size)) ** 2
        for i in range(-size // 2, n, size // 2):
            k = RNG.integers(0, len(real) - size)
            a, b = max(0, i), min(n, i + size)
            x[a:b] += (real[k:k + size] * window)[a - i:b - i] * .16
        for _ in range(int(seconds * 5)):
            i = RNG.integers(0, n - 3000)
            pop = burst(.05, RNG.uniform(.001, .006), RNG.uniform(700, 2500), 9000)
            x[i:i + len(pop)] += pop * RNG.exponential(.32)
        return x
    save("fire_loop", loopable(fire, 8, .8), level=-20, loop=True)

    def glow(seconds):
        t = times(seconds)
        return sum(np.sin(2 * np.pi * f * t) * (1 + .5 * np.sin(2 * np.pi * r * t)) for f, r in ((587.5, .5), (880, .75), (1174.75, 1), (293.75, .25))) * .1
    x = glow(4)
    save("prize_loop", x, level=-24, loop=True)
    save("step_water", *[mix((rec(f"step_wet_{i}", k), .2, 0), (rec(f"splash_{9 + i % 2}", k), .12, .03), (burst(.25, .04, 350, 2200, .012), .3, 0))
                         for i, k in ((1, 1), (2, .95), (3, 1), (1, .88))], level=-19)

    # Shopping
    save("buy", mix((ring([2093, 4186, 6300], [.12, .06, .03], .4), .3, 0), (burst(.03, .003, 2500), .5, 0), (ring([2794, 5588, 8300], [.22, .1, .05], .6), .3, .085), (burst(.12, .02, 300, 2500), .3, .02)), level=-19)
    t = times(.3)
    buzz = np.tanh(3 * (np.sin(2 * np.pi * 146 * t) + np.sin(2 * np.pi * 155 * t))) * shape(len(t), .004, .05)
    save("deny", band(mix((buzz[:int(.11 * SR)], 1, 0), (buzz[:int(.17 * SR)], 1, .14)), 120, 1500), level=-21)
    gulp = [(ring([f], [.035], .12), .8, at) for f, at in ((330, .42), (300, .66), (360, .9))]
    fizz = times(1.3)
    save("drink", mix((ring([3400, 5200], [.05, .03], .2), .3, 0), (burst(.05, .006, 1500), .9, 0),
                      (band(noise(len(fizz)), 4500) * np.exp(-fizz / .4), .16, .04), *gulp, *[(burst(.05, .012, 250, 1300), .5, at) for _, _, at in gulp]), level=-18)
    lid = mix((creak[:int(.6 * SR)] * shape(int(.6 * SR), .02, .15), .8, 0), (wood(.8, .05), .9, .5), (whoosh(1.0, 700, 6000, .5, .3), .25, .15))
    save("box_open", lid, level=-16)
    press_t = times(1.9)
    servo = band(np.sign(np.sin(2 * np.pi * np.cumsum(np.interp(press_t, [0, .5, 1.3, 1.9], [90, 340, 300, 80])) / SR)), 200, 2400) * shape(len(press_t), .1, .3)
    save("pack", mix((servo, .18, 0), *[(anvil(RNG, 260, .5), .8, at) for at in (.35, .72, 1.09)], (arc(.5), .7, 1.3), (packed(), .8, 1.55), (ring([1174, 1760, 2349], [.5, .4, .3], 1.2), .3, 1.6)), level=-13)

    # Down and back up
    t = times(1.5)
    fall = np.sin(2 * np.pi * np.cumsum(420 * np.exp(-t / .6) + 60) / SR) * np.exp(-t / .5)
    save("down", mix((fall, .5, 0), (burst(.3, .05, 70, 420), 1.6, 0), (whoosh(1.4, 120, 1200, .3, .3), .8, 0)), level=-13)
    t = times(1.6)
    save("revive", mix((whoosh(.9, 300, 4200, .85, .35), .7, 0), *[(ring([f, f * 2], [.5, .25], 1.2), .25, .55 + .09 * i) for i, f in enumerate((440, 587, 880))]), level=-17)

    # The giant, the arrival of the hell mussen and the dead
    save("giant_growl", *[mix((snarl(k, len(x) / SR), .3, 0), (x, .32, 0)) for k, x in ((.8, growl("zombie_voice_4", .78, 1.2)), (.7, growl("zombie_voice_6", .82, 1.5, 27)), (.9, growl("zombie_attack_3", .7, 1.1, 36)))], level=-14)
    bolt = rec("thunder", 1.1)
    bolt = bolt[max(0, np.argmax(np.abs(bolt)) - 900):][:int(2.6 * SR)] * shape(int(2.6 * SR), .004, 1.4)
    strike = mix((arc(.35), .7, 0), (burst(.2, .02, 800), 1.0, 0), (bolt, .4, .02))
    save("sparrow_spawn", strike, mix((arc(.25), .6, 0), (burst(.2, .03, 600), .9, .01), (resample_poly(bolt, 1000, 880), .4, .03)), level=-11)
    save("zombie_death", zombie_death("zombie_voice_1", .86), zombie_death("zombie_voice_2", .82), zombie_death("zombie_voice_3", .9), zombie_death("zombie_hurt_2", .74), level=-13)
    save("zombie_sprint", *[np.tanh(load(s, k, False) / loudest(load(s, k, False)) * .8) for s, k in (("zombie_attack_1", 1.14), ("zombie_attack_3", 1.1), ("zombie_voice_6", 1.24))], level=-12)

    # Extra groans, numbered after the original recordings (5 never existed)
    save("zombie_voice", *[rec(n, k, low=75) * .3 for n, k in (("moan_1", 1), ("moan_2", 1), ("moan_4", .96), ("ghoul_1", 1), ("ghoul_3", .97), ("ghoul_4", 1))], level=-12, first=7)

    # Menu
    save("ui_move", mix((ring([1320], [.012], .07), .5, 0), (burst(.02, .002, 2000), .4, 0)), level=-30)
    save("ui_select", mix((wood(1.7, .02), .5, 0), (ring([660, 990], [.07, .05], .3), .5, .005)), level=-22)

    ray()
    wind()
    more()
    birds()
    pigs()
    write_manifest()


def ray():
    """The Ray Gun, synthesised from scratch. It has its own random stream, so the rest stays the same."""
    global RNG
    RNG = np.random.default_rng(1905)

    def sweep(seconds, top, bottom, fall, wobble=0.0, ratio=1.5, depth=1.0):
        t = times(seconds)
        f = bottom + (top - bottom) * np.exp(-t / fall)
        phase = 2 * np.pi * np.cumsum(f * (1 + wobble * np.sin(2 * np.pi * 31 * t))) / SR
        return t, np.sin(phase + depth * np.exp(-t / (fall * 2)) * np.sin(phase * ratio))

    def shot(k):
        t, body = sweep(.62, 1900 * k, 210 * k, .062, .012, 1.5, 1.7)
        _, second = sweep(.62, 1930 * k, 316 * k, .075, .02, .5, .8)
        voice = (body + .5 * second) * np.exp(-t / .13)
        # The coils ring on after the discharge.
        coils = ring([1318 * k, 1975 * k, 2960 * k], [.16, .11, .07], .6)
        return np.tanh(mix((voice / loudest(voice), .34, 0), (burst(.16, .03, 90, 480, .001), .5, 0), (burst(.05, .004, 2600), .35, 0),
                           (coils / loudest(coils), .05, .02), (arc(.3), .10, .03)) * 1.5)
    save("gun_straal", shot(1), shot(1.035), shot(.97), level=-8)

    def blast(k):
        t, drop = sweep(.8, 620 * k, 58, .09, .05, 1.41, 2.2)
        layers = [(burst(.7, .09, 45, 380, .002), 1.1, 0), (drop * np.exp(-t / .2), .36, 0), (burst(.06, .006, 1500), .4, 0),
                  (burst(.8, .2, 500, 2600, .01), .10, .02), (arc(.45), .22, .05)]
        for _ in range(9):
            layers.append((ring([RNG.uniform(1500, 4200)], [.03], .1), RNG.uniform(.02, .06), RNG.uniform(.08, .5)))
        return np.tanh(mix(*layers) * 1.4)
    save("ray_blast", blast(1), blast(1.07), blast(.93), level=-8)

    t = times(.75)
    f = 180 + 640 * (t / .75) ** 1.6
    hum = np.sin(2 * np.pi * np.cumsum(f) / SR + .9 * np.sin(np.pi * np.cumsum(f) / SR)) * shape(len(t), .08, .12)
    save("ray_charge", mix((hum, .3, 0), (arc(.3), .16, .3), (ring([880, 1760], [.25, .12], .5), .16, .66)), level=-20)


def wind():
    """The Klap v/d molenwiek, synthesised from scratch: a clap of thunder made of air, and the sails running down after it."""
    global RNG
    RNG = np.random.default_rng(1908)

    def gust(k):
        n = int(1.7 * SR)
        t = np.arange(n) / SR
        clap = mix((burst(1.7, .07, 32, 190, .003), 1.2, 0), (burst(.3, .02, 180, 1400, .001), .55, 0))[:n]
        # Air rushing past: loud at once, sinking in pitch as it goes.
        rush = band(noise(n), 160 * k, 900 * k) * np.exp(-t / .22) + band(noise(n), 700 * k, 3200 * k) * np.exp(-t / .10) * .7
        howl = np.sin(2 * np.pi * np.cumsum(150 * k + 330 * k * np.exp(-t / .25)) / SR + 1.6 * np.interp(t, np.linspace(0, 1.7, 60), RNG.uniform(-1, 1, 60)))
        howl = howl * np.exp(-t / .3) * shape(n, .02, .3)
        # Each sail that passes pushes a puff of air: fast at first, then slower.
        beat = np.clip(np.sin(2 * np.pi * np.cumsum(5 + 17 * np.exp(-t / .5)) / SR), 0, 1) ** 2
        flaps = band(noise(n), 120, 700) * beat * np.exp(-t / .55) * shape(n, .15, .4)
        return np.tanh(mix((clap / loudest(clap), .5, 0), (rush / loudest(rush), .30, .004), (howl / loudest(howl), .07, .01),
                           (flaps / loudest(flaps), .10, 0), (wood(.6, .05), .10, .01)) * 1.5)
    save("gun_wiek", gust(1), gust(1.05), gust(.95), level=-7)

    # A new bottle: the valve clicks, air streams in, the sails turn once.
    n = int(1.1 * SR)
    t = np.arange(n) / SR
    hiss = band(noise(n), 1200, 5200) * shape(n, .03, .5) * np.exp(-t / .3)
    beat = np.clip(np.sin(2 * np.pi * np.cumsum(9 * np.exp(-t / .7)) / SR), 0, 1) ** 2
    turn = band(noise(n), 140, 800) * beat * shape(n, .1, .4)
    save("wind_charge", mix((ring([1240, 2310], [.03, .02], .2), .25, 0), (burst(.04, .004, 1500), .4, 0), (hiss / loudest(hiss), .22, .03),
                            (turn / loudest(turn), .30, .1)), level=-19)


def more():
    global RNG
    for seed, guns in ((1927, MORE), (1942, MORE_TOO), (1961, MORE_POOR)):
        RNG = np.random.default_rng(seed)
        for key, spec in guns.items():
            save("gun_" + key, *gun(*spec), level=-7.5)


def birds():
    """The hell mussen: real sparrows and an eagle tuned down to the size of the bird, over wings as
    wide as a car. And the mussenvoer they and the dead come for."""
    global RNG
    RNG = np.random.default_rng(1953)

    def chirp(i, k, sag=.12):
        # Tuned down two octaves a sparrow is a large animal; the drop at the end makes it a threat.
        x = rec(f"chirp_{i}", k)
        x = np.interp(np.cumsum(1 - sag * np.arange(len(x)) / len(x)), np.arange(len(x)), x)
        x = np.tanh(x / loudest(x) * 1.1) * shape(len(x), .006, .06)
        t = np.arange(len(x)) / SR
        return x * (.72 + .28 * np.sin(2 * np.pi * 44 * t)) * .3

    def scream(k, seconds, at=0.0):
        x = rec("eagle", k, low=350)[int(at * SR):]
        x = x[:int(seconds * SR)]
        return np.tanh(x / loudest(x) * .9) * shape(len(x), .012, seconds * .35) * .3

    def wing(i, k, high=2600):
        x = rec(f"wing_{i}", k, low=45, high=high)
        return x * shape(len(x), .004, .2) * .25

    def seeds(n, seconds, low, high, decay=.004, bunch=1.0):
        """Many small dry shells knocking together."""
        layers = [(np.zeros(int(seconds * SR)), 1, 0)]
        for _ in range(n):
            k = RNG.uniform(low, high)
            layers.append((ring([k, k * 1.7], [decay, decay * .5], .03) + .6 * burst(.03, decay * .4, low, 9000),
                           RNG.uniform(.04, .3), seconds * .9 * RNG.random() ** bunch))
        return mix(*layers)

    # On its round: a couple of short calls, never quite the same.
    save("sparrow_chirp", mix((chirp(1, .34), 1, 0), (chirp(3, .37), .8, .42)), mix((chirp(2, .31), 1, 0), (chirp(4, .33), .7, .36), (chirp(1, .36), .8, .84)),
         chirp(5, .42, .2), mix((chirp(4, .3), 1, 0), (chirp(5, .46, .2), .6, .5)), level=-17)
    # The warning before a dive: the scream, and air tearing past folded wings.
    save("sparrow_dive", *[mix((scream(k, 1.25, at), 1, 0), (chirp(c, .4, .3), .5, .02), (whoosh(1.35, 260, 3600, .72, .3), .32, .1))
                           for k, at, c in ((.86, .25, 5), (.78, .3, 2), (.93, .2, 1))], level=-12)
    # Claws and wings in the face.
    save("sparrow_strike", *[mix((scream(k, .42, .7), .9, 0), (wing(w, 1.15), 1.1, .03), (burst(.05, .004, 1400), .6, .10), (burst(.05, .004, 1700), .5, .145), (burst(.16, .03, 90, 500), .9, .1))
                             for k, w in ((1.05, 1), (.97, 2), (1.12, 3))], level=-11)
    save("sparrow_hurt", *[mix((chirp(c, k, .35), 1, 0), (scream(1.25 * k / .5, .22, .8), .6, .01)) for c, k in ((5, .56), (2, .48), (1, .52))], level=-15)
    # The whole flock, somewhere above the clouds.
    def flock(k):
        layers = [(scream(.62 * k, 2.2, .1), .7, .25)]
        for _ in range(26):
            layers.append((chirp(RNG.integers(1, 6), RNG.uniform(.32, .52) * k), RNG.uniform(.15, .55), 2.7 * RNG.random()))
        layers += [(wing(RNG.integers(1, 4), RNG.uniform(.8, 1)), .35, .28 * i + RNG.uniform(0, .08)) for i in range(9)]
        x = mix(*layers)
        return mix((x, 1, 0), (band(x, high=1500), .35, .21), (band(x, high=950), .2, .47), (band(x, high=600), .12, .8))
    save("sparrow_call", flock(1), flock(.92), flock(1.07), level=-14)
    save("sparrow_wing", wing(1, 1.05), wing(2, 1), wing(3, 1.1), wing(4, .9), level=-19)

    # Mussenvoer: the bag bursting open, beaks picking, and teeth on a cherry pit.
    save("feed_spill", mix((burst(.12, .02, 500, 5200), .5, 0), (seeds(130, .75, 1500, 5200, .005, 2.2), .9, .01), (burst(.3, .08, 900, 4200, .02), .25, .02)), level=-17)
    save("feed_peck", *[mix(*[(mix((wood(2.3, .012), .5, 0), (seeds(7, .09, 1900, 5200), .8, .004)), RNG.uniform(.6, 1), at) for at in gaps])
                        for gaps in ((0, .13, .31), (0, .17), (0, .11, .23, .41))], level=-20)
    save("feed_chew", *[mix(*[(mix((burst(.07, .012, 700, 4200), .7, 0), (ring([k * 1150, k * 2100], [.008, .005], .05), .5, .004), (burst(.05, .02, 120, 420), .4, .02)), RNG.uniform(.5, 1), at + RNG.uniform(0, .03))
                              for at in np.arange(count) * .19]) for k, count in ((1, 4), (.85, 3), (1.15, 5))], level=-20)


def pigs():
    """The zombie farmer and his hell pigs: real pigs, slowed down to the size of a boar, with a fire in the chest."""
    global RNG
    RNG = np.random.default_rng(1847)

    def voice(name, k, seconds=None, at=0.0, drive=1.1, sag=0.0, rough=0.0):
        x = rec(name, k, low=70, high=9000)[int(at * SR):]
        if seconds:
            x = x[:int(seconds * SR)]
        if sag:
            x = np.interp(np.cumsum(1 - sag * np.arange(len(x)) / len(x)), np.arange(len(x)), x)
        x = np.tanh(x / loudest(x) * drive) * shape(len(x), .006, min(.18, len(x) / SR * .4))
        t = np.arange(len(x)) / SR
        x = x * (1 - rough + rough * np.sin(2 * np.pi * 37 * t + 2 * np.sin(2 * np.pi * 3 * t)))
        # A second voice under it, an octave down.
        low = band(np.interp(np.arange(len(x)) * .5, np.arange(len(x)), x), 50, 420)
        return (x + low * .55) * .3

    def thud(k=1.0, power=1.0):
        return mix((burst(.18, .030, 45 * k, 190 * k, .002), 1.5 * power, 0), (burst(.09, .014, 260 * k, 1500 * k), .55, .002), (burst(.22, .05, 1400, 5200, .004), .09, .01))

    def rake(seconds):
        """A hoof dragged through wet gravel."""
        n = int(seconds * SR)
        grit = (RNG.random(n) ** 24) * np.sign(noise(n))
        x = band(noise(n) * .25 + grit * 2.2, 500, 5200) + band(noise(n), 90, 420) * .5
        return x / loudest(x) * .22 * shape(n, .03, seconds * .5)

    save("pig_grunt", voice("pig_4", .82, rough=.2), voice("pig_snort_1", .8), voice("pig_5", .86, 1.3), voice("pig_snort_2", .78), voice("pig_3", .95, .9, rough=.2), level=-18)
    # The warning before a run: it snorts and rakes the ground twice.
    save("pig_scrape", *[mix((rake(.24), .9, .02), (rake(.27), 1, .36), (voice(v, k, .75, at, 1.4, rough=.3), 1.1, .05), (thud(1.2), .3, .30))
                         for v, k, at in (("pig_3", .80, 0), ("pig_angry", .78, .05), ("pig_snort_2", .72, .12))], level=-13)
    save("pig_charge", *[mix((voice(v, k, 1.15, at, 1.7, rough=.18), 1, 0), (voice("pig_3", .7, .8, .1, 1.5, rough=.35), .5, .02))
                         for v, k, at in (("pig_squeal_1", .80, .1), ("pig_squeal_2", .84, 1.1), ("pig_squeal_1", .74, 1.0))], level=-12)
    save("pig_hurt", voice("pig_1", .86, .6), voice("pig_2", .84, .6, .05), voice("pig_squeal_1", .9, .45, 1.6), voice("pig_squeal_2", .92, .5, 1.6), level=-15)
    save("pig_death", *[mix((voice(v, k, 1.2, at, 1.5, .5), 1, 0), (voice("pig_breath", .7, 1.0), .5, .75)) for v, k, at in (("pig_squeal_1", .82, .5), ("pig_2", .74, 0), ("pig_squeal_2", .80, 1.2))], level=-14)
    save("pig_hoof", *[mix((thud(k), 1, 0), (thud(k * 1.15), .75, gap)) for k, gap in ((1, .055), (.9, .07), (1.12, .05), (.96, .062))], level=-19)
    # Into a wall, or into you.
    save("pig_ram", *[mix((thud(k * .8, 1.6), 1.2, 0), (wood(.62 * k, .05), .35, .003), (voice("pig_1", .78 * k, .4), .5, .04)) for k in (1, .9, 1.08)], level=-11)
    # The whole sty, far off: he is coming.
    def sty(seed):
        layers = [(voice("pig_squeal_1", .72, 2.2, 0, 1.3), .7, .35), (voice("pig_angry", .7, 2.6, .2), .6, 1.0)]
        for _ in range(9):
            v = ("pig_1", "pig_2", "pig_4", "pig_5", "pig_snort_1", "pig_snort_2")[RNG.integers(6)]
            layers.append((voice(v, RNG.uniform(.68, .9)), RNG.uniform(.25, .6), 2.6 * RNG.random()))
        x = mix(*layers)
        return mix((x, 1, 0), (band(x, high=1500), .35, .19), (band(x, high=900), .22, .43), (band(x, high=600), .12, .77))
    save("pig_call", sty(1), sty(2), level=-14)
    # Wooden shoes, and iron tines through the air.
    save("clog_step", *[mix((rec(f"clog_{i}", .86, .22), .3, 0), (burst(.1, .016, 80, 380, .002), .5, .001)) for i in (1, 2, 3, 4)], level=-19)
    save("fork_thrust", *[mix((whoosh(.34, 420 * k, 5200, .5, .2), 1, 0), (ring([2350 * k, 3820 * k, 5430 * k], [.16, .10, .06], .4), .05, .13), (wood(1.5 * k, .02), .12, .02)) for k in (1, .92, 1.1)], level=-16)


def throwables():
    """Flashbangs and smoke for matches between players, synthesised from scratch."""
    global RNG
    RNG = np.random.default_rng(1975)

    def bang(k):
        # A hard dry crack without the low roll of a grenade, and the street answering it.
        crack = mix((burst(.35, .006, 900, 14000, .0002), 1.3, 0), (burst(.4, .028, 260 * k, 4200), .9, 0), (burst(.5, .07, 60, 240 * k, .001), .7, 0),
                    (ring([2900 * k, 4700 * k], [.03, .02], .2), .25, 0))
        crack = np.tanh(crack / loudest(crack) * 1.3)
        return mix((crack, 1, 0), (band(crack, high=2600), .22, .11), (band(crack, high=1700), .15, .23), (band(crack, high=1000), .1, .41),
                   (burst(1.5, .4, 90, 900, .02), .035, .03))
    save("flash_bang", bang(1), bang(.92), bang(1.08), level=-7)

    # What it leaves in your ears.
    n = int(3.2 * SR)
    t = np.arange(n) / SR
    tone = sum(g * np.sin(2 * np.pi * f * t + p) for f, g, p in ((3150, 1, 0), (3163, .6, 1), (4720, .22, 2)))
    save("flash_ring", tone * np.exp(-t / .95) * shape(n, .05, .8), level=-21)

    # The fuse pops, and the canister hisses while the cloud grows.
    def hiss(k):
        n = int(3.4 * SR)
        t = np.arange(n) / SR
        wobble = 1 + .22 * np.interp(t, np.linspace(0, 3.4, 90), RNG.uniform(-1, 1, 90))
        air = band(noise(n), 1500 * k, 8200) * .7 + band(noise(n), 350 * k, 1500 * k) * .6
        air = air * wobble * np.exp(-t / 1.3) * shape(n, .05, 1)
        return mix((burst(.2, .022, 140, 1500), 1.4, 0), (burst(.05, .004, 2000), .7, 0), (air / loudest(air), .34, .02))
    save("smoke_pop", hiss(1), hiss(.9), level=-15)


def glass():
    """A pane that is shot out, and the pieces that land a moment later."""
    global RNG
    RNG = np.random.default_rng(2026)

    def pane(broken, fall, k):
        return mix((rec(f"glass_break_{broken}", k), .3, 0), (burst(.05, .004, 2500), .35, 0), (rec(f"glass_fall_{fall}", k * 1.05), .1, .28))
    save("glass_break", pane(1, 2, 1), pane(3, 4, .95), pane(4, 2, 1.06), pane(6, 4, 1), level=-14)


def write_manifest():
    path = OUT / "manifest.json"
    manifest = json.loads(path.read_text())
    manifest["roles"].update(ROLES)
    path.write_text(json.dumps(manifest, indent=2) + "\n", newline="\n")
    print(sum(map(len, ROLES.values())), "clips in", len(ROLES), "roles")


def arc(seconds):
    """Electric discharge: 100 Hz mains bursts of hard crackle."""
    t = times(seconds)
    gate = (np.sin(2 * np.pi * 100 * t + 2 * np.sin(2 * np.pi * 7 * t)) > .35) * (np.repeat(RNG.random(len(t) // 400 + 1), 400)[:len(t)] > .3)
    x = band(noise(len(t)) * gate, 1100, 9500) + np.tanh(4 * np.sin(2 * np.pi * 100 * t)) * .12 * gate
    return x * shape(len(t), .002, seconds * .4)


if __name__ == "__main__":
    if "ray" in sys.argv:
        ray()
        write_manifest()
    elif "wind" in sys.argv:
        wind()
        write_manifest()
    elif "birds" in sys.argv:
        birds()
        write_manifest()
    elif "pigs" in sys.argv:
        pigs()
        write_manifest()
    elif "throwables" in sys.argv:
        throwables()
        write_manifest()
    elif "glass" in sys.argv:
        glass()
        write_manifest()
    elif "more" in sys.argv:
        more()
        write_manifest()
    else:
        build()
