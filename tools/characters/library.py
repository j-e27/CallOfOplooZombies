"""Reads a clip of the Universal Animation Library (glTF) and retargets it to the game skeleton.

Made by Quaternius and given to the public domain (CC0 1.0). Gives the same fields as mocap.Clip.
"""
import json
import os
import struct
import numpy as np
import skeleton
from mocap import MIRROR, NAMES, _rotation

ROOT = os.path.join(os.environ.get("OPLOO_CHARACTER_SOURCES", "/home/user"), "quaternius")
FILES = ("AnimationLibrary_Godot_Standard.glb", "UAL2_Standard.glb")
FPS = 60
PLAIN = {"DEF-hips": "pelvis", "DEF-spine.001": "spine_01", "DEF-spine.002": "spine_02", "DEF-spine.003": "spine_03",
         "DEF-neck": "neck_01", "DEF-head": "head", "Head": "head"}
for _s in "LR":
    for _a, _b in (("shoulder", "clavicle"), ("upper_arm", "upperarm"), ("forearm", "lowerarm"), ("hand", "hand"),
                   ("thigh", "thigh"), ("shin", "calf"), ("foot", "foot"), ("toe", "ball")):
        PLAIN[f"DEF-{_a}.{_s}"] = f"{_b}_{_s.lower()}"
_files = {}


def _matrix(q):
    x, y, z, w = (q / np.linalg.norm(q, axis=-1, keepdims=True)).T
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
                     2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
                     2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(-1, 3, 3)


def _open(name):
    if name not in _files:
        with open(os.path.join(ROOT, name), "rb") as f:
            b = f.read()
        size = struct.unpack_from("<I", b, 12)[0]
        _files[name] = json.loads(b[20:20 + size]), b[28 + size:]
    return _files[name]


class Take:
    def __init__(self, name):
        for file in FILES:
            g, blob = _open(file)
            takes = {a["name"]: a for a in g["animations"]}
            if name in takes:
                break
        else:
            raise KeyError(name)
        self.fps = FPS
        world, place = self._play(g, blob, takes[name])
        rest, stand = self._play(g, blob, takes["A_TPose"])
        rest = {b: m[0] for b, m in rest.items()}
        stand = {b: p[0] for b, p in stand.items()}
        leg = np.linalg.norm(stand["thigh_l"] - stand["calf_l"]) + np.linalg.norm(stand["calf_l"] - stand["foot_l"])
        self.scale = .815 / leg
        self.rot, self.at = {}, {}
        for bone in NAMES:
            c = np.eye(3)
            stem, side = bone.rsplit("_", 1) if bone[-2:] in ("_l", "_r") else (bone, "")
            ahead = {"upperarm": "lowerarm", "lowerarm": "hand", "thigh": "calf", "calf": "foot"}.get(stem)
            if ahead:
                d = stand[f"{ahead}_{side}"] - stand[bone]
                if "arm" in stem:
                    s = np.sign(d[0])
                    c = skeleton.turn(np.array([s, 0, 0]), d) @ np.array([[0, -s, 0], [s, 0, 0], [0, 0, 1.]])
                else:
                    c = skeleton.turn(skeleton.DOWN, d)
            elif stem == "hand":
                s = np.sign(stand[bone][0])
                c = np.array([[0, -s, 0], [s, 0, 0], [0, 0, 1.]])
            self.rot[bone] = MIRROR @ (world[bone] @ rest[bone].T @ c) @ MIRROR
            self.at[bone] = place[bone] * self.scale @ MIRROR
        for s in "lr":
            self.at["toe_" + s] = place["ball_" + s] * self.scale @ MIRROR
        self.count = len(self.at["pelvis"])

    def _play(self, g, blob, take):
        def read(i):
            a = g["accessors"][i]
            v = g["bufferViews"][a["bufferView"]]
            n = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}[a["type"]]
            kind, unit = {5126: ("<f4", 1), 5122: ("<i2", 32767), 5120: ("i1", 127)}[a["componentType"]]
            at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
            return (np.frombuffer(blob, kind, a["count"] * n, at).reshape(-1, n) / unit).astype(float)
        nodes = g["nodes"]
        length = max(g["accessors"][s["input"]]["max"][0] for s in take["samplers"])
        t = np.arange(int(length * FPS) + 1) / FPS
        turn, move = {}, {}
        for c in take["channels"]:
            s = take["samplers"][c["sampler"]]
            x, y = read(s["input"])[:, 0], read(s["output"])
            path = c["target"]["path"]
            if path == "scale":
                continue
            if path == "rotation":
                y = y.copy()
                for i in range(1, len(y)):
                    if y[i] @ y[i - 1] < 0:
                        y[i] = -y[i]
            if s.get("interpolation") == "STEP":
                y = y[np.clip(np.searchsorted(x, t, "right") - 1, 0, len(x) - 1)]
            else:
                y = np.stack([np.interp(t, x, y[:, k]) for k in range(y.shape[1])], 1)
            (turn if path == "rotation" else move)[c["target"]["node"]] = y
        up = {k: i for i, n in enumerate(nodes) for k in n.get("children", ())}
        world, place = {}, {}

        def solve(i):
            if i in world:
                return
            q = turn.get(i, np.tile(np.array(nodes[i].get("rotation", (0, 0, 0, 1.)), float), (len(t), 1)))
            p = move.get(i, np.tile(np.array(nodes[i].get("translation", (0, 0, 0.)), float), (len(t), 1)))
            r = _matrix(q)
            if i in up:
                solve(up[i])
                p = place[up[i]] + np.einsum("nij,nj->ni", world[up[i]], p)
                r = world[up[i]] @ r
            world[i], place[i] = r, p
        out = {}, {}
        for i, n in enumerate(nodes):
            bone = PLAIN.get(n.get("name"), n.get("name"))
            if bone in skeleton.BONES:
                solve(i)
                out[0][bone], out[1][bone] = world[i], place[i]
        return out

    def turned(self, degrees):
        r = _rotation("Y", np.array([degrees]))[0]
        self.rot = {b: r @ m for b, m in self.rot.items()}
        self.at = {b: p @ r.T for b, p in self.at.items()}
        return self
