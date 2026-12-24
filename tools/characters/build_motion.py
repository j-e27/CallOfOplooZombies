"""Bakes motion capture into short clips for the infected: Resources/Hollow/motion.bytes.

    python tools/characters/build_motion.py

Gait clips hold one stride (right heel strike to right heel strike) as seen from a frame that moves at
constant speed, so a planted foot travels back in a straight line and never slides in the game.
Lengths are in leg lengths, which lets one clip fit every body. Rotations are local to the parent and
relative to the rest pose of skeleton.py. The data comes from mocap.cs.cmu.edu (see mocap.py).
"""
import os
import struct
import numpy as np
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
         ("sprint", "127_07", 32, 111, 6, .3), ("sprint", "09_01", 33, 122, 20, .3), ("sprint", "104_53", 187, 262, 2, .3)]
KINDS = ["walk", "jog", "sprint", "fall"]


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
    local = [m[b] if not PARENT[b] else m[PARENT[b]].transpose(0, 2, 1) @ m[b] for b in BONES]
    return np.concatenate([at["hips"][:count], at["foot_l"][:count], at["foot_r"][:count]] +
                          [quaternion(x)[:count] for x in local], 1)


def keyframes(poses, count):
    """poses: (time 0..1, rot dict of single quaternions, hips, foot_l, foot_r) with ease in between."""
    times = np.array([p[0] for p in poses])
    rot = {b: np.empty((count, 4)) for b in BONES}
    at = {n: np.empty((count, 3)) for n in ("hips", "foot_l", "foot_r")}
    for i, t in enumerate(np.linspace(0, 1, count)):
        k = min(np.searchsorted(times, t, "right") - 1, len(poses) - 2)
        f = (t - times[k]) / (times[k + 1] - times[k])
        # Falling speeds up until something hits the floor.
        f = f ** 1.8 if poses[k + 1][5] else 1 - (1 - f) ** 2
        for b in BONES:
            rot[b][i] = nlerp(poses[k][1][b][None], poses[k + 1][1][b][None], [f])[0]
        for j, n in enumerate(at):
            at[n][i] = poses[k][2 + j] * (1 - f) + poses[k + 1][2 + j] * f
    return rot, at


def single(rot, at, i):
    return {b: q[i] for b, q in rot.items()}, at["hips"][i], at["foot_l"][i], at["foot_r"][i]


def turned(pose, r):
    rot, *at = pose
    return ({b: quaternion((r @ matrix(q[None])))[0] for b, q in rot.items()}, *(r @ x for x in at))


def falls():
    count = 40
    clip = mocap.Clip("90_18")
    face = clip.rot["pelvis"][70] @ [0, 0, 1]
    clip.turned(-np.degrees(np.arctan2(face[0], face[2])))
    back, at = frames(clip, 72, 200, count)
    base = at["hips"][0].copy()
    floor = min(at["foot_l"][:3, 1].min(), at["foot_r"][:3, 1].min())
    for x in at.values():
        x -= [base[0], floor, base[2]]
    out = [(pack(back, at, count), 1.07)]

    down = mocap.Clip("90_16")
    face = down.rot["spine_03"][480] @ [0, 1, 0]
    down.turned(-np.degrees(np.arctan2(face[0], face[2])))
    prone, where = frames(down, 440, 480, 2)
    low = where["hips"][1].copy()
    for x in where.values():
        x -= [low[0], low[1] - .17, low[2] - .55]
    lying = single(prone, where, 1)

    def authored(spine, neck, thigh, calf, arm, fore, hip, sole=0, pelvis=0, roll=0):
        rot = {}
        base = pitch(pelvis) @ skeleton.axis_angle(np.array([0, 0, 1.]), roll)
        for i, b in enumerate(("spine_01", "spine_02", "spine_03")):
            rot[b] = base @ pitch(spine * (i + 1) / 3)
        rot["pelvis"], rot["neck_01"] = base, base @ pitch(spine + neck / 2)
        rot["head"] = base @ pitch(spine + neck)
        feet = []
        for s, side in (("l", -1), ("r", 1)):
            rot["clavicle_" + s] = rot["spine_03"]
            rot["upperarm_" + s] = rot["spine_03"] @ skeleton.axis_angle(np.array([0, 0, 1.]), side * 14) @ pitch(-arm)
            rot["lowerarm_" + s] = rot["upperarm_" + s] @ pitch(-fore)
            rot["hand_" + s] = rot["lowerarm_" + s] @ pitch(20)
            rot["thigh_" + s] = base @ skeleton.axis_angle(np.array([0, 0, 1.]), side * 9) @ pitch(-thigh)
            rot["calf_" + s] = rot["thigh_" + s] @ pitch(calf)
            rot["foot_" + s] = pitch(sole)
            feet.append(np.array(hip) + base @ [side * .11, 0, 0] + rot["thigh_" + s] @ [0, -.5, 0] + rot["calf_" + s] @ [0, -.5, 0])
        return ({b: quaternion(m[None])[0] for b, m in rot.items()}, np.array(hip, float), *feet)
    stand = authored(12, 0, 6, 14, 20, 25, (0, .985, 0))
    buckle = authored(26, 24, 40, 82, 8, 20, (0, .80, -.02), sole=34)
    kneel = authored(22, 30, 6, 100, 5, 14, (0, .57, .06), sole=138, pelvis=6)
    plan = [(0, *stand, 1), (.24, *buckle, 1), (.42, *kneel, 1), (.80, *lying, 1), (1, *lying, 0)]
    out.append((pack(*keyframes(plan, count), count), 1.25))

    # Spun round by the shot, down on one side.
    side = single(back, at, count - 1)
    middle = authored(18, 26, 34, 88, 10, 35, (.05, .69, -.05), sole=48, pelvis=-4, roll=16)
    lie = turned(side, skeleton.axis_angle(np.array([0, 1., 0]), 62))
    lie = turned(lie, skeleton.axis_angle(np.array([0, 1., 0]), 0))
    plan = [(0, *stand, 1), (.30, *middle, 1), (.74, *lie, 1), (1, *lie, 0)]
    out.append((pack(*keyframes(plan, count), count), 1.15))
    return out


def main():
    clips = []
    for kind, name, a, b, lean, head in GAITS:
        data, stride, reach = gait(name, a, b, lean, head)
        clips.append((KINDS.index(kind), stride, data))
        print(f"{kind:7}{name:8} stride {stride:.2f} legs, reach {reach:.3f}, hips {data[:, 1].min():.3f}..{data[:, 1].max():.3f}, "
              f"feet up {data[:, 4].max():.2f} {data[:, 7].max():.2f}")
    for data, seconds in falls():
        clips.append((KINDS.index("fall"), seconds, data))
        print(f"fall    {seconds}s hips end {data[-1, :3].round(2)}")
    with open(OUT, "wb") as f:
        f.write(b"OPM1" + struct.pack("<ii", len(BONES), len(clips)))
        f.write(np.array([skeleton.BONES.index(b) for b in BONES], "<i4").tobytes())
        for kind, value, data in clips:
            f.write(struct.pack("<ifi", kind, value, len(data)) + data.astype("<f4").tobytes())
    write_meta(OUT, ROOT)


if __name__ == "__main__":
    main()
