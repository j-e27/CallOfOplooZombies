#!/usr/bin/env python3
"""Models the driverless village bus, its doors, wheels and stops for Presentation/BusView.cs.

    python tools/vehicles/build_bus.py        needs: pip install bpy numpy

Millimetres, x to the side with the doors at +x, y up, z along the road. Both ends are the same, because the bus drives both ways.
The shell is one curved skin, drawn flat with its windows left out and then wrapped round the plan. Its inside follows the outside.
Writes Resources/Vehicles/bus.bytes. The sizes that matter to the game are in Gameplay/Shuttle.cs, the solid boxes in BusView.cs.
"""
import math
import pathlib
import random
import struct
import sys

import bpy  # first: it makes bmesh and mathutils available
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "tools/weapons"), str(ROOT / "tools/characters")]
from shapes import Gun, fillet, rounded  # noqa: E402
from unity_meta import write_meta  # noqa: E402

OUT = ROOT / "Game/Assets/Oploo/Resources/Vehicles/bus.bytes"
# The order matches the tables in Resources/OplooBus.shader.
SLOTS = ["ochre", "cream", "glass", "trim", "rubber", "alloy", "bezel", "red", "amber", "shell", "cloth", "grip", "floor", "lining", "light", "steel"]
W, L, R = 1050., 2500., 380.
AXLE, WHEEL, FLOOR = 1500., 360., 300.
LOW, BELT, BEND = 225., 900., 2420.         # lower edge, colour change, start of the roof
THICK = 55.
START = 770.                                # the skin is cut open in the middle of a pillar on the closed side
rng = random.Random(8)

FLAT, ARC, FRONT = 2 * (L - R), R * math.pi / 2, 2 * (W - R)
ROUND = 2 * FLAT + 4 * ARC + 2 * FRONT


def on_side(side, z):
    """Distance round the plan of a point on a long side."""
    if side < 0:
        return START - z if z <= START else ROUND + START - z
    return START + L - R + ARC + FRONT + ARC + z + L - R


def on_end(end, x):
    """The same for a point x from the middle of an end. It runs on round the corner."""
    return START + L - R + ARC + FRONT / 2 + x if end < 0 else START + L - R + ARC + FRONT + ARC + FLAT + ARC + FRONT / 2 - x


def plan(s):
    """Position and outward direction on the plan at distances s."""
    s = np.asarray(s, float) % ROUND
    legs = [(START + L - R, (-W, START), (0, -1), None), (ARC, (R - W, R - L), math.pi, 1), (FRONT, (R - W, -L), (1, 0), None),
            (ARC, (W - R, R - L), 1.5 * math.pi, 1), (FLAT, (W, R - L), (0, 1), None), (ARC, (W - R, L - R), 0, 1),
            (FRONT, (W - R, L), (-1, 0), None), (ARC, (R - W, L - R), .5 * math.pi, 1), (L - R - START, (-W, L - R), (0, -1), None)]
    x, z, nx, nz = (np.zeros_like(s) for _ in range(4))
    at = 0
    for length, p, way, bent in legs:
        on = (s >= at) & (s <= at + length)
        t = s[on] - at
        if bent:
            a = way + t / R
            nx[on], nz[on] = np.cos(a), np.sin(a)
            x[on], z[on] = p[0] + R * nx[on], p[1] + R * nz[on]
        else:
            x[on], z[on] = p[0] + way[0] * t, p[1] + way[1] * t
            nx[on], nz[on] = way[1], -way[0]
        at += length
    return x, z, nx, nz


HEIGHTS = np.linspace(100, 3000, 581)
LEAN = np.interp(HEIGHTS, [100, 225, 330, 480, 1000, 1500, 2300, 2420, 3000], [60, 42, 16, 0, 0, 10, 52, 62, 62])
LEAN = np.convolve(np.pad(LEAN, 16, "edge"), np.hanning(35)[1:-1] / np.hanning(35)[1:-1].sum(), "valid")
TURN = 480.         # length of the bend from wall to roof


def surface(s, v, out=0.):
    """The point at distance s round the plan and v up the wall, and on into the roof."""
    s, v = np.broadcast_arrays(np.asarray(s, float), np.asarray(v, float))
    a = np.clip((v - BEND) / TURN, 0, 1) * math.pi / 2
    y = np.where(v < BEND, v, BEND + 320 * np.sin(a))
    d = np.interp(np.minimum(v, BEND), HEIGHTS, LEAN) + 300 * (1 - np.cos(a))
    x, z, nx, nz = plan(s)
    # The ends are bowed.
    e = np.clip((np.abs(z) - (L - R)) / R, 0, 1)
    z = z + np.sign(z) * 75 * e * e * (3 - 2 * e) * (1 - (x / W) ** 2)
    p = np.stack([x - nx * d, y, z - nz * d], -1)
    return p + normal(s, v) * out if out else p


def normal(s, v):
    h = 4.
    s, v = np.broadcast_arrays(np.asarray(s, float), np.asarray(v, float))
    n = np.cross(surface(s, v + h) - surface(s, v - h), surface(s + h, v) - surface(s - h, v))
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
    x, _, nx, nz = plan(s)
    return n * np.where((n[..., 0] * nx + n[..., 2] * nz + n[..., 1]) < 0, -1, 1)[..., None]


def window(s0, s1, v0, v1, r):
    return rounded(s1 - s0, v1 - v0, r, (s0 + s1) / 2, (v0 + v1) / 2, 7)


