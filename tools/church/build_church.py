"""Builds the outside of Sint Matthias for Resources/Church/church.bytes.

    python tools/church/build_church.py      (needs numpy and shapely 2.1 or later)

The proportions come from photographs of the church in Oploo. The survey only covers the
nave, so the rooms, the walls the player touches and the nave roof stay as they were baked.
World/ChurchExterior.cs removes the old tower dressing and draws this in its place.
"""
import os
import sys
import numpy as np
from stone import Face, Mesh, UP, circle, pointed

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../.."))
sys.path.insert(0, os.path.join(ROOT, "tools/characters"))
OUT = os.path.join(ROOT, "Game/Assets/Oploo/Resources/Church")

# The baked tower core ends at 3.335 m from the middle. The new wall stands in front of it, so
# that windows and arches get real depth.
WALL, CORE = 3.55, 3.345
LEDGE = 7.1, 12.6            # the two stone string courses
CORNICE, PARAPET = 20.3, 22.0
DRUM = 2.72                  # the clock storey behind the parapet
CEILING = 9.45               # below this the back of the tower stands inside the nave
FACES = {"front": (-1, 0, 0), "left": (0, 0, 1), "back": (1, 0, 0), "right": (0, 0, -1)}


def rect(x0, y0, x1, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def trefoil(face, r, base, half, d, back, spring, mat="TowerStone"):
    """The stone head inside a lancet: a plate pierced by a rounded cusped arch."""
    outline = pointed(half, spring - .3, spring, r)
    from shapely.geometry import Polygon
    from shapely.ops import unary_union
    hole = unary_union([Polygon(circle(r + x * half, spring + y * half, q * half, 20)) for x, y, q in
                        ((-.42, .12, .43), (.42, .12, .43), (0, .72, .45))] +
                       [Polygon(rect(r - .5 * half, spring - .5, r + .5 * half, spring + .5 * half))])
    shape = Polygon(outline).difference(hole)
    for polygon in face.sheet(mat, shape, d):
        face.edge(mat, polygon.exterior.coords, d, back, False)


def ledge(face, y, reach, d, mat="TowerStone", h=.2):
    """A string course with a sloped top."""
    a, b = -reach, reach
    lo, hi = y - h / 2, y + h / 2
    P = face.at
    m = face.mesh
    m.quad(mat, P(a, lo, d), P(b, lo, d), P(b, hi - .06, d), P(a, hi - .06, d))
    m.quad(mat, P(a, hi - .06, d), P(b, hi - .06, d), P(b, hi + .1, WALL), P(a, hi + .1, WALL))
    m.quad(mat, P(a, lo, CORE), P(b, lo, CORE), P(b, lo, d), P(a, lo, d))
    for x, s in ((a, -1), (b, 1)):
        ring = [P(x, lo, CORE), P(x, lo, d), P(x, hi - .06, d), P(x, hi + .1, WALL), P(x, hi + .1, CORE)]
        if s < 0:
            ring = ring[::-1]
        m.add(mat, [[ring[0], ring[i], ring[i + 1]] for i in range(1, 4)])


def buttress(face, side, y0, y1, d, inner, outer, cap="slope"):
    """One corner pier, ending in a sloped or gabled stone cap."""
    m, P = face.mesh, face.at
    lo, hi = sorted((side * inner, side * outer))
    mid = (lo + hi) / 2
    face.box("TowerBrick", mid, (y0 + y1) / 2, hi - lo, y1 - y0, d, CORE)
    if cap == "slope":
        e = .05
        a, b = lo - e, hi + e
        m.quad("TowerStone", P(a, y1, d + e), P(b, y1, d + e), P(b, y1 + .5, WALL), P(a, y1 + .5, WALL))
        m.quad("TowerStone", P(a, y1 - .1, d + e), P(b, y1 - .1, d + e), P(b, y1, d + e), P(a, y1, d + e))
        m.quad("TowerStone", P(a, y1 - .1, CORE), P(b, y1 - .1, CORE), P(b, y1 - .1, d + e), P(a, y1 - .1, d + e))
        for x, s in ((a, -1), (b, 1)):
            q = [P(x, y1 - .1, CORE), P(x, y1 - .1, d + e), P(x, y1, d + e), P(x, y1 + .5, WALL), P(x, y1 + .5, CORE)]
            if s > 0:
                q = q[::-1]
            m.add("TowerStone", [[q[0], q[i], q[i + 1]] for i in range(1, 4)])
    else:
        e, w = .06, (hi - lo) / 2 + .06
        gable = [(mid - w, y1 - .12), (mid + w, y1 - .12), (mid + w, y1), (mid, y1 + .85), (mid - w, y1)]
        face.slab("TowerStone", gable, d + e, CORE)


def lancets(face):
    """Middle storey: two tall blind windows."""
    holes = [pointed(.5, 7.36, 10.75, s * .98) for s in (-1, 1)]
    face.slab("TowerBrick", rect(-WALL, LEDGE[0], WALL, LEDGE[1]), WALL, CORE, holes, outer=False)
    for s in (-1, 1):
        r = s * .98
        face.slab("WarmBrick", pointed(.5, 7.3, 10.75, r), CORE + .02, CORE, outer=False)
        trefoil(face, r, 7.3, .5, WALL - .06, CORE, 10.75)
        for e in (-1, 1):
            face.box("TowerStone", r + e * .455, 9.05, .09, 3.42, WALL - .05, CORE)
        face.box("TowerStone", r, 7.33, 1.12, .12, WALL + .05, CORE)
        hood(face, pointed(.5, 10.75, 10.75, r), .16, "DarkBrick")


def hood(face, outline, width, mat, d=WALL + .035):
    """A brick arch over an opening, without the sides below the spring."""
    from shapely.geometry import Polygon
    shape = Polygon(outline).buffer(0)
    y = min(p[1] for p in outline)
    ring = shape.buffer(width, join_style="mitre", mitre_limit=4).difference(shape)
    ring = ring.intersection(Polygon(rect(-9, y, 9, y + 9)))
    for polygon in face.sheet(mat, ring, d):
        face.edge(mat, polygon.exterior.coords, d, WALL - .02, False)


def belfry(face):
    """Upper storey: one wide arch around two louvred openings with panels below."""
    big = pointed(1.75, 12.82, 15.75, 0, 14)
    face.slab("TowerBrick", rect(-WALL, LEDGE[1], WALL, CORNICE), WALL, WALL - .1, [big], outer=False)
    hood(face, pointed(1.75, 15.75, 15.75, 0, 14), .2, "DarkBrick")
    inner = WALL - .1
    louvre = [pointed(.46, 14.55, 16.2, s * .86) for s in (-1, 1)]
    panel = [pointed(.42, 12.95, 13.75, s * .86) for s in (-1, 1)]
    face.slab("WarmBrick", pointed(1.75, 12.8, 15.75, 0, 14), inner, CORE, louvre + panel, outer=False)
    for s in (-1, 1):
        r = s * .86
        face.sheet("Ink", _shape(louvre[(s + 1) // 2]), CORE + .012)
        face.sheet("WarmBrick", _shape(panel[(s + 1) // 2]), CORE + .012)
        trefoil(face, r, 12.95, .42, inner + .02, CORE, 13.75)
        face.box("TowerStone", r, 14.5, 1.06, .13, inner + .07, CORE)
        hood(face, pointed(.46, 16.2, 16.2, r), .13, "DarkBrick", inner + .03)
        for k in range(4):
            y = 14.86 + k * .48
            half = .45 if y < 16.2 else .34
            a, b = face.at(r - half, y, inner + .02), face.at(r + half, y, inner + .02)
            c, e = face.at(r + half, y + .24, CORE + .02), face.at(r - half, y + .24, CORE + .02)
            face.mesh.quad("TowerStone", a, b, c, e)
            face.mesh.quad("TowerStone", a - UP * .05, b - UP * .05, b, a)
            face.mesh.quad("TowerStone", e - UP * .05, c - UP * .05, b - UP * .05, a - UP * .05)


def _shape(outline):
    from shapely.geometry import Polygon
    return Polygon(outline).buffer(0)


def crown(face):
    """Corbels, the pierced parapet and its coping."""
    for y, h, d in ((19.02, .14, .05), (19.98, .2, .2), (20.2, .2, .27)):
        face.box("TowerBrick", 0, y, 2 * (WALL + d), h, WALL + d, CORE)
    for k in range(-7, 8):
        r = k * .49
        face.box("DarkBrick", r, 19.45, .22, .26, WALL + .08, CORE)
        face.box("TowerBrick", r, 19.71, .26, .34, WALL + .18, CORE)
    face.box("TowerStone", 0, 20.36, 2 * (WALL + .34), .13, WALL + .34, CORE - .3)
    holes = [pointed(.17, 20.72, 21.32, -2.52 + k * .72, 6) for k in range(8)]
    out, back = WALL + .1, WALL - .14
    face.slab("TowerBrick", rect(-WALL, 20.4, WALL, 21.8), out, back, holes, outer=False)
    inside = Face(face.mesh, -face.n, face.centre)
    inside.slab("TowerBrick", rect(-WALL, 20.4, WALL, 21.8), -back, -out,
                [[(-x, y) for x, y in h] for h in holes], outer=False)
    face.box("TowerStone", 0, 21.88, 2 * WALL, .17, out + .08, back - .08)


def portal(face):
    """Ground floor of the front: a stepped arch, tracery and the oak doors standing open."""
    half, spring = 1.46, 3.5
    face.slab("TowerBrick", rect(-WALL, 0, WALL, LEDGE[0]), WALL, WALL - .1, [pointed(half + .34, -.01, spring, 0, 14, 1.64)], outer=False)
    face.slab("DarkBrick", pointed(half + .36, 0, spring, 0, 14, 1.64), WALL - .1, CORE, [pointed(half, -.01, spring, 0, 14)], outer=False)
    hood(face, pointed(half + .34, spring, spring, 0, 14, 1.64), .24, "DarkBrick", WALL + .06)
    face.sheet("Ink", _shape(pointed(half, spring, spring, 0, 14)), CORE + .01)
    # Three circles and a small one between them, in white stone.
    from shapely.geometry import Polygon
    from shapely.ops import unary_union
    arch = Polygon(pointed(half, spring + .1, spring + .1, 0, 14)).buffer(0)
    holes = []
    for x, y in ((-.6, 4.16), (.6, 4.16), (0, 5.14)):
        cusp = [Polygon(circle(x + .21 * np.sin(a), y + .21 * np.cos(a), .25, 18)) for a in np.radians([0, 120, 240])]
        holes.append(unary_union(cusp))
    holes.append(Polygon(circle(0, 4.5, .15, 16)))
    rim = arch.difference(arch.buffer(-.1))
    rings = [Polygon(circle(x, y, .58, 28)) for x, y in ((-.6, 4.16), (.6, 4.16), (0, 5.14))] + [Polygon(circle(0, 4.5, .24, 20))]
    tracery = unary_union(rings + [rim]).intersection(arch).difference(unary_union(holes))
    for polygon in face.sheet("Ivory", tracery, WALL - .11):
        face.edge("Ivory", polygon.exterior.coords, WALL - .11, CORE, False)
        for ring in polygon.interiors:
            face.edge("Ivory", ring.coords, WALL - .11, CORE, True)
    face.sheet("LeadGlass", arch, CORE + .03)
    face.box("TowerStone", 0, spring + .05, 2 * half + .1, .2, WALL - .06, CORE - .4)
    for s in (-1, 1):
        # Colonnettes on tall stone bases.
        foot = face.at(s * 1.68, 0, WALL + .06)
        face.mesh.lathe("TowerStone", foot, [(0, .19), (.95, .19), (1.15, .12)], 8, 22.5)
        face.mesh.lathe("TowerStone", foot, [(1.15, .1), (3.32, .1)], 12, smooth=True, cap=False)
        face.mesh.lathe("TowerStone", foot, [(3.32, .1), (3.5, .19), (3.62, .19)], 8, 22.5)
        # Door leaves folded back against the wall between the column and the pier.
        leaf, w = s * 2.27, .8
        face.box("PortalOak", leaf, 1.72, w, 3.34, WALL + .11, WALL)
        for k in range(-2, 3):
            face.box("Ink", leaf + k * w / 5, 1.72, .014, 3.3, WALL + .122, WALL)
        for y in (.55, 1.72, 2.9):
            strap(face, leaf, y, w, -s)
        face.mesh.lathe("Ink", face.at(leaf - s * .3, 1.42, WALL + .15), [(0, .035), (.07, .035)], 8)


def strap(face, r, y, w, way):
    """A forged hinge with curled ends."""
    d, back = WALL + .13, WALL + .1
    face.box("Ink", r, y, w * .92, .06, d, back)
    from shapely.geometry import Polygon
    for x in (-.12, .16):
        for up in (-1, 1):
            curl = Polygon(circle(r + x * way, y + up * .11, .1, 14)).difference(Polygon(circle(r + (x + .02) * way, y + up * .11, .065, 14)))
            for polygon in face.sheet("Ink", curl, d):
                face.edge("Ink", polygon.exterior.coords, d, back, False)


def tower(m):
    for name, normal in FACES.items():
        face = Face(m, normal)
        inside = name == "back"
        # On the side walls "right" points to the nave on the left face and to the door on the right face.
        nave = 0 if name in ("front", "back") else (1 if np.dot(face.right, (1, 0, 0)) > 0 else -1)
        if name == "front":
            portal(face)
        elif not inside:
            face.slab("TowerBrick", rect(*((-WALL, 0, 2.95, LEDGE[0]) if nave > 0 else (-2.95, 0, WALL, LEDGE[0]))), WALL, CORE, outer=False)
        if inside:
            face.slab("TowerBrick", rect(-WALL, CEILING, WALL, LEDGE[1]), WALL, CORE, outer=False)
        else:
            lancets(face)
            ledge(face, LEDGE[0], WALL + .02, WALL + .16)
        ledge(face, LEDGE[1], WALL + .02, WALL + .14)
        belfry(face)
        crown(face)
        for side in (-1, 1):
            deep = inside or side == nave
            if not deep:
                buttress(face, side, 0, 4.2, WALL + .36, 2.62, WALL + .1)
                face.box("TowerBrick", side * 3.09, 5.7, .92, 2.9, WALL + .22, CORE)
                face.box("TowerStone", side * 3.09, LEDGE[0] + .02, 1.02, .2, WALL + .3, CORE)
            low = CEILING if deep else LEDGE[0]
            face.box("TowerBrick", side * 3.13, (low + LEDGE[1]) / 2, .84, LEDGE[1] - low, WALL + .17, CORE)
            face.box("TowerStone", side * 3.13, LEDGE[1] + .02, .94, .2, WALL + .24, CORE)
            buttress(face, side, LEDGE[1], 17.95, WALL + .13, 2.76, WALL, "gable")
    m.quad("TowerStone", (-WALL, 20.42, WALL), (WALL, 20.42, WALL), (WALL, 20.42, -WALL), (-WALL, 20.42, -WALL))
    for u in (-1, 1):
        for w in (-1, 1):
            c = (u * (WALL - .12), 0, w * (WALL - .12))
            s = 2 ** .5
            m.lathe("TowerBrick", c, [(20.3, .36 * s), (22.7, .36 * s)], 4, 45)
            for n in FACES.values():
                f = Face(m, n, c)
                f.slab("TowerStone", [(-.42, 22.62), (.42, 22.62), (.42, 22.74), (0, 23.5), (-.42, 22.74)], .42, .3)
            m.lathe("TowerStone", c, [(22.74, .4 * s), (24.1, .02)], 4, 45)


def spire(m):
    turn = 22.5
    wide = 1 / np.cos(np.radians(22.5))    # corner radius of an octagon that is 1 to its sides
    m.lathe("TowerBrick", (0, 0, 0), [(20.4, DRUM * wide), (24.35, DRUM * wide)], 8, turn)
    for k in range(8):
        a = np.radians(45 * k)
        face = Face(m, (np.cos(a), 0, np.sin(a)))
        if k % 2:
            for s in (-.5, .5):
                hole = pointed(.32, 22.1, 23.1, s, 7)
                face.sheet("Ink", _shape(hole), DRUM + .012)
                face.band("DarkBrick", hole, .1, DRUM + .05, DRUM)
        else:
            face.band("DarkBrick", pointed(.98, 21.9, 22.85, 0, 10), .12, DRUM + .05, DRUM)
        face.box("DarkBrick", 0, 24.16, 2.36, .3, DRUM + .16, DRUM)
    slate = [(24.18, 3.42), (24.3, 3.46), (24.75, 2.98), (25.5, 2.58), (26.6, 2.3), (33.2, 1.24)]
    m.lathe("SpireSlate", (0, 0, 0), [(y, r * wide) for y, r in slate], 8, turn)
    for (y0, r0), (y1, r1) in zip(slate[1:], slate[2:]):
        for k in range(8):
            a = np.radians(22.5 + 45 * k)
            e = np.array([np.cos(a), 0, np.sin(a)])
            m.beam("SlateTrim", e * r0 * wide + UP * y0, e * r1 * wide + UP * y1, e, .1, .07)
    for k in range(8):
        a = np.radians(45 * k)
        n = np.array([np.cos(a), 0, np.sin(a)])
        dormer(m, n, *((25.05, .58, 1.05, 2.98) if k % 2 == 0 else (24.75, .36, .55, 3.1)))
    # The open lantern.
    m.lathe("Lead", (0, 0, 0), [(33.05, 1.42 * wide), (33.3, 1.5 * wide), (33.42, 1.24 * wide)], 8, turn)
    m.lathe("Ink", (0, 0, 0), [(33.4, .5), (35.9, .5)], 8, turn, cap=False)
    for k in range(8):
        a = np.radians(45 * k)
        face = Face(m, (np.cos(a), 0, np.sin(a)))
        half = 1.16 * np.tan(np.radians(22.5))
        shape = [(-half, 33.4), (half, 33.4), (half, 35.35), (0, 36.35), (-half, 35.35)]
        hole = pointed(half - .13, 33.75, 34.85, 0, 7)
        face.slab("Lead", shape, 1.18, 1.06, [hole])
        back = Face(m, -face.n)
        back.sheet("Lead", _shape(shape).difference(_shape(hole)), -1.06)
        for x, s in ((-half, 1), (half, -1)):
            face.mesh.beam("Lead", face.at(x * 1.12, 35.3, 1.2), face.at(0, 36.5, 1.2), face.n, .09, .16)
        b = np.radians(22.5 + 45 * k)
        c = np.array([np.cos(b), 0, np.sin(b)]) * 1.27
        m.lathe("Lead", c, [(33.3, .1), (35.75, .09), (36.3, .01)], 6)
    m.lathe("SpireSlate", (0, 0, 0), [(35.3, 1.12 * wide), (36.6, .86 * wide), (42.6, .07)], 8, turn)
    m.lathe("Gold", (0, 0, 0), [(42.5, .05), (42.62, .2), (42.82, .24), (43.02, .18), (43.12, .04)], 12, smooth=True)
    m.box("Ink", (0, 44.15, 0), (.08, 0, 0), (0, 2.1, 0), (0, 0, .08))
    m.box("Ink", (0, 44.55, 0), (.08, 0, 0), (0, .08, 0), (0, 0, 1.1))
    for w in (-.55, .55):
        m.lathe("Ink", (0, 0, w), [(44.45, .02), (44.55, .1), (44.65, .02)], 8)
    m.lathe("Gold", (0, 0, 0), [(45.15, .03), (45.3, .12), (45.45, .02)], 8)


def dormer(m, n, y, half, h, d):
    """A small slated dormer with a pale shutter and a steep pointed roof."""
    face = Face(m, n)
    face.box("SlateTrim", 0, y + h / 2, 2 * half * .8, h, d - .12, 1.8)
    face.box("Lead", 0, y + h * .52, half * 1.15, h * .86, d - .07, d - .3)
    face.box("Ink", 0, y + h * .62, half * .28, h * .2, d - .062, d - .3)
    top, e, eave = y + h, half + .1, d + .12
    P = face.at
    tip = P(0, top + h * 1.5, d - .62)
    corners = [P(-e, top - .05, eave), P(e, top - .05, eave), P(e, top - .05, d - 1.35), P(-e, top - .05, d - 1.35)]
    for a, b in zip(corners, corners[1:] + corners[:1]):
        m.add("SpireSlate", [[a, b, tip]])
    m.quad("SlateTrim", *corners[::-1])
    m.lathe("Lead", tip - UP * .12, [(0, .045), (.42, .01)], 6, cap=False)


def clock(face, y, d):
    """Black dial, gold hour marks and hands at eighteen minutes to eight."""
    from shapely.geometry import Polygon
    disc = Polygon(circle(0, y, .98, 40))
    face.sheet("Ink", disc, d + .03)
    face.edge("Ink", circle(0, y, .98, 40), d + .03, d - .1, False)
    for r0, r1 in ((.92, .97), (.6, .625)):
        face.sheet("Gold", Polygon(circle(0, y, r1, 40)).difference(Polygon(circle(0, y, r0, 40))), d + .036)

    def bar(turn, r0, r1, w, depth, tip=None):
        a = -np.radians(turn)     # r runs to the left for someone looking at the wall in Unity
        way, side = np.array([np.sin(a), np.cos(a)]), np.array([np.cos(a), -np.sin(a)])
        q = [way * r0 - side * w / 2, way * r0 + side * w / 2, way * r1 + side * (tip or w) / 2, way * r1 - side * (tip or w) / 2]
        face.sheet("Gold", Polygon([p + [0, y] for p in q]), depth)
    for k in range(12):
        bar(30 * k, .66, .89, .085 if k % 3 else .15, d + .038)
    bar(252, -.2, .8, .075, d + .06, .03)
    bar(231, -.14, .52, .1, d + .055, .04)
    face.sheet("Gold", Polygon(circle(0, y, .09, 14)), d + .065)


def turret(m):
    c = np.array([1.08, 0, -4.0])
    m.lathe("TowerBrick", c, [(0, 1.42), (.9, 1.42), (1.02, 1.3), (12.35, 1.3)], 24, smooth=True)
    m.lathe("DarkBrick", c, [(12.0, 1.34), (12.3, 1.42), (12.5, 1.42)], 24)
    m.lathe("SpireSlate", c, [(12.42, 1.62), (12.5, 1.64), (13.1, 1.32), (16.7, .05)], 24, smooth=True)
    m.lathe("Ink", c, [(16.6, .05), (16.75, .12), (16.95, .12), (17.1, .035), (18.1, .02)], 8)
    for turn in (0, 90):
        a = np.radians(turn)
        m.box("Ink", c + UP * 17.6, (np.cos(a) * .62, 0, np.sin(a) * .62), (0, .035, 0), (-np.sin(a) * .035, 0, np.cos(a) * .035))
    for n, y in (((-.6, 0, -.8), 3.6), ((-.6, 0, -.8), 8.5), ((.3, 0, -.95), 6.1)):
        face = Face(m, n, c)
        face.box("Ink", 0, y, .16, 1.0, 1.31, 1.2)
        for e in (-.56, .56):
            face.box("TowerStone", 0, y + e, .4, .14, 1.34, 1.2)


def chapel(m):
    """The eight-sided baptistery against the left side of the tower."""
    c = np.array([2.5, 0, 4.85])
    wide = 1 / np.cos(np.radians(22.5))
    inner = 2.3
    m.lathe("DarkBrick", c, [(0, (inner + .1) * wide), (.95, (inner + .1) * wide), (1.05, inner * wide)], 8, 22.5)
    m.lathe("TowerBrick", c, [(1.0, inner * wide), (4.5, inner * wide)], 8, 22.5)
    m.lathe("DarkBrick", c, [(4.1, (inner + .05) * wide), (4.3, (inner + .13) * wide), (4.42, (inner + .13) * wide)], 8, 22.5)
    m.lathe("TowerStone", c, [(4.42, (inner + .2) * wide), (4.58, (inner + .24) * wide)], 8, 22.5)
    m.lathe("ChapelTile", c, [(4.56, (inner + .28) * wide), (7.05, .22)], 8, 22.5)
    m.lathe("TowerStone", c, [(6.95, .26), (7.15, .2), (7.4, .02)], 8, 22.5)
    from shapely.geometry import Polygon
    from shapely.ops import unary_union
    half = inner * np.tan(np.radians(22.5))
    for turn in range(90, 271, 45):
        a = np.radians(turn)
        face = Face(m, (np.cos(a), 0, np.sin(a)), c)
        ring = Polygon(circle(0, 3.05, .56, 28))
        glass = unary_union([Polygon(circle(.16 * np.cos(t), 3.05 + .16 * np.sin(t), .2, 16)) for t in np.radians([0, 90, 180, 270])])
        for polygon in face.sheet("TowerStone", ring.difference(Polygon(circle(0, 3.05, .44, 28))), inner + .05):
            face.edge("TowerStone", polygon.exterior.coords, inner + .05, inner, False)
            for hole in polygon.interiors:
                face.edge("TowerStone", hole.coords, inner + .05, inner, True)
        plate = Polygon(circle(0, 3.05, .45, 28)).difference(glass)
        face.sheet("TowerStone", plate, inner + .02)
        face.sheet("LeadGlass", glass, inner + .01)
        face.sheet("DarkBrick", Polygon(circle(0, 3.05, .74, 28)).difference(ring), inner + .012)
        for s in (-1, 1):
            face.box("TowerStone", s * half * .97, 1.05, .2, .16, inner + .16, inner - .1)


def gables(m):
    """End walls of the aisles, with a stone coping that climbs to the tower. r equals w on the front."""
    face = Face(m, (-1, 0, 0), (2.92, 0, 0))
    for s in (-1, 1):
        far, low, high = (7.15, 7.75, 11.45) if s > 0 else (6.35, 8.5, 11.45)
        face.slab("WarmBrick", [(s * 3.3, 0), (s * far, 0), (s * far, low), (s * 3.3, high)], .1, -.25)
        a, b = face.at(s * (far + .12), low - .02, -.07), face.at(s * 3.4, high + .02, -.07)
        normal = np.cross(b - a, face.n)
        if normal[1] < 0:
            normal = -normal
        m.beam("TowerStone", a, b, normal, .52, .16)
        face.box("TowerStone", s * (far + .02), low - .14, .5, .3, .2, -.32)
        # A strip of roof covers the nave ceiling, which is wider than the surveyed roof here.
        p, q = face.at(s * far, low - .08, 0), face.at(s * 3.3, high - .08, 0)
        back = np.array([4., 0, 0])
        corners = [p, q, q + back, p + back]
        if np.cross(corners[1] - corners[0], corners[3] - corners[0])[1] < 0:
            corners = corners[::-1]
        m.quad("Slate", *corners)
        face.slab("WarmBrick", [(s * (far - .05), 4), (s * far, 4), (s * far, low - .1), (s * (far - .05), low - .1)], -.2, -4)
    # The small stepped gable behind the chapel roof.
    top = [(3.6, 7.75), (4.15, 7.75), (4.7, 7.3), (5.25, 6.85), (5.8, 6.4), (6.35, 5.95), (6.9, 5.5)]
    for (w0, y), (w1, _) in zip(top, top[1:] + [(7.3, 0)]):
        face.box("TowerBrick", (w0 + w1) / 2, (y + 4) / 2, w1 - w0, y - 4, .32, .05)
        face.box("TowerStone", (w0 + w1) / 2, y + .05, w1 - w0 + .06, .14, .38, 0)
        face.box("TowerStone", (w0 + w1) / 2 + .14, y - .16, .2, .3, .36, 0)


def stretch(y):
    """The tower is drawn on the old storey heights, then raised to the slimmer real proportions.
    Nothing below the top of the portal moves."""
    return y + .95 * np.clip((y - 6.62) / .3, 0, 1) + .13 * np.maximum(0, y - 7.3)


def build():
    tall = Mesh()
    tower(tall)
    spire(tall)
    turret(tall)
    for runs in tall.parts.values():
        for points, _, _ in runs:
            points[..., 1] = stretch(points[..., 1])
    m = Mesh()
    m.merge(tall)
    for normal in FACES.values():
        clock(Face(m, normal), stretch(23.05), DRUM + .06)
    chapel(m)
    gables(m)
    # The nave ceiling used to stick out past both sides of the tower.
    m.box("Timber", (17.925, 9.3, 0), (29.65, 0, 0), (0, .24, 0), (0, 0, 10.42))
    return m


if __name__ == "__main__":
    from unity_meta import write_meta
    os.makedirs(OUT, exist_ok=True)
    church = build()
    path = os.path.join(OUT, "church.bytes")
    church.save(path)
    write_meta(OUT, ROOT)
    write_meta(path, ROOT)
    print("church", church.count(), "triangles", os.path.getsize(path), "bytes")
