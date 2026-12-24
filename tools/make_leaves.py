"""Renders the foliage of the village from modelled leaves.

    python tools/make_leaves.py        (needs the bpy module, or blender --background --python)

FoliageCards.png   2048 px cutout atlas, 2 x 2 tiles, Unity UV origin bottom-left:
    bottom-left   a spray of a broadleaf tree      bottom-right  a spray of hedge
    top-left      a tuft of long grass             top-right     pale blossom, tinted by the material
Foliage.png        1024 px seamless wall of leaves, neutral grey, tinted by the material
Foliage_nor.png    its normal map

Every leaf is a curved mesh under a soft sky, so a card already holds the shade between its leaves.
"""
import math
import os
import random
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image
from scipy.ndimage import gaussian_filter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "characters"))
from unity_meta import write_meta  # noqa: E402
OUT = os.path.join(HERE, "..", "Game", "Assets", "Oploo")
TEMP = os.environ.get("LEAVES_TEMP", "/tmp/leaves")
os.makedirs(TEMP, exist_ok=True)
rng = random.Random(20261217)
U = rng.uniform


def leaf_mesh(name, width, fold, curl, serrate=0, steps=9):
    """A unit-long leaf along +Y from the stalk at the origin, facing +Z."""
    verts, faces, uv = [], [], []
    for i in range(steps + 1):
        t = i / steps
        half = width * .5 * math.sin(math.pi * t ** .82) ** .8 if 0 < t < 1 else .004
        half *= 1 + serrate * (1 if i % 2 else -1)
        bend = -curl * t * t
        for side in (-1, -.5, 0, .5, 1):
            verts.append((side * half, t, bend + abs(side) * half * fold))
            uv.append((side * .5 + .5, t))
    for i in range(steps):
        for j in range(4):
            a = i * 5 + j
            faces.append((a, a + 1, a + 6, a + 5))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="uv")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uv[loop.vertex_index]
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    return mesh


