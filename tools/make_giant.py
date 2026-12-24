"""Sculpts Tôntje d'n Giant: the bronze dwarf of make_dwarf.py, grown to five metres and cracked open.

Needs Blender's Python module: pip install bpy numpy scikit-image, then run python tools/make_giant.py.
Writes the mesh with its joints and textures to Game/Assets/Oploo/Resources/Giant. The clay is worked at the
size of a man, with X to his right, Y up from the ground and Z ahead, and is enlarged by SCALE on export.
GiantPose.cs reads the joints and moves them.
"""
import os
import struct
import sys

import bpy
import bmesh  # only exists once bpy is loaded
import numpy as np
from skimage.measure import marching_cubes

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "characters"))
from unity_meta import write_meta  # noqa: E402

GAME = os.path.join(HERE, "..", "Game")
OUT = os.path.join(GAME, "Assets", "Oploo", "Resources", "Giant")
STEP = float(os.environ.get("GIANT_STEP", ".0055"))
SIZE = int(os.environ.get("GIANT_SIZE", "2048"))
SCALE = 3.2


def unit(v):
    v = np.asarray(v, np.float32)
    return v / np.linalg.norm(v)


low = np.array([-.76, -.03, -.42], np.float32)
high = np.array([.76, 1.72, .48], np.float32)
axes = [np.arange(a, b, STEP, np.float32) for a, b in zip(low, high)]
grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)

# The clay itself and the head are the same as those of the dwarf, so take them from his script.
dwarf = open(os.path.join(HERE, "make_dwarf.py"), encoding="utf-8").read()
exec(dwarf[dwarf.index("class Clay:"):dwarf.index("clay = Clay()")])
UP = np.array([0, 1, 0], np.float32)
clay = Clay()  # noqa: F821
ball, limb = clay.ball, clay.limb
side = np.array([1, 0, 0], np.float32)
face = unit((0, -.10, .995))
spine = np.cross(face, side)
S = (side, spine)


def body(right, height, forward):
    return np.array([0, .60, -.02], np.float32) + side * right + spine * height + face * forward


# Belly, chest and back.
ball(body(0, .12, 0), (.215, .135, .18), .04, *S)
ball(body(0, .25, .06), (.225, .175, .195), .06, *S)
ball(body(0, .43, -.01), (.235, .165, .165), .06, *S)
ball(body(0, .56, -.03), (.27, .09, .13), .05, *S)
for s in (-1, 1):
    ball(body(s * .10, .485, .115), (.108, .072, .055), .025, *S)
    ball(body(s * .14, .47, -.13), (.105, .13, .06), .035, *S)
    ball(body(s * .09, .63, -.05), (.11, .065, .085), .035, *S)
    for i in range(3):
        ball(body(s * .055, .33 - .075 * i, .20 - .004 * i), (.05, .034, .03), .02, *S)
    for i in range(4):
        limb(body(s * .20, .40 - .045 * i, .06), body(s * .13, .375 - .045 * i, .155), .013, .010, .014)
ball(body(0, .20, .225), (.014, .014, .02), .012, side, cut=True)

joints = {}


def put(name, point):
    joints[name] = np.asarray(point, np.float32)


put("pelvis", (0, .70, -.02))
put("chest", body(0, .30, -.03))
put("head", body(0, .66, .0))


def fist(wrist, ahead, palm, s):
    """A closed hand. The thumb closes over the fingers on side s of the axis he grips along."""
    ahead = unit(ahead)
    palm = unit(palm - ahead * np.dot(palm, ahead))
    grip = np.cross(palm, ahead) * s
    ball(wrist + ahead * .05, (.062, .034, .062), .02, grip, palm)
    for i in range(4):
        a = wrist + ahead * (.098 - .006 * abs(i - 1.3)) + grip * ((1.5 - i) * .031)
        b = a + unit(ahead * .75 + palm * .75) * .05
        c = b + unit(palm - ahead * .55) * .05
        limb(a - ahead * .02, b, .0215, .020, .010)
        limb(b, c, .020, .018, .006)
        limb(c, c - ahead * .035, .017, .014, .006)
    a = wrist + ahead * .035 + grip * .055
    b = a + unit(ahead * .75 + grip * .35 + palm * .75) * .06
    limb(a, b, .024, .021, .012)
    limb(b, b + unit(palm * .7 + ahead * .25 - grip * .75) * .05, .021, .016, .006)


