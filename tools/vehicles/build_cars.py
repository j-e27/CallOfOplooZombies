#!/usr/bin/env python3
"""Models the abandoned hatchback and van and writes them for World/VillageLook.cs.

Run with a Python that has Blender's bpy module. Metres, x to the side, y up, z to the nose.
The body is one lofted skin. Windows, lamps, door seams and wheel arches are cut into it.
"""
import math
import pathlib
import struct

import bpy  # first: it makes bmesh and mathutils available
import bmesh
import numpy as np
from mathutils import Vector

OUT = pathlib.Path(__file__).resolve().parents[2] / "Game/Assets/Oploo/Resources/Vehicles"
# The order matches the slots in World/VillageLook.cs.
PAINT, GLASS, TRIM, RUBBER, CHROME, LAMP, TAIL, PLATE = range(8)


def curve(points, soft=.035):
    """A polyline through (z, value) points with rounded corners."""
    z, v = np.array(sorted(points), float).T
    t = np.linspace(-2.6, 2.6, 2081)
    y = np.interp(t, z, v)
    k = np.exp(-.5 * (np.arange(-120, 121) * (t[1] - t[0]) / soft) ** 2)
    y = np.convolve(np.pad(y, 120, "edge"), k / k.sum(), "valid")
    return lambda x: np.interp(x, t, y)


CAR = dict(
    length=2.2, axles=(1.33, -1.30), wheel=.315, arch=.372,
    top=curve([(2.2, .73), (1.9, .83), (1.02, .955), (.20, 1.41), (-.25, 1.475), (-1.05, 1.455), (-1.62, 1.36), (-2.04, .98), (-2.2, .93)]),
    belt=curve([(2.2, .66), (1.8, .775), (1.0, .885), (0, .915), (-1.4, .945), (-2.2, .90)]),
    roof=curve([(2.2, .70), (1.1, .78), (.95, .75), (.15, .565), (-1.2, .555), (-1.75, .57), (-2.05, .72), (-2.2, .74)], .06),
    wide=curve([(2.2, .84), (1.7, .895), (.9, .925), (-1.0, .93), (-1.8, .905), (-2.2, .84)], .1),
    sill=curve([(2.2, .25), (1.8, .19), (-1.8, .20), (-2.2, .30)], .06),
)
VAN = dict(
    length=2.2, axles=(1.42, -1.32), wheel=.335, arch=.392,
    top=curve([(2.2, .83), (1.95, .985), (1.42, 1.13), (.72, 1.92), (.35, 2.08), (-.3, 2.13), (-1.9, 2.11), (-2.1, 2.03), (-2.2, 1.93)]),
    belt=curve([(2.2, .75), (1.8, .90), (1.3, 1.04), (.6, 1.09), (-2.2, 1.09)]),
    roof=curve([(2.2, .74), (1.5, .83), (1.3, .82), (.65, .735), (0, .745), (-2.0, .745), (-2.2, .72)], .06),
    wide=curve([(2.2, .86), (1.7, .92), (.9, .95), (-1.8, .95), (-2.2, .925)], .1),
    sill=curve([(2.2, .27), (1.8, .23), (-1.8, .25), (-2.2, .30)], .06),
)


