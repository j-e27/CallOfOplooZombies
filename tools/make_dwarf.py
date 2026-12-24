"""Sculpts Tôntje d'n Dwerg, the bronze dwarf on his bench beside the Watermolen.

Needs Blender's Python module: pip install bpy numpy scikit-image, then run python tools/make_dwarf.py.
Writes the mesh and its textures to Game/Assets/Oploo/Resources/Dwarf. Metres, with X along the bench towards
the bridge, Y up from the seat and Z towards the edge where his foot hangs over.
"""
import os
import struct
import sys

import bpy
import numpy as np
from skimage.measure import marching_cubes

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "characters"))
from unity_meta import write_meta  # noqa: E402

GAME = os.path.join(HERE, "..", "Game")
OUT = os.path.join(GAME, "Assets", "Oploo", "Resources", "Dwarf")
STEP = .0065
TRIANGLES = 9000
SIZE = 1024


def unit(v):
    v = np.asarray(v, np.float32)
    return v / np.linalg.norm(v)


low = np.array([-.24, -.16, -.5], np.float32)
high = np.array([.82, 1.12, .66], np.float32)
axes = [np.arange(a, b, STEP, np.float32) for a, b in zip(low, high)]
grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)


class Clay:
    """A distance field that grows by smooth unions. Each piece only touches its own neighbourhood."""

    def __init__(self):
        self.d = np.full(grid.shape[:3], .2, np.float32)

    def _add(self, centre, reach, distance, k, cut=False):
        box = tuple(slice(max(0, int((c - reach - l) / STEP)), max(1, int((c + reach - l) / STEP) + 1))
                    for c, l in zip(centre, low))
        old = self.d[box]
        new = distance(grid[box])
        if cut:
            h = np.clip(.5 - .5 * (old + new) / k, 0, 1)
            self.d[box] = old * (1 - h) - new * h + k * h * (1 - h)
            return
        h = np.clip(.5 + .5 * (old - new) / k, 0, 1)
        self.d[box] = old * (1 - h) + new * h - k * h * (1 - h)

    def ball(self, c, r, k=.03, x=(1, 0, 0), y=(0, 1, 0), cut=False):
        """Ellipsoid with radii r along the axes x, y and their cross product."""
        c = np.asarray(c, np.float32)
        r = np.broadcast_to(np.asarray(r, np.float32), 3)
        x = unit(x)
        y = unit(np.asarray(y, np.float32) - x * np.dot(x, y))
        frame = np.stack([x, y, np.cross(x, y)])

        def distance(p):
            q = (p - c) @ frame.T
            a = np.linalg.norm(q / r, axis=-1)
            return a * (a - 1) / np.maximum(np.linalg.norm(q / (r * r), axis=-1), 1e-4)
        self._add(c, float(r.max()) + .1, distance, k, cut)

    def limb(self, a, b, ra, rb, k=.025):
        a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
        ab = b - a

        def distance(p):
            t = np.clip(((p - a) @ ab) / np.dot(ab, ab), 0, 1)
            return np.linalg.norm(p - a - t[..., None] * ab, axis=-1) - (ra + (rb - ra) * t)
        self._add((a + b) / 2, float(np.linalg.norm(ab)) / 2 + max(ra, rb) + .1, distance, k)


clay = Clay()
ball, limb = clay.ball, clay.limb
UP = np.array([0, 1, 0], np.float32)

# He faces the edge of the bench, turned a little towards the bridge. His right side is towards +X.
face = unit((.30, 0, .95))
side = unit((.95, 0, -.30))


def body(right, height, forward):
    """Trunk coordinates measured from the middle of the seat."""
    return np.array([.27, 0, -.13], np.float32) + side * right + UP * height + face * forward


# Pelvis, belly and barrel chest.
ball(body(0, .12, 0), (.215, .135, .18), .04, side)
ball(body(0, .25, .045), (.195, .17, .175), .06, side)
ball(body(0, .43, -.01), (.205, .165, .15), .06, side)
ball(body(0, .55, -.03), (.225, .085, .115), .05, side)
for s in (-1, 1):
    ball(body(s * .088, .475, .105), (.092, .062, .05), .03, side)
    ball(body(s * .12, .47, -.12), (.09, .12, .05), .04, side)
    ball(body(s * .07, .60, -.03), (.09, .055, .07), .04, side)
ball(body(0, .24, .222), (.014, .014, .02), .012, side, cut=True)
limb(body(0, .53, .115), body(0, .35, .175), .006, .012, .02)
# Folds where the belly rests on the thighs.
for s in (-1, 1):
    limb(body(s * .05, .15, .17), body(s * .19, .19, .06), .03, .02, .03)

