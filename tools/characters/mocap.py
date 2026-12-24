"""Reads CMU motion capture (BVH) and retargets it to the game skeleton in Unity axes.

The data used in this project was obtained from mocap.cs.cmu.edu.
The database was created with funding from NSF EIA-0196217.
"""
import os
import re
import numpy as np
import skeleton

CMU = os.path.join(os.environ.get("OPLOO_CHARACTER_SOURCES", "/home/user"), "una-dinosauria/cmu-mocap/data")
MIRROR = np.diag([-1., 1, 1])
# Game bone -> BVH joint, and the BVH joint its rest direction points at.
SOURCE = {"pelvis": ("Hips", None), "spine_01": ("LowerBack", None), "spine_02": ("Spine", None),
          "spine_03": ("Spine1", None), "neck_01": ("Neck1", None), "head": ("Head", None)}
for _s, _n in (("l", "Left"), ("r", "Right")):
    SOURCE.update({f"clavicle_{_s}": (_n + "Shoulder", None), f"upperarm_{_s}": (_n + "Arm", _n + "ForeArm"),
                   f"lowerarm_{_s}": (_n + "ForeArm", _n + "Hand"), f"hand_{_s}": (_n + "Hand", None),
                   f"thigh_{_s}": (_n + "UpLeg", _n + "Leg"), f"calf_{_s}": (_n + "Leg", _n + "Foot"),
                   f"foot_{_s}": (_n + "Foot", None)})
NAMES = list(SOURCE)


def _rotation(axis, degrees):
    r = np.radians(degrees)
    c, s, o, i = np.cos(r), np.sin(r), np.zeros_like(r), np.ones_like(r)
    rows = {"X": [i, o, o, o, c, -s, o, s, c], "Y": [c, o, s, o, i, o, -s, o, c], "Z": [c, -s, o, s, c, o, o, o, i]}
    return np.stack(rows[axis], -1).reshape(-1, 3, 3)


class Clip:
    """rot[bone]: frames x 3 x 3 world rotations that act on the game's rest frames.
    at[bone]: frames x 3 world positions in metres. Faces +z on average."""

    def __init__(self, name):
        text = open(os.path.join(CMU, f"{int(name.split('_')[0]):03d}", name + ".bvh")).read()
        head, motion = text.split("MOTION")
        names, parents, offsets, channels, stack = [], [], [], [], []
        for line in head.splitlines():
            t = line.split()
            if not t:
                continue
            if t[0] in ("ROOT", "JOINT", "End"):
                pending = len(names)
                names.append(t[1] if t[0] != "End" else names[stack[-1]] + "_end")
                parents.append(stack[-1] if stack else -1)
                offsets.append(None)
                channels.append([])
            elif t[0] == "{":
                stack.append(pending)
            elif t[0] == "}":
                stack.pop()
            elif t[0] == "OFFSET":
                offsets[pending] = np.array(t[1:4], float)
            elif t[0] == "CHANNELS":
                channels[pending] = t[2:]
        rows = motion.strip().splitlines()
        self.fps = round(1 / float(rows[1].split()[-1]))
        data = np.array([r.split() for r in rows[2:] if r.strip()], float)[1:]
        count, k = len(data), 0
        world, place = [], []
        for i, name_ in enumerate(names):
            r = np.broadcast_to(np.eye(3), (count, 3, 3))
            offset = np.broadcast_to(offsets[i], (count, 3))
            for c in channels[i]:
                if c.endswith("position"):
                    offset = offset.copy()
                    offset[:, "XYZ".index(c[0])] = data[:, k]
                else:
                    r = r @ _rotation(c[0], data[:, k])
                k += 1
            p = parents[i]
            if p < 0:
                world.append(r)
                place.append(offset)
            else:
                world.append(world[p] @ r)
                place.append(place[p] + np.einsum("nij,nj->ni", world[p], offset))
        index = {n: i for i, n in enumerate(names)}
        leg = np.linalg.norm(offsets[index["LeftLeg"]]) + np.linalg.norm(offsets[index["LeftFoot"]])
        self.scale = .815 / leg            # matches the length of the game's legs
        self.rot, self.at = {}, {}
        for bone, (source, ahead) in SOURCE.items():
            i = index[source]
            c = np.eye(3)
            if ahead:
                d = offsets[index[ahead]]
                if "arm" in bone:
                    # Rest is a T pose: raise the hanging arm sideways, then correct what is left.
                    side = np.sign(d[0])
                    out = np.array([[0, -side, 0], [side, 0, 0], [0, 0, 1.]])
                    c = skeleton.turn(np.array([side, 0, 0]), d) @ out
                else:
                    c = skeleton.turn(skeleton.DOWN, d)
            self.rot[bone] = MIRROR @ (world[i] @ c) @ MIRROR
            self.at[bone] = place[i] * self.scale @ MIRROR
        for s, n in (("l", "Left"), ("r", "Right")):
            self.at["toe_" + s] = place[index[n + "ToeBase"]] * self.scale @ MIRROR
        self.count = count

    def turned(self, degrees):
        """Turn the whole clip about the vertical axis."""
        r = _rotation("Y", np.array([degrees]))[0]
        self.rot = {b: r @ m for b, m in self.rot.items()}
        self.at = {b: p @ r.T for b, p in self.at.items()}
        return self

    def heading(self, a, b):
        """Degrees from +z of the travel between two frames."""
        d = self.at["pelvis"][b] - self.at["pelvis"][a]
        return np.degrees(np.arctan2(d[0], d[2]))


def strikes(clip, side="r"):
    """Frames where a foot is furthest ahead of the hips along the local travel direction."""
    hips = clip.at["pelvis"]
    k = clip.fps // 2
    lead = np.roll(hips, -k, 0) - np.roll(hips, k, 0)
    lead[:k], lead[-k:] = lead[k], lead[-k - 1]
    lead[:, 1] = 0
    speed = np.linalg.norm(lead, axis=1)
    lead /= np.maximum(speed, 1e-6)[:, None]
    z = ((clip.at["foot_" + side] - hips) * lead).sum(1)
    window = max(3, clip.fps // 6)
    out = []
    for f in range(window, clip.count - window):
        if z[f] == z[f - window:f + window + 1].max() and speed[f] * clip.fps / (2 * k) > .15 and z[f] > .02:
            out.append(f)
    return np.array(out)


def cycles(clip):
    """All single gait cycles, best loop first: (error, start, end, metres, seconds, straightness)."""
    s = strikes(clip)
    found = []
    for i, a in enumerate(s):
        for b in s[i + 1:i + 2]:
            seconds = (b - a) / clip.fps
            if not .35 < seconds < 3:
                continue
            yaw = np.radians(clip.heading(a, b))
            error = 0
            for bone in NAMES:
                error += np.linalg.norm(clip.rot[bone][a] - clip.rot[bone][b])
            length = np.linalg.norm((clip.at["pelvis"][b] - clip.at["pelvis"][a])[[0, 2]])
            facing = clip.rot["pelvis"][a:b].mean(0) @ [0, 0, 1]
            off = np.degrees(np.arctan2(facing[0], facing[2]) - yaw)
            off = (off + 180) % 360 - 180
            found.append((error / len(NAMES), a, b, length, seconds, off))
    return sorted(found)


if __name__ == "__main__":
    import glob
    for path in sorted(glob.glob(CMU + "/*/*.bvh")):
        name = os.path.basename(path)[:-4]
        c = Clip(name)
        print(name, c.count, c.fps, "|", *("%.2f@%d-%d %.2fm %.2fs %.0f°;" % x for x in cycles(c)[:4]))
