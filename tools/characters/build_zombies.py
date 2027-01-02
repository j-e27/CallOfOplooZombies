"""Builds the first set of infected out of MakeHuman. Only the farmer still uses one of them (number 1).

build_people.py made the villagers and survivors in the game now, with the painting tools in this file.
The result goes to Build/Characters.

    python tools/characters/build_zombies.py [variant ...]      (needs bpy, numpy, pillow)

See README.md beside this file for the source assets and their licences.
"""
import os
import struct
import sys
import numpy as np
from PIL import Image, ImageFilter
import geometry
import human as mh
import skeleton
from unity_meta import write_meta

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
OUT = os.path.join(ROOT, "Build/Characters")
SIZE = 2048

M = "macrodetails/"


def both(name, weight):
    a, b = name.split("/")
    return {f"{a}/l-{b}": weight, f"{a}/r-{b}": weight}


def gaunt(amount, sex="male", old=.6, muscle="averagemuscle", weight="minweight", thin=.6):
    young = 1 - old
    m = {M + f"caucasian-{sex}-old": old, M + f"caucasian-{sex}-young": young}
    for age, share in (("old", old), ("young", young)):
        m[M + f"universal-{sex}-{age}-{muscle}-{weight}"] = share * thin
        m[M + f"universal-{sex}-{age}-averagemuscle-averageweight"] = share * (1 - thin)
    m["head/head-fat-decr"] = .55 * amount
    m["head/head-age-incr"] = .5 * amount
    for name, w in (("cheek/cheek-volume-decr", .9), ("cheek/cheek-bones-incr", .5),
                    ("cheek/cheek-inner-decr", .5), ("eyes/eye-push1-in", .45), ("eyes/eye-bag-incr", .5),
                    ("eyes/eye-bag-in", .4), ("eyes/eye-height2-incr", .25)):
        m.update(both(name, w * amount))
    return m


VARIANTS = [
    # Shopkeeper in a striped shirt and jeans.
    dict(morph={**gaunt(1.0), "nose/nose-scale-vert-incr": .3}, wear=["male_casualsuit03"], shoes="shoes01",
         skin="old_caucasian_male", relief=.35, hair="short04", brow="eyebrow001", tint=(.80, .86, .72), cloth=(.62, .55),
         bite=(.45, -.2), torn=(.042, .020, -.022), seed=1),
    # Mill hand in overalls. Broad, bare forearms.
    dict(morph={**gaunt(.75, old=.4, muscle="maxmuscle", weight="averageweight", thin=.45),
                "head/head-square": .6, "chin/chin-width-incr": .5}, wear=["male_worksuit01"], shoes="shoes02",
         skin="middleage_caucasian_male", hair="short01", beard="beard_short", brow="eyebrow006",
         tint=(.84, .85, .74), cloth=(.42, .55), bite=(-.5, .3), torn=(-.030, .075, -.03), seed=2),
    # Farmer in a padded field coat.
    dict(morph={**gaunt(1.05, old=.9, thin=.7), "head/head-oval": .5}, wear=["male_casualsuit05"], shoes="shoes04",
         skin="old_caucasian_male", hair=None, beard=None, brow="eyebrow008", tint=(.74, .82, .74),
         cloth=(.8, .75), bite=(.1, .6), torn=(.012, -.024, .004), seed=3),
    # Churchgoer in a suit.
    dict(morph={**gaunt(.95, old=.75, thin=.75), "head/head-rectangular": .7}, wear=["male_elegantsuit01"],
         shoes="shoes03", skin="middleage_caucasian_male", hair="short02", brow="eyebrow010",
         tint=(.78, .84, .78), cloth=(.7, .8), bite=(-.35, -.4), torn=(-.050, .045, -.045), seed=4),
    # Fisherman in a wool sweater.
    dict(morph={**gaunt(.8, old=.7, weight="averageweight", thin=.4), "head/head-round": .5},
         wear=["toigo_fisherman_sweater", "toigo_wool_pants"], shoes="shoes02", skin="old_caucasian_male",
         hair=None, beard="beard_short", brow="eyebrow012", tint=(.78, .83, .70), cloth=(.45, .5),
         bite=(.55, .1), torn=(.036, .012, -.018), seed=5),
    # Village woman.
    dict(morph=gaunt(.85, sex="female", old=.45, thin=.55), wear=["female_casualsuit01"], shoes="shoes05",
         skin="middleage_caucasian_female", hair="bob01", brow="eyebrow003", tint=(.80, .86, .78),
         cloth=(.6, .6), bite=(-.4, .1), torn=(-.034, .008, -.016), seed=6),
]

