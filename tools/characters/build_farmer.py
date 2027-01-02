"""Builds the zombie farmer out of the infected in dungarees, into Resources/Hollow.

    python tools/characters/build_farmer.py      (needs bpy, numpy, scipy, pillow, scikit-image)

It reads the infected1 that build_zombies.py puts in Build/Characters, so run `build_zombies.py 1` first. The farmer gets a belly, a checked
shirt, darker dungarees, wooden shoes, a cap, a red neckerchief and a pitchfork in his right hand. The new parts use the empty
corner of the texture. Units are metres; Presentation/HollowMesh.cs reads the result after the villagers,
with farmer_hair.png, a copy of the hair of that infected1.
"""
import math
import os
import struct

import bpy  # first: it makes mathutils available
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from skimage.measure import marching_cubes

import build_sparrow as base
import geometry
from build_sparrow import ROOT, ball, chunks, cone, noise, smin, step

HERE = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Hollow")
SOURCE = os.path.join(ROOT, "Build/Characters/infected1")
base.OUT = HERE
base.BODY_HIGH = 1.
FOOT, HEAD, CHEST, HAND = (13, 21), 5, 3, 18
# The empty corner of the texture: x, y and size of the square for the new parts, and two strips beside it.
FREE = (.630, .640, .318)
base.STRIP = dict(wood=(.955, .64, .018, .35), steel=(.978, .64, .018, .35))
base.BONES = [(str(i), 0, None) for i in range(23)]
# Where the shaft runs through the fist, seen from the wrist: fingers down, thumb forward. HollowAnim.cs knows it too.
GRIP = np.array([-.042, -.092, 0])


def read(path):
    data = open(path, "rb").read()
    at = 8 + 23 * (4 + 24 + 36) + 24
    joints = [struct.unpack_from("<i15f", data, 8 + i * 64) for i in range(23)]
    head, levels = data[:at], []
    count, = struct.unpack_from("<i", data, at)
    at += 4
    for _ in range(count):
        points, sets = struct.unpack_from("<ii", data, at)
        at += 8
        v = np.frombuffer(data, "<f4", points * 8, at).reshape(-1, 8).copy()
        at += points * 32
        w = np.frombuffer(data, np.uint8, points * 8, at).reshape(-1, 8).copy()
        at += points * 8
        faces = []
        for _ in range(sets):
            size, = struct.unpack_from("<i", data, at)
            faces.append(np.frombuffer(data, "<u2", size, at + 4).reshape(-1, 3).astype(int))
            at += 4 + size * 2
        levels.append((v, w, faces))
    assert data[:4] == b"OPH2" and at == len(data)
    return head, joints, levels


def write(path, head, levels):
    with open(path, "wb") as f:
        f.write(head + struct.pack("<i", len(levels)))
        for v, w, faces in levels:
            assert len(v) < 65536 - 8
            f.write(struct.pack("<ii", len(v), len(faces)) + v.astype("<f4").tobytes() + w.astype(np.uint8).tobytes())
            for t in faces:
                f.write(struct.pack("<i", t.size) + t.astype("<u2").tobytes())
    base.write_meta(path, ROOT)


# ---- new parts, in the space of the body ----
def clog(p):
    """The right wooden shoe. The left one is its mirror image."""
    p = p - np.array([.190, 0, 0], np.float32)
    d = ball(p, (0, .046, -.022), (.054, .052, .062))
    d = smin(d, ball(p, (0, .046, .110), (.060, .054, .100)), .03)
    d = smin(d, cone(p, (0, .046, .175), (-.004, .098, .262), .034, .010), .035)       # the nose curls up
    d = smin(d, cone(p, (0, .088, .055), (0, .080, .120), .036, .034), .03)            # instep
    d = np.maximum(d, .0005 - p[..., 1])
    sole = np.maximum(np.abs(p[..., 1] - .008) - .008, np.hypot(p[..., 0], np.maximum(np.abs(p[..., 2] - .055) - .085, 0)) - .046)
    arch = ball(p, (0, -.006, .030), (.09, .018, .020))
    d = np.maximum(np.minimum(d, sole), -arch)
    return -smin(-d, ball(p, (0, .118, -.006), (.041, .062, .064), -12), .008)


