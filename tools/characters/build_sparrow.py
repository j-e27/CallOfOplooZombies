"""Builds the hell mus: one skinned body, two levels of detail and its textures, into Resources/Sparrow.

    python tools/characters/build_sparrow.py      (needs bpy, numpy, pillow, scikit-image)

A house sparrow, two metres long, sculpted from soft-joined shapes in metres: beak towards +z, y up, in flight with
its wings stretched out. The origin is the middle of the body. Every large feather is a thin blade of its own on
the bone that carries it. Presentation/Sparrow.cs reads the result.
"""
import math
import os
import struct
import sys

import bpy  # first: it makes mathutils available
import numpy as np
from PIL import Image
from skimage.measure import marching_cubes

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import geometry  # noqa: E402
from unity_meta import write_meta  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Sparrow")
SIZE = 2048

# name, parent, joint. The order matches the constants in SparrowPose.cs. Limbs first on the left (-x), then on the right.
SPINE = [("Body", -1, (0, 0, 0)), ("Neck", 0, (0, .06, .27)), ("Head", 1, (0, .12, .43)), ("Beak", 2, (0, .075, .545)), ("Tail", 0, (0, .035, -.46))]
WING = [("Upper wing", 0, (.165, .105, .19)), ("Fore wing", None, (.41, .125, .06)), ("Hand", None, (.72, .130, .20))]
LEG = [("Thigh", 0, (.10, -.13, -.10)), ("Shank", None, (.115, -.265, -.055)), ("Foot", None, (.115, -.40, -.13))]
BONES = list(SPINE)
for limb in (WING, LEG):
    for side in (-1, 1):
        for name, parent, (x, y, z) in limb:
            BONES.append((name + (" L" if side < 0 else " R"), len(BONES) - 1 if parent is None else parent, (x * side, y, z)))
WING_TIP = (.93, .125, .10)


# ---- shapes ----
def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def cone(p, a, b, ra, rb, flat=(1, 1, 1)):
    """A capsule whose radius changes along the way. `flat` squeezes its cross section."""
    a, b, f = (np.asarray(q, np.float32) for q in (a, b, flat))
    d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    q = (p - a - t[..., None] * d) / f
    return (np.sqrt((q * q).sum(-1)) - (ra + (rb - ra) * t)) * float(f.min())


def ball(p, c, r, pitch=0., yaw=0., roll=0.):
    """An ellipsoid. pitch tips its +z end down, in degrees."""
    q = p - np.asarray(c, np.float32)
    a, b, g = (math.radians(v) for v in (pitch, yaw, roll))
    rx = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    ry = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    rz = np.array([[math.cos(g), -math.sin(g), 0], [math.sin(g), math.cos(g), 0], [0, 0, 1]])
    q = q @ (ry @ rx @ rz).astype(np.float32)
    r = np.asarray(r, np.float32)
    k0 = np.sqrt(((q / r) ** 2).sum(-1))
    k1 = np.sqrt(((q / (r * r)) ** 2).sum(-1))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-6)


def torso(p):
    """Round as a ball, as a mus is, running out into the root of the tail. p already has x >= 0."""
    d = ball(p, (0, -.010, .045), (.232, .235, .345), 6)
    d = smin(d, ball(p, (0, -.055, .170), (.205, .200, .215), 0), .08)          # the puffed breast
    d = smin(d, cone(p, (0, .020, -.22), (0, .035, -.50), .165, .062, (1.05, .85, 1)), .10)
    d = smin(d, ball(p, (.115, .085, .150), (.085, .075, .150), 0, 14), .06)     # shoulder
    return d


def head(p):
    d = ball(p, (0, .130, .435), (.163, .152, .172), -4)
    d = smin(d, cone(p, (0, .040, .24), (0, .105, .40), .190, .140), .09)        # hardly any neck
    d = smin(d, ball(p, (.078, .088, .470), (.080, .078, .086)), .04)            # cheek
    d = smin(d, cone(p, (.040, .196, .565), (.132, .222, .462), .020, .024), .020)  # frowning brow
    return -smin(-d, ball(p, (.1235, .1560, .528), (.034, .028, .036), 0, 40), .010)  # eye socket


def upper_beak(p):
    d = cone(p, (0, .118, .545), (0, .082, .785), .074, .006, (.90, .84, 1))
    d = smin(d, cone(p, (0, .160, .560), (0, .094, .760), .020, .008), .018)      # ridge
    return -smin(-d, ball(p, (.030, .150, .610), (.007, .006, .014), 14), .004)   # nostril


def lower_beak(p):
    return cone(p, (0, .050, .550), (0, .036, .745), .052, .006, (1.05, .62, 1))


def arm(p):
    """The meat and bone in the front of the wing; the feathers come later."""
    d = cone(p, (.12, .100, .17), (.41, .125, .06), .070, .036, (1, .72, 1))
    d = smin(d, cone(p, (.41, .125, .06), (.72, .130, .20), .036, .026, (1, .8, 1)), .035)
    d = smin(d, cone(p, (.72, .130, .20), WING_TIP, .027, .012, (1, .8, 1)), .02)
    # The skin between shoulder and wrist.
    for z, thick in ((.165, .024), (.125, .024), (.09, .022)):
        d = smin(d, cone(p, (.20, .112, z + .01), (.40 + (.165 - z) * -.6 + .26 * (z > .15), .128, z + .012), thick, .016, (1, .6, 1)), .05)
    return d


def leg(p):
    d = cone(p, (.095, -.110, -.105), (.115, -.262, -.058), .080, .038)
    d = smin(d, cone(p, (.115, -.265, -.055), (.115, -.395, -.128), .0225, .0165), .012)
    return smin(d, ball(p, (.115, -.400, -.128), (.024, .022, .026)), .012)