def leaf_material(name, ramp, veins=1.0, back=.35, rough=.5):
    """Colour varies per leaf, along veins and towards the edge."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    n.clear()
    info = n.new("ShaderNodeObjectInfo")
    cr = n.new("ShaderNodeValToRGB")
    while len(cr.color_ramp.elements) < len(ramp):
        cr.color_ramp.elements.new(.5)
    for e, (p, c) in zip(cr.color_ramp.elements, ramp):
        e.position, e.color = p, (*c, 1)
    l.new(info.outputs["Random"], cr.inputs[0])
    uv = n.new("ShaderNodeTexCoord")
    sep = n.new("ShaderNodeSeparateXYZ")
    l.new(uv.outputs["UV"], sep.inputs[0])

    def math_(op, a, b=0.0):
        q = n.new("ShaderNodeMath")
        q.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                q.inputs[i].default_value = v
            else:
                l.new(v, q.inputs[i])
        return q.outputs[0]
    off = math_("ABSOLUTE", math_("SUBTRACT", sep.outputs[0], .5))
    mid = math_("LESS_THAN", off, .022)
    side = math_("SINE", math_("MULTIPLY", math_("SUBTRACT", sep.outputs[1], math_("MULTIPLY", off, .55)), 58))
    ribs = math_("MULTIPLY", math_("GREATER_THAN", side, .93), .45)
    vein = math_("MULTIPLY", math_("MAXIMUM", mid, ribs), .30 * veins)
    mix = n.new("ShaderNodeMixRGB")
    l.new(vein, mix.inputs[0])
    l.new(cr.outputs[0], mix.inputs[1])
    mix.inputs[2].default_value = (*[min(1, c * 1.7 + .05) for c in ramp[-1][1]], 1)
    noise = n.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 3.2
    dirt = n.new("ShaderNodeMixRGB")
    dirt.blend_type = "MULTIPLY"
    dirt.inputs[0].default_value = .55
    l.new(mix.outputs[0], dirt.inputs[1])
    l.new(noise.outputs[0], dirt.inputs[2])
    gain = n.new("ShaderNodeMixRGB")
    gain.blend_type = "MULTIPLY"
    gain.inputs[0].default_value = 1
    gain.inputs[2].default_value = (1.35, 1.35, 1.35, 1)
    l.new(dirt.outputs[0], gain.inputs[1])
    b = n.new("ShaderNodeBsdfPrincipled")
    b.inputs["Roughness"].default_value = rough
    b.inputs["Specular IOR Level"].default_value = .3
    l.new(gain.outputs[0], b.inputs["Base Color"])
    tr = n.new("ShaderNodeBsdfTranslucent")
    l.new(gain.outputs[0], tr.inputs[0])
    s = n.new("ShaderNodeMixShader")
    s.inputs[0].default_value = back
    l.new(b.outputs[0], s.inputs[1])
    l.new(tr.outputs[0], s.inputs[2])
    out = n.new("ShaderNodeOutputMaterial")
    l.new(s.outputs[0], out.inputs[0])
    return m


def scene(samples=48):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.cycles.max_bounces = 5
    s.render.film_transparent = True
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    w = s.world = bpy.data.worlds.new("sky")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.93, .97, 1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = .95
    sun = bpy.data.lights.new("sun", "SUN")
    sun.energy, sun.angle = 1.5, .6
    o = bpy.data.objects.new("sun", sun)
    # Mostly from the front with a little from above: the card is lit again in the game.
    o.rotation_euler = (math.radians(-28), math.radians(10), 0)
    s.collection.objects.link(o)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.location = (0, 0, 6)
    s.collection.objects.link(cam)
    s.camera = cam
    return s, cam


def put(mesh, mat, matrix):
    o = bpy.data.objects.new("leaf", mesh)
    if not mesh.materials:
        mesh.materials.append(mat)
    o.matrix_world = matrix
    bpy.context.scene.collection.objects.link(o)


def aim(direction, face, roll=0.0):
    """Rotation that sends +Y to direction and +Z as near as possible to face."""
    y = direction.normalized()
    z = (face - y * face.dot(y)).normalized()
    return Matrix((y.cross(z), y, z)).transposed().to_4x4() @ Matrix.Rotation(roll, 4, "Y")


def twig(points, radius, mat):
    c = bpy.data.curves.new("twig", "CURVE")
    c.dimensions = "3D"
    c.bevel_depth, c.bevel_resolution = radius, 2
    p = c.splines.new("POLY")
    p.points.add(len(points) - 1)
    for i, q in enumerate(points):
        p.points[i].co = (*q, 1)
        p.points[i].radius = 1 - .7 * i / len(points)
    c.materials.append(mat)
    o = bpy.data.objects.new("twig", c)
    bpy.context.scene.collection.objects.link(o)


def render(name, size, scale=1.0):
    s = bpy.context.scene
    s.render.resolution_x = s.render.resolution_y = size
    s.camera.data.ortho_scale = scale
    s.render.filepath = path = os.path.join(TEMP, name + ".png")
    bpy.ops.render.render(write_still=True)
    return path


def bark_material():
    m = bpy.data.materials.new("bark")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.07, .05, .035, 1)
    return m


def spray(name, leaf, length, mat, stems, every, reach):
    """Twigs that fan out from the middle of the card, with leaves alternating along each."""
    s, _ = scene()
    leaves = [leaf_mesh("leaf%d" % i, *a) for i, a in enumerate(leaf)]
    green, bark = leaf_material("leaf", *mat), bark_material()
    for k in range(stems):
        a = k * 2.39996 + U(-.3, .3)
        span = reach * (U(.72, 1.0) if k < stems * .62 else U(.3, .62))
        p = Vector((U(-.04, .04), U(-.04, .04), U(-.10, .12)))
        d = Vector((math.cos(a), math.sin(a), U(-.25, .45))).normalized()
        path, walked = [p.copy()], 0
        while walked < span:
            step = every
            d = (d + Vector((U(-.13, .13), U(-.13, .13) - .02, U(-.12, .10)))).normalized()
            p = p + d * step
            walked += step
            path.append(p.copy())
            across = d.cross(Vector((0, 0, 1))).normalized()
            for side in ((-1, 1) if walked < span else (0,)):
                out = (d * U(.35, .9) + across * side * U(.6, 1.1) + Vector((0, 0, U(-.3, .35)))).normalized()
                size = length * U(.62, 1.12) * (1 - .3 * walked / span)
                tip = p + out * size
                if max(abs(tip.x), abs(tip.y)) > .487:
                    continue
                face = Vector((U(-.6, .6), U(-.4, .7), 1))
                put(rng.choice(leaves), green, Matrix.Translation(p) @ aim(out, face, U(-.3, .3)) @ Matrix.Scale(size, 4))
        twig(path, .0032, bark)
    return render(name, 1024)


def grass():
    scene()
    green = leaf_material("blade", [(0, (.055, .095, .018)), (.55, (.13, .19, .04)), (.85, (.24, .25, .08)), (1, (.36, .29, .13))], .4, .3, .6)
    blades = [leaf_mesh("b%d" % i, w, .5, c, 0, 12) for i, (w, c) in enumerate(((.020, .1), (.026, .35), (.016, .6), (.022, .9)))]
    for i in range(230):
        x = rng.gauss(0, .085)
        lean = x * 2.2 + rng.gauss(0, .24)
        size = U(.36, .97) * (1 - .35 * abs(lean))
        d = Vector((lean, 1, U(-.3, .3))).normalized()
        q = Vector((x, -.49, U(-.12, .12)))
        if abs(q.x + d.x * size) > .48 or q.y + d.y * size > .485:
            continue
        put(rng.choice(blades), green, Matrix.Translation(q) @ aim(d, Vector((U(-1, 1), 0, 1)), 0) @ Matrix.Diagonal((size, size, size * .5, 1)))
    # A few seed heads.
    for i in range(9):
        x = rng.gauss(0, .08)
        d = Vector((x * 2 + rng.gauss(0, .12), 1, 0)).normalized()
        foot = Vector((x, -.49, U(0, .1)))
        top = U(.7, .93)
        twig([foot, foot + d * top * .5, foot + d * top], .0016, green)
        for j in range(16):
            at = foot + d * (top * (.80 + .012 * j))
            if at.y > .46:
                break
            out = (d + Vector((U(-.5, .5), 0, U(-.3, .5)))).normalized()
            put(blades[0], green, Matrix.Translation(at) @ aim(out, Vector((0, 0, 1))) @ Matrix.Diagonal((1.0, .03, .3, 1)))
    return render("grass", 1024)


def blossom():
    scene()
    pale = leaf_material("petal", [(0, (.62, .60, .55)), (1, (.86, .85, .80))], .25, .3, .7)
    green = leaf_material("leaf", [(0, (.20, .27, .14)), (1, (.36, .42, .25))], 1, .3, .6)
    gold = leaf_material("heart", [(0, (.55, .36, .06)), (1, (.72, .5, .12))], 0, 0, .8)
    bark = green
    petal = leaf_mesh("petal", .82, .35, -.22)
    leaf = leaf_mesh("green", .42, .3, .25)
    seed = leaf_mesh("seed", .5, 0, .2)
    heads = [Vector((U(-.36, .36), U(-.32, .39), U(0, .16))) for _ in range(60)]
    kept = []
    for h in heads:
        if all((h - k).xy.length > .135 for k in kept):
            kept.append(h)
    for h in kept:
        size = U(.052, .078)
        tilt = Matrix.Rotation(U(-.6, .6), 4, "X") @ Matrix.Rotation(U(-.6, .6), 4, "Y")
        for ring, count in ((1, 7), (.68, 6)):
            for j in range(count):
                a = j * math.tau / count + ring * 2 + U(-.1, .1)
                m = Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(.25 + (1 - ring) * 1.4, 4, "X")
                put(petal, pale, Matrix.Translation(h) @ tilt @ m @ Matrix.Scale(size * ring, 4))
        for j in range(14):
            m = Matrix.Rotation(j * 2.4, 4, "Z") @ Matrix.Rotation(.9, 4, "X")
            put(seed, gold, Matrix.Translation(h + Vector((0, 0, .006))) @ tilt @ m @ Matrix.Scale(size * .3, 4))
        foot = Vector((h.x * .35, -.47, -.05))
        twig([h, (h + foot) * .5 + Vector((U(-.03, .03), 0, -.03)), foot], .0028, bark)
        for j in range(7):
            at = h.lerp(foot, U(.12, .9)) + Vector((0, 0, -.03))
            d = Vector((U(-1, 1), U(-.2, .8), U(-.2, .4))).normalized()
            size2 = U(.05, .10)
            if max(abs((at + d * size2).x), abs((at + d * size2).y)) < .485:
                put(leaf, green, Matrix.Translation(at) @ aim(d, Vector((0, .2, 1))) @ Matrix.Scale(size2, 4))
    return render("blossom", 1024)


def wall():
    """One period of an endless wall of leaves, and its normals."""
    s, cam = scene(40)
    grey = leaf_material("leaf", [(0, (.33, .33, .33)), (.6, (.52, .52, .52)), (1, (.70, .70, .70))], .8, .2, .6)
    leaves = [leaf_mesh("l%d" % i, w, .3, c) for i, (w, c) in enumerate(((.52, .25), (.46, .1), (.58, .4)))]
    for i in range(2100):
        x, y, z = U(-.5, .5), U(-.5, .5), U(-.12, .06)
        a = rng.gauss(-math.pi / 2, 1.3)
        d = Vector((math.cos(a), math.sin(a), U(-.5, .5))).normalized()
        size = U(.040, .066)
        turn = aim(d, Vector((U(-.7, .7), U(-.2, .9), 1)), U(-.3, .3)) @ Matrix.Scale(size, 4)
        mesh = rng.choice(leaves)
        tone = rng.random()
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                if abs(x + dx) < .62 and abs(y + dy) < .62:
                    put(mesh, grey, Matrix.Translation((x + dx, y + dy, z)) @ turn)
    # The copies in neighbouring periods need the same shade: drive it by the wrapped position.
    n, l = grey.node_tree.nodes, grey.node_tree.links
    info = next(q for q in n if q.type == "OBJECT_INFO")
    ramp = next(q for q in n if q.type == "VALTORGB")
    wrap = n.new("ShaderNodeVectorMath")
    wrap.operation = "WRAP"
    wrap.inputs[1].default_value, wrap.inputs[2].default_value = (.5, .5, 5), (-.5, -.5, -5)
    white = n.new("ShaderNodeTexWhiteNoise")
    snap = n.new("ShaderNodeVectorMath")
    snap.operation = "SNAP"
    snap.inputs[1].default_value = (.001, .001, .001)
    l.new(info.outputs["Location"], wrap.inputs[0])
    l.new(wrap.outputs[0], snap.inputs[0])
    l.new(snap.outputs[0], white.inputs[0])
    l.new(white.outputs[0], ramp.inputs[0])
    dark = bpy.data.materials.new("depth")
    dark.use_nodes = True
    dark.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.03, .03, .03, 1)
    bpy.ops.mesh.primitive_plane_add(size=3, location=(0, 0, -.14))
    bpy.context.object.data.materials.append(dark)
    colour = render("wall", 1024)
    normal = bpy.data.materials.new("normal")
    normal.use_nodes = True
    n, l = normal.node_tree.nodes, normal.node_tree.links
    n.clear()
    geo, half, emit, out = (n.new(t) for t in ("ShaderNodeNewGeometry", "ShaderNodeVectorMath", "ShaderNodeEmission", "ShaderNodeOutputMaterial"))
    half.operation = "MULTIPLY_ADD"
    half.inputs[1].default_value = half.inputs[2].default_value = (.5, .5, .5)
    l.new(geo.outputs["Normal"], half.inputs[0])
    l.new(half.outputs[0], emit.inputs[0])
    l.new(emit.outputs[0], out.inputs[0])
    s.view_layers[0].material_override = normal
    s.view_settings.view_transform = "Raw"
    s.cycles.samples = 12
    return colour, render("wall_normal", 1024)


def bleed(image):
    """Fills the transparent part with the colour of the nearest leaves, so no mip level gets a dark rim."""
    a = np.asarray(image).astype(np.float32)
    alpha = a[..., 3:] / 255
    colour, weight = a[..., :3] * alpha, alpha.copy()
    total, sum_ = colour.copy(), weight.copy()
    for r in (2, 6, 18, 50, 140):
        c = gaussian_filter(colour, (r, r, 0), truncate=2)
        w = gaussian_filter(weight, (r, r, 0), truncate=2)
        k = .02 ** (1 + math.log(r, 6))
        total += c * k
        sum_ += w * k
    fill = total / np.maximum(sum_, 1e-9)
    rgb = np.where(alpha > .98, a[..., :3], fill)
    return Image.fromarray(np.concatenate([np.clip(rgb, 0, 255), a[..., 3:]], -1).astype(np.uint8), "RGBA")


def main():
    tree = spray("tree", ((.58, .25, .25), (.62, .35, .1), (.52, .2, .4)), .105,
                 ([(0, (.028, .062, .012)), (.55, (.055, .105, .022)), (.9, (.10, .15, .035)), (1, (.17, .16, .045))], 1, .35, .45),
                 34, .048, .47)
    hedge = spray("hedge", ((.60, .3, .2), (.66, .2, .35), (.56, .4, .1)), .066,
                  ([(0, (.020, .046, .012)), (.6, (.038, .078, .020)), (.93, (.075, .125, .034)), (1, (.15, .13, .045))], .8, .25, .4),
                  64, .030, .475)
    tiles = [(tree, (0, 1024)), (hedge, (1024, 1024)), (grass(), (0, 0)), (blossom(), (1024, 0))]
    atlas = Image.new("RGBA", (2048, 2048))
    for path, at in tiles:
        atlas.paste(bleed(Image.open(path).convert("RGBA")), at)
    atlas.save(os.path.join(OUT, "FoliageCards.png"))
    colour, normal = wall()
    Image.open(colour).convert("RGB").save(os.path.join(OUT, "Foliage.png"))
    path = os.path.join(OUT, "Foliage_nor.png")
    Image.open(normal).convert("RGB").save(path)
    write_meta(path, os.path.dirname(HERE), linear=True, repeat=True)


if __name__ == "__main__":
    main()