def cap(p):
    # Dished, and pulled down at the back.
    rim = 1.688 + .16 * (p[..., 2] - .046)
    d = ball(p, (0, 1.716, .036), (.121, .052, .138), 5)
    d = smin(d, ball(p, (0, 1.700, .046), (.096, .050, .114)), .012)
    d = smin(d, ball(p, (0, 1.762, .040), (.013, .008, .013)), .006)                   # button
    d = np.maximum(d, rim - p[..., 1])
    x = p[..., 0]
    edge = np.hypot(x / .092, (p[..., 2] - .110) / .100) - 1
    peak = np.maximum(np.abs(p[..., 1] - (1.704 - .30 * (p[..., 2] - .150) - 2.2 * x * x)) - .0045, edge * .09)
    peak = np.maximum(peak, .100 - p[..., 2])
    return smin(d, peak, .006)


def scarf(p):
    q = p.copy()
    q[..., 1] -= 1.512 - .26 * (p[..., 2] - .030)
    ring = np.hypot(q[..., 0] / .078, (q[..., 2] - .030) / .074)
    angle = np.arctan2(q[..., 0], q[..., 2])
    fold = .004 * np.sin(angle * 5 + q[..., 1] * 260)
    d = np.hypot((ring - 1) * .076, q[..., 1] * .62) - .0135 - fold
    knot = np.array([.0, 1.487, .112])
    d = smin(d, ball(p, knot, (.021, .017, .016)), .008)
    for s, long in ((-1, .085), (1, .070)):
        d = smin(d, cone(p, knot, knot + [s * .042, -long, .018 - .05 * long], .010, .024, (1, 1, .32)), .006)
    return d


def sculpt(f, lo, hi, budget, measure=.0026):
    lo, hi = np.array(lo, float), np.array(hi, float)
    count = np.ceil((hi - lo) / measure).astype(int) + 1
    axes = [lo[k] + np.arange(count[k]) * measure for k in range(3)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1).astype(np.float32).reshape(-1, 3)
    v, tris, *_ = marching_cubes(chunks(f, grid).reshape(count), 0, spacing=(measure,) * 3)
    v += lo
    # Counter-clockwise from outside, as the pig and the sparrow are.
    a, b, c = (v[tris[:, k]] for k in range(3))
    if (np.cross(b - a, c - a) * slope(f, (a + b + c) / 3)).sum() < 0:
        tris = tris[:, ::-1]
    return base.lower(v, tris, budget)


def slope(f, p, h=.0012):
    p = np.asarray(p, np.float32)
    g = np.stack([chunks(f, p + d) - chunks(f, p - d) for d in np.eye(3, dtype=np.float32) * h], 1)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)


PARTS = [(clog, (.120, -.004, -.095), (.260, .130, .285), 1500, 300), (cap, (-.130, 1.64, -.115), (.130, 1.785, .235), 1500, 300),
         (scarf, (-.100, 1.37, -.065), (.100, 1.57, .150), 1500, 260)]


def new_parts():
    """Every part twice: near and far, over the same texture."""
    obs = [sculpt(f, lo, hi, near) for f, lo, hi, near, _ in PARTS]
    joined = bpy.data.meshes.new("parts")
    v, t = [], []
    for ob in obs:
        ob.data.calc_loop_triangles()
        q = np.empty(len(ob.data.vertices) * 3)
        ob.data.vertices.foreach_get("co", q)
        k = np.empty(len(ob.data.loop_triangles) * 3, int)
        ob.data.loop_triangles.foreach_get("vertices", k)
        t.append(k.reshape(-1, 3) + sum(map(len, v)))
        v.append(q.reshape(-1, 3))
    joined.from_pydata(np.concatenate(v).tolist(), [], np.concatenate(t).tolist())
    ob = bpy.data.objects.new("parts", joined)
    bpy.context.scene.collection.objects.link(ob)
    v, uv, tris = base.unwrap(ob)
    kind = np.where(v[:, 1] < .4, 0, np.where(v[:, 1] > 1.6, 1, 2))
    levels = []
    for far in (0, 1):
        group = []
        for k, (f, _, _, near, away) in enumerate(PARTS):
            on = kind[tris[:, 0]] == k
            used, inverse = np.unique(tris[on], return_inverse=True)
            p = base.Part()
            p.name, p.v, p.uv, p.tris, p.w = "part", v[used], uv[used], inverse.reshape(-1, 3), np.ones((len(used), 1))
            if far:
                geometry.decimate(p, away)
            own = geometry.normals(p.v, p.tris)
            p.n = slope(f, p.v)
            off = (p.n * own).sum(1) < .4
            p.n[off] = own[off]
            group.append(p)
        levels.append(group)
    return levels