for s, tag in ((1, "R"), (-1, "L")):
    # Legs a little apart.
    hip, knee, ankle = (np.array(v, np.float32) for v in
                        ((s * .125, .70, -.02), (s * .165, .395, .015), (s * .18, .078, -.02)))
    put("thigh" + tag, hip)
    put("shin" + tag, knee)
    put("foot" + tag, ankle)
    limb(hip, knee, .125, .085, .04)
    limb(knee, ankle, .082, .055, .03)
    ball(knee + np.array([0, 0, .022]), (.072, .075, .06), .025)
    ball(knee * .62 + ankle * .38 - np.array([0, 0, .035]), (.072, .12, .072), .035)
    toe = unit((s * .16, 0, 1))
    across = unit(np.cross(UP, toe))
    ball(ankle + toe * .07 - UP * .030, (.062, .045, .125), .03, across)
    ball(ankle - toe * .035 - UP * .028, (.052, .048, .055), .02)
    for i in range(5):
        p = ankle + toe * (.185 - .012 * i) + across * s * ((i - 1.6) * .029) - UP * .045
        ball(p, (.019 - .0015 * i + (.005 if i == 0 else 0), .021, .032), .009, across)
    # Arms away from the body, with fists.
    shoulder = body(s * .275, .55, -.02)
    elbow = np.array([s * .475, .90, -.045], np.float32)
    wrist = np.array([s * .595, .69, .03], np.float32)
    put("arm" + tag, shoulder)
    put("fore" + tag, elbow)
    put("hand" + tag, wrist)
    ball(shoulder, (.115, .11, .108), .04)
    limb(shoulder, elbow, .092, .066, .03)
    ball((shoulder + elbow) * .5 + np.array([0, .015, .022]), (.078, .085, .075), .03)
    limb(elbow, wrist, .068, .045, .025)
    ball(elbow * .66 + wrist * .34, (.076, .08, .076), .03)
    fist(wrist, wrist - elbow, np.array([-s, -.55, 0]), s)

# Head, beard and cap of the dwarf, a third larger, with a scowl.
BIG = 1.34
look = unit((0, -.08, .997))
ear = np.array([1, 0, 0], np.float32)
crown = unit(np.cross(look, ear))
skull = body(0, .83, .075)


def head(right, height, forward):
    return skull + (ear * right + crown * height + look * forward) * BIG


limb(body(0, .58, -.03), skull - crown * .06, .125, .11, .05)
exec(dwarf[dwarf.index("def ball(c, r, *rest"):dwarf.index("field = clay.d")])
for s in (-1, 1):
    limb(head(s * .012, .036, .142), head(s * .075, .064, .108), .0125, .010, .008)
ball(head(0, -.076, .135), (.034, .020, .03), .006, ear, crown, cut=True)
eyes = [head(s * .043, .030, .1185) for s in (-1, 1)]

p = grid
marks = (np.sin(p[..., 0] * 71 + 3 * np.sin(p[..., 1] * 33)) * np.sin(p[..., 1] * 63 + 2 * np.sin(p[..., 2] * 41))
         * np.sin(p[..., 2] * 67 + 2 * np.sin(p[..., 0] * 29)))


def surface(field):
    v, f = marching_cubes(field, 0, spacing=(STEP,) * 3)[:2]
    return v + low, f


skin = surface(clay.d + marks * .0020)
# Torn trousers.
cloth = Clay()  # noqa: F821
cloth.ball(body(0, .10, 0), (.232, .135, .20), .04, *S)
for tag in "RL":
    hip, knee, ankle = joints["thigh" + tag], joints["shin" + tag], joints["foot" + tag]
    cloth.limb(hip, knee, .150, .122, .04)
    cloth.limb(knee, knee * .38 + ankle * .62 - np.array([0, 0, .012], np.float32), .122, .122, .03)
