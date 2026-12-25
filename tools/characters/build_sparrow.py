"""Builds the sparrow: one skinned body, two levels of detail and its textures, into Resources/Sparrow.

    python tools/characters/build_sparrow.py      (needs bpy, numpy, pillow, scikit-image)

The animal is sculpted from soft-joined shapes in metres: nose towards +z, y up, standing at rest. Presentation/Sparrow.cs reads it.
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

HEAD_AT, HEAD_SIZE = np.array([0, .655, .425]), 1.13


def on_head(q):
    """The head was drawn at its natural size and is a little larger on the finished animal."""
    return tuple(HEAD_AT + (np.asarray(q, float) - HEAD_AT) * HEAD_SIZE)


# name, parent, joint. The order matches the constants in Sparrow.cs. Limbs first on the left (-x), then on the right.
SPINE = [("Loin", -1, (0, .57, -.06)), ("Pelvis", 0, (0, .575, -.17)), ("Chest", 0, (0, .575, .04)), ("Neck", 2, (0, .605, .27)),
         ("Head", 3, (0, .655, .425)), ("Jaw", 4, on_head((0, .632, .487))), ("Ear L", 4, on_head((-.042, .70, .455))), ("Ear R", 4, on_head((.042, .70, .455))),
         ("Tail 1", 1, (0, .59, -.40)), ("Tail 2", 8, (0, .545, -.52)), ("Tail 3", 9, (0, .47, -.62))]
FORE = [("Scapula", 2, (.068, .60, .205)), ("Humerus", None, (.098, .45, .295)), ("Radius", None, (.104, .385, .19)),
        ("Carpus", None, (.098, .168, .213)), ("Toes", None, (.099, .045, .246))]
HIND = [("Femur", 1, (.082, .545, -.295)), ("Tibia", None, (.112, .368, -.207)), ("Hock", None, (.099, .212, -.402)), ("Hind toes", None, (.10, .045, -.378))]
BONES = list(SPINE)
for limb in (FORE, HIND):
    for side in (-1, 1):
        for name, parent, (x, y, z) in limb:
            BONES.append((name + (" L" if side < 0 else " R"), len(BONES) - 1 if parent is None else parent, (x * side, y, z)))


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


def paw(p, x, y, z):
    """Four toes in front of a pad."""
    d = ball(p, (x, y, z), (.034, .026, .040), 8)
    for off, ahead in ((-.027, .026), (-.010, .040), (.010, .040), (.027, .026)):
        d = smin(d, ball(p, (x + off, y - .004, z + ahead), (.0125, .019, .027), 14), .009)
    return d


def trunk(p):
    """Chest, loin and haunches. p already has x >= 0."""
    d = ball(p, (0, .472, .135), (.108, .158, .255), 7)
    d = smin(d, ball(p, (0, .395, .235), (.058, .078, .105), 12), .05)                       # keel of the breast
    d = smin(d, cone(p, (0, .545, .02), (0, .553, -.24), .076, .078, (.95, 1.08, 1)), .07)      # loin, drawn up behind the ribs
    d = smin(d, ball(p, (0, .545, -.31), (.088, .092, .115), -14), .05)
    d = smin(d, cone(p, (0, .632, .20), (0, .616, -.10), .020, .017), .035)
    d = smin(d, cone(p, (0, .616, -.10), (0, .628, -.31), .017, .020), .035)
    d = smin(d, ball(p, (.050, .612, -.255), (.022, .020, .036), 12), .025)                  # hip bones stand out
    d = smin(d, cone(p, (0, .612, -.33), (0, .590, -.41), .046, .027), .04)
    for a, b, ra, rb in (((0, .59, -.40), (0, .548, -.52), .026, .019), ((0, .548, -.52), (0, .472, -.62), .019, .015), ((0, .472, -.62), (0, .405, -.735), .015, .005)):
        d = smin(d, cone(p, a, b, ra, rb), .014)
    return d


def neck(p):
    d = cone(p, (0, .592, .235), (0, .655, .420), .080, .054, (.84, 1, 1))
    d = smin(d, cone(p, (0, .520, .300), (0, .612, .432), .050, .042, (.9, 1, 1)), .05)
    d = smin(d, cone(p, (.050, .478, .330), (.040, .652, .425), .020, .017), .022)             # the long muscle to the ear
    return smin(d, cone(p, (0, .652, .22), (0, .706, .405), .020, .016), .03)


def skull(p):
    d = ball(p, (0, .667, .470), (.054, .046, .072), 6)
    d = smin(d, ball(p, (.041, .651, .487), (.021, .036, .044), 10, 10), .020)                 # jaw muscle
    d = smin(d, cone(p, (.036, .668, .520), (.050, .664, .465), .010, .010), .012)            # cheek bone
    d = smin(d, cone(p, (0, .655, .525), (0, .643, .676), .041, .0290, (.82, .86, 1)), .022)
    d = smin(d, cone(p, (.0195, .632, .560), (.0165, .627, .682), .0145, .0130), .012)        # lips
    d = smin(d, cone(p, (0, .679, .545), (0, .659, .688), .0125, .0105), .012)                # bridge of the nose
    d = smin(d, ball(p, (0, .650, .698), (.0165, .0135, .0135)), .006)
    d = smin(d, cone(p, (.013, .697, .520), (.044, .690, .505), .0105, .009), .010)            # brow, frowning
    d = smin(d, cone(p, (0, .712, .44), (0, .702, .50), .006, .005), .014)
    d = -smin(-d, ball(p, (.0345, .6735, .5345), (.0135, .0095, .0135), 0, 35), .005)            # eye socket
    d = -smin(-d, cone(p, (.0085, .6485, .7115), (.016, .647, .700), .0038, .0028), .003)          # nostril
    ear = cone(p, (.040, .698, .452), (.063, .786, .424), .0255, .0035, (1, 1, .52))
    ear = -smin(-ear, cone(p, (.041, .704, .470), (.063, .782, .436), .0175, .001, (1, 1, .60)), .004)
    d = smin(d, ear, .014)
    # The roof of the mouth.
    return -smin(-d, cone(p, (0, .612, .535), (0, .608, .70), .024, .015, (.78, 1, 1)), .004)


def jaw(p):
    """Hangs open by about twenty degrees at rest."""
    d = cone(p, (.036, .634, .487), (.017, .588, .598), .0215, .0155, (.75, 1, 1))
    d = smin(d, cone(p, (.017, .588, .598), (.007, .578, .652), .0150, .0140), .008)
    d = smin(d, cone(p, (0, .604, .52), (0, .577, .648), .0140, .0130, (1.9, .78, 1)), .010)
    return d


def fore(p):
    d = ball(p, (.077, .545, .235), (.027, .100, .056), -24, 0, 6)                         # blade
    d = smin(d, cone(p, (.090, .508, .262), (.101, .448, .288), .040, .037), .03)
    d = smin(d, cone(p, (.101, .448, .288), (.105, .388, .200), .038, .031), .02)
    d = smin(d, ball(p, (.100, .445, .205), (.030, .064, .042), 28), .022)                     # triceps
    d = smin(d, cone(p, (.105, .395, .172), (.104, .372, .176), .016, .013), .012)              # point of the elbow
    d = smin(d, cone(p, (.104, .378, .196), (.099, .182, .213), .0365, .0190, (.86, 1, 1.05)), .014)
    d = smin(d, ball(p, (.099, .168, .215), (.0225, .025, .0235)), .012)
    d = smin(d, cone(p, (.099, .160, .213), (.099, .055, .240), .0185, .0185), .010)
    return smin(d, paw(p, .099, .030, .250), .012)


def hind(p):
    d = ball(p, (.083, .475, -.272), (.044, .118, .088), 22, 0, 6)                           # thigh
    d = smin(d, ball(p, (.076, .470, -.335), (.034, .095, .048), 10), .03)                     # and the muscle behind it
    d = smin(d, ball(p, (.108, .372, -.212), (.030, .040, .034)), .028)
    d = smin(d, cone(p, (.110, .362, -.226), (.100, .228, -.385), .036, .0155, (.86, 1, 1)), .022)
    d = smin(d, ball(p, (.102, .335, -.292), (.024, .060, .032), -36), .018)                   # calf
    d = smin(d, cone(p, (.102, .325, -.315), (.099, .226, -.422), .0100, .0110), .016)         # tendon to the heel
    d = smin(d, ball(p, (.099, .212, -.405), (.0185, .025, .021)), .010)
    d = smin(d, cone(p, (.099, .205, -.404), (.100, .058, -.384), .0180, .0180), .010)
    return smin(d, paw(p, .100, .030, -.372), .012)


def ribs(p):
    """Height of the skin over the ribs, and how far the animal is a skeleton there."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    along = z + .42 * (y - .47) - .9 * np.maximum(0, .42 - y) ** 1.3
    on = np.clip((.255 - along) / .07, 0, 1) * np.clip((along + .115) / .06, 0, 1) * np.clip((y - .345) / .05, 0, 1) * np.clip((.60 - y) / .05, 0, 1)
    return .5 + .5 * np.cos(along * 2 * math.pi / .0365), on * np.clip((x - .03) / .04, 0, 1)


