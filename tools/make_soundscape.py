"""Build the gunshots, their echoes in every kind of space, voices, footsteps and village sounds from
the public domain recordings in tools/audio_sources (sources are listed in Resources/Audio/CREDITS.md).

A shot in the game is made of layers that play together:
  gun_*     the dry shot: a near and a further microphone, with extra weight and snap
  tail_*    what the surroundings give back, per space and per size of gun
  action_*  the moving parts of the weapon
  far_*     what someone else's shot sounds like across the village

Writes Ogg Vorbis files and their Unity .meta files, and adds the roles to manifest.json.

    pip install numpy scipy
    python tools/make_soundscape.py           everything (ffmpeg on PATH)
    python tools/make_soundscape.py guns      only one part: guns, tails, voices, steps or village
"""
import hashlib
import json
import subprocess
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve, resample_poly

from make_music import OUT, SR, band, shape

SOURCES = Path(__file__).resolve().parent / "audio_sources"
ROLES = {}
RNG = np.random.default_rng(1870)

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: {quality}
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


# -------------------------------------------------------------------- helpers
# Every sound is an array of samples by channels.

@lru_cache(None)
def _read(path, channels):
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", path, "-f", "f32le", "-ac", str(channels), "-ar", str(SR), "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float).reshape(-1, channels)


def rec(name, channels=1, pitch=1.0):
    x = _read(str(SOURCES / f"{name}.ogg"), channels)
    return pitched(x, pitch).copy()


def shipped(name):
    rate, data = wavfile.read(OUT / f"{name}.wav")
    assert rate == SR and data.ndim == 1
    return data[:, None] / 32768


def pitched(x, pitch):
    return x if pitch == 1 else resample_poly(x, 1000, round(1000 * pitch), axis=0)


def loudest(x):
    """Level of the loudest 50 ms."""
    power = (x ** 2).mean(1)
    n = min(len(power), int(.05 * SR))
    return np.sqrt(np.convolve(power, np.ones(n) / n, "valid").max()) + 1e-9


def unit(x):
    return x / loudest(x)


def env(x, attack, release):
    return x * shape(len(x), attack, release)[:, None]


def mix(*layers):
    """layers: (sound, gain, start seconds)"""
    channels = max(x.shape[1] for x, _, _ in layers)
    out = np.zeros((max(int(at * SR) + len(x) for x, _, at in layers), channels))
    for x, gain, at in layers:
        i = int(at * SR)
        out[i:i + len(x)] += x * gain
    return out


def wide(x):
    return np.repeat(x, 2, 1) if x.shape[1] == 1 else x


def noise(seconds, decay, low, high, attack=.0008, channels=1):
    n = int(seconds * SR)
    t = np.arange(n)[:, None] / SR
    return env(band(RNG.standard_normal((n, channels)), low, high) * np.exp(-t / decay), attack, .01)


def loop(x, fade):
    """Equal-power crossfade of the end into the start."""
    k = int(fade * SR)
    out = x[:-k].copy()
    r = np.linspace(0, np.pi / 2, k)[:, None]
    out[:k] = x[:k] * np.sin(r) + x[-k:] * np.cos(r)
    return out


def save(role, variants, level, looped=False, first=1, quality=6, release=.06):
    """Same loudness for every take, then a soft limit. Loops are levelled on their average."""
    names = [n for n in kept(role) if int(n.rsplit("_", 1)[1].split(".")[0]) < first]
    for i, x in enumerate(variants, first):
        size = np.sqrt((x ** 2).mean()) if looped else loudest(x)
        x = x * 10 ** (level / 20) / size
        x = np.where(np.abs(x) > .6, np.sign(x) * (.6 + .27 * np.tanh((np.abs(x) - .6) / .27)), x)
        if not looped:
            x = env(x, .0004, min(release, len(x) / SR / 3))
        name = f"{role}_{i}"
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", str(x.shape[1]), "-i", "-",
                        "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", str(quality),
                        str(OUT / f"{name}.ogg")], input=x.astype("<f4").tobytes(), check=True)
        meta = OUT / f"{name}.ogg.meta"
        if not meta.exists():
            meta.write_text(META.format(guid=hashlib.md5(f"oploo soundscape {name}".encode()).hexdigest(),
                                        load=1 if looped else 0, quality=.7 if looped else .9), newline="\n")
        names.append(f"{name}.ogg")
    ROLES[role] = names


