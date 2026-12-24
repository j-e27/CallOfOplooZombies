"""Mesh helpers for the church and the statue. Points are (u, y, w) in the church frame:
u runs from the tower door into the nave, y is up and w points to the left of someone facing the door."""
import struct
import numpy as np
import shapely
from shapely.geometry import Polygon

# NightWatch.SurveyChurch, NightWatch.Nave and NightWatch.Aisle.
ORIGIN = np.array([29.9, 0, 143.02])
NAVE = np.array([.936, 0, .352]) / np.hypot(.936, .352)
AISLE = np.array([-NAVE[2], 0, NAVE[0]])
FRAME = np.stack([NAVE, [0, 1, 0], AISLE])
UP = np.array([0., 1, 0])


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


class Mesh:
    def __init__(self):
        self.parts = {}

    def add(self, mat, points, normals=None, uv=None):
        """points: (n, 3, 3) triangles whose cross product faces outward."""
        points = np.asarray(points, float).reshape(-1, 3, 3)
        flat = np.cross(points[:, 1] - points[:, 0], points[:, 2] - points[:, 0])
        size = np.linalg.norm(flat, axis=1)
        keep = size > 1e-9
        points, flat = points[keep], flat[keep] / size[keep, None]
        normals = np.repeat(flat[:, None], 3, 1) if normals is None else np.asarray(normals, float).reshape(-1, 3, 3)[keep]
        if uv is None:
            # Two metres per unit, along the wall and up the slope.
            side = np.cross(UP, flat)
            length = np.linalg.norm(side, axis=1)
            level = length < .05
            side[level] = [1, 0, 0]
            length[level] = 1
            side /= length[:, None]
            rise = np.cross(flat, side)
            uv = .5 * np.stack([np.einsum("tij,tj->ti", points, side), np.einsum("tij,tj->ti", points, rise)], -1)
        else:
            uv = np.asarray(uv, float).reshape(-1, 3, 2)[keep]
        self.parts.setdefault(mat, []).append((points, normals, uv))

    def quad(self, mat, a, b, c, d, normals=None):
        n = None if normals is None else [[normals[0], normals[1], normals[2]], [normals[0], normals[2], normals[3]]]
        self.add(mat, [[a, b, c], [a, c, d]], n)

    def box(self, mat, centre, x, y, z):
        """Three half-free edge vectors with x cross y along z."""
        c, x, y, z = (np.asarray(v, float) for v in (centre, x, y, z))
        if np.dot(np.cross(x, y), z) < 0:
            x = -x
        for a, b, n in ((x, y, z), (y, z, x), (z, x, y)):
            for s in (1, -1):
                p, q, m = a * s, b, c + n * s / 2
                self.quad(mat, m - p / 2 - q / 2, m + p / 2 - q / 2, m + p / 2 + q / 2, m - p / 2 + q / 2)

    def beam(self, mat, a, b, normal, width, depth):
        a, b = np.asarray(a, float), np.asarray(b, float)
        side = unit(np.cross(b - a, normal))
        out = unit(np.cross(side, b - a))
        self.box(mat, (a + b) / 2, side * width, b - a, out * depth)

    def lathe(self, mat, centre, rings, sides=8, turn=0., smooth=False, cap=True, scale=(1, 1)):
        """rings: (y, radius) from the bottom up. turn is the first corner in degrees, 0 along +u."""
        centre = np.asarray(centre, float)
        angle = np.radians(turn + np.arange(sides + 1) * 360 / sides)
        ring = np.stack([np.cos(angle) * scale[0], np.zeros(sides + 1), np.sin(angle) * scale[1]], -1)
        for (y0, r0), (y1, r1) in zip(rings, rings[1:]):
            lo, hi = centre + UP * y0 + ring * r0, centre + UP * y1 + ring * r1
            slope = np.array([0, r0 - r1, 0]) / max(np.hypot(r0 - r1, y1 - y0), 1e-6)
            level = abs(y1 - y0) / max(np.hypot(r0 - r1, y1 - y0), 1e-6)
            n = ring * level + slope
            for i in range(sides):
                corners = (lo[i + 1], lo[i], hi[i], hi[i + 1])
                self.quad(mat, *corners, normals=(n[i + 1], n[i], n[i], n[i + 1]) if smooth else None)
        if cap:
            for (y, r), up in ((rings[0], False), (rings[-1], True)):
                if r < .02:
                    continue
                m, p = centre + UP * y, centre + UP * y + ring * r
                self.add(mat, [[m, p[i + 1], p[i]] if up else [m, p[i], p[i + 1]] for i in range(sides)])

    def merge(self, other, move=None):
        for mat, runs in other.parts.items():
            for p, n, uv in runs:
                self.parts.setdefault(mat, []).append((p if move is None else p + move, n, uv))

    def count(self):
        return sum(len(p) for runs in self.parts.values() for p, _, _ in runs)

    def soup(self):
        out = {}
        for mat, runs in self.parts.items():
            p, n, uv = (np.concatenate([r[i] for r in runs]) for i in range(3))
            out[mat] = (p @ FRAME + ORIGIN, n @ FRAME, uv)
        return out

    def save(self, path):
        """Survey positions in metres, for World/ChurchExterior.cs."""
        with open(path, "wb") as f:
            soup = self.soup()
            f.write(b"OPCH" + struct.pack("<i", len(soup)))
            for mat in sorted(soup):
                p, n, uv = soup[mat]
                rows = np.concatenate([p, n, uv], -1).reshape(-1, 8).astype("<f4")
                rows, index = np.unique(np.round(rows, 4), axis=0, return_inverse=True)
                name = mat.encode()
                f.write(bytes([len(name)]) + name + struct.pack("<ii", len(rows), index.size))
                f.write(rows[:, :3].tobytes() + rows[:, 3:6].tobytes() + rows[:, 6:].tobytes())
                f.write(index.reshape(-1).astype("<i4").tobytes())


