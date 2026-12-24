"""The weapon crate and the gear on a team mate.

The crate is modelled at a quarter of its size so that wood grain and wear keep their scale. GearView.cs shows it at 4 times. In it,
z runs along the front, x is the depth with the front at +x, and y = 0 is the hinge line.
"""
import math
import random
import bpy
from mathutils import Matrix
from shapes import Gun

LONG, DEEP = 197, 92        # half length and half depth
ARMBAND = ((71, 0, 0, 10), (0, 0, 1, -130), (0, -84, 0, -6), (0, 0, 0, 1))      # round the left sleeve


def question(g, x, z, y, size, part="glow"):
    """A raised question mark on the front (+x) or back."""
    curve = bpy.data.curves.new("q", "FONT")
    curve.body, curve.size, curve.align_x, curve.align_y = "?", size, "CENTER", "CENTER"
    curve.extrude, curve.bevel_depth, curve.bevel_resolution, curve.resolution_u = .7, .5, 1, 5
    ob = bpy.data.objects.new("q", curve)
    bpy.context.scene.collection.objects.link(ob)
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    side = 1 if x > 0 else -1
    # Text lies in its own xy plane. Seen from +x, Unity's +z runs to the right.
    mesh.transform(Matrix(((0, 0, side, x), (0, 1, 0, y), (side, 0, 0, z), (0, 0, 0, 1))))
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.01)
    g._add(bm, "white", part)


def crate():
    g = Gun("crate")
    rng = random.Random(12)
    g.finish = "oldwood"

    def plank(x, y, z, w, h, d, part, lean=0.):
        """A board along z with worn, slightly uneven ends."""
        ob = g.box(x + rng.uniform(-.5, .5), y, z + rng.uniform(-1.2, 1.2), w, h, d + rng.uniform(-2, 1.5), 1.1, "oldwood", part)
        return g.turn(ob, rng.uniform(-.35, .35) + lean, (x, y, z), "X")

    # Front and back: four boards each. Two of the front boards are split.
    for s in (-1, 1):
        for k in range(4):
            y = -200 + k * 51.5
            if s == 1 and k in (1, 3):
                cut = rng.uniform(-60, 60)
                plank(s * (DEEP - 4), y, (cut - LONG) / 2, 7, 49, cut + LONG - 1.2, "body")
                plank(s * (DEEP - 4), y, (cut + LONG) / 2, 7, 49, LONG - cut - 1.2, "body")
            else:
                plank(s * (DEEP - 4), y, 0, 7, 49, 2 * LONG, "body")
        # Battens inside hold the boards together.
        for z in (-120, 0, 120):
            g.box(s * (DEEP - 11), -122, z, 6, 200, 18, 1, "oldwood", "body")
    for s in (-1, 1):
        for k in range(4):
            g.box(0, -200 + k * 51.5, s * (LONG - 4) + rng.uniform(-.5, .5), 2 * DEEP - 14, 49, 7, 1.1, "oldwood", "body")
    for k in range(4):
        plank(-66 + k * 44, -219, 0, 42, 6, 2 * LONG - 14, "body")
    # Skids.
    for z in (-130, 130):
        g.box(0, -226, z, 2 * DEEP - 8, 9, 26, 1.4, "oldwood", "body")

    # Iron: corner angles, two straps that go round, bolts.
    def bolt(axis, at, r=3.2, part="body"):
        g.lathe([(-1, r), (1.2, r), (2.4, r * .72), (2.9, r * .3)], axis=axis, at=at, seg=10, finish="steel", part=part)

    for sx in (-1, 1):
        for sz in (-1, 1):
            g.box(sx * (DEEP + .6), -122, sz * (LONG - 11), 1.8, 206, 24, .5, "parkerized", "body")
            g.box(sx * (DEEP - 10), -122, sz * (LONG + .6), 22, 206, 1.8, .5, "parkerized", "body")
            for y in (-212, -168, -122, -76, -32):
                if sx > 0:
                    bolt("x", (sx * (DEEP + 1.6), y, sz * (LONG - 13)))
        for z in (-66, 66):
            g.box(sx * (DEEP + .6), -122, z, 1.8, 206, 15, .5, "parkerized", "body")
            for y in (-207, -156, -104, -53):
                if sx > 0:
                    bolt("x", (sx * (DEEP + 1.6), y, z), 2.8)
        g.box(sx * (DEEP + .4), -24, 0, 2.6, 9, 2 * LONG + 3, .7, "parkerized", "body")
        g.box(0, -24, sx * (LONG + .4), 2 * DEEP, 9, 2.6, .7, "parkerized", "body")

    # Rope handles on iron eyes.
    for s in (-1, 1):
        z = s * (LONG + 4)
        for x in (-34, 34):
            g.box(x, -92, s * (LONG + 2.4), 15, 20, 2.4, .8, "parkerized", "body")
            g.rod([(x, -92 + 7 * math.sin(a), z + s * (3 + 7 * math.cos(a))) for a in [k * math.pi / 8 - math.pi / 2 for k in range(9)]], 1.7, "steel", "body", 8)
        path = []
        for k in range(17):
            t = k / 16 * 2 - 1
            path.append((34 * t, -95 - 26 * (1 - abs(t) ** 2.4), z + s * (8 + 3 * (1 - t * t))))
        g.rod(path, 4.2, "strap", "body", 10)

    # Painted diamonds behind the marks, and the marks themselves.
    for z in (-125, 0, 125):
        if z:
            g.box(DEEP + .2, -118, z, 1.2, 96, 78, .4, "blued", "body")
            for a in (-1, 1):
                for b in (-1, 1):
                    bolt("x", (DEEP + 1.2, -118 + a * 42, z + b * 33), 2.2)
            question(g, DEEP + 1.6, z, -118, 104)
    question(g, DEEP + .4, 0, -120, 122)

    # Lid: boards, two cross straps, a hasp. It is modelled closed and turns about x = -DEEP, y = 0.
    for k in range(4):
        w = 2 * DEEP / 4
        plank(-DEEP + w * (k + .5), 16, 0, w - 1.4, 8, 2 * LONG + 6, "lid")
    for s in (-1, 1):
        g.box(s * (DEEP - 3.5), 3, 0, 8, 20, 2 * LONG + 7, 1.2, "oldwood", "lid")
        g.box(0, 3, s * (LONG - 1), 2 * DEEP - 14, 20, 8, 1.2, "oldwood", "lid")
        for z in (-LONG + 11, -66, 66, LONG - 11):
            if s > 0:
                g.box(0, 20.6, z, 2 * DEEP + 4, 1.8, 15, .5, "parkerized", "lid")
                for x in (-76, -30, 30, 76):
                    bolt("y", (x, 21.6, z), 2.8, "lid")
            g.box(s * (DEEP + 1.4), 7, z, 1.8, 28, 15, .5, "parkerized", "lid")
    for z in (-66, 66):
        g.rod([(-DEEP - 3, 0, z - 9), (-DEEP - 3, 0, z + 9)], 3.4, "steel", "lid", 12)
    g.box(DEEP + 3, -8, 0, 2, 34, 17, .8, "steel", "lid")
    g.rod([(DEEP + 6, -14 + 6 * math.sin(a), 6 * math.cos(a)) for a in [k * math.pi / 8 for k in range(17)]], 1.6, "steel", "lid", 8)
    g.offset = {}
    g.anchor["hinge"] = (-DEEP, 0, 0)
    for ob in g.solids:
        if ob["part"] == "lid":
            ob.data.transform(Matrix.Translation((DEEP, 0, 0)))
    return g


