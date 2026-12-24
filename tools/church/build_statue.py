"""Builds the Sacred Heart statue beside Sint Matthias, after Jules Dechin, for Resources/Church/statue.bytes.

    python tools/church/build_statue.py      (needs bpy, numpy, scipy, scikit-image and shapely)

The figure is carved as distance fields on fine grids. Head, hands and feet start from the CC0
MakeHuman body described in tools/characters/README.md; robe, mantle, hair and beard are modelled
here from a photograph. Statue space: metres, y up, facing +z, the figure's left hand on +x.
"""
import os
import sys
import bpy
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
from skimage.measure import marching_cubes

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
sys.path.insert(0, os.path.join(ROOT, "tools/characters"))
import human as mh
from geometry import normals as vertex_normals
from skeleton import turn
from stone import AISLE, NAVE, Face, Mesh, UP

OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Church")
# Survey position of the garden: u along the nave, w to the left of the tower door.
PLACE = np.array([5., 0, 18.5])
M = "macrodetails/caucasian-male-"


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def soft(a, b, k):
    """Union with a rounded seam of about k metres."""
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ridge(phase, sharp=.65):
    """Folds: round backs and narrow valleys, -1..1."""
    s = .5 + .5 * np.sin(phase)
    return 2 * (s ** sharp) - 1