def kept(role):
    return json.loads((OUT / "manifest.json").read_text())["roles"].get(role, [])


# ----------------------------------------------------------------------- guns
# weapon: recording of a real gun, pitch, weight of the low end, length in seconds, snap

GUNS = {
    "op12": ("1911", 1.00, .55, .42, .5), "spark": ("ppq", 1.06, .40, .34, .55), "cinder": ("mossberg", 1.00, .95, .60, .35),
    "vespers": ("ak47", 1.07, .60, .46, .55), "eclipse": ("ak47", .94, .80, .50, .45), "k12": ("ppq", .97, .50, .40, .5),
    "wolf": ("sw642", .82, 1.0, .58, .6), "duin": ("m45", 1.04, .45, .34, .4), "brak": ("sks", 1.05, .65, .46, .55),
    "peel": ("ar15", 1.00, .55, .46, .65), "donder": ("nova", .96, 1.0, .58, .4), "reiger": ("mosin", .80, 1.2, .90, .7),
    "msmc": ("ppsh", .92, .55, .34, .45), "vijf": ("bersa", 1.12, .45, .36, .6), "trom": ("1911", .90, .70, .36, .3),
    "galm": ("ar15", .93, .65, .46, .5), "valk": ("tikka", 1.04, .85, .56, .6), "eik": ("marlin", 1.00, .80, .56, .55),
    "storm": ("model12", 1.04, .90, .56, .4), "hamer": ("ar15", .86, .80, .48, .5), "kanon": ("1917", .72, 1.35, 1.0, .75),
    "kort": ("m45", .93, .60, .34, .35), "zwerm": ("ppsh", 1.14, .40, .28, .55), "dubbel": ("daly", .88, 1.15, .66, .4),
    "oud": ("sks", .95, .70, .44, .4), "schar": ("savage", .88, .85, .52, .6), "haan": ("ar15", 1.12, .50, .38, .65),
    "zaag": ("arisaka", 1.14, .60, .32, .5), "sperwer": ("mosin", 1.00, .90, .74, .65), "haak": ("ppq", 1.12, .50, .38, .45),
    "zak": ("bersa", 1.02, .35, .32, .5), "pijp": ("m45", .84, .60, .32, .25), "prik": ("ppsh", 1.28, .35, .26, .5),
    "licht": ("marlin", 1.14, .55, .44, .5), "boer": ("arisaka", .97, .85, .72, .6),
}


def shot(name, take, pitch):
    """Both microphones on the same instant. The near one has the punch, the other one the body."""
    near, far = rec(f"rf_{name}_near_{take}", 2, pitch), rec(f"rf_{name}_mid_{take if (SOURCES / f'rf_{name}_mid_{take}.ogg').exists() else 1}", 2, pitch)
    start = [max(0, int(np.argmax(np.abs(x).max(1) > .3 * np.abs(x).max())) - 40) for x in (near, far)]
    return near[start[0]:], far[start[1]:]