def pointed(half, base, spring, centre=0., steps=9, radius=2.):
    """Outline of a pointed arch, anticlockwise from the lower left. radius is in half widths."""
    r = radius * half
    top = np.arccos((r - half) / r)
    t = np.linspace(0, top, steps)
    right = np.stack([half - r + r * np.cos(t), spring + r * np.sin(t)], -1)
    left = right[::-1][1:] * [-1, 1]
    return np.concatenate([[(-half, base), (half, base)], right, left]) + [centre, 0]


def circle(x, y, r, n=24):
    t = np.arange(n) * 2 * np.pi / n
    return np.stack([x + r * np.cos(t), y + r * np.sin(t)], -1)


class Face:
    """A vertical wall plane: r to the right, y up and d outward, seen from outside."""

    def __init__(self, mesh, normal, centre=(0, 0, 0)):
        self.mesh, self.n, self.centre = mesh, unit(normal), np.asarray(centre, float)
        self.right = np.cross(UP, self.n)

    def at(self, r, y, d):
        r, y, d = np.broadcast_arrays(np.asarray(r, float), y, d)
        return self.centre + r[..., None] * self.right + y[..., None] * UP + d[..., None] * self.n

    def sheet(self, mat, shape, d):
        """Fills a shapely shape at depth d."""
        shape = shapely.set_precision(shape, 1e-5)
        polygons = [g for g in getattr(shape, "geoms", [shape]) if g.geom_type == "Polygon" and g.area > 1e-7]
        for polygon in polygons:
            for t in shapely.constrained_delaunay_triangles(polygon).geoms:
                q = np.array(t.exterior.coords)[:3]
                e, g = q[1] - q[0], q[2] - q[0]
                if e[0] * g[1] - e[1] * g[0] < 0:
                    q = q[::-1]
                self.mesh.add(mat, [self.at(q[:, 0], q[:, 1], d)])
        return polygons

    def edge(self, mat, loop, d, back, inward):
        """Sides between two depths. inward: the loop is a hole."""
        loop = np.asarray(loop, float)
        if np.allclose(loop[0], loop[-1]):
            loop = loop[:-1]
        area = np.sum(loop[:, 0] * np.roll(loop[:, 1], -1) - loop[:, 1] * np.roll(loop[:, 0], -1))
        if (area < 0) != inward:
            loop = loop[::-1]
        for a, b in zip(loop, np.roll(loop, -1, 0)):
            self.mesh.quad(mat, self.at(*a, back), self.at(*b, back), self.at(*b, d), self.at(*a, d))

    def slab(self, mat, outline, d, back, holes=(), rim=None, outer=True):
        """A plate with openings, with its thickness showing in them."""
        shape = Polygon(outline).buffer(0)
        for hole in holes:
            shape = shape.difference(Polygon(hole).buffer(0))
        for polygon in self.sheet(mat, shape, d):
            if outer:
                self.edge(mat, polygon.exterior.coords, d, back, False)
            for ring in polygon.interiors:
                self.edge(rim or mat, ring.coords, d, back, True)

    def band(self, mat, outline, inset, d, back):
        """A moulding of even width around an opening, outside the outline."""
        shape = Polygon(outline).buffer(0)
        ring = shape.buffer(inset, join_style="mitre", mitre_limit=3).difference(shape)
        for polygon in self.sheet(mat, ring, d):
            self.edge(mat, polygon.exterior.coords, d, back, False)
            for hole in polygon.interiors:
                self.edge(mat, hole.coords, d, back, True)

    def box(self, mat, r, y, w, h, d, back):
        self.mesh.box(mat, self.at(r, y, (d + back) / 2), self.right * w, UP * h, self.n * (d - back))