# Right leg: knee up, foot flat on the bench.
hip = body(.13, .12, .03)
knee = np.array([.52, .40, .13], np.float32)
ankle = np.array([.505, .075, .13], np.float32)
limb(hip, knee, .108, .072, .04)
limb(knee, ankle, .066, .043, .03)
ball(knee + face * .018 + UP * .004, (.062, .06, .055), .025, side)
ball((knee * .62 + ankle * .38) - face * .035, (.058, .1, .058), .035, side)
toe = unit((.12, 0, 1))
ball(ankle + toe * .06 - UP * .035, (.048, .04, .105), .03, (1, 0, -.12))
ball(ankle - toe * .03 - UP * .035, (.042, .042, .045), .02)
for i in range(5):
    p = ankle + toe * (.158 - .009 * i) + np.array([(i - 1.6) * .024, -.05, 0], np.float32)
    ball(p, (.0155 - .0012 * i + (.004 if i == 0 else 0), .017, .027), .009)

# Left leg: lies on the bench, bent, with the foot over the edge.
hip2 = body(-.13, .11, .03)
knee2 = np.array([.165, .135, .235], np.float32)
ankle2 = np.array([.44, .055, .42], np.float32)
limb(hip2, knee2, .11, .078, .04)
limb(knee2, ankle2, .072, .043, .03)
ball(knee2 + np.array([-.012, .012, .02]), (.066, .062, .06), .03)
shin = unit(ankle2 - knee2)
ball(knee2 * .65 + ankle2 * .35 + np.array([.02, -.012, -.035]), (.1, .06, .062), .035, shin)
# The sole faces along the bench and the toes point up.
sole = unit((.72, .12, .68))
ball(ankle2 + sole * .045 + UP * .045, (.036, .095, .044), .03, sole)
ball(ankle2 + sole * .035 - UP * .035, (.042, .042, .042), .025, sole)
across = unit(np.cross(sole, UP))
for i in range(5):
    p = ankle2 + sole * (.04 - .004 * i) + UP * (.148 - .011 * i) + across * ((i - 1.7) * .023)
    ball(p, (.017, .026, .0145 + (.005 if i == 0 else 0)), .009, sole)

# The head is large and bent over the hand. Its axes point to his right, up and forward.
BIG = 1.17
look = unit((.42, -.24, .88))
ear = unit(np.cross(UP, look))
crown = unit(np.cross(look, ear))
skull = np.array([.325, .775, -.015], np.float32)


def head(right, height, forward):
    return skull + (ear * right + crown * height + look * forward) * BIG


# Right arm: elbow on the knee, hand at the chin.
shoulder = body(.225, .545, -.02)
elbow = knee + np.array([-.012, .075, -.01], np.float32)
chin = head(.05, -.165, .10)
ball(shoulder, (.088, .085, .083), .04)
limb(shoulder, elbow, .070, .052, .03)
ball(shoulder * .5 + elbow * .5 + face * .02, (.058, .07, .055), .03)
wrist = chin - np.array([-.035, .055, .0], np.float32)
limb(elbow, wrist, .054, .035, .025)
ball(elbow * .65 + wrist * .35, (.056, .07, .055), .03)
ball(wrist + np.array([-.008, .035, .012]), (.036, .042, .032), .02)
for i in range(4):
    a = wrist + np.array([-.014 + .004 * i, .062 - .017 * i, .035], np.float32)
    limb(a, a + np.array([-.05, .012 - .003 * i, .012]), .016, .0135, .008)
limb(wrist + np.array([.0, .05, .0]), wrist + np.array([-.03, .092, .012]), .0145, .012, .008)

# Left arm: straight, gripping the end of the bench.
shoulder2 = body(-.225, .545, -.03)
elbow2 = np.array([-.045, .30, -.165], np.float32)
wrist2 = np.array([-.045, .075, -.20], np.float32)
ball(shoulder2, (.09, .088, .085), .04)
limb(shoulder2, elbow2, .072, .052, .03)
ball(shoulder2 * .5 + elbow2 * .5 + face * .015, (.06, .075, .058), .03)
limb(elbow2, wrist2, .054, .036, .025)
ball(elbow2 * .7 + wrist2 * .3, (.056, .07, .056), .03)
ball(wrist2 + np.array([-.004, -.04, .0]), (.04, .034, .05), .02)
for i in range(4):
    a = wrist2 + np.array([-.018, -.052, -.036 + .024 * i], np.float32)
    limb(a, a + np.array([-.022, -.028, 0]), .018, .0165, .012)
    limb(a + np.array([-.022, -.028, 0]), a + np.array([-.012, -.062, 0]), .0165, .014, .012)
limb(wrist2 + np.array([.012, -.04, .03]), wrist2 + np.array([.035, -.058, .058]), .0145, .012, .008)