def inside(points, poly):
    """Which points lie within a polygon."""
    q = np.asarray(poly, float)
    a, b = q, np.roll(q, -1, 0)
    x, y = points[:, 0, None], points[:, 1, None]
    with np.errstate(divide="ignore", invalid="ignore"):
        hit = ((a[:, 1] > y) != (b[:, 1] > y)) & (x < (b[:, 0] - a[:, 0]) * (y - a[:, 1]) / (b[:, 1] - a[:, 1]) + a[:, 0])
    return hit.sum(1) % 2 == 1


def split(path, step, closed=True):
    """The outline or line with extra points on its long sides."""
    path, out = list(path), []
    for p, q in zip(path, path[1:] + path[:1] if closed else path[1:]):
        n = max(1, int(math.dist(p, q) / step))
        out += [(p[0] + (q[0] - p[0]) * k / n, p[1] + (q[1] - p[1]) * k / n) for k in range(n)]
    return out if closed else out + [path[-1]]


class Bus(Gun):
    """Adds shapes that lie on the skin. These carry their own normals."""

    def __init__(self):
        super().__init__("bus")
        self.skins = []         # (part, slot, points, normals, triangles)

    def raw(self, part, slot, p, n, tris):
        p, n, tris = np.asarray(p, float).reshape(-1, 3), np.asarray(n, float).reshape(-1, 3), np.asarray(tris, int).reshape(-1, 3)
        g = np.cross(p[tris[:, 1]] - p[tris[:, 0]], p[tris[:, 2]] - p[tris[:, 0]])
        solid = np.linalg.norm(g, axis=1) > 1e-3
        tris, g = tris[solid], g[solid]
        back = (g * n[tris].sum(1)).sum(1) < 0
        tris[back] = tris[back][:, ::-1]
        self.skins.append((part, slot, p, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), tris))

    def grid(self, part, slot, p, n, closed=False):
        """A skin over rows of points."""
        p = np.asarray(p, float)
        a, b = p.shape[:2]
        tris = []
        for i in range(a - 1):
            for j in range(b if closed else b - 1):
                k = (j + 1) % b
                tris += [(i * b + j, i * b + k, i * b + b + k), (i * b + j, i * b + b + k, i * b + b + j)]
        self.raw(part, slot, p, n, tris)

    def ribbon(self, path, width, high, slot, closed=False, base=0., part="hull", step=105., back=False):
        """A strip along a path of (s, v) points on the skin, with rounded shoulders."""
        path = split([tuple(map(float, p)) for p in path], step, closed)
        q = np.array(path)
        before, after = (np.roll(q, 1, 0), np.roll(q, -1, 0)) if closed else (np.vstack([q[:1], q[:-1]]), np.vstack([q[1:], q[-1:]]))
        way = after - before
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        across = np.c_[-way[:, 1], way[:, 0]]
        rows, normals = [], []
        for off, up, lean in ((-1, 0, -1), (-1, .55, -.9), (-.72, 1, -.35), (.72, 1, .35), (1, .55, .9), (1, 0, 1)):
            at = q + across * off * width / 2
            rows.append(surface(at[:, 0], at[:, 1], base + up * high + .01))
            n = normal(at[:, 0], at[:, 1])
            tip = surface(at[:, 0] + across[:, 0], at[:, 1] + across[:, 1]) - surface(at[:, 0] - across[:, 0], at[:, 1] - across[:, 1])
            tip /= np.maximum(np.linalg.norm(tip, axis=1, keepdims=True), 1e-9)
            normals.append(n * math.sqrt(1 - lean * lean) * (1 if high > 0 else -1) + tip * lean)
        self.grid(part, slot, rows, normals, closed)
        if closed or back:
            # It stands out over the edge of an opening, so its back shows too.
            under = -normal(q[:, 0], q[:, 1]) * (1 if high > 0 else -1)
            self.grid(part, slot, [rows[0], rows[-1]], [under, under], closed)
        if not closed:
            rows = np.array(rows)
            for k, j in ((0, 1), (-1, -2)):
                self.raw(part, slot, rows[:, k], np.repeat((rows[:, k] - rows[:, j]).mean(0)[None], 6, 0), [(0, m, m + 1) for m in range(1, 5)])


def flat_mesh(domain, holes, lines, step):
    """Triangles over a rectangle (s0, s1, v0, v1) with holes. `lines` are heights that edges must follow."""
    s0, s1, v0, v1 = domain
    pts, edges = [], []

    def loop(poly, closed=True):
        base = len(pts)
        pts.extend(poly)
        edges.extend((base + k, base + (k + 1) % len(poly)) for k in range(len(poly) if closed else len(poly) - 1))
    loop(split([(s0, v0), (s1, v0), (s1, v1), (s0, v1)], step))
    for h in holes:
        loop(split(list(h), step * .7))
    ns, nv = int((s1 - s0) / step), int((v1 - v0) / step)
    for v in lines:
        loop([(s0 + (s1 - s0) * k / ns, v) for k in range(ns + 1)], False)
    fringe = np.array(pts)
    for i in range(1, ns):
        for j in range(1, nv):
            p = (s0 + (s1 - s0) * (i + .5 * (j % 2)) / ns, v0 + (v1 - v0) * j / nv)
            if p[0] < s1 - step * .4 and np.min(np.abs(fringe - p).max(1)) > step * .45:
                pts.append(p)
    v2, _, faces, *_ = delaunay_2d_cdt([Vector(p) for p in pts], edges, [], 0, 1e-4)
    q, tris = np.array([tuple(p) for p in v2]), np.array(faces)
    c = q[tris].mean(1)
    keep = (c[:, 0] > s0) & (c[:, 0] < s1) & (c[:, 1] > v0) & (c[:, 1] < v1)
    for h in holes:
        keep &= ~inside(c, h)
    return q, tris[keep], c[keep]


