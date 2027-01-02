"""Microsoft Rocketbox people (MIT licence, see README.md) as numpy arrays.

The result looks like human.Human: decimetres, y up, facing +z, the left side on +x, with the bone names
that skeleton.py knows. One mesh holds the whole person; `sheet` says which texture a triangle uses.
"""
import glob
import os
import bpy
import numpy as np
from PIL import Image

SOURCE = os.environ.get("OPLOO_CHARACTER_SOURCES", "/home/user")
AVATARS = os.path.join(SOURCE, "microsoft/microsoft-rocketbox/Assets/Avatars/*")
SHEETS = ["body", "head", "opacity", "helmet", "tools"]

NAMES = {"Pelvis": "pelvis", "Spine": "spine_01", "Spine1": "spine_02", "Spine2": "spine_03", "Neck": "neck_01",
         "Head": "head", "MJaw": "jaw"}
for side, end in (("L", "_l"), ("R", "_r")):
    NAMES.update({f"{side} {a}": b + end for a, b in (
        ("Clavicle", "clavicle"), ("UpperArm", "upperarm"), ("Forearm", "lowerarm"), ("Hand", "hand"),
        ("Thigh", "thigh"), ("Calf", "calf"), ("Foot", "foot"), ("Toe0", "ball"))})
    for i, finger in enumerate(("thumb", "index", "middle", "ring", "pinky")):
        for k, joint in enumerate(("", "1", "2")):
            NAMES[f"{side} Finger{i}{joint}"] = f"{finger}_0{k + 1}{end}"
BELOW = ("MJaw", "MBottomLip", "MTongue", "LMouthBottom", "RMouthBottom")      # these move with the jaw


def ours(p):
    """Blender (metres, z up, facing -y) -> decimetres, y up, facing +z."""
    return np.asarray(p, float)[..., [0, 2, 1]] * [10, 10, -10]