def body(p):
    """Signed distance to the skin. The animal is the same on both sides."""
    p = np.asarray(p, np.float32) * (1, 1, 1)
    p[..., 0] = np.abs(p[..., 0])
    p = p.astype(np.float32)
    d = trunk(p)
    d = smin(d, neck(p), .05)
    d = smin(d, fore(p), .026)
    d = smin(d, hind(p), .030)
    q = (HEAD_AT + (p - HEAD_AT) / HEAD_SIZE).astype(np.float32)
    d = smin(d, skull(q) * HEAD_SIZE, .022)
    d = smin(d, jaw(q) * HEAD_SIZE, .006)
    wave, on = ribs(p)
    d = d - on * (wave - .62) * .0062
    # Knobs of the backbone.
    knob = np.exp(-(p[..., 0] / .014) ** 2) * np.clip((p[..., 1] - .57) / .03, 0, 1) * np.clip((.24 - p[..., 2]) / .04, 0, 1) * np.clip((p[..., 2] + .40) / .05, 0, 1)
    return d - knob * (.5 + .5 * np.cos(p[..., 2] * 2 * math.pi / .036)) * .0045


def chunks(f, p, size=400000):
    return np.concatenate([f(p[i:i + size]) for i in range(0, len(p), size)])


def gradient(p, h=.0012):
    ways = np.array([(1, -1, -1), (-1, -1, 1), (-1, 1, -1), (1, 1, 1)], np.float32)
    n = sum(w * chunks(body, p + w * h)[:, None] for w in ways)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def sculpt(step=.0036):
    lo, hi = np.array([0, -.002, -.752]), np.array([.150, .826, .770])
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
    give("Loin", (0, .555, -.12), (0, .53, .0), .085)
    give("Pelvis", (0, .56, -.21), (0, .55, -.35), .085)
    give("Chest", (0, .46, .05), (0, .50, .24), .150)
    give("Neck", (0, .60, .29), (0, .645, .39), .060)
    give("Head", on_head((0, .667, .455)), on_head((0, .650, .69)), .044)
    for i, (a, b) in enumerate((((0, .59, -.41), (0, .55, -.51)), ((0, .54, -.53), (0, .48, -.61)), ((0, .465, -.63), (0, .405, -.735))), 1):
        give(f"Tail {i}", a, b, .02)
    for side, tag in ((-1, " L"), (1, " R")):
        for limb, end, radii in ((FORE, (.099, .030, .300), (.040, .040, .028, .019, .030)), (HIND, (.10, .030, -.325), (.066, .030, .019, .030))):
            at = [q for _, _, q in limb] + [end]
            for k, (name, _, _) in enumerate(limb):
                a, b = np.array(at[k]), np.array(at[k + 1])
                give(name + tag, a + (b - a) * .12, b - (b - a) * .12, radii[k], side)
        give("Ear" + tag, on_head((.045, .725, .447)), on_head((.063, .786, .424)), .018, side)
    # The jaw is whatever lies on the lower side of the mouth.
    q = np.abs(v) * [1, 0, 0] + v * [0, 1, 1]
    q = (HEAD_AT + (q - HEAD_AT) / HEAD_SIZE).astype(np.float32)
    lower = np.clip((chunks(skull, q) - chunks(jaw, q)) / .012 + .5, 0, 1) * np.clip((q[:, 2] - .485) / .03, 0, 1)
    out /= out.sum(1, keepdims=True)
    out *= 1 - lower[:, None]
    out[:, index["Jaw"]] = lower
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