def arch(z, side, r=425.):
    """A wheel opening that runs out below the lower edge."""
    c = on_side(side, z)
    a = np.linspace(-.42, math.pi + .42, 32)
    return [(c + r * math.cos(t), WHEEL + r * math.sin(t)) for t in a]


def shell(g):
    glass, holes = [], []
    head, sill = 2290., 985.
    glass.append(("side", window(on_side(-1, 695), on_side(-1, -695), sill, head, 95)))
    for z in (-1, 1):
        for side in (-1, 1):
            near = 850 if side < 0 else 905
            a, b = sorted((on_side(side, z * near), on_side(side, z * 2060)))
            glass.append(("side", window(a, b, sill, head, 95)))
        c = on_end(z, 0)
        glass.append(("end", window(c - 1010, c + 1010, 1035, 2240, 150)))
        holes += [arch(z * AXLE, -1), arch(z * AXLE, 1)]
    c = on_side(1, 0)
    door = window(c - 722, c + 722, FLOOR - 22, 2345, 85)
    # Square at the step.
    door = [(p[0], p[1]) for p in fillet([(c - 722, FLOOR - 22, 0), (c + 722, FLOOR - 22, 0), (c + 722, 2345, 85), (c - 722, 2345, 85)], 85, 7)]
    holes += [h for _, h in glass] + [door]
    top = BEND + TURN
    q, tris, c = flat_mesh((0, ROUND, LOW, top), holes, (BELT, BEND), 96.)
    p, n = surface(q[:, 0], q[:, 1]), normal(q[:, 0], q[:, 1])
    for slot, on in (("ochre", c[:, 1] < BELT), ("cream", c[:, 1] >= BELT)):
        g.raw("hull", slot, p, n, tris[on])
    # The inside: wall panels below the windows, lining above.
    inner = p - n * THICK
    for slot, on in (("shell", c[:, 1] < BELT), ("lining", c[:, 1] >= BELT)):
        g.raw("hull", slot, inner, -n, tris[on])
    # The roof closes over a slightly crowned middle.
    s = np.linspace(0, ROUND, 121)[:-1]
    for out, slot in ((0, "cream"), (-THICK, "lining")):
        ring = surface(s, top, 0)
        rows = []
        for t in np.linspace(0, 1, 7):
            row = ring * (1 - t, 1, 1 - t)
            row[:, 1] = ring[:, 1] + 34 * (1 - (1 - t) ** 2) + out
            rows.append(row)
        up = np.zeros((7, len(s), 3))
        up[..., 1] = 1 if out == 0 else -1
        up[..., 0], up[..., 2] = np.array(rows)[..., 0] / 1e4 * (1 if out == 0 else -1), np.array(rows)[..., 2] / 4e4 * (1 if out == 0 else -1)
        g.grid("hull", slot, rows, up, True)

    # Reveals of the openings, rubber round the windows.
    for kind, hole in glass + [("door", door)]:
        path = np.array(split(list(hole), 55.))
        middle = path.mean(0)
        a, b = surface(path[:, 0], path[:, 1], 0), surface(path[:, 0], path[:, 1], -THICK)
        toward = surface(path[:, 0] + (middle[0] - path[:, 0]) * .02, path[:, 1] + (middle[1] - path[:, 1]) * .02) - a
        g.grid("hull", "alloy" if kind == "door" else "rubber", [a, b], [toward, toward], True)
        wide = 40 if kind == "end" else 32
        g.ribbon(hole, wide, 9, "rubber", True)
        g.ribbon(hole, wide, -9, "alloy" if kind == "side" else "rubber", True, -THICK)
        if kind != "door":
            shards(g, hole)
    # Lower edge.
    s = np.linspace(0, ROUND, 260)
    v = np.full(len(s), LOW)
    open_ = ~np.any([np.abs(s - on_side(side, k * AXLE)) < 400 for side in (-1, 1) for k in (-1, 1)], 0)
    for i in range(len(s) - 1):
        if open_[i] and open_[i + 1]:
            q = [surface(s[i], LOW), surface(s[i + 1], LOW), surface(s[i], LOW, -THICK), surface(s[i + 1], LOW, -THICK)]
            g.raw("hull", "trim", q, [(0, -1, 0)] * 4, [(0, 1, 3), (0, 3, 2)])
    return door


def shards(g, hole):
    """Broken glass left in the rubber, most of it at the bottom and in the corners."""
    path = split(list(hole), 45.)
    q = np.array(path)
    middle, lo, hi = q.mean(0), q.min(0), q.max(0)
    k = 0
    while k < len(path) - 4:
        k += rng.randint(1, 5)
        n = rng.randint(1, 3)
        if k + n >= len(path):
            break
        a, b = q[k], q[k + n]
        low = a[1] < lo[1] + 120
        corner = min(a[0] - lo[0], hi[0] - a[0]) < 130 and (low or a[1] > hi[1] - 130)
        if rng.random() > (.62 if low else .8 if corner else .10):
            continue
        way = middle - (a + b) / 2
        way = way / np.linalg.norm(way)
        if low and not corner:
            way = np.array([rng.uniform(-.5, .5), 1.])
        tip = (a + b) / 2 + way * rng.uniform(25, 95 if low else 120) + (b - a) * rng.uniform(-.5, .5)
        mid = (a + tip) / 2 + (b - a) * rng.uniform(-.1, .12)
        flat = np.array([a, b, tip, mid])
        for out, turn in ((-26, 1), (-26.6, -1)):
            p = surface(flat[:, 0], flat[:, 1], out)
            nn = normal(flat[:, 0], flat[:, 1]) * turn
            g.raw("hull", "glass", p, nn, [(0, 1, 2), (0, 2, 3)])


