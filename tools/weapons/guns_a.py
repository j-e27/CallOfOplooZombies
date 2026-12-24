"""Sidearms and submachine guns. Dimensions follow the real weapons, in millimetres."""
from shapes import Gun, rounded


def sights(g, front, rear, y, w=3.2, gap=3.4, base=0., part="body", dots=True, rear_w=16, height=6):
    """Post and notch. `base` is where both sit, y the line of sight."""
    f = g.side([(front - 9, base - 1), (front + 7, base - 1), (front + 3, y), (front - 3, y)], w, .5, .3, part=part)
    r = g.box(0, (base + y) / 2 - .5, rear, rear_w, y - base + 1, 9, .8, part=part)
    g.cut(r, g.box(0, y, rear, gap, height * 1.1, 20, .1))
    if dots:
        g.lathe([(front - 3.6, 1.1), (front - 3.0, 1.1)], y=y - 2, seg=12, finish="white", part=part)
        for s in (-1, 1):
            g.lathe([(rear - 4.9, 1.1), (rear - 4.3, 1.1)], y=y - 2, x=s * (gap / 2 + 3), seg=12, finish="white", part=part)
    g.anchor["front"], g.anchor["rear"] = (0, y, front), (0, y, rear)


def op12():
    g = Gun("op12")                                     # M1911A1
    g.finish = "blued"
    top = [(-11.6, -10), (11.6, -10), (11.6, 5)] + [(x, 13.2 - (abs(x) / 11.6) ** 3 * 8) for x in (9, 5, 0, -5, -9)] + [(-11.6, 5)]
    slide = g.along(top, -64, 127, 1.1, part="slide")
    g.cut(slide, g.box(8, 9, 54, 22, 19, 37, 1.5), g.lathe([(36, 8.8), (140, 8.8)], seg=28),
          g.along([(-20, -30), (20, -30), (20, -9.2), (-20, -9.2)], -20, 78, .1))
    for s in (-1, 1):
        g.slots(slide, -57, 3.7, 10, lambda z: g.box(s * 12.2, 0, z, 2.2, 17, 1.7, .1))
    # The slide drops down round the recoil spring in front of the frame.
    g.along(rounded(21, 24, 8, 0, -11), 97.5, 127, 1.2, part="slide")
    sights(g, 114, -52, 18.4, base=12.5, part="slide", rear_w=15)
    g.part = "body"
    g.lathe([(30, 8.4), (118, 8.4), (120, 7.4), (131, 7.4)], finish="steel", bore=5.8, seg=32)
    g.lathe([(121, 10.6), (128.5, 10.6), (129.5, 9.8)], finish="blued", part="slide")
    g.lathe([(118, 6.6), (127, 6.6), (128.4, 5.4)], y=-14.6, finish="blued")
    frame = g.side([(96, -10), (96, -22, 4), (34, -23.5), (-12, -24), (-20, -32), (-45, -111), (-97, -111), (-73, -36), (-86, -22, 2), (-88, -14, 2), (-62, -10)],
                   21.5, 3, 1.4)
    g.cut(frame, g.side([(-4, -22), (17, -22), (17, -40), (-12, -40)], 30, 5, .2))
    g.guard([(30, -23), (33, -34), (26, -45), (8, -49), (-10, -47), (-20, -38), (-23, -30)], 9.5, 2.8)
    # Mainspring housing, grip safety and hammer.
    g.side([(-74, -48), (-80, -60), (-99, -112), (-90, -112), (-70, -52)], 17, 2, 1.2, finish="parkerized")
    g.side([(-62, -13), (-86, -14), (-96, -17, 1), (-94, -22), (-79, -28), (-79, -50), (-70, -50)], 14, 3, 1.6)
    g.side([(-62, -8), (-68, -6), (-76, 6), (-86, 8, 1.5), (-86, 3, 1.5), (-78, -2), (-70, -14)], 8, 2, .9, part="hammer", finish="steel")
    for s in (-1, 1):
        panel = g.side([(-22, -34), (-60, -34), (-72, -44), (-92, -104), (-48, -104)], 6, 6, 2, x=s * 12.6, finish="checkered")
        g.pin(-43, -34, 3.2, 3, "steel", x=s * 15.3)
        g.pin(-96, -57, 3.2, 3, "steel", x=s * 15.3)
    g.side([(24, -12), (24, -17), (-22, -16), (-22, -11), (2, -9)], 3, 1.5, .8, x=-12, finish="parkerized")      # slide stop
    g.side([(-44, -9), (-66, -8), (-68, -15), (-44, -14)], 5, 1.5, .9, x=-13, finish="parkerized")               # thumb safety
    g.pin(-29, -13, 3.6, 25)                                                                                    # magazine catch
    g.pin(-20, -32, 2.2, 23)
    g.trigger(-23, -2, 20, 8, "steel", 4)
    g.curved_mag(-30, -44, 78, 31, 13, -17.5, 0, "parkerized", ribs=False)
    g.mark("OPLOO ARSENAL", -1, 20, 3, 3.6, part="slide")
    g.mark("CAL .45  No 191944", -1, 20, -3, 2.8, part="slide")
    g.mark("DORPSWACHT OPLOO", 1, 40, -15.5, 2.6)
    g.anchor.update(back=(0, 0, -70), optic=(0, 13.2, -34), grip=(0, -58, -50), gripangle=17.5, gripsize=(15.5, 25), muzzle=(0, 0, 131), eject=(11, 8, 54), hold="pistol")
    return g