def segment(p, a, b):
    """Distance to a segment and the position along it."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * ab, axis=-1), t


def chain(p, points, radii):
    """A tube through points with its own radius at each."""
    best = None
    for a, b, r0, r1 in zip(points, points[1:], radii, radii[1:]):
        d, t = segment(p, a, b)
        d = d - (r0 + (r1 - r0) * t)
        best = d if best is None else np.minimum(best, d)
    return best


def ball(p, c, r):
    r = np.asarray(r, np.float32) * np.ones(3, np.float32)
    q = (p - np.asarray(c, np.float32)) / r
    k = np.linalg.norm(q, axis=-1)
    return (k - 1) * r.min()


# ---------- the posed body ----------
SHOULDER = {1: np.array([.185, 1.475, -.02])}


def body():
    """MakeHuman figure with open arms. Returns welded vertices, triangles and joints."""
    h = mh.Human({M + "old": .35, M + "young": .65, "macrodetails/universal-male-young-averagemuscle-averageweight": .65,
                  "macrodetails/universal-male-old-averagemuscle-averageweight": .35,
                  "head/head-oval": .5, "nose/nose-scale-vert-incr": .35, "head/head-fat-decr": .35})
    part = h.body()
    scale = .104
    base = np.array([0, h.ground, 0])
    v = (part.v - base) * scale
    at = {b: (h.head[b] - base) * scale for b in h.bones}
    rot, pos = {}, {}
    for i, bone in enumerate(h.bones):
        parent = h.bones[h.parents[i]] if h.parents[i] is not None and h.parents[i] >= 0 else None
        r = rot[parent] if parent else np.eye(3)
        side = 1 if bone.endswith("_l") else -1
        stem = bone[:-2]

        def way(x, y, z):
            return unit([x * side, y, z])
        if stem == "upperarm":
            r = turn(unit(at["lowerarm" + bone[-2:]] - at[bone]), way(.84, -.44, .30))
        elif stem == "lowerarm":
            r = turn(unit(at["hand" + bone[-2:]] - at[bone]), way(.90, .02, .43))
        elif stem == "hand":
            # Palms forward, thumbs up.
            s = bone[-2:]
            f0 = unit(at["middle_01" + s] - at[bone])
            t0 = at["thumb_01" + s] - at["pinky_01" + s]
            t0 = unit(t0 - f0 * (t0 @ f0))
            f1 = way(.93, -.10, .32)
            t1 = np.array([-.12 * side, .90, -.42])
            t1 = unit(t1 - f1 * (t1 @ f1))
            r = np.stack([f1, t1, np.cross(f1, t1)], 1) @ np.stack([f0, t0, np.cross(f0, t0)], 1).T
        elif bone == "head":
            r = turn(unit([0, 0, 1]), unit([-.10, -.10, 1]))     # looks down and a little to the side
        rot[bone] = r
        pos[bone] = pos[parent] + rot[parent] @ (at[bone] - at[parent]) if parent else at[bone]
    out = np.zeros_like(v)
    for i, bone in enumerate(h.bones):
        w = part.w[:, i]
        k = w > 0
        out[k] += w[k, None] * ((v[k] - at[bone]) @ rot[bone].T + pos[bone])
    return out, part.tris, pos


EYE = np.array([0, 0, .0005])


class Skin:
    """Signed distance to the body near its surface."""

    def __init__(self, v, tris):
        n = vertex_normals(v, tris)
        a, b, c = v[tris[:, 0]], v[tris[:, 1]], v[tris[:, 2]]
        points, normal = [v], [n]
        for w in ((1 / 3, 1 / 3, 1 / 3), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6)):
            points.append(a * w[0] + b * w[1] + c * w[2])
            m = n[tris[:, 0]] * w[0] + n[tris[:, 1]] * w[1] + n[tris[:, 2]] * w[2]
            normal.append(m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9))
        self.p, self.n = np.concatenate(points), np.concatenate(normal)
        self.tree = cKDTree(self.p)

    def __call__(self, q):
        flat = q.reshape(-1, 3)
        d, i = self.tree.query(flat, k=6, workers=-1)
        near = ((flat[:, None] - self.p[i]) * self.n[i]).sum(-1)
        w = 1 / (d + 1e-4) ** 2
        plane = (near * w).sum(1) / w.sum(1)
        far = d[:, 0] > .012
        return np.where(far, np.sign(plane) * d[:, 0], plane).reshape(q.shape[:-1]).astype(np.float32)


# ---------- robe ----------
#          y, half width, half depth, centre x, centre z
TRUNK = np.array([
    (-.02, .245, .185, .005, .020), (.10, .238, .180, .005, .020), (.45, .228, .170, .008, .014), (.80, .236, .168, .012, .004),
    (1.00, .238, .168, .012, .0), (1.18, .214, .152, .008, -.006), (1.34, .210, .148, .0, -.016), (1.46, .196, .128, .0, -.026),
    (1.545, .140, .098, .0, -.030), (1.60, .080, .072, .0, -.022), (1.66, .058, .060, .0, -.015)])


def robe(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    a, b, cx, cz = (np.interp(y, TRUNK[:, 0], TRUNK[:, k]).astype(np.float32) for k in (1, 2, 3, 4))
    dx, dz = x - cx, z - cz
    angle = np.arctan2(dx / a, dz / b)           # 0 in front, + towards his left hand
    rho = np.sqrt((dx / a) ** 2 + (dz / b) ** 2)
    trunk = (rho - 1) * np.minimum(a, b) * .97
    front = np.cos(angle)

    # The tunic: long upright folds that deepen to the hem and fan out a little.
    lean = angle + .10 * np.sin(2.1 * y) * front
    tunic = .5 * ridge(17 * lean + 1.2 * np.sin(3 * y)) + .28 * ridge(29 * lean + 1.7 + 2 * y, .8)
    depth = .021 * step(1.15, .35, y) + .0085 * step(1.60, 1.40, y)
    d = trunk - depth * tunic

    # The mantle: over his left shoulder, across to the right hip and round the legs.
    hem = .315 + .34 * step(-.17, .17, x) + .03 * np.sin(9 * x)
    hem = np.where(dz > 0, hem, .42)
    upper = 1.17 + .62 * (x + .10) - .25 * step(-.05, -.22, x)
    upper = np.where(dz > 0, upper, 1.30 + .55 * x)
    edge = np.minimum(y - hem, (upper - y) * .8)
    cover = step(-.004, .010, edge)
    # Folds fan out from under his left arm, sag, and wrap round the right leg.
    fan = np.arctan2(1.30 - y, .40 - x)
    reach = np.hypot(1.30 - y, .40 - x)
    pull = 24 * fan + 5.5 * reach * reach + .9 * np.sin(5 * fan + 3 * reach)
    drape = .74 * ridge(pull, .5) + .26 * ridge(2.3 * pull + 6 * reach + 1, .8)
    back = .6 * ridge(11 * angle + 3 * y)
    drape = np.where(dz > -.02, drape, back)
    calm = 1 - .45 * step(.16, .0, np.abs(x + .05)) * step(.62, .85, y) * step(1.05, .9, y)
    rim = .010 * np.exp(-(edge / .016) ** 2)
    d = d * (1 - cover) + (trunk - .030 - (.019 * calm * drape + rim)) * cover

    # The rolled band of cloth across the chest.
    band, t = segment(p, (.155, 1.50, .060), (-.215, 1.075, .105))
    line = np.array([.155, 1.50, .06]), np.array([-.215, 1.075, .105])
    across = np.cross(unit(line[1] - line[0]), [0, 0, 1])
    s = (p - line[0].astype(np.float32)) @ across.astype(np.float32)
    bulge = np.sin(np.pi * t) * .050
    strip, t = segment(p - np.stack([np.zeros_like(t), np.zeros_like(t), bulge], -1), *line)
    roll = np.sqrt((s / 1.55) ** 2 + np.maximum(strip ** 2 - s ** 2, 0)) - .036
    roll -= .0085 * ridge(118 * s + 3 * t, .7) * step(.075, .045, np.abs(s))
    d = soft(d, roll, .018)
    # It passes over the shoulder and falls down the back.
    d = soft(d, chain(p, [(.150, 1.49, .07), (.150, 1.555, -.02), (.13, 1.45, -.13), (.10, 1.2, -.150)], [.040, .036, .040, .035])
             - .007 * ridge(95 * (x + .3 * z)), .03)
    # A cascade of zigzag folds under his left arm.
    for k, (cx0, top, low, cz0) in enumerate(((.240, 1.20, .50, .075), (.268, 1.16, .60, .035), (.256, 1.12, .40, -.02), (.208, 1.05, .56, .120))):
        yy = np.clip((top - y) / (top - low), 0, 1)
        half = .016 + .040 * yy
        zig = low + .55 * np.abs(z - cz0 - .02) + .05 * k * .3
        wave = .013 * np.sin(20 * y + 2 * k) * yy
        slab = np.maximum(np.abs(x - cx0 - wave - .02 * yy) - .013 - .006 * yy, np.abs(z - cz0) - half)
        slab = np.maximum(slab, np.maximum(y - top, zig - y))
        d = soft(d, slab - .004, .012)
    # Hem: the folds end just above the rock, longer behind.
    ground = .035 + .035 * step(.05, .16, z) + .012 * np.sin(14 * angle)
    d = np.maximum(d, ground - y)
    # Neckline.
    d = np.maximum(d, -(ball(p, (0, 1.665, .045), (.088, .085, .085))))
    return d


def sleeve(p, joints, side):
    x = p * np.array([side, 1, 1], np.float32)
    s = "_l" if side > 0 else "_r"
    flip = np.array([side, 1, 1])
    a, b, c = (joints[k + s] * flip for k in ("upperarm", "lowerarm", "hand"))
    c = b + (c - b) * .86
    a = a + np.array([-.03, -.005, 0])
    along = unit(c - b).astype(np.float32)
    arm = chain(x, [a, b, c], [.088, .082, .074])
    # Cloth hanging from the forearm, widest at the cuff.
    t = np.clip(((x - b.astype(np.float32)) @ along) / np.linalg.norm(c - b), -.9, 1.03)
    spine = b.astype(np.float32) + np.clip(t, -.35, 1)[..., None] * (c - b).astype(np.float32)
    drop = np.where(t > 0, .095 + .135 * np.clip(t, 0, 1) ** 1.2, .095 * step(-.9, 0, t) + .0)
    below = spine[..., 1] - x[..., 1]
    flat = np.cross(along, [0, 1, 0]).astype(np.float32)
    flat /= np.linalg.norm(flat)
    out = (x - spine) @ flat
    u = np.clip(below / np.maximum(drop, 1e-3), 0, 1)
    bend = .016 * np.sin(5 * u + 2.5 * t) * u
    curtain = np.maximum(np.abs(out - bend) - (.060 - .030 * u), np.maximum(-below, below - drop))
    lengthways = (x - b.astype(np.float32)) @ along - np.linalg.norm(c - b) * 1.0
    curtain = np.maximum(curtain, lengthways)
    d = soft(arm, curtain, .03)
    # Swags between shoulder, elbow and cuff.
    r = (x - a.astype(np.float32)) @ unit(c - a).astype(np.float32)
    swag = ridge(52 * r + 26 * below + 6 * out, .6) * .65 + .35 * ridge(88 * r - 30 * below + 1.3, .8)
    d = d - .0105 * swag * step(-.02, .08, r) * step(.0, -.05, lengthways)
    d = np.maximum(d, lengthways)
    # Hollow cuff with a thick rim.
    inside = soft(chain(x, [b, c + along * .05], [.050, .060]),
                  np.maximum(np.abs(out - bend) - (.044 - .026 * u), np.maximum(-below, below - drop + .016)), .02)
    return np.maximum(d, -np.maximum(inside, -(lengthways + .07)))


def hair(p, head):
    """Long waved hair with a centre parting. head is the centre of the skull."""
    q = p - head.astype(np.float32)
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    side = np.abs(x)
    m = np.stack([side, y, z], -1)
    cap = ball(q, (0, .020, -.018), (.088, .108, .106))
    # The hair leaves the parting, crosses the temples and hides the ears.
    face = ball(q, (0, -.032, .105), (.062, .094, .085))
    cap = np.maximum(cap, -face)
    falls = None
    for path, radii in (
            ([(.012, .112, .046), (.050, .086, .062), (.076, .032, .044), (.084, -.040, .022), (.088, -.105, .018), (.098, -.165, .030), (.104, -.215, .050)],
             [.012, .019, .022, .026, .030, .027, .010]),
            ([(.030, .100, -.02), (.080, .040, -.012), (.090, -.040, -.022), (.096, -.120, -.018), (.108, -.200, -.005)],
             [.026, .030, .034, .036, .014]),
            ([(.030, .090, -.070), (.066, .000, -.072), (.074, -.090, -.072), (.080, -.200, -.060)], [.036, .044, .046, .020]),
            ([(.0, .090, -.080), (.014, .0, -.098), (.018, -.110, -.092), (.018, -.235, -.074)], [.036, .046, .048, .022])):
        tube = chain(m, path, radii)
        falls = tube if falls is None else soft(falls, tube, .030)
    d = soft(cap, falls, .024)
    # Waves run down the strands. On the crown they fan out from the parting.
    down = step(.075, .02, y)
    around = np.arctan2(side, z + .03)
    wave = .55 * np.sin(38 * y + 1.0) + .25 * np.sin(67 * y + 2.4)
    strands = .62 * ridge(17 * around + 1.3 * wave, .6) + .38 * ridge(41 * around + 2.2 * wave + 1, .8)
    comb = ridge(30 * np.arctan2(z + .02, side + .02) + 9 * side, .7)
    d = d - .0052 * (strands * down + .7 * comb * (1 - down))
    d = d + .007 * np.exp(-(x / .005) ** 2) * step(.06, .09, y)
    return np.maximum(d, -ball(q, (0, -.040, .112), (.053, .084, .074)))


def beard(p, chin, mouth):
    q = p - chin.astype(np.float32)
    x, y, z = q[..., 0], q[..., 1], q[..., 2]
    side = np.abs(x)
    d = chain(q, [(0, .006, -.008), (0, -.024, -.002)], [.030, .016])
    for s in (-1, 1):
        m = q * np.array([s, 1, 1], np.float32)
        d = soft(d, chain(m, [(.0, -.004, -.004), (.034, .012, -.026), (.056, .046, -.058), (.063, .085, -.075)], [.024, .021, .015, .007]), .014)
        lip = (mouth - chin)
        d = soft(d, chain(m, [lip + [.002, .0135, .003], lip + [.018, .009, -.002], lip + [.029, -.006, -.012], lip + [.026, -.022, -.014]],
                          [.0052, .0062, .0055, .005]), .006)
    d -= .0024 * ridge(240 * side + 50 * y + 1.6 * np.sin(110 * y), .7)
    gap = ball(q - (mouth - chin).astype(np.float32), (0, -.001, .004), (.017, .005, .012))
    return np.maximum(d, -gap)


def rock(p):
    """Cloud-like mound with the crown of thorns and the chalice in relief."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    r = np.hypot(x, z)
    angle = np.arctan2(x, z)
    profile = np.interp(y, [-.30, -.235, -.225, -.16, -.08, -.01, .03, .05], [.385, .385, .372, .350, .318, .280, .235, .20]).astype(np.float32)
    lumps = (.013 * np.sin(5 * angle + 16 * y) + .010 * np.sin(9 * angle - 22 * y + 1) + .006 * np.sin(17 * angle + 31 * y)) * step(-.215, -.15, y)
    d = np.maximum((r - profile - lumps) * .85, np.maximum(-.30 - y, y - .035 - .3 * lumps))
    c = np.array([0, -.122, 0], np.float32)
    face = profile + lumps
    depth = r - face
    u, v = angle * .335, y - c[1]
    ring = np.hypot(u, v)
    turn_ = np.arctan2(u, v)
    calm = step(.115, .098, ring)
    d = d * (1 - calm) + calm * np.maximum((r - profile - .002) * .85, y - .035)
    for k in (0, 2.1, 4.2):
        strand = np.sqrt((ring - .092 - .009 * np.sin(6 * turn_ + k)) ** 2 + (depth - .012 - .009 * np.cos(6 * turn_ + k)) ** 2) - .0105
        d = np.minimum(d, strand)
    thorn = np.abs(((turn_ * 9 / np.pi + .6 * np.sin(5 * turn_)) % 1) - .5)
    d = np.minimum(d, np.maximum(np.abs(ring - .092) - .026 * (1 - 2.4 * thorn), np.maximum(thorn * .06 - .010, np.abs(depth - .010) - .006)))
    half = np.interp(v, [-.055, -.047, -.040, -.012, -.008, .0, .008, .018, .052], [.032, .030, .009, .007, .012, .012, .010, .024, .030])
    cup = np.maximum(np.abs(u) - half, np.abs(v + .001) - .053)
    round_ = np.sqrt(np.clip(1 - (u / np.maximum(half, 1e-3)) ** 2, 0, 1))
    d = d - step(.004, -.002, cup) * (.012 + .012 * round_)
    host = np.maximum(np.hypot(u, v - .070) - .017, depth - .016)
    rays = np.maximum(np.maximum(ring - .078, .02 - v), np.maximum(np.abs(((turn_ * 14 / np.pi) % 1) - .5) * .016 - .004, depth - .004))
    return np.minimum(np.minimum(d, host), rays)