def outside(g):
    """Everything on the skin."""
    door = on_side(1, 0)
    # A moulding where the colours meet, a stripe below it and a rub rail, all interrupted by the doors.
    for v, wide, high, slot in ((BELT, 26, 9, "alloy"), (838, 34, 6, "red")):
        g.ribbon([(0, v), (door - 748, v)], wide, high, slot)
        g.ribbon([(door + 748, v), (ROUND, v)], wide, high, slot)
    for side in (-1, 1):
        rails = [(-2080, -1960), (1960, 2080)] + ([(-1040, 1040)] if side < 0 else [(-1040, -760), (760, 1040)])
        for a, b in rails:
            if side < 0 and a < START < b:
                # The skin starts here.
                g.ribbon([(0, 560), (on_side(-1, a), 560)], 52, 15, "rubber")
                g.ribbon([(ROUND, 560), (on_side(-1, b), 560)], 52, 15, "rubber")
            else:
                g.ribbon([(on_side(side, a), 560), (on_side(side, b), 560)], 52, 15, "rubber")
        for z in (-AXLE, AXLE):
            g.ribbon([p for p in arch(z, side, 432) if p[1] > LOW + 2], 46, 13, "trim", step=30, back=True)
        # Panel gaps, marker lamps and small flaps.
        for z in ((-1000, 0, 1000) if side < 0 else (-1000, 1000)):
            s = on_side(side, z)
            g.ribbon([(s, LOW + 8), (s, 525)], 6, 3, "trim")
            g.ribbon([(s, 595), (s, 815)], 6, 3, "trim")
        for z in (-2140, -1010, 1010, 2140):
            s = on_side(side, z)
            if abs(z) > 2000:
                g.ribbon([(s - 26, 690), (s + 26, 690)], 30, 12, "amber")
        for z in (-420, 420):
            if side < 0:
                s = on_side(side, z)
                g.ribbon(window(s - 170, s + 170, 270, 510, 22), 5, 3, "trim", True)
                g.ribbon([(s - 26, 480), (s + 26, 480)], 16, 5, "steel")
    # Roof gutters and long ribs pressed into the roof.
    g.ribbon([(0, BEND + 40), (ROUND, BEND + 40)], 20, 8, "alloy")
    for x in (-420, -210, 210, 420):
        g.box(x, 2742 + 34 * (1 - (x / 688) ** 2), 0, 46, 14, 3300, 6, "cream", "hull")

    for end in (-1, 1):
        c = on_end(end, 0)
        # Bumper round both corners.
        for v, wide, high, slot in ((335, 190, 44, "trim"), (400, 26, 52, "alloy")):
            g.ribbon([(c - 1060, v), (c + 1060, v)], wide, high, slot)
        # Grille.
        g.ribbon([(c - 300, 640), (c + 300, 640)], 190, 5, "trim")
        for k in range(6):
            g.ribbon([(c - 285, 568 + k * 29), (c + 285, 568 + k * 29)], 11, 13, "alloy" if k in (0, 5) else "bezel")
        g.ribbon([(c - 120, 500), (c + 120, 500)], 62, 8, "cream")
        # Lamps in round bezels, the lens is a part of its own because its colour changes.
        for x in (-1, 1):
            s = c + x * 640 * end * -1
            at, way = Vector(surface(s, 665)), Vector(normal(s, 665))
            turn = Matrix.Translation(at) @ Vector((0, 0, 1)).rotation_difference(way).to_matrix().to_4x4()
            wx = at.x

            def put(ob, dx=0., dy=0.):
                ob.data.transform(turn @ Matrix.Translation((dx, dy, 0)))
            put(g.lathe([(-20, 122), (8, 122), (17, 116), (20, 106), (12, 97), (2, 93)], seg=40, finish="alloy", part="hull"))
            put(g.lathe([(0, 96), (3, 90), (3.4, 1)], seg=32, finish="bezel", part="hull"))
            name = f"lamp{(0 if end < 0 else 2) + (0 if wx < 0 else 1)}"
            put(g.lathe([(2, 88), (10, 86), (20, 70), (27, 45), (30, 18), (30.5, 1)], seg=32, finish="light", part=name))
            t = s + 190 * (1 if s > c else -1)
            at, way = Vector(surface(t, 665)), Vector(normal(t, 665))
            turn = Matrix.Translation(at) @ Vector((0, 0, 1)).rotation_difference(way).to_matrix().to_4x4()
            put(g.lathe([(-10, 60), (6, 60), (12, 56), (13, 50)], seg=28, finish="alloy", part="hull"))
            put(g.lathe([(4, 52), (14, 48), (21, 32), (24, 14), (24.5, 1)], seg=24, finish="amber", part="hull"))
        # Destination box over the window, a brow above it.
        sign_box(g, end)
        # Wipers at rest on the sill.
        for x in (-1, 1):
            s = c + x * 180
            at, way = Vector(surface(s, 1000)), Vector(normal(s, 1000))
            ob = g.lathe([(-4, 24), (16, 22), (24, 15), (26, 2)], seg=18, finish="trim", part="hull")
            ob.data.transform(Matrix.Translation(at) @ Vector((0, 0, 1)).rotation_difference(way).to_matrix().to_4x4())
            g.rod([surface(s + x * d, 1002 + d * .10, 26 + 6 * math.sin(d / 560 * 3.1)) for d in range(0, 561, 70)], 7, "trim", "hull", 7)
            g.rod([surface(s + x * d, 1062 + d * .035, 16) for d in range(120, 741, 62)], 8, "rubber", "hull", 6)
        # Mirrors on bent arms at both corners.
        for x in (-1, 1):
            s = c + x * 1150
            foot, way = Vector(surface(s, 2330)), Vector(normal(s, 2330))
            out = foot + way * 190 + Vector((0, 10, 0))
            g.rod([foot - way * 10, foot + way * 80 + Vector((0, 34, 0)), out + Vector((0, 26, 0)), out + way * 26 - Vector((0, 40, 0)), out + way * 26 - Vector((0, 90, 0))], 12, "trim", "hull", 10)
            head = out + way * 26 + Vector((0, -250, 0))
            ob = g.loft([(-34, 0, 62, 128, 2.6), (-20, 0, 92, 158, 3), (20, 0, 98, 166, 3.4), (34, 0, 96, 164, 3.6), (38, 0, 90, 158, 3.6)], "trim", "hull", 28)
            # The glass looks along the bus.
            look = Matrix.Rotation(math.pi if end < 0 else 0, 4, "Y") @ Matrix.Rotation(math.pi, 4, "Y")
            ob.data.transform(Matrix.Translation(head) @ look)
            ob = g.loft([(36, 0, 84, 151, 3.6), (40.5, 0, 82, 149, 3.6)], "glass", "hull", 28)
            ob.data.transform(Matrix.Translation(head) @ look)
    # Over the doors: the rail that carries them and the side display.
    c = on_side(1, 0)
    g.rod([(W - 26, 2392, z) for z in (-1480, 1480)], 17, "steel", "hull", 14)
    for z in (-1440, -480, 480, 1440):
        g.box(W - 44, 2392, z, 50, 44, 34, 8, "trim", "hull")
    g.along(rounded(60, 210, 26, W + 66, 2405, 6), 1010, 2190, 20, "trim", "hull")
    g.along(rounded(150, 36, 10, W - 10, 2480, 3), 1080, 2060, 8, "trim", "hull")
    g.along(rounded(8, 150, 3, W + 95, 2400, 3), 1040, 2160, 2, "glass", "hull")

    # On the roof: cooling unit, hatch and the sensors of the driverless system.
    for z, wide, long, high in ((1330, 1120, 980, 120), (-1420, 820, 640, 70)):
        g.loft([(z - long / 2, 2752, wide / 2 - 70, 20, 5), (z - long / 2 + 45, 2762, wide / 2 - 22, high * .62, 5), (z - long / 2 + 130, 2766, wide / 2, high * .92, 5),
                (z, 2768, wide / 2, high, 5), (z + long / 2 - 130, 2766, wide / 2, high * .92, 5), (z + long / 2 - 45, 2762, wide / 2 - 22, high * .62, 5), (z + long / 2, 2752, wide / 2 - 70, 20, 5)],
               "cream", "hull", 40)
    for x in (-240, 240):
        g.lathe([(2872, 185), (2890, 185), (2896, 176), (2888, 168)], axis="y", at=(x, 0, 1330), seg=36, finish="alloy", part="hull")
        g.lathe([(2874, 170), (2886, 168), (2886.5, 1)], axis="y", at=(x, 0, 1330), seg=30, finish="trim", part="hull")
        for k in range(4):
            g.rod([(x + (43 + 36 * k) * math.cos(a), 2892, 1330 + (43 + 36 * k) * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 25)], 3, "alloy", "hull", 5)
    g.lathe([(2760, 190), (2796, 178), (2806, 150), (2820, 118), (2828, 112), (2880, 112), (2904, 100), (2916, 70), (2920, 2)], axis="y", seg=40, finish="trim", part="hull")
    g.lathe([(2836, 113.5), (2868, 113.5)], axis="y", seg=40, finish="glass", part="hull")