def k12():
    g = Gun("k12")                                      # Beretta 92FS
    g.finish = "parkerized"
    top = [(-12.4, -9), (12.4, -9), (12.4, 3)] + [(x, 12.4 - (abs(x) / 12.4) ** 3 * 9) for x in (9, 5, 0, -5, -9)] + [(-12.4, 3)]
    slide = g.along(top, -72, 122, 1.2, part="slide")
    # The open top is what makes a 92 a 92.
    g.cut(slide, g.box(0, 10, 57, 17, 14, 98, 2), g.lathe([(0, 8.4), (140, 8.4)]),
          g.along([(-20, -30), (20, -30), (20, -8), (-20, -8)], -20, 90, .1))
    for s in (-1, 1):
        g.slots(slide, -52, 4.2, 7, lambda z: g.turn(g.box(s * 13, 0, z, 2.2, 22, 2, .1), 8, (0, 0, z)))
    sights(g, 111, -60, 18.2, base=11.6, part="slide", rear_w=16)
    g.part = "body"
    g.lathe([(-4, 9.4), (20, 9.4), (22, 7.9), (118, 7.9), (120, 7.4), (131, 7.4)], finish="blued", bore=4.6)
    g.lathe([(90, 4.4), (120, 4.4), (121, 3.4)], y=-13.4, finish="steel")
    frame = g.side([(108, -9), (108, -19, 5), (60, -24), (34, -27), (-10, -27), (-20, -35), (-46, -108), (-42, -119, 3), (-88, -119, 3), (-92, -108), (-70, -48), (-72, -32), (-94, -21, 3), (-92, -12, 3), (-70, -8)],
                   26, 4, 2)
    g.cut(frame, g.side([(-5, -26), (24, -26), (24, -44), (-12, -44)], 40, 5, .2))
    g.guard([(33, -26), (39, -36), (36, -50, ), (14, -55), (-8, -52), (-20, -43), (-24, -34)], 11, 3)
    for s in (-1, 1):
        g.side([(-27, -40), (-62, -40), (-66, -52), (-86, -106), (-50, -106)], 6, 5, 2.2, x=s * 13.6, finish="checkered")
        g.pin(-47, -39, 3, 3, x=s * 16.4)
        g.pin(-99, -61, 3, 3, x=s * 16.4)
        g.side([(-44, 7), (-64, 10), (-70, 4), (-66, -1), (-46, 1)], 4, 2.5, 1.2, x=s * 14.4, part="slide", finish="blued")
    g.side([(-66, -4), (-76, 4), (-82, 13, 4), (-92, 10, 4), (-88, 0), (-76, -14)], 8, 3, 1, part="hammer", finish="blued")
    g.side([(30, -11), (30, -17), (-20, -17), (-26, -12), (4, -9)], 3.4, 1.5, .8, x=-14, finish="blued")
    g.side([(52, -13), (52, -20), (40, -20), (40, -13)], 3, 2, .8, x=-14, finish="blued")
    g.pin(-34, -15, 4, 30)
    g.trigger(-25, 2, 25, 8, "blued", 8)
    g.curved_mag(-34, -46, 84, 34, 17, -17, 0, "blued", ribs=False)
    g.mark("MOD. K12  9 mm", -1, 70, 0, 3.4, part="slide")
    g.mark("K 07 1212 N", 1, 72, -16, 2.6)
    g.anchor.update(back=(0, 0, -94), optic=(0, 12.4, -34), grip=(0, -62, -49), gripangle=17, gripsize=(17, 26), muzzle=(0, 0, 131), eject=(4, 12, 50), hold="pistol")
    return g


