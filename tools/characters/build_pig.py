"""Builds the hell pig: one skinned body, two levels of detail and its textures, into Resources/Pig.

    python tools/characters/build_pig.py      (needs bpy, numpy, pillow, scikit-image)

A farm pig of a metre and a half from snout to rump, sculpted from soft-joined shapes in metres: snout towards +z, y up,
standing on y = 0 with the origin under its middle. It shares the tools and the file format of the hell mus.
Presentation/Pig.cs poses the result.
"""
import math
import os

import bpy  # first: it makes mathutils available
import numpy as np
from skimage.measure import marching_cubes

import build_sparrow as base
import geometry
from build_sparrow import ROOT, SIZE, ball, chunks, cone, noise, smin, step
from unity_meta import write_meta

# name, parent, joint. The order matches the constants in Pig.cs. Limbs first on the left (-x), then on the right.
BONES = [("Rump", -1, (0, .56, -.22)), ("Chest", 0, (0, .57, .06)), ("Neck", 1, (0, .60, .30)), ("Head", 2, (0, .605, .46)),
         ("Jaw", 3, (0, .515, .52)), ("Tail", 0, (0, .665, -.515))]
FRONT = [("Fore leg", 1, (.125, .43, .20)), ("Fore shin", None, (.135, .235, .185)), ("Fore hoof", None, (.135, .075, .205))]
HIND = [("Hind leg", 0, (.115, .46, -.33)), ("Hind shin", None, (.135, .235, -.435)), ("Hind hoof", None, (.135, .080, -.405))]
for limb in (FRONT, HIND):
    for side in (-1, 1):
        for name, parent, (x, y, z) in limb:
            BONES.append((name + (" L" if side < 0 else " R"), len(BONES) - 1 if parent is None else parent, (x * side, y, z)))
for side in (-1, 1):
    BONES.append(("Ear" + (" L" if side < 0 else " R"), 3, (.082 * side, .715, .475)))
EYE = np.array([.0935, .640, .628], np.float32)


def torso(p):
    d = ball(p, (0, .560, .130), (.200, .232, .270))
    d = smin(d, ball(p, (0, .545, -.130), (.216, .228, .300)), .10)
    d = smin(d, ball(p, (0, .455, -.040), (.180, .160, .330)), .08)               # the belly hangs
    d = smin(d, ball(p, (.075, .560, -.360), (.135, .195, .185)), .07)            # hams
    d = smin(d, cone(p, (0, .755, .22), (0, .745, -.30), .034, .030), .07)        # the spine shows
    for z in (-.115, -.055, .005, .065):                                          # and so do some ribs
        d = smin(d, cone(p, (.150, .66, z + .02), (.192, .46, z - .02), .012, .012), .030)
    return d


def head(p):
    d = ball(p, (0, .612, .520), (.128, .138, .150), 10)
    d = smin(d, cone(p, (0, .600, .28), (0, .606, .45), .195, .150), .08)
    d = smin(d, ball(p, (.062, .525, .520), (.070, .082, .105)), .05)             # jowl
    d = smin(d, cone(p, (0, .580, .600), (0, .515, .800), .098, .060, (1, .92, 1)), .05)
    d = smin(d, cone(p, (.030, .672, .625), (.108, .676, .590), .016, .020), .026)  # frown
    for z, y in ((.672, .632), (.706, .616), (.738, .602)):                       # wrinkles across the snout
        d = smin(d, cone(p, (0, y, z), (.055, y - .026, z - .004), .009, .007), .012)
    d = smin(d, cone(p, (0, .512, .806), (0, .505, .836), .070, .068, (1, .88, 1)), .014)
    d = -smin(-d, .852 - p[..., 2], .008)                                         # cut flat, as a snout is
    d = -smin(-d, ball(p, (.0265, .512, .850), (.0125, .0175, .022)), .006)       # nostril
    return -smin(-d, ball(p, EYE + [.006, 0, .004], (.026, .021, .026), 0, 40), .010)


def jaw(p):
    return smin(cone(p, (0, .492, .540), (0, .428, .752), .062, .034, (1.05, .72, 1)), ball(p, (0, .424, .748), (.040, .022, .030)), .02)


