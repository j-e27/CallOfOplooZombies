"""Builds the weapons: geometry from guns_a.py, guns_b.py, guns_c.py, guns_d.py, guns_e.py, guns_ray.py, guns_staff.py and machines.py, one baked texture set each.

    python tools/weapons/build_weapons.py [key ...]        needs: pip install bpy scipy pillow

Writes Game/Assets/Oploo/Resources/Arms/<key>.bytes, _albedo.jpg, _normal.jpg and _mask.png
(R metal, G occlusion, A smoothness). GunMesh.cs reads the .bytes file.
"""
import math
import os
import struct
import subprocess
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFont
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path[:0] = [HERE, os.path.join(ROOT, "tools/characters")]
from geometry import dilate, rasterise  # noqa: E402
from shapes import FINISH  # noqa: E402
from unity_meta import write_meta  # noqa: E402

OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Arms")
KEYS = ["op12", "spark", "cinder", "vespers", "eclipse", "k12", "wolf", "duin", "brak", "peel", "donder", "reiger", "msmc", "straal", "wiek",
        "vijf", "trom", "galm", "valk", "eik", "storm", "hamer", "kanon", "kort", "zwerm", "dubbel", "oud", "schar", "haan", "zaag", "sperwer",
        "haak", "zak", "pijp", "prik", "licht", "boer", "buis", "boog", "kit", "crate", "pack", "cola", "punch", "power", "frag"]
GUNS = 39            # the first keys are weapons that hands can hold
SIZE = 2048

# finish: albedo (sRGB 0-255), metal, smoothness, colour under the wear, how easily it wears, grain depth
LOOK = {
    "blued": ((50, 52, 58), .95, .60, (150, 148, 144), .9, .15),
    "parkerized": ((66, 67, 64), .85, .36, (140, 138, 133), .8, .8),
    "steel": ((158, 156, 150), 1., .62, (190, 188, 182), .5, .2),
    "polymer": ((31, 31, 33), .0, .40, (52, 52, 54), .55, .7),
    "stipple": ((29, 29, 31), .0, .33, (50, 50, 52), .5, 1.),
    "walnut": ((92, 54, 31), .0, .46, (140, 98, 62), .8, .5),
    "checkered": ((84, 48, 28), .0, .40, (134, 92, 58), .7, .4),
    "laminate": ((128, 66, 32), .0, .54, (168, 118, 74), .8, .4),
    "rubber": ((24, 24, 24), .0, .22, (40, 40, 40), .3, .8),
    "brass": ((190, 142, 72), 1., .62, (214, 176, 108), .4, .2),
    "white": ((214, 212, 198), .0, .35, (180, 178, 168), .2, .1),
    "red": ((150, 26, 20), .0, .42, (170, 60, 50), .3, .2),
    "anodised": ((43, 43, 46), .7, .42, (150, 150, 150), .75, .5),
    "tan": ((126, 106, 78), .0, .34, (92, 90, 86), .7, .6),
    "tanstipple": ((116, 97, 71), .0, .30, (150, 130, 100), .5, .9),
    "leather": ((78, 63, 50), .0, .31, (112, 92, 72), .55, .5),
    "cloth": ((58, 61, 50), .0, .14, (92, 94, 80), .5, .2),
    "strap": ((30, 30, 31), .0, .24, (58, 58, 58), .4, .4),
    "oldwood": ((112, 91, 68), .0, .24, (150, 134, 112), .75, .8),
    "enamel": ((30, 78, 60), .0, .66, (118, 112, 104), .75, .15),
    "copper": ((186, 104, 70), 1., .60, (222, 150, 112), .45, .2),
    "lacquer": ((226, 224, 218), .0, .72, (150, 140, 128), .7, .12),
    "syrup": ((216, 214, 206), .0, .88, (216, 214, 206), .0, .05),
    "hammer": ((92, 101, 98), .0, .50, (138, 132, 124), .85, .6),
    "crimson": ((122, 12, 14), .30, .70, (158, 152, 144), .85, .12),
    "olive": ((74, 80, 46), .0, .40, (112, 110, 104), .9, .9),
    "signal": ((214, 158, 28), .0, .42, (96, 96, 66), .8, .4),
    "glass": ((20, 30, 40), .0, .95, (20, 30, 40), 0, 0),
}