def wolf():
    g = Gun("wolf")                                     # Smith & Wesson Model 29, 6 inch
    import math
    g.finish = "blued"
    barrel = g.lathe([(36, 11), (150, 9.6), (186, 9.4), (187.5, 8.4)], bore=5.6, seg=36)
    g.side([(36, 4), (188, 4), (186, 14.5), (36, 15.5)], 9, 1, .8)                           # rib
    lug = g.loft([(36, -16, 8, 8, 3), (110, -15.5, 7.6, 7.6, 3), (128, -14, 6.4, 6.4, 3), (138, -10, 4, 4, 2.5)])
    g.lathe([(60, 3.2), (112, 3.2), (113, 2.4)], y=-16.5, finish="steel")
    g.side([(142, 13), (182, 13), (180, 17), (172, 24.5), (164, 24.5)], 3.4, 1, .4)
    g.side([(163.4, 18), (164.6, 18), (164.6, 24.4), (163.4, 24.4)], 3.5, .1, .1, finish="red")
    r = g.box(0, 19, -43, 15, 11, 7, 1)
    g.cut(r, g.box(0, 24.5, -43, 3.4, 7, 20, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 24.5, 168), (0, 24.5, -43)
    frame = g.side([(37, 14, 2), (37, -28, 3), (12, -30), (-10, -31), (-30, -36), (-46, -66), (-60, -100), (-78, -98), (-72, -62), (-66, -36), (-66, -20, 6), (-56, -4), (-52, 14, 3)], 15, 5, 1.6)
    g.cut(frame, g.side([(35, 9.6), (35, -31), (-9, -31), (-9, 9.6)], 40, 1, .1))
    g.guard([(12, -28), (22, -36), (22, -50), (8, -60), (-12, -58), (-26, -48), (-31, -36)], 10, 3)
    cyl = g.lathe([(-7, 20.5), (-6, 22), (30, 22), (33.5, 20.5)], y=-11.4, seg=48, finish="blued", part="cyl")
    tools = []
    for k in range(6):
        a = k * math.pi / 3
        b = a + math.pi / 6
        tools.append(g.lathe([(-20, 5.6), (60, 5.6)], y=-11.4 + 11.4 * math.cos(a), x=11.4 * math.sin(a), seg=20))
        tools.append(g.lathe([(6, 7.5), (60, 7.5)], y=-11.4 + 26.5 * math.cos(b), x=26.5 * math.sin(b), seg=20))
    g.cut(cyl, tools)
    for k in range(6):
        a = k * math.pi / 3
        g.lathe([(-9, 6.3), (-7.2, 6.3), (-7.1, 5.4), (24, 5.4)], y=-11.4 + 11.4 * math.cos(a), x=11.4 * math.sin(a), seg=20, finish="brass", part="rounds")
    g.anchor["cylaxis"] = (0, -11.4, 12)
    g.anchor["crane"] = (0, -27, 12)
    g.side([(-46, 4), (-56, 10), (-64, 24, 3), (-76, 26, 2), (-76, 20, 2), (-68, 12), (-64, -6), (-52, -10)], 9, 3, 1, part="hammer", finish="steel")
    grip = g.grip([(-2, 9, 14, 3, 0), (10, 12, 18, 2.6, -1), (32, 14, 18, 2.4, 1), (56, 14.6, 19.5, 2.4, -1), (80, 16, 24, 2.6, -4), (86, 15, 23, 2.6, -4)],
                  24, -28, -48, "walnut")
    for s in (-1, 1):
        g.pin(-60, -62, 3, 3, "steel", x=s * 14.4)
        g.pin(-20, -30, 2.4, 3, "steel", x=s * 7.6)
    g.side([(-22, -3), (-34, 0), (-34, -8), (-22, -10)], 5, 2, 1, x=-9.5, finish="steel")
    g.trigger(-30, -4, 24, 9, "steel", 9)
    g.mark("44 MAGNUM", 1, 92, 0, 4.4)
    g.mark("DE WOLF", -1, 92, 0, 4.4)
    g.anchor.update(back=(0, 0, -76), optic=(0, 14, -20), grip=(0, -64, -64), gripangle=24, gripsize=(14.5, 21), muzzle=(0, 0, 187), eject=(10, 0, 10), hold="pistol",
                    magtop=(0, -11, 0), maghold=(0, -20, 10), magend=(0, -34, 10), magdir=(0, -1000, 0))
    return g


def spark():
    g = Gun("spark")                                    # HK MP5A3
    g.finish = "parkerized"
    g.along([(-14, 16), (14, 16), (17.5, 8), (17.5, -8), (14, -20), (-14, -20), (-17.5, -8), (-17.5, 8)], -128, 122, 1.4)
    port = g.solids[-1]
    g.cut(port, g.box(17, 1, 56, 12, 16, 52, 2))
    g.box(8.6, 1, 56, 14, 13, 50, 1, "steel", "bolt")
    for s in (-1, 1):                                   # pressed ribs along the receiver
        g.loft([(-110, 3, 1.4, 4.5, 2.4, s * 17.4), (118, 3, 1.4, 4.5, 2.4, s * 17.4)]) if s < 0 else g.loft([(-110, 3, 1.4, 4.5, 2.4, 17.4), (22, 3, 1.4, 4.5, 2.4, 17.4)])
        for z in (-118, -62, -20, 108):
            g.pin(-14, z, 2.4, 3, x=s * 16.6)
    g.lathe([(122, 11), (236, 11), (238, 9), (300, 7.8)], finish="blued", bore=4.6)
    g.lathe([(262, 11), (264, 12.4), (278, 12.4), (280, 11), (300, 10), (301, 9)], finish="blued", bore=5)
    for a in (0, 1, 2):
        g.lathe([(284, 2), (296, 2)], y=10.4 if a == 0 else -5, x=0 if a == 0 else (9 if a == 1 else -9), seg=10, finish="blued")
    tube = g.lathe([(118, 9.5), (250, 9.5), (251, 8.6)], y=27, finish="parkerized")          # cocking tube
    g.cut(tube, g.box(-9, 27, 182, 10, 6, 92, 2.6))
    g.side([(196, 24), (210, 24), (206, 31), (198, 31)], 24, 2, 1.6, x=-20, part="handle", finish="polymer")
    hand = g.loft([(120, 2, 20, 26, 3.2), (126, 0, 22.5, 28, 3), (170, -3, 24, 27, 2.8), (222, -2, 22.5, 27, 2.8), (236, 2, 20, 25, 3)], "polymer")
    g.cut(hand, g.lathe([(110, 10.5), (260, 10.5)], y=27))
    for s in (-1, 1):
        g.slots(hand, 136, 9, 10, lambda z: g.turn(g.box(s * 25.5, -8, z, 5, 26, 3, .6), 0))
    ring = g.lathe([(232, 17), (233, 18.5), (243, 18.5), (244, 17)], y=30, seg=40)           # hooded front sight
    g.cut(ring, g.lathe([(200, 14.4), (270, 14.4)], y=30, seg=40))
    g.side([(226, -14), (248, -14), (246, 14), (230, 14)], 15, 3, 2)
    g.side([(235, 12), (241, 12), (239.4, 32), (236.6, 32)], 3, .4, .4)
    drum = g.lathe([(-9, 10.4), (-8, 11.5), (8, 11.5), (9, 10.4)], axis="y", at=(0, 27, -78), seg=28)
    g.cut(drum, g.lathe([(-120, 2.1), (-40, 2.1)], y=32, seg=20))
    g.side([(-96, 14), (-60, 14), (-64, 20), (-92, 20)], 20, 2, 1.4)
    g.anchor["front"], g.anchor["rear"] = (0, 32, 238), (0, 32, -78)
    for z in (-34, 62):                                 # claw mount lugs
        g.box(0, 17, z, 17, 5, 16, 1)
    lower = g.side([(40, -18), (40, -28), (24, -33), (-14, -34), (-36, -36), (-58, -34), (-104, -30), (-104, -18)], 30, 4, 2.4, finish="polymer")
    g.guard([(36, -27), (37, -46), (26, -60), (4, -64), (-14, -62), (-22, -52), (-22, -38)], 13, 3.4, "polymer")
    g.grip([(0, 14, 24, 3, 2), (16, 15, 21, 2.8, -1), (46, 15.5, 22, 2.6, 1), (78, 16, 25, 2.8, -2), (96, 15, 25, 3, -4), (99, 13, 23, 3, -4)], 19, -28, -38, "stipple")
    well = g.side([(108, -16), (108, -40, 2), (58, -40, 2), (58, -16)], 33, 2, 1.8)
    g.side([(56, -30), (56, -52), (50, -54), (48, -30)], 13, 1.5, 1.2, finish="steel")
    g.curved_mag(-26, 82, 178, 33, 21, 4, 19, "parkerized", floor_finish="polymer")
    for s in (-1, 1):
        g.lathe([(-14, 5.4), (-13, 6.4), (13, 6.4), (14, 5.4)], axis="x", at=(s * 4, -25, -33), seg=20, finish="polymer")
        g.side([(-26, -24), (-30, -28), (-52, -30), (-52, -25)], 4, 1.6, 1.2, x=s * 17, finish="polymer")
        g.sweep([(-150, 7), (-318, 7)], rounded(4, 14, 1.8, s * 13.5), "steel", "stock")
    g.box(0, -2, -140, 31, 38, 26, 5)
    g.loft([(-352, -30, 17, 58, 3.4), (-348, -31, 19.5, 62, 3.4), (-330, -29, 19, 58, 3.4), (-316, -22, 16.5, 44, 3.2)], "polymer", "stock")
    g.loft([(-358, -31, 17, 58, 3.4), (-352, -31, 18.5, 60, 3.4)], "rubber", "stock")
    g.rod([(-17, -6, -128), (-20, -9, -128), (-20, -9, -140), (-17, -6, -140)], 1.8, "steel")
    g.trigger(-32, 0, 22, 7, "steel", 6)
    g.mark("Kal. 9 mm x 19", -1, 60, -4, 5)
    g.mark("VONK  A3", -1, -64, -4, 5)
    g.anchor.update(back=(0, 0, -154), optic=(0, 19.5, 14), comb=(0, 14, -230), grip=(0, -74, -52), gripangle=19, gripsize=(15.5, 22.5), fore=(0, -30, 176), foresize=(24, 28), muzzle=(0, 0, 301), eject=(18, 1, 56), hold="long",
                    handle=(-22, 27, 202))
    return g


def duin():
    g = Gun("duin")                                     # MP 40
    g.finish = "blued"
    tube = g.lathe([(-128, 17), (-126, 18.5), (116, 18.5), (118, 17.5)], seg=40)
    g.cut(tube, g.box(15, 5, 52, 14, 15, 54, 3), g.box(-17, 4, 0, 12, 7.5, 140, 3))
    g.lathe([(-60, 14.6), (110, 14.6)], finish="steel", part="bolt")
    g.rod([(-12, 4, 60), (-27, 4, 60)], 3.4, "steel", "handle")
    g.lathe([(-6, 5), (-4, 6.4), (6, 6.4), (8, 5)], axis="x", at=(-32, 4, 60), finish="steel", part="handle", seg=18)
    g.lathe([(118, 19.5), (119, 21), (131, 21), (132, 19.5)], seg=40)                         # barrel nut
    g.lathe([(130, 12), (150, 11), (300, 8.4), (302, 7.6)], bore=4.6)
    g.lathe([(284, 11), (285, 12), (301, 12), (302.5, 11)], bore=5, seg=28)
    g.side([(132, -9), (252, -7), (252, -13), (246, -16), (132, -16)], 9, 2, 1.4, finish="polymer")   # resting bar
    ring = g.lathe([(262, 14), (263, 15), (274, 15), (275, 14)], y=22, seg=36)
    g.cut(ring, g.lathe([(240, 12), (300, 12)], y=22, seg=36))
    g.side([(255, 4), (282, 4), (276, 12), (261, 12)], 13, 2, 1.6)
    g.side([(265, 10), (272, 10), (269.6, 27), (267.4, 27)], 2.6, .3, .3)
    leaf = g.side([(-92, 16), (-60, 16), (-64, 23), (-80, 30, 1), (-88, 30, 1)], 15, 1.4, 1)
    g.cut(leaf, g.side([(-100, 26.6), (-60, 26.6), (-60, 40), (-100, 40)], 3, .1, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 27, 268), (0, 27.2, -84)
    # Pressed magazine housing and bakelite lower.
    house = g.side([(94, -12), (94, -58, 2), (54, -58, 2), (54, -12)], 33, 2, 2)
    for s in (-1, 1):
        for y in (-26, -36, -46):
            g.box(s * 16.6, y, 74, 1.6, 4, 30, .7)
    g.curved_mag(-40, 74, 178, 32, 21, 0, 0, "blued", floor_finish="blued")
    g.side([(52, -14), (52, -30), (20, -35), (-20, -36), (-46, -37), (-64, -34), (-112, -26), (-126, -16), (-120, -10), (40, -10)], 31, 6, 4, finish="polymer")
    g.guard([(26, -34), (30, -48), (22, -60), (4, -65), (-14, -62), (-24, -52), (-26, -38)], 12, 3, "blued")
    g.grip([(-4, 14.5, 24, 3, 2), (16, 14, 20, 2.6, -1), (44, 14, 21, 2.5, 0), (74, 15, 23, 2.6, -2), (90, 15, 23, 3, -3), (93, 13, 21, 3, -3)], 20, -31, -42, "stipple")
    for s in (-1, 1):
        g.lathe([(-3, 9), (3, 9)], axis="x", at=(s * 16, -14, -112), finish="steel", seg=28)
        g.sweep([(-112, -14), (-180, -18), (-330, -24)], rounded(3.4, 12, 1.4, s * 15.5), "blued", "stock")
    g.side([(-332, 10, 6), (-343, 4), (-346, -88), (-338, -98, 5), (-330, -88), (-334, 0)], 36, 4, 2.4, finish="blued", part="stock")
    g.pin(-22, -4, 3, 32)
    g.pin(-22, -88, 3, 32)
    g.trigger(-34, 0, 22, 7, "steel", 7)
    g.mark("DUIN 40   4471", 1, -70, 6, 5)
    g.anchor.update(back=(0, 0, -130), optic=(0, 18.5, 14), comb=(0, -12, -230), grip=(0, -74, -58), gripangle=20, gripsize=(14.5, 21), fore=(0, -112, 74), foresize=(11, 17), foreangle=90, muzzle=(0, 0, 302), eject=(18, 6, 52), hold="mag",
                    handle=(-32, 4, 60))
    return g


def msmc():
    g = Gun("msmc")                                     # MSMC, compact 9 mm with a top rail
    g.finish = "parkerized"
    g.side([(196, 22, 5), (196, -14, 7), (150, -22), (104, -24), (-118, -24), (-132, -8, 7), (-132, 22, 5)], 38, 5, 3)
    body = g.solids[-1]
    g.cut(body, g.box(19, 3, 52, 12, 18, 56, 2))
    for s in (-1, 1):
        g.slots(body, 122, 15, 5, lambda z: g.turn(g.box(s * 20, 2, z, 8, 22, 6, 2), 18, (0, 2, z)))
        g.side([(-116, 14), (40, 14), (30, 8), (-108, 8)], 2, 1.5, .8, x=s * 19)
        for z in (-104, -40, 16, 104):
            g.pin(-15, z, 2.8, 3, x=s * 18.6)
    g.box(9, 3, 52, 17, 15, 54, 1, "steel", "bolt")
    g.rail(-124, 190, 28)
    g.lathe([(190, 12), (214, 12), (215, 9), (238, 9), (239, 8)], bore=4.6, finish="blued")
    cage = g.lathe([(222, 11), (223, 12.6), (262, 12.6), (264, 11)], bore=6, finish="blued")
    for s in range(6):
        import math
        a = s * math.pi / 3
        g.cut(cage, g.box(13 * math.sin(a), 13 * math.cos(a), 246, 6, 6, 22, 2))
    for z in (178, -112):
        g.box(0, 31, z, 24, 8, 14, 1.4)
    g.side([(172, 33), (184, 33), (180, 45), (176, 45)], 3, .6, .4)
    for s in (-1, 1):
        g.side([(170, 30), (186, 30), (182, 48), (174, 48)], 2.6, 2, .8, x=s * 8.5)
    r = g.lathe([(-116, 9), (-115, 10), (-109, 10), (-108, 9)], y=43, seg=30)
    g.cut(r, g.lathe([(-140, 3), (-90, 3)], y=45, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 45, 178), (0, 45, -112)
    g.side([(42, -22), (42, -34), (-20, -38), (-66, -36), (-80, -22)], 31, 5, 3, finish="polymer")
    g.guard([(40, -32), (42, -50), (30, -62), (6, -66), (-14, -62), (-22, -52), (-22, -40)], 14, 4, "polymer")
    g.grip([(-2, 15, 25, 3, 2), (18, 15.5, 22, 2.7, -1), (48, 16.5, 24, 2.6, 1), (84, 17, 27, 2.8, -2), (108, 16.5, 27, 3, -4), (112, 14, 24, 3, -4)], 16, -32, -42, "stipple")
    g.curved_mag(-92, -62, 118, 34, 22, -16, 0, "blued", floor_finish="polymer")
    vert = g.loft([(120, -24, 15, 6, 3), (190, -22, 15, 6, 3)], "polymer")
    fore = g.grip([(0, 14, 17, 3), (14, 13.4, 15, 2.4), (46, 14, 15.5, 2.3), (74, 15.5, 17, 2.5), (80, 14, 15, 2.6)], 0, -24, 156, "stipple")
    g.slots(fore, -46, -7, 6, lambda y: g.lathe([(-30, 1.2), (30, 1.2)], axis="x", at=(0, y, 172), seg=10))
    for s in (-1, 1):                                    # wire stock
        g.rod([(s * 15, 6, -120), (s * 15, 6, -300), (s * 14, 2, -312), (s * 14, -78, -312), (0, -84, -312)], 3.6, "steel", "stock")
    g.loft([(-318, -40, 17, 44, 3.4), (-310, -40, 18, 46, 3.4)], "rubber", "stock")
    g.side([(-88, 12), (-100, 12), (-104, 4), (-88, 4)], 42, 2, 1.6, part="handle", finish="steel")
    g.trigger(-36, 0, 22, 7, "steel", 6)
    g.mark("MSMC  9x19", -1, 40, 0, 6, colour=(150, 150, 145))
    g.anchor.update(back=(0, 0, -134), optic=(0, 28, -20), comb=(0, 9, -210), grip=(0, -80, -58), gripangle=16, gripsize=(16.5, 24), fore=(0, -62, 156), foresize=(14, 15.5), foreangle=90, muzzle=(0, 0, 264), eject=(20, 3, 52), hold="mag",
                    handle=(-22, 8, -96))
    return g
