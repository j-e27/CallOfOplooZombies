"""Builds the twelve infected and the four survivors out of photographed people, into Resources/Hollow.

    python tools/characters/build_people.py [0-11 | survivor0-3 | farmer ...] [--draft | --shape]      (needs bpy, numpy, pillow)

The people are Microsoft Rocketbox avatars, see README.md beside this file. Each gets a dead face out of the
facial shapes, wounds, blood and dirt painted in the space of the body, and one texture for everything but loose hair.
--draft paints at half size, --shape leaves the textures alone. Presentation/HollowMesh.cs reads the result.
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter
import geometry
import rocketbox
import skeleton
from build_zombies import ROOT, blur, grey, mix, noise, step, write
from unity_meta import write_meta

OUT = os.environ.get("OPLOO_CHARACTER_OUT", os.path.join(ROOT, "Game/Assets/Oploo/Resources/Hollow"))
SIZE = 2048

# Snarls: weights of facial shapes.
GROAN = {"AU_26_JawDrop": .55, "AU_04_BrowLowerer": .7, "AK_50_NoseSneerLeft": .5, "AK_48_MouthUpperUpLeft": .5, "AU_41_LidDroop": .4}
SNARL = {"AU_10_UpperLipRaiser": .8, "AU_09_NoseWrinkler": .8, "AU_04_BrowLowerer": .9, "AU_25_LipsPart": .8, "AU_16_LowerLipDepressor": .6}
SLACK = {"AU_26_JawDrop": .75, "AU_15_LipCornerDepressor": .7, "AU_41_LidDroop": .7, "AK_26_JawRight": .6}
GAPE = {"AU_27_MouthStretch": .45, "AU_01_InnerBrowRaiser": .6, "AU_05_UpperLidRaiser": .5, "AU_20_LipStretcher": .5}
CROOKED = {"AU_25_LipsPart": .7, "AK_49_MouthUpperUpRight": .9, "AK_51_NoseSneerRight": .8, "AK_24_JawLeft": .7,
           "AU_26_JawDrop": .35, "AU_42_L_Slit": .6}

# gaunt: how far the face has fallen in. bare: skin on the arms. tint: of the dead skin. cloth: how much colour and light the
# clothes keep. cheek: side of the torn cheek (-1 left, 1 right, 0 none). gash: wound on the trunk (x, y in tenths of a
# metre from the breastbone) and its size. ribs: bone shows in it. eye: one eye gone (-1, 1). arm: bitten forearm.
VARIANTS = [
    dict(body="Male_Adult_13", face=GROAN, gaunt=.8, tint=(.80, .84, .68), cloth=(.75, .62), cheek=1, gash=(.5, -1.3, 1.), ribs=False),
    dict(body="Construction_Male_04", face=SNARL, gaunt=.9, tint=(.78, .84, .76), cloth=(.62, .55), cheek=0, gash=(-.6, -.6, .8), arm=-1, bare=True),
    dict(body="Gardener_Male_01", face=SLACK, gaunt=.9, tint=(.74, .80, .70), cloth=(.75, .85), cheek=-1, gash=(.7, .2, 1.1), ribs=True),
    dict(body="Male_Adult_03", face=GAPE, gaunt=1.1, tint=(.84, .84, .74), cloth=(.8, .8), cheek=0, gash=(0, -.3, .9), eye=1),
    dict(body="Male_Adult_14", face=CROOKED, gaunt=.9, tint=(.72, .78, .64), cloth=(.65, .62), cheek=1, gash=(-.7, -1.2, 1.3), ribs=True),
    dict(body="Female_Adult_14", face=GROAN, gaunt=.8, tint=(.78, .84, .78), cloth=(.7, .62), cheek=-1, gash=(.3, -1., .9)),
    dict(body="Male_Adult_20", face=GAPE, gaunt=.9, tint=(.74, .80, .74), cloth=(.8, 1.), cheek=1, gash=(-.4, .3, .8), arm=1, bare=True),
    dict(body="Female_Adult_08", face=SNARL, gaunt=.8, tint=(.80, .84, .72), cloth=(.7, .62), cheek=0, gash=(.5, -.9, 1.1), ribs=True, arm=-1, bare=True),
    dict(body="Business_Male_07", face=SNARL, gaunt=1., tint=(.72, .76, .62), cloth=(.7, .50), cheek=-1, gash=(.7, -.6, 1.2), eye=-1),
    dict(body="Female_Adult_17", face=SLACK, gaunt=.9, tint=(.82, .86, .80), cloth=(.45, .50), cheek=1, gash=(-.5, -1.1, 1.), arm=1, bare=True),
    dict(body="Medical_Male_02", face=CROOKED, gaunt=.9, tint=(.80, .84, .76), cloth=(.55, .52), cheek=0, gash=(.6, -1., 1.1), ribs=True),
    dict(body="Male_Adult_02", face=GROAN, gaunt=1., tint=(.72, .80, .72), cloth=(.7, .55), cheek=-1, gash=(-.3, -.1, 1.2)),
]
# The farmer with the pitchfork, for build_farmer.py to finish: dungarees, and the face of an older man.
FARMER = dict(body="Construction_Male_04", head="Male_Adult_05", drop=(3, 4), check=True, fist=True,
              face={"AU_10_UpperLipRaiser": .6, "AU_09_NoseWrinkler": .7, "AU_04_BrowLowerer": 1., "AU_25_LipsPart": .8, "AU_26_JawDrop": .25},
              gaunt=.45, tint=(.80, .80, .68), cloth=(.50, .42), cheek=0, gash=(-.9, -.4, .7), eye=1, arm=-1, bare=True)
LIVING = dict(face={"AU_04_BrowLowerer": .35, "AU_23_LipTightener": .3}, gaunt=.1, tint=(1, .96, .90), cloth=(.85, .80), clean=True)
SURVIVORS = [dict(LIVING, body=b, bare=False) for b in ("Delivery_Male_01", "Female_Adult_04", "Male_Adult_07", "Male_Adult_05")]

# Where the textures go, in pixels of a 2048 sheet: x, y from the bottom, width, height.
BODY, HEAD, INNER = (0, 0, 2048, 1152), (0, 1152, 1280, 896), (1284, 1152, 312, 352)
HELMET, TOOLS = (1284, 1512, 440, 528), (1604, 1152, 440, 352)
# The face gets most of the room: where the marks of the head texture end up.
WARP_U = ([0, .27, .73, 1], [0, .125, .875, 1])
WARP_V = ([0, .40, .80, 1], [0, .17, .87, 1])


def place(person):
    """Texture place of every vertex in the new sheet, 0..1. Mouth and eyes sit in a corner of the head texture."""
    u, v = person.uv.T
    inner = np.zeros(len(u), bool)
    tri = person.uv[person.tris]
    corner = (person.sheet == 1) & (((tri[..., 0] < .18) & (tri[..., 1] < .41)).all(1) | ((tri[..., 0] < .37) & (tri[..., 1] < .165)).all(1))
    skull = person.w[:, [person.bones.index("head"), person.bones.index("jaw")]].sum(1)[person.source]
    corner &= (skull[person.tris] > .9).all(1)          # the side of the neck comes close on the texture
    inner[person.tris[corner]] = True
    out = np.zeros((len(u), 2))
    for sheet, rect, a, b in ((0, BODY, u, v), (1, HEAD, np.interp(u, *WARP_U), np.interp(v, *WARP_V)),
                              (3, HELMET, u, v), (4, TOOLS, u, v)):
        k = person.kind == sheet
        out[k] = rect_place(rect, a[k], b[k])
    k = inner & (person.kind == 1)
    out[k] = rect_place(INNER, u[k] / .37, v[k] / .42)
    return out, inner


def rect_place(rect, a, b):
    x, y, w, h = rect
    return np.c_[x + 3 + np.clip(a, 0, 1) * (w - 6), y + 3 + np.clip(b, 0, 1) * (h - 6)] / 2048


def sample(image, uv):
    """Bilinear."""
    h, w = image.shape[:2]
    x, y = uv[:, 0] * w - .5, uv[:, 1] * h - .5
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f, g = (x - i)[:, None].astype(np.float32), (y - j)[:, None].astype(np.float32)
    def at(a, b):
        return image[np.clip(b, 0, h - 1), np.clip(a, 0, w - 1)]
    return (at(i, j) * (1 - f) + at(i + 1, j) * f) * (1 - g) + (at(i, j + 1) * (1 - f) + at(i + 1, j + 1) * f) * g


def sink(person, amount):
    """Hollow cheeks, temples and eye sockets, and a thinner neck."""
    v, at = person.v, person.spot
    n = geometry.normals(v, person.source[person.tris])
    def dent(centre, reach, deep):
        d = np.linalg.norm((v - centre) / reach, axis=1)
        v[:] = v - n * (deep * amount * np.exp(-d ** 2 * 1.4) * skull)[:, None]
    skull = np.clip(person.w[:, [person.bones.index("head"), person.bones.index("jaw")]].sum(1), 0, 1)
    inside = np.zeros(len(v), bool)
    _, inner = place(person)
    inside[person.source[inner]] = True
    skull = skull * ~inside          # not the teeth and the eyeballs
    for s, side in (("L", 1), ("R", -1)):
        cheek = (at[s + "Masseter"] + at[s + "Cheek"]) / 2 + [0, -.12, 0]
        dent(cheek, np.array([.34, .30, .40]), .085)
        dent(at[s + "Cheek"] + [side * .12, .05, -.05], np.array([.16, .12, .2]), -.022)       # cheekbone
        dent(at[s + "OuterEyebrow"] + [side * .14, .25, -.35], np.array([.25, .35, .35]), .05)   # temple
        dent(at[s + "EyeBlinkBottom"] + [0, -.10, .05], np.array([.20, .11, .3]), .030)
    neck = person.w[:, person.bones.index("neck_01")]
    middle = person.head["neck_01"]
    thin = 1 - .09 * amount * neck * step(-1.2, .3, v[:, 1] - middle[1])
    v[:, [0, 2]] = (v[:, [0, 2]] - middle[[0, 2]]) * thin[:, None] + middle[[0, 2]]


def checked(picture):
    """A red checked shirt instead of the white one."""
    h, w = picture.shape[:2]
    v, u = (np.mgrid[0:h, 0:w] / np.array([h, w])[:, None, None]).astype(np.float32)
    light = picture.mean(2)
    white = step(.30, .45, light) * step(.20, .11, picture.max(2) - picture.min(2))
    def band(q, a, b):
        return step(a, b, np.abs((q / .0105) % 2 - 1))
    dark = ((band(u, .42, .52) + band(v, .42, .52)) / 2)[..., None]
    cloth = np.array([.62, .11, .085], np.float32) * (1 - dark) + np.array([.13, .065, .075], np.float32) * dark
    line = np.maximum(band(u + .0105, .86, .93), band(v + .0105, .86, .93))[..., None] * .35
    cloth = cloth * (1 - line) + np.array([.70, .58, .40], np.float32) * line
    return mix(picture, cloth * (light[..., None] / .80) ** 1.5, white)


def stains(p, look, seed, at):
    """Blood in the space of the body, so it runs on over skin and cloth."""
    speck, fine = noise(p, 70, seed + 2, 3), noise(p, 230, seed + 1, 2)
    streak = noise(p * np.array([1, .10, 1], np.float32), 75, seed + 3, 2)
    d = p - at["mouth"]
    around = np.exp(-(np.linalg.norm(d * [1, 1.1, .7], axis=-1) / .030) ** 2)
    down = step(.0, -.03, d[..., 1]) * step(-.42, -.02, d[..., 1]) * step(-.10, .0, d[..., 2] + .25 * step(0, -.2, d[..., 1]))
    wide = np.exp(-(d[..., 0] / (.026 + np.clip(-d[..., 1], 0, 1) * .20)) ** 2)
    fresh = step(.52, .70, around * (.55 + .5 * speck) + down * wide * (.15 + .95 * streak) * .95 + (fine - .5) * .25)
    # The wound on the trunk, and the blood that ran down from it.
    x, y, size = look["gash"]
    w = (p - at["chest"] - np.array([x * .1, y * .1, 0])) * [1, .8, .5]
    far = np.linalg.norm(w, axis=-1) / size
    front = step(-.02, .04, p[..., 2])
    soak = step(.60, .78, front * (np.exp(-(far / .10) ** 2) * 1.2
                + step(.0, -.05, w[..., 1]) * step(-.40, -.03, w[..., 1]) * np.exp(-(w[..., 0] / (.07 * size)) ** 2)
                * (.1 + 1.05 * streak)) + (speck - .5) * .5)
    wound = front * step(.062, .045, far + .026 * (speck - .5) + .008 * (fine - .5))
    hands = np.minimum(*[np.linalg.norm(p - at["hand_" + s], axis=-1) for s in "lr"])
    claws = step(.50, .72, np.exp(-(hands / .085) ** 2) + (speck - .5) * .9 + (fine - .5) * .3)
    drops = np.maximum(step(.74, .76, noise(p, 95, seed + 4, 2)), step(.76, .78, noise(p * np.array([1, .4, 1], np.float32), 200, seed + 6, 2))) \
        * step(.48, .62, noise(p, 7, seed + 5, 2))
    bite = np.zeros_like(far)
    if look.get("arm"):
        e = np.linalg.norm((p - at["arm"]) * [1, .8, 1], axis=-1)
        bite = step(.044, .034, e + .018 * (speck - .5))
        soak = np.maximum(soak, step(.55, .75, np.exp(-(e / .075) ** 2) * 1.1 + (speck - .5) * .7))
    blood = np.clip(np.maximum.reduce([fresh, soak, claws * .9, drops * .85]), 0, 1)
    return blood, wound, bite, speck, fine, streak


def flesh(p, speck, fine, seed):
    """Raw meat: fibres along the body, pale fat and dark hollows. Colour and height."""
    fibre = noise(p * np.array([1, .16, 1], np.float32), 210, seed + 30, 2)
    c = np.array([.105, .010, .008], np.float32) * (.20 + 1.2 * fibre[..., None])
    c = mix(c, np.array([.17, .085, .045], np.float32), step(.62, .74, speck) * .45)
    c = mix(c, np.array([.014, .002, .002], np.float32), step(.47, .36, speck) * .9)
    return c, (fibre - .5) * .40 + (speck - .5) * .35


def paint(person, look, uv, inner, at, shade, normal, seed):
    """The sheet: colour (linear), tangent space normal, occlusion and smoothness."""
    clean = look.get("clean")
    hands = person.w[:, [i for i, b in enumerate(person.bones) if b.startswith(("hand", "thumb", "index", "middle", "ring", "pinky"))]].sum(1)
    arms = person.w[:, [person.bones.index(b + s) for b in ("lowerarm", "upperarm") for s in ("_l", "_r")]].sum(1)
    of = person.source
    data = np.c_[person.v[of], normal[of], shade[of], person.uv, hands[of], arms[of], person.kind, inner].astype(np.float32)
    opaque = person.sheet != 2
    cover, a = geometry.rasterise(SIZE, uv, person.tris[opaque], data)
    # Which pixels belong to which triangle's sheet must not blur along the edges.
    geometry.dilate(cover, a, 8 if SIZE == 2048 else 4)
    lit = np.abs(a).sum(2) > 0
    a = a[lit]
    p, ao, source = a[:, :3], np.clip(a[:, 6], 0, 1), a[:, 7:9]
    hand, arm, kind, inside = a[:, 9], a[:, 10], np.round(a[:, 11]).astype(int), a[:, 12] > .5
    half = SIZE / 2048
    c, n = np.zeros((len(a), 3), np.float32), np.zeros((len(a), 2), np.float32)
    gloss = np.zeros(len(a), np.float32)
    for sheet, size in ((0, (2048, 1152)), (1, (2048, 2048)), (3, (512, 512)), (4, (512, 512))):
        k = kind == sheet
        if not k.any():
            continue
        size = tuple(int(s * half) for s in size)
        name = rocketbox.SHEETS[sheet]
        picture = person.image(name, "color", size)[..., :3]
        if sheet == 0 and look.get("check"):
            picture = checked(picture)
        c[k] = sample(picture, source[k]) ** 2.2
        bump = sample(person.image(name, "normal", size)[..., :3], source[k]) * 2 - 1
        n[k] = bump[:, :2] / np.maximum(bump[:, 2:], .3)
        gloss[k] = grey(sample(person.image(name, "specular", size)[..., :3], source[k]))
    head = (kind == 1) & ~inside
    # Skin on the body sheet: the hands, and bare arms, as far as the colour is that of the hands.
    tone = np.median(c[(hand > .95) & (kind == 0)], 0)
    hue = c / np.maximum(c.sum(1, keepdims=True), 1e-4)
    like = np.exp(-(np.linalg.norm(hue - tone / tone.sum(), axis=1) / .09) ** 2)
    limb = np.maximum(step(.35, .6, hand), step(.3, .5, arm + hand) if look.get("bare") else 0)
    skin = np.where(kind == 0, limb * step(.35, .6, like), head.astype(np.float32)).astype(np.float32)
    light = grey(c)
    skin *= np.where(kind == 0, step(.30, .50, light / grey(tone)), 1).astype(np.float32)
    # Hair on the skull keeps its own colour.
    usual = np.median(light[head & (p[:, 2] > at["mouth"][2] - .05)])
    scalp = np.maximum(step(.0, .03, p[:, 1] - at["brow"]), step(.05, .02, p[:, 2]) * step(.0, .03, p[:, 1] - at["mouth"][1]))
    hair = np.where(head, step(.82, .50, light / usual) * scalp, 0).astype(np.float32)
    bare = skin * (1 - hair)
    smooth = np.where(skin > .5, .30 + .5 * gloss, .10 + .9 * gloss).astype(np.float32)
    height = np.zeros(len(a), np.float32)
    grime, mud = noise(p, 9, seed + 20, 4), noise(p, 26, seed + 21, 4)

    # ---- clothes ----
    keep, dark = look["cloth"]
    cloth = (1 - skin) * ~inside
    worn = mix(np.repeat(light[:, None], 3, 1), c, np.full(len(c), keep, np.float32)) * dark
    dust = np.array([.075, .062, .044], np.float32)
    worn = mix(worn, dust * (.6 + .8 * mud[:, None]), step(.40, .75, grime) * (.25 if clean else .55))
    low = step(.50, .0, p[:, 1] + .55 * (mud - .5)) * step(.28, .60, mud + .25 * (grime - .5))
    worn = mix(worn, np.array([.042, .032, .022], np.float32) * (.5 + mud[:, None]), low * (.45 if clean else .8))
    c = mix(c, worn, cloth)
    # ---- skin ----
    if clean:
        c = mix(c, c * np.array(look["tint"], np.float32), skin)
        c = mix(c, c * [.55, .48, .42], step(.50, .72, noise(p, 24, seed + 5, 4)) * .55 * bare)
        # Work gloves.
        glove = (step(.35, .55, hand) * (kind == 0)).astype(np.float32)
        hide = noise(p, 380, seed + 6, 2)
        c = mix(c, np.array([.034, .027, .021], np.float32) * (.6 + .8 * hide[:, None]), glove)
        height += glove * hide * .12
        smooth = smooth * (1 - glove) + glove * .30
    else:
        pale = np.repeat(light[:, None], 3, 1) * np.array([1.0, 1.0, .93], np.float32)
        dead = mix(c, pale, np.full(len(c), .62, np.float32)) * np.array(look["tint"], np.float32) * .62
        # The reddest places, such as lips, nose and ears, turn grey blue.
        red = step(.50, .62, hue[:, 0])
        dead = mix(dead, dead * [.62, .60, .70], red * .6)
        patch, rot = noise(p, 19, seed + 5, 4), noise(p, 12, seed + 15, 4)
        dead = mix(dead, dead * [.58, .42, .50], step(.48, .70, patch) * .75)              # bruises
        dead = mix(dead, dead * [1.02, .98, .62], step(.54, .62, rot) * .55)                # yellow rim
        dead = mix(dead, dead * [.34, .27, .22], step(.60, .70, rot) * .85)                 # rot
        warp = p + .010 * np.stack([noise(p, 42, seed + k, 2) for k in (7, 8, 9)], -1)
        vein = np.maximum(step(.020, .0, np.abs(noise(warp, 26, seed + 10, 2) - .5)),
                          .7 * step(.022, .0, np.abs(noise(warp, 55, seed + 11, 2) - .5))) * step(.42, .60, noise(p, 8, seed + 12, 2))
        dead = mix(dead, dead * [.55, .52, .66], vein * .60)
        for s in "lr":
            e = np.linalg.norm((p - at["eye_" + s]) * [1, 1.15, .6], axis=-1)
            dead = mix(dead, dead * [.26, .17, .19], step(.036, .014, e + .012 * (patch - .5)) * .92)
        scratch = step(.66, .70, noise(p * np.array([1, .20, 1], np.float32), 70, seed + 14, 2)) * step(.45, .7, patch)
        dead = mix(dead, np.array([.085, .014, .012], np.float32), scratch * .8)
        c = mix(c, dead, bare)
        dull = mix(np.repeat(light[:, None], 3, 1), c, np.full(len(c), .45, np.float32))
        c = mix(c, mix(dull, dust, step(.35, .7, grime) * .35) * .8, hair)
        height += bare * (vein * .05 - scratch * .15 - step(.60, .70, rot) * .12 + (noise(p, 420, seed + 16, 2) - .5) * .07)
        smooth += bare * (.06 - .14 * step(.48, .70, patch) + step(.60, .70, rot) * .12)

        blood, wound, bite, speck, fine, streak = stains(p, look, seed, at)
        # Cloth: frayed rips with skin below.
        rip = noise(p * np.array([1, .40, 1], np.float32), 19, seed + 24, 4) + .05 * step(.0, .25, np.abs(p[:, 0])) + .03 * step(.8, .4, p[:, 1])
        thread = (fine - .5) * .035
        hole = step(.752, .760, rip + thread) * cloth * (kind == 0)
        edge = step(.715, .752, rip + thread) * cloth * (kind == 0) * (1 - hole)
        c = mix(c, c * .45, edge * .8)
        under = np.array([.085, .070, .052], np.float32) * (.35 + .9 * mud[:, None]) * np.array(look["tint"], np.float32)
        under = mix(under, np.array([.050, .012, .009], np.float32) * (.4 + 1.2 * fine[:, None]), step(.45, .6, speck) * .75)
        c = mix(c, under, hole)
        height += edge * .25 - hole * .35
        # Torn cheek, down to the teeth.
        torn = np.zeros(len(a), np.float32)
        if look.get("cheek"):
            q = (p - at["cheek"]) * [.9, 1, .75]
            far = np.linalg.norm(q, axis=-1) + .014 * (speck - .5) + .005 * (fine - .5)
            torn = step(.0235, .0205, far) * head
            rim = step(.032, .0235, far) * head * (1 - torn)
            c = mix(c, c * [.50, .16, .15], rim * .85)
            height += rim * .15
        if look.get("eye"):
            s = "l" if look["eye"] < 0 else "r"
            far = np.linalg.norm((p - at["eye_" + s]) * [1, 1.1, .5], axis=-1) + .016 * (speck - .5)
            gone = step(.026, .020, far) * (kind == 1)
            torn = np.maximum(torn, gone)
        open_ = np.maximum.reduce([torn, wound * ~inside, bite * ~inside])
        # Dried blood is nearly black and matt; the middle of a stain still shines.
        thick = np.clip(blood * (.55 + .8 * fine), 0, 1)
        stain = mix(np.broadcast_to(np.array([.052, .0085, .005], np.float32), c.shape),
                    np.array([.030, .0022, .0018], np.float32), thick)
        c = mix(c, c * [.55, .20, .16], blood * .55)
        c = mix(c, stain, blood * step(.25, .75, thick) * .92)
        smooth = smooth + (.60 - smooth) * step(.55, .85, thick) * blood * .8
        meat, relief = flesh(p, speck, fine, seed)
        if look.get("ribs"):
            # Three ribs across the wound on the trunk.
            x, y, size = look["gash"]
            w = p - at["chest"] - np.array([x * .1, y * .1, 0], np.float32)
            line = w[:, 1] - .30 * np.abs(p[:, 0]) + .009 * (speck - .5)
            rib = step(.20, .75, np.cos(line / .030 * 2 * np.pi)) * wound
            bone = np.array([.24, .165, .085], np.float32) * (.35 + .9 * speck[:, None])
            meat = mix(meat * (.35 + .65 * rib[:, None]), bone, rib * step(.68, .48, speck) * .85)
            relief = relief + rib * 1.1
        if look.get("cheek"):
            # The back teeth show through the hole.
            q = p - at["cheek"]
            up = q[:, 1] + .35 * q[:, 2] + .002
            long = .0062 + .004 * (speck - .5)
            row = step(long + .0015, long, np.abs(up)) * step(.0009, .0022, np.abs(up)) * step(.017, .011, np.linalg.norm(q * [.9, 1, .75], axis=-1))
            tooth = row * step(.15, .8, np.abs(np.sin((q[:, 2] + .15 * up) / .0052 * np.pi))) * step(.66, .56, speck) * head
            meat = mix(meat * (1 - .75 * step(.019, .010, np.abs(up)) * torn)[:, None],
                       np.array([.17, .105, .050], np.float32) * (.35 + .9 * fine[:, None]), tooth * .85)
            relief = relief + tooth * .8
        c = mix(c, meat, open_)
        lip = step(.25, .6, open_) * step(1, .75, open_)
        c = mix(c, np.array([.020, .003, .003], np.float32), lip * .8)
        height += -open_ * .6 + open_ * relief * .8
        n *= (1 - .8 * open_)[:, None]
        smooth = smooth + (.58 - smooth) * open_
        # Black nails and filthy fingers.
        tips = np.minimum(*[np.linalg.norm(p - at["tip_" + s], axis=-1) for s in "lr"])
        c = mix(c, c * [.35, .28, .24], step(.07, .02, tips) * skin * .85)
        # Mouth and eyes: brown teeth, clouded pupils.
        ball = inside & (source[:, 0] > .19)
        iris = np.linalg.norm(source - person.iris, axis=1)
        milk = np.array([.36, .36, .29], np.float32) * (.55 + .9 * light[:, None])
        c = np.where(ball[:, None], mix(c * [.9, .62, .45], milk, step(.030, .016, iris) * .80), c)
        c = np.where((inside & ~ball)[:, None], c * [.62, .46, .30] * .8, c)
        smooth = np.where(ball, .78, np.where(inside, .55, smooth))
    if clean:
        smooth = np.where(inside, .75, smooth)
    c = c * (.45 + .55 * ao)[:, None]

    def sheet(values, empty):
        out = np.full((SIZE, SIZE, *values.shape[1:]), empty, np.float32)
        out[lit] = values
        return out
    bump, tall = sheet(n, 0), sheet(height, 0)
    near = sheet(np.ones(len(a), np.float32), 0)
    strength = 2.6 / half * .5
    for axis, k in ((1, 0), (0, 1)):
        ok = np.roll(near, 1, axis) * np.roll(near, -1, axis)
        bump[..., k] -= (np.roll(tall, -1, axis) - np.roll(tall, 1, axis)) * strength * ok
    bump = np.dstack([bump, np.ones((SIZE, SIZE), np.float32)])
    bump = bump / np.linalg.norm(bump, axis=2, keepdims=True) * .5 + .5
    return sheet(c, 0), bump, sheet(ao, 1), np.clip(sheet(smooth, 0), 0, .85)


def save(image, path, linear, size=None, **options):
    im = Image.fromarray((np.clip(image, 0, 1)[::-1] * 255 + .5).astype(np.uint8))
    if size:
        im = im.resize(size, Image.LANCZOS)
    im.save(path, **options)
    write_meta(path, ROOT, linear=linear, cut=path.endswith("_hair.png"))


def dress(person, look, living, uv, inner, at, normal, seed, path):
    """Paints and saves the textures."""
    shade = geometry.occlusion(person.v, person.source[person.tris[person.sheet != 2]], normal)
    colour, bump, ao, smooth = paint(person, look, uv, inner, at, shade, normal, seed)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    save(colour ** (1 / 2.2), path + "_albedo.jpg", False, quality=90, subsampling=0)
    save(bump, path + "_normal.jpg", True, quality=88, subsampling=0)
    # URP Lit reads metalness from red, occlusion from green and smoothness from alpha.
    metal = np.zeros_like(ao)
    save(np.dstack([metal, ao, metal, smooth]), path + "_mask.png", True, (SIZE // 2, SIZE // 2))
    strands = person.image("opacity", "color", (SIZE // 2, SIZE // 2))
    if strands is None or not (person.sheet == 2).any():
        strands = np.zeros((4, 4, 4), np.float32)
    elif not living:
        g = grey(strands[..., :3])
        strands[..., :3] = mix(np.repeat(g[..., None], 3, 2), strands[..., :3], np.full(g.shape, .45)) * .88
    save(strands, path + "_hair.png", False)


def build(name):
    living = name.startswith("survivor")
    farmer = name == "farmer"
    look = SURVIVORS[int(name[8:])] if living else FARMER if farmer else VARIANTS[int(name)]
    seed = 400 + 10 * int(name[8:]) if living else 900 if farmer else 50 * (int(name) + 1)
    person = rocketbox.Person(look["body"], look["face"])
    if look.get("head"):
        person.wear(rocketbox.Person(look["head"], look["face"]), look["drop"])
    skeleton.curl_fingers(person, dict(index=(34, 52, 32), middle=(44, 62, 38), ring=(48, 64, 40), pinky=(50, 64, 40), thumb=(6, 18, 22))
                          if living or look.get("fist") else
                          dict(index=(6, 24, 18), middle=(14, 32, 22), ring=(22, 36, 26), pinky=(26, 40, 28), thumb=(0, 8, 14)))
    sink(person, look["gaunt"])
    ground = person.v[:, 1].min()

    def unity(p):
        return (np.asarray(p) - [0, ground, 0]) * [-.1, .1, .1]
    joints = {n: unity(p) for n, p in person.head.items()}
    joints.update({n + "_end": unity(p) for n, p in person.tail.items()})
    spot = {n: unity(p) for n, p in person.spot.items()}
    person.v = unity(person.v)
    person.tris = person.tris[:, ::-1].copy()
    bones = skeleton.Skeleton(joints)
    weights = skeleton.collapse(person.bones, person.w)
    uv, inner = place(person)
    points, faces = person.v, person.source[person.tris]
    normal = geometry.normals(points, faces)

    # The front of each eyeball.
    eye = {}
    ball = inner & (person.uv[:, 0] > .19)
    eyeballs = points[np.unique(person.source[ball])]
    for s in "lr":
        side = eyeballs[(eyeballs[:, 0] < 0) == (s == "l")]
        front = side[:, 2].max()
        eye[s] = np.array([spot[s.upper() + "Eye"][0], spot[s.upper() + "Eye"][1], front])
    near = np.flatnonzero(ball)
    person.iris = person.uv[near[np.argmax(points[person.source[near]][:, 2])]]
    mouth = (spot["MUpperLip"] + spot["MBottomLip"]) / 2
    at = dict(eye_l=eye["l"], eye_r=eye["r"], mouth=mouth, chest=np.array([0, 1.30, .10]), brow=spot["MMiddleEyebrow"][1] + .03,
              hand_l=joints["middle_02_l"], hand_r=joints["middle_02_r"], tip_l=joints["middle_03_l_end"], tip_r=joints["middle_03_r_end"])
    if look.get("cheek"):
        s = "LR"[look["cheek"] > 0]
        at["cheek"] = spot[s + "MouthCorner"] * .45 + spot[s + "Masseter"] * .55 + [0, .004, .004]
    if look.get("arm"):
        s = "lr"[look["arm"] > 0]
        at["arm"] = joints["lowerarm_" + s] * .5 + joints["hand_" + s] * .5
    path = os.path.join(OUT, name if living else "infected" + name)
    if farmer:
        path = os.path.join(ROOT, "Build/Characters/farmer")
    if "--shape" not in sys.argv:
        dress(person, look, living, uv, inner, at, normal, seed, path)
    levels = [level(person, points, weights, uv, normal, *most) for most in ((None, None), (2300, 220))]
    write(path + ".bytes", bones, {s: e - [0, 0, .0165] for s, e in eye.items()}, levels)
    print(name, look["body"], [[len(t) // 3 for t in l[5]] for l in levels], [len(l[0]) for l in levels],
          "height %.2f" % points[:, 1].max(), flush=True)


class Piece:
    pass


def level(person, points, weights, uv, normal, solid, loose):
    """One level of detail: points, normals, texture places, bones, shares and two lists of triangles."""
    out, sets, base = [], [], 0
    for cut, budget in ((False, solid), (True, loose)):
        tris = person.tris[(person.sheet == 2) == cut]
        if not len(tris):
            sets.append(np.zeros(0, int))
            continue
        used, t = np.unique(tris, return_inverse=True)
        part = Piece()
        part.v, part.uv = points[person.source[used]], (person.uv if cut else uv)[used]
        part.w, part.n, part.tris = weights[person.source[used]], normal[person.source[used]], t.reshape(-1, 3)
        if budget:
            geometry.decimate(part, budget)
        # Locks of hair have a front and a back on the same points, which leaves them without a direction. They face away from the head.
        size = np.linalg.norm(part.n, axis=1)
        away = part.v - np.where(part.v[:, 1:2] > 1.5, [0, 1.68, .02], part.v * [0, 1, 0])
        n = np.where(size[:, None] < .5, away, part.n)
        part.n = n / np.linalg.norm(n, axis=1, keepdims=True)
        out.append((part.v, part.n, part.uv, *skeleton.top_four(part.w)))
        sets.append(part.tris.reshape(-1) + base)
        base += len(part.v)
    return [np.concatenate(x) for x in zip(*out)] + [sets]


if __name__ == "__main__":
    names = [a for a in sys.argv[1:] if a[0] != "-"]
    if "--draft" in sys.argv:
        SIZE = 1024
    for n in names or [*map(str, range(len(VARIANTS))), *(f"survivor{i}" for i in range(len(SURVIVORS)))]:
        build(n)