# ---- noise in space, so that it runs across texture seams ----
def lattice(cell, seed):
    h = (cell[..., 0] * 374761393 + cell[..., 1] * 668265263 + cell[..., 2] * 2147483647 + seed * 1274126177) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF).astype(np.float32) / 65535


def noise(p, size, seed=0):
    q = p / np.asarray(size, np.float32)
    cell = np.floor(q)
    f = (q - cell).astype(np.float32)
    f = f * f * (3 - 2 * f)
    cell = cell.astype(np.int64)
    out = 0
    for k in range(8):
        o = np.array([k & 1, k >> 1 & 1, k >> 2])
        w = np.prod(np.where(o, f, 1 - f), axis=-1)
        out = out + w * lattice(cell + o, seed)
    return out


def fbm(p, size, seed=0, octaves=4):
    total, amount = 0, 0
    for k in range(octaves):
        a = .5 ** k
        total = total + a * noise(p, np.asarray(size, float) / 2 ** k, seed + k)
        amount += a
    return total / amount


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---- geometry ----
def soften(ob):
    """Sharp corners stay, everything else shades smooth, large faces stay flat."""
    mesh = ob.data
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(38))
    mod = ob.modifiers.new("n", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 80
    tri = ob.modifiers.new("t", "TRIANGULATE")
    tri.keep_custom_normals = True
    ob.data = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ob.modifiers.clear()


def join(solids, name):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in solids:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = solids[0]
    if len(solids) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    return ob


def rays(count, seed=3):
    d = np.random.default_rng(seed).normal(size=(count, 3))
    return d / np.linalg.norm(d, axis=1, keepdims=True)


def strip_hidden(ob):
    """Remove triangles that no straight line from outside can reach."""
    mesh = ob.data
    tree = BVHTree.FromPolygons([v.co[:] for v in mesh.vertices], [p.vertices[:] for p in mesh.polygons])
    ways = [Vector(d) for d in rays(48)]
    gone = []
    for p in mesh.polygons:
        n = p.normal
        corners = [mesh.vertices[i].co for i in p.vertices]
        middle = p.center
        seen = False
        for at in (middle, *(c * .85 + middle * .15 for c in corners), *((corners[i] + corners[i - 1]) * .5 * .9 + middle * .1 for i in range(3))):
            start = at + n * .05
            for w in ways:
                way = w if w.dot(n) > 0 else -w
                if tree.ray_cast(start, way, 3000)[0] is None:
                    seen = True
                    break
            if seen:
                break
        if not seen and p.area > 40:
            # Of a large face only a strip may show, away from its middle and its corners.
            a, b, c = corners
            grid = [(i / 12, j / 12) for i in range(1, 12) for j in range(1, 12 - i)]
            seen = any(tree.ray_cast(a + (b - a) * i + (c - a) * j + n * .05, w if w.dot(n) > 0 else -w, 3000)[0] is None for i, j in grid for w in ways)
        if not seen:
            gone.append(p.index)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context="FACES")
    # Custom normals survive in the corner attribute, faces keep theirs.
    bm.to_mesh(mesh)
    bm.free()
    return len(gone)


def occlusion_map(ob, size=1024):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.world = scene.world or bpy.data.worlds.new("w")
    scene.world.light_settings.distance = 45
    image = bpy.data.images.new("ao", size, size, float_buffer=True)
    mat = bpy.data.materials.new("ao")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = image
    mat.node_tree.nodes.active = node
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.bake(type="AO", margin=6)
    px = np.empty(size * size * 4, np.float32)
    image.pixels.foreach_get(px)
    return px.reshape(size, size, 4)[..., 0]


