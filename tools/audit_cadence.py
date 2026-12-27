"""Read-only timing model of VillageWalk.Advance and NightWatch.Tick.
Run with python tools/audit_cadence.py. Excludes magazines, reloads and stalls.
"""
import re
import sys
from pathlib import Path
from ctypes import c_float


def f(value):
    return c_float(value).value


def legacy_count(delay, fps):
    frame_time, tick = f(1 / fps), f(1 / 60)
    accumulator = cooldown = 0.0
    shots = 0
    for _ in range(60 * fps):
        accumulator = f(accumulator + frame_time)
        trigger = True
        while accumulator >= tick:
            cooldown = max(0.0, f(cooldown - tick))
            if trigger and cooldown <= 0:
                shots += 1
                cooldown = f(delay)
            trigger = False
            accumulator = f(accumulator - tick)
    return shots


def count(delay, fps, fast_pair):
    frame_time, tick = f(1 / fps), f(1 / 60)
    accumulator = cooldown = 0.0
    shots = 0
    for _ in range(60 * fps):
        accumulator += frame_time
        steps = int(accumulator * 60 + 1e-8)
        accumulator -= steps / 60
        for _ in range(steps):
            carry = max(0.0, f(tick - cooldown)) if cooldown > 0 else 0
            cooldown = max(0.0, f(cooldown - tick))
            if cooldown < .00001:
                shots += 1
                interval = f(.055) if fast_pair and shots == 1 else delay
                cooldown = f(interval - carry)
    return shots


if __name__ == "__main__":
    path = Path(__file__).resolve().parents[1] / "Game/Assets/Oploo/Gameplay/Gear.cs"
    guns = re.findall(r'new\("([^"]+)","[^"]+","[^"]+",\d+,\d+,([.\d]+)f,([.\d]+)f,(true|false),', path.read_text(encoding="utf-8"))
    if len(guns) != 39 or len({key for key, *_ in guns}) != len(guns):
        raise ValueError("Check catalogue format and firing logic before using this model")
    print("Held trigger for 60 s with unlimited ammo. Model only.")
    print("gun     version  nominal   30fps   45fps   60fps  144fps")
    legacy = "--legacy" in sys.argv
    for key, base, packed, repeat in guns:
        for label, interval in [("base",base),("packed",packed)]:
            if legacy:
                if key not in {"spark", "eclipse", "duin"}:
                    continue
            elif repeat != "true" and not (key == "peel" and label == "packed"):
                continue
            delay = f(float(interval))
            counts = [legacy_count(delay,hz) if legacy else count(delay,hz,key=="brak")
                      for hz in (30,45,60,144)]
            print(f"{key:8}{label:8}{60/delay:8.1f}", *(f"{n:7}" for n in counts))
            if not legacy and max(counts)-min(counts)>1:
                raise ValueError(f"Cadence varies with FPS for {key} {label}")
