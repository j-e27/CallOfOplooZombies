"""Attachments, the knife and other small gear. Every part has its own origin, given in `offset` while modelling."""
import math
from mathutils import Matrix
from shapes import Gun


def kit():
    g = Gun("kit")
    g.offset = {}

    def begin(name, finish):
        g.part, g.finish = name, finish
        g.offset[name] = (400. * len(g.offset), 0, 0)
        return len(g.solids)

    def end(first):
        for ob in g.solids[first:]:
            ob.data.transform(Matrix.Translation(g.offset[g.part]))

    # Vertical foregrip. Origin: under the handguard.
    n = begin("Grip", "stipple")
    g.box(0, 3, 0, 27, 9, 56, 2, "polymer")
    g.grip([(-2, 14, 20, 3), (8, 14, 15, 2.6), (34, 15, 16, 2.4), (62, 15.6, 17, 2.5), (74, 16, 18, 2.6), (78, 14, 16, 2.6)], 0, 0, 0)
    g.pin(4, 18, 4, 31)
    end(n)

    # Reflex sight. Origin: on the rail, the window centre is 27 mm up.
    n = begin("Reflex", "anodised")
    g.box(0, 5, 0, 27, 10, 46, 2)
    for z in (-14, 14):
        g.pin(4, z, 3.6, 31)
    frame = g.loft([(4, 27, 17.5, 17, 4.2), (5, 27, 18.6, 18, 4.2), (15, 27, 18.6, 18, 4.2), (16, 27, 17.5, 17, 4.2)])
    g.cut(frame, g.loft([(-20, 27.4, 15.4, 14.6, 4.2), (40, 27.4, 15.4, 14.6, 4.2)]))
    g.side([(-22, 9), (6, 9), (6, 14), (-16, 14)], 27, 2, 1.6)
    g.lathe([(-3, 5), (0, 5.8), (3, 5)], axis="x", at=(15.5, 9, -10), seg=20, finish="rubber")
    g.lathe([(-18, 2), (-15, 2)], y=15.5, seg=12, finish="red")
    end(n)
    n = begin("ReflexGlass", "glass")
    g.loft([(9.4, 27.4, 15.4, 14.6, 4.2), (10.4, 27.4, 15.4, 14.6, 4.2)])
    end(n)

    # Block under a sight that has to look over the rear sight of the gun. Origin: its top, 10 mm deep.
    n = begin("Riser", "anodised")
    g.box(0, -5, 0, 24, 11, 44, 1.6)
    for z in (-13, 13):
        g.pin(-5, z, 3, 26)
    end(n)

    # Scope with three times magnification. Origin: on the rail, the line of sight is 34 mm up.
    n = begin("Scope", "anodised")
    g.box(0, 5, 0, 27, 10, 58, 2)
    for z in (-18, 18):
        g.pin(5, z, 4, 32)
    g.side([(-26, 9), (28, 9), (20, 24), (-18, 24)], 18, 3, 2)
    # Eyepiece, prism housing and front lens, with both ends hollowed out.
    g.lathe([(-60, 15), (-71, 16), (-72, 17), (-72, 20), (-70, 21), (-56, 21), (-52, 17.5), (-40, 17.5)], y=34, seg=44, finish="rubber")
    g.loft([(-44, 34, 17, 17, 2.2), (-34, 34, 18, 18, 3.4), (18, 34, 18, 18, 3.4), (34, 34, 19, 19, 2.2)])
    g.lathe([(30, 18.5), (40, 21.5), (70, 21.5), (72, 20.5), (72, 18), (71, 17), (60, 16.5)], y=34, seg=44)
    g.side([(-28, 50), (26, 50), (22, 55), (-24, 55)], 7, 1.6, 1.2)
    g.box(0, 55, 0, 2.6, 2.4, 38, .8, "red")
    g.lathe([(0, 9), (7, 9), (8, 8)], axis="x", at=(16, 34, -6), seg=24, finish="rubber")
    end(n)
    n = begin("ScopeGlass", "glass")
    g.lathe([(-61, 15.6), (-60.4, 15.6)], y=34, seg=32)
    g.lathe([(60.4, 17), (61, 17)], y=34, seg=32)
    end(n)

    # Barrel extension with ports. Origin: at the muzzle.
    n = begin("Barrel", "parkerized")
    m = g.lathe([(-14, 13), (-12, 15), (14, 15), (16, 14), (18, 14), (20, 16), (92, 16), (94, 14.6)], bore=6.4, seg=40)
    for k in range(3):
        g.cut(m, g.box(0, 12, 40 + 17 * k, 60, 6, 9, 2), g.box(0, 18, 40 + 17 * k, 9, 16, 9, 2))
    for k in range(10):
        a = 2 * math.pi * k / 10
        g.box(15 * math.cos(a), 15 * math.sin(a), 1, 2, 2, 22, .6)
    end(n)

    # Cheek rest that straps on the comb of a stock. Origin: top of the comb.
    n = begin("Stock", "polymer")
    g.loft([(-62, 0, 21, 13, 3), (-58, 1, 24, 16, 2.8), (52, 1, 24, 16, 2.8), (58, 0, 21, 13, 3)])
    g.loft([(-54, 14, 17, 5, 3), (-50, 15, 20, 6, 2.8), (44, 15, 20, 6, 2.8), (48, 14, 17, 5, 3)], "rubber")
    for z in (-34, 30):
        g.loft([(z - 9, -8, 25, 26, 3), (z - 8, -8, 25.6, 26.6, 3), (z + 8, -8, 25.6, 26.6, 3), (z + 9, -8, 25, 26, 3)], "strap")
    end(n)

    # Pull loop on the magazine floor. Origin: the magazine floor.
    n = begin("Quickdraw", "rubber")
    loop = g.loft([(-15, -9, 12, 20, 3.4), (-13, -9, 14, 22, 3.4), (13, -9, 14, 22, 3.4), (15, -9, 12, 20, 3.4)])
    g.cut(loop, g.loft([(-40, -13, 9.5, 13, 3.6), (40, -13, 9.5, 13, 3.6)]))
    end(n)

    # Drum magazine. Origin: where the magazine enters the weapon.
    n = begin("Drum", "polymer")
    g.box(0, -28, 0, 25, 62, 42, 3)
    g.lathe([(-27, 50), (-23, 55), (23, 55), (27, 50)], axis="x", at=(0, -96, 0), seg=56)
    for s in (-1, 1):
        g.lathe([(-1.6, 40), (0, 42), (1.6, 40)], axis="x", at=(s * 27, -96, 0), seg=44)
        g.lathe([(-3, 11), (0, 13), (3, 11)], axis="x", at=(s * 27, -96, 0), seg=24, finish="steel")
        for k in range(8):
            a = k * math.pi / 4
            g.rod([(s * 27, -96 + 17 * math.sin(a), 17 * math.cos(a)), (s * 27, -96 + 37 * math.sin(a), 37 * math.cos(a))], 2.4, seg=8)
    end(n)

    # Combat knife. Origin: middle of the handle, blade along +y, edge forward.
    n = begin("Knife", "steel")
    blade = g.side([(-13, 62, .5), (13, 62, .5), (15, 150, .5), (10, 190), (-4, 222, .4), (-13, 186), (-13, 120)], 4.6, 6, 2.1)
    for s in (-1, 1):
        g.cut(blade, g.side([(-6, 74), (0, 74), (0, 168), (-6, 162)], 2, 3, .5, x=s * 2.4))
    for k in range(7):
        g.cut(blade, g.box(0, 92 + k * 8, -14, 20, 4, 4, .8))
    g.side([(-24, 54), (24, 54), (22, 62), (-22, 62)], 17, 3, 1.6, finish="blued")
    g.grip([(-56, 11, 14, 2.6), (-50, 12, 15, 2.4), (0, 12.6, 16, 2.3), (44, 12.4, 15.6, 2.4), (56, 12, 15, 2.5)], 0, 0, 0, "leather")
    g.grip([(54, 13, 17, 2.6), (57, 14, 18, 2.6), (66, 14, 18, 2.6), (69, 12, 16, 2.6)], 0, 0, 0, "steel")
    end(n)

    # A loose rifle round and a pistol case for the brass that flies out.
    n = begin("Case", "brass")
    g.lathe([(-19, 5.2), (-18.4, 5.7), (-17.4, 5.7), (-17, 4.9), (-16, 4.9), (-15.6, 5.7), (10, 5.4), (14, 3.8), (19, 3.8), (19, 3.2), (12, 3.2)], seg=20)
    end(n)
    n = begin("Shell", "red")
    g.lathe([(-12, 10), (34, 10), (35, 9), (34, 8), (10, 8)], seg=20)
    g.lathe([(-32, 10.4), (-31, 11.2), (-29.6, 11.2), (-29, 10.2), (-11, 10.2)], seg=20, finish="brass")
    end(n)
    return g