# Head and flat cap.
limb(body(0, .55, -.03), skull - crown * .06, .105, .095, .05)


def ball(c, r, *rest, **named):
    clay.ball(c, np.asarray(r) * BIG, *rest, **named)


def limb(a, b, ra, rb, k):
    clay.limb(a, b, ra * BIG, rb * BIG, k)


ball(skull, (.118, .135, .135), .03, ear, crown)
ball(head(0, -.07, .045), (.088, .075, .085), .03, ear, crown)
for s in (-1, 1):
    ball(head(s * .056, -.008, .1), (.036, .03, .028), .018, ear, crown)
    ball(head(s * .043, .03, .124), (.026, .0165, .015), .010, ear, crown, cut=True)
    ball(head(s * .043, .029, .112), (.017, .013, .013), .004, ear, crown)
    limb(head(s * .018, .052, .131), head(s * .072, .05, .108), .012, .009, .010)
    ball(head(s * .122, .0, -.012), (.017, .042, .028), .010, ear, crown)
    ball(head(s * .132, .002, -.004), (.009, .024, .014), .007, ear, crown, cut=True)
limb(head(0, .035, .13), head(0, -.012, .158), .013, .02, .012)
ball(head(0, -.017, .155), (.03, .021, .022), .012, ear, crown)
for s in (-1, 1):
    ball(head(s * .022, -.02, .146), (.014, .012, .014), .008, ear, crown)

# Beard and moustache in rows of locks.
rng = np.random.default_rng(1754)
ball(head(0, -.11, .065), (.092, .07, .066), .025, ear, crown)
for ring in range(6):
    count = 15 - ring
    for i in range(count):
        a = (i / (count - 1) - .5) * (2.9 - .22 * ring)
        r = 1 + rng.uniform(-.04, .05)
        p = head(np.sin(a) * (.118 - .008 * ring) * r, -.045 - .024 * ring + rng.uniform(-.006, .006),
                 .018 + np.cos(a) * (.128 - .005 * ring) * r)
        ball(p, (.0125, .025, .014), .004, ear + look * rng.uniform(-.4, .4), crown + ear * rng.uniform(-.5, .5))
for s in (-1, 1):
    for i in range(5):
        ball(head(s * (.011 + .015 * i), -.05 - .004 * i * i * .8, .148 - .006 * i), (.013, .011, .012), .007, ear, crown)
ball(head(0, -.071, .142), (.028, .006, .02), .006, ear, crown, cut=True)
ball(head(0, -.082, .134), (.027, .009, .014), .006, ear, crown)
# Hair below the cap.
for i in range(16):
    a = (i / 15 - .5) * 3.6 + np.pi
    for j in range(3):
        ball(head(np.sin(a) * .119, .035 - .03 * j, np.cos(a) * .13), (.016, .023, .016), .009, ear, crown)

ball(head(0, .082, -.012), (.138, .062, .152), .012, ear, crown + look * .12)
ball(head(0, .115, -.03), (.118, .05, .125), .03, ear, crown + look * .10)
limb(head(-.09, .06, .10), head(.09, .06, .10), .013, .013, .012)
ball(head(0, .056, .135), (.10, .011, .068), .010, ear, crown + look * .30)
ball(head(0, .165, -.03), (.013, .008, .013), .006, ear, crown)

field = clay.d
# Trousers end below the knee and the clay keeps thumb marks.
p = grid
marks = (np.sin(p[..., 0] * 71 + 3 * np.sin(p[..., 1] * 33)) * np.sin(p[..., 1] * 63 + 2 * np.sin(p[..., 2] * 41))
         * np.sin(p[..., 2] * 67 + 2 * np.sin(p[..., 0] * 29)))
field = field + marks * .0022 + np.sin(p[..., 0] * 190 + marks * 3) * np.sin(p[..., 1] * 170) * np.sin(p[..., 2] * 180) * .0008

verts, faces, _, _ = marching_cubes(field, 0, spacing=(STEP,) * 3)
verts += low
# Sit flat on the slats. Only the hand and the foot may hang over the edge.
seat = (verts[:, 0] > .005) & (verts[:, 2] < .425) & (verts[:, 2] > -.42)
verts[seat, 1] = np.maximum(verts[seat, 1], -.004)
print("sculpt", len(verts), "points, height", verts[:, 1].max())


def mesh(name, v, f):
    m = bpy.data.meshes.new(name)
    # Blender is right handed with Z up. Swapping Y and Z converts both ways.
    m.from_pydata(np.stack([v[:, 0], v[:, 2], v[:, 1]], 1).tolist(), [], f.tolist())
    m.validate()
    o = bpy.data.objects.new(name, m)
    bpy.context.scene.collection.objects.link(o)
    return o


