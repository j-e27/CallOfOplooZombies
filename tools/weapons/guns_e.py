"""The fourth delivery for the weapon box: six old or small firearms, the ones you hope not to get.
Dimensions follow the real weapons, in millimetres."""
import math
from guns_a import sights
from shapes import Gun


def haak():
    g = Gun("haak")                                     # Luger P08
    g.finish = "blued"
    # Tapered barrel, open to the front of the frame.
    g.lathe([(28, 12), (40, 12), (42, 9.6), (120, 7.2), (122, 8.4), (134, 8.4), (135, 7.4)], bore=4.6, seg=32)
    ext = g.side([(38, 9), (38, -10), (-78, -10), (-86, -4, 3), (-82, 7, 3), (-40, 10)], 20, 3, 1.8)
    g.cut(ext, g.box(0, 9, -20, 10.4, 16, 92, 1))
    g.box(0, 1, -20, 10, 8, 88, .8, "steel")
    # The toggle: two links with a knee between them, and round knobs at the knee.
    g.side([(26, 10), (26, 2), (-24, 2), (-24, 10), (-16, 13), (18, 13)], 9.6, 2, 1.2, part="link", finish="steel")
    g.side([(-22, 11), (-22, 3), (-70, 1), (-74, 6), (-62, 13), (-30, 14)], 9.6, 2, 1.2, part="toggle", finish="steel")
    for s in (-1, 1):
        knob = g.lathe([(-4, 8.4), (-3, 9.6), (3, 9.6), (4, 8.4)], axis="x", at=(s * 13, 9, -30), finish="blued", part="toggle", seg=28)
        g.lathe([(-1, 4), (1, 4)], axis="x", at=(s * 17, 9, -30), finish="steel", part="toggle", seg=20)
    g.anchor["knee"], g.anchor["hinge"], g.anchor["linkend"] = (0, 8, -24), (0, 8, -68), (0, 8, 20)
    g.side([(125, 6), (133, 6), (130.4, 20, .6), (127.6, 20, .6)], 3, .6, .4)
    r = g.box(0, 15.4, -76, 13, 10, 7, 1)
    g.cut(r, g.box(0, 20.4, -76, 3.4, 7, 20, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 20, 129), (0, 20, -76)
    # Frame and the raked grip.
    frame = g.side([(36, -8), (36, -22, 3), (22, -27), (-14, -27), (-24, -36), (-62, -118), (-58, -124, 3), (-100, -124, 3), (-104, -114), (-80, -52), (-84, -34), (-94, -22, 4), (-88, -8, 3)], 23, 3, 2)
    g.cut(frame, g.side([(-6, -26), (14, -26), (14, -42), (-14, -42)], 40, 4, .2))
    g.guard([(24, -26), (30, -36), (26, -50), (8, -55), (-12, -51), (-22, -42), (-26, -34)], 8.6, 3)
    for s in (-1, 1):
        g.side([(-34, -40), (-68, -38), (-78, -58), (-98, -116), (-66, -116)], 6, 5, 2.2, x=s * 12.2, finish="checkered")
        g.pin(-108, -80, 2.8, 3, x=s * 15)
    g.side([(24, -13), (24, -20), (-6, -20), (-10, -13)], 3, 2, .8, x=-12.4)
    g.side([(-66, -14), (-84, -12), (-84, -18), (-66, -20)], 3, 1.6, .8, x=-12.4, finish="steel")
    g.pin(-32, -22, 3.6, 28)
    g.trigger(-25, -2, 21, 7, "steel", 7)
    g.curved_mag(-38, -50, 84, 27, 12.5, -23, 0, "blued", ribs=False, floor=False)
    for s in (-1, 1):                                    # wooden foot with its button
        g.lathe([(-1.6, 5), (0, 6), (1.6, 5)], axis="x", at=(s * 7, -124, -84), finish="oldwood", part="mag", seg=20)
    g.side([(-62, -121), (-100, -121), (-100, -132, 3), (-66, -132, 3)], 15, 2, 1.6, finish="oldwood", part="mag")
    g.mark("HAAK 08", -1, 14, -3, 5)
    g.mark("9 mm  No 1908", 1, 6, -3, 3)
    g.anchor.update(back=(0, 0, -92), optic=(0, 15, -10), grip=(0, -70, -58), gripangle=22, gripsize=(15, 23), muzzle=(0, 0, 135), eject=(0, 14, -4), hold="pistol")
    return g


def zak():
    g = Gun("zak")                                      # Walther PPK
    g.finish = "blued"
    top = [(-10.6, -9), (10.6, -9), (10.6, 5)] + [(x, 12 - (abs(x) / 10.6) ** 3 * 7) for x in (8, 4, 0, -4, -8)] + [(-10.6, 5)]
    slide = g.along(top, -58, 84, 1.2, part="slide")
    g.cut(slide, g.box(7, 8, 34, 18, 16, 28, 1.5), g.lathe([(20, 7), (120, 7)], seg=24),
          g.along([(-20, -30), (20, -30), (20, -7.6), (-20, -7.6)], -20, 60, .1))
    for s in (-1, 1):
        g.slots(slide, -52, 3.6, 9, lambda z: g.box(s * 11.2, 0, z, 2, 16, 1.6, .1))
    sights(g, 74, -48, 15.6, base=11, part="slide", rear_w=12, dots=False)
    g.part = "body"
    g.lathe([(0, 7), (20, 6.6), (84, 6.4), (88, 6), (92, 6)], finish="steel", bore=4.2, seg=28)
    frame = g.side([(82, -8), (82, -18, 4), (30, -22), (-10, -23), (-18, -30), (-36, -86), (-30, -96, 4), (-74, -96, 3), (-78, -88), (-62, -40), (-66, -28), (-80, -17, 3), (-76, -9, 2), (-56, -8)], 20, 3, 1.8)
    g.cut(frame, g.side([(-4, -22), (18, -22), (18, -38), (-10, -38)], 30, 4, .2))
    g.guard([(28, -22), (32, -32), (26, -43), (8, -47), (-8, -45), (-18, -37), (-21, -28)], 8.4, 2.8)
    for s in (-1, 1):                                    # brown wrap-round grip plates
        g.side([(-22, -34), (-54, -33), (-60, -46), (-74, -90), (-40, -90)], 6, 5, 2.4, x=s * 10.8, finish="checkered")
        g.pin(-62, -54, 2.6, 3, x=s * 13.6)
    g.side([(-34, 6), (-48, 9), (-54, 4), (-50, 0), (-36, 1)], 4, 2, 1, x=-12, part="slide", finish="steel")
    g.side([(-52, -4), (-60, 4), (-66, 11, 3), (-74, 9, 3), (-71, 1), (-60, -12)], 7, 2.4, 1, part="hammer")
    g.pin(-17, -22, 3, 24)
    g.trigger(-22, 2, 20, 7, "steel", 6)
    g.curved_mag(-30, -38, 66, 27, 12, -16, 0, "steel", ribs=False)
    g.side([(-38, -91), (-27, -97, 3), (-22, -105, 3), (-31, -109, 3), (-52, -101)], 13, 2, 1.6, finish="polymer", part="mag")      # finger rest
    g.mark("ZAK  7.65", -1, 30, 0, 4.4, part="slide")
    g.anchor.update(back=(0, 0, -80), optic=(0, 12, -28), grip=(0, -54, -42), gripangle=16, gripsize=(13.6, 22), muzzle=(0, 0, 92), eject=(9, 8, 34), hold="pistol", maghold=(0, -92, -54))
    return g


def pijp():
    g = Gun("pijp")                                     # Sten Mk II
    g.finish = "parkerized"
    # The back of the tube belongs to the stock, which is put away while aiming. It would fill the view under the sight.
    tail = g.lathe([(-172, 17), (-170, 19), (-73, 19)], seg=44, part="stock")
    g.cut(tail, g.box(18, 6, -30, 16, 7, 130, 1.5))
    tube = g.lathe([(-73, 19), (104, 19), (106, 17.6)], seg=44)
    g.cut(tube, g.box(17, 7, 40, 16, 16, 54, 2), g.box(18, 6, -30, 16, 7, 130, 1.5))
    g.lathe([(-4, 15), (68, 15)], finish="steel", part="bolt", seg=28)
    g.rod([(12, 6, 20), (30, 9, 20), (39, 11, 20)], 4.4, "steel", "bolt")
    # Magazine housing on the left, turned round the tube.
    sleeve = g.lathe([(14, 20.6), (15, 22), (69, 22), (70, 20.6)], seg=44)
    g.cut(sleeve, g.box(20, 7, 42, 20, 20, 48, 2))
    g.box(-31, 0, 42, 34, 24, 46, 2.4)
    g.side([(70, 6), (76, 6), (76, -8), (70, -8)], 12, 1.4, 1, x=-34)
    # Barrel nut with its holes, and the bare barrel.
    nut = g.lathe([(100, 18), (102, 20), (166, 20), (169, 17)], seg=40)
    g.cut(nut, *[g.lathe([(-30, 5), (30, 5)], axis="x", at=(0, 0, z), seg=20) for z in (118, 134, 150)],
          *[g.lathe([(-30, 5), (30, 5)], axis="y", at=(0, 0, z), seg=20) for z in (118, 134, 150)])
    g.lathe([(98, 9), (236, 8.4), (238, 7.6)], bore=4.8, finish="blued")
    g.side([(88, 17), (100, 17), (96, 42), (92, 42)], 6, 1.6, 1)
    for s in (-1, 1):
        g.side([(86, 16), (102, 16), (99, 42, 2), (89, 42, 2)], 2.4, 1.6, .8, x=s * 7)
    r = g.side([(-70, 15), (-50, 15), (-54, 46, 4), (-66, 46, 4)], 13, 4, 1.6)
    g.cut(r, g.lathe([(-90, 2.8), (-30, 2.8)], y=41, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 41, 94), (0, 41, -60)
    # Trigger box and the plain steel stock.
    g.side([(36, -14), (36, -34, 3), (-64, -34, 3), (-64, -14)], 27, 3, 2)
    for z in (28, -56):
        g.pin(-25, z, 3, 28.6)
    g.pin(-26, -20, 4, 34)
    g.guard([(26, -33), (27, -50), (14, -59), (-8, -60), (-22, -54), (-26, -34)], 14, 2.6)
    g.trigger(-32, 0, 21, 7, "steel", 6)
    g.grip([(-2, 11, 19, 3.4, 0), (10, 10.6, 17, 3, 0), (46, 11.4, 17.6, 3, 0), (84, 11.6, 18, 3.2, 0), (88, 10, 16, 3.4, 0)], 18, -30, -50, "parkerized")
    g.lathe([(-186, 17), (-184, 20), (-168, 20), (-166, 17)], part="stock", seg=36)
    g.rod([(0, -2, -180), (0, -4, -300), (0, -4, -372)], 9, "parkerized", "stock", 20)
    g.rod([(0, -8, -196), (0, -60, -230), (0, -74, -250), (0, -96, -368)], 5, "parkerized", "stock", 14)
    g.side([(-368, 14, 5), (-368, -112, 5), (-378, -112, 5), (-378, 14, 5)], 26, 3, 2, part="stock")
    # The magazine sticks out to the left.
    g.loft([(24.6, 0, 74, 8, 5, -112), (26, 0, 76, 9, 5, -112), (57, 0, 76, 9, 5, -112), (58.4, 0, 74, 8, 5, -112)], "blued", "mag", 40)
    g.box(-190, 0, 41.6, 5, 21, 38, 1.4, "blued", "mag")
    g.mark("PIJP MK II", -1, -26, 0, 6)
    g.anchor.update(back=(0, 0, -230), optic=(0, 19.4, -16), comb=(0, 6, -270), grip=(0, -74, -63), gripangle=18, gripsize=(11.4, 18), fore=(0, 0, 134), foresize=(20, 20), muzzle=(0, 0, 238), eject=(18, 7, 40), hold="long",
                    handle=(38, 11, 20), magtop=(-48, 0, 41.6), maghold=(-168, 0, 41.6), magend=(-192, 0, 41.6), magdir=(-1000, 0, 0), magaxis=(0, 0, 1000))
    return g


def prik():
    g = Gun("prik")                                     # Skorpion vz. 61
    g.finish = "blued"
    upper = g.side([(74, 15, 4), (74, -8, 3), (-108, -8, 3), (-112, 0, 4), (-108, 15, 5)], 27, 3, 2.4)
    g.cut(upper, g.box(0, 14, 24, 13, 12, 42, 2))
    g.box(0, 5, 24, 12, 10, 40, 1.4, "steel", "bolt")
    for s in (-1, 1):
        g.side([(-14, 9), (-96, 9), (-96, 3), (-14, 3)], 2.4, 2.4, 1, x=s * 13.4)
        knob = g.lathe([(-5, 5), (-4, 6.4), (4, 6.4), (5, 5)], axis="x", at=(s * 17, 6, 40), finish="steel", part="handle", seg=24)
    g.side([(70, -4), (70, -32, 4), (28, -34), (-34, -32), (-86, -26), (-104, -14), (-106, -4)], 24, 3, 2)
    for y, z in ((-14, 62), (-20, -30), (-14, -92)):
        g.pin(y, z, 2.8, 25.4)
    g.side([(-30, -14), (-34, -19), (-54, -18), (-54, -13)], 3, 1.6, 1, x=-13, finish="steel")
    g.lathe([(70, 10), (86, 9.4), (88, 7), (128, 6.6), (130, 6)], bore=3.9, seg=28)
    g.side([(108, 4), (120, 4), (117, 28), (111, 28)], 7, 1.6, 1)
    for s in (-1, 1):
        g.side([(106, 6), (122, 6), (120, 31, 3), (108, 31, 3)], 2.2, 1.6, .7, x=s * 6)
    r = g.box(0, 21, -92, 14, 16, 8, 1.2)
    g.cut(r, g.box(0, 29, -92, 3.4, 7, 20, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 28, 114), (0, 28, -92)
    # The wire stock, folded forward over the top.
    for s in (-1, 1):
        g.rod([(s * 15.6, 0, -100), (s * 15.6, 17, -84), (s * 15.6, 19, 92), (s * 11, 17, 98)], 2.6, "steel")
        g.lathe([(-3, 6), (-2, 7), (2, 7), (3, 6)], axis="x", at=(s * 15, 0, -100), seg=20)
    g.guard([(26, -33), (28, -46), (16, -56), (-6, -57), (-20, -50), (-24, -32)], 9, 2.6)
    g.trigger(-31, 2, 20, 7, "steel", 6)
    g.grip([(-2, 12, 20, 3, 0), (12, 12, 17, 2.6, -1), (38, 13.4, 18.4, 2.4, 0), (70, 14, 19.4, 2.5, 0), (84, 12.6, 17.6, 2.8, 0), (88, 9, 13, 2.8, 0)], 20, -28, -48, "walnut")
    g.curved_mag(-24, 50, 116, 31, 14, 6, 14, "blued", ribs=False)
    g.mark("PRIK 61", -1, 4, -1, 4.6)
    g.anchor.update(back=(0, 0, -112), optic=(0, 15.4, -40), comb=(0, 19, -40), grip=(0, -68, -60), gripangle=20, gripsize=(13.2, 18.6), fore=(0, -84, 58), foresize=(8, 17), foreangle=90, muzzle=(0, 0, 130), eject=(0, 16, 24), hold="mag",
                    handle=(-20, 6, 40))
    return g


def licht():
    g = Gun("licht")                                    # M1 Carbine
    g.finish = "parkerized"
    fore = g.loft([(-90, -20, 15.6, 18, 3), (-84, -20, 17.4, 20, 2.8), (40, -20, 18.4, 19, 2.8), (110, -16, 18.4, 18, 2.7), (214, -11, 16, 15, 2.7), (250, -9, 14, 12, 2.8), (254, -9, 12, 10, 3)], "laminate")
    g.cut(fore, g.box(0, 6, 60, 22, 22, 330, 1), g.box(0, -30, 58, 18, 50, 44, 2))
    receiver = g.side([(104, 11, 3), (104, -7), (-86, -7), (-92, 3, 4), (-70, 11, 4)], 24, 3, 2.2)
    g.cut(receiver, g.box(4, 11, 44, 20, 12, 66, 3))
    g.box(3, 6, 44, 15, 10, 64, 3, "steel", "bolt")
    g.box(14, 0, 84, 4, 8, 90, 1.2, "parkerized", "bolt")
    g.side([(44, 5), (32, 7), (30, -2), (42, -4)], 13, 2.6, 1.8, x=21, part="bolt")
    guard = g.loft([(104, 7, 13, 11, 2.6), (108, 7, 14.6, 12.4, 2.4), (240, 6, 13, 11, 2.4), (244, 6, 11, 9, 2.6)], "laminate")
    g.cut(guard, g.box(0, -5, 180, 60, 18, 300, .1))
    g.lathe([(94, 11), (246, 8.6), (248, 7.8), (396, 7.2), (398, 6.6)], bore=3.9)
    g.lathe([(250, 13.4), (251, 14.6), (264, 14.6), (265, 13.4)], y=-5, seg=32)             # front band
    g.side([(366, 4), (386, 4), (382, 16), (370, 16)], 10, 2, 1.2)
    g.side([(372, 13), (380, 13), (378, 32), (374, 32)], 2.4, .5, .4)
    for s in (-1, 1):
        g.side([(368, 13), (384, 13), (387, 33, 2), (373, 32, 2)], 2.2, 1.8, .7, x=s * 6.6)
    r = g.side([(-82, 9), (-62, 9), (-64, 24), (-68, 38, 3), (-76, 38, 3), (-80, 24)], 13, 3, 1.4)
    g.cut(r, g.lathe([(-120, 2.4), (-40, 2.4)], y=32, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 32, 376), (0, 32, -72)
    g.side([(34, -36), (32, -44), (-42, -43), (-44, -35)], 14, 2, 1.3)
    g.guard([(30, -41), (28, -56), (12, -64), (-12, -65), (-30, -60), (-40, -50), (-42, -38)], 11, 3)
    g.trigger(-39, -8, 20, 7, "steel", 6)
    g.curved_mag(-26, 58, 92, 37, 16, 2, 3, "parkerized", floor_finish="parkerized")
    g.loft([(-82, -20, 15.2, 18, 2.8), (-106, -25, 15, 17.6, 2.6), (-138, -36, 15, 19.4, 2.3), (-164, -45, 15.4, 22.4, 2.3), (-200, -50, 17, 29, 2.6), (-260, -55, 18.6, 40, 2.8), (-350, -64, 19.6, 54, 3), (-372, -68, 19.6, 58, 3.2)], "laminate", "stock")
    g.loft([(-380, -70, 17.6, 57, 3.2), (-377, -70, 19.4, 59, 3.2), (-371, -68, 20, 59, 3.2)], "parkerized", "stock")
    g.mark("LICHT M1", -1, 6, 2, 4)
    g.anchor.update(back=(0, 0, -94), optic=(0, 11, 0), comb=(0, -17, -250), grip=(0, -42, -141), gripangle=62, gripsize=(15.2, 20.4), fore=(0, -13, 180), foresize=(17.4, 17), muzzle=(0, 0, 398), eject=(10, 11, 44), hold="long",
                    handle=(27, 2, 37))
    return g


def boer():
    g = Gun("boer")                                     # Lee-Enfield No. 4
    g.finish = "blued"
    # Wood nearly to the muzzle.
    fore = g.loft([(-92, -21, 16, 18, 3), (-86, -21, 18, 20, 2.8), (40, -22, 19.4, 20, 2.8), (110, -17, 19, 19, 2.7), (300, -10, 17, 17, 2.7), (520, -7, 14.6, 14, 2.7), (526, -7, 12.6, 12, 2.9)], "walnut")
    g.cut(fore, g.box(0, 9, 30, 25, 28, 260, 1), g.box(0, -30, 62, 22, 50, 66, 2))
    guard = g.loft([(116, 7, 15, 13, 2.6), (120, 7, 17, 14.4, 2.4), (300, 6, 15.4, 13, 2.4), (516, 4, 13, 11.4, 2.4), (520, 4, 11, 9.4, 2.6)], "walnut")
    g.cut(guard, g.box(0, -7, 320, 60, 20, 460, .1))
    g.lathe([(100, 12), (518, 8.4), (610, 8), (612, 7.4)], bore=4.2)
    for z, r in ((330, 18.4), (522, 16)):
        band = g.loft([(z - 6, -3, r - .8, r + 1.6, 2.4), (z - 5, -3, r + .6, r + 3, 2.4), (z + 5, -3, r + .4, r + 2.8, 2.4), (z + 6, -3, r - 1, r + 1.4, 2.4)])
    receiver = g.side([(118, 13, 3), (118, -10), (-88, -10), (-96, 0, 4), (-90, 13, 4)], 28, 3, 2.4)
    g.cut(receiver, g.box(3, 12, 26, 20, 20, 104, 3), g.box(0, 12, -70, 20, 20, 90, 3))
    # Bolt with its turned-down handle right behind the trigger.
    g.lathe([(-104, 8.6), (-102, 9.6), (76, 9.6)], finish="steel", part="bolt", seg=28)
    g.lathe([(-124, 6), (-122, 8), (-104, 8), (-103, 6)], finish="steel", part="bolt", seg=24)
    g.rod([(6, 2, -58), (20, -3, -58), (32, -16, -60)], 4.6, "steel", "bolt")
    g.lathe([(-9, 5), (-6, 8.6), (5, 9), (9, 5)], axis="x", at=(36, -22, -61), finish="steel", part="bolt", seg=24)
    # Sights: a blade between ears and the flip aperture.
    g.side([(586, 5), (606, 5), (602, 17), (590, 17)], 12, 2, 1.4)
    g.side([(592, 14), (600, 14), (598, 34), (594, 34)], 2.4, .5, .4)
    for s in (-1, 1):
        g.side([(588, 14), (604, 14), (606, 36, 2), (594, 35, 2)], 2.4, 1.8, .7, x=s * 7)
    for s in (-1, 1):
        g.side([(-92, 8), (-72, 8), (-76, 24), (-88, 24)], 4, 2, 1.2, x=s * 12)
    r = g.side([(-86, 19), (-78, 19), (-78, 41, 4), (-86, 41, 4)], 21, 3, 1.4)
    g.cut(r, g.lathe([(-130, 2.6), (-40, 2.6)], y=34, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 34, 596), (0, 34, -82)
    g.side([(30, -38), (28, -46), (-44, -45), (-46, -37)], 15, 2, 1.3)
    g.guard([(26, -43), (25, -58), (10, -67), (-14, -68), (-32, -62), (-42, -52), (-44, -40)], 11, 3)
    g.trigger(-41, -8, 21, 7, "steel", 7)
    g.curved_mag(-30, 62, 60, 62, 19, 4, 4, "blued", floor_finish="blued")
    g.loft([(-84, -21, 15.6, 18, 2.8), (-108, -26, 15.6, 18, 2.6), (-140, -37, 15.4, 20, 2.3), (-166, -46, 15.8, 23, 2.3), (-200, -51, 17.6, 30, 2.6), (-260, -56, 19.4, 41, 2.8), (-360, -67, 20.6, 58, 3), (-390, -71, 20.6, 62, 3.2)], "walnut", "stock")
    g.loft([(-399, -73, 18.6, 61, 3.2), (-396, -73, 20.4, 63, 3.2), (-389, -71, 21, 63, 3.2)], "brass", "stock")
    g.mark("BOER No 4", -1, 40, 1, 5)
    g.anchor.update(back=(0, 0, -98), optic=(0, 13.4, 96), comb=(0, -18, -250), grip=(0, -42, -142), gripangle=62, gripsize=(15.6, 21), fore=(0, -12, 210), foresize=(18.4, 18), muzzle=(0, 0, 612), eject=(10, 10, 30), hold="long",
                    handle=(36, -22, -61))
    return g


# Gun Game finishers share the SCAR hand positions and removable feed block.
def finisher(key, height, end):
    g = Gun(key)
    g.finish = "parkerized"
    g.box(0, -22, 4, 42, 34, 252, 5)
    g.guard([(46, -38), (46, -58), (32, -67), (0, -68), (-16, -61), (-24, -40)], 14, 3.8)
    g.trigger(-35, 6, 25, 8, "steel", 8)
    g.grip([(-2, 15, 25, 3, 1), (16, 14.6, 20.6, 2.6, -2), (46, 16, 22, 2.5, 0), (84, 16.6, 24.4, 2.7, -2), (104, 16, 24, 3, -4)], 19, -35, -47, "stipple")
    g.curved_mag(-28, 86, 102, 60, 25, 4, 0, "olive", floor_finish="rubber")
    g.box(0, -9, 226, 49, 44, 140, 8, "stipple")
    for z in range(168, 295, 12):
        g.box(0, -10, z, 51, 45, 5, 2, "rubber")
    for s in (-1, 1):
        for z in (-94, -66, 22, 106):
            g.pin(-26, z, 4, 4, x=s * 21)
        g.box(s * 9, height - 4, -85, 6, 15, 10, 1, "steel")
        g.box(s * 9, height + 2, -85, 5, 3, 11, 1, "white")
    g.box(0, height - 18, -85, 26, 20, 14, 2)
    g.box(0, height - 14, 350, 5, 27, 8, 1)
    g.box(0, height - 2, 350, 4, 4, 9, .8, "signal")
    g.anchor.update(front=(0, height, 350), rear=(0, height, -85), back=(0, 0, -292),
                    optic=(0, height - 22, 30), comb=(0, 30, -270), grip=(0, -78, -62),
                    gripangle=19, gripsize=(15.8, 22), fore=(0, -4, 226), foresize=(26, 25),
                    muzzle=(0, 0, end), eject=(21, 6, 56), hold="long")
    return g


def buis():
    g = finisher("buis", 65, 526)
    g.lathe([(-302, 54), (-260, 39), (-220, 37), (132, 37), (164, 32),
             (305, 32), (334, 39), (484, 39), (508, 45), (524, 45)], bore=29, finish="olive", seg=48)
    for z, r in [(-295, 56), (-232, 44), (-130, 42), (108, 42), (352, 44), (514, 48)]:
        g.lathe([(z - 9, r - 2), (z - 6, r), (z + 6, r), (z + 9, r - 2)], bore=31, finish="rubber")
    for z in (386, 405, 460):
        g.lathe([(z, 40), (z + 10, 40)], bore=38, finish="signal")
    for s in (-1, 1):
        g.rod([(s * 34, 14, -123), (s * 34, 14, 109)], 5, "steel")
        g.box(s * 38, 0, 0, 4, 15, 96, 1, "tan")
    return g


def boog():
    g = finisher("boog", 43, 470)
    g.box(0, -15, 132, 36, 36, 560, 6, "walnut")
    g.box(0, -36, -204, 37, 56, 154, 9, "walnut")
    g.box(0, -45, -285, 41, 96, 15, 5, "rubber")
    g.box(0, 13, -60, 31, 33, 100, 4, "anodised")
    g.box(0, -1, 365, 132, 35, 48, 7, "anodised")
    for s in (-1, 1):
        g.box(s * 11, 6, 182, 9, 10, 392, 2, "steel")
        for y in (-10, 3):
            g.rod([(s * 38, y, 362), (s * 112, y, 353), (s * 218, y, 310), (s * 286, y, 235)], 8, "olive")
        g.lathe([(-15, 28), (-12, 31), (-7, 31), (-5, 25), (5, 25), (7, 31), (12, 31), (15, 28)], axis="y", at=(s * 286, 0, 235), bore=9)
        g.rod([(0, 13, -5), (s * 306, 13, 217), (s * 311, 0, 243), (s * 288, 0, 261), (0, 0, 284)], 1.8, "strap")
        g.box(s * 52, 16, 365, 14, 6, 33, 2, "signal")
        g.box(s * 6, 15, 55, 3, 13, 75, 1, "red", "mag")
    g.lathe([(0, 5), (410, 5), (411, 10), (452, 1)], y=13, finish="brass", part="mag")
    return g