# The player as team mates see each other: healthy, in a field coat, hands closed round a weapon.
SURVIVOR = dict(morph={M + "caucasian-male-young": 1., M + "universal-male-young-averagemuscle-averageweight": .45,
                       M + "universal-male-young-maxmuscle-averageweight": .55, "head/head-square": .35},
                wear=["male_casualsuit05"], shoes="shoes04", skin="young_caucasian_male", hair="short04", beard="beard_short",
                brow="eyebrow001", tint=(1, .93, .86), cloth=(.62, .78), bite=(0, 0), torn=(0, 0, 0), seed=7, clean=True)

# Atlas regions: pixel rectangle (x, y from the bottom, w, h) and the part of the source UV it shows.
HEAD = ((1280, 0, 768, 1280), (.630, .140, .370, .690))
HANDS = ((640, 1280, 640, 320), (.355, .0, .415, .2075))
SKIN = ((0, 1280, 640, 640), (0, 0, 1, 1))
CLOTH = [((0, 0, 1280, 1280), (0, 0, 1, 1)), ((1280, 1280, 768, 768), (0, 0, 1, 1))]
SHOES = ((640, 1600, 448, 448), (0, 0, 1, 1))
EYES = ((1088, 1600, 192, 192), (0, 0, 1, 1))
TEETH = ((1088, 1792, 192, 192), (0, 0, 1, 1))
HAIR = [((0, 0, 512, 512), (0, 0, 1, 1)), ((512, 0, 256, 256), (0, 0, 1, 1)), ((512, 256, 256, 256), (0, 0, 1, 1))]


def noise(p, scale, seed, octaves=3):
    """Smooth 3D value noise, about 0..1."""
    rng = np.random.default_rng(seed)
    table = rng.random((32, 32, 32), dtype=np.float32)
    out = np.zeros(p.shape[:-1], np.float32)
    gain, total = 1., 0.
    q = p * scale + 100 + seed * 3.7
    for _ in range(octaves):
        i = np.floor(q).astype(np.int32)
        f = (q - i).astype(np.float32)
        f = f * f * (3 - 2 * f)
        value = 0
        for c in range(8):
            o = np.array([c & 1, c >> 1 & 1, c >> 2])
            w = np.prod(np.where(o, f, 1 - f), -1)
            k = (i + o) % 32
            value = value + w * table[k[..., 0], k[..., 1], k[..., 2]]
        out += gain * value
        total += gain
        gain *= .5
        q = q * 2.03 + 11.3
    return out / total


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (np.asarray(b, np.float32) - a) * t[..., None]


def grey(c):
    return c @ np.array([.3, .59, .11], np.float32)


def blur(image, radius):
    im = Image.fromarray(np.clip(image * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(radius)), np.float32) / 255


class Atlas:
    def __init__(self, size=(SIZE, SIZE)):
        w, h = size
        self.size = size
        self.colour = np.zeros((h, w, 3), np.float32)
        self.height = np.zeros((h, w), np.float32)
        self.mask = np.zeros((h, w, 3), np.float32)      # occlusion, smoothness, skin
        self.mask[..., 0] = 1
        self.alpha = np.ones((h, w), np.float32)

    def place(self, region, uv):
        (x, y, w, h), (u0, v0, du, dv) = region
        inside = (uv - [u0, v0]) / [du, dv]
        return (np.array([x, y]) + inside * [w, h]) / self.size

    def source(self, path, region):
        """Crop and scale a source texture into a region, bottom row first."""
        (_, _, w, h), (u0, v0, du, dv) = region
        im = Image.open(path).convert("RGBA")
        W, H = im.size
        box = (u0 * W, (1 - v0 - dv) * H, (u0 + du) * W, (1 - v0) * H)
        im = im.transform((w, h), Image.EXTENT, box, Image.BICUBIC) if w > (u0 + du - u0) * W else \
            im.resize((w, h), Image.LANCZOS, box=tuple(np.clip(box, 0, [W, H, W, H])))
        return np.asarray(im, np.float32)[::-1] / 255

    def bake(self, region, uv, tris, attributes):
        (x, y, w, h), _ = region
        # Rasterise in a square buffer that covers the region only.
        size = max(w, h)
        local = (self.place(region, uv) * self.size - [x, y]) / size
        cover, image = geometry.rasterise(size, local, tris, attributes.astype(np.float32))
        geometry.dilate(cover, image, 12)
        return cover[:h, :w], image[:h, :w]

    def store(self, region, colour, height, mask, alpha=None):
        x, y, w, h = region[0]
        self.colour[y:y + h, x:x + w] = colour
        self.height[y:y + h, x:x + w] = height
        self.mask[y:y + h, x:x + w] = mask
        if alpha is not None:
            self.alpha[y:y + h, x:x + w] = alpha

    def normals(self, strength):
        gx = (np.roll(self.height, -1, 1) - np.roll(self.height, 1, 1)) * strength
        gy = (np.roll(self.height, -1, 0) - np.roll(self.height, 1, 0)) * strength
        n = np.dstack([-gx, -gy, np.ones_like(gx)])
        return n / np.linalg.norm(n, axis=2, keepdims=True) * .5 + .5


