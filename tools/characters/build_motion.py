"""Bakes motion capture into short clips for the infected: Resources/Hollow/motion.bytes.

    python tools/characters/build_motion.py

Gait clips hold one stride (right heel strike to right heel strike) as seen from a frame that moves at
constant speed, so a planted foot travels back in a straight line and never slides in the game.
Lengths are in leg lengths, which lets one clip fit every body. Rotations are local to the parent and
relative to the rest pose of skeleton.py. Most data comes from mocap.cs.cmu.edu (see mocap.py). A few
clips come from the Universal Animation Library (see library.py), because nobody recorded a zombie attack.
"""
import os
import struct
import numpy as np
import library
import mocap
import skeleton
from unity_meta import write_meta

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Hollow/motion.bytes")
LEG = .815
FRAMES = 32
BONES = mocap.NAMES
PARENT = {b: skeleton.PARENT[b] for b in BONES}

# name, clip, first, last, forward bend added to the spine, share of head movement kept
GAITS = [("walk", "120_22", 962, 1114, 16, .35), ("walk", "105_16", 485, 605, 8, .35),
         ("walk", "104_41", 1084, 1267, 0, .35), ("walk", "105_09", 1789, 2039, 12, .35),
         ("walk", "104_57", 92, 188, 10, .35), ("jog", "104_53", 187, 262, 0, .3), ("jog", "16_35", 45, 141, 16, .3),
         ("walk", "105_24", 2975, 3170, 14, .35), ("walk", "105_26", 353, 539, 12, .35), ("walk", "137_12", 306, 525, 8, .35),
         ("walk", "104_42", 1833, 2007, 6, .35), ("walk", "104_03", 848, 1117, 10, .35),
         ("sprint", "127_07", 32, 111, 6, .3), ("sprint", "09_01", 33, 122, 20, .3), ("sprint", "104_53", 187, 262, 2, .3)]
KINDS = ["walk", "jog", "sprint", "fall", "idle", "swipe", "grab", "lunge", "hit", "reload"]

# An attack runs on the clock of the game: the blow lands CONTACT seconds after it begins. The four frames of the
# recording are where the arm is furthest back, where it lands, where it ends up and where the body is at rest again.
ATTACK, WINDUP, CONTACT, FOLLOW = .84, .21, .39, .54
ATTACK_FRAMES = 43
# These stay down for a while after the blow. That part is skipped: clip, where they start to come up.
RISE = {"Zombie_Scratch": 56, "OverhandThrow": 56, "Sword_Attack": 50}
# kind, clip, first, furthest back, lands, through, last, forward bend, both arms alike
ATTACKS = [("swipe", "Zombie_Scratch", 4, 27, 35, 41, 88, 0, False), ("swipe", "113_13", 560, 604, 645, 690, 755, 14, False),
           ("swipe", "111_19", 40, 110, 156, 205, 270, 14, False), ("swipe", "02_05", 765, 812, 860, 882, 935, 4, False),
           ("swipe", "OverhandThrow", 2, 16, 23, 27, 76, 0, False),
           ("swipe", "Sword_Attack", 2, 18, 25, 31, 76, 0, False),
           ("grab", "02_05", 765, 812, 860, 882, 935, 2, True), ("lunge", "OverhandThrow", 2, 16, 24, 33, 76, 0, True),
           ("lunge", "113_13", 560, 612, 645, 690, 755, 18, True)]
# clip, first, last, forward bend. Somebody who waits and does not stand still.
IDLES = [("Zombie_Idle_Loop", 0, 80, 0), ("137_15", 20, 330, 14), ("137_15", 3830, 4110, 18), ("139_02", 250, 930, 16)]
IDLE_FRAMES = 48
# clip, first, last, seconds, how much it speeds up. Those who stood up in front of the cameras go down here,
# by playing that backwards. The first three go over backwards, the others forwards.
FALLS = [("90_18", 72, 200, 1.07, 1), ("Death01", 20, 82, .95, 1), ("113_08", 112, 490, 1, 1.25),
         ("77_16", 420, 210, .9, 1.25), ("139_18", 560, 160, 1, 1.25)]


