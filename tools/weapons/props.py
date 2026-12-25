"""The weapon crate and the gear on a team mate.

The crate is modelled at a quarter of its size so that wood grain and wear keep their scale. GearView.cs shows it at 4 times. In it,
z runs along the front, x is the depth with the front at +x, and y = 0 is the hinge line.
"""
import math
import random
import bmesh
import bpy
from mathutils import Matrix, Vector
from shapes import Gun, area, fillet, inset, rounded

LONG, DEEP = 197, 92        # half length and half depth
ARMBAND = ((71, 0, 0, 10), (0, 0, 1, -130), (0, -84, 0, -6), (0, 0, 0, 1))      # round the left sleeve


def question(g, x, z, y, size, part="glow"):
    """A raised question mark on the front (+x) or back."""
    curve = bpy.data.curves.new("q", "FONT")
    curve.body, curve.size, curve.align_x, curve.align_y = "?", size, "CENTER", "CENTER"
    curve.extrude, curve.bevel_depth, curve.bevel_resolution, curve.resolution_u, curve.offset = .7, .5, 1, 5, size * .012
    ob = bpy.data.objects.new("q", curve)
    bpy.context.scene.collection.objects.link(ob)
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    side = 1 if x > 0 else -1
    # Text lies in its own xy plane. Seen from +x, Unity's +z runs to the right.
    mesh.transform(Matrix(((0, 0, side, x), (0, 1, 0, y), (side, 0, 0, z), (0, 0, 0, 1))))
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.01)
    g._add(bm, "white", part)


def ring(g, w, d, r, y0, y1, thick, finish, part="body", soft=.6, steps=6):
    """A band round a plan with rounded corners. w and d are the outer half sizes along x and z."""
    outer = rounded(2 * w, 2 * d, r, steps=steps)
    if area(outer) < 0:
        outer.reverse()
    e = min(soft, thick * .45)
    rows = [(0, y0 + e), (e, y0), (thick - e, y0), (thick, y0 + e), (thick, y1 - e), (thick - e, y1), (e, y1), (0, y1 - e)]
    bm = bmesh.new()
    loops = [[bm.verts.new((x, y, z)) for x, z in (inset(outer, off) if off else outer)] for off, y in rows]
    g._skin(bm, loops + loops[:1], cap=False)
    return g._add(bm, finish, part)