def dirt_and_blood(p, look, places):
    """Shared stains, so blood runs across skin and cloth without a seam."""
    seed = look["seed"] * 10
    mouth = places["mouth"]
    d = p - mouth
    # Down the chin, neck and chest from the mouth, with drips.
    streak = noise(p * [1, .12, 1], 55, seed + 1, 2)
    fall = step(.02, -.05, d[..., 1]) * step(-.50, -.05, d[..., 1])
    wide = np.exp(-(d[..., 0] / (.035 + np.clip(-d[..., 1], 0, 1) * .22)) ** 2)
    front = step(-.10, .02, d[..., 2] + .12 * step(0, -.3, d[..., 1]))
    spill = np.clip(fall * wide * front * (.35 + 1.1 * streak), 0, 1)
    around = np.exp(-(np.linalg.norm(d * [1, 1.0, .8], axis=-1) / .034) ** 2) * (.55 + .6 * streak)
    speck = noise(p, 70, seed + 2, 3)
    blood = step(.50, .72, spill * .8 + around * .8 + (speck - .5) * .75 + .14)
    # A large old wound on the torso, soaked through.
    x, side = look["bite"]
    wound = places["chest"] + np.array([x * .16, side * .10, 0])
    w = np.linalg.norm((p - wound) * [1, .8, .55], axis=-1)
    soak = step(.15, .04, w + .20 * (speck - .5) + .22 * (streak - .5))
    blood = np.maximum(blood, soak * .9 * step(-.02, .05, p[..., 2]))
    core = step(.052, .018, w + .035 * (speck - .5)) * step(-.02, .05, p[..., 2])
    hands = np.minimum(*[np.linalg.norm(p - places["hand_" + s], axis=-1) for s in "lr"])
    blood = np.maximum(blood, step(.24, .03, hands + .16 * (speck - .45)) * .85)
    splash = step(.655, .70, noise(p, 26, seed + 3, 4)) * step(.0, .6, noise(p, 5, seed + 4, 1) - .25)
    blood = np.maximum(blood, splash * .8)
    return np.clip(blood, 0, 1), core, speck


def bloody(colour, height, smooth, blood, core, speck):
    dry = np.array([.034, .0075, .005], np.float32) * (1 + .9 * (speck[..., None] - .5))
    wet = np.array([.075, .005, .004], np.float32)
    colour = mix(colour, mix(np.broadcast_to(dry, colour.shape).copy(), wet, step(.55, 1, blood)), blood * .9)
    flesh = np.array([.12, .016, .012], np.float32) * (.45 + 1.1 * speck[..., None])
    colour = mix(colour, flesh, core)
    height = height + core * (speck - .9) * .5 + blood * .03
    smooth = smooth + (.62 - smooth) * step(.6, 1, blood) * .8 + core * .25
    return colour, height, np.clip(smooth, 0, .8)


