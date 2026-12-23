"""MakeHuman bodies, clothes and skin weights as numpy arrays.

Reads two CC0 asset sets (see tools/characters/README.md):
  MH   makehumancommunity/makehuman, makehuman/data (morph targets, jaw weights)
  WEB  ffunch/vrm-avatar-maker, web/assets (base mesh, fitted clothing, skins, game skeleton)
Everything here stays in MakeHuman space: decimetres, y up, facing +z, the left side on +x.
"""
import gzip
import json
import os
import numpy as np

SOURCE = os.environ.get("OPLOO_CHARACTER_SOURCES", "/home/user")
MH = os.path.join(SOURCE, "makehumancommunity/makehuman/makehuman/data")
WEB = os.path.join(SOURCE, "ffunch/vrm-avatar-maker/web/assets")


def _load(meta, blob):
    info = json.load(open(os.path.join(WEB, meta)))
    data = gzip.open(os.path.join(WEB, blob)).read()
    kinds = {"f": np.float32, "I": np.uint32, "H": np.uint16}
    out = {}
    for name, (offset, count, kind, *_) in info["layout"].items():
        out[name] = np.frombuffer(data, kinds[kind], count, offset)
    return info, out


def target(name):
    path = os.path.join(MH, "targets", name + ".target")
    rows = [l.split() for l in open(path) if l.strip() and l[0] != "#"]
    rows = np.array(rows, dtype=np.float64).reshape(-1, 4)
    return rows[:, 0].astype(int), rows[:, 1:4]


class Human:
    """One shaped body. `morphs` maps MakeHuman target names to weights."""

    def __init__(self, morphs):
        _, base = _load("base.json", "base.bin.gz")
        self.v = base["positions"].reshape(-1, 3).astype(np.float64)
        self.source = base["source"].astype(int)
        self.uv = base["uv"].reshape(-1, 2).astype(np.float64)
        self.tris = base["indices"].reshape(-1, 3).astype(int)
        for name, weight in morphs.items():
            index, delta = target(name)
            self.v[index] += weight * delta
        rig, skin = _load("rig.json", "skin.bin.gz")
        self.bones = [b["name"] for b in rig["bones"]]
        self.parents = [b["parent"] for b in rig["bones"]]

        def end(spec):
            return self.v[rig["cubes"][spec["cube"]] if "cube" in spec else spec["mean"]].mean(0)
        self.head = {b["name"]: end(b["head"]) for b in rig["bones"]}
        self.tail = {b["name"]: end(b["tail"]) for b in rig["bones"]}
        joints = skin["joints"].reshape(-1, 4).astype(int)
        weights = skin["weights"].reshape(-1, 4)
        self.w = np.zeros((len(self.v), len(self.bones) + 1))
        np.add.at(self.w, (np.arange(len(self.v))[:, None], joints), weights)
        # The game skeleton has no jaw. Take its weights from MakeHuman's default rig.
        jaw = json.load(open(os.path.join(MH, "rigs/default_weights.mhw")))["weights"]
        self.bones.append("jaw")
        self.parents.append(self.bones.index("head"))
        amount = np.zeros(len(self.v))
        for name, pairs in jaw.items():
            if name == "jaw" or name.startswith(("tongue", "special04", "oris04", "oris06", "oris07")):
                for i, x in pairs:
                    amount[int(i)] += x
        amount = np.clip(amount, 0, 1)
        self.w *= (1 - amount)[:, None]
        self.w[:, -1] = amount
        cube = json.load(open(os.path.join(MH, "rigs/default.mhskel")))
        joint = cube["joints"][cube["bones"]["jaw"]["head"]]
        self.head["jaw"] = self.v[joint].mean(0)
        self.ground = self.v[self.source].min(0)[1]

    def body(self, hide=()):
        hidden = np.zeros(len(self.v), bool)
        hidden[list(hide)] = True
        for _ in range(2):
            # Keep a rim of skin under open collars and cuffs.
            faces = self.source[self.tris]
            hidden[faces[(~hidden[faces]).any(1)].ravel()] = False
        tris = self.tris[~hidden[self.source[self.tris]].any(1)]
        return Part("body", self.v[self.source], self.uv, tris, self.w[self.source])

    def item(self, name):
        info, d = _load(f"items/{name}.json", f"items/{name}.bin.gz")
        refs = d["refs"].reshape(-1, 3).astype(int)
        weights = d["weights"].reshape(-1, 3).astype(np.float64)
        offset = d["offsets"].reshape(-1, 3).astype(np.float64)
        scale = np.ones(3)
        for axis, (a, b, size) in info["scale"].items():
            k = "xyz".index(axis)
            scale[k] = abs(self.v[a, k] - self.v[b, k]) / size
        points = (self.v[refs] * weights[..., None]).sum(1) + offset * scale
        bones = (self.w[refs] * weights[..., None]).sum(1)
        bones = np.clip(bones, 0, None)
        bones /= np.maximum(bones.sum(1, keepdims=True), 1e-9)
        source = d["source"].astype(int)
        part = Part(name, points[source], d["uv"].reshape(-1, 2).astype(np.float64),
                    d["indices"].reshape(-1, 3).astype(int), bones[source])
        part.hides = d["delete"].astype(int)
        part.texture = os.path.join(WEB, "textures", info["texture"])
        return part


class Part:
    def __init__(self, name, v, uv, tris, w):
        self.name, self.v, self.uv, self.w = name, v.copy(), uv.copy(), w.copy()
        self.tris = tris.copy()
        self.compact()

    def compact(self):
        used = np.unique(self.tris)
        remap = np.full(len(self.v), -1)
        remap[used] = np.arange(len(used))
        self.v, self.uv, self.w = self.v[used], self.uv[used], self.w[used]
        self.tris = remap[self.tris]
        return self
