"""A small solid modeller for firearms, in millimetres.

x right, y up, z towards the muzzle. y = 0 is the bore line and z = 0 the trigger.
Every solid belongs to a moving part ("body", "slide", "mag" ...) and has one finish.
"""
import math
import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector

FINISH = ["blued", "parkerized", "steel", "polymer", "stipple", "walnut", "checkered", "laminate", "rubber", "brass", "white", "red",
          "anodised", "tan", "tanstipple", "glass", "leather", "cloth", "strap", "oldwood", "enamel", "copper",
          "lacquer", "syrup", "hammer", "crimson", "olive", "signal"]


def fillet(points, radius, steps=4):
    """Round the corners of a polygon. A point may carry its own radius as a third number."""
    out = []
    n = len(points)
    for i, p in enumerate(points):
        r = p[2] if len(p) > 2 else radius
        a, b, c = (np.array(points[k % n][:2], float) for k in (i - 1, i, i + 1))
        u, w = a - b, c - b
        lu, lw = np.linalg.norm(u), np.linalg.norm(w)
        u, w = u / lu, w / lw
        angle = math.acos(max(-1, min(1, float(u @ w))))
        if r <= 0 or angle > 3.0:
            out.append(tuple(b))
            continue
        d = min(r / math.tan(angle / 2), lu * .48, lw * .48)
        p0, p1 = b + u * d, b + w * d
        for k in range(steps + 1):
            t = k / steps
            out.append(tuple((1 - t) ** 2 * p0 + 2 * t * (1 - t) * b + t * t * p1))
    clean = [q for i, q in enumerate(out) if math.dist(q, out[i - 1]) > .02]
    return clean


def rounded(w, h, r, cx=0., cy=0., steps=4):
    return fillet([(cx - w / 2, cy - h / 2), (cx + w / 2, cy - h / 2), (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)], r, steps)


def area(p):
    return sum(p[i - 1][0] * q[1] - q[0] * p[i - 1][1] for i, q in enumerate(p)) / 2


def inset(p, d):
    out = []
    n = len(p)
    for i in range(n):
        a, b, c = (np.array(p[k % n]) for k in (i - 1, i, i + 1))
        e, f = b - a, c - b
        e, f = e / np.linalg.norm(e), f / np.linalg.norm(f)
        m = np.array([-e[1] - f[1], e[0] + f[0]])
        length = np.linalg.norm(m)
        m = m / length if length > 1e-6 else np.array([-e[1], e[0]])
        out.append(tuple(b + m * d / max(.5, float(m @ np.array([-e[1], e[0]])))))
    return out