def dry(source, pitch, weight, seconds, snap):
    takes = []
    for i, (take, tune) in enumerate(((1, 1), (2, 1.012), (1, .982))):
        near, far = shot(source, take, pitch * tune)
        n = int(seconds * SR)
        body = mix((unit(near[:n]), .30, 0), (unit(far[:n]), .17, .0004))[:n]
        # The far side of the recording is kept short, because the tails bring the surroundings.
        t = np.arange(len(body))[:, None] / SR
        body = body * np.exp(-np.maximum(0, t - .09) / (seconds * .34))
        low = band(pitched(near[:int(.3 * SR)], .58), 32, 150) * np.exp(-np.arange(len(pitched(near[:int(.3 * SR)], .58)))[:, None] / SR / .075)
        press = noise(.16, .028, 42, 135, .002)
        top = band(near[:int(.05 * SR)], 2400) * np.exp(-np.arange(int(.05 * SR))[:, None] / SR / .009)
        x = mix((body, 1, 0), (unit(low), .17 * weight, .001), (unit(press), .10 * weight, .001), (unit(top), .10 * snap, 0))
        takes.append(np.tanh(env(band(x, 30), .0001, seconds * .35) * 1.55))
    return takes


def guns():
    for key, spec in GUNS.items():
        save("gun_" + key, dry(*spec), -7.5, quality=7, release=.1)
        for old in OUT.glob(f"gun_{key}_*.wav*"):
            old.unlink()
    steel = [rec(f"bolt_{i}") for i in (1, 2, 3, 4)]
    for role, pitch in (("light", 1.28), ("mid", 1.06), ("heavy", .84)):
        save("action_" + role, [env(pitched(band(x, 500), pitch)[:int(.14 * SR)], .001, .06) for x in steel[:3]], -19, quality=5)


# ---------------------------------------------------------------------- tails

FAMILIES = {"light": (("m45", 1), ("ppq", 2), ("bersa", 1)), "mid": (("ak47", 1), ("ar15", 1), ("sks", 2)), "heavy": (("mosin", 1), ("nova", 2), ("1917", 1))}


def into(x, place, skip=.011, seconds=2.4):
    """The echo of a place without the direct sound, which the dry shot already has."""
    ir = rec("ir_" + place, 2)
    first = int(np.argmax(np.abs(ir).max(1) > .3 * np.abs(ir).max()))
    ir = ir[first + int(skip * SR):]
    ir = env(ir, .004, min(.4, len(ir) / SR / 3))
    wet = np.stack([fftconvolve(x[:, c], ir[:, c]) for c in (0, 1)], 1)
    return unit(wet[:int(seconds * SR)])


def tails():
    for family, sources in FAMILIES.items():
        size = {"light": .8, "mid": 1, "heavy": 1.25}[family]
        out = {k: [] for k in ("field", "street", "room", "hall", "church", "far")}
        for name, take in sources:
            near, far = shot(name, take, 1)
            source = env(far[:int(.16 * SR)], .0002, .08)
            # The library was recorded on open land: its own rolling echo is the one for the fields.
            natural = unit(env(far[int(.05 * SR):int(2.3 * SR)], .03, .9))
            roll = mix((natural, .8, .05), (into(source, "forest"), .45, .02))
            out["field"].append(env(roll[:int(2.2 * size * SR)], .006, 1.0))
            street = mix((into(source, "street"), .75, 0), (into(source, "houses", .03), .6, .01), (band(natural, high=2200), .3, .09))
            out["street"].append(env(street[:int(1.7 * size * SR)], .003, .8))
            out["room"].append(env(into(source, "room", .003, .55 * size), .001, .25))
            out["hall"].append(env(into(source, "hall", .006, 1.3 * size), .002, .6))
            out["church"].append(env(into(source, "church", .012, 3.1), .004, 1.3))
            # Air and houses take the top off, and the valley stretches the rest.
            report = band(mix((unit(far[:int(1.4 * SR)]), .8, 0), (into(source, "forest"), .6, .03), (into(source, "houses", .03), .45, .05)), 60, 3400)
            out["far"].append(env(report[:int(2.2 * SR)], .002, 1.1))
        for place, takes in out.items():
            role = f"far_{family}" if place == "far" else f"tail_{place}_{family}"
            save(role, takes, -11 if place != "far" else -10, quality=4, release=.3)


# --------------------------------------------------------------------- voices

