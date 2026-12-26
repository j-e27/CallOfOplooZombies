"""Builds the first-person gloves and sleeves, and solves how they hold every weapon.

    python tools/weapons/build_hands.py        run build_weapons.py first
    python tools/weapons/build_hands.py poses  only solves the poses again, for the glove as it is

Writes Resources/Arms/glove.bytes, its three textures, and poses.bytes. GloveRig.cs reads them.

Glove space (metres, Unity axes): the wrist at the origin, +z along the hand, +y out of the back of
the hand, the forearm running back along -z. Every bone has a zero rotation in the modelled pose.
"""
import math
import multiprocessing
import os
import struct
import sys

import bpy
import numpy as np
from scipy.optimize import minimize

import build_weapons as bw
import grip
import human
import skeleton
from geometry import normals
from shapes import FINISH, Gun

FINGERS = ["thumb", "index", "middle", "ring", "pinky"]
BONES = ["hand", "forearm"] + [f"{f}_0{k}" for f in FINGERS for k in (1, 2, 3)]
RADIUS = dict(thumb=.0118, index=.0102, middle=.0104, ring=.0098, pinky=.0088)
SLEEVE = .46
KEYS = bw.KEYS[:bw.GUNS] + ["frag"]


def unit(v):
    return v / np.linalg.norm(v)


def turn(axis, angle):
    return skeleton.axis_angle(np.asarray(axis, float), math.degrees(angle))


class Glove:
    """The left hand is modelled, the right hand is its mirror image."""

    def __init__(self):
        man = human.Human({})
        flip = np.array([-.1, .1, .1])                      # decimetres to metres, left side on -x

        def at(name, end="head"):
            return getattr(man, end)[name] * flip
        wrist = at("hand_l")
        z = unit(at("middle_01_l") - wrist)
        across = at("index_01_l") - at("pinky_01_l")
        y = unit(np.cross(z, across))
        if (at("thumb_03_l") - at("index_01_l")) @ y > 0:
            y = -y
        x = np.cross(y, z)
        self.frame = np.stack([x, y, z])                    # rows: world -> glove
        self.sign = np.sign(self.frame[0] @ across)         # the thumb side
        body = man.body()
        names = man.bones
        keep = [names.index(b + "_l") for b in BONES[2:] + ["hand", "lowerarm"]]
        share = body.w[:, keep].sum(1)
        v = (body.v * flip - wrist) @ self.frame.T
        near = (share > .9) & (v[:, 2] > -.058)
        tris = body.tris[near[body.tris].all(1)][:, ::-1]   # mirrored by the flip
        used = np.unique(tris)
        remap = np.full(len(v), -1)
        remap[used] = np.arange(len(used))
        self.v, self.tris = v[used], remap[tris]
        w = np.zeros((len(used), len(BONES)))
        for i, b in enumerate(BONES):
            source = {"hand": "hand", "forearm": "lowerarm"}.get(b, b)
            w[:, i] = body.w[used][:, names.index(source + "_l")]
        self.w = w / w.sum(1, keepdims=True)
        self.pivot = np.zeros((len(BONES), 3))
        self.tip = {}
        for i, b in enumerate(BONES[2:]):
            self.pivot[i + 2] = (at(b + "_l") - wrist) @ self.frame.T
            if b.endswith("3"):
                self.tip[b[:-3]] = (at(b + "_l", "tail") - wrist) @ self.frame.T
        self.hinge()
        self.side = -1                                      # which hand: -1 left, 1 right

    def hinge(self):
        """Flexion axes: positive angles close the hand."""
        self.axis = {}
        for f in FINGERS:
            i = BONES.index(f + "_01")
            chain = [self.pivot[i], self.pivot[i + 1], self.pivot[i + 2], self.tip[f]]
            for k in range(3):
                ahead = unit(chain[k + 1] - chain[k])
                inward = np.array([0, -1., 0])
                if f == "thumb":
                    inward = unit(self.pivot[BONES.index("ring_01")] + [0, -.03, 0] - self.pivot[i])
                self.axis[f, k] = unit(np.cross(ahead, inward))

    @classmethod
    def built(cls):
        """The left glove as it was written to glove.bytes. New poses need no MakeHuman sources."""
        data = open(os.path.join(bw.OUT, "glove.bytes"), "rb").read()
        joints, points, _ = struct.unpack_from("<3i", data, 4)
        self = object.__new__(cls)
        self.pivot = np.frombuffer(data, "<f4", joints * 3, 16).reshape(-1, 3).astype(float)
        at = 16 + joints * 12
        self.v = np.frombuffer(data, "<f4", points * 8, at).reshape(-1, 8)[:, :3].astype(float)
        packed = np.frombuffer(data, np.uint8, points * 8, at + points * 32).reshape(-1, 8)
        self.w = np.zeros((points, joints))
        for k in range(4):
            np.add.at(self.w, (np.arange(points), packed[:, k]), packed[:, 4 + k] / 255)
        self.tris = np.frombuffer(data, "<u2", -1, at + points * 40).reshape(-1, 3).astype(int)
        self.tip = {}
        for f in FINGERS:
            i = BONES.index(f + "_03")
            end = self.v[self.w[:, i] > .9] - self.pivot[i]
            ahead = unit(end.mean(0))
            self.tip[f] = self.pivot[i] + ahead * ((end @ ahead).max() - .004)
        self.hinge()
        self.sign, self.side = 1, -1
        return self

    def mirrored(self):
        other = object.__new__(Glove)
        m = np.array([-1., 1, 1])
        other.v, other.tris, other.w = self.v * m, self.tris[:, ::-1], self.w
        other.pivot = self.pivot * m
        other.tip = {f: p * m for f, p in self.tip.items()}
        other.axis = {k: a * [1, -1, -1] for k, a in self.axis.items()}      # axial vectors
        other.sign, other.side = -self.sign, 1
        return other

    def bones(self, angles):
        """angles: finger -> (three flexions, sideways). Returns matrices and local rotations."""
        rot = [np.eye(3)] * len(BONES)
        pos = [p.copy() for p in self.pivot]
        local = [np.eye(3)] * len(BONES)
        for f in FINGERS:
            i = BONES.index(f + "_01")
            a = angles.get(f, (0, 0, 0, 0))
            parent_rot, parent_pos, parent_rest = np.eye(3), np.zeros(3), np.zeros(3)
            for k in range(3):
                q = turn(self.axis[f, k], a[k])
                if k == 0:
                    q = turn((0, 1, 0), a[3]) @ q
                local[i + k] = q
                pos[i + k] = parent_pos + parent_rot @ (self.pivot[i + k] - parent_rest)
                rot[i + k] = parent_rot @ q
                parent_rot, parent_pos, parent_rest = rot[i + k], pos[i + k], self.pivot[i + k]
        return rot, pos, local

    def joints(self, angles):
        rot, pos, _ = self.bones(angles)
        return {f: [pos[(i := BONES.index(f + "_01"))], pos[i + 1], pos[i + 2],
                    pos[i + 2] + rot[i + 2] @ (self.tip[f] - self.pivot[i + 2])] for f in FINGERS}

    def skin(self, angles, v=None, w=None):
        rot, pos, _ = self.bones(angles)
        v, w = self.v if v is None else v, self.w if w is None else w
        out = np.zeros_like(v)
        for i in range(len(BONES)):
            out += w[:, i:i + 1] * ((v - self.pivot[i]) @ rot[i].T + pos[i])
        return out


