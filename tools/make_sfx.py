"""Build the layered sound effects from synthesis plus the CC0 recordings already in Resources/Audio.

Outputs mono 44.1 kHz PCM16 WAVs next to the recordings and adds their roles to manifest.json.
Recorded sources are only read, never changed; CREDITS.md lists which ones each output uses.

    pip install numpy scipy
    python tools/make_sfx.py
"""
import json
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import resample_poly

from make_music import OUT, SR, anvil, band, shape, tick, times

RNG = np.random.default_rng(20261223)
ROLES = {}


# -------------------------------------------------------------------- helpers

def load(name, pitch=1.0, trim=True):
    rate, data = wavfile.read(OUT / f"{name}.wav")
    assert rate == SR and data.ndim == 1
    x = data / 32768
    if trim:  # start on the transient, not on the pre-roll of the recording
        first = np.argmax(np.abs(x) > .16 * np.abs(x).max())
        x = x[max(0, first - 60):]
    return x if pitch == 1 else resample_poly(x, 1000, int(1000 * pitch))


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


def save(role, *variants, level=-14, loop=False):
    """Match the loudest 50 ms across variants so no take jumps out, then limit softly."""
    ROLES[role] = []
    for i, x in enumerate(variants, 1):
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


def howl(low, high, seconds):
    """Glottal pulse through dog-like formants, rising and sagging."""
    t = times(seconds)
    u = t / seconds
    f = low + (high - low) * np.interp(u, [0, .18, .6, 1], [0, 1, .92, .25]) + 5 * np.sin(2 * np.pi * 5.1 * t) * u
    phase = 2 * np.pi * np.cumsum(f * (1 + .006 * band(noise(len(t)), high=30) * 20)) / SR
    source = sum(np.sin(phase * k) / k ** 1.25 for k in range(1, 15)) + band(noise(len(t)), 500, 3500) * .14
    voice = band(source, 330, 760) + band(source, 900, 1500) * .5 + source * .12
    e = shape(len(t), .22, seconds * .38)
    dry = voice * e
    far = mix((dry, 1, 0), (band(dry, high=1400), .35, .19), (band(dry, high=900), .22, .43), (band(dry, high=600), .12, .74))
    return far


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
        return np.tanh(mix(*layers) * 1.7)
    save("explosion", boom(1), boom(1.08), boom(.94), level=-6)
    t = times(4.2)
    nuke = mix((whoosh(1.0, 90, 2200, .9, .3), 1.4, 0), (boom(.7), 1.6, .8), (thunder(3.4, 1.4), .9, .8),
               (ring([1870, 2412], [.9, .7], 3), .03, .85))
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
    save("board_break", splinter(1), splinter(.88), splinter(1.14), level=-13)

    def nailed(k):
        layers = [(wood(1.1 * k, .03), 1, 0)]
        for i, at in enumerate((.12, .27)):
            layers += [(wood(1.5 * k + .1 * i, .02), .7, at), (ring([2480 * k, 3910 * k], [.05, .03], .2), .16, at)]
        return mix(*layers)
    save("board_fit", nailed(1), nailed(1.08), nailed(.93), level=-16)
    rattle = [(anvil(RNG, RNG.uniform(240, 420), .5), RNG.uniform(.2, .5), RNG.uniform(.3, 1.0)) for _ in range(6)]
    creak_t = times(1.1)
    f = 170 + 60 * np.sin(2 * np.pi * .8 * creak_t) + 25 * np.sin(2 * np.pi * 3.1 * creak_t)
    stick = np.maximum(0, np.sin(2 * np.pi * np.cumsum(f) / SR)) ** 9
    creak = band(stick * (1 + .5 * noise(len(stick))), 400, 3200) * shape(len(stick), .1, .3)
    save("gate_open", mix((creak, .9, .1), (wood(.6, .07), 1.1, 0), (burst(.4, .07, 60, 380), .9, .95), (wood(.5, .08), .9, .97), *rattle), level=-13)
    save("impact_wood", *[mix((wood(k, .03), .9, 0), (burst(.06, .008, 1500, 8000), .7, 0)) for k in (1.2, 1.4, 1.05)], level=-16)
    save("impact_dirt", *[mix((burst(.14, .02 * k, 120, 900), 1, 0), (burst(.3, .06, 1500, 6000, .004), .12, .02)) for k in (1, 1.3, .8)], level=-17)

    # Power, loops, water
    hum_t = times(2.8)
    spin = np.cumsum(np.interp(hum_t, [0, 1.6, 2.8], [18, 100, 100])) / SR
    hum = sum(np.sin(2 * np.pi * spin * k) / k for k in (1, 2, 3, 5, 7)) * np.interp(hum_t, [0, .5, 2, 2.8], [0, .5, 1, 0])
    save("power_on", mix((anvil(RNG, 180, .8), 1.4, 0), (burst(.2, .03, 100, 900), 1.6, 0), (band(hum, 60, 1800), .3, .15), (arc(.5), .5, .22), (arc(.3), .4, .9)), level=-11)
    save("electric", arc(.32), arc(.22), arc(.42), level=-17)

    def generator(seconds):
        t = times(seconds)
        body = sum(np.sin(2 * np.pi * 50 * k * t + k) / k ** .8 for k in (1, 2, 3, 4, 6, 8))
        chug = .7 + .3 * np.sin(2 * np.pi * 12.5 * t) ** 3
        return body * chug * .3 + band(noise(len(t)), 200, 1400) * chug * .22
    save("generator_loop", loopable(generator, 4), level=-20, loop=True)

    def rain(seconds):
        n = int(seconds * SR)
        x = band(noise(n), 700, 7500) * .1 + band(noise(n), 250, 900) * .05
        for _ in range(int(seconds * 95)):  # drops on leaves, paving and puddles
            i, k = RNG.integers(0, n - 2600), RNG.uniform(900, 4800)
            t = np.arange(2500) / SR
            x[i:i + 2500] += np.sin(2 * np.pi * (k + 9000 * t) * t) * np.exp(-t / RNG.uniform(.002, .009)) * RNG.exponential(.09)
        return x
    save("rain_loop", loopable(rain, 14, 1.2), level=-24, loop=True)

    def fire(seconds):
        n = int(seconds * SR)
        t = np.arange(n) / SR
        flicker = 1 + .5 * band(noise(n), high=6) / .012
        x = band(noise(n), 60, 420) * .22 * np.clip(flicker, .3, 2.5) + band(noise(n), 900, 5000) * .02
        for _ in range(int(seconds * 13)):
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
    save("step_water", *[mix((burst(.3, .05, 350 * k, 2600, .012), 1, 0), *[(ring([RNG.uniform(500, 1500)], [.02], .1), .12, RNG.uniform(.03, .24)) for _ in range(6)]) for k in (1, 1.2, .85, 1.1)], level=-19)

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

    # Hounds and the dead
    bark = lambda i, k: load(f"amb_dog_{i}", k)
    save("hound_growl", growl("zombie_voice_4", .78, 1.2), growl("zombie_voice_6", .82, 1.5, 27), growl("zombie_attack_3", .7, 1.1, 36), level=-14)
    save("hound_bite", *[mix((np.tanh(bark(i, k) / loudest(bark(i, k)) * .5), 1, 0), (growl("zombie_attack_3", .95, .5, 40), .6, .02), (burst(.03, .003, 1500), .7, .16), (burst(.03, .003, 1700), .6, .2)) for i, k in ((1, .8), (2, .78), (3, .84))], level=-11)

    def yelp(k):
        t = times(.42)
        f = (620 + 900 * np.exp(-((t - .07) / .05) ** 2)) * k * np.exp(-t * .8)
        ph = 2 * np.pi * np.cumsum(f) / SR
        return (sum(np.sin(ph * j) / j for j in range(1, 7)) + band(noise(len(t)), 900, 4000) * .3) * np.exp(-t / .13) * shape(len(t), .012, .08)
    save("hound_yelp", yelp(1), yelp(1.12), yelp(.9), level=-15)
    save("hound_howl", howl(210, 420, 3.2), howl(180, 365, 3.8), howl(230, 470, 2.7), level=-14)
    strike = mix((arc(.35), 1.2, 0), (burst(.2, .02, 800), 1.6, 0), (thunder(2.6, 1.3), .9, .03))
    save("hound_spawn", strike, mix((arc(.25), 1.1, 0), (burst(.2, .03, 600), 1.4, .01), (thunder(2.2, 1.4), .9, .04)), level=-11)
    save("zombie_death", zombie_death("zombie_voice_1", .86), zombie_death("zombie_voice_2", .82), zombie_death("zombie_voice_3", .9), zombie_death("zombie_hurt_2", .74), level=-13)
    save("zombie_sprint", *[np.tanh(load(s, k, False) / loudest(load(s, k, False)) * .8) for s, k in (("zombie_attack_1", 1.14), ("zombie_attack_3", 1.1), ("zombie_voice_6", 1.24))], level=-12)

    # Menu
    save("ui_move", mix((ring([1320], [.012], .07), .5, 0), (burst(.02, .002, 2000), .4, 0)), level=-30)
    save("ui_select", mix((wood(1.7, .02), .5, 0), (ring([660, 990], [.07, .05], .3), .5, .005)), level=-22)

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
    build()