def voices():
    lines = {"reload": ("reloading",), "medic": ("medic",), "grenade": ("fire_in_the_hole",), "cover": ("cover_me", "watch_my_back"),
             "danger": ("look_out", "get_down"), "go": ("go_go_go",)}
    for role, takes in lines.items():
        save("vo_" + role, [band(rec("vo_" + n), 110) for n in takes], -13, quality=5)
        save("vof_" + role, [band(rec("vof_" + n), 130) for n in takes], -13, quality=5)

    dead = [("growl_a", 1), *[(f"growl_b_{i}", 1) for i in (1, 2, 3)], ("growl_c_1", 1), ("growl_c_2", 1), ("growl_d", 1),
            *[(f"growl_e_{i}", 1) for i in range(1, 7)], *[(f"growl_f_{i}", 1) for i in (1, 2, 3)], ("growl_g", 1), ("growl_girl", .92)]
    save("zombie_voice", [band(rec(n, 1, k), 75) for n, k in dead], -12, first=13, quality=5)
    save("zombie_attack", [band(rec(n, 1, k), 80) for n, k in (("rage", 1), ("scream_c", .96), ("girl_5", .84), ("girl_7", .84), ("girl_8", .86))], -11, first=4, quality=5)
    save("zombie_hurt", [band(rec(n, 1, k), 80) for n, k in (("girl_1", .82), ("girl_2", .82), ("girl_3", .85), ("girl_6", .8), ("grunt_girl", .84), ("man_grunt_2", .84))], -11, first=3, quality=5)
    save("zombie_death", [band(rec(n, 1, k), 75) for n, k in (("dying", .94), ("girl_4", .76), ("man_pain_5", .76))], -13, first=5, quality=5, release=.3)
    save("zombie_sprint", [band(rec(n, 1, k), 90) for n, k in (("scream_a", 1), ("scream_b", 1), ("scream_c", 1.08))], -12, first=4, quality=5)
    save("hurt_grunt", [band(rec(n), 90) for n in ("man_grunt_1", "man_grunt_3", "man_pain_1", "man_pain_4")], -11, first=5, quality=5)
    save("breath_loop", [loop(band(rec("running_breath"), 140, 7000), 1.2)], -26, looped=True, quality=4)

    # A crowd: sixty throats at different distances, left and right, that never sound in step.
    global RNG
    RNG = np.random.default_rng(60)
    seconds = 26
    crowd = np.zeros((int((seconds + 3) * SR), 2))
    names = [n for n, _ in dead]
    for i in range(64):
        x = unit(rec(names[i % len(names)], 1, RNG.uniform(.68, 1.06)))
        far = RNG.uniform(0, 1)
        x = band(x, 90, 5200 - 3900 * far) * (1 - .6 * far)
        pan = RNG.uniform(.12, .88)
        at = int(RNG.uniform(0, seconds - .1) * SR)
        x = x[:len(crowd) - at]
        crowd[at:at + len(x)] += x * [np.cos(pan * np.pi / 2), np.sin(pan * np.pi / 2)]
    wet = into(crowd, "houses", .02, seconds + 3)
    save("horde_loop", [loop(unit(crowd) + .7 * wet[:len(crowd)], 3)], -21, looped=True, quality=4)

    def away(x, seconds):
        # Heard across a few streets.
        x = wide(x)
        return env(band(mix((unit(x), .35, 0), (into(x, "houses", .03, seconds), .9, .03), (into(x, "forest", .05, seconds), .6, .08)), 200, 2600), .01, 1)
    save("amb_scream", [away(rec(n), 3.4) for n in ("man_scream_1", "man_scream_2", "man_scream_4", "man_pain_2")], -12, quality=4, release=.5)


# ---------------------------------------------------------------------- steps