def heart(p):
    """Height of the heart, its flame and its rays above the robe."""
    x, y = p[..., 0] - .012, p[..., 1] - 1.468
    side = np.abs(x)
    lobes = np.minimum(np.hypot(side - .013, y - .010) - .017, np.maximum(side * .80 - (y + .034) * .62, y - .012))
    flame = np.maximum(np.abs(x + .004 * np.sin(120 * y)) - .011 * (1 - (y - .02) / .034), np.maximum(.018 - y, y - .054))
    angle, ring = np.arctan2(x, y), np.hypot(x, y)
    fan = np.abs(((angle * 8 / np.pi) % 1) - .5) * ring * np.pi / 8
    rays = np.maximum(np.maximum(ring - .078 - .012 * np.cos(8 * angle), .026 - ring), fan - .0055)
    height = np.maximum(.022 * step(.003, -.010, lobes), .015 * step(.002, -.004, flame))
    height = np.maximum(height, .008 * step(.0025, -.0025, rays))
    return height * (p[..., 2] > 0)


# ---------- meshing ----------
def grid(low, high, cell):
    axes = [np.arange(a, b, cell, dtype=np.float32) for a, b in zip(low, high)]
    return np.stack(np.meshgrid(*axes, indexing="ij"), -1)


def carve(field, low, cell, budgets, blur=.6):
    """Marching cubes, then decimated copies that keep the normals of the fine surface."""
    field = gaussian_filter(field.astype(np.float32), blur)
    pad = np.pad(field, 1, constant_values=.05)
    v, f, _, _ = marching_cubes(pad, 0)
    slope = np.stack(np.gradient(pad), -1)
    out = []
    for budget in budgets:
        q, t = shrink(v, f, budget)
        n = np.stack([map_coordinates(slope[..., k], q.T, order=1, mode="nearest") for k in range(3)], -1)
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        a, b, c = q[t[:, 0]], q[t[:, 1]], q[t[:, 2]]
        flat = np.cross(b - a, c - a)
        if (flat * n[t[:, 0]]).sum() < 0:
            t = t[:, ::-1]
        out.append(((q - 1) * cell + np.asarray(low), n, t))
    return out