def quaternion(m):
    """Rotation matrices (n,3,3) -> xyzw, sign continuous over time."""
    k = np.empty((len(m), 4, 4))
    k[:, 0] = np.stack([m[:, 0, 0] - m[:, 1, 1] - m[:, 2, 2], m[:, 0, 1] + m[:, 1, 0], m[:, 0, 2] + m[:, 2, 0], m[:, 2, 1] - m[:, 1, 2]], 1)
    k[:, 1] = np.stack([m[:, 0, 1] + m[:, 1, 0], m[:, 1, 1] - m[:, 0, 0] - m[:, 2, 2], m[:, 1, 2] + m[:, 2, 1], m[:, 0, 2] - m[:, 2, 0]], 1)
    k[:, 2] = np.stack([m[:, 0, 2] + m[:, 2, 0], m[:, 1, 2] + m[:, 2, 1], m[:, 2, 2] - m[:, 0, 0] - m[:, 1, 1], m[:, 1, 0] - m[:, 0, 1]], 1)
    k[:, 3] = np.stack([m[:, 2, 1] - m[:, 1, 2], m[:, 0, 2] - m[:, 2, 0], m[:, 1, 0] - m[:, 0, 1], m[:, 0, 0] + m[:, 1, 1] + m[:, 2, 2]], 1)
    q = np.linalg.eigh(k)[1][:, :, -1]
    for i in range(1, len(q)):
        if q[i] @ q[i - 1] < 0:
            q[i] = -q[i]
    return q


def matrix(q):
    x, y, z, w = (q / np.linalg.norm(q, axis=-1, keepdims=True)).T
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
                     2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
                     2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3)


def nlerp(a, b, t):
    b = np.where((a * b).sum(-1, keepdims=True) < 0, -b, b)
    q = a + (b - a) * np.asarray(t).reshape(-1, 1)
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def pitch(degrees):
    return skeleton.axis_angle(np.array([1., 0, 0]), degrees)


def resample(x, count):
    at = np.linspace(0, len(x) - 1, count)
    i = np.minimum(at.astype(int), len(x) - 2)
    f = at - i
    return x[i], x[i + 1], f


def frames(clip, a, b, count):
    """World rotations (as quaternions) and hip and ankle positions, resampled."""
    rot = {}
    for bone in BONES:
        p, q, f = resample(quaternion(clip.rot[bone][a:b + 1]), count)
        rot[bone] = nlerp(p, q, f)
    at = {}
    hips = (clip.at["thigh_l"] + clip.at["thigh_r"]) / 2
    for name, x in (("hips", hips), ("foot_l", clip.at["foot_l"]), ("foot_r", clip.at["foot_r"])):
        p, q, f = resample(x[a:b + 1] / LEG, count)
        at[name] = p + (q - p) * f[:, None]
    return rot, at


def level_feet(rot, at):
    """The captured foot has its own idea of flat. Take the planted frames as level."""
    for s in "lr":
        y = at["foot_" + s][:, 1]
        planted = y < np.quantile(y, .3)
        m = matrix(rot["foot_" + s])
        ahead = m[planted] @ np.array([0, 0, 1.])
        slope = np.degrees(np.arctan2(-ahead[:, 1], np.linalg.norm(ahead[:, [0, 2]], axis=1)))
        rot["foot_" + s] = quaternion(m @ pitch(-np.median(slope)))


def bend(rot, degrees):
    """Lean the upper body forward from the waist up, keeping the arms and face with it."""
    share = {"spine_01": .35, "spine_02": .7, "spine_03": 1}
    for bone in BONES:
        if bone in ("pelvis",) or bone.startswith(("thigh", "calf", "foot")):
            continue
        amount = share.get(bone, .55 if bone in ("neck_01", "head") else 1) * degrees
        side = matrix(rot["pelvis"]) @ np.array([1., 0, 0])
        turn = np.array([skeleton.axis_angle(x * [1, 0, 1], amount) for x in side])
        rot[bone] = quaternion(turn @ matrix(rot[bone]))