def pack():
    """What a team mate carries. Origin of Pack and Band: the chest joint. Origin of Armband: the shoulder joint, arm along -y."""
    g = Gun("pack")
    g.offset = {}
    g.part, g.finish = "Pack", "cloth"
    # Main bag, lid and side pockets, lying against the back at z = -108.
    g.loft([(-262, 34, 118, 150, 3.6), (-252, 34, 136, 168, 3.4), (-190, 34, 142, 176, 3.4), (-116, 34, 138, 176, 3.6), (-106, 34, 126, 166, 3.8)])
    g.loft([(-268, 176, 118, 34, 3), (-258, 184, 138, 42, 2.8), (-180, 200, 144, 40, 2.8), (-108, 204, 132, 26, 3)])
    g.loft([(-300, -18, 78, 74, 3.2), (-292, -18, 92, 86, 3.2), (-256, -18, 94, 88, 3.4), (-250, -18, 88, 84, 3.4)])
    for s in (-1, 1):
        g.loft([(-236, -30, 22, 78, 3, s * 150), (-226, -30, 32, 92, 3, s * 150), (-150, -30, 32, 92, 3, s * 150), (-140, -30, 22, 78, 3, s * 150)])
        # Straps: closing the lid, and over the shoulders.
        g.sweep([(-150, 244), (-215, 238), (-262, 214), (-274, 170), (-268, 110), (-300, 60), (-304, 20)], [(s * 62 + x, d) for x, d in ((-13, -3), (13, -3), (13, 3), (-13, 3))], "strap")
        g.box(s * 62, 96, -276, 34, 24, 8, 2, "steel")
        path = [(-112, 150), (-120, 215), (-116, 272), (-84, 318), (-24, 342), (44, 340), (106, 316), (156, 268), (186, 208), (200, 140), (206, 70), (203, 10), (176, -60), (104, -116), (0, -128), (-70, -120), (-112, -96)]
        lean = [(s * (100 + 40 * max(0, (k - 9) / 7)), p) for k, p in enumerate(path)]
        strap(g, [(x, y, z) for x, (z, y) in lean], 25, 4.5)
        g.box(s * 100, 176, 194, 40, 26, 9, 2, "polymer")
    g.part, g.finish = "Band", "white"
    # A bedroll in the player's colour across the top.
    g.lathe([(-150, 44), (-146, 52), (146, 52), (150, 44)], axis="x", at=(0, 262, -170), seg=28)
    g.part = "Armband"
    g.lathe([(-28, 1), (-27, 1.02), (27, 1.0), (28, .98)], seg=28)
    ob = g.solids[-1]
    ob.data.transform(Matrix(ARMBAND))
    # Set apart while the shade is baked.
    g.offset["Armband"] = (900, 0, 0)
    ob.data.transform(Matrix.Translation((900, 0, 0)))
    return g


def strap(g, rows, width, thick):
    """A flat band through 3D points, lying flat against a body that is centred on x = 0."""
    import bmesh
    from mathutils import Vector
    pts = [Vector(p) for p in rows]
    bm = bmesh.new()
    loops = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = (Vector((1, 0, 0)) - t * t.x).normalized()
        out = t.cross(side)
        loops.append([bm.verts.new(p + side * a * width + out * b * thick) for a, b in ((-1, -.6), (1, -.6), (1, .6), (-1, .6))])
    g._skin(bm, loops)
    g._add(bm, "strap", g.part)