still = np.clip(np.abs(p[..., 1] - .39) / .11, 0, 1)
folds = (np.sin(p[..., 1] * 62 + p[..., 0] * 26 * np.sign(p[..., 0]) + 2.2 * np.sin(p[..., 2] * 13 + p[..., 0] * 9))
         * .0065 * (1 - still * .75)
         + np.sin(p[..., 0] * 48 + p[..., 2] * 37 + 1.5 * np.sin(p[..., 1] * 17)) * .0045)
hem = .215 + .022 * np.sin(p[..., 0] * 75) + .02 * np.sin(p[..., 2] * 90 + 1)
trousers = np.maximum(np.maximum(cloth.d + folds, hem - p[..., 1]),
                      (p - np.array([0, .60, -.02], np.float32)) @ spine - .175)
inside = trousers
trousers = surface(trousers)
# A rope for a belt.
rope = Clay()  # noqa: F821
for t in np.linspace(0, 2 * np.pi, 90, endpoint=False):
    c = body(np.sin(t) * .222, .165 + .004 * np.sin(t * 2), np.cos(t) * .196 + .012)
    rope.ball(c, (.012, .021, .014), .004, unit(side * np.cos(t) - face * np.sin(t) + spine * .7), face)
rope.ball(body(-.215, .165, .07), (.026, .028, .026), .006)
rope = surface(rope.d)
print("sculpt", len(skin[0]), "points, height", skin[0][:, 1].max() * SCALE)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def mesh(name, v, f):
    m = bpy.data.meshes.new(name)
    # Blender is right handed with Z up. Swapping Y and Z converts both ways.
    m.from_pydata(np.stack([v[:, 0], v[:, 2], v[:, 1]], 1).tolist(), [], f.tolist())
    m.validate()
    o = bpy.data.objects.new(name, m)
    scene.collection.objects.link(o)
    return o


def only(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


def edit(*steps):
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    for step in steps:
        step()
    bpy.ops.object.mode_set(mode="OBJECT")


def eyeball(name, rings):
    parts = []
    for e in eyes:
        c = e + look * .002
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.0165, segments=rings * 2, ring_count=rings,
                                             location=(c[0], c[2], c[1]))
        parts.append(bpy.context.object)
    only(*parts)
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.shade_smooth()
    return o


fine, game = [], []
for name, (v, f), count in (("skin", skin, 15000), ("cloth", trousers, 4200), ("rope", rope, 1500)):
    o = mesh(name, v, f)
    only(o)
    edit(lambda: bpy.ops.mesh.normals_make_consistent(inside=False))
    bpy.ops.object.shade_smooth()
    fine.append(o)
    g = o.copy()
    g.data = o.data.copy()
    scene.collection.objects.link(g)
    only(g)
    shrink = g.modifiers.new("shrink", "DECIMATE")
    shrink.ratio = count / len(g.data.polygons)
    bpy.ops.object.modifier_apply(modifier="shrink")
    if name == "skin":
        # Legs that the trousers hide.
        at = np.array([v.co for v in g.data.vertices])[:, [0, 2, 1]]
        cell = np.clip(((at - low) / STEP).round().astype(int), 0, np.array(inside.shape) - 1)
        deep = inside[tuple(cell.T)] < -.028
        cut = bmesh.new()
        cut.from_mesh(g.data)
        cut.faces.ensure_lookup_table()
        bmesh.ops.delete(cut, geom=[q for q in cut.faces if all(deep[v.index] for v in q.verts)], context="FACES")
        cut.to_mesh(g.data)
        cut.free()
    game.append(g)
fine.append(eyeball("eyes", 16))
game.append(eyeball("glow", 6))
for i, g in enumerate(game):
    mark = g.data.attributes.new("part", "INT", "POINT")
    mark.data.foreach_set("value", [i] * len(g.data.vertices))
only(*game)
bpy.ops.object.join()
game = bpy.context.object
edit(lambda: bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.003))