# ---- holding things ----
class Bar:
    """What a hand closes round: a rounded bar with a centre, an axis and two half sizes."""

    def __init__(self, centre, axis, across, w, d, power=3.):
        self.c = np.array(centre, float)
        a = unit(np.array(axis, float))
        x = np.array(across, float)
        x = unit(x - a * (x @ a))
        self.basis = np.stack([x, np.cross(a, x), a])
        self.w, self.d, self.n = w, d, power

    def gap(self, p):
        q = (p - self.c) @ self.basis.T
        u, v = np.abs(q[..., 0]) / self.w, np.abs(q[..., 1]) / self.d
        f = (u ** self.n + v ** self.n) ** (1 / self.n) + 1e-6
        return (f - 1) * np.hypot(q[..., 0], q[..., 1]) / f


def along(points, count=5):
    a, b = points
    t = np.linspace(0, 1, count)[:, None]
    return a * (1 - t) + b * t


def close(glove, r, t, bar, fingers, squeeze=.0008, limit=(1.55, 1.8, 1.2)):
    """Curl each finger joint by joint until it lies against the bar."""
    angles = {}
    for f in fingers:
        a = [0., 0, 0, 0]
        for k in range(3):
            best = a[k]
            for x in np.arange(-.12, limit[k], .035):
                a[k] = x
                j = [r @ p + t for p in glove.joints({f: a})[f]]
                g = min(bar.gap(along(j[m:m + 2])).min() for m in range(k, 3)) if k == 0 else bar.gap(along(j[k:k + 2])).min()
                if k == 0:
                    g = bar.gap(along(j[0:2])[2:]).min()
                if g < RADIUS[f] - squeeze:
                    break
                best = x
            a[k] = best
        angles[f] = tuple(a)
    return angles