def paint_skin(atlas, region, look, uv, tris, attributes, places):
    source = atlas.source(os.path.join(mh.WEB, "textures", f"skin_{look['skin']}.jpg"), region)[..., :3]
    cover, a = atlas.bake(region, uv, tris, attributes)
    p, ao = a[..., :3], np.clip(a[..., 6], 0, 1)
    seed = look["seed"] * 10
    c = source ** 2.2
    g = grey(c)
    detail = grey(source) - grey(blur(source, 5))
    if look.get("clean"):
        grime = step(.50, .75, noise(p, 22, seed + 5, 4))
        c = mix(c * np.array(look["tint"], np.float32) * .82, c * [.42, .36, .30], grime * .55)
        gloves = np.minimum(*[np.linalg.norm(p - places["hand_" + s], axis=-1) for s in "lr"])
        hide = noise(p, 380, seed + 6, 2)
        glove = step(.19, .18, gloves)
        c = mix(c, np.array([.040, .033, .026], np.float32) * (.7 + .6 * hide[..., None]), glove)
        c *= (.42 + .58 * ao)[..., None]
        atlas.store(region, c, detail * 2 + glove * hide * .10, np.dstack([ao, .36 + .05 * grime - .08 * glove, 1 - glove]))
        return
    # Drained, uneven and slightly green.
    c = mix(c, np.dstack([g] * 3), np.full(g.shape, .62)) * np.array(look["tint"], np.float32) * .50
    blotch = noise(p, 17, seed + 5, 3)
    c = mix(c, c * [.50, .36, .42], step(.46, .72, blotch) * .8)
    pale = noise(p, 9, seed + 6, 2)
    c = mix(c, c * [1.18, 1.17, 1.02], step(.5, .75, pale) * .6)
    # Rot: dark, sunken patches with a yellow green rim.
    rot = noise(p, 13, seed + 15, 4)
    c = mix(c, c * [.95, .92, .50], step(.55, .62, rot) * .6)
    c = mix(c, c * [.30, .24, .22], step(.61, .70, rot) * .85)
    # Branching veins from two warped ridges.
    warp = p + .012 * np.dstack([noise(p, 40, seed + 7, 2), noise(p, 40, seed + 8, 2), noise(p, 40, seed + 9, 2)])
    ridge = np.abs(noise(warp, 24, seed + 10, 2) - .5)
    vein = step(.022, .0, ridge) * step(.38, .62, noise(p, 7, seed + 11, 2))
    c = mix(c, c * [.50, .52, .66], vein * .65)
    height = detail * 2.2 + vein * .035 + (noise(p, 420, seed + 12, 2) - .5) * .05
    smooth = .36 + .10 * (pale - .5) - .08 * blotch
    # Sunken, bruised sockets, dark lips and ears.
    for s in "lr":
        e = np.linalg.norm((p - places["eye_" + s]) * [1, 1.15, .8], axis=-1)
        c = mix(c, c * [.20, .13, .15], step(.041, .014, e + .008 * (blotch - .5)) * .93)
    lips = np.exp(-(np.linalg.norm((p - places["mouth"]) * [.75, 2.0, 1], axis=-1) / .022) ** 2)
    c = mix(c, c * [.35, .2, .24], lips * .8)
    # Torn cheek and scratched skin.
    cheek = places["cheek"]
    k = np.linalg.norm((p - cheek) * [1, .75, 1], axis=-1)
    speck = noise(p, 95, seed + 13, 3)
    torn = step(.030, .019, k + .020 * (speck - .5))
    rim = step(.040, .028, k + .020 * (speck - .5)) * (1 - torn)
    cuts = step(.665, .70, noise(p * [1, .22, 1], 62, seed + 14, 2)) * step(.45, .7, blotch)
    c = mix(c, np.array([.045, .010, .010], np.float32), rim * .9)
    c = mix(c, np.array([.13, .020, .016], np.float32) * (.3 + 1.5 * speck[..., None]), torn)
    c = mix(c, np.array([.11, .02, .018], np.float32), cuts * .85)
    height += -torn * .45 + torn * speck * .5 + rim * .12 - cuts * .16
    smooth = smooth + torn * .3
    blood, core, stain = dirt_and_blood(p, look, places)
    c, height, smooth = bloody(c, height, smooth, blood, core * 0, stain)
    # Dirt under and around the nails.
    nail = np.minimum(*[np.linalg.norm(p - places["tip_" + s], axis=-1) for s in "lr"])
    c = mix(c, c * [.35, .28, .24], step(.075, .02, nail) * .8)
    c *= (.42 + .58 * ao)[..., None]
    mask = np.dstack([ao, smooth * (.6 + .4 * ao), 1 - .8 * np.maximum(blood, torn)])
    atlas.store(region, c, height, mask)