def sign_box(g, end):
    """The display above the window. Its face stands at z = L + 45, where the game writes the destination."""
    z0, z1 = end * (L - 190), end * (L + 46)
    a, b = min(z0, z1), max(z0, z1)
    g.along(rounded(1720, 268, 84, 0, 2420, 8), a, b, 40, "trim", "hull")
    face = rounded(1560, 176, 26, 0, 2420, 5)
    g.along(face, *sorted((end * (L + 44), end * (L + 49))), 1.5, "glass", "hull")


def cabin(g):
    """Floor, seats, rails and lamps."""
    # Floor with rounded coving to the wall.
    g.along(rounded(2 * W - 2 * THICK - 6, 70, 8, 0, FLOOR - 30, 3), -L + 60, L - 60, 6, "floor", "hull")
    for x in (-690, 690):
        g.box(x, FLOOR + 6, 0, 14, 5, 3260, 1.6, "alloy", "hull")
    g.box(W - 98, FLOOR + 7, 0, 90, 8, 1420, 2, "grip", "hull")
    # Closed underneath, with a deep frame.
    g.box(0, 232, 0, 2 * W - 130, 30, 2 * L - 200, 8, "trim", "hull")
    for x in (-430, 430):
        g.box(x, 190, 0, 90, 90, 4000, 12, "steel", "hull")
    for z in (-AXLE, AXLE):
        g.rod([(-880, WHEEL - 60, z), (880, WHEEL - 60, z)], 52, "steel", "hull", 14)
        # Wheel housings: rounded boxes on the inside, an open drum on the outside.
        for side in (-1, 1):
            t = np.linspace(-.42, math.pi + .42, 30)
            ring = lambda x, r: [(side * x, WHEEL + r * math.sin(a), z + r * math.cos(a)) for a in t]
            toward = [(0, -math.sin(a), -math.cos(a)) for a in t]
            g.grid("hull", "trim", [ring(W - 12, 425), ring(W - 270, 425)], [toward, toward])
            g.grid("hull", "trim", [ring(W - 12, 426), ring(W - 270, 426)], -np.array([toward, toward]))
            face = ring(W - 270, 425)
            g.raw("hull", "trim", face + [(side * (W - 270), WHEEL, z)], [(side, 0, 0)] * 31, [(k, k + 1, 30) for k in range(29)])
            g.along(rounded(262, 700, 60, side * (W - 188), 480, 6), z - 470, z + 470, 34, "shell", "hull")
    # Moulded seats on a plinth across each end.
    for end in (-1, 1):
        g.along(rounded(1840, 330, 30, 0, FLOOR + 165, 4), *sorted((end * 1965, end * 2300)), 24, "shell", "hull")
        for x in (-560, 0, 560):
            seat(g, x, end)
        # A rail along the seat backs.
        g.rod([(-860, 1262, end * 2325), (-835, 1296, end * 2325), (835, 1296, end * 2325), (860, 1262, end * 2325)], 14, "grip", "hull", 10)
        for x in (-835, -280, 280, 835):
            g.rod([(x, 1000, end * 2352), (x, 1296, end * 2325)], 11, "grip", "hull", 8)
    # Rails under the ceiling with hangers, poles beside the doors, straps.
    for x in (-620, 620):
        g.rod([(x, 2660, -1850), (x, 2400, -1850), (x, 2330, -1830), (x, 2300, -1770), (x, 2300, 1770), (x, 2330, 1830), (x, 2400, 1850), (x, 2660, 1850)], 17, "grip", "hull", 12)
        for z in (-900, 0, 900):
            g.rod([(x, 2690, z), (x, 2300, z)], 11, "grip", "hull", 10)
            g.lathe([(-26, 24), (26, 24)], axis="z", at=(x, 2300, z), seg=16, finish="trim", part="hull")
        for z in (-1350, -450, 450, 1350):
            g.box(x, 2262, z, 5, 74, 26, 2, "trim", "hull")
            g.rod([(x, 2182 + 44 * math.cos(a), z + 50 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 17)], 8, "shell", "hull", 6)
    for z in (-810, 810):
        g.rod([(W - 175, FLOOR, z), (W - 175, 2300, z), (W - 200, 2420, z), (W - 260, 2560, z)], 17, "grip", "hull", 12)
        g.lathe([(FLOOR, 44), (FLOOR + 10, 42), (FLOOR + 22, 24)], axis="y", at=(W - 175, 0, z), seg=20, finish="alloy", part="hull")
        g.box(W - 175, 1420, z, 46, 104, 44, 16, "red", "hull")
        g.lathe([(0, 13), (6, 12), (8, 6), (8.5, 1)], axis="x", at=(W - 154, 1436, z), seg=16, finish="cream", part="hull")
    # Light panels in the ceiling, with a frame.
    for x in (-330, 330):
        g.along(rounded(170, 34, 14, x, 2706, 4), -1760, 1760, 10, "alloy", "hull")
        g.along(rounded(134, 20, 9, x, 2694, 4), -1730, 1730, 8, "light", "hull")
    # Air ducts in the corners of the ceiling.
    for x in (-780, 780):
        g.along(rounded(170, 80, 36, x, 2600, 6), -1980, 1980, 30, "lining", "hull")
        for z in range(-1700, 1701, 340):
            g.lathe([(0, 34), (6, 33), (9, 27), (4, 24), (3, 1)], axis="y", at=(x * .985, 2558, z), seg=18, finish="trim", part="hull").data.transform(
                Matrix.Translation((x * .985, 2558, z)) @ Matrix.Rotation(math.pi, 4, "X") @ Matrix.Translation((-x * .985, -2558, -z)))


