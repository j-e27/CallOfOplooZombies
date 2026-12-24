"""The third delivery for the weapon box: eight more firearms. Dimensions follow the real weapons, in millimetres."""
import math
from shapes import Gun


def ring_post(g, z, y, base, r=11., finish=None):
    """A front post inside a round hood."""
    ring = g.lathe([(z - 8, r - 1.2), (z - 7, r), (z + 7, r), (z + 8, r - 1.2)], y=y, seg=36, finish=finish)
    g.cut(ring, g.lathe([(z - 60, r - 2.4), (z + 60, r - 2.4)], y=y, seg=36))
    g.lathe([(base, 1.9), (y - .5, 1.5), (y, 1.2)], axis="y", at=(0, 0, z), seg=12, finish=finish)


def kort():
    g = Gun("kort")                                     # IMI Uzi with the wooden stock
    g.finish = "parkerized"
    receiver = g.side([(132, 24, 5), (132, -24, 4), (-168, -24, 4), (-168, 24, 5)], 34, 4, 3)
    g.cut(receiver, g.box(17, 6, 50, 12, 20, 62, 3), g.box(0, 25, 44, 9, 12, 130, 3))
    g.box(8, 6, 50, 14, 17, 60, 1.4, "steel", "bolt")
    for s in (-1, 1):                                   # pressed ribs along the sides
        for y in (13, -8):
            g.side([(-20, y + 3), (-150, y + 3), (-150, y - 3), (-20, y - 3)], 3, 2.6, 1.2, x=s * 16.6)
        g.side([(122, -5), (92, -5), (92, -11), (122, -11)], 3, 2.6, 1.2, x=s * 16.6)
        for z in (-160, 88):
            g.pin(-17, z, 2.6, 3, x=s * 16.8)
    # Cocking knob on top, notched to look through.
    g.box(0, 23, 62, 7.6, 8, 16, 1, "steel", "handle")
    knob = g.lathe([(0, 7), (1.4, 8.8), (9, 8.8), (10.4, 7.4)], axis="y", at=(0, 25.4, 62), seg=28, finish="steel", part="handle")
    g.cut(knob, g.box(0, 37, 62, 5, 10, 40, .1))
    # Barrel nut and the short barrel.
    nut = g.lathe([(130, 13), (131, 15), (146, 15), (148, 13)], finish="blued", seg=36)
    g.slots(nut, 0, 1, 12, lambda k: g.box(15.4 * math.cos(k * math.pi / 6), 15.4 * math.sin(k * math.pi / 6), 139, 2, 2, 30, .3))
    g.lathe([(140, 9), (150, 8.6), (188, 8.6), (190, 7.6)], bore=5, finish="blued")
    for z in (112, -146):                               # sights between their ears
        g.box(0, 26, z, 27, 7, 22, 1.4)
        for s in (-1, 1):
            g.side([(z - 9, 26), (z + 9, 26), (z + 7, 46, 4), (z - 7, 46, 4)], 3, 2, 1, x=s * 10.6)
    g.lathe([(26, 2), (41.4, 1.6), (42, 1.3)], axis="y", at=(0, 0, 112), seg=12)
    r = g.side([(-151, 27), (-141, 27), (-142, 47, 3), (-150, 47, 3)], 12, 2, 1.2)
    g.cut(r, g.lathe([(-180, 2.6), (-100, 2.6)], y=42, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 42, 112), (0, 42, -146)
    # Trigger group and the grip that takes the magazine.
    g.side([(52, -20), (52, -36, 4), (30, -39), (-90, -39), (-104, -34, 5), (-104, -20)], 31, 3, 2.4, finish="polymer")
    g.guard([(40, -36), (42, -54), (30, -66), (4, -69), (-16, -65), (-24, -54), (-25, -40)], 13, 3.4, "polymer")
    g.grip([(-2, 15.6, 27, 3.4, 0), (12, 15.4, 24, 3, 0), (40, 16.4, 25, 3, 0), (84, 16.8, 26, 3.1, 0), (104, 16.8, 26.6, 3.4, 0), (107, 15, 24.6, 3.4, 0)], 4, -34, -52, "stipple")
    g.side([(-76, -36), (-76, -52, 3), (-84, -88, 3), (-90, -88, 3), (-86, -36)], 12, 1.5, 1.4, finish="parkerized")      # grip safety
    g.pin(-46, -30, 3.6, 33)
    g.trigger(-37, 0, 22, 7, "steel", 6)
    g.curved_mag(-40, -54, 152, 38, 19, -4, 0, "blued", ribs=False)
    fore = g.loft([(56, -32, 15, 14, 3), (61, -33, 19, 18, 2.8), (92, -33, 20, 19, 2.6), (120, -33, 19.4, 18, 2.8), (126, -32, 15, 14, 3)], "polymer")
    g.slots(fore, 72, 8, 6, lambda z: g.box(0, -52, z, 28, 5, 3, .6))
    # Stock.
    g.side([(-162, 8, 3), (-162, -22, 3), (-186, -26, 3), (-186, 6, 3)], 25, 3, 2, part="stock")
    g.loft([(-176, -10, 14, 18, 2.8), (-184, -11, 17, 21, 2.7), (-260, -26, 18, 28, 2.7), (-360, -46, 19.4, 46, 2.9), (-384, -51, 20, 53, 3.1)], "walnut", "stock")
    g.loft([(-393, -53, 18.6, 53, 3.2), (-389, -53, 20.4, 55, 3.2), (-383, -51, 20.8, 54, 3.2)], "blued", "stock")
    g.mark("KORT  9 mm PARA", -1, 40, 2, 5)
    g.mark("No 1954  OPLOO", -1, 40, -14, 3.4)
    g.anchor.update(back=(0, 0, -169), optic=(0, 24.5, -40), comb=(0, 10, -250), grip=(0, -78, -55), gripangle=4, gripsize=(16.2, 25), fore=(0, -33, 90), foresize=(20, 19), muzzle=(0, 0, 190), eject=(17, 8, 50), hold="long",
                    handle=(0, 32, 62))
    return g


def zwerm():
    g = Gun("zwerm")                                    # FN P90
    g.finish = "polymer"
    # Thumbhole frame below, receiver shell above. The magazine lies on top.
    frame = g.side([(60, -10), (60, -80, 8), (46, -92, 6), (8, -90), (-14, -92), (-34, -118, 8), (-76, -122, 8), (-104, -104, 8), (-160, -92), (-284, -96, 8), (-290, -84, 5), (-290, -10)], 35, 6, 4)
    g.cut(frame, g.side([(47, -30), (47, -68), (34, -78), (4, -76), (-14, -52), (-15, -30)], 80, 7, .2),
          g.side([(-74, -34), (-120, -34), (-146, -48), (-140, -74), (-104, -82), (-88, -66)], 80, 8, .2))
    shell = g.side([(-296, 30, 8), (-296, -70, 8), (-270, -78, 8), (-206, -66), (-170, -30), (64, -30), (96, -34, 8), (142, -30, 9), (152, -12, 9), (150, 14, 9), (124, 28, 8)], 48, 8, 6)
    for s in (-1, 1):
        g.side([(-190, 10), (-280, 10), (-280, -52), (-216, -48), (-190, -22)], 2.4, 6, 1.1, x=s * 24, finish="stipple")
        g.side([(20, 16), (-60, 16), (-64, 8), (14, 8)], 3, 2, 1.2, x=s * 24)
        g.lathe([(-5, 6), (-3.6, 7.4), (3.6, 7.4), (5, 6)], axis="x", at=(s * 25, 8, 58), finish="polymer", part="handle", seg=24)
        for z, y in ((-170, 14), (110, 2)):
            g.pin(y, z, 3.4, 3, x=s * 23.6)
    g.grip([(-2, 16.6, 25, 3, 0), (16, 16.4, 21, 2.7, -1), (46, 17, 22, 2.6, 0), (74, 17.4, 23, 2.8, 0), (82, 15.6, 21, 3, 0)], 17, -34, -44, "stipple")
    g.trigger(-32, 6, 24, 9, "polymer", 6)
    g.box(0, -86, 0, 22, 5, 26, 1.6, "polymer")          # selector under the trigger
    # Front grip: a hook the left hand folds round.
    fore = g.loft([(66, -26, 20, 26, 3), (72, -27, 23, 30, 2.8), (118, -26, 23, 28, 2.7), (138, -22, 20, 22, 2.8), (144, -20, 16, 17, 3)], "stipple")
    g.lathe([(140, 12), (156, 11), (158, 8.4), (180, 8.4)], finish="blued")
    fh = g.lathe([(176, 9), (177, 10.8), (212, 10.8), (214, 9.4)], bore=4.6, finish="blued", seg=32)
    g.cut(fh, *[g.box(11 * math.sin(k * math.pi / 3), 11 * math.cos(k * math.pi / 3), 198, 4, 6, 18, 1.4) for k in range(6)])
    # Magazine, with the cartridges lying crosswise behind its windows.
    y = 43
    box = g.side([(66, y + 12, 5), (66, y - 12, 4), (-246, y - 12, 4), (-254, y - 4, 5), (-254, y + 12, 5)], 33, 4, 3, finish="anodised", part="mag")
    g.slots(box, -226, 28, 10, lambda z: [g.box(s * 17, y, z, 12, 12, 22, 2) for s in (-1, 1)])
    for k in range(10):
        for q in (-6.6, 0, 6.6):
            g.lathe([(-14.4, 2.6), (-13.8, 3.1), (13.8, 3.1), (14.4, 2.6)], axis="x", at=(0, y, -226 + 28 * k + q), finish="brass", part="mag", seg=12)
    g.lathe([(0, 14), (1, 15.4), (3, 15.4), (4, 14)], axis="y", at=(0, y + 11, -228), finish="anodised", part="mag", seg=32)
    g.anchor.update(magtop=(0, y, 60), maghold=(0, y + 1, -120), magend=(0, y + 12, -254), magdir=(0, 1000, 0), magaxis=(0, 0, 1000))
    # Sight bridge over the front of the magazine, with a ring sight and rails on both sides.
    for s in (-1, 1):
        g.side([(98, 20), (6, 20), (12, 66, 5), (92, 66, 5)], 5, 3, 1.6, x=s * 20.4, finish="parkerized")
        rail = g.box(s * 24, 52, 52, 5, 12, 74, 1, "parkerized")
        g.slots(rail, 24, 10, 6, lambda z: g.box(s * 27, 52, z, 4, 30, 5, .1))
    g.box(0, 64, 52, 46, 7, 82, 2, "parkerized")
    sy = 84
    tube = g.lathe([(8, 15), (10, 17), (30, 17), (32, 15.6), (74, 15.6), (76, 17), (96, 17), (98, 15)], y=sy, finish="anodised", seg=44)
    g.cut(tube, g.lathe([(-60, 13), (200, 13)], y=sy, seg=44))
    g.side([(24, 66), (80, 66), (80, 71), (24, 71)], 18, 1.4, 1, finish="parkerized")
    for z, r in ((16, 13.2), (90, 13.2)):
        g.lathe([(z - 1, r - 3), (z - .6, r), (z + .6, r), (z + 1, r - 3)], y=sy, finish="glass", part="lens", seg=36)
    g.lathe([(sy - 13.6, 1.1), (sy - .6, .8), (sy, .6)], axis="y", at=(0, 0, 86), seg=12, finish="white")
    g.anchor["front"], g.anchor["rear"] = (0, sy, 86), (0, sy, 14)
    g.loft([(-306, -18, 18, 44, 3.2), (-302, -18, 21, 47, 3.2), (-292, -18, 22, 46, 3.4)], "rubber")
    g.mark("ZWERM 90", -1, -20, -10, 8, colour=(150, 150, 145))
    g.mark("5.7 x 28", -1, 24, -20, 4, colour=(150, 150, 145))
    g.anchor.update(back=(0, 0, -307), optic=(0, sy + 17, 52), comb=(0, 56, -220), grip=(0, -68, -54), gripangle=17, gripsize=(16.8, 22), fore=(0, -26, 104), foresize=(23, 28), muzzle=(0, 0, 214), eject=(0, -96, -150), hold="long",
                    handle=(-29, 8, 58))
    return g


def dubbel():
    g = Gun("dubbel")                                   # Over and under shotgun, breaks open for two shells
    g.finish = "steel"
    receiver = g.side([(59, 15, 2), (59, -52, 4), (30, -56), (-44, -48), (-76, -38, 6), (-90, -20, 6), (-88, -4, 6), (-52, 12, 8), (-20, 15.4)], 35, 4, 4)
    g.cut(receiver, *[g.lathe([(54, 11.2), (90, 11.2)], y=y, seg=28) for y in (0, -26)])
    for s in (-1, 1):                                   # dark side plates with a raised border
        g.side([(48, 6), (48, -40), (20, -44), (-40, -37), (-66, -26), (-60, -8), (-30, 6)], 2.2, 6, 1, x=s * 17.4, finish="blued")
        g.lathe([(-1.5, 6), (0, 7.4), (1.5, 6)], axis="x", at=(s * 18, -38, 66), finish="steel", seg=24)
        for y, z in ((-30, 30), (-12, -44)):
            g.pin(y, z, 2.6, 3, x=s * 18)
    g.side([(84, -34, 4), (84, -46, 6), (56, -53, 3), (50, -34)], 30, 3, 2.4)
    # Top lever and safety.
    g.side([(-10, 14), (-62, 9), (-70, 15, 2), (-60, 19), (-12, 20)], 9, 2, 1.4)
    g.side([(-74, 2), (-92, -3), (-92, 3), (-76, 7)], 7, 1.5, 1, finish="blued")
    # Everything that tips down: the block, both barrels, rib and fore-end.
    g.part = "barrel"
    g.finish = "blued"
    block = g.side([(62, 14, 2), (62, -39, 3), (124, -39, 6), (134, 12, 4)], 31, 3, 2.6)
    for y in (0, -26):
        g.cut(block, g.lathe([(40, 10.4), (128, 10.4)], y=y, seg=28))
        g.lathe([(61, 12), (62, 13.2), (70, 13.2), (128, 13), (180, 12), (586, 11), (588, 10.2)], y=y, bore=9.2, seg=36)
        drill = g.solids[-1]
        g.cut(drill, g.lathe([(40, 10.4), (128, 10.4)], y=y, seg=28))
    g.box(0, -13, 350, 5, 8, 470, .8)
    rib = g.box(0, 15.6, 325, 8.4, 2.6, 526, .6)
    for k in range(12):
        g.box(0, 12.4, 88 + k * 44, 5.4, 6, 10, .6)
    g.lathe([(16, 2.2), (18.6, 2.2), (20, 1.4), (20.4, .6)], axis="y", at=(0, 0, 578), finish="brass", seg=16)
    g.lathe([(16, 1.4), (18, 1.2), (18.6, .5)], axis="y", at=(0, 0, 320), finish="steel", seg=14)
    g.anchor["front"], g.anchor["rear"] = (0, 20, 578), (0, 20, 66)
    fore = g.loft([(88, -28, 17, 17, 3), (93, -28, 20, 21, 2.8), (150, -28, 21, 22, 2.7), (258, -27, 19.6, 20, 2.7), (290, -26, 17, 17.6, 2.8), (298, -25, 14, 14.6, 3)], "walnut")
    g.cut(fore, *[g.lathe([(60, 12.6), (340, 12.6)], y=y, seg=32) for y in (0, -26)], g.box(0, 6, 200, 60, 38, 280, .1))
    g.slots(fore, 128, 5.4, 22, lambda z: [g.box(s * 22.6, -30, z, 4, 20, 2.2, .3) for s in (-1, 1)])
    g.part = "body"
    g.finish = "steel"
    g.anchor["hinge"] = (0, -42, 70)
    g.guard([(26, -52), (28, -64), (16, -76), (-6, -79), (-28, -75), (-40, -64), (-46, -46)], 12, 3.4, "blued")
    g.trigger(-50, -8, 21, 7, "steel", 6)
    g.loft([(-68, -17, 14, 16, 2.8), (-84, -19, 16.4, 20, 2.6), (-112, -27, 16, 19, 2.5), (-140, -38, 15.6, 20, 2.3), (-166, -47, 16, 23, 2.3), (-200, -52, 18, 30, 2.6), (-260, -57, 20, 42, 2.8), (-360, -69, 21, 60, 3), (-388, -73, 21, 65, 3.2)], "walnut", "stock")
    g.loft([(-410, -76, 19, 64, 3.2), (-404, -76, 21, 66.5, 3.2), (-388, -73, 21.3, 66, 3.2)], "rubber", "stock")
    # Two shells, as they sit in the chambers.
    for y in (0, -26):
        g.lathe([(60, 10.6), (61.6, 11.2), (63, 10.6), (63, 9.9), (76, 9.9)], y=y, finish="brass", part="round", seg=20)
        g.lathe([(75, 9.9), (124, 9.9), (126, 8)], y=y, finish="red", part="round", seg=20)
    g.mark("DUBBEL", -1, -4, -14, 8)
    g.mark("KALIBER 12", -1, -4, -26, 4)
    g.anchor.update(back=(0, 0, -92), optic=(0, 15, 20), comb=(0, -20, -250), grip=(0, -42, -142), gripangle=62, gripsize=(16, 21), fore=(0, -28, 200), foresize=(21, 22), muzzle=(0, 0, 588), eject=(0, 6, 56), hold="long",
                    magtop=(0, -13, 60), maghold=(0, -13, 74), magend=(0, -40, 74), magdir=(0, -1000, 0))
    return g


def oud():
    g = Gun("oud")                                      # StG 44
    g.finish = "parkerized"
    g.side([(128, 26, 6), (128, -20, 4), (-128, -20, 4), (-134, -6, 5), (-134, 14, 8), (-118, 26, 8)], 34, 5, 4)
    upper = g.solids[-1]
    g.cut(upper, g.box(17, 6, 52, 12, 18, 70, 3))
    g.box(8, 6, 52, 14, 15, 68, 2, "steel", "bolt")
    for s in (-1, 1):                                   # pressed ribs
        g.side([(4, 17), (-110, 17), (-110, 11), (4, 11)], 3, 2.6, 1.3, x=s * 16.8)
        g.side([(4, 0), (-116, 0), (-116, -7), (4, -7)], 3, 2.8, 1.3, x=s * 16.8)
        g.side([(118, 18), (98, 18), (98, -10), (118, -10)], 3, 4, 1.3, x=s * 16.8)
    g.side([(112, -14), (110, -52, 3), (52, -54, 3), (54, -14)], 33, 3, 2.4)            # magazine well
    g.side([(56, -16), (56, -34, 3), (30, -37), (-28, -38), (-70, -36), (-124, -30, 6), (-130, -16)], 31, 4, 2.6)
    for y, z in ((-28, 40), (-27, -30), (-26, -92), (-10, -124)):
        g.pin(y, z, 3.6, 32.4 if y < -12 else 35)
    g.side([(-26, -21), (-30, -27), (-52, -26), (-52, -21)], 4, 1.6, 1.2, x=-16.4, finish="steel")
    g.pin(-29, -6, 4.4, 36, "steel")
    # Barrel, gas tube and sheet metal handguard.
    hand = g.loft([(124, 2, 18, 24, 3.4), (130, 2, 21, 27, 3.2), (200, 2, 21, 27, 3.1), (268, 2, 19, 25, 3.2), (274, 2, 16, 22, 3.4)])
    g.slots(hand, 150, 22, 5, lambda z: [g.box(s * 21, 4, z, 7, 7, 13, 3) for s in (-1, 1)])
    g.lathe([(120, 11), (270, 10), (272, 8.6), (404, 8.2), (406, 8.2)], bore=4.2)
    g.lathe([(268, 9), (372, 9), (374, 7.6), (388, 7.6), (390, 5.4), (398, 5.4), (399, 4.4)], y=23)
    g.side([(366, -9), (394, -9), (394, 12), (388, 34, 3), (370, 34, 3), (364, 12)], 15, 3, 2)
    ring_post(g, 379, 51, 30)
    g.lathe([(398, 9), (399, 10.6), (424, 10.6), (426, 9.4)], bore=5.4, seg=28)
    # Tangent rear sight.
    g.side([(70, 24), (0, 24), (6, 36, 5), (62, 36, 5)], 17, 3, 2)
    leaf = g.side([(60, 36), (2, 41), (2, 45), (60, 40)], 12, 1, .8, finish="blued")
    r = g.box(0, 46.4, 6, 15, 10, 6, 1, "blued")
    g.cut(r, g.box(0, 52, 6, 3.6, 9, 20, .1))
    g.box(0, 41, 34, 17, 7, 9, 1.4, "blued")
    g.anchor["front"], g.anchor["rear"] = (0, 51, 379), (0, 51, 6)
    g.guard([(50, -36), (48, -56), (32, -65), (2, -66), (-16, -60), (-24, -38)], 13, 3)
    g.trigger(-34, 4, 24, 7, "steel", 8)
    g.grip([(-2, 13.6, 23, 3, 0), (14, 13.4, 19.6, 2.6, -2), (42, 14.6, 21, 2.5, 0), (78, 15.4, 22.6, 2.7, -1), (94, 15, 22.6, 3, -2), (97, 13, 20, 3, -2)], 20, -34, -46, "checkered")
    g.curved_mag(-26, 82, 196, 52, 25, 2, 26, "parkerized", floor_finish="parkerized")
    # Cocking handle on the left.
    g.rod([(-14, 14, 92), (-32, 14, 92)], 4, "steel", "handle")
    g.lathe([(-4, 5), (-3, 6.2), (3, 6.2), (4, 5)], axis="x", at=(-34, 14, 92), finish="steel", part="handle", seg=20)
    # Stock.
    g.side([(-124, 22, 5), (-124, -28, 5), (-158, -30, 4), (-158, 14, 4)], 27, 4, 3, part="stock")
    g.loft([(-148, -9, 14, 19, 2.9), (-158, -10, 16.6, 22, 2.7), (-240, -24, 18, 34, 2.8), (-350, -44, 19.6, 57, 3), (-372, -48, 20, 61, 3.2)], "laminate", "stock")
    g.loft([(-381, -50, 18.4, 60, 3.2), (-377, -50, 20.2, 62, 3.2), (-371, -48, 20.6, 62, 3.2)], "blued", "stock")
    g.mark("OUD 44", -1, 76, -34, 7)
    g.mark("7.92 KURZ  1944", -1, 50, 4, 4)
    g.anchor.update(back=(0, 0, -135), optic=(0, 26.5, -40), comb=(0, 12, -230), grip=(0, -76, -62), gripangle=20, gripsize=(14.6, 21), fore=(0, 2, 206), foresize=(21, 27), muzzle=(0, 0, 426), eject=(17, 8, 54), hold="long",
                    handle=(-34, 14, 92))
    return g


def schar():
    g = Gun("schar")                                    # FN SCAR-H
    g.finish = "tan"
    upper = g.side([(296, 30, 4), (296, -8, 6), (270, -20, 6), (130, -20), (118, -14), (-126, -14, 4), (-132, 0, 5), (-132, 30, 4)], 42, 5, 4)
    g.cut(upper, g.box(21, 5, 54, 14, 18, 78, 3))
    g.box(10, 5, 54, 17, 15, 76, 2, "steel", "bolt")
    for s in (-1, 1):
        g.slots(upper, 150, 24, 6, lambda z: g.box(s * 21.6, 16, z, 8, 9, 16, 4))
        g.side([(128, 24), (-124, 24), (-124, 19), (128, 19)], 2.4, 1.5, 1, x=s * 21)
        rail = g.box(s * 23.4, -5, 226, 7, 18, 106, 1.4, "parkerized")
        g.slots(rail, 178, 10.6, 10, lambda z: g.box(s * 27.4, -5, z, 5, 40, 5, .1))
        for z in (-108, 6, 104, 140):
            g.pin(-7, z, 3.2, 3, x=s * 20.8)
    g.rail(-130, 294, 36, "parkerized")
    low = g.rail(170, 278, -27, "parkerized")
    g.turn(low, 180, (0, -26.5, 224), "Z")
    # Lower.
    g.side([(120, -8), (120, -50, 4), (52, -52, 4), (44, -38), (-30, -39), (-66, -37), (-112, -30, 6), (-124, -8)], 35, 4, 3)
    for y, z in ((-24, 108), (-26, 34), (-26, -28), (-20, -98)):
        g.pin(y, z, 3.6, 36.6)
    g.side([(-24, -20), (-28, -26), (-52, -25), (-52, -20)], 4, 1.6, 1.2, x=-18.4, finish="polymer")
    g.side([(44, -14), (44, -28), (34, -30), (32, -14)], 4, 2, 1.2, x=-18.4, finish="polymer")
    # Barrel, gas block and brake.
    g.lathe([(290, 12), (306, 11), (308, 9.4), (440, 9), (442, 9)], bore=4.6, finish="parkerized")
    g.side([(300, -12), (344, -12), (344, 10), (336, 27, 3), (300, 27, 3)], 20, 3, 2, finish="parkerized")
    g.lathe([(340, 6.4), (356, 6.4), (357, 5)], y=18, finish="parkerized")
    m = g.lathe([(436, 10), (438, 12), (494, 12), (497, 10.6)], bore=6, finish="parkerized", seg=32)
    g.cut(m, *[g.box(s * 13, 0, z, 10, 12, 8, 2) for s in (-1, 1) for z in (454, 468, 482)])
    # Folding sights, standing.
    for z in (322, -112):
        g.side([(z - 11, 26 if z > 0 else 34), (z + 11, 26 if z > 0 else 34), (z + 9, 44), (z - 9, 44)], 21, 2, 1.6, finish="parkerized")
    for s in (-1, 1):
        g.side([(313, 42), (331, 42), (328, 66, 3), (316, 66, 3)], 2.8, 2, .9, x=s * 8.6, finish="parkerized")
    g.lathe([(42, 1.9), (61.4, 1.6), (62, 1.2)], axis="y", at=(0, 0, 322), seg=12, finish="parkerized")
    r = g.lathe([(-118, 9.6), (-117, 11), (-107, 11), (-106, 9.6)], y=58, seg=32, finish="parkerized")
    g.cut(r, g.lathe([(-140, 4), (-80, 4)], y=62, seg=24))
    g.anchor["front"], g.anchor["rear"] = (0, 62, 322), (0, 62, -112)
    g.guard([(46, -38), (46, -58), (32, -67), (0, -68), (-16, -61), (-24, -40)], 14, 3.8)
    g.trigger(-35, 6, 25, 8, "steel", 8)
    g.grip([(-2, 15, 25, 3, 1), (16, 14.6, 20.6, 2.6, -2), (46, 16, 22, 2.5, 0), (84, 16.6, 24.4, 2.7, -2), (104, 16, 24, 3, -4), (107, 14, 21, 3, -4)], 19, -35, -47, "tanstipple")
    g.curved_mag(-28, 86, 132, 60, 25, 4, 0, "tan", floor_finish="tan")
    # Cocking handle on the left.
    g.rod([(-18, 9, 122), (-29, 9, 122)], 4, "steel", "handle")
    g.side([(130, 14), (130, 4), (112, 4), (112, 14)], 10, 2.4, 2, x=-32, finish="polymer", part="handle")
    # The boot-shaped folding stock.
    g.side([(-128, 22, 4), (-128, -22, 4), (-152, -22, 4), (-152, 22, 4)], 33, 4, 3, part="stock")
    st = g.side([(-148, 25, 6), (-148, -24, 5), (-210, -32), (-300, -80, 8), (-346, -84, 6), (-346, 25, 6)], 39, 6, 5, part="stock")
    g.cut(st, *[g.side([(-176, 4), (-318, 4), (-318, -10), (-176, -10)], 8, 5, .4, x=s * 20) for s in (-1, 1)])
    g.loft([(-222, 27, 14, 6, 2.8), (-226, 29, 17, 8, 2.7), (-318, 29, 17, 8, 2.7), (-322, 27, 14, 6, 2.8)][::-1], "polymer", "stock")
    g.loft([(-362, -29, 18, 54, 3.2), (-357, -29, 20, 57, 3.2), (-345, -29, 20.6, 56, 3.4)], "rubber", "stock")
    g.mark("SCHAR-H", -1, 20, 5, 9, colour=(40, 36, 30))
    g.mark("7.62 x 51", -1, 84, -26, 4.6, colour=(40, 36, 30))
    g.anchor.update(back=(0, 0, -133), optic=(0, 36, 30), comb=(0, 36, -270), grip=(0, -78, -62), gripangle=19, gripsize=(15.8, 22), fore=(0, -4, 226), foresize=(26, 25), muzzle=(0, 0, 497), eject=(21, 6, 56), hold="long",
                    handle=(-32, 9, 122))
    return g


def haan():
    g = Gun("haan")                                     # FAMAS F1
    g.finish = "polymer"
    # Butt and receiver housing in one piece behind the grip.
    butt = g.side([(-60, 32, 6), (-60, -30, 5), (-196, -34, 5), (-226, -44), (-330, -92, 10), (-352, -90, 8), (-352, 28, 10), (-330, 36, 8)], 46, 7, 6)
    g.cut(butt, g.box(22, 10, -178, 16, 24, 70, 4))
    g.box(11, 10, -178, 17, 20, 68, 2, "steel", "bolt")
    for s in (-1, 1):
        g.side([(-236, 18), (-334, 18), (-334, -66), (-300, -56), (-236, -24)], 2.6, 7, 1.2, x=s * 23, finish="stipple")
        for y, z in ((-20, -80), (18, -90), (-22, -206)):
            g.pin(y, z, 3.4, 3, x=s * 22.8)
    g.loft([(-370, -30, 20, 56, 3.2), (-365, -30, 22.6, 60, 3.2), (-350, -30, 23.4, 59, 3.4)], "rubber")
    g.loft([(-326, 36, 14, 6, 2.8), (-320, 38, 18, 9, 2.7), (-222, 38, 18, 9, 2.7), (-216, 36, 14, 6, 2.8)], "rubber")
    # Centre section and handguard.
    g.side([(150, 24, 5), (150, -30, 5), (48, -36), (-64, -36, 4), (-64, 30, 4)], 38, 5, 4)
    hand = g.loft([(104, -14, 20, 26, 3.4), (110, -14, 24, 31, 3.1), (190, -12, 24.6, 31, 3), (238, -8, 22, 27, 3.1), (246, -7, 18, 22, 3.4)], "polymer")
    g.slots(hand, 134, 11, 9, lambda z: [g.box(s * 25, -20, z, 4, 26, 4.4, 1.2) for s in (-1, 1)])
    # The long carrying handle, open below, with both sights in it.
    top = g.side([(222, 14, 6), (226, 92, 7), (208, 97, 6), (-112, 97, 6), (-130, 90, 7), (-140, 26, 6)], 25, 7, 4)
    g.cut(top, g.side([(192, 36), (196, 66), (-94, 66), (-102, 36)], 80, 9, .2), g.box(0, 92, 48, 13, 24, 420, 1.2))
    for z in (200, -104):
        g.box(0, 77, z, 16, 10, 14, 1, "parkerized")
    g.lathe([(78, 1.9), (90.4, 1.5), (91, 1.2)], axis="y", at=(0, 0, 200), seg=12, finish="parkerized")
    r = g.side([(-108, 78), (-100, 78), (-100, 96, 3), (-108, 96, 3)], 13.6, 2, 1, finish="parkerized")
    g.cut(r, g.lathe([(-140, 2.6), (-60, 2.6)], y=91, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 91, 200), (0, 91, -104)
    # Cocking handle under the carrying handle.
    g.box(0, 36, 96, 9, 26, 12, 2, "steel", "handle")
    g.lathe([(-14, 5), (-13, 6), (13, 6), (14, 5)], axis="x", at=(0, 50, 96), finish="steel", part="handle", seg=20)
    # Barrel, grenade rings and flash hider.
    g.lathe([(230, 11), (246, 11), (248, 9), (372, 8.4), (374, 8.4)], bore=3.8, finish="parkerized")
    for z in (276, 290, 304):
        g.lathe([(z, 9.4), (z + 1, 11), (z + 5, 11), (z + 6, 9.4)], finish="parkerized", seg=28)
    fh = g.lathe([(364, 9.4), (366, 11), (404, 11), (406, 9.6)], bore=5.4, finish="parkerized", seg=32)
    g.cut(fh, *[g.box(11 * math.sin(k * math.pi / 3), 11 * math.cos(k * math.pi / 3), 388, 4, 6, 24, 1.4) for k in range(6)])
    # Folded bipod legs along the handle.
    for s in (-1, 1):
        g.rod([(s * 15.6, 34, 204), (s * 15.6, 76, 188), (s * 15.6, 77, -60)], 3.4, "parkerized")
        g.pin(34, 206, 5, 4, "steel", x=s * 14)
    # Big guard for gloved fingers, the grip, and the well behind it.
    g.guard([(66, -32), (66, -62), (50, -76), (14, -79), (-14, -74), (-28, -40)], 15, 4.4)
    g.trigger(-32, 6, 25, 8, "steel", 8)
    g.grip([(-2, 15.6, 25, 3, 1), (16, 15, 21, 2.6, -2), (46, 16.4, 22, 2.5, 0), (84, 17, 24, 2.7, -2), (100, 16.4, 24, 3, -3), (103, 14.4, 21, 3, -3)], 17, -34, -48, "stipple")
    g.side([(-138, -28), (-140, -50, 4), (-212, -50, 4), (-214, -28)], 35, 3, 2.4)
    g.curved_mag(-30, -176, 128, 58, 25, 0, 0, "parkerized", floor_finish="parkerized")
    g.mark("HAAN F1", -1, 30, -8, 9, colour=(150, 150, 145))
    g.mark("5.56  OPLOO", -1, 30, -20, 4.4, colour=(150, 150, 145))
    g.anchor.update(back=(0, 0, -371), optic=(0, 97, 60), comb=(0, 46, -270), grip=(0, -78, -62), gripangle=17, gripsize=(16.2, 22), fore=(0, -13, 180), foresize=(24.6, 31), muzzle=(0, 0, 406), eject=(23, 12, -176), hold="long",
                    handle=(-12, 50, 96))
    return g


def zaag():
    g = Gun("zaag")                                     # MG 42
    g.finish = "parkerized"
    g.side([(150, 12, 4), (150, -30, 4), (-150, -30, 4), (-168, -18, 6), (-168, 12, 4)], 42, 4, 3)
    cover = g.loft([(-120, 16, 17, 10, 3.4), (-112, 18, 21, 14, 3.2), (104, 19, 22, 15, 3.2), (114, 17, 19, 11, 3.4)], part="cover")
    g.cut(cover, g.box(0, 1, 0, 80, 18, 500, .1))
    for z in (-86, -50, -14):
        g.side([(z, 31), (z + 22, 31), (z + 22, 35), (z, 35)], 24, 1, .8, part="cover")
    g.side([(-112, 26), (-126, 24), (-126, 16), (-110, 16)], 22, 2, 1.6, part="cover", finish="steel")
    g.anchor["hinge"] = (0, 14, 110)
    g.box(0, 12, 56, 70, 8, 62, 2)                       # feed tray
    for s in (-1, 1):
        g.side([(-20, -4), (-140, -4), (-140, -12), (-20, -12)], 3, 3, 1.3, x=s * 20.8)
        for z in (-154, 132, 24):
            g.pin(-18, z, 3.6, 3, x=s * 20.8)
    # Square barrel jacket with its long windows.
    jacket = g.along([(-19, -21), (19, -21), (21, -17), (21, 13), (17, 19), (-17, 19), (-21, 13), (-21, -17)], 144, 508, 2)
    g.cut(jacket, g.along([(-16, -17), (16, -17), (18, -14), (18, 11), (14, 16), (-14, 16), (-18, 11), (-18, -14)], 152, 500, .3))
    g.slots(jacket, 262, 52, 5, lambda z: [g.box(-21, -2, z, 20, 13, 38, 6), g.box(0, -21, z, 13, 20, 38, 6)])
    g.cut(jacket, g.box(21, -1, 330, 20, 20, 290, 5))    # the side the hot barrel comes out of
    g.lathe([(140, 13), (300, 11), (560, 9.6), (562, 9.6)], bore=4.6, finish="blued", seg=36)
    g.lathe([(500, 16), (502, 19), (524, 19), (526, 16)], seg=36)
    m = g.lathe([(520, 12), (522, 14), (546, 15), (580, 21), (583, 20)], bore=9, seg=36)
    g.cut(m, *[g.box(17 * math.sin(k * math.pi / 2), 17 * math.cos(k * math.pi / 2), 552, 6, 10, 18, 2) for k in range(4)])
    # Sights.
    g.side([(472, 16), (496, 16), (491, 36), (477, 36)], 10, 2, 1.4)
    g.side([(480, 34), (488, 34), (485.6, 54), (482.4, 54)], 3, .5, .4)
    g.side([(170, 16), (124, 16), (128, 32, 5), (166, 32, 5)], 17, 3, 2)
    g.side([(166, 31), (120, 40), (120, 44), (166, 35)], 12, 1, .8, finish="blued")
    r = g.box(0, 48, 124, 17, 13, 6, 1, "blued")
    g.cut(r, g.box(0, 55, 124, 3.8, 9, 20, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 54, 484), (0, 54, 124)
    # Belt and the drum that hangs on the left of the tray.
    g.anchor["belt"] = (-34, 14, 56)
    for k in range(6):
        a = k / 5
        x, y = -30 - 15 * math.sin(a * math.pi * .55), 21 - 46 * a
        g.lathe([(24, 5.8), (60, 5.8), (63, 4.2), (68, 3.9)], x=x, y=y, finish="brass", part="belt", seg=14)
        g.lathe([(68, 3.9), (78, 3.4), (87, 1)], x=x, y=y, finish="steel", part="belt", seg=14)
        g.lathe([(34, 6.8), (54, 6.8)], x=x, y=y, finish="parkerized", part="belt", seg=14)
    dx, dy, dz = -36, -78, 56
    g.lathe([(-30, 58), (-27, 62), (27, 62), (30, 58)], axis="x", at=(dx, dy, dz), seg=56, finish="parkerized", part="mag")
    for s in (-1, 1):
        g.lathe([(-1.6, 45), (0, 47), (1.6, 45)], axis="x", at=(dx + s * 30, dy, dz), seg=44, finish="parkerized", part="mag")
        g.lathe([(-3, 13), (0, 15), (3, 13)], axis="x", at=(dx + s * 30, dy, dz), seg=28, finish="steel", part="mag")
        for k in range(6):
            a = k * math.pi / 3
            g.rod([(dx + s * 30.4, dy + 18 * math.sin(a), dz + 18 * math.cos(a)), (dx + s * 30.4, dy + 42 * math.sin(a), dz + 42 * math.cos(a))], 2.4, "parkerized", "mag", 8)
    g.side([(86, -4), (86, -30), (26, -30), (26, -4)], 30, 3, 2, x=-36, part="mag")
    g.anchor.update(magtop=(-36, -14, 56), maghold=(-40, -96, 56), magend=(-36, -140, 56), magdir=(0, -1000, 0))
    # Trigger group and bakelite grip.
    g.side([(44, -26), (44, -42, 4), (30, -46), (-70, -46), (-88, -40, 5), (-92, -26)], 30, 4, 2.6)
    g.guard([(32, -44), (34, -62), (22, -73), (-4, -75), (-20, -70), (-28, -46)], 13, 3.2)
    g.trigger(-42, 0, 24, 8, "steel", 8)
    g.grip([(-2, 14, 24, 3, 0), (14, 13.8, 20, 2.6, -2), (42, 14.8, 21, 2.5, 0), (78, 15.6, 22.6, 2.7, -1), (94, 15, 22.6, 3, -2), (97, 13, 20, 3, -2)], 18, -42, -48, "checkered")
    # Cocking handle on the right.
    g.box(23, -2, 96, 7, 11, 34, 1.6, "steel", "handle")
    g.rod([(24, -2, 96), (40, -4, 96), (52, -8, 95)], 4.6, "steel", "handle")
    # Folded bipod.
    g.side([(470, -18), (494, -18), (492, -34), (472, -34)], 28, 4, 2.4)
    for s in (-1, 1):
        g.rod([(s * 11, -28, 482), (s * 18, -34, 464), (s * 20, -36, 300)], 4.4, "parkerized")
        g.side([(302, -30), (284, -34), (284, -46), (302, -42)], 11, 3, 1.4, x=s * 20.4)
    fore = g.loft([(168, -28, 17, 12, 3), (174, -30, 22, 16, 2.8), (258, -30, 22, 16, 2.8), (264, -28, 17, 12, 3)], "strap")
    # Fishtail butt.
    g.lathe([(-196, 19), (-194, 20.4), (-160, 20.4), (-158, 19)], y=-9, part="stock", seg=36)
    st = g.loft([(-186, -9, 16, 18, 2.6), (-194, -9, 19.6, 21.6, 2.6), (-230, -12, 19, 23, 2.6), (-290, -20, 18, 30, 2.7), (-340, -34, 19, 52, 2.9), (-376, -42, 20, 68, 3.1)], "laminate", "stock")
    g.loft([(-385, -43, 18.4, 67, 3.2), (-381, -43, 20.2, 69, 3.2), (-375, -42, 20.6, 69, 3.2)], "blued", "stock")
    g.mark("ZAAG 42", -1, -80, 2, 7)
    g.mark("7.92  No 1200", -1, -80, -22, 4.4)
    g.anchor.update(back=(0, 0, -169), optic=(0, 34, 40), comb=(0, 10, -250), grip=(0, -84, -63), gripangle=18, gripsize=(14.8, 21), fore=(0, -20, 218), foresize=(22, 25), muzzle=(0, 0, 583), eject=(0, -34, 60), hold="long",
                    handle=(50, -8, 95))
    return g


def sperwer():
    g = Gun("sperwer")                                  # SVD Dragunov
    g.finish = "blued"
    g.side([(120, 10), (120, -30, 3), (104, -34), (40, -34), (-116, -32, 4), (-122, -20, 4), (-122, 8), (-110, 10)], 33, 2, 1.6)
    cover = g.loft([(-120, 8, 14.5, 12, 3), (-114, 9, 16.4, 14, 2.7), (112, 11, 16.4, 15.5, 2.7), (118, 11, 15, 14.5, 2.7)])
    g.cut(cover, g.box(0, -9, 0, 60, 30, 400, .1), g.box(16, 9, 52, 18, 11, 100, 2))
    for z in (-90, -60, -30):
        g.loft([(z - 3, 11, 15.2, 15.6, 2.7), (z - 1.5, 11, 17, 16.6, 2.7), (z + 1.5, 11, 17, 16.6, 2.7), (z + 3, 11, 15.2, 15.6, 2.7)])
        g.cut(g.solids[-1], g.box(0, -9, 0, 60, 34, 400, .1))
    g.box(9, 9, 48, 15, 10, 106, 2, "steel", "bolt")
    g.rod([(14, 9, 88), (28, 8, 88), (38, 9, 87)], 4.2, "steel", "bolt")
    g.side([(40, 3), (0, -4), (-54, -8), (-58, -14), (-2, -12), (38, -3)], 3, 2, .8, x=17.9)
    for y, z in ((-12, 106), (-16, 90), (-20, 14), (-18, -30), (-22, -104)):
        g.pin(y, z, 3, 34.4)
    # Two-piece wooden handguard with its slots.
    for s in (-1, 1):
        half = g.loft([(118, -2, 10, 21, 2.8, s * 9), (124, -2, 13, 25, 2.6, s * 9), (230, 0, 12.4, 24, 2.6, s * 8.6), (330, 2, 10, 19, 2.7, s * 7.6), (336, 2, 8, 16, 2.9, s * 7.4)], "laminate")
        g.slots(half, 150, 28, 6, lambda z: g.box(s * 20, 2, z, 16, 9, 18, 4))
    g.lathe([(110, 11), (336, 9.4), (338, 8), (560, 7.6), (562, 7.6)], bore=4.2)
    g.lathe([(330, 7), (392, 7), (394, 5.6)], y=17)
    g.side([(336, -14), (350, -14), (350, 24, 4), (336, 24, 4)], 23, 4, 2)
    g.side([(372, -9), (402, -9), (402, 14), (396, 25), (376, 25), (370, 12)], 15, 3, 2)
    # Front sight base and the long flash hider.
    g.side([(520, -9), (552, -9), (548, 14), (540, 30), (528, 30), (522, 14)], 15, 3, 2)
    ring_post(g, 534, 40, 26, 10)
    fh = g.lathe([(552, 8.6), (556, 10.6), (616, 11), (619, 9.6)], bore=5.6, seg=32)
    g.cut(fh, *[g.box(11 * math.sin(k * math.pi / 2.5), 11 * math.cos(k * math.pi / 2.5), 590, 4, 7, 40, 1.6) for k in range(5)])
    # Rear tangent, below the scope.
    g.side([(150, 20), (112, 20), (116, 30, 4), (146, 30, 4)], 15, 3, 2)
    # Side rail and the telescopic sight.
    y = 66
    g.side([(26, 2), (-64, 2), (-64, -16), (26, -16)], 5, 3, 1.6, x=-18.4)
    g.side([(16, 4), (-54, 4), (-50, y - 18, 5), (8, y - 18, 5)], 7, 4, 2, x=-20, finish="anodised")
    g.side([(8, y - 24), (-50, y - 24), (-50, y - 12), (8, y - 12)], 38, 3, 2, x=-4, finish="anodised")
    tube = g.lathe([(-150, 17.6), (-148, 19.4), (-104, 19.4), (-98, 16.4), (-60, 15.6), (50, 15.6), (84, 21), (88, 22), (140, 22), (142, 20.8)], y=y, finish="anodised", seg=48)
    g.cut(tube, g.lathe([(-220, 13.4), (50, 13.4), (84, 18.8), (300, 18.8)], y=y, seg=48))
    for z, r in ((-140, 13.6), (128, 19)):
        g.lathe([(z - 1.2, r - 3), (z - .8, r), (z + .8, r), (z + 1.2, r - 3)], y=y, finish="glass", part="lens", seg=40)
    eye = g.lathe([(-178, 21), (-176, 22), (-150, 20.6), (-134, 20.6), (-132, 19.4)], y=y, finish="rubber", seg=40)
    g.cut(eye, g.lathe([(-240, 17), (-148, 13.6), (-100, 13.6)], y=y, seg=40))
    g.side([(-44, y - 15), (6, y - 15), (6, y + 15), (-44, y + 15)], 33, 9, 4, finish="anodised")
    g.cut(g.solids[-1], g.lathe([(-140, 13.5), (200, 13.5)], y=y, seg=40))
    g.lathe([(0, 12), (2, 13.4), (15, 13.4), (17, 12)], axis="y", at=(0, y + 13, -20), finish="anodised", seg=32)
    g.lathe([(0, 12), (2, 13.2), (13, 13.2), (15, 12)], axis="x", at=(14, y, -20), finish="anodised", seg=32)
    g.anchor["front"], g.anchor["rear"] = (0, y, 128), (0, y, -140)
    g.guard([(38, -33), (37, -56), (22, -63), (-4, -63), (-20, -57), (-26, -32)], 12, 2.8)
    g.trigger(-32, 2, 23, 7, "steel", 7)
    # Skeleton stock: grip and butt out of one plank.
    g.side([(-104, 4, 4), (-104, -30, 4), (-142, -32, 4), (-142, 0, 4)], 26, 4, 3, part="stock", finish="laminate")
    st = g.side([(-130, 4, 6), (-130, -34, 5), (-160, -52), (-210, -96), (-330, -104, 10), (-364, -102, 8), (-364, 0, 10), (-250, 4)], 35, 8, 7, finish="laminate", part="stock")
    g.cut(st, g.side([(-172, -26), (-318, -26), (-318, -74), (-226, -72)], 80, 12, .2))
    g.grip([(-2, 13.6, 24, 3, 0), (14, 13.6, 20, 2.6, -2), (42, 14.8, 21, 2.5, 0), (78, 15.6, 22.6, 2.7, -1), (96, 15, 22.6, 3, -2), (99, 13, 20, 3, -2)], 21, -30, -47, "laminate")
    g.loft([(-292, 4, 13, 7, 2.8), (-286, 7, 17, 11, 2.6), (-206, 7, 17, 11, 2.6), (-200, 4, 13, 7, 2.8)], "leather", "stock")
    g.loft([(-376, -51, 16, 49, 3.2), (-372, -51, 18, 52, 3.2), (-363, -51, 18.4, 51, 3.4)], "rubber", "stock")
    g.side([(100, -30), (100, -46, 3), (34, -46, 3), (34, -30)], 31, 2, 1.8)
    g.curved_mag(-24, 72, 92, 60, 25, 4, 10, "blued", floor_finish="blued")
    g.mark("SPERWER 7.62", -1, 70, -10, 5)
    g.anchor.update(back=(0, 0, -123), optic=(0, 27, 80), comb=(0, 18, -246), grip=(0, -74, -62), gripangle=21, gripsize=(14.8, 21), fore=(0, 0, 214), foresize=(21, 24), muzzle=(0, 0, 619), eject=(17, 9, 52), hold="long",
                    handle=(37, 9, 87))
    return g