def paint_cloth(atlas, region, look, part, tris_uv, attributes, places, shoes=False):
    source = atlas.source(part.texture, region)[..., :3]
    uv, tris = tris_uv
    cover, a = atlas.bake(region, uv, tris, attributes)
    p, ao = a[..., :3], np.clip(a[..., 6], 0, 1)
    seed = look["seed"] * 10 + (7 if shoes else 0)
    c = source ** 2.2
    g = grey(c)
    fade, dark = (.5, .5) if shoes else look["cloth"]
    c = mix(c, np.dstack([g] * 3), np.full(g.shape, 1 - fade)) * dark
    lum = grey(source)
    detail = lum - grey(blur(source, 9))
    dust = noise(p, 8, seed + 20, 4)
    c = mix(c, np.array([.085, .068, .045], np.float32), step(.30, .72, dust) * .72)
    # Mud from the hems up and everywhere a body lies on the ground.
    mud = noise(p, 24, seed + 21, 4)
    low = step(.55, .02, p[..., 1] + .42 * (mud - .5))
    c = mix(c, np.array([.050, .038, .026], np.float32) * (.6 + .8 * mud[..., None]), low * .85)
    worn = step(.62, .74, noise(p, 34, seed + 22, 3))
    c = mix(c, c * 1.55 + .012, worn * .4)
    height = detail * look.get("relief", 1.6) + (noise(p, 260, seed + 23, 1) - .5) * .05
    smooth = np.full(g.shape, .34 if shoes else .13, np.float32) + .08 * low
    skin = np.zeros_like(g)
    if not shoes and not look.get("clean"):
        # Rips: a ragged dark edge with bruised skin beneath, stretched along the thread.
        r = noise(p * [1, .42, 1], 17, seed + 24, 4)
        place = noise(p, 4.5, seed + 25, 1)
        limb = step(.0, .22, np.abs(p[..., 0])) * .06 + step(.75, .35, p[..., 1]) * .03
        level = r + .16 * (place - .5) + limb
        hole = step(.735, .75, level)
        edge = step(.70, .735, level) * (1 - hole)
        c = mix(c, c * .28, edge)
        under = np.array([.075, .060, .042], np.float32) * (.3 + mud[..., None])
        c = mix(c, under, hole)
        height += edge * .22 - hole * .3
        skin = hole * .7
        smooth += hole * .18
    blood, core, stain = dirt_and_blood(p, look, places)
    if shoes:
        blood, core = blood * .3, core * 0
    if look.get("clean"):
        blood, core = blood * 0, core * 0
    c, height, smooth = bloody(c, height, smooth, blood * .92, core, stain)
    c *= (.40 + .60 * ao)[..., None]
    atlas.store(region, c, height, np.dstack([ao, smooth, skin * (1 - blood)]))


def simple(atlas, region, path, tint, smooth, alpha=False, drain=0):
    s = atlas.source(path, region)
    c = s[..., :3] ** 2.2
    c = mix(c, np.dstack([grey(c) ** .7] * 3), np.full(c.shape[:2], drain)) * np.array(tint, np.float32)
    x = np.dstack([np.ones(c.shape[:2]), np.full(c.shape[:2], smooth), np.zeros(c.shape[:2])])
    atlas.store(region, c, grey(s[..., :3]) * .6, x, s[..., 3] if alpha else None)
    return s