class Paint:
    """A flat material that shows one colour, for baking."""

    def __init__(self, name):
        self.m = bpy.data.materials.new(name)
        self.m.use_nodes = True
        self.nodes, self.links = self.m.node_tree.nodes, self.m.node_tree.links
        self.nodes.clear()
        self.emit, out = self.node("Emission"), self.node("OutputMaterial")
        self.links.new(self.emit.outputs[0], out.inputs[0])
        self.place = self.node("NewGeometry")
        self.looks = {}

    def node(self, kind, **values):
        n = self.nodes.new("ShaderNode" + kind)
        for k, v in values.items():
            n.inputs[k].default_value = v
        return n

    def math(self, op, a, b=None, c=None):
        n = self.node("Math")
        n.operation = op
        n.use_clamp = op == "MULTIPLY_ADD"
        for i, x in enumerate((a, b, c)):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                self.links.new(x, n.inputs[i])
        return n.outputs[0]

    def blend(self, amount, a, b):
        n = self.node("Mix")
        n.data_type = "RGBA"
        self.links.new(amount, n.inputs[0])
        for i, x in ((6, a), (7, b)):
            if isinstance(x, tuple):
                n.inputs[i].default_value = (*x, 1)
            else:
                self.links.new(x, n.inputs[i])
        return n.outputs[2]

    def noise(self, scale, detail, vector=None):
        n = self.node("TexNoise", Scale=scale, Detail=detail)
        self.links.new(vector or self.place.outputs["Position"], n.inputs["Vector"])
        return n.outputs[0]

    def join(self, r, g, b):
        n = self.node("CombineColor")
        for i, x in enumerate((r, g, b)):
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                self.links.new(x, n.inputs[i])
        return n.outputs[0]

    def hollow(self, distance):
        n = self.node("AmbientOcclusion", Distance=distance)
        n.samples = 12
        return n.outputs["AO"]

    def show(self, look):
        x = self.looks[look]
        for old in list(self.emit.inputs[0].links):
            self.links.remove(old)
        if isinstance(x, tuple):
            self.emit.inputs[0].default_value = (*x, 1)
        else:
            self.links.new(x, self.emit.inputs[0])


# Dark bronze with patina, rubbed bright on the high spots and split by cracks.
bronze = Paint("bronze")
worn = bronze.math("MULTIPLY_ADD", bronze.place.outputs["Pointiness"], 11.0, -5.6)
deep = bronze.math("MULTIPLY_ADD", bronze.hollow(.05), 1.35, -.3)
green = bronze.math("MULTIPLY_ADD", bronze.noise(9, 8), 5.0, -2.1)
colour = bronze.blend(green, (.085, .066, .045), (.12, .17, .125))
colour = bronze.blend(worn, colour, (.36, .27, .15))
colour = bronze.blend(deep, (.012, .011, .009), colour)
bend = bronze.node("TexNoise", Scale=7, Detail=4)
bronze.links.new(bronze.place.outputs["Position"], bend.inputs["Vector"])
warp = bronze.node("VectorMath")
warp.operation = "MULTIPLY_ADD"
bronze.links.new(bend.outputs["Color"], warp.inputs[0])
warp.inputs[1].default_value = (.16, .16, .16)
bronze.links.new(bronze.place.outputs["Position"], warp.inputs[2])
split = bronze.node("TexVoronoi", Scale=5.2)
split.feature = "DISTANCE_TO_EDGE"
bronze.links.new(warp.outputs[0], split.inputs["Vector"])
bronze.looks = {"albedo": colour, "mask": bronze.join(.8, bronze.hollow(.12), bronze.math("MULTIPLY_ADD", worn, .22, .46)),
                "crack": bronze.join(split.outputs[0], bronze.noise(2.6, 1), 0), "place": bronze.place.outputs["Position"]}
wool = Paint("wool")
wool.looks = {"albedo": wool.blend(wool.math("MULTIPLY_ADD", wool.noise(14, 8), 2.6, -.8), (.018, .017, .016), (.085, .075, .06)),
              "mask": wool.join(0, wool.hollow(.12), .1), "crack": (1, 0, 0), "place": (9, 9, 9)}