def crate():
    """A chest of rounded boards with a curved lid, iron bands, brass shields and a bed of wood wool over the light."""
    g = Gun("crate")
    rng = random.Random(12)
    g.finish = "oldwood"
    corner = 17

    def bolt(way, at, r=3., part="body", finish="steel"):
        """A round rivet head whose dome points along `way`."""
        ob = g.lathe([(-1.5, r), (.4, r), (r * .45, r * .85), (r * .72, r * .5), (r * .8, r * .12)], seg=8, finish=finish, part=part)
        ob.data.transform(Matrix.Translation(at) @ Vector((0, 0, 1)).rotation_difference(Vector(way)).to_matrix().to_4x4())

    # ---- body: rounded posts at the corners with boards between them ----
    for sx in (-1, 1):
        for sz in (-1, 1):
            g.lathe([(-216, corner - 1.5), (-214, corner), (-8, corner), (-6, corner - 1.5)], axis="y",
                    at=(sx * (DEEP - corner), 0, sz * (LONG - corner)), seg=24, finish="walnut")
    tall = 51.6
    for s in (-1, 1):
        for k in range(4):
            y = -188 + k * tall
            for part_z, length in (((0, 2 * (LONG - corner)),) if k != 1 or s < 0 else ((-96, 166), (86, 194))):
                ob = g.box(s * (DEEP - 7), y, part_z, 11, tall - .8, length, 3.4, "oldwood", "body")
                g.turn(ob, rng.uniform(-.25, .25), (0, y, part_z), "X")
            g.box(0, y, s * (LONG - 7), 2 * (DEEP - corner), tall - .8, 11, 3.4, "oldwood", "body")
    g.box(0, -210, 0, 2 * DEEP - 16, 8, 2 * LONG - 16, 2, "oldwood", "body")
    # Turned feet.
    for sx in (-1, 1):
        for sz in (-1, 1):
            g.lathe([(-231, 11), (-229, 15), (-223, 17.5), (-217, 15), (-213, 12)], axis="y", at=(sx * (DEEP - 19), 0, sz * (LONG - 22)), seg=20, finish="walnut")

    # Iron bands follow the corners, the top one is the edge that the lid closes on.
    for y0, y1 in ((-216, -196), (-22, -4)):
        ring(g, DEEP + 1.8, LONG + 1.8, corner + 1.8, y0, y1, 9 if y1 == -4 else 3, "parkerized")
    for y in (-206, -13):
        for s in (-1, 1):
            for z in range(-170, 171, 34):
                if s > 0:
                    bolt((s, 0, 0), (s * (DEEP + 1.8), y, z))
            for x in (-60, -30, 0, 30, 60):
                bolt((0, 0, s), (x, y, s * (LONG + 1.8)))
    # Upright straps, bowed a little like forged iron.
    for s in (-1, 1):
        for z in (-LONG + 30, -62, 62, LONG - 30):
            g.along(rounded(3.4, 178, 1.2, s * (DEEP + .6), -109, 3), z - 8, z + 8, .7, "parkerized", "body")
            if s > 0:
                for y in (-176, -142, -76, -42):
                    bolt((1, 0, 0), (DEEP + 2.3, y, z), 2.7)
    # Cast caps on the lower corners.
    for sx in (-1, 1):
        for sz in (-1, 1):
            g.lathe([(-219, corner - 2), (-217.5, corner + 3), (-190, corner + 3.4), (-181, corner + 2.6), (-178, corner + .4)], axis="y",
                    at=(sx * (DEEP - corner), 0, sz * (LONG - corner)), seg=24, finish="blued")

    # Rope handles on forged eyes.
    for s in (-1, 1):
        z = s * (LONG + 3)
        for x in (-34, 34):
            ob = g.lathe([(-2, 13), (.6, 13), (2.2, 11), (2.8, 5)], seg=20, finish="parkerized")
            ob.data.transform(Matrix.Translation((x, -84, z - s * 2)) @ Matrix.Rotation(0 if s > 0 else math.pi, 4, "Y"))
            g.rod([(x, -84 + 8 * math.sin(a), z + s * (3 + 8 * math.cos(a))) for a in [k * math.pi / 8 - math.pi / 2 for k in range(9)]], 2.2, "steel", "body", 8)
        path = []
        for k in range(25):
            t = k / 24 * 2 - 1
            path.append(Vector((36 * t, -86 - 30 * (1 - abs(t) ** 2.4), z + s * (9 + 4 * (1 - t * t)))))
        # Three strands laid round each other.
        for strand in range(3):
            laid = []
            for k, p in enumerate(path):
                way = (path[min(k + 1, 24)] - path[max(k - 1, 0)]).normalized()
                side = way.cross(Vector((0, 0, 1))).normalized()
                a = k * .85 + strand * 2 * math.pi / 3
                laid.append(p + side * 2.5 * math.cos(a) + way.cross(side) * 2.5 * math.sin(a))
            g.rod(laid, 2.9, "tan", "body", 7)

    # Round brass shields with the marks.
    for z, r in ((-120, 43), (0, 53), (120, 43)):
        at = (DEEP + 1, -110, z)
        g.lathe([(-3, r), (1.5, r), (2, r - 8), (2, .5)], axis="x", at=at, seg=48, finish="blued")
        g.lathe([(0, r - 7.5), (3.6, r - 7), (5.6, r - 4), (5.4, r), (3, r + 3), (-3, r + 3.4)], axis="x", at=at, seg=48, finish="brass")
        for k in range(8):
            a = k * math.pi / 4 + math.pi / 8
            bolt((1, 0, 0), (DEEP + 5.6, -110 + (r - 2.5) * math.sin(a), z + (r - 2.5) * math.cos(a)), 1.9, "body", "steel")
        question(g, DEEP + 3.6, z, -110, r * 1.55)

    # ---- inside: wood wool on a bed of light ----
    g.box(0, -92, 0, 2 * DEEP - 28, 4, 2 * LONG - 28, 1, "white", "glow")
    for k in range(330):
        x, z = rng.uniform(-66, 66), rng.uniform(-172, 172)
        a, bend, size = rng.uniform(0, 6.28), rng.uniform(-.55, .55), rng.uniform(8, 13)
        rise = rng.uniform(2, 15) + 12 * (abs(x) / 70) ** 3 + 9 * (abs(z) / 175) ** 4
        path = []
        for i in range(6):
            path.append((max(-74, min(74, x)), -87 + rise * math.sin(math.pi * (i + .6) / 6.2), max(-179, min(179, z))))
            x, z, a = x + size * math.cos(a), z + size * math.sin(a), a + bend
        g.rod(path, rng.uniform(1.9, 3.1), "tan" if k % 3 else "oldwood", "body", 3)
    # The light that leaks out under the closed lid, and rims the open chest.
    ring(g, DEEP - 5, LONG - 5, corner - 5, -5, -.6, 2.4, "white", "glow", .4)

    # ---- lid: modelled closed, turns about x = -DEEP, y = 0 ----
    rise, foot = 34, 12

    def dome(t, grow=0.):
        """t from 0 at the front edge to 1 at the back."""
        a = math.pi * t
        return ((DEEP + grow) * math.copysign(abs(math.cos(a)) ** .86, math.cos(a)), foot + (rise + grow) * math.sin(a) ** .8)

    def shell(t0, t1, out, thick, n):
        up = [dome(t0 + (t1 - t0) * k / n, out) for k in range(n + 1)]
        return up + [dome(t0 + (t1 - t0) * k / n, out - thick) for k in range(n, -1, -1)]
    staves = 7
    for k in range(staves):
        t0, t1 = k / staves + .002, (k + 1) / staves - .002
        long = LONG - 3 + rng.uniform(-1, 1)
        g.along(fillet(shell(t0, t1, -1.5, 9, 6), 2.6, 3), -long, long, 2, "oldwood", "lid")
    g.along(shell(0, 1, -9, 1.5, 24), -LONG + 8, LONG - 8, .4, "oldwood", "lid")
    # End boards close the curve.
    for s in (-1, 1):
        z = s * (LONG - 9)
        g.along([dome(k / 24, -6) for k in range(25)], z - 5, z + 5, 1, "oldwood", "lid")
    # The rim, and bands that run over the top.
    ring(g, DEEP + 1.8, LONG + 1.8, corner + 1.8, 1, 17, 10, "parkerized", "lid")
    for z in (-LONG + 9, -62, 62, LONG - 9):
        wide = 9 if abs(z) > 100 else 8
        g.along(shell(0, 1, 1.4, 3, 30), z - wide, z + wide, .7, "parkerized", "lid")
        for k in range(1, 8):
            t = k / 8
            (x, y), (x0, y0), (x1, y1) = dome(t, 1.4), dome(t - .01), dome(t + .01)
            way = Vector((y1 - y0, -(x1 - x0), 0)).normalized()
            bolt(way if way.y > 0 else -way, (x, y, z), 2.7, "lid")
    for z in range(-150, 151, 30):
        if abs(z) > 24:
            bolt((1, 0, 0), (DEEP + 1.8, 9, z), 2.7, "lid")
    # Caps on the four lid corners.
    for sx in (-1, 1):
        for sz in (-1, 1):
            g.lathe([(0, corner + 1), (1, corner + 3.2), (16.5, corner + 3.2), (18.5, corner + 2), (19.3, corner - 1), (19.5, 1)], axis="y",
                    at=(sx * (DEEP - corner), 0, sz * (LONG - corner)), seg=24, finish="blued", part="lid")
    for z in (-90, 90):
        g.rod([(-DEEP - 5, 0, z - 14), (-DEEP - 5, 0, z + 14)], 4.2, "steel", "lid", 14)
    # Lock: a brass plate on the lid with a ring to lift it.
    g.side([(-14, 14), (14, 14), (15, -4), (9, -25), (0, -31), (-9, -25), (-15, -4)], 4, 5, 1.4, DEEP + 4.6, "brass", "lid", 5)
    g.rod([(DEEP + 9.5, -9 + 9 * math.cos(a), 9 * math.sin(a)) for a in [k * math.pi / 12 for k in range(25)]], 1.9, "steel", "lid", 8)
    g.lathe([(-2, 5), (3, 5), (4.4, 3.4), (4.8, .4)], axis="x", at=(DEEP + 6, 2, 0), seg=16, finish="steel", part="lid")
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