def fore(p):
    d = ball(p, (.112, .475, .190), (.088, .170, .118), 8)
    d = smin(d, cone(p, (.128, .390, .195), (.135, .240, .186), .068, .043), .05)
    d = smin(d, cone(p, (.135, .240, .188), (.135, .085, .203), .041, .031), .018)
    d = smin(d, ball(p, (.135, .232, .200), (.042, .040, .042)), .015)            # knee
    return smin(d, ball(p, (.135, .080, .200), (.038, .032, .042)), .015)


def hind(p):
    d = ball(p, (.112, .455, -.335), (.098, .175, .150), -14)
    d = smin(d, cone(p, (.130, .370, -.330), (.135, .245, -.428), .078, .040), .05)
    d = smin(d, cone(p, (.135, .240, -.436), (.135, .090, -.408), .036, .030), .016)
    d = smin(d, ball(p, (.135, .245, -.452), (.030, .034, .030)), .016)           # hock
    return smin(d, ball(p, (.135, .084, -.408), (.036, .032, .042)), .015)


def hooves(p):
    d = None
    for z in (.216, -.396):
        for x in (.117, .153):                                                    # two toes each
            q = cone(p, (x, .058, z), (x + (x - .135) * .25, .004, z + .022), .0200, .0265, (.86, 1, 1.35))
            d = q if d is None else np.minimum(d, q)
        d = np.minimum(d, cone(p, (.160, .098, z - .046), (.166, .075, z - .058), .010, .008))
    return np.maximum(d, .0015 - p[..., 1])


def body(p):
    """Signed distance to the skin. The pig is the same on both sides."""
    p = np.array(p, np.float32)
    p[..., 0] = np.abs(p[..., 0])
    d = smin(torso(p), head(p), .07)
    d = smin(d, fore(p), .045)
    d = smin(d, hind(p), .045)
    d = smin(d, jaw(p), .006)
    return smin(d, hooves(p), .004)


base.BONES, base.body, base.gradient.__defaults__ = BONES, body, (.0015,)
base.OUT = OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Pig")
BODY_HIGH = base.BODY_HIGH
base.STRIP = dict(ear=(.01, .715, .20, .27), bristle=(.225, .715, .13, .27), bone=(.37, .715, .06, .27), tail=(.445, .715, .06, .27),
                  tongue=(.52, .715, .10, .12), eye=(.52, .86, .08, .08))


def sculpt(measure=.0052):
    lo, hi = np.array([0, -.010, -.590]), np.array([.260, .830, .900])
    count = np.ceil((hi - lo) / measure).astype(int) + 1
    axes = [lo[k] + np.arange(count[k]) * measure for k in range(3)]
    out = np.empty(count, np.float32)
    y, z = np.meshgrid(axes[1], axes[2], indexing="ij")
    for i, x in enumerate(axes[0]):
        out[i] = body(np.stack([np.full_like(y, x), y, z], -1))
    v, tris, *_ = marching_cubes(np.concatenate([out[:0:-1], out]), 0, spacing=(measure,) * 3)
    v += [-(count[0] - 1) * measure, lo[1], lo[2]]
    a, b, c = (v[tris[:, k]] for k in range(3))
    if (np.cross(b - a, c - a) * base.gradient(((a + b + c) / 3).astype(np.float32))).sum() < 0:
        tris = tris[:, ::-1]
    return v, tris


def weights(v):
    """How much every bone moves every point: near bones win, with a soft border."""
    index = {n: i for i, (n, _, _) in enumerate(BONES)}
    out = np.zeros((len(v), len(BONES)))
    m = np.abs(v[:, :1]) * [1, 0, 0] + v * [0, 1, 1]

    def give(name, a, b, r, side=0):
        w = (1 / (base.reach(m if side else v, a, b, r) + .010)) ** 4
        if side:
            t = np.clip(v[:, 0] * side / .05 + .5, 0, 1)
            w = w * t * t * (3 - 2 * t)
        out[:, index[name]] = w
    give("Rump", (0, .56, -.40), (0, .55, -.14), .190)
    give("Chest", (0, .56, .00), (0, .57, .18), .190)
    give("Neck", (0, .60, .32), (0, .605, .40), .160)
    give("Head", (0, .61, .50), (0, .53, .80), .095)
    for side, tag in ((-1, " L"), (1, " R")):
        for limb, end, radii in ((FRONT, (.135, .01, .22), (.060, .036, .030)), (HIND, (.135, .01, -.385), (.070, .036, .030))):
            at = [q for _, _, q in limb] + [end]
            for k, (name, _, _) in enumerate(limb):
                a, b = np.array(at[k], float), np.array(at[k + 1], float)
                give(name + tag, a + (b - a) * (.42 if k == 0 else .08), b - (b - a) * .08, radii[k], side)
    q = m.astype(np.float32)
    lower = np.clip((chunks(head, q) - chunks(jaw, q)) / .010 + .5, 0, 1) * np.clip((q[:, 2] - .560) / .05, 0, 1)
    out /= out.sum(1, keepdims=True)
    out *= 1 - lower[:, None]
    out[:, index["Jaw"]] = lower
    return out