def fork(level, joint):
    """A hay fork along the thumb of the right fist: z forwards, x across the tines."""
    e = base.Extra()
    seg = 8 if level == 0 else 4
    w = base.only(str(HAND))
    rows = np.linspace(-.62, .70, 9 if level == 0 else 4)
    e.spike([GRIP + [.004 * math.sin(z * 5), .006 * math.sin(z * 3.1 + 1), z] for z in rows] + [GRIP + [0, 0, .705]], [.0165] * len(rows), w, "wood", seg)
    e.spike([GRIP + [0, 0, z] for z in (.66, .70, .78, .80)], [.0205, .0200, .0125], w, "steel", seg)
    for x in (-.093, -.031, .031, .093):
        path = [(0, 0, .765), (x * .55, .002, .790), (x * .92, .001, .835), (x, -.008, .92), (x * 1.02, -.012, 1.02), (x * 1.0, -.004, 1.11), (x, .008, 1.165)]
        radii = [.0085, .0085, .0080, .0072, .0064, .0050]
        if level:
            path, radii = [path[i] for i in (0, 2, 4, 6)], [.0085, .0078, .0062]
        e.spike([GRIP + q for q in path], radii, w, "steel", 6 if level == 0 else 3)
    v, n, uv, w, t = (np.concatenate(q) for q in (e.v, e.n, e.uv, e.w, e.t))
    at, frame = np.array(joint[1:4]), np.array(joint[7:16]).reshape(3, 3)
    return v @ frame.T + at, n @ frame.T, uv, t


def belly(v, trunk):
    """A farmer who ate well. Moves whatever lies over the trunk, buttons and straps too."""
    def push(p):
        x, y, z = p.T
        high = np.exp(-((y - 1.105) / np.where(y > 1.105, .150, .105)) ** 2) * trunk
        out = p.copy()
        out[:, 2] += .078 * high * step(-.05, .11, z) * np.exp(-(x / .17) ** 2) - .012 * high * step(0, -.10, z)
        out[:, 0] += x * .17 * high
        return out
    p, n = v[:, :3].astype(float), v[:, 3:6].astype(float)
    h = 1e-3
    J = np.stack([(push(p + d) - push(p - d)) / (2 * h) for d in np.eye(3) * h], 2)
    v[:, :3] = push(p)
    n = np.linalg.solve(np.swapaxes(J, 1, 2), n[..., None])[..., 0]
    v[:, 3:6] = n / np.linalg.norm(n, axis=1, keepdims=True)


# ---- texture ----
def load(name):
    return np.asarray(Image.open(SOURCE + name)).astype(np.float32)[::-1] / 255


def dress(albedo):
    """A red checked shirt instead of the white one, and dungarees that have seen a stable."""
    size = len(albedo)
    v, u = np.mgrid[0:size, 0:size] / size
    light = albedo.mean(2)
    grey = 1 - np.clip((albedo.max(2) - albedo.min(2)) / .16, 0, 1)
    shirt = (u > .196) & (u < .430) & (v > .410) & (v < .600)
    white = shirt * grey * step(.30, .44, light)
    band = lambda q: step(.42, .50, np.abs((q / .0150) % 2 - 1))
    thin = lambda q: step(.86, .92, np.abs((q / .0150 + .5) % 2 - 1))
    dark = (band(u) + band(v)) / 2
    check = np.array([.52, .085, .065]) * (1 - dark)[..., None] + np.array([.075, .035, .04]) * dark[..., None]
    lines = np.maximum(thin(u), thin(v))[..., None] * .30
    check = check * (1 - lines) + np.array([.62, .50, .34]) * lines
    weave = .92 + .08 * np.sin(u * size * 1.6) * np.sin(v * size * 1.6)
    worn = check * (np.clip(light, .35, 1) ** 1.3 * 1.05 * weave)[..., None]
    albedo[:] = albedo * (1 - white[..., None]) + worn * white[..., None]
    denim = ((u < .64) & (v < .62) & ~shirt) * step(.015, .07, albedo[..., 2] - albedo[..., 0])
    grime = step(.34, .06, v) * .55
    work = albedo * np.array([.60, .66, .74]) * (1 - grime[..., None] * .35)
    albedo[:] = albedo * (1 - denim[..., None]) + work * denim[..., None]