def sharp_points(v, tris, step=.8):
    """Points along convex edges, where finish rubs off first."""
    keys = np.round(v * 200).astype(np.int64)
    _, first, inv = np.unique(keys, axis=0, return_index=True, return_inverse=True)
    q, t = v[first], inv.reshape(-1)[tris]
    n = np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]])
    area = np.linalg.norm(n, axis=1)
    n /= np.maximum(area, 1e-9)[:, None]
    owner = {}
    out = []
    for f, tri in enumerate(t):
        if area[f] < 1e-6:
            continue
        for k in range(3):
            a, b, c = tri[k], tri[(k + 1) % 3], tri[(k + 2) % 3]
            other = owner.pop((b, a), None)
            if other is None:
                owner[(a, b)] = (f, c)
                continue
            g, d = other
            if n[f] @ n[g] > .93 or (q[d] - q[a]) @ n[f] > -1e-3:
                continue
            length = np.linalg.norm(q[b] - q[a])
            s = np.linspace(0, 1, max(2, int(length / step)))[:, None]
            out.append(q[a] * (1 - s) + q[b] * s)
    return np.concatenate(out)


def lettering(gun, part_index, parts, pos, nor, shape):
    """Coverage of the stamped and painted lettering, and the paint colour."""
    font_path = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
    cut, paint, colour = np.zeros(shape, np.float32), np.zeros(shape, np.float32), np.zeros(3)
    for text, side, z, y, size, part, tint in gun.marks:
        scale = 14
        font = ImageFont.truetype(font_path if os.path.exists(font_path) else "DejaVuSans-Bold.ttf", int(size * scale * 1.35))
        box = font.getbbox(text)
        w, h = box[2] - box[0] + 8, box[3] - box[1] + 8
        image = Image.new("L", (w, h))
        ImageDraw.Draw(image).text((4 - box[0], 4 - box[1]), text, 255, font)
        mask = np.asarray(image, np.float32) / 255
        u = ((pos[..., 2] - z) * side * scale + w / 2).round().astype(int)
        r = (h / 2 - (pos[..., 1] - y) * scale).round().astype(int)
        ok = (u >= 0) & (u < w) & (r >= 0) & (r < h) & (nor[..., 0] * side > .75) & (part_index == parts.index(part))
        value = np.zeros(shape, np.float32)
        value[ok] = mask[r[ok], u[ok]]
        if tint:
            paint = np.maximum(paint, value)
            colour = np.array(tint)
        else:
            cut = np.maximum(cut, value)
    return cut, paint, colour


def build(key):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import guns_a
    import guns_b
    import guns_c
    import guns_d
    import guns_e
    import guns_ray
    import guns_staff
    import kit
    import machines
    import props
    gun = next(getattr(m, key) for m in (guns_a, guns_b, guns_c, guns_d, guns_e, guns_ray, guns_staff, kit, props, machines) if hasattr(m, key))()
    for ob in gun.solids:
        soften(ob)
        ob.data.materials.clear()
        layer = ob.data.attributes.new("finish", "INT", "FACE")
        layer.data.foreach_set("value", [FINISH.index(ob["finish"])] * len(ob.data.polygons))
    names = sorted({ob["part"] for ob in gun.solids}, key=lambda n: (n != "body", n))
    parts = []
    groups = {name: [ob for ob in gun.solids if ob["part"] == name] for name in names}
    for name in names:
        ob = join(groups[name], name)
        strip_hidden(ob)
        layer = ob.data.attributes.new("piece", "INT", "FACE")
        layer.data.foreach_set("value", [names.index(name)] * len(ob.data.polygons))
        parts.append(ob)
    whole = join(parts, key)
    mesh = whole.data
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(56), island_margin=.0016, area_weight=.2, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin=.0016, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")

    count = len(mesh.loops)
    index = np.empty(count, int)
    mesh.loops.foreach_get("vertex_index", index)
    co = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", co)
    pos = co.reshape(-1, 3)[index]
    nor = np.empty(count * 3)
    mesh.corner_normals.foreach_get("vector", nor)
    nor = nor.reshape(-1, 3)
    uv = np.empty(count * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    tris = np.arange(count).reshape(-1, 3)
    finish = np.empty(len(tris), int)
    mesh.attributes["finish"].data.foreach_get("value", finish)
    piece = np.empty(len(tris), int)
    mesh.attributes["piece"].data.foreach_get("value", piece)

    ao = occlusion_map(whole)
    textures(key, gun, names, pos, nor, uv, tris, finish, piece, ao)
    write(key, gun, names, pos, nor, uv, tris, finish, piece)
    a, b, c = (uv[tris[:, k]] for k in range(3))
    use = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]).sum() / 2
    print(key, len(tris), "triangles, parts", names, f"texture used {use:.0%}", flush=True)