class Person:
    def __init__(self, name, face):
        """face: weights of the facial shapes in the file, by name."""
        folder, = glob.glob(os.path.join(AVATARS, name))
        path, = glob.glob(os.path.join(folder, "Export", "*_facial.fbx"))
        self.textures = os.path.join(folder, "Textures")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=path)
        ob, = [o for o in bpy.data.objects if o.type == "MESH" and "hipoly" in o.name]
        rig, = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        mesh, count = ob.data, len(ob.data.vertices)
        world = np.array(ob.matrix_world)

        def points(block):
            a = np.empty(count * 3, np.float32)
            block.foreach_get("co", a)
            return a.reshape(-1, 3).astype(float)
        keys = mesh.shape_keys.key_blocks
        base = points(keys["Basis"].data)
        v = base + sum(w * (points(keys[k].data) - base) for k, w in face.items())
        v = ours(v @ world[:3, :3].T + world[:3, 3])

        bones = [b.name[6:] for b in rig.data.bones]
        place = {b.name[6:]: ours(rig.matrix_world @ b.head_local) for b in rig.data.bones}
        last = {b.name[6:]: ours(rig.matrix_world @ b.tail_local) for b in rig.data.bones}
        self.spot = place
        self.bones = list(dict.fromkeys(NAMES.values()))
        self.head = {NAMES[b]: place[b] for b in bones if b in NAMES}
        self.tail = {NAMES[b]: last[b] for b in bones if b in NAMES}
        for end in ("_l", "_r"):
            for finger in ("thumb", "index", "middle", "ring", "pinky"):
                # The files have no useful tail for these.
                a, b, c = (self.head[f"{finger}_0{k}{end}"] for k in (1, 2, 3))
                self.tail[f"{finger}_01{end}"], self.tail[f"{finger}_02{end}"] = b, c
                self.tail[f"{finger}_03{end}"] = c + (c - b) * .9
        w = np.zeros((count, len(self.bones)))
        groups = []
        for g in ob.vertex_groups:
            bone = g.name[6:]
            into = NAMES.get(bone, "jaw" if bone in BELOW else "head")
            groups.append(self.bones.index(into))
        for i, vertex in enumerate(mesh.vertices):
            for g in vertex.groups:
                w[i, groups[g.group]] += g.weight
        # Split the corners of the mouth between both jaws, so they do not tear when it opens.
        self.w = w / np.maximum(w.sum(1, keepdims=True), 1e-9)
        # The joint of our skull sits just below the eyes, as in the other bodies. The hit shapes count on that.
        eyes = (place["LEye"] + place["REye"]) / 2
        self.head["head"] = eyes - [0, .375, .915]
        for end in ("_l", "_r"):
            self.head["foot" + end] = self.head["foot" + end] * [1, 0, 1] + [0, v[:, 1].min() + .74, 0]
            self.head["ball" + end] = self.head["ball" + end] * [1, 0, 1] + [0, v[:, 1].min() + .11, 0]

        mesh.calc_loop_triangles()
        n = len(mesh.loop_triangles)
        loops, kind = np.empty(n * 3, int), np.empty(n, int)
        mesh.loop_triangles.foreach_get("loops", loops)
        mesh.loop_triangles.foreach_get("material_index", kind)
        corner = np.empty(len(mesh.loops), int)
        mesh.loops.foreach_get("vertex_index", corner)
        uv = np.empty(len(mesh.loops) * 2, np.float32)
        mesh.uv_layers[0].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        stems = [next(i for i, s in enumerate(SHEETS) if m.name.lower().endswith(s)) for m in mesh.materials]
        sheet = np.array(stems)[kind]
        # One vertex per corner that differs in place, texture place or texture.
        of = np.repeat(sheet, 3)
        key = np.c_[corner[loops], of, np.round(uv[loops] * 16384)].astype(np.int64)
        _, first, inverse = np.unique(key, axis=0, return_index=True, return_inverse=True)
        self.source = corner[loops[first]]
        self.uv, self.kind = uv[loops[first]].astype(float), of[first]
        self.tris, self.sheet = inverse.reshape(-1, 3), sheet
        self.v = v

    def wear(self, other, drop=()):
        """Take the head and hair of somebody else. All men share one skeleton, and so do all women."""
        mine, theirs = np.isin(self.sheet, (1, 2, *drop), invert=True), np.isin(other.sheet, (1, 2))
        self.heads = other.textures
        self.spot = other.spot
        for bone in ("head", "jaw"):
            self.head[bone] = other.head[bone]
        corners, points = len(self.source), len(self.v)
        self.v, self.w = np.concatenate([self.v, other.v]), np.concatenate([self.w, other.w])
        self.source = np.concatenate([self.source, other.source + points])
        self.uv, self.kind = np.concatenate([self.uv, other.uv]), np.concatenate([self.kind, other.kind])
        self.tris = np.concatenate([self.tris[mine], other.tris[theirs] + corners])
        self.sheet = np.concatenate([self.sheet[mine], other.sheet[theirs]])
        # Only what is still used.
        used, tris = np.unique(self.tris, return_inverse=True)
        self.tris, self.uv, self.kind = tris.reshape(-1, 3), self.uv[used], self.kind[used]
        kept, self.source = np.unique(self.source[used], return_inverse=True)
        self.v, self.w = self.v[kept], self.w[kept]

    def image(self, sheet, what, size=None):
        """A texture as floats, bottom row first. Alpha is kept."""
        folder = getattr(self, "heads", self.textures) if sheet in ("head", "opacity") else self.textures
        found = [p for p in glob.glob(os.path.join(folder, "*.tga"))
                 if f"_{sheet}_{what}" in p.lower() and " - " not in os.path.basename(p)
                 and "wrinkle" not in p.lower()]
        if not found:
            return None
        im = Image.open(sorted(found)[0])
        im = im.convert("RGBA" if im.mode == "RGBA" else "RGB")
        if size:
            im = im.resize(size, Image.LANCZOS)
        return np.asarray(im, np.float32)[::-1] / 255