def paint(parts, albedo, normal, mask):
    """The clogs, the cap and the neckerchief, in their own corner."""
    size = len(albedo)
    x0, y0, room = (int(round(k * size)) for k in FREE)
    v, n, uv, tris, kind, count = [], [], [], [], [], 0
    for k, p in enumerate(parts):
        v.append(p.v), n.append(p.n), uv.append(p.uv), tris.append(p.tris + count), kind.append(np.full(len(p.v), k))
        count += len(p.v)
    v, n, uv, tris, kind = map(np.concatenate, (v, n, uv, tris, kind))
    cover, image = geometry.rasterise(room, uv, tris, np.c_[v, n, kind].astype(np.float32))
    cover, image = geometry.dilate(cover, image, 6)
    at = np.nonzero(cover)
    p, low, kind = image[at][:, :3], image[at][:, 3:6], np.round(image[at][:, 6])
    low /= np.maximum(np.linalg.norm(low, axis=1, keepdims=True), 1e-6)
    x, y, z = p.T
    broad, mid, fine = noise(p, 14, 31), noise(p, 55, 32), noise(p, 260, 33)
    colour, height, gloss = np.zeros((len(p), 3)), np.zeros(len(p)), np.full(len(p), .2)

    # Clogs: yellow paint with a red line and black brows, worn to the wood, dirty at the sole.
    on = kind == 0
    grain = noise(p * [1, 1, .10], 170, 34, 2)
    paintwork = np.broadcast_to(np.array([.560, .300, .040]), p.shape).copy()
    line = step(.0042, .0026, np.abs(z - .118 + 18 * (x - .190) ** 2)) * step(.050, .062, y)
    paintwork = paintwork * (1 - line[:, None]) + np.array([.30, .025, .015]) * line[:, None]
    brow = step(.0055, .0035, np.abs(np.hypot((x - .190) * 1.1, (z - .012)) - .062)) * step(.075, .085, y)
    paintwork = paintwork * (1 - brow[:, None]) + np.array([.02, .017, .015]) * brow[:, None]
    chipped = step(.57, .63, mid * .6 + broad * .3 + .16 * step(.20, .26, z) + .10 * step(.03, .0, y))
    wood = np.array([.270, .165, .085]) * (.6 + .8 * grain)[:, None]
    c = paintwork * (.8 + .3 * grain)[:, None] * (1 - chipped[:, None]) + wood * chipped[:, None]
    dirt = np.clip(step(.055, .012, y + (mid - .5) * .05) + .55 * step(.52, .70, broad), 0, 1)
    c = c * (1 - .85 * dirt[:, None]) + np.array([.050, .034, .021]) * .85 * dirt[:, None]
    inner = step(.054, .040, np.hypot(x - .190, (z + .004) * .72)) * step(.030, .050, y) * step(.96, .80, low[:, 1]) * step(.108, .100, y)
    c *= (1 - .8 * inner)[:, None]
    blood = step(.60, .66, noise(p, 28, 35))
    c = c * (1 - .8 * blood[:, None]) + np.array([.10, .008, .006]) * .8 * blood[:, None]
    colour[on], height[on], gloss[on] = c[on], (grain * .0004 - chipped * .0006)[on], (.42 - .22 * chipped - .25 * dirt + .2 * blood)[on]

    # Cap: black wool, greasy at the peak.
    on = kind == 1
    thread = np.sin(x * 2400) * np.sin(z * 2400) * .5 + .5
    c = np.array([.030, .028, .030]) * (.6 + .5 * fine + .35 * thread)[:, None]
    dust = step(.50, .72, broad * .6 + mid * .4)[:, None] * .5
    c = c * (1 - dust) + np.array([.085, .070, .050]) * dust
    seam = step(.0022, .0010, np.abs(x)) * step(1.72, 1.73, y)
    colour[on], height[on], gloss[on] = (c * (1 - .5 * seam)[:, None])[on], (thread * .0004 + mid * .0012 - seam * .001)[on], (.16 + .16 * step(.155, .175, z))[on]

    # Neckerchief: red with white dots.
    on = kind == 2
    a, b = (x + y) / .0165, (x - y + z) / .0165
    dot = step(.24, .17, np.hypot(a - np.round(a), b - np.round(b)))
    c = np.array([.200, .012, .012]) * (.6 + .45 * thread + .2 * fine)[:, None]
    c = c * (1 - dot[:, None] * .8) + np.array([.34, .29, .22]) * dot[:, None] * .8
    stain = step(.46, .62, broad * .6 + mid * .4)[:, None] * .8
    c = c * (1 - stain) + np.array([.050, .016, .012]) * stain
    colour[on], height[on], gloss[on] = c[on], (thread * .0003 + noise(p, 90, 36) * .0018)[on], .15

    shade = np.ones(len(p))
    shade[kind == 0] -= .6 * inner[kind == 0]
    under = (kind == 1) & (low[:, 1] < -.3)
    shade[under] = .45

    def picture(values):
        out = np.zeros((room, room, values.shape[1]), np.float32)
        out[at] = values
        return out
    P, H = picture(p.astype(np.float32)), picture(height[:, None].astype(np.float32))[..., 0]
    du, dv = (np.roll(P, -1, 1) - np.roll(P, 1, 1))[at] / 2, (np.roll(P, -1, 0) - np.roll(P, 1, 0))[at] / 2
    long = np.clip((np.linalg.norm(du, axis=1) + np.linalg.norm(dv, axis=1)) / 2, 1e-4, 2e-3)
    gx, gy = (np.roll(H, -1, 1) - np.roll(H, 1, 1))[at] / 2 / long, (np.roll(H, -1, 0) - np.roll(H, 1, 0))[at] / 2 / long
    core = cover & np.roll(cover, 1, 0) & np.roll(cover, -1, 0) & np.roll(cover, 1, 1) & np.roll(cover, -1, 1)
    bump = np.stack([-np.clip(gx, -.9, .9), -np.clip(gy, -.9, .9), np.ones(len(p))], 1)
    N = picture((bump / np.linalg.norm(bump, axis=1, keepdims=True)).astype(np.float32))
    N[~core] = (0, 0, 1)
    square = slice(y0, y0 + room), slice(x0, x0 + room)
    albedo[square] = np.where(cover[..., None], picture((np.clip(colour, 0, 1) ** (1 / 2.2)).astype(np.float32)), .1)
    normal[square] = N * .5 + .5
    half = len(mask) / size
    M = picture(np.stack([np.zeros(len(p)), shade, np.zeros(len(p)), np.clip(gloss, 0, 1)], 1).astype(np.float32))
    M[~cover] = (0, 1, 0, .2)
    small = M.reshape(room, 1, room, 1, 4)[:, 0, :, 0]
    hx, hy, hr = int(x0 * half), int(y0 * half), int(room * half)
    mask[hy:hy + hr, hx:hx + hr] = small[:hr * 2:2, :hr * 2:2]

    # The strips of the pitchfork.
    for name in ("wood", "steel"):
        a, b, wide, tall = (int(k * size) for k in base.STRIP[name])
        s, t = np.meshgrid((np.arange(wide + 10) - 5) / wide, np.arange(tall) / tall)
        q = np.c_[np.cos(s * 2 * np.pi).ravel() * .16, np.sin(s * 2 * np.pi).ravel() * .16, t.ravel()]
        g = lambda many, seed, stretch=1.: noise(q * [1, 1, stretch], many, seed, 3).reshape(s.shape)
        if name == "wood":
            fibre = g(36, 41, .12)
            c = np.array([.230, .140, .072]) * (.45 + 1.1 * fibre)[..., None]
            grip = np.clip(step(.62, .52, t) * step(.30, .40, t), 0, 1)[..., None]
            c = c * (1 - .35 * grip)
            bump, sm = fibre * .5, .30 + .15 * grip[..., 0]
        else:
            rust = step(.42, .62, g(20, 42) * .7 + g(70, 43) * .3)
            c = np.array([.150, .150, .155]) * (1 - rust[..., None]) + np.array([.135, .050, .020]) * rust[..., None]
            gore = step(.48, .60, g(12, 44) + .25 * t - .1)[..., None]
            c = c * (1 - gore) + np.array([.120, .008, .006]) * gore
            bump, sm = g(70, 45) * .4, .52 - .32 * rust + .15 * gore[..., 0]
        area = slice(b, b + tall), slice(a - 5, a + wide + 5)
        albedo[area] = np.clip(c, 0, 1) ** (1 / 2.2)
        gx, gy = np.gradient(bump, axis=1), np.gradient(bump, axis=0)
        nn = np.stack([-gx * 2, -gy * 2, np.ones_like(gx)], -1)
        normal[area] = nn / np.linalg.norm(nn, axis=-1, keepdims=True) * .5 + .5
        ha, hb, hw, ht = (int(k * half) for k in (a - 5, b, wide + 10, tall))
        mask[hb:hb + ht, ha:ha + hw] = np.dstack([sm * 0, sm * 0 + 1, sm * 0, sm])[:ht * 2:2, :hw * 2:2]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    head, joints, levels = read(SOURCE + ".bytes")
    parts = new_parts()
    out = []
    for level, (v, w, faces) in enumerate(levels):
        skin, hair = faces
        dense = np.zeros((len(v), 23))
        np.add.at(dense, (np.arange(len(v))[:, None], w[:, :4]), w[:, 4:] / 255)
        belly(v, dense[:, [0, 1, 2, 3]].sum(1).clip(0, 1))
        middle, bones = v[skin][..., :3].mean(1), dense[skin].mean(1)
        # The old shoes and the hair under the cap go.
        shoe = (middle[:, 1] < .115) & (np.abs(v[skin][..., 6].mean(1) - .425) < .11) & (v[skin][..., 7].mean(1) > .775) & (bones[:, [13, 14, 21, 22]].sum(1) > .3)
        sock = (v[skin][..., 6].min(1) > .475) & (v[skin][..., 7].max(1) < .815) & (middle[:, 1] < .24)
        skin = skin[~shoe | sock]
        top = v[hair][..., 1].max(1) > 1.693 + .16 * (v[hair][..., 2].mean(1) - .046)
        hair = hair[~top]
        points, weights, tris = [v], [w], [skin]
        count = len(v)

        def add(p, n, uv, t, bone):
            nonlocal count
            points.append(np.c_[p, n, uv].astype(np.float32))
            weights.append(np.tile(np.array([bone, 0, 0, 0, 255, 0, 0, 0], np.uint8), (len(p), 1)))
            tris.append(t + count)
            count += len(p)
        shoe_part, hat, cloth = parts[level]
        room = lambda uv: uv * FREE[2] + FREE[:2]
        add(shoe_part.v, shoe_part.n, room(shoe_part.uv), shoe_part.tris, FOOT[1])
        add(shoe_part.v * [-1, 1, 1], shoe_part.n * [-1, 1, 1], room(shoe_part.uv), shoe_part.tris[:, ::-1], FOOT[0])
        add(hat.v, hat.n, room(hat.uv), hat.tris, HEAD)
        add(cloth.v, cloth.n, room(cloth.uv), cloth.tris, CHEST)
        p, n, uv, t = fork(level, joints[HAND])
        add(p, n, uv, t, HAND)
        v, w, skin = np.concatenate(points), np.concatenate(weights), np.concatenate(tris)
        used = np.unique(np.concatenate([skin.ravel(), hair.ravel()]))
        place = np.full(len(v), -1)
        place[used] = np.arange(len(used))
        out.append((v[used], w[used], [place[skin], place[hair]]))
        print("level", level, "corners", len(used), "triangles", len(skin), len(hair), flush=True)
    write(os.path.join(HERE, "farmer.bytes"), head, out)

    albedo, normal, mask = (load(k) for k in ("_albedo.jpg", "_normal.jpg", "_mask.png"))
    albedo, normal = albedo[..., :3].copy(), normal[..., :3].copy()
    dress(albedo)
    paint(parts[0], albedo, normal, mask)
    base.save(albedo, "farmer_albedo.jpg", False)
    base.save(normal, "farmer_normal.jpg", True)
    base.save(mask, "farmer_mask.png", True)


if __name__ == "__main__":
    main()