def textures(key, gun, names, pos, nor, uv, tris, finish, piece, ao):
    attributes = np.c_[pos, nor, np.repeat(finish, 3), np.repeat(piece, 3)]
    cover, image = rasterise(SIZE, uv, tris, attributes)
    at = np.nonzero(cover)
    p, n = image[at][:, :3], image[at][:, 3:6]
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    kind = np.round(image[at][:, 6]).astype(int)
    owner = np.round(image[at][:, 7]).astype(int)
    shade = ao[(at[0] * ao.shape[0]) // SIZE, (at[1] * ao.shape[1]) // SIZE]

    table = np.array([LOOK[f][0] for f in FINISH], np.float32)
    under = np.array([LOOK[f][3] for f in FINISH], np.float32)
    metal, gloss, wears, grain = (np.array([LOOK[f][k] for f in FINISH], np.float32)[kind] for k in (1, 2, 4, 5))
    colour = table[kind]
    height = np.zeros(len(p), np.float32)
    named = {f: kind == i for i, f in enumerate(FINISH)}
    seed = (KEYS[:13] + ["glove", "kit", "crate", "pack"] + KEYS[13:23] + ["cola", "punch", "power"] + KEYS[23:37] + ["frag"] + KEYS[37:GUNS]).index(key) * 17

    fine, mid, broad = noise(p, .55, seed), fbm(p, 4, seed + 5), fbm(p, 38, seed + 9)
    height += (fine - .5) * grain * .035
    colour *= (1 + (broad - .5) * .30 + (mid - .5) * .12)[:, None]
    gloss = gloss + (mid - .5) * .16 + (broad - .5) * .10

    wood = named["walnut"] | named["checkered"] | named["laminate"] | named["oldwood"]
    if wood.any():
        q = p[wood]
        bend = q + np.c_[np.zeros(len(q)), (fbm(q, (30, 30, 130), seed + 21) - .5) * 26, np.zeros(len(q))]
        ring = np.sin((bend[:, 1] * .9 + bend[:, 0] * .5 + fbm(q, (9, 9, 90), seed + 23) * 11) * 1.15) * .5 + .5
        pore = smooth(.62, .82, noise(q, (.45, .45, 9), seed + 25))
        streak = fbm(q, (2.2, 2.2, 60), seed + 27)
        lam = named["laminate"][wood]
        ply = (np.floor(q[:, 0] / 1.5 + 40) % 2) * lam
        tone = 1 + (ring - .5) * np.where(lam, .22, .42) + (streak - .5) * .55 - pore * .22 + ply * .10
        colour[wood] *= tone[:, None]
        colour[wood] *= np.array([1, .97, .92]) ** ((ring - .5)[:, None] * 2)
        height[wood] -= pore * .035
    aged = named["oldwood"]
    if aged.any():
        # Grey where rain got at it, with long checks opened along the grain.
        q = p[aged]
        grey = smooth(.42, .68, fbm(q, (50, 26, 90), seed + 43))[:, None]
        colour[aged] = colour[aged] * (1 - .55 * grey) + colour[aged].mean(1, keepdims=True) * np.array([1.02, 1, .95]) * .55 * grey
        check = smooth(.80, .90, noise(q, (2.4, 2.4, 60), seed + 45)) * smooth(.45, .6, fbm(q, (30, 30, 60), seed + 46))
        height[aged] -= check * .6
        colour[aged] *= (1 - .6 * check)[:, None]
    check = named["checkered"]
    if check.any():
        q = p[check]
        a, b = (q[:, 1] * .5 + q[:, 2]) / 1.5, (q[:, 1] * .5 - q[:, 2]) / 1.5
        groove = np.minimum(np.abs(a - np.round(a)), np.abs(b - np.round(b))) * 2
        # A plain border round the panel comes for free from the bevelled edge.
        flat = smooth(.9, .97, np.abs(n[check][:, 0]))
        height[check] += (np.clip(groove * 1.6, 0, 1) - 1) * .22 * flat
        colour[check] *= (1 - .45 * (1 - np.clip(groove * 2.2, 0, 1)) * flat)[:, None]
    dots = named["stipple"] | named["tanstipple"]
    if dots.any():
        q = p[dots]
        bump = smooth(.35, .7, noise(q, 1.15, seed + 31))
        height[dots] += bump * .16
        colour[dots] *= (.86 + .2 * bump)[:, None]
    hide = named["leather"]
    if hide.any():
        q = p[hide]
        # Creases between the pores, and the fold lines at the knuckles.
        cell = np.minimum(np.abs(noise(q, 1.7, seed + 33) - .5), np.abs(noise(q, 1.3, seed + 34) - .5))
        crease = 1 - smooth(0, .09, cell)
        height[hide] -= crease * .10
        colour[hide] *= (1 - .16 * crease)[:, None]
        polish = smooth(.45, .7, fbm(q, 9, seed + 35))
        colour[hide] *= (.86 + .28 * polish)[:, None]
        gloss[hide] += polish * .10
    for name, pitch, deep in (("cloth", .9, .16), ("strap", 1.4, .22)):
        weave = named[name]
        if weave.any():
            q = p[weave]
            angle = np.arctan2(q[:, 1], q[:, 0]) * 34
            a, b = angle / pitch, q[:, 2] / pitch
            thread = np.abs(np.sin(math.pi * (a + b))) if name == "cloth" else np.maximum(np.abs(np.sin(math.pi * a)), np.abs(np.sin(math.pi * b)))
            height[weave] += thread * deep
            colour[weave] *= (.80 + .28 * thread)[:, None]
            if name == "cloth":
                stain = smooth(.5, .72, fbm(q, 45, seed + 37))
                colour[weave] *= (1 - .35 * stain)[:, None]
    brushed = named["steel"] | named["blued"]
    height[brushed] += (noise(p[brushed], (.4, .4, 14), seed + 41) - .5) * .02

    # Finish rubs off along edges, more on some stretches than others.
    points = sharp_points(pos, tris)
    far = cKDTree(points).query(p, distance_upper_bound=4)[0]
    far = np.where(np.isfinite(far), far, 4)
    rub = fbm(p, 17, seed + 51) * .8 + mid * .35
    edge = 1 - smooth(.05, .30 + 2.2 * smooth(.56, .85, rub), far + (fine - .5) * .6)
    worn = edge * (.12 + .88 * smooth(.50, .70, rub)) * wears
    # Long thin scratches from years of use.
    for k, way in enumerate(((.3, 1), (1, .35), (-.5, 1), (1, -.8))):
        t = np.array(way) / np.hypot(*way)
        along, across = p[:, 2] * t[0] + p[:, 1] * t[1], p[:, 1] * t[0] - p[:, 2] * t[1]
        line = noise(np.stack([along / 26, across / .28, p[:, 0] / 30], 1), 1, seed + 61 + k)
        gate = noise(np.stack([along / 34, across / 9, p[:, 0] / 30], 1), 1, seed + 71 + k)
        worn = np.maximum(worn, smooth(.93, .985, line) * smooth(.66, .82, gate) * .55 * wears)
    colour = colour * (1 - worn[:, None]) + under[kind] * worn[:, None]
    gloss = gloss + worn * np.where(metal > .5, .12, -.05)
    metal = np.where(metal > .5, metal + (1 - metal) * worn, metal)
    height -= worn * .03

    # Oil and dust gather where nothing rubs.
    dirt = smooth(.45, .95, (1 - shade) * 1.25 + (mid - .5) * .5) * (1 - worn) * (kind != FINISH.index("glass"))
    colour = colour * (1 - .55 * dirt[:, None]) + np.array([38, 33, 27]) * .35 * dirt[:, None]
    gloss = gloss - dirt * .18
    metal = metal * (1 - .45 * dirt)

    cut, paint, tint = lettering(gun, owner, names, p, n, (len(p),))
    height -= cut * .16
    colour *= (1 - .55 * cut)[:, None]
    paint = paint * (1 - .8 * worn) * (.65 + .35 * smooth(.3, .6, mid))
    colour = colour * (1 - paint[:, None]) + tint * paint[:, None]

    def picture(values, steps=12):
        out = np.zeros((SIZE, SIZE, values.shape[1]), np.float32)
        out[at] = values
        return dilate(cover, out, steps)[1]
    os.makedirs(OUT, exist_ok=True)
    base = os.path.join(OUT, key)
    albedo = np.clip(picture(colour), 0, 255)
    Image.fromarray(albedo[::-1].astype(np.uint8)).save(base + "_albedo.jpg", quality=91, subsampling=0)
    # Texels per millimetre follow from the layout.
    a, b, c = (pos[tris[:, k]] for k in range(3))
    real = np.linalg.norm(np.cross(b - a, c - a), axis=1).sum()
    a, b, c = (uv[tris[:, k]] for k in range(3))
    flat = np.abs((b - a)[:, 0] * (c - a)[:, 1] - (b - a)[:, 1] * (c - a)[:, 0]).sum()
    density = math.sqrt(flat / real) * SIZE
    h = picture(height[:, None])[..., 0] * density
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5
    bump = np.stack([-dx, -dy, np.ones_like(h)], 2)
    bump /= np.linalg.norm(bump, axis=2, keepdims=True)
    Image.fromarray(((bump[::-1] * .5 + .5) * 255).round().astype(np.uint8)).save(base + "_normal.jpg", quality=92, subsampling=0)
    mask = picture(np.stack([metal, .25 + .75 * shade, np.zeros_like(shade), gloss], 1))
    half = mask.reshape(SIZE // 2, 2, SIZE // 2, 2, 4).mean((1, 3))
    Image.fromarray((np.clip(half[::-1], 0, 1) * 255).round().astype(np.uint8), "RGBA").save(base + "_mask.png")
    write_meta(base + "_albedo.jpg", ROOT)
    write_meta(base + "_normal.jpg", ROOT, linear=True)
    write_meta(base + "_mask.png", ROOT, linear=True)


def write(key, gun, names, pos, nor, uv, tris, finish, piece):
    def text(s):
        return struct.pack("B", len(s)) + s.encode()
    out = [b"OPW1", struct.pack("<i", len(names))]
    for i, name in enumerate(names):
        corners = tris[piece == i].reshape(-1)
        shift = getattr(gun, "offset", {}).get(name, (0, 0, 0))
        rows = np.c_[(pos[corners] - shift) / 1000, nor[corners], uv[corners]].astype("<f4")
        _, first, inverse = np.unique(np.round(np.c_[rows[:, :3] * 1e5, rows[:, 3:6] * 500, rows[:, 6:] * 16384]).astype(np.int64),
                                      axis=0, return_index=True, return_inverse=True)
        # Unity's front faces run clockwise in its left handed space.
        t = inverse.reshape(-1, 3)
        q = rows[first]
        face = np.cross(q[t[:, 1], :3] - q[t[:, 0], :3], q[t[:, 2], :3] - q[t[:, 0], :3])
        wrong = (face * q[t, 3:6].sum(1)).sum(1) < 0
        t[wrong] = t[wrong][:, ::-1]
        assert len(first) < 65536
        out += [text(name), struct.pack("<ii", len(first), t.size), q.tobytes(), t.astype("<u2").tobytes()]
    anchors = {k: ((0, v, 0) if isinstance(v, (int, float)) else (v if len(v) == 3 else (*v, 0))) for k, v in gun.anchor.items() if not isinstance(v, str)}
    out.append(struct.pack("<i", len(anchors)))
    for k, v in anchors.items():
        out += [text(k), struct.pack("<3f", *(c / 1000 for c in v))]
    path = os.path.join(OUT, key + ".bytes")
    open(path, "wb").write(b"".join(out))
    write_meta(path, ROOT)


if __name__ == "__main__":
    keys = sys.argv[1:] or KEYS
    if len(keys) == 1:
        build(keys[0])
    else:
        waiting = list(keys)
        running = []
        failed = []
        while waiting or running:
            while waiting and len(running) < max(1, (os.cpu_count() or 2) - 1):
                k = waiting.pop(0)
                running.append((k, subprocess.Popen([sys.executable, os.path.abspath(__file__), k])))
            k, job = running.pop(0)
            if job.wait():
                failed.append(k)
        write_meta(OUT, ROOT)
        sys.exit("failed: " + ", ".join(failed) if failed else 0)