def frag():
    """A cast iron hand grenade with a grid of blocks, a fuse on top, a safety lever and a pull ring. Origin: the middle of the body."""
    g = Gun("frag")

    # ---- body: an egg whose surface is pressed in along eight upright and four level grooves ----
    columns, low, high = 8, -40., 31.
    levels = [-40, -26.5, -12, 2.5, 17, 31]
    around = []
    for k in range(columns):
        around += [(k + q, d) for q, d in ((0, 1), (.075, .92), (.14, .12), (.20, 0), (.35, 0), (.5, 0), (.65, 0), (.80, 0), (.86, .12), (.925, .92))]
    up = [(low - 5.5, 1.), (low - 5, 1.), (low - 2.5, 1.)]
    for a, b in zip(levels, levels[1:]):
        t = b - a
        up += [(a, 1.), (a + 1.1, .9), (a + 2.1, .12), (a + 3, 0), (a + t * .35, 0), (a + t * .5, 0), (a + t * .65, 0), (b - 3, 0), (b - 2.1, .12), (b - 1.1, .9)]
    up += [(high, 1.), (high + 2, 1.), (high + 5, 1.)]

    def girth(y):
        q = (y + 5) / 47
        return 30.5 * max(0., 1 - abs(q) ** 2.5) ** .5 if abs(q) < .999 else 1.
    bm = bmesh.new()
    loops = []
    for y, level in up:
        ring = []
        for c, upright in around:
            # Where two grooves cross, the deeper one counts.
            r = max(girth(y), 9.) - 3.3 * max(level, upright)
            if low < y < high:
                r += .35 * math.sin(c * 5.1 + y * .31)          # rough casting
            ring.append(bm.verts.new((r * math.sin(2 * math.pi * c / columns), y, r * math.cos(2 * math.pi * c / columns))))
        loops.append(ring)
    g._skin(bm, loops)
    g._add(bm, "olive")
    g.lathe([(-49, 8), (-48, 10), (-44, 11), (-40, 11)], axis="y", seg=24, finish="olive")
    g.lathe([(-49.6, 4.4), (-49, 5), (-46, 5)], axis="y", seg=6, finish="parkerized")

    # ---- shoulder: the yellow ring that says it is live, then the threads of the fuse ----
    g.lathe([(27, 20), (28.5, 21), (33, 18.6), (35.5, 15.5), (36.5, 14)], axis="y", seg=40, finish="signal")
    for k in range(3):
        g.lathe([(35 + 2 * k, 12), (35.8 + 2 * k, 13), (36.2 + 2 * k, 13), (37 + 2 * k, 12)], axis="y", seg=32, finish="parkerized")

    # ---- fuse ----
    g.lathe([(38, 12), (40, 13.4), (46, 13.4), (47, 12.4), (47, 10)], axis="y", seg=6, finish="parkerized", phase=math.pi / 6)
    g.lathe([(46, 9.6), (47, 10.4), (56, 10.4), (57, 9.6)], axis="y", seg=28, finish="parkerized")
    g.side([(-13, 54, 2), (12, 54, 2), (12, 64, 2), (6, 68, 3), (-8, 68, 4), (-13, 62, 3)], 17, 2, 1., finish="parkerized")
    g.pin(63, -8.5, 2.4, 21.5, "steel")                          # the hinge of the lever

    # ---- lever: a pressed strip over the top and down along the body ----
    path = [(-12, 66), (-9, 69.6), (-4, 70.8), (4, 71), (14, 70), (22, 66.4), (28, 60), (32, 51), (34.6, 40), (36, 27), (36.4, 13), (36, 0), (34.6, -12), (33.6, -19), (35.4, -25)]
    path = catmull(path, 5)
    g.sweep(path, [(-7.5, -1.1), (-6.7, -1.7), (6.7, -1.7), (7.5, -1.1), (7.5, .2), (5.2, .8), (4.2, 1.5), (-4.2, 1.5), (-5.2, .8), (-7.5, .2)], "olive", "lever")
    for s in (-1, 1):
        g.side([(-12, 58, 2), (3, 63, 2), (5, 70.5, 1), (-6, 70.5, 2), (-12, 66, 2)], 1.6, 1.4, .5, x=s * 9.4, finish="olive", part="lever")
    g.box(0, 69.6, -3, 19.6, 1.8, 13, .6, "olive", "lever")

    # ---- pin with its ring, on the left ----
    g.rod([(-15, 60, 6), (14, 60, 6)], 1.35, "steel", "ring")
    g.rod([(14, 60, 6), (17, 58.6, 5)], 1.1, "steel", "ring")
    g.rod([(14, 60, 6), (17, 61.4, 7.4)], 1.1, "steel", "ring")
    g.lathe([(-17, 2.4), (-16.4, 3), (-13.6, 3), (-13, 2.4)], axis="x", at=(0, 60, 6), seg=14, finish="steel", part="ring")
    r = 14.5
    loop = [(-16.5 - 7 * math.sin(math.radians(a) / 2) ** 2, 60 - r + r * math.cos(math.radians(a)), 6 + r * math.sin(math.radians(a))) for a in range(0, 352, 9)]
    g.rod(loop + [loop[0]], 1.35, "steel", "ring")

    g.anchor.update(hold=(0, -9, 0), bodysize=(29.5, 29.5), pin=(-15, 60, 6))
    return g


def catmull(points, steps):
    """More points on a smooth line through (z, y) points."""
    p = [(2 * points[0][k] - points[1][k]) for k in (0, 1)], *points, [(2 * points[-1][k] - points[-2][k]) for k in (0, 1)]
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        for i in range(steps):
            t = i / steps
            out.append(tuple(.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t ** 3) for k in (0, 1)))
    return out + [tuple(points[-1])]