def build(index):
    look = SURVIVOR if index == "survivor" else VARIANTS[index]
    h = mh.Human(look["morph"])
    closed = dict(index=(44, 62, 40), middle=(54, 72, 46), ring=(58, 74, 48), pinky=(60, 74, 48), thumb=(10, 26, 30))
    skeleton.curl_fingers(h, closed if index == "survivor" else dict(
        index=(16, 34, 26), middle=(26, 42, 30), ring=(34, 48, 34), pinky=(38, 52, 36), thumb=(4, 14, 22)))
    clothes = [h.item(n) for n in look["wear"]]
    shoes = h.item(look["shoes"])
    if len(clothes) == 2:
        # Keep the trousers inside the sweater: pull their waist in below the overlap.
        waist = clothes[1]
        n = geometry.normals(waist.v, waist.tris)
        top = h.head["spine_01"][1]
        waist.v -= n * (.16 * step(top - 1.3, top - .4, waist.v[:, 1]))[:, None]
    body = h.body(np.concatenate([p.hides for p in clothes + [shoes]]))
    eyes, teeth = h.item("low-poly"), h.item("teeth_front")
    hair = [(h.item(look[k]), HAIR[i]) for i, k in enumerate(("hair", "brow", "beard")) if look.get(k)]
    parts = [body, *clothes, shoes, eyes, teeth, *(p for p, _ in hair)]

    ground = shoes.v[:, 1].min()

    def unity(p):
        return (np.asarray(p) - [0, ground, 0]) * [-.1, .1, .1]
    joints = {n: unity(p) for n, p in h.head.items()}
    joints.update({n + "_end": unity(p) for n, p in h.tail.items()})
    for part in parts:
        part.v = unity(part.v)
        part.tris = part.tris[:, ::-1].copy()
        part.w = skeleton.collapse(h.bones, part.w)
        part.n = geometry.normals(part.v, part.tris)
    bones = skeleton.Skeleton(joints)
    eye = {s: eyes.v[(eyes.v[:, 0] < 0) == (s == "l")].mean(0) for s in "lr"}
    mouth = teeth.v.mean(0) + [0, 0, .012]
    places = dict(eye_l=eye["l"], eye_r=eye["r"], mouth=mouth, chest=joints["spine_03"] * [0, 1, 0] + [0, -.02, .1],
                  hand_l=joints["middle_01_l"], hand_r=joints["middle_01_r"],
                  tip_l=joints["middle_03_l"], tip_r=joints["middle_03_r"],
                  cheek=mouth + np.array(look["torn"]))

    # Occlusion of every part against the whole figure.
    solid = [p for p in parts if p not in [x for x, _ in hair]]
    base = np.cumsum([0] + [len(p.v) for p in solid])
    everything = np.concatenate([p.v for p in solid]), np.concatenate([p.tris + o for p, o in zip(solid, base)])
    shade = geometry.occlusion(*everything, np.concatenate([p.n for p in solid]))
    atlas = Atlas()

    def data(k):
        p = solid[k]
        return np.c_[p.v, p.n, shade[base[k]:base[k + 1]]]

    def regions_of(part):
        """The atlas region of every body triangle."""
        uv = part.uv[part.tris]
        out = np.zeros(len(part.tris), int)
        for i, (_, (u, v, du, dv)) in enumerate((HEAD, HANDS), 1):
            out[((uv >= [u, v]) & (uv <= [u + du, v + dv])).all((1, 2))] = i
        return out
    which = regions_of(body)
    for i, region in enumerate((SKIN, HEAD, HANDS)):
        paint_skin(atlas, region, look, body.uv, body.tris[which == i], data(0), places)
    for k, part in enumerate(clothes):
        paint_cloth(atlas, CLOTH[k], look, part, (part.uv, part.tris), data(1 + k), places)
    k = 1 + len(clothes)
    paint_cloth(atlas, SHOES, look, shoes, (shoes.uv, shoes.tris), data(k), places, True)
    simple(atlas, EYES, os.path.join(mh.WEB, "textures/eye_ice.jpg"),
           *(((1, 1, 1), .8) if look.get("clean") else ((.66, .62, .52), .72, False, .8)))
    simple(atlas, TEETH, teeth.texture, (.85, .68, .40), .5)
    strands = Atlas((768, 512))
    for part, region in hair:
        dark = (.30, .27, .24) if look["seed"] != 3 else (.6, .58, .55)
        simple(strands, region, part.texture, dark, .28, True)

    os.makedirs(OUT, exist_ok=True)
    name = os.path.join(OUT, index if index == "survivor" else f"infected{index}")

    def save(image, path, linear, size=None, **options):
        im = Image.fromarray((np.clip(image, 0, 1)[::-1] * 255 + .5).astype(np.uint8))
        if size:
            im = im.resize(size, Image.LANCZOS)
        im.save(path, **options)
        write_meta(path, ROOT, linear=linear, cut=path.endswith("_hair.png"))
    save(atlas.colour ** (1 / 2.2), name + "_albedo.jpg", False, quality=91, subsampling=0)
    save(atlas.normals(3.2), name + "_normal.jpg", True, quality=91, subsampling=0)
    # URP Lit reads metalness from red, occlusion from green and smoothness from alpha.
    metal = np.zeros_like(atlas.height)
    save(np.dstack([metal, atlas.mask[..., 0], metal, atlas.mask[..., 1]]), name + "_mask.png", True, (1024, 1024))
    save(np.dstack([strands.colour ** (1 / 2.2), strands.alpha]), name + "_hair.png", False)

    # Two levels of detail.
    budgets = [dict(body=5200, cloth=4200, shoes=800, eyes=172, teeth=220, hair=1500, brow=192, beard=900),
               dict(body=1300, cloth=1300, shoes=240, eyes=48, teeth=0, hair=420, brow=0, beard=220)]
    levels = []
    for budget in budgets:
        opaque, cut = [], []

        def take(part, amount, region, into, sheet):
            if amount == 0:
                return
            copy = mh.Part(part.name, part.v, part.uv, part.tris, part.w)
            geometry.decimate(copy, amount)
            if region is None:
                w = regions_of(copy)
                for i, r in enumerate((SKIN, HEAD, HANDS)):
                    t = copy.tris[w == i]
                    if len(t):
                        into.append((copy, t, sheet.place(r, copy.uv)))
            else:
                into.append((copy, copy.tris, sheet.place(region, copy.uv)))
        take(body, budget["body"], None, opaque, atlas)
        total = sum(len(c.tris) for c in clothes)
        for k, part in enumerate(clothes):
            take(part, int(budget["cloth"] * len(part.tris) / total), CLOTH[k], opaque, atlas)
        take(shoes, budget["shoes"], SHOES, opaque, atlas)
        take(eyes, budget["eyes"], EYES, opaque, atlas)
        take(teeth, budget["teeth"], TEETH, opaque, atlas)
        for part, region in hair:
            take(part, budget["hair" if region is HAIR[0] else "brow" if region is HAIR[1] else "beard"],
                 region, cut, strands)
        levels.append(merge([opaque, cut]))
    write(name + ".bytes", bones, eye, levels)
    print(index, look["wear"], [[len(t) // 3 for t in l[5]] for l in levels], [len(l[0]) for l in levels],
          "height %.2f" % body.v[:, 1].max(), flush=True)
    return bones, levels


def merge(groups):
    v, n, uv, bone, weight, sets, base = [], [], [], [], [], [], 0
    for group in groups:
        faces = []
        for part, tris, place in group:
            used, tris = np.unique(tris, return_inverse=True)
            order, share = skeleton.top_four(part.w[used])
            v.append(part.v[used]); n.append(part.n[used]); uv.append(place[used])
            bone.append(order); weight.append(share)
            faces.append(tris.reshape(-1) + base)
            base += len(used)
        sets.append(np.concatenate(faces) if faces else np.zeros(0, int))
    return [np.concatenate(x) for x in (v, n, uv, bone, weight)] + [sets]


def write(path, bones, eye, levels):
    """Little endian: see Presentation/HollowMesh.cs for the reader."""
    with open(path, "wb") as f:
        f.write(b"OPH2" + struct.pack("<i", len(skeleton.BONES)))
        for i, name in enumerate(skeleton.BONES):
            parent = skeleton.PARENT[name]
            f.write(struct.pack("<i", skeleton.BONES.index(parent) if parent else -1))
            f.write(np.r_[bones.at[i], bones.local[i], bones.frame[i].ravel()].astype("<f4").tobytes())
        f.write(np.r_[eye["l"], eye["r"]].astype("<f4").tobytes())
        f.write(struct.pack("<i", len(levels)))
        for v, n, uv, bone, weight, sets in levels:
            assert len(v) < 65536
            f.write(struct.pack("<ii", len(v), len(sets)))
            f.write(np.c_[v, n, uv].astype("<f4").tobytes())
            f.write(np.c_[bone, weight].astype(np.uint8).tobytes())
            for s in sets:
                f.write(struct.pack("<i", len(s)) + s.astype("<u2").tobytes())
    write_meta(path, ROOT)


if __name__ == "__main__":
    for i in [a if a == "survivor" else int(a) for a in sys.argv[1:]] or [*range(len(VARIANTS)), "survivor"]:
        build(i)