def gait(name, a, b, lean, head):
    clip = mocap.Clip(name)
    clip.turned(-clip.heading(a, b))
    rot, at = frames(clip, a, b, FRAMES + 1)
    u = np.linspace(0, 1, FRAMES + 1)
    stride = at["hips"][-1, 2] - at["hips"][0, 2]
    middle = at["hips"][0, [0, 2]]
    drift = at["hips"][-1, 0] - at["hips"][0, 0]
    for x in at.values():
        x[:, 0] -= middle[0] + drift * u
        x[:, 2] -= middle[1] + stride * u
    centre = at["hips"][:-1, 2].mean()
    for x in at.values():
        x[:, 2] -= centre
        # Close the loop.
        x -= (x[-1] - x[0]) * u[:, None]
    for bone, q in rot.items():
        end = q[-1] * np.sign(q[-1] @ q[0])
        closed = np.array([matrix(nlerp(np.array([[0, 0, 0, 1.]]), quaternion((matrix(q[:1]) @ matrix(end[None]).transpose(0, 2, 1))), [t]))[0] for t in u])
        rot[bone] = quaternion(closed @ matrix(q))
    level_feet(rot, at)
    # Everything is measured from the floor under the planted feet.
    floor = {s: np.quantile(at["foot_" + s][:, 1], .12) for s in "lr"}
    at["hips"][:, 1] -= sum(floor.values()) / 2
    for s in "lr":
        at["foot_" + s][:, 1] = np.maximum(at["foot_" + s][:, 1] - floor[s], 0)
    # Less bounce than an athlete, which also keeps the head in reach of a steady aim.
    y = at["hips"][:, 1]
    y += (y[:-1].mean() - y) * .4
    reach = max(np.linalg.norm((at["hips"][i] - at["foot_" + s][i])[1:]) for i in range(FRAMES) for s in "lr")
    bend(rot, lean)
    for bone in ("neck_01", "head"):
        # A steadier skull: easier to aim at, and it still follows the body.
        q = rot[bone]
        mean = (q * np.sign(q @ q[0])[:, None]).mean(0)
        rot[bone] = nlerp(np.broadcast_to(mean, q.shape), q, np.full(len(q), head))
    return pack(rot, at, FRAMES), stride, reach


def pack(rot, at, count):
    """Per frame: hips, left ankle, right ankle, then a local quaternion per bone."""
    m = {b: matrix(q) for b, q in rot.items()}
    local = [quaternion(m[b] if not PARENT[b] else m[PARENT[b]].transpose(0, 2, 1) @ m[b]) for b in BONES]
    for i, b in enumerate(BONES):
        if b.startswith("lowerarm"):
            local[i] = unwring(local[i])
    return np.concatenate([at["hips"][:count], at["foot_l"][:count], at["foot_r"][:count]] + [x[:count] for x in local], 1)


def unwring(q):
    """An animator turns a fist at the elbow. This skin has one joint there and would wring like a cloth,
    so the forearm turns around its own length by half a right angle at most. Its direction stays."""
    turn = np.unwrap(2 * np.arctan2(q[:, 1], q[:, 3]))
    turn -= 2 * np.pi * np.round(turn[0] / (2 * np.pi))
    less = (np.pi / 4 * np.tanh(turn / (np.pi / 4)) - turn) / 2
    twist = np.zeros((len(q), 4))
    twist[:, 1], twist[:, 3] = np.sin(less), np.cos(less)
    return quaternion(matrix(q) @ matrix(twist))


def load(name):
    return mocap.Clip(name) if name[0].isdigit() else library.Take(name)