def hold(glove, bar, r0, t0, fingers, pull=1., free=(.35, .35, .35, .02, .02, .02)):
    """Find where the palm sits against the bar, starting from r0, t0."""
    knuckles = np.array([glove.pivot[BONES.index(f + "_01")] for f in ("index", "middle", "ring", "pinky")])
    # Points on the palm side, between the wrist and the knuckles.
    palm = np.concatenate([along((np.array([k[0] * .75, -.017, .03]), k + [0, -.012, -.008]), 4) for k in knuckles])
    free = np.array(free)

    def place(x):
        r = turn((1, 0, 0), x[0]) @ turn((0, 1, 0), x[1]) @ turn((0, 0, 1), x[2]) @ r0
        return r, t0 + x[3:6]

    def cost(x):
        r, t = place(x)
        g = bar.gap(palm @ r.T + t)
        inside = np.minimum(g, 0)
        j = glove.joints({f: (.75, .9, .5, 0) for f in fingers})
        reach = np.array([bar.gap(r @ j[f][3] + t) - RADIUS[f] for f in fingers])
        return (inside ** 2).sum() * 4e6 + (np.sort(g)[:9] ** 2).sum() * 4e5 * pull + (reach ** 2).mean() * 5e4 + ((x / free) ** 2).sum()
    best = minimize(cost, np.zeros(6), method="Powell", options=dict(maxiter=60, xtol=1e-4, ftol=1e-4))
    r, t = place(best.x)
    return r, t, close(glove, r, t, bar, fingers)


def reach(glove, r, t, finger, cost, start=(.4, .5, .3, 0.), low=(-.3, 0, 0, -.35), high=(1.5, 1.7, 1.2, .35)):
    def total(a):
        a = np.clip(a, low, high)
        j = [r @ p + t for p in glove.joints({finger: a})[finger]]
        return cost(j) + ((a - np.array(start)) ** 2).sum() * .25
    out = minimize(total, start, method="Nelder-Mead", options=dict(maxiter=400, xatol=1e-3, fatol=1e-4))
    return tuple(np.clip(out.x, low, high))


def surface(key):
    """The triangles of every part of a built weapon."""
    data = open(os.path.join(bw.OUT, key + ".bytes"), "rb").read()
    at, parts = 8, {}
    for _ in range(struct.unpack_from("<i", data, 4)[0]):
        name = data[at + 1:at + 1 + data[at]].decode()
        at += 1 + data[at]
        points, corners = struct.unpack_from("<2i", data, at)
        rows = np.frombuffer(data, "<f4", points * 8, at + 8).reshape(-1, 8)
        index = np.frombuffer(data, "<u2", corners, at + 8 + points * 32).reshape(-1, 3)
        at += 8 + points * 32 + corners * 2
        parts[name] = rows[index, :3].astype(float)
    return parts