hemp = Paint("hemp")
hemp.looks = {"albedo": hemp.blend(hemp.noise(60, 3), (.10, .07, .04), (.27, .20, .11)),
              "mask": hemp.join(0, hemp.hollow(.05), .12), "crack": (1, 0, 0), "place": (9, 9, 9)}
ember = Paint("ember")
ember.looks = {"albedo": (.4, .12, .02), "mask": (0, 1, .3), "crack": (0, 1, 0), "place": (9, 9, 9)}
paints = (bronze, wool, hemp, ember)
for o, paint in zip(fine, paints):
    o.data.materials.append(paint.m)

target = bpy.data.materials.new("target")
target.use_nodes = True
picture = target.node_tree.nodes.new("ShaderNodeTexImage")
target.node_tree.nodes.active = picture
game.data.materials.clear()
game.data.materials.append(target)
scene.render.engine = "CYCLES"
scene.cycles.samples = 5
scene.render.bake.use_selected_to_active = True
scene.render.bake.cage_extrusion = .010
scene.render.bake.margin = 8
only(*fine, game)


def bake(look):
    image = bpy.data.images.new(look, SIZE, SIZE, float_buffer=True, is_data=True)
    picture.image = image
    for paint in paints:
        if look != "normal":
            paint.show(look)
    bpy.ops.object.bake(type="NORMAL" if look == "normal" else "EMIT")
    pixels = np.empty(SIZE * SIZE * 4, np.float32)
    image.pixels.foreach_get(pixels)
    print("baked", look, flush=True)
    return pixels.reshape(SIZE, SIZE, 4)[::-1, :, :3]


def save(name, values, linear=True, quality=92, size=SIZE):
    from PIL import Image
    if not linear:
        values = np.where(values <= .0031308, values * 12.92, 1.055 * np.maximum(values, 1e-6) ** (1 / 2.4) - .055)
    image = Image.fromarray((np.clip(values, 0, 1) * 255 + .5).astype(np.uint8))
    if size != SIZE:
        image = image.resize((size, size), Image.LANCZOS)
    path = os.path.join(OUT, name)
    image.save(path, **({"quality": quality} if name.endswith("jpg") else {}))
    write_meta(path, GAME, linear=linear)


os.makedirs(OUT, exist_ok=True)
write_meta(OUT, GAME)
crack = bake("crack")
# He is split open over the heart, the place to aim for.
heart = body(0, .40, .17)
gap = np.linalg.norm((bake("place")[..., [0, 2, 1]] - heart) / (.17, .15, .16), axis=-1)
open_wide = np.clip(1.25 - gap, 0, 1)


def ratio(most, least):
    """Distance to the nearest crack over the width it has there."""
    width = least + (most - least) * np.clip((crack[..., 1] - .44) / .22, 0, 1)
    return crack[..., 0] / np.maximum(width, open_wide * most * 1.5)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