def only(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[-1]


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
fine = mesh("fine", verts, faces)
only(fine)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.shade_smooth()
game = fine.copy()
game.data = fine.data.copy()
scene.collection.objects.link(game)
only(game)
shrink = game.modifiers.new("shrink", "DECIMATE")
shrink.ratio = TRIANGLES / len(game.data.polygons)
bpy.ops.object.modifier_apply(modifier="shrink")
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004)
bpy.ops.object.mode_set(mode="OBJECT")

# Brown bronze, rubbed lighter on the high spots, with green patina where rain settles.
bronze = bpy.data.materials.new("bronze")
bronze.use_nodes = True
nodes, links = bronze.node_tree.nodes, bronze.node_tree.links
nodes.clear()
emit, out = nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeOutputMaterial")
links.new(emit.outputs[0], out.inputs[0])


def math(op, a, b=None, c=None):
    n = nodes.new("ShaderNodeMath")
    n.operation = op
    n.use_clamp = op == "MULTIPLY_ADD"
    for i, x in enumerate((a, b, c)):
        if x is None:
            continue
        if isinstance(x, (int, float)):
            n.inputs[i].default_value = x
        else:
            links.new(x, n.inputs[i])
    return n.outputs[0]


def blend(amount, a, b):
    n = nodes.new("ShaderNodeMix")
    n.data_type = "RGBA"
    links.new(amount, n.inputs[0])
    for i, x in ((6, a), (7, b)):
        if isinstance(x, tuple):
            n.inputs[i].default_value = (*x, 1)
        else:
            links.new(x, n.inputs[i])
    return n.outputs[2]


place = nodes.new("ShaderNodeNewGeometry")
split = nodes.new("ShaderNodeSeparateXYZ")
links.new(place.outputs["Normal"], split.inputs[0])
cloud = nodes.new("ShaderNodeTexNoise")
links.new(place.outputs["Position"], cloud.inputs["Vector"])
cloud.inputs["Scale"].default_value = 11
cloud.inputs["Detail"].default_value = 7
hollow = nodes.new("ShaderNodeAmbientOcclusion")
hollow.inputs["Distance"].default_value = .07
hollow.samples = 12
sky = math("MULTIPLY_ADD", split.outputs[2], .30, .02)
green = math("MULTIPLY_ADD", math("ADD", cloud.outputs[0], sky), 3.6, -2.0)
worn = math("MULTIPLY_ADD", place.outputs["Pointiness"], 9.0, -4.6)
shade = math("MULTIPLY_ADD", hollow.outputs["AO"], 1.25, -.2)
colour = blend(green, (.062, .054, .041), (.135, .165, .118))
colour = blend(worn, colour, (.21, .19, .14))
colour = blend(shade, (.013, .011, .009), colour)
links.new(colour, emit.inputs[0])
fine.data.materials.append(bronze)

target = bpy.data.materials.new("target")
target.use_nodes = True
picture = target.node_tree.nodes.new("ShaderNodeTexImage")
target.node_tree.nodes.active = picture
game.data.materials.clear()
game.data.materials.append(target)
scene.render.engine = "CYCLES"
scene.cycles.samples = 6
scene.render.bake.use_selected_to_active = True
scene.render.bake.cage_extrusion = .012
scene.render.bake.margin = 6
only(fine, game)
os.makedirs(OUT, exist_ok=True)
for kind, name in (("EMIT", "dwarf_albedo"), ("NORMAL", "dwarf_normal")):
    image = bpy.data.images.new(name, SIZE, SIZE)
    if kind == "NORMAL":
        image.colorspace_settings.name = "Non-Color"
    picture.image = image
    bpy.ops.object.bake(type=kind)
    image.filepath_raw = os.path.join(OUT, name + ".jpg")
    image.file_format = "JPEG"
    image.save(quality=90)

# Unity winds clockwise, which the swap of Y and Z already gives for the reversed order.
data = game.data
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
            points.append((v.co.x, v.co.z, v.co.y, n.x, n.z, n.y, *uv[loop].uv))
        order.append(seen[key])
with open(os.path.join(OUT, "dwarf.bytes"), "wb") as f:
    f.write(struct.pack("<ii", len(points), len(order)))
    f.write(np.asarray(points, "<f4").tobytes())
    f.write(np.asarray(order, "<u2").tobytes())
assert len(points) < 65536
write_meta(OUT, GAME)
write_meta(os.path.join(OUT, "dwarf.bytes"), GAME)
write_meta(os.path.join(OUT, "dwarf_albedo.jpg"), GAME)
write_meta(os.path.join(OUT, "dwarf_normal.jpg"), GAME, linear=True)
print("mesh", len(points), "points", len(order) // 3, "triangles")