def ear(e, s, level):
    """A big torn leaf that hangs forward over the eye."""
    rows, cols = (9, 5) if level == 0 else (4, 2)
    root, tip = np.array([.080, .705, .470]), np.array([.182, .640, .640])
    way = tip - root
    v, uv, tris = [], [], []
    for face in (1, -1):
        for i in range(rows + 1):
            t = i / rows
            mid = root + way * t + np.array([.030, .062, .010]) * math.sin(math.pi * t * .92)
            wide = .068 * (math.sin(math.pi * (.16 + .84 * t ** .8)) ** .8 + .05) * (1 - .25 * t)
            for j in range(cols + 1):
                u = j / cols * 2 - 1
                cup = np.array([.55, .72, -.30]) * (.022 * u * u)
                v.append((mid + np.array([.62, -.42, -.62]) * wide * u + cup + np.array([.45, .85, -.2]) * .0035 * face) * [s, 1, 1])
                uv.append((.5 + .5 * u, t))
    n = (rows + 1) * (cols + 1)
    for f in range(2):
        for i in range(rows):
            for j in range(cols):
                a = f * n + i * (cols + 1) + j
                quad = [(a, a + 1, a + cols + 2), (a, a + cols + 2, a + cols + 1)]
                tris += quad if (f == 0) == (s > 0) else [q[::-1] for q in quad]
    v, tris = np.array(v), np.array(tris)
    up = np.cross(v[tris[0, 1]] - v[tris[0, 0]], v[tris[0, 2]] - v[tris[0, 0]])
    if up[1] < 0:
        tris = tris[:, ::-1]
    e.add(v, uv, tris, base.only("Ear" + (" L" if s < 0 else " R"), "Head", .12), "ear")