def seat(g, x, end):
    """A shell with a cushion and a padded back, all of it rounded."""
    turn = Matrix.Diagonal((1, 1, end, 1))
    obs = [
        g.loft([(1945, 640, 235, 24, 3.2), (1965, 640, 262, 40, 3.4), (2100, 632, 272, 46, 3.6), (2300, 622, 270, 44, 3.6), (2370, 620, 255, 34, 3.2)], "shell", "hull", 36),
        g.loft([(1962, 690, 214, 14, 3), (1985, 698, 236, 34, 3.2), (2120, 690, 242, 38, 3.4), (2300, 678, 236, 34, 3.2)], "cloth", "hull", 36),
        ]
    back = g.loft([(-262, 0, 236, 22, 3), (-230, 0, 262, 34, 3.4), (0, 4, 268, 38, 3.6), (190, 10, 252, 34, 3.2), (250, 16, 214, 26, 2.8), (274, 20, 150, 14, 2.4)], "shell", "hull", 36)
    pad = g.loft([(-215, -26, 206, 16, 3), (-190, -30, 232, 28, 3.2), (0, -24, 236, 30, 3.4), (170, -16, 220, 27, 3), (222, -8, 176, 16, 2.6)], "cloth", "hull", 36)
    # Local z runs up the back, local y to the rear.
    up = Matrix.Translation((0, 960, 2322)) @ Matrix.Rotation(math.radians(5), 4, "X") @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    for ob in (back, pad):
        ob.data.transform(up)
        ob.data.flip_normals()
        obs.append(ob)
    for ob in obs:
        ob.data.transform(Matrix.Translation((x, 0, 0)) @ turn)
        if end < 0:
            ob.data.flip_normals()