def flank(parts):
    """The left side of a built weapon: a function from a point to the x of the metal beside it."""
    a, b, c = np.moveaxis(np.concatenate([parts[n] for n in ("body", "slide") if n in parts]), 1, 0)
    area = (b[:, 1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (c[:, 1] - a[:, 1])
    a, b, c, area = (v[np.abs(area) > 1e-12] for v in (a, b, c, area))

    def side(p):
        u = ((p[1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (p[2] - a[:, 2]) * (c[:, 1] - a[:, 1])) / area
        v = ((b[:, 1] - a[:, 1]) * (p[2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (p[1] - a[:, 1])) / area
        over = (u >= 0) & (v >= 0) & (u + v <= 1)
        return (a[:, 0] + u * (b[:, 0] - a[:, 0]) + v * (c[:, 0] - a[:, 0]))[over].min(initial=0)
    return side


def columns(x, y, z):
    return np.stack([np.array(x, float), np.array(y, float), np.array(z, float)], 1)


def wrap(shape, forward):
    def cost(j):
        g = np.array([shape.gap(along((j[m], j[m + 1]), 3)) - RADIUS["thumb"] for m in (1, 2)])
        lie = unit(j[3] - j[1])
        return (np.minimum(g, 0) ** 2).sum() * 3e5 + (g ** 2).sum() * 2e4 + (1 - lie @ forward) * 1.2
    return cost


def upright(left, centre, axis, w, d, high=0., yaw=28, power=3.5):
    """The left hand round an upright bar, with the back of the hand to the left."""
    l_middle = left.pivot[BONES.index("middle_01")]
    down = unit(np.array(axis, float))
    ahead = unit(np.cross((1, 0, 0), down) * -1)
    if ahead[2] < 0:
        ahead = -ahead
    bar = Bar(centre, down, (1, 0, 0), w, d, power)
    r0 = turn(down, math.radians(-yaw)) @ columns(-down, (-1, 0, 0), ahead)
    t0 = centre + np.array([-w - .017, 0, 0]) + ahead * d * .2 - down * high - r0 @ l_middle
    r, t, f = hold(left, bar, r0, t0, ["index", "middle", "ring", "pinky"], free=(.22, .25, .22, .02, .012, .02))
    f["thumb"] = reach(left, r, t, "thumb", wrap(bar, unit(ahead + [.35, .2, 0])), (.1, .3, .2, 0), (-.5, -.3, -.2, -.5), (.9, 1., 1.1, .5))
    return r, t, f


def solve(gun, left, right):
    if gun.key == "frag":
        # Only the left hand takes a grenade. The other places in the file repeat it.
        w, d = (s / 1000 for s in gun.anchor["bodysize"])
        r, t, f = upright(left, np.array(gun.anchor["hold"]) / 1000, (0, -1, 0), w, d, .0, 24, 2.)
        f["index"] = tuple(np.array(f["middle"]) * (.9, .92, .9, 1))      # it would point past the round body
        return [(r, t, f)] * 3
    a = {k: (np.array(v, float) / 1000 if isinstance(v, tuple) else v) for k, v in gun.anchor.items()}
    lean = math.radians(gun.anchor["gripangle"])
    down = np.array([0, -math.cos(lean), -math.sin(lean)])
    ahead = np.array([0, -math.sin(lean), math.cos(lean)])
    w, d = (s / 1000 for s in gun.anchor["gripsize"])
    bar = Bar(a["grip"], down, (1, 0, 0), w, d, 2.8)
    # Right hand: the back of the hand faces right, the thumb is up.
    # On a straight stock the hand lies across the wood at a slant.
    slant = min(lean, .6)
    low, front = np.array([0, -math.cos(slant), -math.sin(slant)]), np.array([0, -math.sin(slant), math.cos(slant)])
    r0 = turn(low, math.radians(24)) @ columns(low, (1, 0, 0), front)
    middle = right.pivot[BONES.index("middle_01")]
    t0 = a["grip"] + np.array([w + .015, 0, 0]) - ahead * (d * .3) - r0 @ middle
    # The index finger lies level with the trigger.
    trigger = a["trigger"]
    index = r0 @ right.pivot[BONES.index("index_01")] + t0
    if slant < lean:
        t0 = t0 + [0, trigger[1] - .001 - index[1], trigger[2] - .078 - index[2]]
    else:
        t0 = t0 + down * ((index[1] - trigger[1] + .003) / -down[1])
    rr, rt, fingers = hold(right, bar, r0, t0, ["middle", "ring", "pinky"], free=(.12, .22, .12, .015, .005, .010) if slant == lean else (.01, .03, .01, .012, .004, .002))

    def pull(j):
        pad = j[3] * .8 + j[2] * .2
        return ((pad - trigger - [.005, 0, .008]) ** 2).sum() * 2.5e4 + sum(max(0, RADIUS["index"] + .003 - p[0]) ** 2 for p in along((j[0], j[1]), 4)) * 4e4
    fingers["index"] = reach(right, rr, rt, "index", pull, low=(-.35, 0, 0, -.5), high=(1.3, 1.6, 1.1, .5))

    if "thumb" in a:
        # A wide round body leaves no room beside it: the thumb lies along the frame underneath.
        def lie(j):
            return ((j[3] - a["thumb"]) ** 2).sum() * 5e4 + ((j[2] - a["thumb"] + [-.004, 0, .024]) ** 2).sum() * 1e4
        fingers["thumb"] = reach(right, rr, rt, "thumb", lie, (.4, .3, .2, .3), (-.5, -.3, -.2, -.8), (1.1, 1., 1.1, .9))
    else:
        fingers["thumb"] = reach(right, rr, rt, "thumb", wrap(bar, unit(ahead + [-.4, .1, 0])), (.1, .3, .2, 0), (-.5, -.3, -.2, -.5), (.9, 1., 1.1, .5))
        # The receiver reaches back over the hand. A thumb that cannot get past it stays behind it,
        # or its tip would stick out of the metal on the left.
        side = flank(surface(gun.key))
        tip = rr @ right.joints(fingers)["thumb"][3] + rt
        if slant == lean and side(tip) < tip[0] + RADIUS["thumb"] * .8:
            def tuck(j):
                bones = np.concatenate([along((j[m], j[m + 1]), 4)[1:] for m in (1, 2)])
                out = [max(0, min(side(q), -.013) + RADIUS["thumb"] + .002 - q[0]) for q in bones]
                high = np.maximum(0, bones[:, 1] - .003)        # nor out of the top
                return (np.square(out).sum() + np.square(high).sum()) * 4e5 + ((j[3] - tip)[1:] ** 2).sum() * 2e3
            fingers["thumb"] = reach(right, rr, rt, "thumb", tuck, (0, .6, .6, 0), (-.7, -.5, -.2, -.9), (1.2, 1.2, 1.1, .9))
    poses = [(rr, rt, fingers)]

    # Left hand: supporting.
    kind = gun.anchor["hold"]
    l_middle = left.pivot[BONES.index("middle_01")]

    if kind == "pistol":
        # Round the fingers of the right hand, a little lower.
        poses.append(upright(left, a["grip"] + ahead * .012 + down * .008, down, w + .0185, d + .013, .006, 8, 2.6))
    elif kind == "mag":
        poses.append(upright(left, a["fore"], (0, -1, 0), *(s / 1000 for s in gun.anchor["foresize"]), .012))
    else:
        w, d = (s / 1000 for s in gun.anchor["foresize"])
        bar = Bar(a["fore"], (0, 0, 1), (1, 0, 0), w, d, 2.8)
        r0 = columns((0, 0, 1), (0, -1, 0), (1, 0, 0))
        r0 = turn((0, 0, 1), math.radians(-24)) @ turn((0, 1, 0), math.radians(-32)) @ r0
        t0 = a["fore"] + np.array([.004, -d - .017, 0]) - r0 @ l_middle
        r, t, f = hold(left, bar, r0, t0, ["index", "middle", "ring", "pinky"], free=(.3, .3, .3, .02, .02, .008))
        f["thumb"] = reach(left, r, t, "thumb", wrap(bar, unit(np.array([-.2, .5, 1.]))), (.1, .2, .2, 0), (-.5, -.3, -.2, -.5), (.9, 1., 1.1, .5))
        poses.append((r, t, f))
    # Left hand: on the magazine.
    sizes = dict(op12=(.0085, .017), k12=(.0095, .018), wolf=(.012, .012), cinder=(.0112, .0112), spark=(.0115, .0175), vespers=(.0145, .029),
                 brak=(.0145, .029), peel=(.0125, .032), eclipse=(.036, .05), donder=(.031, .05), duin=(.0115, .017), reiger=(.016, .038), msmc=(.012, .018), straal=(.0085, .017), wiek=(.017, .017),
                 vijf=(.0095, .019), trom=(.060, .024), galm=(.0145, .030), valk=(.0135, .031), eik=(.0125, .029), storm=(.018, .034), hamer=(.050, .032), kanon=(.017, .043),
                 kort=(.011, .021), zwerm=(.0175, .013), dubbel=(.0112, .0112), oud=(.014, .027), schar=(.014, .031), haan=(.014, .030), zaag=(.031, .05), sperwer=(.014, .031),
                 haak=(.0075, .0145), zak=(.0075, .015), pijp=(.022, .0105), prik=(.0085, .0165), licht=(.0095, .020), boer=(.011, .032))[gun.key]
    axis = unit(a["magaxis"] if "magaxis" in a else a["magdir"])        # a magazine lying on top is held across
    poses.append(upright(left, a["maghold"], axis, *sizes, .0, 20))
    poses[:2] = rest(gun.key, a, poses[0], poses[1], right, left, slant < lean)
    return poses


def around(pose, glove, tris, reach=.03):
    """The surface near a hand, as a field."""
    r, t, angles = pose
    v = glove.skin(angles)[glove.w[:, 1] < .5] @ r.T + t
    return grip.Field(tris, v.min(0) - reach, v.max(0) + reach)


def best(skin, field, pose, touch, aims, shifts=((0, 0, 0),), starts=((0, .2, .2, 0), (.5, .3, .3, .5)), soft=.15, **more):
    """Tries the thumb on either side of what it holds and the hand in a few places, and finishes the most promising pose."""
    r, t, angles = pose
    tries = []
    for thumb in starts:
        for shift in shifts:
            def settle(rounds, firm, x=None, begin=(r, t + shift, dict(angles, thumb=thumb))):
                return grip.settle(skin, field, *begin, turn, RADIUS, touch, aims=aims, rounds=rounds, firm=firm, x=x, **more)
            cost, x, _ = settle(10, 1., settle(8, soft)[1])
            tries.append((cost, len(tries), x, settle))
    _, _, x, settle = min(tries)
    return settle(30, 2., x)[2]


def pierced(glove, field, pose, depth):
    """Whether the thumb runs through what the hand holds, so that its tip would stick out on the far side."""
    r, t, angles = pose
    j = np.array([r @ p + t for p in glove.joints(angles)["thumb"]])
    return field(np.concatenate([along(j[1:3], 9), along(j[2:4], 9)])).min() < -depth


def rest(key, a, hold, support, right, left, wrist):
    """Lets both hands of a pose settle against the weapon itself."""
    parts = {n: p for n, p in surface(key).items() if n not in ("round", "lens")}
    metal = np.concatenate(list(parts.values()))
    pistol = a["hold"] == "pistol"
    trigger = a["trigger"]
    r, t, angles = hold
    tris = [metal]
    if pistol and "slide" in parts:
        tris += [parts["slide"] - [0, 0, back] for back in (.022, .044)]       # the slide comes back over the hand
        # The web of the hand goes behind the grip, right under the tang, with the thumb on the far side.
        lean = math.radians(a["gripangle"])
        down, front = np.array([0, -math.cos(lean), -math.sin(lean)]), np.array([0, -math.sin(lean), math.cos(lean)])
        web = a["grip"] + down * ((a["grip"][1] - trigger[1] + .006) / math.cos(lean)) - front * (a["gripsize"][1] + .011) + [.003, 0, 0]
        t = web - r @ right.pivot[BONES.index("thumb_02")]
    elif not wrist:
        t = t + [0, -.010, 0]                               # room for the thumb under the receiver
    field = around((r, t, angles), right, np.concatenate(tris))
    skin = grip.Skin(right, BONES, FINGERS)

    def pull(j):
        return ((j["index"][3] * .8 + j["index"][2] * .2) - trigger - [.004, 0, .008]) * 1000 * .8

    w = a["gripsize"][0]
    along_grip = np.array([0, -math.sin(math.radians(a["gripangle"])), math.cos(math.radians(a["gripangle"]))])
    # The thumb points forward along the frame of a pistol, round the grip of a rifle and over the wrist of a stock.
    ahead = np.array([.15, .25, 1.]) if wrist else np.array([0, .05, 1.]) if pistol else unit(along_grip + [0, -.15, 0])

    def lie(j):
        way = (unit(j["thumb"][3] - j["thumb"][1]) - unit(ahead)) * 3
        # It passes behind the grip to the left side.
        return np.r_[way, max(0, j["thumb"][3][0] + w + .006) * 800, max(0, j["thumb"][2][0] + w * .6) * 500,
                     0 if wrist else max(0, j["thumb"][3][1] + .010) * 400]
    def clear(j):
        """The hand stays under the line of sight."""
        top = a["rear"][1] - .012
        web = max(0, j["thumb"][1][1] - trigger[1] + .008) * 900 if pistol else 0        # and under the tang of a pistol
        return [web] + [max(0, p[1] + RADIUS[f] - top) * 600 for f in ("thumb", "index") for p in j[f][:4]]
    def beside(j):
        """A thumb on the near side points forward, not up."""
        return [0] if wrist else (unit(j["thumb"][3] - j["thumb"][1]) - unit(np.array([0, -.2, 1.]))) * 6

    touch = dict(thumb=(0, .6, 1), index=(0, 0, 0), middle=(1, 1, 1), ring=(1, 1, 1), pinky=(1, 1, 1))
    limits = dict(index=((-.35, 0, 0, -.4), (1.6, 1.85, 1.25, .4)))
    held = best(skin, field, (r, t, angles), touch, [pull, lie, clear], shifts=[[0, -y, 0] for y in ((0, .012, .024, .036) if pistol else (0, .010, .020))],
                starts=((0, .2, .2, 0), (.3, .3, .3, .3)), soft=.6 if pistol else .15, limits=limits)
    depth = .001 if wrist else .004                         # the base may sink a little into the web behind a grip
    if pierced(right, field, held, depth):
        # No way round for this thumb: it stays on the near side.
        held = best(skin, field, (r, t, angles), touch, [pull, clear, beside], starts=(angles["thumb"], (-.4, .1, .1, -.5), (-.5, .1, .1, 0)), soft=1., limits=limits)
    if pierced(right, field, held, depth):
        print(key, "still has its right thumb in the metal")

    # The left hand rests on the weapon, and on the right hand of a pistol.
    r, t, angles = support
    tris = [metal]
    if pistol:
        tris.append((right.skin(held[2]) @ held[0].T + held[1])[right.tris])
    field = around(support, left, np.concatenate(tris))
    skin = grip.Skin(left, BONES, FINGERS)

    def low(j):
        """Fingertips that stick up beside the sights would be in the way."""
        top = a["fore"][1] + a["foresize"][1] * .8
        return [max(0, j[f][3][1] - top) * 250 for f in FINGERS]

    def forward(j):
        """The left thumb lies along a pistol, beside the right one and below the slide."""
        return np.r_[(unit(j["thumb"][3] - j["thumb"][1]) - unit(np.array([.1, .1, 1.]))) * 3, max(0, j["thumb"][3][1] + .008) * 400]
    return held, best(skin, field, support, dict(thumb=(0, .6, 1), index=(1, 1, 1), middle=(1, 1, 1), ring=(1, 1, 1), pinky=(1, 1, 1)), [low] if a["hold"] == "long" else [forward] if pistol else [],
                      shifts=[[0, 0, 0], [0, -.008, 0], [0, 0, .022]] if a["hold"] == "long" else [[0, 0, 0], [0, -.014, 0]], soft=.6)


def quaternion(m):
    t = np.trace(m)
    if t > 0:
        s = math.sqrt(t + 1) * 2
        return (m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4
    i = int(np.argmax(np.diag(m)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = math.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
    q = [0., 0, 0, (m[k, j] - m[j, k]) / s]
    q[i], q[j], q[k] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s
    return tuple(q)


# ---- the glove and sleeve themselves ----
def model(glove):
    """Returns points, triangles, weights and finishes of the left glove with its sleeve."""
    mesh = bpy.data.meshes.new("glove")
    n = normals(glove.v, glove.tris)
    mesh.from_pydata((glove.v + n * .0012).tolist(), [], glove.tris.tolist())
    ob = bpy.data.objects.new("glove", mesh)
    bpy.context.scene.collection.objects.link(ob)
    for i, b in enumerate(BONES):
        group = ob.vertex_groups.new(name=b)
        for k in np.nonzero(glove.w[:, i] > 1e-4)[0]:
            group.add([int(k)], float(glove.w[k, i]), "REPLACE")
    # Work on welded points: MakeHuman splits them at texture seams.
    weld = ob.modifiers.new("w", "WELD")
    weld.merge_threshold = 1e-5
    sub = ob.modifiers.new("s", "SUBSURF")
    sub.levels = 1
    done = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    done.calc_loop_triangles()
    v = np.array([p.co[:] for p in done.vertices])
    w = np.zeros((len(v), len(BONES)))
    for i, p in enumerate(done.vertices):
        for g in p.groups:
            w[i, g.group] = g.weight
    tris = np.array([t.vertices[:] for t in done.loop_triangles])
    bpy.data.objects.remove(ob)
    w /= w.sum(1, keepdims=True)
    finish = np.full(len(tris), FINISH.index("leather"))

    # The wrist: radius of the glove measured round the forearm.
    ring = v[(v[:, 2] < -.02) & (v[:, 2] > -.045)]
    cx, cy = ring[:, 0].mean(), ring[:, 1].mean()
    rx, ry = np.ptp(ring[:, 0]) / 2, np.ptp(ring[:, 1]) / 2
    seg = 56
    parts = [(v, tris, w, finish)]

    def tube(rows, kind, bone):
        a = np.linspace(0, 2 * math.pi, seg, endpoint=False)
        pts = []
        for z, grow, fold in rows:
            wave = fold * (np.sin(a + z * 118 + 2 * np.sin(z * 31)) * .55 + np.sin(a * 2 - z * 171 + 1.3) * .45 + np.sin(a * 3 + z * 64 + 4) * .4)
            pts.append(np.c_[cx + (rx + grow + wave) * np.cos(a), cy + (ry + grow + wave) * np.sin(a), np.full(seg, z)])
        p = np.concatenate(pts)
        faces = []
        for k in range(len(rows) - 1):
            for i in range(seg):
                j = (i + 1) % seg
                q = [k * seg + i, k * seg + j, (k + 1) * seg + j, (k + 1) * seg + i]
                faces += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
        weight = np.zeros((len(p), len(BONES)))
        weight[:, bone] = 1
        parts.append((p, np.array(faces), weight, np.full(len(faces), FINISH.index(kind))))
    # Strap round the wrist.
    tube([(-.012, .0012, 0), (-.0125, .0036, 0), (-.0145, .0042, 0), (-.0315, .0042, 0), (-.0335, .0036, 0), (-.034, .0012, 0)], "strap", 1)
    # Cuff and sleeve, gathered behind the cuff, wider towards the elbow.
    rows = [(-.044, .003, 0), (-.0425, .0065, 0), (-.0435, .0085, .0003), (-.052, .0092, .0004), (-.066, .0092, .0004), (-.0685, .0078, .0004), (-.0705, .0084, .0006)]
    z = -.074
    k = 0
    while z > -SLEEVE:
        f = min(1, (-z - .074) / .3)
        crumple = .0055 * math.exp(-(-z - .09) / .10) + .0016
        rows.append((z, .0125 + .024 * f + crumple * math.sin(k * .83 + math.sin(k * .37)) * .28, .0016 + crumple * .62))
        z -= .0072 if z > -.2 else .014
        k += 1
    tube(rows, "cloth", 1)
    base, out = 0, [[], [], [], []]
    for p, t, q, f in parts:
        # Outward faces: clockwise seen from outside in Unity's space.
        middle = np.array([cx, cy, 0]) if len(out[0]) else None
        if middle is not None:
            c = p[t].mean(1) - middle
            c[:, 2] = 0
            face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
            if ((face * c).sum(1) < 0).mean() > .5:
                t = t[:, ::-1]
        out[0].append(p)
        out[1].append(t + base)
        out[2].append(q)
        out[3].append(f)
        base += len(p)
    return [np.concatenate(o) for o in out]


def unwrap(v, tris):
    mesh = bpy.data.meshes.new("uv")
    mesh.from_pydata((v * 1000).tolist(), [], tris.tolist())
    ob = bpy.data.objects.new("uv", mesh)
    bpy.context.scene.collection.objects.link(ob)
    mesh.uv_layers.new()
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=.002)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    # The far end of the sleeve is out of sight: shrink it to leave texels for the glove.
    far = {p.index for p in mesh.polygons if p.center.z < -200}
    layer = mesh.uv_layers.active.data
    for p in mesh.polygons:
        if p.index in far:
            for i in p.loop_indices:
                layer[i].uv *= .6
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=.002, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    return ob, uv.reshape(-1, 2)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    left = Glove.built() if "poses" in sys.argv else Glove()
    right = left.mirrored()
    if "poses" not in sys.argv:
        v, tris, w, finish = model(left)
        n = normals(v, tris)
        ob, uv = unwrap(v, tris)
        ao = bw.occlusion_map(ob)
        corner = tris.reshape(-1)
        gun = Gun("glove")
        order = np.arange(len(corner)).reshape(-1, 3)
        bw.textures("glove", gun, ["body"], v[corner] * 1000, n[corner], uv, order, finish, np.zeros(len(tris), int), ao)
        rows = np.c_[v[corner], n[corner], uv]
        _, first, inverse = np.unique(np.round(np.c_[rows[:, :3] * 1e6, rows[:, 3:6] * 500, rows[:, 6:] * 16384]).astype(np.int64),
                                      axis=0, return_index=True, return_inverse=True)
        index, weight = skeleton.top_four(w[corner][first])
        data = [b"OPG1", struct.pack("<iii", len(BONES), len(first), len(corner)), left.pivot.astype("<f4").tobytes(),
                rows[first].astype("<f4").tobytes(), np.c_[index, weight].astype(np.uint8).tobytes(), inverse.reshape(-1).astype("<u2").tobytes()]
        path = os.path.join(bw.OUT, "glove.bytes")
        open(path, "wb").write(b"".join(data))
        bw.write_meta(path, bw.ROOT)
        print("glove", len(tris), "triangles", len(first), "vertices")
    import guns_a
    import guns_b
    import guns_c
    import guns_d
    import guns_e
    import guns_ray
    import guns_staff
    import props
    out = [b"OPP1", struct.pack("<i", len(KEYS))]
    guns = [next(getattr(m, key) for m in (guns_a, guns_b, guns_c, guns_d, guns_e, guns_ray, guns_staff, props) if hasattr(m, key))() for key in KEYS]
    for gun in guns:
        gun.solids.clear()                                  # Blender objects cannot cross processes
    with multiprocessing.get_context("fork").Pool() as pool:
        solved = pool.starmap(solve, [(gun, left, right) for gun in guns], 1)
    for key, poses in zip(KEYS, solved):
        out.append(struct.pack("B", len(key)) + key.encode())
        for (r, t, angles), glove in zip(poses, (right, left, left)):
            _, _, local = glove.bones(angles)
            out.append(struct.pack("<3f4f", *t, *quaternion(r)))
            out += [struct.pack("<4f", *quaternion(q)) for q in local[2:]]
    if "dump" in sys.argv:
        import pickle
        pickle.dump(dict(zip(KEYS, solved)), open("/tmp/w/poses.pkl", "wb"))
    path = os.path.join(bw.OUT, "poses.bytes")
    open(path, "wb").write(b"".join(out))
    bw.write_meta(path, bw.ROOT)


if __name__ == "__main__":
    main()