def fittings(level, skin):
    """level 0 is the close model, 1 the far one."""
    e = base.Extra()
    rng = np.random.default_rng(5)
    seg = 8 if level == 0 else 4
    for s in (-1, 1):
        flip = np.array([s, 1, 1])
        ear(e, s, level)
        e.ball(EYE * flip, np.array((.0225, .0205, .0225)), base.only("Head"), "eye", 12 if level == 0 else 6)

        def tooth(path, radii, bone):
            e.spike([np.array(q) * flip for q in path], radii, base.only(bone), "bone", seg)
        # Two pairs of tusks: long ones from below, short ones from above.
        tooth([(.036, .440, .700), (.066, .462, .722), (.088, .505, .738), (.090, .560, .732), (.078, .600, .712)], [.0155, .0150, .0125, .0080], "Jaw")
        tooth([(.052, .500, .690), (.078, .492, .706), (.098, .512, .714), (.102, .540, .708)], [.0120, .0110, .0075], "Head")
        for k in range(4 if level == 0 else 0):
            z = .600 + .026 * k
            tooth([(.052 - .004 * k, .515 - .008 * k, z), (.052 - .004 * k, .482 - .008 * k, z + .004)], [.0075], "Head")
            tooth([(.044 - .003 * k, .468 - .010 * k, z + .012), (.044 - .003 * k, .498 - .010 * k, z + .014)], [.0070], "Jaw")
    # A curl for a tail.
    turns = np.linspace(0, 1, 16 if level == 0 else 7)
    curl = [(.042 * math.sin(t * 11) * (t > .06), .675 + .030 * math.cos(t * 11) - .030 + .02 * t, -.520 - .135 * t) for t in turns]
    e.spike(curl, list(np.linspace(.0150, .0055, len(turns) - 1)), base.only("Tail"), "tail", 6 if level == 0 else 3)
    if level == 0:
        e.spike([(0, .488, .560), (0, .476, .640), (0, .462, .715), (0, .455, .748)], [.034, .032, .022], base.only("Jaw"), "tongue", 8, .38)

    # A burnt mane along the spine, and thin bristles over the back and the neck.
    v, n, w = skin
    x, y, z = np.abs(v[:, 0]), v[:, 1], v[:, 2]
    for on, many, long, lift in (((x < .028) & (y > .70) & (z > -.30) & (z < .47), 150, .105, .66), ((x < .10) & (y > .66) & (z > -.45) & (z < .50), 220, .050, .35),
                                 ((x > .10) & (y > .50) & (z > -.45) & (z < .40), 200, .036, .20)):
        at = np.nonzero(on)[0]
        for i in rng.choice(at, many if level == 0 else many // 4):
            size = long * rng.uniform(.7, 1.3) * (1 if long < .1 else .55 + .65 * float(step(-.30, .10, z[i])))
            way = np.array([0, -.1, -1]) + rng.normal(0, .14, 3)
            way -= n[i] * (way @ n[i])
            way /= np.linalg.norm(way)
            e.blade(v[i] - n[i] * .005, way * (1 - lift) + n[i] * lift, np.cross(way, n[i]) if long > .1 else n[i], size, size * ((.20 if long > .1 else .07) if level == 0 else .45), w[i], "bristle", 2 if level == 0 else 1, .18, .2)
    return [np.concatenate(q) for q in (e.v, e.n, e.uv, e.w, e.t)]


def paint(uv, tris, v, n, shade):
    """Colour, normals, mask and glow for the skin, plus the strip with the loose parts."""
    cover, image = geometry.rasterise(SIZE, uv, tris, np.c_[v, n, shade].astype(np.float32))
    solid = cover.copy()
    cover, image = geometry.dilate(cover, image, 10)
    at = np.nonzero(cover)
    p, low, ao = image[at][:, :3], image[at][:, 3:6], image[at][:, 6]
    low /= np.maximum(np.linalg.norm(low, axis=1, keepdims=True), 1e-6)
    for _ in range(2):
        g = base.gradient(p.astype(np.float32))
        p = p - g * chunks(body, p.astype(np.float32))[:, None]
    high = base.gradient(p.astype(np.float32))
    high[(high * low).sum(1) < .2] = low[(high * low).sum(1) < .2]
    q = np.c_[np.abs(p[:, 0]), p[:, 1:]].astype(np.float32)
    x, y, z = q.T
    broad, mid, fine = noise(p, 6, 51), noise(p, 24, 52), noise(p, 120, 53)
    hair = noise(p * [1, 1, .12], 260, 54, 2)
    folds = noise(p * [1, .35, 1.6], 42, 55, 2)

    pink, raw, pale = np.array([.300, .125, .098]), np.array([.200, .034, .028]), np.array([.370, .215, .165])
    soot, mud = np.array([.016, .013, .013]), np.array([.085, .056, .034])
    colour = np.broadcast_to(pink, p.shape).copy()

    def lay(tint, amount):
        nonlocal colour
        colour = colour * (1 - amount[:, None]) + np.asarray(tint) * amount[:, None]
    lay(pale, step(.45, .75, broad) * .55)
    lay(raw, step(.55, .72, noise(p, 13, 56) * .75 + mid * .25) * .85)
    snout = step(.810, .822, z)
    lay(np.array([.420, .130, .110]), snout * .8)
    # Burnt from the spine down, and up from the hooves.
    char = step(.60, .78, y + (broad - .5) * .34 + (mid - .5) * .14) * step(.70, .58, z)
    char = np.maximum(char, step(.60, .70, noise(p, 9, 57) * .8 + mid * .2) * .9)
    lay(soot * 1.6, char * .90)
    dirt = step(.50, .12, y + (mid - .5) * .30)
    lay(mud, dirt * .85)
    colour *= ((.66 + .60 * hair) * (.84 + .32 * fine))[:, None]
    colour *= (.74 + .42 * folds)[:, None]
    blood = step(.60, .72, noise(p, 19, 58) * .62 + .46 * step(.24, .02, np.linalg.norm((q - np.array([0, .470, .740], np.float32)) * [1, .9, .8], axis=1)))
    lay(np.array([.105, .007, .006]), blood * .88)

    # The fire inside: cracks along the burnt back, the flanks and the shoulders.
    warp = p + (np.stack([noise(p, 16, 61), noise(p, 16, 62), noise(p, 16, 63)], 1) - .5) * .075
    a, b = noise(warp, 7.5, 64, 2), noise(warp, 15, 65, 2)
    line = np.minimum(np.abs(a - .5) / .5, np.abs(b - .5) / .60)
    where = step(.55, .68, noise(p, 4.5, 66, 2) + .13 * char) * step(.30, .42, y) * step(.62, .52, z)
    fire = step(.034, .006, line + (fine - .5) * .015) * where
    around = step(.15, .02, line) * where
    lay(soot, around * (1 - fire) * .85)
    height = hair * .0010 + fine * .0005 + folds * .0024 + around * .0016 - fire * .0045

    mouth = np.maximum(step(.008, .001, np.abs(chunks(head, q) - chunks(jaw, q))), 0) * step(.575, .600, z) * step(.060, .050, x) * step(.80, .77, z)
    lay(np.array([.120, .012, .010]), mouth)
    hole = step(.021, .014, np.linalg.norm((q - np.array([.0265, .512, .840], np.float32)) * [1.2, .9, .6], axis=1))
    lay(soot, hole)
    socket = step(.043, .024, np.linalg.norm(q - EYE, axis=1))
    lay(soot, socket)
    hoof = step(.004, .001, chunks(hooves, q)) * step(.10, .08, y)
    lay(np.array([.030, .024, .021]) * (.8 + .5 * noise(p * [1, 6, 1], 60, 67, 2))[:, None].mean(), hoof)

    gloss = .26 + .10 * hair + .32 * snout + .35 * blood + .15 * hoof - .14 * char + .20 * mouth
    heat = fire * (.55 + .75 * noise(p, 45, 68, 2))
    glow = np.stack([heat, heat ** 1.7 * .40, heat ** 3 * .09], 1)
    glow += (mouth * .50 + hole * .22 + socket * .12)[:, None] * [1, .24, .04]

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
    bump = np.stack([(high * t).sum(1) / nz - np.clip(gx, -1.2, 1.2), (high * b).sum(1) / nz - np.clip(gy, -1.2, 1.2), np.ones(len(p))], 1)
    bump /= np.linalg.norm(bump, axis=1, keepdims=True)
    # Texels at the rim of an island have no neighbours to measure from.
    core = solid & np.roll(solid, 1, 0) & np.roll(solid, -1, 0) & np.roll(solid, 1, 1) & np.roll(solid, -1, 1)
    N = picture(bump.astype(np.float32))
    N[~core] = 0
    core, N = geometry.dilate(core, N, 11)
    N[~core] = (0, 0, 1)
    C, G = picture(colour.astype(np.float32)), picture(glow.astype(np.float32))
    M = picture(np.stack([np.clip(ao, 0, 1) * (1 - .35 * fire), np.clip(gloss, 0, 1)], 1).astype(np.float32))
    M[int(BODY_HIGH * SIZE):] = (1, .3)

    def fill(name, make):
        x0, y0, wide, tall = (int(k * SIZE) for k in base.STRIP[name])
        u, w = np.meshgrid((np.arange(wide) + .5) / wide, (np.arange(tall) + .5) / tall)
        c, gl, sm = make(u, w)
        pad = 9
        area = slice(y0 - pad, y0 + tall + pad), slice(x0 - pad, x0 + wide + pad)
        C[area] = np.pad(c, ((pad, pad), (pad, pad), (0, 0)), "edge")
        G[area] = np.pad(gl, ((pad, pad), (pad, pad), (0, 0)), "edge")
        M[area + (1,)] = np.pad(sm, pad, "edge")
    none = lambda u: np.zeros((*u.shape, 3))

    def grain(u, w, many, seed):
        return noise(np.c_[u.ravel(), w.ravel(), np.zeros(u.size)], many, seed, 3).reshape(u.shape)

    def leaf(u, w):
        veins = step(.09, .02, np.abs(grain(u, w * .7, 7, 71) - .5))
        burnt = step(.55, .95, w + (grain(u, w, 9, 72) - .5) * .5 + np.abs(u - .5) * .4)[..., None]
        c = np.array([.360, .140, .110]) * (.65 + .6 * grain(u, w, 40, 73))[..., None]
        c = c * (1 - .4 * veins[..., None]) * (1 - burnt) + soot * burnt * 1.6
        hot = step(.93, 1, w + (grain(u, w, 22, 74) - .5) * .12)
        return c, np.stack([hot, hot ** 2 * .3, hot * 0], -1) * .7, np.full(u.shape, .30)

    def ivory(u, w):
        stain = np.clip(1 - w * 1.6, 0, 1)[..., None]
        c = np.array([.460, .370, .235]) * (1 - stain) + np.array([.060, .032, .022]) * stain
        return c * (.8 + .4 * grain(u * 4, w, 20, 75))[..., None], none(u), np.full(u.shape, .60)

    def eye(u, w):
        d = np.hypot(u - .5, w - .5) * 2
        slit = step(.42, .20, np.hypot((u - .5) * 3.4, w - .5) * 2)
        hot = step(1.05, .4, d) * (1 - .95 * slit)
        return np.array([.06, .012, .005]) * np.ones((*u.shape, 1)), np.stack([hot, hot ** 1.6 * .20, hot ** 3 * .02], -1), np.full(u.shape, .85)
    fill("ear", leaf)
    fill("bristle", lambda u, w: (soot * 1.5 * (.7 + .8 * grain(u, w * .1, 40, 76))[..., None], np.stack([step(.93, 1, w), step(.95, 1, w) * .25, w * 0], -1) * .18, np.full(u.shape, .25)))
    fill("bone", ivory)
    fill("tail", lambda u, w: (pink * .8 * (.7 + .5 * step(-.2, .6, np.cos(w * 130)))[..., None], none(u), np.full(u.shape, .3)))
    fill("tongue", lambda u, w: (np.array([.21, .030, .026]) * (.6 + .5 * w)[..., None], (np.clip(.5 - w, 0, 1) * .6)[..., None] * [1, .2, .03], np.full(u.shape, .72)))
    fill("eye", eye)
    return C, N, M, G


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    write_meta(OUT, ROOT)
    v, tris = sculpt()
    print("sculpted", len(tris), v.min(0).round(3), v.max(0).round(3), flush=True)
    dense = v, base.gradient(v.astype(np.float32)), base.settle(weights(v), tris, 14)
    near = base.Part()
    near.name = "pig"
    near.v, near.uv, near.tris = base.unwrap(base.lower(v, tris, 9000))
    from scipy.spatial import cKDTree
    tree = cKDTree(v)

    def dress(part):
        own = geometry.normals(part.v, part.tris)
        part.n = base.gradient(part.v.astype(np.float32), .006)
        off = (part.n * own).sum(1) < .5
        part.n[off] = own[off]
        part.w = dense[2][tree.query(part.v)[1]]
    dress(near)
    levels = []
    for k in range(2):
        part = near
        if k:
            part = base.Part()
            part.name, part.v, part.uv, part.tris, part.w = "far", near.v, near.uv, near.tris, near.w
            geometry.decimate(part, 2000)
            dress(part)
        e = fittings(k, dense)
        levels.append([np.concatenate([a, b]) for a, b in zip((part.v, part.n, part.uv, part.w), e[:4])] + [np.concatenate([part.tris, e[4] + len(part.v)])])
        print("level", k, "corners", len(levels[-1][0]), "triangles", len(levels[-1][4]), flush=True)
    shade = geometry.occlusion(near.v, near.tris, near.n, 48, .30)
    C, N, M, G = paint(near.uv, near.tris, near.v, near.n, shade)
    base.save(C ** (1 / 2.2), "pig_albedo.jpg", False)
    base.save(N * .5 + .5, "pig_normal.jpg", True)
    base.save(np.clip(G, 0, 1) ** (1 / 2.2), "pig_glow.jpg", False)
    zero = np.zeros((SIZE, SIZE), np.float32)
    base.save(np.dstack([zero, M[..., 0], zero, M[..., 1]])[::2, ::2], "pig_mask.png", True)
    base.write(levels, "pig.bytes")


if __name__ == "__main__":
    main()