def leaf(g):
    """One door. Origin: the middle of the leaf, on the skin of the closed bus. It follows the lean of the wall."""
    lean = lambda y: -np.interp(np.asarray(y, float), HEIGHTS, LEAN)
    outline = rounded(712, 2036, 46, 0, 1322, 6)
    panes = [rounded(560, 1080, 80, 0, 1715, 7), rounded(560, 330, 70, 0, 900, 7)]
    q, tris, _ = flat_mesh((-356, 356, 304, 2340), panes, (), 74.)
    # Round the outer corners by pulling points onto the outline.
    slope = np.gradient(lean(HEIGHTS), HEIGHTS)
    for x, turn in ((14, 1), (-20, -1)):
        p = np.c_[lean(q[:, 1]) + x, q[:, 1], q[:, 0]]
        n = np.c_[np.ones(len(q)), -np.interp(q[:, 1], HEIGHTS, slope), np.zeros(len(q))] * turn
        g.raw("door", "ochre" if turn > 0 else "shell", p, n, tris)

    def frame(poly, r, slot, x=-3.):
        path = split(list(poly), 60.)
        g.rod([(float(lean(b)) + x, b, a) for a, b in path + path[:1]], r, slot, "door", 10)
    frame(rounded(704, 2028, 10, 0, 1322, 4), 19, "rubber")
    for pane in panes:
        path = np.array(split(list(pane), 60.))
        a, b = (np.c_[lean(path[:, 1]) + x, path[:, 1], path[:, 0]] for x in (14, -20))
        toward = np.c_[np.zeros(len(path)), path.mean(0)[1] - path[:, 1], path.mean(0)[0] - path[:, 0]]
        g.grid("door", "rubber", [a, b], [toward, toward], True)
        frame(pane, 17, "rubber", 8)
        # Glass left in the corners.
        mid = path.mean(0)
        for k in range(0, len(path) - 3, 3):
            a, b = path[k], path[k + 2]
            low = a[1] < path[:, 1].min() + 90
            if rng.random() > (.7 if low else .12):
                continue
            tip = (a + b) / 2 + (mid - (a + b) / 2) / np.linalg.norm(mid - (a + b) / 2) * rng.uniform(30, 100)
            tri = np.array([a, b, tip])
            for x, turn in ((-2, 1), (-2.6, -1)):
                g.raw("door", "glass", np.c_[lean(tri[:, 1]) + x, tri[:, 1], tri[:, 0]], [(turn, 0, 0)] * 3, [(0, 1, 2)])
    # Handrail inside.
    y = 1085
    g.rod([(-20, y, -230), (-62, y, -230), (-70, y, -215), (-70, y, 215), (-62, y, 230), (-20, y, 230)], 11, "grip", "door", 9)


def wheel(g):
    """Axis along y, the outer face at +y."""
    part = "wheel"
    tread = [(-96, 226), (-104, 300), (-98, 338), (-84, 354), (-62, 360)]
    for y in (-40, -8, 24, 56):
        tread += [(y - 6, 360), (y - 5, 351), (y + 5, 351), (y + 6, 360)]
    tread += [(74, 360), (92, 352), (103, 336), (108, 300), (104, 262), (98, 240), (92, 226), (40, 226)]
    g.lathe(tread, axis="y", seg=48, finish="rubber", part=part)
    g.lathe([(30, 232), (98, 230), (102, 222), (96, 212), (74, 206), (58, 190), (52, 160), (58, 128), (78, 108), (84, 92), (84, 1)], axis="y", seg=48, finish="alloy", part=part)
    g.lathe([(80, 74), (112, 70), (126, 60), (130, 44), (130.5, 1)], axis="y", seg=30, finish="steel", part=part)
    for k in range(10):
        a = k * math.pi / 5
        g.lathe([(78, 13), (100, 13), (104, 9), (105, 1)], axis="y", at=(95 * math.cos(a), 0, 95 * math.sin(a)), seg=6, finish="steel", part=part)
        ob = g.lathe([(-2, 21), (2.5, 21), (3, 1)], axis="y", seg=16, finish="trim", part=part)
        b = a + math.pi / 10
        ob.data.transform(Matrix.Translation((172 * math.cos(b), 54, 172 * math.sin(b))))
    g.rod([(196 * math.cos(1.1), 70, 196 * math.sin(1.1)), (188 * math.cos(1.1), 112, 188 * math.sin(1.1))], 5, "trim", part, 6)
    g.lathe([(-90, 224), (-60, 215), (-58, 1)], axis="y", seg=32, finish="steel", part=part)


def ramp(g):
    """Origin: the middle of the plate, 880 by 1360."""
    g.along(rounded(880, 34, 14, 0, 6, 4), -680, 680, 8, "steel", "ramp")
    for x in range(-390, 391, 60):
        g.box(x, 24, 0, 16, 6, 1210, 2.6, "alloy", "ramp")
    for z in (-1, 1):
        g.along(rounded(870, 34, 14, 0, 22, 4), z * 650 - 24, z * 650 + 24, 12, "grip", "ramp")
    g.rod([(-440, 6, -676), (-440, 6, 676)], 20, "trim", "ramp", 12)