def body(p):
    """Signed distance to the skin. The bird is the same on both sides."""
    p = np.asarray(p, np.float32) * (1, 1, 1)
    p[..., 0] = np.abs(p[..., 0])
    p = p.astype(np.float32)
    d = smin(torso(p), head(p), .055)
    d = smin(d, arm(p), .050)
    d = smin(d, leg(p), .030)
    d = smin(d, upper_beak(p), .010)
    d = smin(d, lower_beak(p), .005)
    # Ruffled plumage: rows of overlapping tips, standing up a little more on the breast and the nape.
    tip, on = scales(p)
    return d - on * tip * .0085


def scales(p):
    """Height of the plumage, with rounded tips in staggered rows that lie backwards, and where there is plumage."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    turn = np.arctan2(x, y - .02) * np.sqrt(x * x + (y - .02) ** 2 + .004) / .062
    row = z / .050
    best = np.zeros(z.shape, np.float32)
    for k in (0, 1):
        n = np.floor(row) + k
        u = turn + .5 * np.mod(n, 2)
        u = u - np.floor(u) - .5
        t = n - row + .15 + 2.2 * u * u          # from 0 at the tip to 1 at the root
        h = np.where((t > 0) & (t < 1.25), 1 - t * .75, 0)
        best = np.maximum(best, h)
    on = np.clip((.47 - z) / .10, 0, 1) * np.clip((z + .47) / .05, 0, 1) * np.clip((.24 - x) / .05, 0, 1) * np.clip((y + .235) / .03, 0, 1)
    return best, on


def chunks(f, p, size=400000):
    return np.concatenate([f(p[i:i + size]) for i in range(0, len(p), size)])


def gradient(p, h=.0012):
    ways = np.array([(1, -1, -1), (-1, -1, 1), (-1, 1, -1), (1, 1, 1)], np.float32)
    n = sum(w * chunks(body, p + w * h)[:, None] for w in ways)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def sculpt(step=.0050):
    lo, hi = np.array([0, -.450, -.585]), np.array([.960, .315, .815])
    count = np.ceil((hi - lo) / step).astype(int) + 1
    axes = [lo[k] + np.arange(count[k]) * step for k in range(3)]
    out = np.empty(count, np.float32)
    for i, x in enumerate(axes[0]):
        y, z = np.meshgrid(axes[1], axes[2], indexing="ij")
        out[i] = body(np.stack([np.full_like(y, x), y, z], -1))
    whole = np.concatenate([out[:0:-1], out])
    v, tris, *_ = marching_cubes(whole, 0, spacing=(step,) * 3)
    v += [-(count[0] - 1) * step, lo[1], lo[2]]
    a, b, c = (v[tris[:, k]] for k in range(3))
    if (np.cross(b - a, c - a) * gradient(((a + b + c) / 3).astype(np.float32))).sum() < 0:
        tris = tris[:, ::-1]
    # Only the largest piece.
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, label = connected_components(coo_matrix((np.ones(len(tris) * 2), (tris[:, [0, 1]].ravel(), tris[:, [1, 2]].ravel())), (len(v),) * 2), False)
    keep = np.bincount(label).argmax()
    tris = tris[label[tris[:, 0]] == keep]
    used, tris = np.unique(tris, return_inverse=True)
    return v[used], tris.reshape(-1, 3)


# ---- weights ----
def reach(p, a, b, r):
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return np.maximum(np.linalg.norm(p - a - t[:, None] * d, axis=1) - r, 0)


def weights(v):
    """How much every bone moves every point: near bones win, with a soft border."""
    index = {n: i for i, (n, _, _) in enumerate(BONES)}
    out = np.zeros((len(v), len(BONES)))
    m = np.abs(v[:, :1]) * [1, 0, 0] + v * [0, 1, 1]

    def give(name, a, b, r, side=0):
        w = (1 / (reach(m if side else v, a, b, r) + .006)) ** 4
        if side:
            t = np.clip(v[:, 0] * side / .03 + .5, 0, 1)
            w = w * t * t * (3 - 2 * t)
        out[:, index[name]] = w
    give("Body", (0, 0, -.30), (0, -.02, .20), .200)
    give("Neck", (0, .06, .30), (0, .09, .36), .165)
    give("Head", (0, .13, .43), (0, .12, .62), .130)
    give("Tail", (0, .035, -.47), (0, .035, -.54), .060)
    for side, tag in ((-1, " L"), (1, " R")):
        for limb, end, radii in ((WING, WING_TIP, (.045, .032, .024)), (LEG, (.115, -.42, -.13), (.070, .020, .022))):
            at = [q for _, _, q in limb] + [end]
            for k, (name, _, _) in enumerate(limb):
                a, b = np.array(at[k], float), np.array(at[k + 1], float)
                give(name + tag, a + (b - a) * (.30 if k == 0 else .10), b - (b - a) * .10, radii[k], side)
    # The lower beak is whatever lies on the lower side of the mouth.
    q = (np.abs(v) * [1, 0, 0] + v * [0, 1, 1]).astype(np.float32)
    lower = np.clip((chunks(upper_beak, q) - chunks(lower_beak, q)) / .010 + .5, 0, 1) * np.clip((q[:, 2] - .575) / .02, 0, 1)
    out /= out.sum(1, keepdims=True)
    out *= 1 - lower[:, None]
    out[:, index["Beak"]] = lower
    return out


def settle(w, tris, times):
    """Neighbours share their weights, so that the skin bends and does not fold."""
    from scipy.sparse import coo_matrix
    e = np.concatenate([tris[:, [0, 1]], tris[:, [1, 2]], tris[:, [2, 0]]])
    e = np.concatenate([e, e[:, ::-1]])
    m = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(w),) * 2).tocsr()
    m.data[:] = 1
    count = np.maximum(np.asarray(m.sum(1)), 1)
    for _ in range(times):
        w = w * .5 + (m @ w) / count * .5
    return w


# ---- feathers and other loose parts ----
# Where they lie in the texture: x, y, width, height. The bird's skin takes the rest, up to BODY_HIGH.
BODY_HIGH = .70
STRIP = dict(flight=(.01, .715, .13, .27), covert=(.155, .715, .13, .27), bar=(.30, .715, .13, .27), under=(.445, .715, .13, .27), tail=(.59, .715, .13, .27),
             tuft=(.735, .715, .06, .27), bone=(.81, .715, .05, .27), claw=(.875, .715, .05, .27), eye=(.94, .86, .05, .05), tongue=(.94, .715, .05, .12))


class Extra:
    def __init__(self):
        self.v, self.n, self.uv, self.w, self.t, self.count = [], [], [], [], [], 0

    def add(self, v, uv, tris, w, sheet, n=None):
        v, uv, tris = np.asarray(v, float), np.asarray(uv, float), np.asarray(tris, int)
        x, y, wide, high = STRIP[sheet]
        self.v.append(v)
        self.n.append(geometry.normals(v, tris) if n is None else n)
        self.uv.append(uv * [wide, high] + [x, y])
        self.w.append(np.broadcast_to(w, (len(v), len(BONES))))
        self.t.append(tris + self.count)
        self.count += len(v)

    def blade(self, root, way, up, long, wide, w, sheet, rows=5, droop=.06, blunt=.75, mirror=False):
        """One feather: two skins around a raised shaft, bent down a little towards the tip."""
        way, up = np.asarray(way, float), np.asarray(up, float)
        way = way / np.linalg.norm(way)
        up = up - way * (up @ way)
        up /= np.linalg.norm(up)
        side = np.cross(up, way) * (-1 if mirror else 1)
        t = np.linspace(0, 1, rows + 1)
        half = wide / 2 * np.minimum(np.clip(.30 + 2.6 * t, 0, 1), np.sqrt(np.clip((1.0 - t) / (1 - blunt), 0, 1)) * .94 + .06)
        v, uv, n = [], [], []
        for face in (1, -1):
            for i, k in enumerate(t):
                mid = root + way * long * k - up * droop * long * k * k
                for s in (-1, 0, 1):
                    v.append(mid + side * half[i] * s + up * ((.0035 if s == 0 else -.0005) * face + (.004 if s == 0 else 0)))
                    uv.append((.5 + s * .5 * half[i] / (wide / 2), k))
                    n.append(up * face + side * s * .30 + way * droop * k)
        tris = []
        for f in range(2):
            for i in range(rows):
                for s in range(2):
                    a = f * (rows + 1) * 3 + i * 3 + s
                    quad = [(a, a + 3, a + 4), (a, a + 4, a + 1)]
                    tris += quad if (f == 0) != mirror else [q[::-1] for q in quad]
        v, n, tris = np.array(v), np.array(n), np.array(tris)
        # The winding has to agree with the side it is on.
        g = np.cross(v[tris[:, 1]] - v[tris[:, 0]], v[tris[:, 2]] - v[tris[:, 0]])
        bad = (g * n[tris[:, 0]]).sum(1) < 0
        tris[bad] = tris[bad][:, ::-1]
        self.add(v, uv, tris, w, sheet, n / np.linalg.norm(n, axis=1, keepdims=True))

    def spike(self, path, radii, w, sheet, seg=6, flat=1.):
        """A curved horn through a few points."""
        path = np.asarray(path, float)
        rows = []
        for i, p in enumerate(path[:-1]):
            way = path[i + 1] - path[max(i - 1, 0)]
            way /= np.linalg.norm(way)
            side = np.cross(way, (0, 1, 0) if abs(way[1]) < .9 else (0, 0, 1))
            side /= np.linalg.norm(side)
            up = np.cross(side, way)
            a = np.arange(seg) * 2 * math.pi / seg
            rows.append(p + radii[i] * (np.cos(a)[:, None] * side + np.sin(a)[:, None] * up * flat))
        v = np.concatenate(rows + [path[-1:]])
        uv = [((j + .5) / seg, i / len(rows)) for i in range(len(rows)) for j in range(seg)] + [(.5, 1)]
        tris = []
        for i in range(len(rows) - 1):
            for j in range(seg):
                k = (j + 1) % seg
                a, b, c, d = i * seg + j, i * seg + k, i * seg + seg + j, i * seg + seg + k
                tris += [(a, b, d), (a, d, c)]
        top = (len(rows) - 1) * seg
        tris += [(top + j, top + (j + 1) % seg, len(v) - 1) for j in range(seg)]
        tris = np.array(tris)
        g = np.cross(v[tris[:, 1]] - v[tris[:, 0]], v[tris[:, 2]] - v[tris[:, 0]])
        out = v[tris].mean(1) - path[np.minimum(tris.min(1) // seg, len(path) - 1)]
        if (g * out).sum() < 0:
            tris = tris[:, ::-1]
        self.add(v, uv, tris, w, sheet)

    def ball(self, c, r, w, sheet, seg=12):
        rows = [[(math.sin(b) * math.sin(a), math.cos(b), math.sin(b) * math.cos(a)) for a in np.linspace(0, 2 * math.pi, seg, endpoint=False)] for b in np.linspace(.02, math.pi - .02, seg // 2 + 1)]
        q = np.array(rows).reshape(-1, 3)
        tris = []
        for i in range(seg // 2):
            for j in range(seg):
                k = (j + 1) % seg
                a, b, c_, d = i * seg + j, i * seg + k, i * seg + seg + j, i * seg + seg + k
                tris += [(a, c_, d), (a, d, b)]
        self.add(np.asarray(c) + q * r, q[:, [0, 1]] * .5 + .5, tris, w, sheet)


def only(name, other=None, share=0.):
    names = [n for n, _, _ in BONES]
    w = np.zeros(len(BONES))
    w[names.index(name)] = 1 - share
    if other:
        w[names.index(other)] = share
    return w


def plumes():
    """Every feather of the right wing: root, angle outwards from straight back, length, width, weights, group."""
    shoulder, elbow, wrist = (np.array(q) for _, _, q in WING)
    tip = np.array(WING_TIP)
    out = []
    for i in range(4):
        t = (i + .8) / 4.4
        out.append((shoulder + (elbow - shoulder) * t, -9 + 2 * i, .30 + .035 * i, .105, ("Upper wing", "Fore wing", .1 * i)))
    for i in range(9):
        t = i / 8.6
        out.append((elbow + (wrist - elbow) * t, -2 + 15 * t, .435 - .012 * abs(i - 4), .088, ("Fore wing", "Hand", .06 * max(0, i - 5))))
    for i, long in enumerate((.45, .49, .53, .565, .59, .60, .58, .53, .45)):
        t = i / 8
        out.append((wrist + (tip - wrist) * t, 17 + 60 * t ** 1.15, long, .080 - .022 * t, ("Hand", "Fore wing", max(0, .30 - .12 * i))))
    return out


def fittings(level, skin):
    """level 0 is the close model, 1 the far one."""
    e = Extra()
    rng = np.random.default_rng(21)
    rows = 6 if level == 0 else 2
    seg = 6 if level == 0 else 3
    wing = plumes()
    for s in (-1, 1):
        tag = " L" if s < 0 else " R"
        flip = np.array([s, 1, 1])

        def feather(root, angle, long, wide, bones, sheet, lift, tilt=0., droop=.07, blunt=.72):
            a = math.radians(angle)
            way = np.array([math.sin(a), math.tan(math.radians(tilt)), -math.cos(a)])
            a_, b_, share = bones
            e.blade((np.asarray(root) + [0, lift, 0]) * flip, way * flip, (0, 1, 0), long, wide, only(a_ + tag, b_ + tag, share) if b_ else only(a_), sheet, rows, droop, blunt, s < 0)
        for i, (root, angle, long, wide, bones) in enumerate(wing):
            hand = i >= 13
            jit = rng.normal(0, 1, 4)
            back = root - [0, 0, .008]
            # The inner feathers lie over the outer ones.
            feather(back, angle + jit[0] * 1.4, long * (1 + .035 * jit[1]), wide, bones, "flight", -.004 - .0016 * i, -1 + jit[2] * .8, .05 if hand else .10, .62 if hand else .80)
            feather(back + [0, 0, .012], angle + jit[1] * 1.2, long * (.40 if hand else .50), wide * .95, bones, "covert", .012 - .0010 * i, 0, .10)
            if not hand or i % 2 == 0:
                feather(back + [0, 0, .018], angle + jit[2] * 2, long * (.20 if hand else .29), wide * 1.0, bones, "bar", .021 - .0008 * i, 3, .16)
            if level == 0:
                feather(back + [0, 0, .014], angle + jit[3] * 1.2, long * .46, wide * .95, bones, "under", -.017 - .0014 * i, -2, .02)
        for i in range(6):
            t = (i + .5) / 6
            feather((.004 + .040 * t, .040, -.47), 2 + 19 * t, .47 + .035 * t, .085, ("Tail", None, 0), "tail", -.003 * i, -1, .03, .84)
            if i % 2 == 0:
                feather((.004 + .040 * t, .055, -.44), 2 + 17 * t, .20, .085, ("Tail", None, 0), "covert", .003 - .003 * i, -4, .03)

        # Three toes in front and one behind, each with a long talon.
        foot = np.array([.115, -.402, -.128])
        for ang, long in ((-24, .105), (2, .125), (28, .105), (182, .085)):
            a = math.radians(ang)
            way = np.array([math.sin(a), 0, math.cos(a)])
            joint, end = foot + way * long * .55 + [0, .012, 0], foot + way * long + [0, -.012, 0]
            e.spike([foot * flip, joint * flip, end * flip, (end + way * .012) * flip], [.0165, .0150, .0125], only("Foot" + tag), "claw", seg, 1)
            e.spike([(end - way * .012) * flip, (end + way * .040 + [0, .004, 0]) * flip, (end + way * .070 + [0, -.022, 0]) * flip, (end + way * .078 + [0, -.060, 0]) * flip],
                    [.0125, .0115, .0072], only("Foot" + tag), "bone", seg, 1)

        # Teeth along the cutting edges: no mus ever had these.
        def tooth(a, b, r, bone):
            a, b = np.array(a) * flip, np.array(b) * flip
            e.spike([a, (a + b) / 2 + [0, 0, .003], b], [r, r * .7], only(bone), "bone", seg)
        for k, t in enumerate(np.linspace(.08, .86, 7 if level == 0 else 3)):
            wide = .056 * (1 - t) + .008
            z = .575 + .195 * t
            tooth((wide * .86, .098 - .010 * t, z), (wide * .84, .070 - .006 * t, z + .006), .0088 - .003 * t, "Head")
            if t < .8:
                tooth((wide * .74, .066 - .020 * t, z - .010), (wide * .72, .092 - .022 * t, z - .004), .0078 - .003 * t, "Beak")
        e.ball(np.array([.1215, .1560, .5255]) * flip, np.array((.030, .027, .032)), only("Head"), "eye", 14 if level == 0 else 6)
    if level == 0:
        e.spike([(0, .070, .550), (0, .078, .620), (0, .070, .680), (0, .066, .715)], [.022, .021, .012], only("Beak"), "tongue", 8, .4)

    # Loose feathers stand up on the crown and the nape and hang from the breast, the thighs and the rump.
    v, n, w = skin
    y, z, x = v[:, 1], v[:, 2], np.abs(v[:, 0])
    zones = [((y > .235) & (z > .36) & (z < .53) & (x < .09), 34, .085, .60, (0, .35, -1)),
             ((y > .13) & (z > .20) & (z < .38) & (x < .13), 60, .085, .42, (0, .2, -1)),
             ((y > .10) & (z > -.25) & (z < .20) & (x < .15), 60, .075, .22, (0, .1, -1)),
             ((y < -.02) & (z > .22) & (z < .42) & (x < .15), 80, .075, .42, (0, -.4, -1)),
             ((y < -.15) & (z > -.15) & (z < .25) & (x < .16), 70, .070, .38, (0, -.4, -1)),
             ((y < -.10) & (y > -.25) & (z > -.20) & (z < .02) & (x > .05) & (x < .20), 60, .075, .40, (0, -1, -.6)),
             ((x > .13) & (y > -.12) & (y < .06) & (z > -.25) & (z < .30) & (x < .25), 60, .070, .25, (0, -.2, -1)),
             ((z > .38) & (z < .50) & (y < .06) & (x > .06), 40, .055, .35, (0, -.4, -1)),
             ((z < -.36) & (z > -.52), 50, .080, .22, (0, 0, -1))]
    for on, many, long, lift, flow in zones:
        at = np.nonzero(on & (v[:, 2] < .53))[0]
        if not len(at):
            continue
        for i in rng.choice(at, many if level == 0 else many // 4):
            size = long * rng.uniform(.7, 1.3)
            way = np.array(flow, float) + rng.normal(0, .15, 3)
            way -= n[i] * (way @ n[i])
            way /= np.linalg.norm(way)
            aim = way * (1 - lift) + n[i] * lift
            e.blade(v[i] - n[i] * .006, aim, n[i], size, size * rng.uniform(.30, .46), w[i], "tuft", 2 if level == 0 else 1, .14, .35)
    return [np.concatenate(q) for q in (e.v, e.n, e.uv, e.w, e.t)]


# ---- texture ----
def noise(p, scale, seed, octaves=3):
    global _noise
    if "_noise" not in globals():
        # The same noise as the infected, without the packages which that script needs.
        source = open(os.path.join(HERE, "build_zombies.py")).read()
        part = source[source.index("def noise("):source.index("def step(")]
        space = {"np": np}
        exec(part, space)
        _noise = space["noise"]
    return _noise(p, scale, seed, octaves)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def paint(uv, tris, v, n, shade):
    """Colour, normals, mask and glow for the skin, plus the strip with the loose parts."""
    cover, image = geometry.rasterise(SIZE, uv, tris, np.c_[v, n, shade].astype(np.float32))
    solid = cover.copy()
    cover, image = geometry.dilate(cover, image, 10)
    at = np.nonzero(cover)
    p, low, ao = image[at][:, :3], image[at][:, 3:6], image[at][:, 6]
    low /= np.maximum(np.linalg.norm(low, axis=1, keepdims=True), 1e-6)
    # Put every texel on the sculpted skin and take its true direction there.
    for _ in range(2):
        g = gradient(p.astype(np.float32))
        p = p - g * chunks(body, p.astype(np.float32))[:, None]
    high = gradient(p.astype(np.float32))
    high[(high * low).sum(1) < .2] = low[(high * low).sum(1) < .2]
    q = np.c_[np.abs(p[:, 0]), p[:, 1:]].astype(np.float32)
    x, y, z = q.T

    # The markings of a cock sparrow, burnt: grey crown, chestnut nape, pale cheek, black bib and a streaked back.
    tip, on = scales(q)
    broad, mid, fine = noise(p, 7, 11), noise(p, 26, 12), noise(p, 130, 13)
    barb = noise(p * [1, 1, .10], 300, 3, 2)
    wobble = (mid - .5) * .05
    grey, chestnut, soot = np.array([.058, .052, .050]), np.array([.150, .050, .020]), np.array([.016, .012, .011])
    ash, buff = np.array([.520, .470, .410]), np.array([.150, .105, .070])
    colour = np.broadcast_to(grey * 1.05, p.shape).copy()

    def lay(tint, amount):
        nonlocal colour
        colour = colour * (1 - amount[:, None]) + np.asarray(tint) * amount[:, None]
    back = step(.015, .075, y + wobble) * step(.36, .28, z)
    lay(chestnut * .75, back)
    streak = step(.10, .45, np.cos(x * 2 * math.pi / .072) + (mid - .5) * 1.1)
    lay(soot, back * streak * .9)
    lay(buff, back * step(-.55, -.95, np.cos(x * 2 * math.pi / .072) + (mid - .5) * .6) * .5)
    lay(buff * .9, step(.02, -.05, y + wobble) * step(.30, .15, z) * .45)
    on_head = step(.31, .36, z + wobble * .5)
    lay(ash, on_head * step(.155, .120, y + wobble * .4))
    lay(chestnut, step(.17, .22, z) * step(.055, .100, x + wobble) * step(.10, .13, y + wobble * .5) * (1 - step(.50, .53, z)))
    lay(grey * .9, step(.20, .27, z) * step(.100, .070, x + wobble * .6) * step(.17, .20, y))
    bib = step(.095, .060, x + wobble * .8 - .08 * step(.34, .20, z) * step(-.02, -.10, y)) * step(.075, .045, y + wobble * .3) * step(.17, .23, z) * step(.60, .56, z)
    lay(soot, bib)
    mask = step(.075, .035, np.linalg.norm((q - np.array([.120, .148, .545], np.float32)) * [1, 1.6, .9], axis=1) + wobble * .4)
    lay(soot, mask)
    # Each small feather is darker at its root, with a pale worn edge.
    colour *= (1 - on * .55 * tip + .10 * (barb - .5) * 4)[:, None]
    colour *= (.72 + .56 * barb)[:, None]
    # Burnt, bare patches with raw flesh.
    bare = step(.60, .68, broad * .66 + mid * .34 + .03 * on) * on * step(.03, -.06, y)
    lay(np.array([.110, .022, .016]) * 1.0, bare * .85)
    colour *= (.75 + .5 * fine)[:, None]
    char = step(.52, .70, noise(p, 11, 17) * .7 + mid * .3) * on
    lay(soot, char * .55)

    # Fire shows between the feathers of the breast and in cracks along the flanks.
    warp = p + (np.stack([noise(p, 20, 31), noise(p, 20, 32), noise(p, 20, 33)], 1) - .5) * .06
    a, b = noise(warp, 9, 34, 2), noise(warp, 19, 35, 2)
    line = np.minimum(np.abs(a - .5) / .5, np.abs(b - .5) / .62)
    where = step(.44, .60, noise(p, 5, 37, 2) + .16 * step(.05, -.10, y) - .25 * step(.06, .14, y)) * on
    crack = step(.045, .008, line + (fine - .5) * .02) * where
    gap = on * step(.30, .02, tip) * step(.52, .66, noise(p, 7, 39, 2)) * step(.03, -.05, y)
    fire = np.maximum(crack, gap * .8)
    around = step(.18, .03, line) * where
    lay(soot * .6, around * (1 - fire) * .8)
    height = (barb * .0010 + fine * .0004) * on - fire * .0025 - bare * .0010

    # Beak, mouth, eyes and legs.
    horn = np.minimum(chunks(upper_beak, q), chunks(lower_beak, q))
    beak = step(.007, .001, horn) * step(.555, .575, z)
    lay(np.array([.022, .020, .020]) * 1.0, beak)
    colour += (beak * step(.70, .80, z) * .05)[:, None] * [1, .85, .6]
    inner = beak * step(-.25, .35, np.where(chunks(upper_beak, q) < chunks(lower_beak, q), -high[:, 1], high[:, 1])) * step(.115, .100, y) * step(.050, .035, x)
    lay(np.array([.17, .018, .012]), inner)
    socket = step(.048, .030, np.linalg.norm(q - np.array([.1235, .1560, .528], np.float32), axis=1))
    lay(soot * .5, socket)
    shin = step(-.235, -.265, y) * step(.17, .14, x)
    lay(np.array([.070, .034, .026]) * 1.0, shin)
    ring = np.cos(y * 2 * math.pi / .017)
    colour *= (1 - shin * .45 * step(.4, .95, ring))[:, None]
    height -= shin * step(.4, .95, ring) * .0012
    blood = step(.58, .70, noise(p, 24, 41) * .7 + .42 * step(.16, .0, np.linalg.norm((q - np.array([0, .05, .66], np.float32)) * [1, .8, .6], axis=1)))
    lay(np.array([.085, .006, .005]), blood * .8 * np.maximum(step(.40, .50, z), shin))

    gloss = .20 + .12 * barb * on + .25 * bare + .34 * beak + .15 * inner + .25 * blood + .12 * shin - .10 * char
    heat = fire * (.55 + .75 * noise(p, 45, 43, 2))
    glow = np.stack([heat, heat ** 1.7 * .42, heat ** 3 * .10], 1)
    glow += (inner * step(.70, .57, z) * .55)[:, None] * [1, .24, .04]
    glow += (socket * .10)[:, None] * [1, .25, .03]

    def picture(values):
        out = np.zeros((SIZE, SIZE, values.shape[1]), np.float32)
        out[at] = values
        return out
    # The frame of the texture in space, from how the position changes over it.
    P = picture(p.astype(np.float32))
    du, dv = (np.roll(P, -1, 1) - np.roll(P, 1, 1))[at] / 2, (np.roll(P, -1, 0) - np.roll(P, 1, 0))[at] / 2
    size = np.clip((np.linalg.norm(du, axis=1) + np.linalg.norm(dv, axis=1)) / 2, 2e-4, 3e-3)
    t = du - low * (du * low).sum(1)[:, None]
    t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
    b = np.cross(low, t)
    b *= np.where((b * dv).sum(1) < 0, -1, 1)[:, None]
    H = picture(height[:, None].astype(np.float32))[..., 0]
    gx, gy = (np.roll(H, -1, 1) - np.roll(H, 1, 1))[at] / 2 / size, (np.roll(H, -1, 0) - np.roll(H, 1, 0))[at] / 2 / size
    nz = np.maximum((high * low).sum(1), .25)
    tx, ty = (high * t).sum(1) / nz - np.clip(gx, -1.2, 1.2), (high * b).sum(1) / nz - np.clip(gy, -1.2, 1.2)
    # Texels at the rim of an island have no neighbours to measure from.
    core = solid & np.roll(solid, 1, 0) & np.roll(solid, -1, 0) & np.roll(solid, 1, 1) & np.roll(solid, -1, 1)
    bump = np.stack([tx, ty, np.ones_like(tx)], 1)
    bump /= np.linalg.norm(bump, axis=1, keepdims=True)
    N = picture(bump.astype(np.float32))
    N[~core] = 0
    core, N = geometry.dilate(core, N, 11)
    N[~core] = (0, 0, 1)
    C, G = picture(colour.astype(np.float32)), picture(glow.astype(np.float32))
    M = picture(np.stack([np.clip(ao, 0, 1) * (1 - .35 * fire), np.clip(gloss, 0, 1)], 1).astype(np.float32))

    # The strip.
    M[int(BODY_HIGH * SIZE):] = (1, .3)

    def sheet(name):
        x0, y0, wide, tall = (int(q * SIZE) for q in STRIP[name])
        u, w = np.meshgrid((np.arange(wide) + .5) / wide, (np.arange(tall) + .5) / tall)
        return (slice(y0, y0 + tall), slice(x0, x0 + wide)), u, w

    def fill(name, make):
        area, u, w = sheet(name)
        c, gl, sm = make(u, w)
        # A margin, so that smaller versions of the picture do not mix.
        ys, xs = area
        pad = 9
        C[ys.start - pad:ys.stop + pad, xs.start - pad:xs.stop + pad] = np.pad(c, ((pad, pad), (pad, pad), (0, 0)), "edge")
        G[ys.start - pad:ys.stop + pad, xs.start - pad:xs.stop + pad] = np.pad(gl, ((pad, pad), (pad, pad), (0, 0)), "edge")
        M[ys.start - pad:ys.stop + pad, xs.start - pad:xs.stop + pad, 1] = np.pad(sm, pad, "edge")
    grain = np.random.default_rng(9)

    def vane(u, w, base, edge, worn, coal, barbs=38):
        """A feather: shaft, slanting barbs, a rufous outer edge, splits and a scorched tip."""
        off = np.abs(u - .5) * 2
        slant = np.sin((w * 5.2 - off * .55) * barbs) * .5 + .5
        speck = np.repeat(np.repeat(grain.random((u.shape[0] // 6 + 1, u.shape[1] // 3 + 1)), 6, 0), 3, 1)[:u.shape[0], :u.shape[1]]
        c = np.asarray(base) * (.62 + .45 * slant + .35 * speck)[..., None]
        rim = step(.40, .92, (u - .5) * 2 + (speck - .5) * .3)
        c = c * (1 - rim[..., None] * .85) + np.asarray(edge) * rim[..., None] * .85 * (.7 + .5 * slant)[..., None]
        pale = step(worn[0], worn[0] + .07, w + (speck - .5) * .05 - off * .05)
        c = c * (1 - pale[..., None]) + np.asarray(worn[1]) * pale[..., None] * (.7 + .4 * slant)[..., None]
        split = step(.965, .995, np.sin((w * 5.2 - off * .55) * 5.3 + 1.3) * .5 + .5) * step(.25, .5, off)
        c *= (1 - .85 * split)[..., None]
        shaft = step(.075, .03, off)
        c = c * (1 - shaft[..., None]) + np.array([.10, .055, .035]) * shaft[..., None]
        scorch = step(.82, 1, w + (speck - .5) * .12 + off * .06)
        c *= (1 - .85 * scorch * (1 if coal else 0))[..., None]
        hot = (step(.05, .015, off) * step(.85, .15, w) * .55 + split * .35 * step(.2, .6, w) + step(.93, 1.0, w + (speck - .5) * .16 + off * .05) * .9) * coal
        return c, np.stack([hot, hot ** 1.6 * .36, hot ** 3 * .07], -1), np.full(u.shape, .30)

    def ivory(u, w):
        stain = np.clip(1 - w * 1.5, 0, 1)
        c = np.array([.42, .34, .22]) * (1 - stain[..., None]) + np.array([.05, .028, .020]) * stain[..., None]
        red = step(.55, .9, w)[..., None] * .55
        return c * (1 - red) + np.array([.12, .010, .008]) * red, np.zeros(c.shape), np.full(u.shape, .62)

    def toe(u, w):
        ring = step(.3, .9, np.cos(w * 2 * math.pi * 7))
        return np.array([.075, .036, .028]) * (1.1 - .6 * ring)[..., None], np.zeros((*u.shape, 3)), np.full(u.shape, .42)

    def eye(u, w):
        d = np.hypot(u - .5, w - .5) * 2
        pupil = step(.34, .22, d)
        hot = step(1.05, .55, d) * (1 - .97 * pupil) * (.75 + .25 * np.cos(np.arctan2(w - .5, u - .5) * 14))
        return np.array([.05, .012, .005]) * np.ones((*u.shape, 1)), np.stack([hot, hot ** 2 * .30, hot ** 3 * .02], -1), np.full(u.shape, .85)

    def tongue(u, w):
        return np.array([.20, .030, .026]) * (.6 + .5 * w)[..., None], (np.clip(.4 - w, 0, 1) * .5)[..., None] * [1, .2, .03], np.full(u.shape, .72)
    rust, pale = np.array([.150, .052, .022]), np.array([.330, .295, .250])
    fill("flight", lambda u, w: vane(u, w, (.026, .020, .018), rust * .8, (2, pale), 1))
    fill("covert", lambda u, w: vane(u, w, (.030, .021, .018), rust * 1.1, (2, pale), .35))
    fill("bar", lambda u, w: vane(u, w, rust * .9, rust, (.66, pale), 0))
    fill("under", lambda u, w: vane(u, w, (.075, .066, .060), (.10, .085, .075), (2, pale), .55))
    fill("tail", lambda u, w: vane(u, w, (.022, .017, .016), (.075, .040, .025), (2, pale), 1))
    fill("tuft", lambda u, w: vane(u, w, (.050, .036, .030), (.070, .040, .028), (.80, (.12, .09, .07)), 0, 20))
    for name, make in (("bone", ivory), ("claw", toe), ("eye", eye), ("tongue", tongue)):
        fill(name, make)
    return C, N, M, G


def save(image, name, linear):
    path = os.path.join(OUT, name)
    Image.fromarray((np.clip(image, 0, 1)[::-1] * 255 + .5).astype(np.uint8)).save(path, **({} if name.endswith("png") else dict(quality=92, subsampling=0)))
    write_meta(path, ROOT, linear=linear)


def lower(v, tris, budget):
    mesh = bpy.data.meshes.new("h")
    mesh.from_pydata(v.tolist(), [], tris.tolist())
    ob = bpy.data.objects.new("h", mesh)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.ratio = budget / len(tris)
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ob.modifiers.clear()
    ob.data = mesh
    return ob


def unwrap(ob):
    """Texture coordinates; the head gets more room than the rest."""
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.003, area_weight=.4, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    mesh = ob.data
    mesh.calc_loop_triangles()
    loops = np.empty(len(mesh.loops), int)
    mesh.loops.foreach_get("vertex_index", loops)
    uv = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    co = np.empty(len(mesh.vertices) * 3)
    mesh.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    # Grow the islands of the head, then pack again.
    group = island(uv, loops, mesh)
    z, y = co[loops][:, 2], co[loops][:, 1]
    for k in np.unique(group):
        on = group == k
        if z[on].mean() > .40:
            uv[on] = uv[on].mean(0) + (uv[on] - uv[on].mean(0)) * 1.75
    mesh.uv_layers.active.data.foreach_set("uv", uv.astype(np.float32).ravel())
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=.003, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    out = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", out)
    uv = out.reshape(-1, 2)
    uv = (uv - uv.min(0)) / (uv.max(0) - uv.min(0)).max() * .994 + .003
    uv[:, 1] *= BODY_HIGH / max(uv[:, 1].max(), 1e-6) if uv[:, 1].max() > BODY_HIGH else 1
    tris = np.empty(len(mesh.loop_triangles) * 3, int)
    mesh.loop_triangles.foreach_get("loops", tris)
    corner = np.c_[loops, np.round(uv * 8192)].astype(np.int64)
    _, first, inverse = np.unique(corner, axis=0, return_index=True, return_inverse=True)
    return co[loops[first]], uv[first], inverse.reshape(-1)[tris].reshape(-1, 3)


def island(uv, loops, mesh):
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    key = np.c_[loops, np.round(uv * 1e5)].astype(np.int64)
    _, same = np.unique(key, axis=0, return_inverse=True)
    same = same.reshape(-1)
    links = np.concatenate([[(p.loop_indices[0], k) for k in p.loop_indices] for p in mesh.polygons])
    count = same.max() + 1
    _, label = connected_components(coo_matrix((np.ones(len(links)), (same[links[:, 0]], same[links[:, 1]])), (count, count)), False)
    return label[same]


def write(levels):
    """Little endian: see Presentation/Sparrow.cs for the reader."""
    path = os.path.join(OUT, "sparrow.bytes")
    with open(path, "wb") as f:
        f.write(b"OPD1" + struct.pack("<i", len(BONES)))
        for _, parent, at in BONES:
            f.write(struct.pack("<i3f", parent, *at))
        f.write(struct.pack("<i", len(levels)))
        for v, n, uv, w, tris in levels:
            order = np.argsort(-w, 1)[:, :4]
            share = np.take_along_axis(w, order, 1)
            share = np.round(share / share.sum(1, keepdims=True) * 255)
            share[:, 0] += 255 - share.sum(1)
            f.write(struct.pack("<ii", len(v), tris.size))
            f.write(np.c_[v, n, uv].astype("<f4").tobytes())
            f.write(np.c_[order, share].astype(np.uint8).tobytes())
            f.write(tris.astype("<u2").tobytes())
            assert len(v) < 65536
    write_meta(path, ROOT)


class Part:
    pass


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    write_meta(OUT, ROOT)
    v, tris = sculpt()
    print("sculpted", len(tris), v.min(0).round(3), v.max(0).round(3), flush=True)
    dense = v, gradient(v.astype(np.float32)), settle(weights(v), tris, 10)
    near = Part()
    near.name = "sparrow"
    near.v, near.uv, near.tris = unwrap(lower(v, tris, 9000))
    from scipy.spatial import cKDTree
    tree = cKDTree(v)

    def dress(part):
        own = geometry.normals(part.v, part.tris)
        part.n = gradient(part.v.astype(np.float32), .006)
        off = (part.n * own).sum(1) < .5
        part.n[off] = own[off]
        part.w = dense[2][tree.query(part.v)[1]]
    dress(near)
    levels = []
    for k in range(2):
        part = near
        if k:
            part = Part()
            part.name, part.v, part.uv, part.tris, part.w = "far", near.v, near.uv, near.tris, near.w
            geometry.decimate(part, 2000)
            dress(part)
        e = fittings(k, dense)
        levels.append([np.concatenate([a, b]) for a, b in zip((part.v, part.n, part.uv, part.w), e[:4])] + [np.concatenate([part.tris, e[4] + len(part.v)])])
        print("level", k, "corners", len(levels[-1][0]), "triangles", len(levels[-1][4]), flush=True)
    shade = geometry.occlusion(near.v, near.tris, near.n, 48, .30)
    C, N, M, G = paint(near.uv, near.tris, near.v, near.n, shade)
    save(C ** (1 / 2.2), "sparrow_albedo.jpg", False)
    save(N * .5 + .5, "sparrow_normal.jpg", True)
    save(np.clip(G, 0, 1) ** (1 / 2.2), "sparrow_glow.jpg", False)
    zero = np.zeros((SIZE, SIZE), np.float32)
    save(np.dstack([zero, M[..., 0], zero, M[..., 1]])[::2, ::2], "sparrow_mask.png", True)
    write(levels)


if __name__ == "__main__":
    main()