def steps():
    def thud(k):
        return noise(.12, .018, 70 * k, 240 * k, .002)

    def boot(x, low, k, seconds=.3, weight=.25):
        return env(mix((unit(band(x, low)[:int(seconds * SR)]), .6, 0), (unit(thud(k)), weight, .002)), .001, .12)
    numbers = range(1, 9)
    save("step_mud", [boot(rec(f"mud_{i}"), 120, .9) for i in numbers], -19, quality=5)
    save("step_stone", [boot(rec(f"tile_{i}"), 90, 1.2) for i in numbers], -20, quality=5)
    save("step_paving", [boot(rec(f"gritty_{i}"), 140, 1.1, .26) for i in numbers], -21, first=7, quality=5)
    save("step_grass", [boot(rec(f"tall_grass_{i}"), 220, .9, .34, .34) for i in numbers], -21, first=6, quality=5)
    save("step_wood", [boot(rec(f"boards_{i}"), 70, 1.3) for i in numbers], -21, first=8, quality=5)
    save("wood_creak", [band(rec(n, 1, k), 150) for n, k in (("creak_a", 1), ("creak_b", .9), ("creak_c", .95), ("creak_a", .8))], -23, quality=5)
    save("gear_move", [band(rec(f"clothes_{i}"), 250) for i in range(1, 11)], -22, quality=5)
    save("gear_land", [band(rec(f"backpack_{i}", 1, k), 160) for i, k in ((1, .9), (2, .9))], -20, quality=5)
    save("case_brass", [band(rec(f"brass_{i}"), 900) for i in range(1, 6)], -20, quality=5)
    save("case_shell", [band(rec("hull", 1, k), 300) for k in (1, .93, 1.08)], -20, quality=5)


# -------------------------------------------------------------------- village

def village():
    def over(x, seconds, low=120, high=3600):
        # An animal in a field is never dry.
        x = wide(x)
        return env(band(mix((unit(x), .6, 0), (into(x, "forest", .03, seconds), .5, .03), (into(x, "houses", .04, seconds), .25, .06)), low, high), .01, .8)
    save("amb_cow", [over(rec(n), 4) for n in ("cow_a", "cow_b", "cow_c")], -14, quality=4, release=.5)
    save("amb_owl", [over(rec(n), 3.6, 300) for n in ("owl_a_1", "owl_a_2", "owl_b_1", "owl_b_2")], -14, quality=4, release=.5)
    save("amb_rooster", [over(rec(n), 3.6, 300) for n in ("cock_a", "cock_b")], -14, quality=4, release=.5)
    save("amb_sheep", [over(rec(n), 3, 200) for n in ("sheep_a", "sheep_b")], -14, quality=4, release=.5)
    save("amb_clock", [over(rec(n), 8, 150, 5000) for n in ("clock_two", "clock_three")], -14, quality=4, release=1.5)
    save("mill_loop", [loop(band(rec("windmill"), 60), 1.5)], -22, looped=True, quality=4)
    save("wheel_loop", [loop(band(rec("waterwheel"), 60), 1.2)], -22, looped=True, quality=4)
    save("stream_loop", [loop(band(rec("stream"), 150), 1)], -22, looped=True, quality=4)
    save("gate_loop", [loop(band(rec("gate"), 300), 1.5)], -24, looped=True, quality=4)
    save("night_loop", [loop(band(rec("cricket", 2), 900), 1)], -22, looped=True, quality=4)


PARTS = {"guns": guns, "tails": tails, "voices": voices, "steps": steps, "village": village}

if __name__ == "__main__":
    for part in sys.argv[1:] or PARTS:
        # Each part has its own random numbers, so that one can be rebuilt without touching the rest.
        RNG = np.random.default_rng(1870)
        PARTS[part]()
    path = OUT / "manifest.json"
    manifest = json.loads(path.read_text())
    manifest["roles"].update(ROLES)
    path.write_text(json.dumps(manifest, indent=2) + "\n", newline="\n")
    print(sum(map(len, ROLES.values())), "clips in", len(ROLES), "roles")