def shrink(v, f, budget):
    mesh = bpy.data.meshes.new("part")
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set("co", v.astype(np.float32).ravel())
    mesh.loops.add(len(f) * 3)
    mesh.loops.foreach_set("vertex_index", f.astype(np.int32).ravel())
    mesh.polygons.add(len(f))
    mesh.polygons.foreach_set("loop_start", np.arange(0, len(f) * 3, 3, dtype=np.int32))
    mesh.update(calc_edges=True)
    ob = bpy.data.objects.new("part", mesh)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.ratio = min(1, budget / len(f))
    out = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    out.calc_loop_triangles()
    q, t = np.empty(len(out.vertices) * 3, np.float32), np.empty(len(out.loop_triangles) * 3, np.int32)
    out.vertices.foreach_get("co", q)
    out.loop_triangles.foreach_get("vertices", t)
    bpy.data.objects.remove(ob)
    return q.reshape(-1, 3).astype(float), t.reshape(-1, 3)


def figure(quick=False):
    """Two levels of detail, each a list of (points, normals, triangles)."""
    fine = 1.6 if quick else 1
    v, tris, joints = body()
    # Bring the feet together under the hem and stand the body in the robe.
    v[:, 0] -= np.sign(v[:, 0]) * .062 * step(.30, .15, v[:, 1]) * step(.30, .26, np.abs(v[:, 0]))
    v[:, 2] += .035 * step(.30, .15, v[:, 1])
    lift = np.array([0, .02, -.01])
    v, joints = v + lift, {k: p + lift for k, p in joints.items()}
    skin = Skin(v, tris)
    parts = []
    low, cell = (-.72, -.02, -.36), .0062 * fine
    p = grid(low, (.72, 1.70, .46), cell)
    d = robe(p)
    for side in (-1, 1):
        d = soft(d, sleeve(p, joints, side), .035)
    d = d - heart(p)
    parts.append(carve(d, low, cell, (21000, 2300)))
    skull = (joints["eye_l"] + joints["eye_r"]) / 2 + [0, .012, -.075]
    front = v[(np.abs(v[:, 0] - skull[0]) < .012) & (v[:, 1] > skull[1] - .16) & (v[:, 1] < skull[1])]
    mouth = np.array([skull[0], skull[1] - .083, 0])
    mouth[2] = front[np.abs(front[:, 1] - mouth[1]) < .012][:, 2].max()
    chin = np.array([skull[0], skull[1] - .122, 0])
    chin[2] = front[np.abs(front[:, 1] - chin[1]) < .014][:, 2].max() - .006
    low, cell = skull - [.15, .30, .16], .0026 * fine
    p = grid(low, skull + [.15, .17, .17], cell)
    d = np.maximum(skin(p), joints["neck_01"][1] - .01 - p[..., 1])
    # Closed nostrils and carved, half closed eyes.
    for side in "lr":
        eye = joints["eye_" + side]
        d = soft(d, ball(p, eye + EYE, .0150), .002)
        lid = np.maximum(ball(p, eye + EYE, .0168), eye[1] + EYE[1] + .0028 - p[..., 1])
        d = soft(d, lid, .001)
        d = np.minimum(d, ball(p, mouth + [.0180 * (1 if side == "l" else -1), .0235, -.011], .0095))
    d = soft(d, beard(p, chin, mouth), .006)
    d = soft(d, hair(p, skull), .004)
    parts.append(carve(d, low, cell, (13000, 900), .5))
    for side in "lr":
        near = v[np.linalg.norm(v - joints["middle_01_" + side], axis=1) < .13]
        wrist = joints["hand_" + side]
        low, high = near.min(0) - .012, near.max(0) + .012
        p = grid(low, high, .0026 * fine)
        away = unit(joints["middle_01_" + side] - wrist)
        parts.append(carve(np.maximum(skin(p), -((p - wrist) @ away) - .055), low, .0026 * fine, (2600, 260), .4))
        toes = v[(v[:, 1] < .10) & (v[:, 0] * (1 if side == "l" else -1) > 0)]
        low, high = toes.min(0) - .01, toes.max(0) + .01
        p = grid(low, high, .0034 * fine)
        parts.append(carve(skin(p), low, .0034 * fine, (1400, 120), .4))
    low, cell = (-.41, -.31, -.41), .0058 * fine
    p = grid(low, (.41, .06, .41), cell)
    parts.append(carve(rock(p), low, cell, (9000, 700)))
    return [[part[k] for part in parts] for k in (0, 1)]