def skin(spec):
    """The closed body as a fine grid: stations along the car, points around it."""
    L = spec["length"]
    zs = np.concatenate([np.linspace(-L, -L + .3, 10)[:-1], np.linspace(-L + .3, L - .3, 66), np.linspace(L - .3, L, 10)[1:]])

    def half(z):
        w, y0, yb, yt, r = (float(spec[k](z)) for k in ("wide", "sill", "belt", "top", "roof"))
        yt = max(yt, yb + .02)
        pts = []
        # Side: rolled sill, full waist, a crease under the belt line.
        for t in np.linspace(0, 1, 13):
            y = y0 + (yb - y0) * t
            x = w - .085 * (1 - t) ** 3.2 - .012 * math.exp(-((t - .60) / .05) ** 2) - .035 * max(0, t - .72) ** 1.5 / .28 ** 1.5
            pts.append((x, y))
        # Glasshouse, leaning inwards with a slight curve.
        x0 = pts[-1][0]
        edge = yt - min(.055, (yt - yb) * .5)
        for t in np.linspace(0, 1, 9)[1:]:
            pts.append((x0 + (r - x0) * t + .022 * math.sin(math.pi * t) * min(1, (yt - yb) / .3), yb + (edge - yb) * t))
        # Rounded cant rail and a crowned roof.
        for t in np.linspace(0, 1, 6)[1:]:
            a = t * math.pi / 2
            pts.append((r - .07 * (1 - math.cos(a)), edge + (yt - edge) * math.sin(a)))
        for t in np.linspace(0, 1, 7)[1:]:
            pts.append(((r - .07) * (1 - t), yt + .022 * math.sin(t * math.pi / 2)))
        return np.array(pts)

    H = np.array([half(z) for z in zs])
    S, n = H.shape[:2]
    ring = np.concatenate([H, H[:, -2::-1] * (-1, 1)], 1)
    n = ring.shape[1]
    P = np.concatenate([np.stack([ring[..., 0], ring[..., 1], np.repeat(zs[:, None], n, 1)], -1).reshape(-1, 3)])
    faces = [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(S - 1) for j in range(n - 1)]
    verts = [P]
    count = len(P)
    # Nose and tail: rows between the two matching sides of the last ring.
    for i, flip in ((0, True), (S - 1, False)):
        m = (n - 1) // 2
        rows = [[i * n + j for j in range(n)]]
        base = ring[i]
        cols = 18
        grid = {}
        for a in range(m):
            left, right = base[a], base[n - 1 - a]
            for c in range(cols + 1):
                if c == 0:
                    grid[a, c] = i * n + a
                elif c == cols:
                    grid[a, c] = i * n + n - 1 - a
                else:
                    q = left + (right - left) * c / cols
                    verts.append(np.array([[q[0], q[1], zs[i]]]))
                    grid[a, c] = count
                    count += 1
        for a in range(m - 1):
            for c in range(cols):
                f = (grid[a, c], grid[a, c + 1], grid[a + 1, c + 1], grid[a + 1, c])
                faces.append(f if flip else f[::-1])
        top = [i * n + a for a in range(m - 1, n - m + 1)]
        f = [grid[m - 1, c] for c in range(cols + 1)] + top[::-1][1:-1]
        faces.append(tuple(f) if flip else tuple(f[::-1]))
    P = np.concatenate(verts)
    # Curve both ends: rounded in plan, bumpers forward, bonnet and hatch edges set back.
    for sign in (1, -1):
        e = np.clip((P[:, 2] * sign - (L - .55)) / .55, 0, 1)
        e = e * e * (3 - 2 * e)
        side = np.abs(P[:, 0]) / .9
        lean = np.interp(P[:, 1], [.2, .30, .42, .56, .62, .78, .95, 1.3, 2.2], [-.09, -.02, .015, .01, -.035, -.055, -.09, -.13, -.24])
        P[:, 2] += sign * e * (lean - .15 * side ** 2.6)
    return P, faces


def smooth(P, faces):
    """Area weighted normals. Corners of the panels are round enough to shade as one skin."""
    N = np.zeros_like(P)
    for f in faces:
        q = P[list(f)]
        c = np.cross(q - q[0], np.roll(q, -1, 0) - q[0]).sum(0)
        N[list(f)] += c
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)