def stop(g):
    """A bus stop: origin at the foot of the pole. The faces for the writing stand at z = -50 and z = 50."""
    p = "stop"
    g.lathe([(0, 210), (22, 208), (40, 190), (52, 120), (70, 74), (110, 56), (128, 46)], axis="y", seg=40, finish="steel", part=p)
    for k in range(6):
        a = k * math.pi / 3
        g.lathe([(30, 14), (52, 14), (58, 9), (59, 1)], axis="y", at=(158 * math.cos(a), 0, 158 * math.sin(a)), seg=8, finish="alloy", part=p)
    g.lathe([(100, 38), (2630, 38), (2650, 46), (2662, 46)], axis="y", seg=28, finish="alloy", part=p)
    # The flag, the live display and the timetable case, each in a rounded frame.
    for y, w, h, r, frame, face in ((2350, 740, 540, 120, "alloy", "ochre"), (1920, 740, 250, 70, "alloy", "trim"), (1360, 430, 570, 60, "alloy", "cream")):
        g.along(rounded(w, h, r, 0, y, 8), -46, 46, 16, frame, p)
        for s in (-1, 1):
            g.along(rounded(w - 44, h - 44, r - 20, 0, y, 8), *sorted((s * 40, s * 50)), 2.5, face, p)
    for y in (1700, 2060):
        g.lathe([(y - 26, 46), (y - 20, 50), (y + 20, 50), (y + 26, 46)], axis="y", seg=28, finish="trim", part=p)
    g.lathe([(2660, 92), (2668, 98), (2700, 96), (2722, 80), (2734, 50), (2737, 1)], axis="y", seg=28, finish="light", part="beacon")


def soften(ob):
    mesh = ob.data
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(40))
    mod = ob.modifiers.new("n", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    mod.weight = 80
    tri = ob.modifiers.new("t", "TRIANGULATE")
    tri.keep_custom_normals = True
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    index = np.empty(len(mesh.loops), int)
    mesh.loops.foreach_get("vertex_index", index)
    p = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", p)
    n = np.empty(len(mesh.loops) * 3)
    mesh.corner_normals.foreach_get("vector", n)
    return p.reshape(-1, 3)[index], n.reshape(-1, 3), np.arange(len(index)).reshape(-1, 3)


def openness(p, n, tris):
    """How much of the light around each corner is not blocked within 70 cm."""
    ways = np.random.default_rng(3).normal(size=(48, 3))
    ways /= np.linalg.norm(ways, axis=1, keepdims=True)
    tree = BVHTree.FromPolygons(p.tolist(), tris.tolist())
    cos = n @ ways.T
    vectors = [Vector(w) for w in ways]
    out = np.empty(len(p))
    for i in range(len(p)):
        at = Vector(p[i] + n[i] * 18)
        free = total = 0.
        for k in np.nonzero(cos[i] > .1)[0]:
            hit = tree.ray_cast(at, vectors[k], 700)[3]
            total += cos[i, k]
            free += cos[i, k] * (1 if hit is None else (hit / 700) ** .7)
        out[i] = free / max(total, 1e-6)
    return out


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g = Bus()
    for make in (shell, outside, cabin, leaf, wheel, ramp, stop):
        make(g)
    loose = {}
    for part, slot, p, n, tris in g.skins:
        loose.setdefault(part, []).append((p, n, slot, tris))
    for ob in g.solids:
        p, n, tris = soften(ob)
        loose.setdefault(ob["part"], []).append((p, n, ob["finish"], tris))
    parts = {}
    for name, pieces in loose.items():
        base, P, N, S, T = 0, [], [], [], []
        for p, n, slot, tris in pieces:
            P.append(p)
            N.append(n)
            S.append(np.full(len(p), SLOTS.index(slot)))
            T.append(tris + base)
            base += len(p)
        P, N, S, T = np.concatenate(P), np.concatenate(N), np.concatenate(S), np.concatenate(T)
        # Share the corners that are the same.
        key = np.c_[np.round(P * 8), np.round(N * 60), S].astype(int)
        _, first, same = np.unique(key, axis=0, return_index=True, return_inverse=True)
        T = same.reshape(-1)[T]
        T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 2] != T[:, 0])]
        used, T = np.unique(T, return_inverse=True)
        first, T = first[used], T.reshape(-1, 3)
        parts[name] = (P[first], N[first], S[first], openness(P[first], N[first], T), T)
        print(name, len(first), "corners", len(T), "triangles", P.min(0).round(), P.max(0).round(), flush=True)
    return parts


def write(parts):
    data = struct.pack("<i", len(parts))
    for name, (p, n, slot, shade, tris) in parts.items():
        data += struct.pack("B", len(name)) + name.encode() + struct.pack("<ii", len(p), tris.size)
        data += np.round(p * 8).astype("<i2").tobytes() + np.round(n * 127).astype("i1").tobytes()
        data += slot.astype("u1").tobytes() + np.round(np.clip(shade, 0, 1) * 255).astype("u1").tobytes()
        data += tris.astype("<u4").tobytes()
    OUT.write_bytes(data)
    write_meta(str(OUT), str(ROOT / "Game"))
    print("bytes", len(data))


if __name__ == "__main__":
    write(build())