# ---------- the memorial ----------
TOP = .88            # height of the brick pedestal


def garden(m):
    """Pedestal, marble plaques, gravel, brick edging and the iron fence behind."""
    c = PLACE
    wide = 1 / np.cos(np.radians(30))
    front = np.degrees(np.arctan2(*FACING[[2, 0]]))
    corner = front + 30
    side = .545
    m.lathe("DarkBrick", c, [(0, (side + .02) * wide), (TOP - .13, (side + .02) * wide)], 6, corner)
    m.lathe("TowerBrick", c, [(TOP - .13, (side + .05) * wide), (TOP, (side + .05) * wide)], 6, corner)
    for k in (0, 1, -1):
        a = np.radians(front + 60 * k)
        face = Face(m, (np.cos(a), 0, np.sin(a)), c)
        face.box("Ivory", 0, .43, .40, .56, side + .045, side)
    # Raised kerb of bricks on end, with white gravel inside.
    ring = 1.42
    m.lathe("Gravel", c, [(.0, ring), (.055, ring), (.075, .5)], 6, corner, cap=False)
    for k in range(6):
        a = np.radians(front + 60 * k)
        face = Face(m, (np.cos(a), 0, np.sin(a)), c)
        length = 2 * ring / wide * np.tan(np.radians(30)) * wide / wide + .1
        count = int(length / .115)
        for i in range(count):
            r = (i + .5) * length / count - length / 2
            face.box("DarkBrick" if (i * 7 + k) % 3 else "TowerBrick", r, .055, length / count - .012, .12 + .008 * ((i * 5 + k) % 3), ring / wide + .12, ring / wide)
    # Iron fence round the back three sides.
    for k in (2, 3, 4):
        a = np.radians(front + 60 * k)
        face = Face(m, (np.cos(a), 0, np.sin(a)), c)
        d = 1.30
        half = d * np.tan(np.radians(30))
        for y in (.18, .78):
            face.box("Ink", 0, y, 2 * half, .035, d + .015, d - .015)
        for i in range(13):
            r = -half + (i + .5) * 2 * half / 13
            face.box("Ink", r, .48, .016, .62, d + .008, d - .008)
        arcs = 4
        for i in range(arcs):
            t = np.linspace(0, np.pi, 9)
            r0 = -half + (i + .5) * 2 * half / arcs
            pts = [face.at(r0 + half / arcs * 1.3 * np.cos(x), .52 + .24 * np.sin(x), d) for x in t]
            for p, q in zip(pts, pts[1:]):
                m.beam("Ink", p, q, face.n, .018, .018)
        for s in (-1, 1):
            if s < 0 or k == 4:
                m.lathe("Ink", face.at(s * half, 0, d),
                        [(0, .034), (.92, .034), (.94, .05), (.97, .05), (1.02, .03), (1.10, .0)], 8)