class Gun:
    def __init__(self, key):
        self.key = key
        self.solids = []            # objects, each with part and finish
        self.anchor = {}
        self.marks = []
        self.part = "body"
        self.finish = "blued"

    # ---- bookkeeping ----
    def _add(self, bm, finish=None, part=None):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("s")
        bm.to_mesh(mesh)
        bm.free()
        ob = bpy.data.objects.new("s", mesh)
        bpy.context.scene.collection.objects.link(ob)
        ob["part"] = part or self.part
        ob["finish"] = finish or self.finish
        self.solids.append(ob)
        return ob

    def mark(self, text, side, z, y, size, part="body", colour=None):
        """Lettering on the right (+1) or left (-1) face, centred on z: stamped, or painted when it has a colour."""
        self.marks.append((text, side, z, y, size, part, colour))

    def turn(self, ob, degrees, pivot=(0, 0, 0), axis="X"):
        """Positive about X tips the muzzle end down, as in Unity."""
        m = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(degrees), 4, axis) @ Matrix.Translation(-Vector(pivot))
        ob.data.transform(m)
        return ob

    def twin(self, make):
        """The same thing on both sides: make(+1) and make(-1)."""
        return [make(1), make(-1)]

    # ---- solids ----
    def side(self, outline, width, r=1.5, edge=1., x=0., finish=None, part=None, steps=4):
        """A side silhouette of (z, y) points, extruded across the gun with rounded edges."""
        p = fillet(outline, r, steps)
        if area(p) < 0:
            p.reverse()
        # An edge wider than the tightest corner would fold the inset outline over itself.
        edge = min(edge, width * .49, .8 * min(q[2] if len(q) > 2 else r for q in outline))
        rings = [(-width / 2, inset(p, edge)), (-width / 2 + edge * .3, inset(p, edge * .3)), (-width / 2 + edge, p)]
        rings += [(-q, s) for q, s in reversed(rings)]
        bm = bmesh.new()
        loops = [[bm.verts.new((x + q, y, z)) for z, y in s] for q, s in rings]
        self._skin(bm, loops)
        return self._add(bm, finish, part)

    def along(self, section, z0, z1, edge=1., finish=None, part=None, y=0., x=0.):
        """A cross section of (x, y) points, extruded along the barrel."""
        p = list(section)
        if area(p) < 0:
            p.reverse()
        rings = [(z0, inset(p, edge)), (z0 + edge * .3, inset(p, edge * .3)), (z0 + edge, p),
                 (z1 - edge, p), (z1 - edge * .3, inset(p, edge * .3)), (z1, inset(p, edge))]
        bm = bmesh.new()
        self._skin(bm, [[bm.verts.new((x + a, y + b, z)) for a, b in s] for z, s in rings])
        return self._add(bm, finish, part)

    def box(self, x, y, z, w, h, d, r=.8, finish=None, part=None):
        return self.along(rounded(w, h, min(r, w * .4, h * .4), x, y, 2), z - d / 2, z + d / 2, min(r, d * .3) * .7, finish, part)

    def _skin(self, bm, loops, cap=True):
        n = len(loops[0])
        for a, b in zip(loops, loops[1:]):
            for i in range(n):
                q = (a[i - 1], a[i], b[i], b[i - 1])
                if len({v.index if v.index >= 0 else id(v) for v in q}) > 2:
                    try:
                        bm.faces.new(q)
                    except ValueError:
                        pass
        if cap:
            bm.faces.new(loops[0][::-1])
            bm.faces.new(loops[-1])

    def lathe(self, profile, y=0., x=0., seg=32, axis="z", at=None, finish=None, part=None, bore=0., phase=0.):
        """(position, radius) pairs turned round an axis. `bore` drills the front end."""
        bm = bmesh.new()
        loops = []
        rows = list(profile)
        if bore:
            z, r = rows[-1]
            depth = min(25, abs(rows[-1][0] - rows[0][0]) * .8)
            rows += [(z, bore + .5), (z - .5, bore), (z - depth, bore)]
        for z, r in rows:
            loops.append([bm.verts.new((x + r * math.cos(2 * math.pi * i / seg + phase),
                                        y + r * math.sin(2 * math.pi * i / seg + phase), z)) for i in range(seg)])
        self._skin(bm, loops)
        ob = self._add(bm, finish, part)
        if axis != "z":
            m = Matrix.Rotation(math.radians(90), 4, "Y") if axis == "x" else Matrix.Rotation(math.radians(-90), 4, "X")
            ob.data.transform(m)
        if at:
            ob.data.transform(Matrix.Translation(at))
        return ob

    def pin(self, y, z, r, width, finish="steel", part=None, dome=.6, x=0.):
        """A pin or screw head showing on both sides."""
        w = width / 2
        return self.lathe([(-w, r - dome), (-w + dome, r), (w - dome, r), (w, r - dome)], axis="x", at=(x, y, z), seg=16, finish=finish, part=part)

    def loft(self, sections, finish=None, part=None, seg=28, axis=None):
        """Superellipse sections (z, y, half width, half height[, squareness[, x]]) joined along z.

        axis: (degrees, pivot y, pivot z) tips the whole loft, for pistol grips."""
        bm = bmesh.new()
        loops = []
        for s in sections:
            z, y, w, h = s[:4]
            n = s[4] if len(s) > 4 else 2.6
            cx = s[5] if len(s) > 5 else 0
            ring = []
            for i in range(seg):
                a = 2 * math.pi * (i + .5) / seg
                c, d = math.cos(a), math.sin(a)
                ring.append(bm.verts.new((cx + w * math.copysign(abs(c) ** (2 / n), c), y + h * math.copysign(abs(d) ** (2 / n), d), z)))
            loops.append(ring)
        self._skin(bm, loops)
        return self._add(bm, finish, part)

    def grip(self, sections, angle, y, z, finish=None, part=None, seg=28):
        """A pistol grip running down from (y, z). Sections: (down, half width, half depth, squareness, shift back)."""
        ob = self.loft([(-s[0], s[4] if len(s) > 4 else 0, s[1], s[2], s[3]) for s in sections], finish, part, seg)
        # Local z runs up the grip, local y towards the muzzle.
        ob.data.transform(Matrix.Translation((0, y, z)) @ Matrix.Rotation(math.radians(angle), 4, "X") @
                          Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
        ob.data.flip_normals()          # that last matrix mirrors
        return ob

    def sweep(self, path, section, finish=None, part=None, closed=False):
        """A section of (x, depth) points carried along (z, y) points in the plane of the gun."""
        pts = [np.array(p, float) for p in path]
        bm = bmesh.new()
        loops = []
        for i, p in enumerate(pts):
            a, b = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
            t = (b - a) / np.linalg.norm(b - a)
            n = np.array([-t[1], t[0]])
            loops.append([bm.verts.new((x, p[1] + n[1] * d, p[0] + n[0] * d)) for x, d in section])
        self._skin(bm, loops)
        return self._add(bm, finish, part)

    def rod(self, points, r, finish=None, part=None, seg=12):
        """A round bar through 3D points."""
        pts = [Vector(p) for p in points]
        bm = bmesh.new()
        loops = []
        side = None
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = (side - t * side.dot(t)).normalized() if side else t.orthogonal().normalized()
            up = t.cross(side)
            loops.append([bm.verts.new(p + (side * math.cos(2 * math.pi * k / seg) + up * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
        self._skin(bm, loops)
        return self._add(bm, finish, part)

    # ---- cutting ----
    def cut(self, solid, *tools):
        """Subtract tools from a solid."""
        for t in tools:
            for one in t if isinstance(t, list) else [t]:
                self.solids.remove(one)
                mod = solid.modifiers.new("cut", "BOOLEAN")
                mod.operation = "DIFFERENCE"
                mod.solver = "EXACT"
                mod.object = one
        done = bpy.data.meshes.new_from_object(solid.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        if not done.polygons:
            raise ValueError(f"{self.key}: nothing left of a {solid['finish']} solid after cutting")
        solid.modifiers.clear()
        solid.data = done
        for t in tools:
            for one in t if isinstance(t, list) else [t]:
                bpy.data.objects.remove(one)
        return solid

    def slots(self, solid, z0, step, count, make):
        return self.cut(solid, [t for k in range(count) for t in (lambda m: m if isinstance(m, list) else [m])(make(z0 + step * k))])

    # ---- common furniture ----
    def rail(self, z0, z1, y, finish=None, part=None, width=21.2):
        """A Picatinny rail whose top is at y."""
        w = width / 2
        ob = self.along([(-w + 3, y - 6), (w - 3, y - 6), (w - 3, y - 4), (w, y - 2.2), (w - 2.4, y), (-w + 2.4, y), (-w, y - 2.2), (-w + 3, y - 4)],
                        z0, z1, .4, finish, part)
        n = int((z1 - z0 - 4) / 10)
        off = (z1 - z0 - (n - 1) * 10) / 2
        return self.slots(ob, z0 + off, 10, n, lambda z: self.box(0, y, z, 40, 6, 5.2, .1))

    def guard(self, points, width=9, thick=2.6, finish=None):
        """A trigger guard bent from strip."""
        p = np.array(points, float)
        # Catmull-Rom through the points.
        q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
        path = []
        for i in range(1, len(q) - 2):
            for t in np.linspace(0, 1, 6, endpoint=False):
                path.append(.5 * ((2 * q[i]) + (-q[i - 1] + q[i + 1]) * t + (2 * q[i - 1] - 5 * q[i] + 4 * q[i + 1] - q[i + 2]) * t * t +
                                  (-q[i - 1] + 3 * q[i] - 3 * q[i + 1] + q[i + 2]) * t ** 3))
        path.append(p[-1])
        return self.sweep(path, rounded(width, thick, .9, steps=2), finish)

    def trigger(self, y=-16, z=0, length=24, width=7, finish="steel", curve=5):
        w, c = 5, curve
        self.anchor["trigger"] = (0, y - length * .55, z + 3)
        return self.side([(z - w, y + 4), (z + 3, y + 4), (z + 2, y - length * .3), (z + 1 - c * .3, y - length * .6), (z + 5, y - length),
                          (z + 2, y - length - 1), (z - c - 1, y - length * .62), (z - c, y - length * .3)], width, 2, 1.4, finish=finish, part="trigger")

    def curved_mag(self, top_y, z, length, depth, width, lean=0., bend=0., finish=None, steps=14, floor=True, ribs=True, floor_finish=None):
        """A box magazine. lean: forward tilt at the top in degrees, bend: extra degrees by the bottom."""
        path, p, a = [], np.array([z, top_y], float), lean
        for i in range(steps + 1):
            path.append(tuple(p))
            a = lean + bend * (i + .5) / steps
            p = p + length / steps * np.array([math.sin(math.radians(a)), -math.cos(math.radians(a))])
        body = self.sweep(path, rounded(width, depth, 3, steps=3), finish, "mag")
        d = np.array(path[-1]) - np.array(path[-2])
        d /= np.linalg.norm(d)
        if ribs:
            for s in (-1, 1):
                for off in (-depth * .22, depth * .22):
                    self.sweep(path[1:-1], [(s * (width / 2 + .7) + q, off + e) for q, e in ((-.8, -2), (.0, -1.4), (0, 1.4), (-.8, 2))] if s > 0 else
                               [(-(width / 2 + .7) - q, off + e) for q, e in ((-.8, 2), (.0, 1.4), (0, -1.4), (-.8, -2))], finish, "mag")
        if floor:
            e = np.array(path[-1])
            self.sweep([tuple(e - d * 1), tuple(e + d * 5)], rounded(width + 2.5, depth + 3, 3, steps=3), floor_finish or finish, "mag")
        self.anchor["magtop"] = (0, top_y, z)
        self.anchor["maghold"] = (0, float(path[int(steps * .72)][1]), float(path[int(steps * .72)][0]))
        self.anchor["magend"] = (0, float(path[-1][1]), float(path[-1][0]))
        self.anchor["magdir"] = (0, float(d[1]) * 1000, float(d[0]) * 1000)
        return body