thin, wide = ratio(.030, .0005), ratio(.052, .012)
albedo = bake("albedo") * (.12 + .88 * smooth(.5, 1.05, thin))[..., None]
save("giant_albedo.jpg", albedo, linear=False)
save("giant_normal.jpg", bake("normal"))
mask = bake("mask")
save("giant_mask.png", np.stack([mask[..., 0], mask[..., 1], mask[..., 0] * 0, mask[..., 2]], -1), size=SIZE // 2)
for name, d in (("giant_glow", thin), ("giant_glow_wide", wide)):
    heat = 1 - smooth(0, .72, d)
    core = 1 - smooth(0, .30, d)
    save(name + ".jpg", np.stack([heat * .8 + core * .2, heat * .10 + core * .30, heat * .008 + core * .04], -1),
         linear=False, size=SIZE // 2)

# How far each point follows each joint: by its distance to the bones, measured against their thickness.
NAMES = ["pelvis", "chest", "head", "armR", "foreR", "handR", "armL", "foreL", "handL",
         "thighR", "shinR", "footR", "thighL", "shinL", "footL"]
PARENT = [-1, 0, 1, 1, 3, 4, 1, 6, 7, 0, 9, 10, 0, 12, 13]
tips = {"pelvis": (joints["pelvis"] - UP * .04, joints["chest"], .20), "chest": (joints["chest"], body(0, .58, -.02), .21),
        "head": (joints["head"] + spine * .05, joints["head"] + spine * .32, .17)}
for tag in "RL":
    a, b, c = joints["arm" + tag], joints["fore" + tag], joints["hand" + tag]
    tips["arm" + tag], tips["fore" + tag] = (a, b, .085), (b, c, .06)
    tips["hand" + tag] = (c, c + unit(c - b) * .13, .06)
    a, b, c = joints["thigh" + tag], joints["shin" + tag], joints["foot" + tag]
    tips["thigh" + tag], tips["shin" + tag] = (a, b, .115), (b, c, .075)
    tips["foot" + tag] = (c - np.array([0, .03, .03]), c + np.array([0, -.045, .20]), .055)
data = game.data
at = np.array([v.co for v in data.vertices], np.float32)[:, [0, 2, 1]]
part = np.empty(len(at), np.int32)
data.attributes["part"].data.foreach_get("value", part)
reach = []
for name in NAMES:
    a, b, r = (np.asarray(x, np.float32) for x in tips[name])
    t = np.clip((at - a) @ (b - a) / np.dot(b - a, b - a), 0, 1)
    reach.append(np.linalg.norm(at - a - t[:, None] * (b - a), axis=1) - r)
reach = np.stack(reach, 1)
# Beard and cap stay with the head, and the arms do not pull on the ribs.
beard = (at[:, 1] > head(0, -.21, 0)[1]) & (at[:, 2] > .045) & (np.abs(at[:, 0]) < .20)
reach[beard | (part == 3) | (at[:, 1] > head(0, -.02, 0)[1]), 2] = -1
weight = np.exp(-np.clip(reach - reach.min(1, keepdims=True), 0, 1) / .020)
best = reach.argmin(1)
near = np.eye(15, dtype=bool)
for i, q in enumerate(PARENT):
    if q >= 0:
        near[i, q] = near[q, i] = True
near[9, 12] = near[12, 9] = True
weight *= near[best]
weight[part == 2] = np.eye(15)[0]
# Even the borders out over the mesh, so that joints bend softly.
edge = np.array([e.vertices[:] for e in data.edges])
hold = (part >= 2) | beard
for _ in range(5):
    total, count = weight.copy(), np.ones(len(at))
    for a, b in ((0, 1), (1, 0)):
        np.add.at(total, edge[:, a], weight[edge[:, b]])
        np.add.at(count, edge[:, a], 1)
    weight = np.where(hold[:, None], weight, total / count[:, None])
rank = np.argsort(-weight, 1)[:, :4]
share = np.take_along_axis(weight, rank, 1)
share /= share.sum(1, keepdims=True)

data.calc_loop_triangles()
uv = data.uv_layers.active.data
points, order, seen = [], [], {}
for t in data.loop_triangles:
    for loop in reversed(t.loops):
        v = data.vertices[data.loops[loop].vertex_index]
        n = data.corner_normals[loop].vector
        key = (v.index, round(uv[loop].uv.x, 5), round(uv[loop].uv.y, 5))
        if key not in seen:
            seen[key] = len(points)
            q = v.co * SCALE
            points.append((q.x, q.z, q.y, n.x, n.z, n.y, *uv[loop].uv, *share[v.index], *rank[v.index]))
        order.append(seen[key])
assert len(points) < 65536
with open(os.path.join(OUT, "giant.bytes"), "wb") as f:
    f.write(b"OPG1" + struct.pack("<iii", len(NAMES), len(points), len(order)))
    for name, q in zip(NAMES, PARENT):
        f.write(struct.pack("<i3f", q, *(joints[name] * SCALE)))
    for q in points:
        f.write(struct.pack("<12f4B", *q[:12], *(int(i) for i in q[12:])))
    f.write(np.asarray(order, "<u2").tobytes())
write_meta(os.path.join(OUT, "giant.bytes"), GAME)
print("mesh", len(points), "points", len(order) // 3, "triangles")
print({k: tuple(round(float(x), 3) for x in v) for k, v in joints.items()})