def shrubs(m):
    """Clipped evergreens behind the fence: a dark core with leaf sprays, as in Editor/VillageDetails.cs."""
    rng = np.random.default_rng(1930)
    side = np.cross(UP, FACING)
    for x, z, r, h in ((-1.10, -1.55, .52, 1.25), (-.38, -1.80, .58, 1.55), (.42, -1.78, .56, 1.45), (1.12, -1.50, .50, 1.15)):
        c = PLACE + side * x + FACING * z
        m.lathe("Hedge", c, [(0, r * .55), (h * .25, r * .80), (h * .6, r * .78), (h * .88, r * .45), (h * .97, .05)], 10, smooth=True)
        for _ in range(110):
            a, y = rng.uniform(0, 2 * np.pi), rng.uniform(.10, 1.0) ** .8
            wide = r * np.interp(y, [0, .25, .6, .9, 1], [.65, .92, .90, .58, .15])
            out = np.array([np.cos(a), .25 + 1.1 * max(0, y - .6), np.sin(a)])
            out /= np.linalg.norm(out)
            p = c + np.array([np.cos(a) * wide, y * h, np.sin(a) * wide])
            tip = out * .35 + np.array([rng.uniform(-.7, .7), rng.uniform(.2, 1), rng.uniform(-.7, .7)])
            tip -= out * (tip @ out) * .7
            tip /= np.linalg.norm(tip)
            across = np.cross(tip, out)
            across /= np.linalg.norm(across)
            size = rng.uniform(.15, .22)
            e, f = across * size, tip * size
            quad = [p - e - f, p + e - f, p + e + f, p - e + f]
            uv = [(.014, .014), (.986, .014), (.986, .986), (.014, .986)]
            pick = (0, 1, 2, 0, 2, 3)
            m.add("OplooFoliageHedge", [quad[i] for i in pick], np.tile(out, (6, 1)), [uv[i] for i in pick])


def facing():
    """The figure looks at the lawn in front of the tower."""
    a = np.radians(28)
    return np.array([-np.cos(a), 0, -np.sin(a)])


FACING = facing()


def build(quick=False):
    """Statue meshes per level of detail, in the church frame."""
    # Unity is left handed, so the figure is mirrored here to come out the right way round.
    right = -np.cross(UP, FACING)
    turned = np.stack([right, UP, FACING])
    levels = []
    for level in figure(quick):
        m = Mesh()
        for q, n, t in level:
            world = q @ turned + PLACE + UP * (TOP + .30)
            m.add("StatueStone", world[t[:, ::-1]], (n @ turned)[t[:, ::-1]], np.zeros((len(t), 3, 2)))
        levels.append(m)
    memorial = Mesh()
    garden(memorial)
    shrubs(memorial)
    return levels, memorial


if __name__ == "__main__":
    from unity_meta import write_meta
    levels, memorial = build()
    for name, m in zip(("statue", "statue_far", "memorial"), levels + [memorial]):
        path = os.path.join(OUT, name + ".bytes")
        m.save(path)
        write_meta(path, ROOT)
        print(name, m.count(), "triangles", os.path.getsize(path), "bytes")