class Body:
    def __init__(self, spec):
        P, faces = skin(spec)
        N = smooth(P, faces)
        rng = np.random.default_rng(4)
        # Years of knocks: millimetres only, enough to break up the reflections.
        wave = sum(a * np.sin(P @ rng.normal(0, f, 3) + rng.uniform(0, 6)) for a, f in ((.0016, 4), (.0012, 7), (.0007, 13)))
        P = P + N * wave[:, None]
        N = smooth(P, faces)
        self.bm = bm = bmesh.new()
        self.normal = bm.verts.layers.float_vector.new("n")
        vs = []
        for p, n in zip(P, N):
            v = bm.verts.new(p)
            v[self.normal] = n
            vs.append(v)
        for f in faces:
            bm.faces.new([vs[i] for i in f])
        bm.normal_update()

    def cut(self, poly, axes, keep, slot, sink=0.):
        """Cuts a convex outline, seen along the third axis, out of the faces that `keep` accepts."""
        bm = self.bm
        a, b = axes
        poly = np.array(poly, float)
        area = np.sum(poly[:, 0] * np.roll(poly[:, 1], -1) - np.roll(poly[:, 0], -1) * poly[:, 1])
        if area < 0:
            poly = poly[::-1]
        lo, hi = poly.min(0) - .02, poly.max(0) + .02
        inside = []
        for f in bm.faces:
            q = np.array([(v.co[a], v.co[b]) for v in f.verts])
            if (q.max(0) >= lo).all() and (q.min(0) <= hi).all() and keep(f.calc_center_median(), f.normal):
                inside.append(f)
        for i in range(len(poly)):
            p, q = poly[i], poly[(i + 1) % len(poly)]
            d = q - p
            out = Vector((0, 0, 0))
            out[a], out[b] = d[1], -d[0]
            out.normalize()
            at = Vector((0, 0, 0))
            at[a], at[b] = p
            geom = list({x for f in inside for x in (f, *f.edges, *f.verts)})
            done = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=at, plane_no=out)
            faces = {x for x in done["geom"] if isinstance(x, bmesh.types.BMFace)} | {f for f in inside if f.is_valid}
            inside = [f for f in faces if (f.calc_center_median() - at).dot(out) < 0]
        for f in inside:
            f.material_index = slot
        self.push(inside, sink)
        return inside

    def push(self, faces, sink):
        if not sink:
            return
        for v in {v for f in faces for v in f.verts}:
            v.co -= v[self.normal] * sink

    def remove(self, faces):
        bmesh.ops.delete(self.bm, geom=faces, context="FACES")


def shrink(poly, by):
    """Moves every side of a convex outline inwards."""
    poly = np.array(poly, float)
    area = np.sum(poly[:, 0] * np.roll(poly[:, 1], -1) - np.roll(poly[:, 0], -1) * poly[:, 1])
    if area < 0:
        poly = poly[::-1]
    out = []
    n = len(poly)
    for i in range(n):
        p0, p1, p2 = poly[i - 1], poly[i], poly[(i + 1) % n]
        d1, d2 = (p1 - p0) / np.linalg.norm(p1 - p0), (p2 - p1) / np.linalg.norm(p2 - p1)
        n1, n2 = np.array([-d1[1], d1[0]]), np.array([-d2[1], d2[0]])
        out.append(np.linalg.solve(np.array([n1, n2]), [n1 @ p1 + by, n2 @ p1 + by]) if abs(d1[0] * d2[1] - d1[1] * d2[0]) > 1e-3 else p1 + n1 * by)
    return np.array(out)


def rounded(poly, r=.045, steps=4):
    """Rounds the corners of a convex outline."""
    poly = np.array(poly, float)
    out = []
    n = len(poly)
    for i in range(n):
        p0, p1, p2 = poly[i - 1], poly[i], poly[(i + 1) % n]
        a, b = p0 - p1, p2 - p1
        k = min(r, np.linalg.norm(a) * .45, np.linalg.norm(b) * .45)
        a, b = p1 + a / np.linalg.norm(a) * k, p1 + b / np.linalg.norm(b) * k
        for t in np.linspace(0, 1, steps + 1):
            out.append((1 - t) ** 2 * a + 2 * t * (1 - t) * p1 + t * t * b)
    return np.array(out)