def at_times(clip, times):
    """Like frames, but at any list of frame numbers."""
    times = np.clip(times, 0, clip.count - 1)
    i = np.minimum(times.astype(int), clip.count - 2)
    f = times - i
    rot = {b: nlerp(quaternion(clip.rot[b][i]), quaternion(clip.rot[b][i + 1]), f) for b in BONES}
    rot = {b: quaternion(matrix(q)) for b, q in rot.items()}
    at = {"hips": (clip.at["thigh_l"] + clip.at["thigh_r"]) / 2, "foot_l": clip.at["foot_l"], "foot_r": clip.at["foot_r"]}
    return rot, {n: (x[i] + (x[i + 1] - x[i]) * f[:, None]) / LEG for n, x in at.items()}


def face(clip, f):
    """Turn the clip so that the body looks along +z in frame f."""
    way = clip.rot["pelvis"][f] @ [0, 0, 1]
    clip.turned(-np.degrees(np.arctan2(way[0], way[2])))


def fall(name, first, last, seconds, power):
    count = 40
    clip = load(name)
    face(clip, first)
    u = np.linspace(0, 1, count) ** power
    rot, at = at_times(clip, first + (last - first) * u)
    base = at["hips"][0].copy()
    floor = min(at["foot_l"][:3, 1].min(), at["foot_r"][:3, 1].min())
    for x in at.values():
        x -= [base[0], floor, base[2]]
    return pack(rot, at, count), seconds