# ---- loose parts: teeth, claws, eyes, tongue and tufts of fur ----
# Where they lie in the texture: x, y, width, height.
STRIP = dict(tuft=(.01, .915, .28, .075), bone=(.32, .915, .16, .075), claw=(.50, .915, .12, .075), eye=(.64, .915, .10, .075), tongue=(.76, .915, .22, .075))
BODY_HIGH = .90


class Extra:
    def __init__(self):
        self.v, self.n, self.uv, self.w, self.t, self.count = [], [], [], [], [], 0

    def add(self, v, uv, tris, w, sheet):
        v, uv, tris = np.asarray(v, float), np.asarray(uv, float), np.asarray(tris, int)
        x, y, wide, high = STRIP[sheet]
        self.v.append(v)
        self.n.append(geometry.normals(v, tris))
        self.uv.append(uv * [wide, high] + [x, y])
        self.w.append(np.broadcast_to(w, (len(v), len(BONES))))
        self.t.append(tris + self.count)
        self.count += len(v)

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


def only(name):
    w = np.zeros(len(BONES))
    w[[n for n, _, _ in BONES].index(name)] = 1
    return w


def fittings(level, skin):
    """level 0 is the close model, 1 the far one."""
    e = Extra()
    rng = np.random.default_rng(21)
    seg = 6 if level == 0 else 3
    for s in (-1, 1):
        def tooth(a, b, r, bone):
            a, b = np.array(on_head(a)), np.array(on_head(b))
            a[0] *= s
            b[0] *= s
            bow = (a + b) / 2 + [0, 0, .003]
            e.spike([a, bow, b], [r, r * .72], only(bone), "bone", seg)
        tooth((.0165, .626, .668), (.0195, .583, .676), .0070, "Head")
        tooth((.0115, .592, .650), (.0150, .628, .660), .0062, "Jaw")
        if level == 0:
            for k, z in enumerate(np.linspace(.555, .652, 6)):
                tooth((.0205 - .002 * k / 5, .625, z), (.0200 - .002 * k / 5, .606 + .004 * (k % 2), z + .003), .0052, "Head")
            for k, t in enumerate(np.linspace(.38, .92, 5)):
                z = .487 + (.598 - .487) * t
                x, y = .036 + (.017 - .036) * t, .634 + (.588 - .634) * t + .010
                tooth((x - .002, y, z), (x - .003, y + .017, z + .003), .0048, "Jaw")
            for x in (.004, .0105):
                tooth((x, .624, .694 - x * .3), (x, .607, .697 - x * .3), .0042, "Head")
                tooth((x * .8, .590, .664 - x * .3), (x * .8, .606, .668 - x * .3), .0036, "Jaw")
        e.ball(np.array(on_head((.0335, .6735, .5325))) * [s, 1, 1], np.array((.0118, .0118, .0118)), only("Head"), "eye", 12 if level == 0 else 6)
        for tag, x, z, name in (("fore", .099, .250, "Toes"), ("hind", .100, -.372, "Hind toes")):
            for off, ahead in ((-.027, .026), (-.010, .040), (.010, .040), (.027, .026)):
                a = np.array([(x + off) * s, .025, z + ahead + .020])
                e.spike([a, a + [off * .1 * s, -.002, .016], a + [off * .16 * s, -.021, .030]], [.0062, .0046], only(f"{name} {'L' if s < 0 else 'R'}"), "claw", seg)
    if level == 0:
        a, b = np.array(on_head((0, .606, .53))), np.array(on_head((0, .597, .655)))
        e.spike([a, a * .6 + b * .4 + [0, .004, 0], a * .2 + b * .8 + [0, .002, 0], b], [.014, .0165, .0125], only("Jaw"), "tongue", 10, .38)

    # Burnt fur stands up along the back, hangs from the tail, the throat and the back of the legs.
    v, n, w = skin
    y, z, x = v[:, 1], v[:, 2], np.abs(v[:, 0])
    zones = [((x < .030) & (y > .60) & (z > -.10) & (z < .36), 150, .070, .85, (0, .42, -1)),
             ((x < .024) & (y > .60) & (z > -.34) & (z <= -.10), 40, .036, .75, (0, .35, -1)),
             ((z > .22) & (z < .40) & (y > .54) & (x > .03), 90, .044, .38, (0, -.25, -1)),
             ((z > .27) & (z < .42) & (y < .55) & (x < .06), 34, .045, .5, (0, -1, -.5)),
             ((z < -.46), 84, .060, .42, (0, -.75, -1)),
             ((z < -.31) & (y > .36) & (y < .52) & (x > .03), 44, .040, .40, (0, -1, -.5)),
             ((z < .175) & (z > .10) & (y > .34) & (y < .44) & (x > .08), 22, .034, .4, (0, -.8, -1)),
             ((y > .675) & (z > .40) & (z < .50) & (x < .03), 16, .026, .5, (0, .3, -1))]
    for on, many, long, lift, way in zones:
        at = np.nonzero(on)[0]
        if not len(at):
            continue
        for i in rng.choice(at, many if level == 0 else many // 3):
            size = long * rng.uniform(.65, 1.25)
            flow = np.array(way, float) + rng.normal(0, .16, 3)
            flow -= n[i] * (flow @ n[i])
            flow /= np.linalg.norm(flow)
            aim = flow * (1 - lift) + n[i] * lift
            aim /= np.linalg.norm(aim)
            a = v[i] - n[i] * .006
            tip = a + aim * size * .55 + (aim * .45 + flow * .55 + [0, -.12, 0]) * size * .5
            thick = (.0052 if level == 0 else .0085) * rng.uniform(.8, 1.3)
            e.spike([a, a + aim * size * .5, tip], [thick, thick * .72], w[i], "tuft", 3)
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

    # Fur lies backwards on the body and down on the legs.
    leg = step(.40, .30, y)
    along_body = noise(p * [1, 1, .07], 330, 3, 2)
    along_leg = noise(p * [1, .07, 1], 330, 4, 2)
    hair = along_body * (1 - leg) + along_leg * leg
    clump = noise(p * [1, 1, .22], 74, 6, 2) * (1 - leg) + noise(p * [1, .22, 1], 74, 7, 2) * leg
    broad, mid, fine = noise(p, 7, 11), noise(p, 26, 12), noise(p, 130, 13)
    # Bare, burnt skin where the fur came off: on the ribs, the haunches and the face.
    wave, on = ribs(q)
    face = step(.50, .56, z)
    bare = step(.50, .60, broad * .62 + mid * .38 + .13 * on + .07 * face - .05 * leg + (clump - .5) * .12)
    raw = step(.60, .70, noise(p, 15, 17) * .8 + mid * .28) * bare

    fur = np.array([.034, .025, .021]) * (.55 + .95 * hair + .35 * (clump - .5))[:, None]
    fur = fur + np.array([.050, .024, .012]) * (step(.55, .75, broad) * hair)[:, None]
    skin = np.array([.085, .047, .038]) * (.62 + .5 * mid + .3 * fine)[:, None]
    flesh = np.array([.21, .030, .021]) * (.55 + .8 * fine)[:, None]
    colour = fur * (1 - bare[:, None]) + skin * bare[:, None]
    colour = colour * (1 - raw[:, None] * .85) + flesh * raw[:, None] * .85
    # Bone shows on the tops of the ribs and at the worst burns.
    bone = on * step(.80, .97, wave) * raw * step(.45, .6, fine + .15)
    colour = colour * (1 - bone[:, None]) + np.array([.36, .29, .20]) * bone[:, None]
    height = (hair * .0011 + clump * .0016) * (1 - bare) + (fine * .0005 + noise(p, 260, 19, 1) * .0004) * bare - raw * .0011

    # Cracks with fire in them: thin lines along the borders of a cell pattern, widest between the ribs.
    warp = p + (np.stack([noise(p, 20, 31), noise(p, 20, 32), noise(p, 20, 33)], 1) - .5) * .05
    a, b = noise(warp, 13, 34, 2), noise(warp, 27, 35, 2)
    line = np.minimum(np.abs(a - .5) / .5, np.abs(b - .5) / .62)
    where = step(.50, .66, noise(p, 6.5, 37, 2) + .13 * on + .04 * step(.34, .5, y) * step(.36, .1, z) - .5 * step(.40, .47, z) - .25 * step(.34, .20, y) - .2 * step(-.36, -.44, z))
    crack = step(.034, .008, line + (fine - .5) * .02) * where
    gap = on * step(.30, .06, wave + (mid - .5) * .5) * step(.46, .62, noise(p, 9, 39, 2) + .02)
    fire = np.maximum(crack, gap * .85)
    around = np.maximum(step(.15, .02, line) * where, on * step(.55, .1, wave) * .6)
    char = around * (1 - fire)
    colour = colour * (1 - .72 * char[:, None])
    height -= fire * .0030 + char * .0007

    # Mouth, nose, eye rims and paws.
    h = (HEAD_AT + (q - HEAD_AT) / HEAD_SIZE).astype(np.float32)
    mouth = step(.0085, .0015, cone(h, (0, .613, .53), (0, .600, .675), .0215, .0160, (.95, .80, 1)))
    colour = colour * (1 - mouth[:, None]) + np.array([.17, .022, .016]) * (.6 + .7 * mid)[:, None] * mouth[:, None]
    nose = step(.006, .001, ball(h, (0, .650, .700), (.0175, .0145, .0135)))
    colour = colour * (1 - nose[:, None]) + np.array([.012, .011, .011]) * nose[:, None]
    socket = step(.022, .011, np.linalg.norm(h - [.0335, .6735, .5325], axis=1))
    colour *= (1 - .8 * socket)[:, None]
    lips = step(.012, .004, np.abs(h[:, 1] - .620)) * step(.54, .57, h[:, 2])
    colour *= (1 - .45 * lips)[:, None]
    low_dirt = step(.17, .02, y)
    colour = colour * (1 - .35 * low_dirt[:, None]) + np.array([.040, .031, .023]) * .35 * low_dirt[:, None]
    blood = step(.55, .66, noise(p, 34, 41) * .7 + .34 * step(.10, .0, np.linalg.norm((h - [0, .615, .67]) * [1, .8, .55], axis=1))) * step(.47, .56, z)
    colour = colour * (1 - .8 * blood[:, None]) + np.array([.085, .006, .005]) * .8 * blood[:, None]

    gloss = .16 + .10 * hair * (1 - bare) + .22 * bare + .24 * raw + .30 * blood + .45 * mouth + .50 * nose - .15 * char
    heat = fire * (.55 + .75 * noise(p, 45, 43, 2))
    glow = np.stack([heat, heat ** 1.7 * .42, heat ** 3 * .10], 1)
    throat = mouth * step(.66, .55, h[:, 2]) * .22
    glow += throat[:, None] * [1, .22, .04]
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

    def tuft(u, w):
        strand = np.repeat(np.interp(np.arange(u.shape[1]), np.arange(0, u.shape[1] + 6, 5), grain.random(len(np.arange(0, u.shape[1] + 6, 5))))[None], u.shape[0], 0)
        c = np.array([.034, .026, .022]) * (.5 + 1.1 * strand * (.5 + .7 * w))[..., None]
        ember = np.clip((w - .86) / .14, 0, 1) ** 2 * (strand > .74)
        return c, ember[..., None] * [.8, .20, .03], np.full(u.shape, .2)

    def ivory(u, w):
        stain = np.clip(1 - w * 1.7, 0, 1)
        c = np.array([.56, .47, .30]) * (1 - stain[..., None]) + np.array([.17, .07, .03]) * stain[..., None]
        return c, np.zeros(c.shape), np.full(u.shape, .62)

    def horn(u, w):
        return np.array([.030, .024, .021]) * (.7 + 1.5 * w)[..., None], np.zeros((*u.shape, 3)), np.full(u.shape, .5)

    def eye(u, w):
        d = np.hypot(u - .5, w - .5) * 2
        slit = np.clip(1 - np.abs(u - .5) * 14, 0, 1) * (d < .6)
        hot = np.clip(1.15 - d, 0, 1) * (1 - .85 * slit)
        return np.array([.10, .03, .01]) * np.ones((*u.shape, 1)), np.stack([hot * 1.6, hot ** 2 * .62, hot ** 3 * .10], -1), np.full(u.shape, .85)

    def tongue(u, w):
        return np.array([.20, .030, .026]) * (.6 + .5 * w)[..., None], (np.clip(.4 - w, 0, 1) * .3)[..., None] * [1, .2, .03], np.full(u.shape, .72)
    for name, make in (("tuft", tuft), ("bone", ivory), ("claw", horn), ("eye", eye), ("tongue", tongue)):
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
        if z[on].mean() > .44 and y[on].mean() > .55:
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
    dense = v, gradient(v.astype(np.float32)), settle(weights(v), tris, 24)
    near = Part()
    near.name = "sparrow"
    near.v, near.uv, near.tris = unwrap(lower(v, tris, 9000))
    from scipy.spatial import cKDTree
    tree = cKDTree(v)

    def dress(part):
        own = geometry.normals(part.v, part.tris)
        part.n = gradient(part.v.astype(np.float32), .003)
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
    shade = geometry.occlusion(near.v, near.tris, near.n, 48, .22)
    C, N, M, G = paint(near.uv, near.tris, near.v, near.n, shade)
    save(C ** (1 / 2.2), "sparrow_albedo.jpg", False)
    save(N * .5 + .5, "sparrow_normal.jpg", True)
    save(np.clip(G, 0, 1) ** (1 / 2.2), "sparrow_glow.jpg", False)
    zero = np.zeros((SIZE, SIZE), np.float32)
    save(np.dstack([zero, M[..., 0], zero, M[..., 1]])[::2, ::2], "sparrow_mask.png", True)
    write(levels)


if __name__ == "__main__":
    main()