class Extra:
    """Loose parts: position, normal and slot of each triangle corner."""

    def __init__(self):
        self.tris = [[] for _ in range(8)]

    def quad(self, slot, p, n=None):
        p = [np.array(x, float) for x in p]
        if n is None:
            c = np.cross(p[1] - p[0], p[2] - p[0])
            n = [c / np.linalg.norm(c)] * 4
        self.tris[slot] += [((p[0], n[0]), (p[1], n[1]), (p[2], n[2])), ((p[0], n[0]), (p[2], n[2]), (p[3], n[3]))]

    def loft(self, slot, rings, normals=None, closed=True):
        """A smooth skin over rings with equal numbers of points."""
        R = np.array(rings, float)
        s, n = R.shape[:2]
        du = np.gradient(R, axis=0)
        dv = (np.roll(R, -1, 1) - np.roll(R, 1, 1)) if closed else np.gradient(R, axis=1)
        N = np.cross(dv, du)
        N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
        for i in range(s - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n
                self.quad(slot, (R[i, j], R[i, k], R[i + 1, k], R[i + 1, j]), (N[i, j], N[i, k], N[i + 1, k], N[i + 1, j]))

    def box(self, slot, c, size, turn=None, bevel=.18):
        """A box with rounded edges, as a squashed superellipsoid."""
        size = np.array(size, float) / 2
        turn = np.eye(3) if turn is None else np.array(turn)
        rows = []
        for a in np.linspace(-math.pi / 2, math.pi / 2, 7):
            row = []
            for b in np.linspace(0, 2 * math.pi, 12, endpoint=False):
                q = np.array([math.cos(a) * math.cos(b), math.sin(a), math.cos(a) * math.sin(b)])
                q = np.sign(q) * np.abs(q) ** (bevel * 1.6)
                row.append(turn @ (q * size) + c)
            rows.append(row[::-1])
        self.loft(slot, rows)

    def wheel(self, centre, side, r):
        """Tyre, alloy rim with five spokes, disc and nuts. `side` is the outward direction."""
        c = np.array(centre, float)
        n = 30
        ang = np.linspace(0, 2 * math.pi, n, endpoint=False)
        ring = lambda rad, x: [c + (side * x, rad * math.sin(t), rad * math.cos(t)) for t in ang]
        order = (lambda q: q) if side < 0 else (lambda q: [row[::-1] for row in q])
        rim = r * .665
        tyre = [(rim, -.085), (r * .87, -.10), (r * .97, -.088), (r, -.065), (r, -.022), (r * .985, -.018), (r * .985, -.010), (r, -.006), (r, .030), (r * .985, .034),
                (r * .985, .042), (r, .046), (r, .066), (r * .97, .088), (r * .87, .102), (r * .76, .10), (rim, .083)]
        self.loft(RUBBER, order([ring(a, b) for a, b in tyre]))
        self.loft(CHROME, order([ring(a, b) for a, b in ((rim, .083), (rim * .975, .086), (rim * .945, .078), (rim * .93, .045), (rim * .91, -.03))]))
        self.loft(TRIM, order([ring(a, b) for a, b in ((rim * .91, -.03), (.002, -.03))]))
        self.loft(CHROME, order([ring(a, b) for a, b in ((.075, -.03), (.075, .046), (.066, .060), (.036, .064), (.034, .058), (.001, .058))]))
        for k in range(5):
            a = k * 2 * math.pi / 5 + .3
            rows = []
            for t in np.linspace(0, 1, 6):
                rad = .05 + (rim * .945 - .05) * t
                half = .030 - .010 * t + .012 * max(0, t - .75) / .25
                face = .058 + .012 * t
                row = []
                for u, x in ((-1, -.02), (-1, face - .012), (-.7, face), (.7, face), (1, face - .012), (1, -.02)):
                    y, z = rad * math.sin(a) + u * half * math.cos(a), rad * math.cos(a) - u * half * math.sin(a)
                    row.append(c + (side * x, y, z))
                rows.append(row)
            rows = rows if side > 0 else [q[::-1] for q in rows]
            self.loft(CHROME, rows, closed=False)
            b = a + math.pi / 5
            self.box(TRIM, c + (side * .056, .054 * math.sin(b), .054 * math.cos(b)), (.02, .017, .017))


def finish(spec, body, extra, name):
    """Joins the cut skin and the loose parts, and writes positions and normals per slot."""
    L = spec["length"]
    r = spec["wheel"]
    dark = lambda c, n: abs(n.x) > .3 and c.y < .95
    for z in spec["axles"]:
        circle = lambda rad: [(z + rad * math.cos(t), r + .012 + rad * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 30, endpoint=False)]
        for s in (1, -1):
            on = lambda c, n, s=s: c.x * s > .5 and dark(c, n)
            body.cut(circle(spec["arch"] + .028), (2, 1), on, PAINT, -.010)
            body.remove(body.cut(circle(spec["arch"]), (2, 1), on, TRIM))
            # Wheel housing.
            t = np.linspace(-.05, math.pi + .05, 22)
            row = lambda x, rad: [(s * x, r + .012 + rad * math.sin(a), z + rad * math.cos(a)) for a in t]
            rows = [row(float(spec["wide"](z)) - .012, spec["arch"] + .004), row(.60, spec["arch"] + .02), row(.58, .02)]
            extra.loft(TRIM, rows if s < 0 else [q[::-1] for q in rows], closed=False)
            extra.wheel((s * (float(spec["wide"](z)) - .125), r, z), s, r)
    low = .24
    extra.quad(TRIM, ((-.78, low, -L + .5), (.78, low, -L + .5), (.78, low, L - .5), (-.78, low, L - .5)))

    bm = body.bm
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
    for f in bm.faces:
        a, b, c = (v.co for v in f.verts)
        if (b - a).cross(c - a).length < 1e-8:
            continue
        g = (b - a).cross(c - a).normalized()
        tri = []
        for v in f.verts:
            n = Vector(v[body.normal]).normalized()
            # Steps between a panel and its seam keep their own direction.
            if n.dot(g) < .80:
                n = (n * .25 + g).normalized()
            tri.append((np.array(v.co), np.array(n)))
        extra.tris[f.material_index].append(tuple(tri))
    bm.free()

    P, N, counts, index = [], [], [], []
    for slot in extra.tris:
        seen = {}
        ids = []
        for tri in slot:
            for p, n in tri:
                key = tuple(np.round(p * 5000).astype(int)) + tuple(np.round(np.array(n) * 60).astype(int))
                if key not in seen:
                    seen[key] = len(P)
                    P.append(p)
                    N.append(n)
                ids.append(seen[key])
        counts.append(len(ids))
        index += ids
    P, N, index = np.array(P, "<f4"), np.array(N, "<f4"), np.array(index, "<u4")
    write(name, P, N, index, counts)
    write(name + "_far", *simple(P, index, counts))
    return P, N, index, counts


def write(name, P, N, index, counts):
    OUT.mkdir(parents=True, exist_ok=True)
    data = struct.pack("<iii8i", 1, len(P), len(index), *counts)
    data += np.round(P * 8000).astype("<i2").tobytes()
    data += np.round(N * 127).astype("i1").tobytes() + index.astype("<u2" if len(P) < 65536 else "<u4").tobytes()
    (OUT / f"{name}.bytes").write_bytes(data)
    print(name, "corners", len(P), "triangles", len(index) // 3, "size", P.min(0).round(3), P.max(0).round(3), "bytes", len(data))


def simple(P, index, counts, triangles=4500):
    """The same car with far fewer triangles, for the distance and for its shadow."""
    slot = np.repeat(np.arange(len(counts)), np.array(counts) // 3)
    # Join the corners first. Merging in Blender never ends on the van.
    _, first, same = np.unique(np.round(P / .003).astype(int), axis=0, return_index=True, return_inverse=True)
    faces = same.reshape(-1)[index.reshape(-1, 3)]
    solid = (faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 2] != faces[:, 0])
    faces, slot = faces[solid], slot[solid]
    mesh = bpy.data.meshes.new("far")
    mesh.from_pydata(P[first].tolist(), [], faces.tolist())
    for _ in counts:
        mesh.materials.append(bpy.data.materials.new("slot"))
    mesh.polygons.foreach_set("material_index", slot)
    ob = bpy.data.objects.new("far", mesh)
    bpy.context.scene.collection.objects.link(ob)
    mesh.validate()
    mod = ob.modifiers.new("fewer", "DECIMATE")
    mod.ratio = triangles / len(mesh.polygons)
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(40))
    mesh.calc_loop_triangles()
    P, N, counts, index, normals = [], [], [], [], mesh.corner_normals
    for s in range(len(mesh.materials)):
        seen, start = {}, len(index)
        for tri in mesh.loop_triangles:
            if tri.material_index != s:
                continue
            for corner in tri.loops:
                at, n = mesh.vertices[mesh.loops[corner].vertex_index].co, normals[corner].vector
                key = tuple(round(c * 5000) for c in at) + tuple(round(c * 60) for c in n)
                if key not in seen:
                    seen[key] = len(P)
                    P.append(tuple(at))
                    N.append(tuple(n))
                index.append(seen[key])
        counts.append(len(index) - start)
    return np.array(P, "<f4"), np.array(N, "<f4"), np.array(index, "<u4"), counts


def seam(body, points, on, axes, width=.007):
    """A panel gap along a polyline."""
    for p, q in zip(points[:-1], points[1:]):
        p, q = np.array(p, float), np.array(q, float)
        d = (q - p) / np.linalg.norm(q - p)
        n = np.array([-d[1], d[0]]) * width / 2
        body.cut([p - n - d * .002, q - n + d * .002, q + n + d * .002, p + n - d * .002], axes, on, RUBBER, .009)


def window(body, poly, on, axes, r=.05):
    body.cut(rounded(poly, r + .02), axes, on, TRIM, .003)
    body.cut(rounded(shrink(poly, .018), r), axes, on, GLASS, .007)


def mirror(poly):
    return [(-x, y) for x, y in poly]


def fittings(spec, body, extra, van):
    side = lambda s: (lambda c, n: c.x * s > .3 and n.x * s > .35)
    front = lambda c, n: c.z > 1.7 and n.z > .12
    back = lambda c, n: c.z < -1.6 and n.z < -.12
    ZY, XY, XZ = (2, 1), (0, 1), (0, 2)
    for s in (1, -1):
        on = side(s)
        w = lambda z: float(spec["wide"](z)) * s
        if van:
            window(body, [(1.20, 1.12), (.66, 1.76), (.28, 1.80), (.26, 1.12)], on, ZY)
            seam(body, [(1.03, .42), (1.18, .60), (1.24, 1.06), (.62, 1.88), (.20, 1.94), (.20, .32), (.98, .32), (1.03, .42)], on, ZY)
            if s < 0:
                seam(body, [(.14, .32), (.14, 1.92), (-1.02, 1.92), (-1.02, .32), (.14, .32)], on, ZY)
                body.cut([(-1.02, 1.06), (-1.98, 1.06), (-1.98, 1.085), (-1.02, 1.085)], ZY, on, TRIM, .006)
            for a, b in (((.02, 1.18), (-.92, 1.78)), ((-1.12, 1.18), (-1.96, 1.78))):
                # Pressed panels where a bus would have windows.
                (z0, y0), (z1, y1) = a, b
                poly = rounded([(z0, y0), (z0, y1), (z1, y1), (z1, y0)], .06)
                body.cut(poly, ZY, on, PAINT, .003)
                body.cut(shrink(poly, .02), ZY, on, PAINT, .009)
            body.cut([(1.9, .50), (-2.0, .50), (-2.0, .59), (1.9, .59)], ZY, on, TRIM, -.010)
            grips, mirror_at, tail_y = ((.34, .98), (.02 if s < 0 else 9, .98)), (.98, 1.20), (.82, 1.28)
        else:
            window(body, [(.80, .955), (.20, 1.325), (-.12, 1.385), (-.14, .955)], on, ZY, .035)
            window(body, [(-.215, .955), (-.20, 1.39), (-.72, 1.385), (-1.06, 1.30), (-1.04, .965)], on, ZY, .035)
            window(body, [(-1.12, 1.00), (-1.13, 1.285), (-1.30, 1.23), (-1.50, 1.04)], on, ZY, .03)
            seam(body, [(.86, .34), (.92, .60), (.90, .93)], on, ZY)
            seam(body, [(.86, .34), (.80, .29), (-.80, .29), (-.90, .60), (-1.085, .80), (-1.085, 1.33)], on, ZY)
            seam(body, [(-.178, .29), (-.178, .95), (-.165, 1.42)], on, ZY)
            body.cut([(1.0, .50), (-.95, .50), (-.95, .545), (1.0, .545)], ZY, on, TRIM, -.008)
            grips, mirror_at, tail_y = ((-.02, .845), (-.90, .86)), (.70, .955), (.70, .915)
        for z, y in grips:
            if z > 5:
                continue
            x = max((v.co.x * s for v in body.bm.verts if abs(v.co.z - z) < .06 and abs(v.co.y - y) < .05), default=.9) * s
            extra.box(TRIM if van else PAINT, (x + .012 * s, y, z), (.026, .026, .17), bevel=.3)
            extra.box(RUBBER, (x + .001 * s, y - .004, z), (.012, .055, .13), bevel=.3)
        z, y = mirror_at
        x = float(spec["wide"](z)) * s - .06 * s
        if van:
            extra.box(TRIM, (x + .15 * s, y + .10, z), (.17, .27, .10), bevel=.4)
            extra.box(CHROME, (x + .15 * s, y + .10, z - .051), (.14, .23, .012), bevel=.3)
        else:
            extra.box(PAINT, (x + .13 * s, y + .055, z), (.19, .125, .10), bevel=.45)
            extra.box(CHROME, (x + .13 * s, y + .055, z - .049), (.155, .095, .014), bevel=.3)
        extra.box(TRIM, (x + .035 * s, y + .015, z), (.10, .035, .06), bevel=.4)
        # Lamps wrap around the corners.
        lamp = [(.48, .60), (.78, .585), (.95, .64), (.95, .745), (.55, .69)] if not van else [(.50, .64), (.95, .64), (.95, .86), (.55, .80)]
        tail = [(.60, tail_y[0]), (.96, tail_y[0]), (.96, tail_y[1]), (.68, tail_y[1])] if not van else [(.80, .82), (.99, .82), (.99, 1.28), (.80, 1.28)]
        for poly, where, slot in ((lamp, front, LAMP), (tail, back, TAIL)):
            poly = poly if s > 0 else mirror(poly)
            on2 = lambda c, n, where=where: where(c, n) or (abs(c.z) > 1.82 and c.z * (1 if where is front else -1) > 0 and n.x * c.x > 0)
            body.cut(rounded(poly, .03), XY, on2, TRIM, .004)
            body.cut(rounded(shrink(poly, .012), .025), XY, on2, slot, -.002)
        fog = [(.56, .33), (.74, .335), (.74, .405), (.56, .405)]
        body.cut(rounded(fog if s > 0 else mirror(fog), .03), XY, front, LAMP, .012)
        # Wiper.
        bottom, top = ((1.02, .955), (.42, 1.29)) if not van else ((1.44, 1.13), (.86, 1.76))
        a = np.array([(.30 if s > 0 else -.42), bottom[1] + .045, bottom[0]])
        b = np.array([(.30 if s > 0 else -.42) - .46, bottom[1] + .10, bottom[0] - .06])
        extra.box(RUBBER, (a + b) / 2, (np.linalg.norm(b - a), .018, .02), bevel=.3)

    if van:
        screen = [(-.74, 1.36), (.74, 1.36), (.655, .74), (-.655, .74)]
        top = lambda c, n: n.y > .25 and .5 < c.z < 1.6 and abs(n.x) < .75
        window(body, screen, top, XZ)
        window(body, [(-.62, 1.22), (-.05, 1.22), (-.05, 1.78), (-.60, 1.78)], back, XY)
        window(body, [(.62, 1.22), (.05, 1.22), (.05, 1.78), (.60, 1.78)], back, XY)
        seam(body, [(0, .56), (0, 1.90)], back, XY, .012)
        for s in (1, -1):
            seam(body, [(.76 * s, .56), (.76 * s, 1.86)], back, XY)
        seam(body, [(-.76, .56), (.76, .56)], back, XY)
        grille, bonnet = [(-.47, .655), (.47, .655), (.50, .79), (-.50, .79)], 1.50
        plate_y, handle = .74, (.10, 1.02)
    else:
        top = lambda c, n: n.y > .3 and .1 < c.z < 1.1 and abs(n.x) < .75
        window(body, [(-.70, .945), (.70, .945), (.535, .27), (-.535, .27)], top, XZ)
        window(body, [(-.60, 1.045), (.60, 1.045), (.49, 1.335), (-.49, 1.335)], back, XY)
        seam(body, [(-.60, .62), (.60, .62)], back, XY)
        for s in (1, -1):
            seam(body, [(.60 * s, .62), (.62 * s, .97)], back, XY)
        grille, bonnet = [(-.44, .60), (.44, .60), (.47, .675), (-.47, .675)], 1.10
        plate_y, handle = .755, (0, .87)
    body.cut(rounded(grille, .02), XY, front, RUBBER, .030)
    for k in range(4):
        t = (k + .8) / 4.6
        y = grille[0][1] + (grille[2][1] - grille[0][1]) * t
        z = max(v.co.z for v in body.bm.verts if abs(v.co.y - y) < .03 and abs(v.co.x) < .1)
        extra.box(CHROME if k == 3 and not van else TRIM, (0, y, z + .012), (.86, .011, .03), bevel=.3)
    body.cut(rounded([(-.50, .30), (.50, .30), (.50, .40), (-.50, .40)], .03), XY, front, RUBBER, .035)
    # Black bumper strip front and rear.
    for where in (front, back):
        body.cut([(-.99, .465), (.99, .465), (.99, .525), (-.99, .525)], XY, lambda c, n, w=where: w(c, n) or (abs(c.z) > 1.86 and (c.z > 0) == (w is front)), TRIM, -.008)
    # Bonnet: the gap beside the wings and across the nose.
    up = lambda c, n: n.y > .3 and c.z > 1.0
    edge = lambda z: float(spec["roof"](z)) - .075
    line = [(edge(z), z) for z in np.linspace(bonnet, 1.90, 7)]
    seam(body, line, up, XZ)
    seam(body, [(-x, z) for x, z in line], up, XZ)
    seam(body, [(-line[-1][0], 1.90), (0, 1.955), (line[-1][0], 1.90)], up, XZ)
    # Number plates, badge, hatch grip and exhaust.
    for z_sign, y in ((1, .565 if van else .435), (-1, plate_y)):
        z = max(v.co.z * z_sign for v in body.bm.verts if abs(v.co.y - y) < .05 and abs(v.co.x) < .25) * z_sign
        extra.box(RUBBER, (0, y, z + .004 * z_sign), (.545, .125, .012), bevel=.2)
        extra.box(PLATE, (0, y, z + .010 * z_sign), (.52, .108, .010), bevel=.15)
    z = min(v.co.z for v in body.bm.verts if abs(v.co.y - handle[1]) < .03 and abs(v.co.x - handle[0]) < .15)
    extra.box(TRIM, (handle[0], handle[1], z - .006), (.24, .035, .03), bevel=.3)
    ring = lambda rad, z: [(-.52 + rad * math.cos(t), .245 - rad * math.sin(t), z) for t in np.linspace(0, 2 * math.pi, 14, endpoint=False)]
    extra.loft(CHROME, [ring(.028, -2.0), ring(.028, -2.235), ring(.023, -2.235), ring(.022, -2.05)])
    # Aerial.
    z = .05 if not van else .45
    extra.box(RUBBER, (0, float(spec["top"](z)) + .02 + .1, z - .06), (.008, .22, .008), [[1, 0, 0], [0, .9, -.43], [0, .43, .9]], .4)


def build(name):
    van = name == "van"
    spec = VAN if van else CAR
    body, extra = Body(spec), Extra()
    fittings(spec, body, extra, van)
    return finish(spec, body, extra, name)


if __name__ == "__main__":
    for model in ("car", "van"):
        build(model)