def idle(name, first, last, lean):
    clip = load(name)
    face(clip, (first + last) // 2)
    n = IDLE_FRAMES
    # The last quarter fades into what came before the start, so that the loop closes.
    span = (last - first) / 1.25
    rot, at = at_times(clip, first + span * .25 + np.arange(n) * span / n)
    lead, before = at_times(clip, first + span * .25 + (np.arange(n) - n) * span / n)
    w = np.clip((np.arange(n) / n - .75) * 4, 0, 1)
    w = w * w * (3 - 2 * w)
    for b in BONES:
        rot[b] = quaternion(matrix(nlerp(rot[b], lead[b], w)))
    for k in at:
        at[k] = at[k] * (1 - w[:, None]) + before[k] * w[:, None]
    level_feet(rot, at)
    floor = (at["foot_l"][:, 1].mean() + at["foot_r"][:, 1].mean()) / 2
    middle = at["hips"].mean(0)
    for s in "lr":
        # Feet that stand, stand still.
        at["foot_" + s][:] = at["foot_" + s].mean(0) * [1, 0, 1] - middle * [1, 0, 1]
    at["hips"] -= [middle[0], floor, middle[2]]
    bend(rot, lean)
    return pack(rot, at, n), (last - first) / 1.25 / clip.fps


def alike(rot):
    """Both arms do what the right one does, and the trunk no longer turns or leans aside."""
    flip = np.diag([-1., 1, 1])
    out = {}
    for b in ("pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head"):
        m = matrix(rot[b])
        pitch_ = np.degrees(np.arctan2(m[:, 2, 1], np.hypot(m[:, 0, 1], m[:, 1, 1])))
        out[b] = quaternion(np.array([pitch(x) for x in pitch_]))
    trunk = matrix(out["spine_03"]) @ matrix(rot["spine_03"]).transpose(0, 2, 1)
    for b in ("clavicle", "upperarm", "lowerarm", "hand"):
        m = trunk @ matrix(rot[b + "_r"])
        out[b + "_r"], out[b + "_l"] = quaternion(m), quaternion(flip @ m @ flip)
    return {**rot, **out}


def attack(name, first, back, lands, through, last, lean, both):
    clip = load(name)
    # The chest and the hand agree on what is in front of it at the moment of the blow.
    hand = clip.at["hand_r"][lands] - (clip.at["upperarm_r"][lands] + clip.at["upperarm_l"][lands]) / 2
    clip.turned(-np.degrees(np.arctan2(hand[0], hand[2])))
    clock = np.linspace(0, ATTACK, ATTACK_FRAMES)
    from scipy.interpolate import PchipInterpolator
    keys = [(0, first), (WINDUP, back), (CONTACT, lands), (FOLLOW - .04 * (name in RISE), through), (ATTACK - .06, last), (ATTACK, last)]
    if name in RISE:
        keys.insert(4, (FOLLOW + .03, RISE[name]))
    rot, at = at_times(clip, PchipInterpolator(*zip(*keys))(clock))
    if both:
        rot = alike(rot)
    bend(rot, lean)
    # Only how far the hips sink and lean counts. Where the feet are is up to the walk.
    feet = (at["foot_l"] + at["foot_r"]) / 2
    at["hips"] = np.stack([np.zeros(len(feet)), at["hips"][:, 1] - at["hips"][:, 1].max(), (at["hips"] - feet)[:, 2]], 1)
    at["hips"][:, 2] -= at["hips"][0, 2]
    at["hips"][:, 1:] = np.clip(at["hips"][:, 1:], [-.16, -.10], [0, .18])
    at["foot_l"] = at["foot_r"] = np.zeros((len(feet), 3))
    i = np.argmin(abs(clock - CONTACT))
    m = {b: matrix(rot[b][i:i + 1])[0] for b in ("upperarm_r", "lowerarm_r")}
    reach = m["upperarm_r"] @ [0, -.28, 0] + m["lowerarm_r"] @ [0, -.25, 0]
    return pack(rot, at, ATTACK_FRAMES), ATTACK, reach


def hit(name, count=16):
    """What a blow or a reload adds to a pose: every joint seen from where it comes back to."""
    clip = load(name)
    rot, at = at_times(clip, np.linspace(0, clip.count - 1, count))
    data = pack(rot, {n: x * 0 for n, x in at.items()}, count)
    for k in range(9, data.shape[1], 4):
        m = matrix(data[:, k:k + 4])
        data[:, k:k + 4] = quaternion(m[-1].T @ m)
    return data, clip.count / clip.fps


def main():
    clips = []
    for kind, name, a, b, lean, head in GAITS:
        data, stride, reach = gait(name, a, b, lean, head)
        clips.append((KINDS.index(kind), stride, data))
        print(f"{kind:7}{name:8} stride {stride:.2f} legs, reach {reach:.3f}, hips {data[:, 1].min():.3f}..{data[:, 1].max():.3f}, "
              f"feet up {data[:, 4].max():.2f} {data[:, 7].max():.2f}")
    def add(kind, data, value, note=""):
        clips.append((KINDS.index(kind), value, data))
        print(f"{kind:7}{value:.2f} s {note}")
    for name, *rest in FALLS:
        data, seconds = fall(name, *rest)
        add("fall", data, seconds, f"{name} hips end {data[-1, :3].round(2)}")
    for name, *rest in IDLES:
        data, seconds = idle(name, *rest)
        add("idle", data, seconds, f"{name} hips {data[:, 1].min():.3f}..{data[:, 1].max():.3f} feet {data[0, 3:9].round(2)}")
    for kind, name, *rest in ATTACKS:
        data, seconds, reach = attack(name, *rest)
        add(kind, data, seconds, f"{name} arm at the blow {reach.round(2)}, hips {data[:, 1].min():.2f} {data[:, 2].max():.2f}")
    for name in ("Hit_Chest", "Hit_Head"):
        add("hit", *hit(name), name)
    add("reload", *hit("Pistol_Reload", 40), "Pistol_Reload")
    with open(OUT, "wb") as f:
        f.write(b"OPM1" + struct.pack("<ii", len(BONES), len(clips)))
        f.write(np.array([skeleton.BONES.index(b) for b in BONES], "<i4").tobytes())
        for kind, value, data in clips:
            f.write(struct.pack("<ifi", kind, value, len(data)) + data.astype("<f4").tobytes())
    write_meta(OUT, ROOT)


if __name__ == "__main__":
    main()
