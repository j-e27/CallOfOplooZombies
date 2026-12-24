"""The second delivery for the weapon box: eight more firearms. Dimensions follow the real weapons, in millimetres."""
import math
from guns_a import sights
from shapes import Gun, rounded


def vijf():
    g = Gun("vijf")                                     # FN Five-seveN
    g.finish = "polymer"
    top = [(-13, -10), (13, -10), (13, 7), (9.5, 14), (-9.5, 14), (-13, 7)]
    slide = g.along(top, -72, 124, 1.8, part="slide")
    g.cut(slide, g.box(9, 9, 48, 22, 17, 36, 1.5), g.lathe([(30, 8.2), (140, 8.2)], seg=28),
          g.along([(-20, -30), (20, -30), (20, -8.4), (-20, -8.4)], -20, 90, .1))
    for s in (-1, 1):
        g.slots(slide, -64, 4.4, 8, lambda z: g.turn(g.box(s * 13.4, 0, z, 2.2, 20, 2, .1), 10, (0, 0, z)))
        g.slots(slide, 92, 5, 4, lambda z: g.turn(g.box(s * 13.4, 0, z, 2.2, 16, 2, .1), 10, (0, 0, z)))
    sights(g, 112, -60, 20, base=13.4, part="slide", rear_w=18)
    g.part = "body"
    g.lathe([(20, 8), (118, 7.6), (120, 7), (130, 7)], finish="blued", bore=3.2, seg=32)
    frame = g.side([(118, -10), (118, -27, 4), (60, -29), (34, -30), (-10, -30), (-20, -37), (-43, -114), (-40, -124, 3), (-92, -124, 3), (-95, -112), (-74, -48), (-76, -32), (-92, -20, 4), (-88, -11, 3), (-72, -9)],
                   27, 4, 2.6)
    g.cut(frame, g.side([(-5, -29), (24, -29), (24, -46), (-12, -46)], 40, 5, .2))
    g.slots(frame, 70, 10, 4, lambda z: g.box(0, -28.6, z, 40, 4.4, 5, .3))
    g.guard([(33, -28), (41, -36), (40, -50), (18, -57), (-8, -54), (-20, -45), (-24, -36)], 12, 3.2)
    for s in (-1, 1):
        g.side([(-28, -44), (-62, -42), (-70, -58), (-90, -110), (-48, -110)], 5, 6, 2.2, x=s * 13.2, finish="stipple")
        g.side([(20, -12), (20, -20), (2, -20), (-4, -14)], 3.4, 2, 1, x=s * 14, finish="blued")                  # ambidextrous safety
        g.pin(-16, 58, 2.4, 3, x=s * 13.6)
        g.pin(-20, -58, 2.4, 3, x=s * 13.6)
    g.side([(48, -12), (48, -18), (30, -18), (30, -12)], 3, 2, .8, x=-14, finish="blued")
    g.pin(-38, -18, 4, 31, "polymer")
    g.trigger(-27, 0, 23, 9, "polymer", 6)
    g.curved_mag(-36, -48, 86, 36, 18, -15, 0, "polymer", ribs=False)
    g.mark("VIJF-ZEVEN", -1, 28, 1, 4.6, part="slide", colour=(150, 150, 145))
    g.mark("5.7 x 28", -1, 72, 1, 3.4, part="slide", colour=(150, 150, 145))
    g.anchor.update(back=(0, 0, -92), optic=(0, 14, -34), grip=(0, -66, -52), gripangle=15.5, gripsize=(16.5, 26.5), muzzle=(0, 0, 130), eject=(10, 9, 48), hold="pistol")
    return g


def trom():
    g = Gun("trom")                                     # Thompson M1927 with the fifty round drum
    g.finish = "blued"
    receiver = g.side([(96, 18, 3), (96, -22, 3), (-120, -22, 3), (-146, -10, 6), (-146, 6, 6), (-128, 18, 4)], 37, 3, 2.6)
    g.cut(receiver, g.box(17, 5, 34, 12, 17, 58, 3), g.box(0, 19, 10, 9, 12, 118, 3))
    g.box(8, 5, 34, 14, 14, 56, 1.4, "steel", "bolt")
    # The cocking knob runs in the slot on top, with a notch to aim through.
    g.box(0, 17, 40, 7.6, 10, 16, 1, "steel", "handle")
    knob = g.lathe([(0, 6), (1.4, 7.6), (9, 7.6), (10.4, 6.4)], axis="y", at=(0, 20.4, 40), seg=28, finish="steel", part="handle")
    g.cut(knob, g.box(0, 31, 40, 4.4, 10, 40, .1))
    g.side([(62, -8), (62, -34, 3), (32, -36), (-20, -38), (-72, -38), (-128, -32), (-138, -22), (-138, -8)], 31, 4, 2)
    for y, z in ((-28, -88), (-28, 26), (-6, -112), (-28, -40)):
        g.pin(y, z, 3.4, 38 if y > -10 else 32)
    g.side([(-52, -24), (-56, -30), (-80, -29), (-80, -24)], 4, 2, 1.2, x=-16.6, finish="steel")
    g.side([(-14, -24), (-18, -30), (-36, -29), (-36, -24)], 4, 2, 1.2, x=-16.6, finish="steel")
    # Finned barrel and Cutts compensator.
    g.lathe([(94, 15), (100, 15), (102, 11), (212, 10), (214, 8.6), (330, 8), (332, 8)], bore=5.8, seg=36)
    for k in range(19):
        z = 106 + k * 5.6
        r = 14.6 - k * .12
        g.lathe([(z, r - .5), (z + .5, r), (z + 2, r), (z + 2.5, r - .5)], seg=36)
    comp = g.lathe([(318, 9.6), (320, 11), (370, 11), (373, 9.6)], bore=6.4, seg=32)
    g.slots(comp, 336, 8, 4, lambda z: g.box(0, 12, z, 30, 12, 3.4, .4))
    g.side([(322, 8), (338, 8), (333, 30, 1), (329, 30, 1)], 3, .8, .5)
    # Lyman sight, folded up.
    leaf = g.side([(-124, 16), (-88, 16), (-92, 24), (-102, 36, 2), (-112, 36, 2), (-120, 24)], 18, 2, 1.4)
    g.cut(leaf, g.box(0, 34, -106, 4, 9, 60, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 30, 331), (0, 30.4, -106)
    # Wood: the vertical foregrip, the rear grip and the stock.
    g.side([(100, -14), (214, -12), (214, -19), (100, -23)], 15, 2, 1.6)
    g.grip([(0, 13, 17, 2.8, 0), (10, 13.6, 16, 2.5, -1), (28, 14.6, 18, 2.4, 1), (46, 14, 16.4, 2.4, -1), (64, 15, 18.4, 2.4, 1), (82, 15.6, 19, 2.5, 0), (90, 13, 16, 2.6, 0)],
                  8, -18, 176, "walnut")
    g.guard([(34, -34), (36, -50), (24, -63), (2, -66), (-16, -62), (-24, -52), (-25, -38)], 12, 3)
    g.grip([(-2, 14, 22, 3, 0), (14, 13.6, 18.6, 2.6, -2), (40, 15, 20, 2.4, 1), (70, 15.6, 21, 2.5, -1), (92, 16, 23, 2.7, -3), (98, 13.6, 20, 2.8, -3)], 22, -34, -46, "walnut")
    g.trigger(-34, 0, 23, 7, "steel", 7)
    g.side([(-138, -8), (-138, -30), (-172, -38), (-172, -16)], 20, 3, 2, part="stock")
    g.loft([(-158, -24, 15, 17, 2.6), (-164, -25, 17, 20, 2.5), (-220, -42, 18.4, 27, 2.6), (-320, -70, 20, 45, 2.8), (-382, -86, 20.6, 58, 3)], "walnut", "stock")
    g.loft([(-390, -88, 18.6, 58, 3.2), (-387, -88, 20.6, 60, 3.2), (-382, -86, 21.2, 59, 3.2)], "blued", "stock")
    # The drum lies across the gun, its flat face to the front.
    y, z = -84, 78
    g.lathe([(z - 25, 66), (z - 22, 70), (z + 22, 70), (z + 25, 66)], y=y, seg=64, finish="parkerized", part="mag")
    for s in (-1, 1):
        g.lathe([(-1.6, 58), (0, 60), (1.6, 58)], y=y, at=(0, 0, z + s * 25), seg=52, finish="parkerized", part="mag")
        g.lathe([(-3, 14), (0, 16), (3, 14)], y=y, at=(0, 0, z + s * 26), seg=28, finish="steel", part="mag")
        for k in range(6):
            a = k * math.pi / 3
            g.rod([(24 * math.sin(a), y + 24 * math.cos(a), z + s * 25), (50 * math.sin(a), y + 50 * math.cos(a), z + s * 25)], 2.6, "parkerized", "mag", 8)
    g.side([(106, -18), (106, -30), (50, -30), (50, -18)], 26, 2, 1.6, finish="parkerized", part="mag")
    g.anchor.update(magtop=(0, -22, 78), maghold=(0, -88, 78), magend=(0, -154, 78), magdir=(0, -1000, 0))
    g.mark("TROMMEL  MODEL OF 1927", -1, -40, 6, 5)
    g.mark("CALIBRE .45   No 5845", -1, -40, -3, 3.6)
    g.anchor.update(back=(0, 0, -147), optic=(0, 18.5, -50), comb=(0, -18, -240), grip=(0, -78, -62), gripangle=22, gripsize=(15, 20.5), fore=(0, -62, 170), foresize=(14.6, 17.6), foreangle=90, muzzle=(0, 0, 373), eject=(18, 6, 34), hold="mag",
                    handle=(0, 27, 40))
    return g


def stamped(g, cover_finish="blued", ribs=(-96, -72, -48, -24)):
    """The Kalashnikov action that the Galil and the S12 share: receiver, dust cover, bolt and selector."""
    g.side([(118, 10), (118, -30, 3), (100, -34), (44, -34), (40, -30), (-126, -30, 3), (-130, 8), (-118, 10)], 33, 2, 1.6)
    cover = g.loft([(-128, 8, 14.5, 12, 3), (-122, 9, 16.4, 14, 2.7), (112, 11, 16.4, 15.5, 2.7), (118, 11, 15, 14.5, 2.7)], cover_finish)
    g.cut(cover, g.box(0, -9, 0, 60, 30, 400, .1), g.box(16, 9, 56, 18, 11, 104, 2))
    for z in ribs:
        g.loft([(z - 3, 11, 15.2, 15.6, 2.7), (z - 1.5, 11, 17, 16.6, 2.7), (z + 1.5, 11, 17, 16.6, 2.7), (z + 3, 11, 15.2, 15.6, 2.7)], cover_finish)
        g.cut(g.solids[-1], g.box(0, -9, 0, 60, 34, 400, .1))
    g.box(9, 9, 52, 15, 10, 110, 2, "steel", "bolt")
    for y, z in ((-12, 104), (-14, 88), (-18, -34), (-16, -66), (-12, -112), (-25, -112), (-20, 10)):
        g.pin(y, z, 3, 34.4)
    g.side([(30, 3), (-10, -4), (-62, -8), (-66, -14), (-12, -12), (28, -3)], 3, 2, .8, x=17.9)
    g.side([(66, -28), (60, -28), (56, -52), (62, -54)], 11, 1.5, 1)                    # magazine catch
    g.guard([(56, -33), (55, -58), (34, -63), (-6, -63), (-18, -58), (-20, -28)], 13, 2.6)
    g.trigger(-32, 6, 24, 8, "steel", 8)


def galm():
    g = Gun("galm")                                     # IMI Galil ARM
    g.finish = "parkerized"
    stamped(g, "parkerized")
    # The bolt handle turns up, so that either hand reaches it.
    g.rod([(14, 9, 92), (25, 9, 92), (30, 14, 92), (30, 30, 91)], 3.8, "steel", "bolt")
    hand = g.loft([(116, -8, 21, 22, 3.2), (122, -8, 25, 26, 2.9), (190, -8, 26, 27, 2.7), (264, -7, 23, 23, 2.9), (270, -7, 20, 20, 3.2)], "polymer")
    g.slots(hand, 140, 16, 7, lambda z: [g.box(s * 26.4, -8, z, 5, 32, 6, 2) for s in (-1, 1)])
    g.cut(hand, g.box(0, 26, 190, 60, 16, 300, .1))
    g.loft([(118, 22, 14, 12, 2.6), (122, 22, 16.4, 14, 2.4), (258, 21, 15.4, 13, 2.4), (262, 21, 13, 11, 2.6)], "polymer")
    g.side([(262, -10), (292, -10), (292, 8), (284, 32, 3), (262, 32, 3)], 19, 3, 2)
    g.lathe([(110, 11), (264, 10), (266, 8.4), (396, 8), (398, 8)], bore=3.6)
    # Front sight in a ring, rear aperture at the end of the cover.
    g.side([(350, -10), (376, -10), (374, 26), (354, 26)], 16, 3, 2)
    ring = g.lathe([(355, 10.6), (356, 12), (372, 12), (373, 10.6)], y=36, seg=36)
    g.cut(ring, g.lathe([(300, 9.4), (420, 9.4)], y=36, seg=36))
    g.lathe([(24, 1.9), (37.5, 1.5), (38, 1.2)], axis="y", at=(0, 0, 364), seg=12)
    g.side([(-120, 20), (-82, 22), (-88, 30), (-114, 30)], 19, 2, 1.6)
    r = g.side([(-108, 28), (-96, 28), (-97, 45, 4), (-107, 45, 4)], 13, 3, 1.4)
    g.cut(r, g.lathe([(-140, 2.6), (-60, 2.6)], y=38, seg=20))
    for s in (-1, 1):
        g.side([(-112, 26), (-92, 26), (-95, 44, 3), (-109, 44, 3)], 2.6, 2, .8, x=s * 9.4)
    g.anchor["front"], g.anchor["rear"] = (0, 38, 364), (0, 38, -102)
    fh = g.lathe([(396, 9), (397, 11), (440, 11), (442, 9.6)], bore=5.4, seg=32)
    g.cut(fh, *[g.box(11 * math.sin(k * math.pi / 3), 11 * math.cos(k * math.pi / 3), 422, 4, 6, 26, 1) for k in range(6)])
    # Bipod, folded under the handguard.
    g.side([(300, -9), (322, -9), (320, -22), (302, -22)], 24, 3, 2)
    for s in (-1, 1):
        g.rod([(s * 9, -20, 312), (s * 10, -35, 296), (s * 10, -37, 134)], 4, "parkerized")
    g.grip([(-2, 13.6, 23, 3, 0), (14, 13.4, 19, 2.6, -2), (42, 14.6, 20, 2.5, 0), (78, 15.4, 22, 2.7, -1), (96, 15, 23, 3, -3), (99, 13, 20, 3, -3)], 21, -30, -45, "stipple")
    g.curved_mag(-20, 88, 168, 58, 26, 5, 25, "parkerized", floor_finish="parkerized")
    # Folding tube stock.
    g.side([(-124, 4, 4), (-124, -28, 4), (-146, -26, 4), (-146, 2, 4)], 29, 3, 3)
    g.rod([(0, -6, -138), (0, -4, -318), (0, -8, -330)], 6.6, "parkerized", "stock", 16)
    g.rod([(0, -20, -138), (0, -34, -200), (0, -84, -322)], 6, "parkerized", "stock", 16)
    g.loft([(-262, -5, 11, 11, 2.6), (-256, -5, 13, 13, 2.4), (-190, -5, 13, 13, 2.4), (-184, -5, 11, 11, 2.6)], "polymer", "stock")
    g.loft([(-342, -46, 12.5, 57, 3.2), (-338, -46, 14.5, 59, 3.2), (-324, -46, 15, 58, 3.2), (-320, -46, 13, 56, 3.2)], "rubber", "stock")
    g.mark("GALM  5.56   ARM", -1, 0, -14, 4.8)
    g.anchor.update(back=(0, 0, -147), optic=(0, 27, -10), comb=(0, 9, -224), grip=(0, -72, -60), gripangle=21, gripsize=(14.6, 20), fore=(0, -9, 196), foresize=(26, 27), muzzle=(0, 0, 442), eject=(17, 9, 56), hold="long",
                    handle=(30, 24, 91))
    return g


def valk():
    g = Gun("valk")                                     # FN FAL
    g.finish = "parkerized"
    upper = g.side([(120, 18, 3), (120, -24, 3), (-60, -24), (-124, -14, 3), (-124, 10, 6), (-100, 18, 6)], 31, 3, 2.6)
    g.cut(upper, g.box(16, 3, 54, 12, 16, 76, 3), g.box(-15.5, 6, 66, 5, 6, 96, 2))
    g.box(7, 3, 54, 15, 14, 74, 2, "steel", "bolt")
    # The cocking knob is on the left and stays put when the rifle fires.
    g.rod([(-13, 6, 104), (-22, 6, 104)], 3.4, "steel", "handle")
    g.lathe([(-8, 5), (-6, 6.6), (6, 6.6), (8, 5)], axis="x", at=(-27, 6, 104), finish="polymer", part="handle", seg=20)
    g.side([(56, -4), (56, -34, 3), (30, -37), (-24, -38), (-60, -36), (-112, -26), (-121, -17), (-121, -4)], 28, 4, 2.4)
    g.side([(118, -18), (118, -36, 3), (54, -36, 3), (54, -18)], 32, 3, 2)
    for y, z in ((-14, 108), (-28, 40), (-26, -20), (-24, -84), (-6, -112)):
        g.pin(y, z, 3.4, 33 if y > -20 else 29.4)
    g.side([(-28, -22), (-32, -27), (-54, -25), (-54, -20)], 4, 1.6, 1.2, x=-15)
    g.side([(52, -30), (46, -30), (42, -50), (48, -52)], 12, 1.5, 1.2)
    # Handguard with its rows of vents.
    hand = g.loft([(120, -4, 18, 22, 3), (126, -4, 22, 26, 2.8), (200, -4, 22.6, 26, 2.7), (330, -2, 19, 22, 2.8), (336, -2, 16.4, 19, 3)], "polymer")
    g.slots(hand, 160, 26, 6, lambda z: [g.box(s * 22.6, y, z, 7, 5, 16, 2) for s in (-1, 1) for y in (4, -8)])
    g.lathe([(110, 12), (336, 9.6), (338, 8.6), (470, 8.2), (472, 8.2)], bore=4.2)
    g.lathe([(330, 7), (380, 7), (382, 6)], y=20)                                         # gas tube
    g.side([(352, -9), (384, -9), (384, 14), (378, 28), (356, 28), (350, 12)], 17, 3, 2)
    for s in (-1, 1):
        g.side([(358, 24), (376, 24), (373, 46, 3), (361, 46, 3)], 2.6, 2, .8, x=s * 6.8)
    g.lathe([(26, 1.8), (41.5, 1.5), (42, 1.2)], axis="y", at=(0, 0, 367), seg=12)
    g.side([(-112, 14), (-72, 16), (-76, 24), (-108, 24)], 16, 2, 1.4)
    r = g.side([(-100, 22), (-88, 22), (-89, 48, 4), (-99, 48, 4)], 12, 3, 1.2)
    g.cut(r, g.lathe([(-140, 2.4), (-50, 2.4)], y=42, seg=20))
    g.anchor["front"], g.anchor["rear"] = (0, 42, 367), (0, 42, -94)
    fh = g.lathe([(462, 9.4), (463, 11), (522, 11), (524, 9.6)], bore=5.8, seg=32)
    g.cut(fh, *[g.box(11 * math.sin(a), 11 * math.cos(a), z, 5, 6, 14, 1.6) for a in [k * math.pi / 2.5 for k in range(5)] for z in (482, 504)])
    # Folded carrying handle on the right.
    g.rod([(16, 8, 112), (21, 4, 106), (21, -2, 24), (16, 2, 18)], 3, "blued")
    g.guard([(44, -36), (43, -58), (28, -64), (-2, -64), (-18, -58), (-24, -40)], 11, 3)
    g.trigger(-34, 4, 24, 7, "steel", 7)
    g.grip([(-2, 13.6, 23, 3, 0), (14, 13.4, 19, 2.6, -2), (42, 14.6, 20.4, 2.5, 0), (80, 15.4, 22.6, 2.7, -2), (98, 15, 23, 3, -4), (101, 13, 20, 3, -4)], 22, -35, -46, "stipple")
    g.curved_mag(-22, 86, 128, 60, 25, 4, 8, "parkerized", floor_finish="parkerized")
    st = g.loft([(-120, -4, 13.6, 18, 2.9), (-134, -6, 16.4, 21, 2.7), (-220, -20, 18.6, 33, 2.8), (-352, -40, 19.6, 58, 3)], "polymer", "stock")
    g.loft([(-364, -42, 18, 58, 3.2), (-360, -42, 20, 60.5, 3.2), (-352, -40, 20.4, 59.5, 3.2)], "rubber", "stock")
    g.mark("VALK  7.62 x 51", -1, 10, -10, 5)
    g.mark("OPLOO ARSENAAL", -1, 10, -18, 3.2)
    g.anchor.update(back=(0, 0, -129), optic=(0, 18.5, -20), comb=(0, 10, -230), grip=(0, -76, -62), gripangle=22, gripsize=(14.6, 20.4), fore=(0, -4, 226), foresize=(22, 26), muzzle=(0, 0, 524), eject=(17, 4, 54), hold="long",
                    handle=(-27, 6, 104))
    return g


def eik():
    g = Gun("eik")                                      # M14
    g.finish = "parkerized"
    # One piece of walnut from the butt to the front band. The wrist belongs to the stock, as on the pump gun.
    fore = g.loft([(-96, -22, 17, 19, 3), (-90, -22, 19, 21, 2.8), (40, -24, 20.6, 21, 2.8), (110, -20, 20.6, 20, 2.7), (240, -13, 18, 17, 2.7), (300, -11, 15.6, 14, 2.8), (304, -11, 14, 12.4, 3)], "walnut")
    g.cut(fore, g.box(0, 6, 60, 25, 22, 330, 1), g.box(0, -30, 72, 25, 50, 62, 2))
    g.side([(108, 12, 3), (108, -8), (-92, -8), (-98, 4, 4), (-74, 13, 4)], 27, 3, 2.4)
    g.cut(g.solids[-1], g.box(5, 12, 46, 24, 14, 84, 3))
    g.box(4, 7, 46, 18, 11, 82, 3, "steel", "bolt")
    # Operating rod along the right side, with its handle.
    g.box(16, 1, 80, 5, 8, 96, 1.4, "parkerized", "bolt")
    g.side([(44, 6), (30, 8), (28, -2), (42, -4)], 16, 3, 2, x=24, finish="parkerized", part="bolt")
    guard = g.loft([(112, 9, 14, 12, 2.6), (116, 9, 16, 14, 2.4), (292, 7, 14, 12, 2.4), (296, 7, 12, 10, 2.6)], "polymer")
    g.cut(guard, g.box(0, -5, 200, 60, 18, 300, .1))
    g.slots(guard, 130, 15, 10, lambda z: [g.box(s * 6, 22, z, 4, 10, 8, 1.4) for s in (-1, 1)])
    g.lathe([(100, 12), (300, 9.6), (302, 8.6), (488, 8), (490, 8)], bore=4.2)
    g.lathe([(296, 8.6), (298, 10), (366, 10), (370, 8)], y=-16)                          # gas cylinder
    g.side([(300, -22), (312, -22), (312, 4), (300, 4)], 22, 5, 2)
    g.side([(452, 4), (480, 4), (474, 17), (458, 17)], 11, 2, 1.4)
    g.side([(461, 14), (471, 14), (468.4, 36), (463.6, 36)], 2.6, .5, .4)
    for s in (-1, 1):
        g.side([(458, 14), (474, 14), (478, 36, 2), (466, 34, 2)], 2.4, 2, .8, x=s * 7.4)
    fh = g.lathe([(476, 9), (477, 10.6), (532, 10.6), (534, 9.4)], bore=5.6, seg=32)
    g.cut(fh, *[g.box(11 * math.sin(k * math.pi / 2.5), 11 * math.cos(k * math.pi / 2.5), 508, 3.6, 7, 38, 1.4) for k in range(5)])
    g.side([(-90, 10), (-56, 10), (-60, 24), (-86, 24)], 24, 3, 2)
    r = g.side([(-80, 22), (-68, 22), (-69, 42, 4), (-79, 42, 4)], 13, 3, 1.4)
    g.cut(r, g.lathe([(-120, 2.4), (-40, 2.4)], y=36, seg=20))
    for s in (-1, 1):
        g.lathe([(-4, 7), (-3, 8.4), (3, 8.4), (4, 7)], axis="x", at=(s * 15, 18, -74), seg=20)
    g.anchor["front"], g.anchor["rear"] = (0, 36, 466), (0, 36, -74)
    g.side([(40, -42), (38, -50), (-44, -48), (-46, -40)], 15, 2, 1.4)
    g.guard([(32, -46), (30, -62), (14, -71), (-12, -72), (-32, -67), (-42, -56), (-44, -44)], 12, 3.2)
    g.trigger(-44, -8, 21, 7, "steel", 6)
    g.curved_mag(-34, 72, 84, 56, 23, 3, 4, "parkerized", floor_finish="parkerized")
    g.side([(42, -38), (36, -38), (34, -56), (40, -58)], 11, 1.5, 1.2)
    g.loft([(-88, -22, 16.6, 19, 2.8), (-110, -26, 16, 18.4, 2.6), (-140, -37, 15.6, 20, 2.3), (-166, -47, 16, 23.4, 2.3), (-200, -52, 18, 31, 2.6), (-260, -57, 20, 43, 2.8), (-360, -68, 21, 60, 3), (-388, -72, 21, 65, 3.2)], "walnut", "stock")
    g.loft([(-396, -74, 19, 64, 3.2), (-393, -74, 21, 66, 3.2), (-388, -72, 21.6, 66, 3.2)], "parkerized", "stock")
    g.mark("EIK 14", -1, 10, 2, 4.4)
    g.mark("U.S. RIFLE  7.62", -1, -44, 2, 3.4)
    g.anchor.update(back=(0, 0, -100), optic=(0, 13, 10), comb=(0, -18, -250), grip=(0, -43, -142), gripangle=62, gripsize=(16, 21), fore=(0, -15, 196), foresize=(19.5, 19), muzzle=(0, 0, 534), eject=(12, 12, 46), hold="long",
                    handle=(30, 2, 36))
    return g


def storm():
    g = Gun("storm")                                    # Saiga-12, the S12
    g.finish = "blued"
    stamped(g, ribs=(-100, -20))
    g.rod([(14, 9, 96), (27, 8, 96), (40, 9, 95)], 4.4, "steel", "bolt")
    hand = g.loft([(116, -12, 21, 21, 3.2), (122, -13, 25, 25, 2.9), (190, -12, 26, 25, 2.7), (276, -9, 23, 21, 2.9), (282, -9, 20, 18, 3.2)], "polymer")
    g.slots(hand, 146, 14, 9, lambda z: [g.turn(g.box(s * 26.4, -14, z, 5, 26, 5, 1.6), 16, (0, -14, z)) for s in (-1, 1)])
    g.cut(hand, g.box(0, 18, 200, 60, 18, 300, .1))
    g.lathe([(108, 15), (112, 16), (270, 14), (272, 13), (462, 12.6), (464, 12.6)], bore=9.2, seg=36)
    g.lathe([(118, 8), (300, 8)], y=24)
    g.side([(284, -14), (314, -14), (314, 10), (304, 35, 3), (284, 35, 3)], 22, 3, 2)
    m = g.lathe([(440, 14.6), (442, 16.4), (500, 16.4), (503, 14.6)], bore=10, seg=36)
    g.slots(m, 456, 12, 4, lambda z: [g.box(s * 17, 0, z, 10, 16, 6, 2) for s in (-1, 1)])
    g.rail(-116, 112, 30, "parkerized")
    for z in (-100, 96):
        g.side([(z - 10, 22), (z + 10, 22), (z + 8, 29), (z - 8, 29)], 24, 1.6, 1.2)
    r = g.box(0, 37, -84, 18, 13, 9, 1.2)
    g.cut(r, g.box(0, 44, -84, 4, 9, 30, .1))
    g.side([(424, 8), (440, 8), (437, 24), (427, 24)], 12, 2, 1.4)
    g.side([(428, 20), (436, 20), (434.4, 42), (430.6, 42)], 3.4, .6, .4)
    g.anchor["front"], g.anchor["rear"] = (0, 42, 432), (0, 42, -84)
    g.grip([(-2, 15, 25, 3, 1), (16, 14.6, 20, 2.6, -2), (44, 16, 21.4, 2.5, 0), (80, 16.6, 24, 2.7, -2), (100, 16, 24, 3, -4), (103, 14, 21, 3, -4)], 20, -30, -46, "stipple")
    g.curved_mag(-20, 88, 172, 66, 34, 5, 13, "polymer", floor_finish="polymer")
    st = g.loft([(-126, -9, 15.6, 19, 3), (-146, -11, 17.6, 21, 2.9), (-240, -22, 19, 33, 2.9), (-346, -38, 20, 56, 3.1)], "polymer", "stock")
    g.cut(st, *[g.side([(-176, -10), (-312, -14), (-312, -48), (-186, -26)], 6, 6, .8, x=s * 20.6) for s in (-1, 1)])
    g.loft([(-360, -39, 18, 56, 3.2), (-356, -39, 20, 58.4, 3.2), (-346, -38, 20.6, 57.4, 3.2)], "rubber", "stock")
    g.mark("STORM 12", -1, 0, -14, 6, colour=(150, 150, 145))
    g.anchor.update(back=(0, 0, -131), optic=(0, 30, 20), comb=(0, 10, -232), grip=(0, -74, -62), gripangle=20, gripsize=(15.8, 21.4), fore=(0, -13, 204), foresize=(25.4, 24.4), muzzle=(0, 0, 503), eject=(17, 9, 56), hold="long",
                    handle=(38, 9, 95))
    return g


def hamer():
    g = Gun("hamer")                                    # HAMR automatic rifle
    g.finish = "tan"
    upper = g.side([(262, 26, 3), (262, -4, 4), (130, -14), (-128, -14, 3), (-134, 6, 5), (-134, 26, 3)], 38, 4, 3)
    g.cut(upper, g.box(19, 4, 56, 12, 18, 74, 3))
    g.box(9, 4, 56, 17, 15, 72, 2, "steel", "bolt")
    for s in (-1, 1):
        g.slots(upper, 160, 17, 6, lambda z: g.box(s * 19.6, 12, z, 7, 8, 11, 2.4))
        g.side([(122, 20), (-124, 20), (-124, 16), (122, 16)], 2, 1, .8, x=s * 19)
    g.side([(120, 0), (120, -44, 4), (52, -44, 4), (42, -36), (-28, -38), (-66, -36), (-110, -28), (-126, -16), (-126, 0)], 33, 4, 2.8)
    for y, z in ((-20, 108), (-24, 34), (-24, -28), (-22, -96)):
        g.pin(y, z, 3.6, 34.6)
    g.side([(-26, -20), (-30, -25), (-52, -24), (-52, -19)], 4, 1.6, 1.2, x=-17.4, finish="polymer")
    g.rail(-128, 260, 32, "parkerized")
    # Heavy barrel in its cooling jacket, handguard below.
    g.lathe([(250, 14), (268, 14), (270, 12.4), (470, 11.4), (472, 11.4)], bore=4.2, finish="parkerized", seg=36)
    for k in range(10):
        z = 278 + k * 9
        g.lathe([(z, 15), (z + .8, 16), (z + 4, 16), (z + 4.8, 15)], finish="parkerized", seg=36)
    m = g.lathe([(466, 13), (468, 14.4), (512, 14.4), (515, 13)], bore=6, finish="parkerized", seg=32)
    g.cut(m, *[g.box(14.5 * math.sin(k * math.pi / 3), 14.5 * math.cos(k * math.pi / 3), 492, 5, 7, 28, 2) for k in range(6)])
    fore = g.loft([(126, -18, 19, 17, 3.2), (132, -18, 22.6, 21, 3), (250, -16, 22.6, 20, 3), (264, -15, 19, 16, 3.2)])
    g.slots(fore, 150, 11, 9, lambda z: g.box(0, -39, z, 30, 6, 4.6, .8))
    g.lathe([(262, 8), (372, 8), (374, 7)], y=-18, finish="parkerized")
    g.side([(364, -27), (392, -27), (392, 6), (368, 8)], 21, 4, 2.4, finish="parkerized")
    for z in (236, -108):
        g.box(0, 35, z, 23, 9, 17, 1.6, "parkerized")
    for s in (-1, 1):
        g.side([(228, 36), (244, 36), (241, 60, 3), (231, 60, 3)], 2.8, 2, .9, x=s * 8.4, finish="parkerized")
    g.lathe([(36, 1.9), (55.4, 1.6), (56, 1.2)], axis="y", at=(0, 0, 236), seg=12, finish="parkerized")
    r = g.lathe([(-114, 9.4), (-113, 10.8), (-103, 10.8), (-102, 9.4)], y=52, seg=32, finish="parkerized")
    g.cut(r, g.lathe([(-140, 4), (-80, 4)], y=55.4, seg=24))
    g.anchor["front"], g.anchor["rear"] = (0, 56, 236), (0, 56, -108)
    g.guard([(44, -36), (44, -58), (30, -66), (0, -67), (-16, -60), (-24, -38)], 14, 3.8)
    g.trigger(-34, 6, 25, 8, "steel", 8)
    g.grip([(-2, 15, 25, 3, 1), (16, 14.6, 20.6, 2.6, -2), (46, 16, 22, 2.5, 0), (84, 16.6, 24.4, 2.7, -2), (104, 16, 24, 3, -4), (107, 14, 21, 3, -4)], 19, -34, -47, "tanstipple")
    # Twin drum magazine.
    g.side([(114, -30), (114, -74), (58, -74), (58, -30)], 25, 4, 2, finish="polymer", part="mag")
    g.loft([(52, -106, 52, 34, 2.2), (56, -106, 57, 39, 2.2), (116, -106, 57, 39, 2.2), (120, -106, 52, 34, 2.2)], "polymer", "mag", seg=48)
    for s in (-1, 1):
        for z in (51, 121):
            g.lathe([(-2, 25), (0, 27), (2, 25)], x=s * 28, y=-106, at=(0, 0, z), seg=36, finish="polymer", part="mag")
            g.lathe([(-3, 7), (0, 9), (3, 7)], x=s * 28, y=-106, at=(0, 0, z), seg=20, finish="steel", part="mag")
    g.anchor.update(magtop=(0, -34, 86), maghold=(0, -108, 86), magend=(0, -145, 86), magdir=(0, -1000, 0))
    # Cocking handle on the left.
    g.rod([(-16, 15, 128), (-26, 15, 128)], 4, "steel", "handle")
    g.lathe([(-8, 5.4), (-6, 7), (6, 7), (8, 5.4)], axis="x", at=(-32, 15, 128), finish="polymer", part="handle", seg=20)
    st = g.side([(-130, 22, 4), (-130, -20, 4), (-196, -34), (-318, -92, 8), (-344, -92, 5), (-344, 22, 6)], 36, 6, 4, part="stock")
    g.cut(st, g.side([(-206, 2), (-318, 2), (-318, -68), (-216, -26)], 80, 8, .2))
    g.loft([(-360, -35, 17, 56, 3.2), (-355, -35, 19.4, 59, 3.2), (-343, -35, 20, 58, 3.4)], "rubber", "stock")
    g.mark("HAMER 5.56", -1, -40, 4, 8, colour=(40, 36, 30))
    g.anchor.update(back=(0, 0, -135), optic=(0, 32, 40), comb=(0, 22, -232), grip=(0, -78, -62), gripangle=19, gripsize=(15.8, 22), fore=(0, -18, 200), foresize=(22.6, 21), muzzle=(0, 0, 515), eject=(20, 4, 56), hold="long",
                    handle=(-32, 15, 128))
    return g


def kanon():
    g = Gun("kanon")                                    # Barrett M82A1
    g.finish = "parkerized"
    upper = g.side([(330, 28, 5), (330, -22, 5), (-196, -22, 4), (-204, -6, 5), (-204, 28, 5)], 52, 5, 4)
    g.cut(upper, g.box(27, 4, 26, 14, 24, 124, 4))
    g.box(14, 4, 26, 22, 21, 122, 2, "steel", "bolt")
    for s in (-1, 1):
        # Round lightening holes along the shroud.
        g.slots(upper, 146, 30, 6, lambda z: g.lathe([(-9, 8), (9, 8)], axis="x", at=(s * 27, 4, z), seg=24))
        for z in (-180, -120, -60, 112, 316):
            g.pin(-14, z, 3.6, 3, x=s * 26)
    g.rod([(20, 4, 78), (34, 4, 78), (46, 6, 77)], 5, "steel", "bolt")
    g.side([(150, -20), (150, -44, 5), (46, -44, 5), (34, -40), (-20, -42), (-84, -40), (-204, -40, 6), (-204, -20)], 44, 5, 3.4)
    g.lathe([(316, 20), (338, 20), (340, 16.4), (600, 14.6), (602, 14.6)], bore=6.6, seg=40)
    for k in range(6):
        a = k * math.pi / 3
        g.box(15.2 * math.cos(a), 15.2 * math.sin(a), 460, 2.4, 2.4, 190, .8)
    # The arrowhead brake.
    brake = g.along([(-20, -15), (20, -15), (20, 15), (-20, 15)], 596, 690, 5)
    g.cut(brake, g.lathe([(560, 8), (720, 8)], seg=28), *[g.turn(g.box(s * 26, 0, z, 34, 20, 20, 3), s * -32, (s * 20, 0, z), "Y") for s in (-1, 1) for z in (626, 662)])
    g.lathe([(590, 16), (592, 18), (604, 18), (606, 16)], seg=36)
    g.rail(-150, 200, 34)
    # Telescopic sight.
    y = 80
    tube = g.lathe([(-150, 20), (-148, 21.6), (-114, 21.6), (-108, 19), (-70, 17), (-64, 17), (104, 17), (144, 26.4), (148, 27.4), (196, 27.4), (198, 26)], y=y, finish="anodised", seg=48)
    g.cut(tube, g.lathe([(-220, 14.6), (96, 14.6), (140, 23.6), (300, 23.6)], y=y, seg=48))
    for z, r in ((-138, 14.8), (184, 23.8)):
        g.lathe([(z - 1.2, r - 3), (z - .8, r), (z + .8, r), (z + 1.2, r - 3)], y=y, finish="glass", part="lens", seg=40)
    g.lathe([(0, 13), (2, 14.6), (17, 14.6), (19, 13)], axis="y", at=(0, y + 15, 20), finish="anodised", seg=32)
    g.lathe([(0, 13), (2, 14.4), (14, 14.4), (16, 13)], axis="x", at=(15, y, 20), finish="anodised", seg=32)
    g.side([(-2, y - 14), (42, y - 14), (42, y + 14), (-2, y + 14)], 36, 9, 4, finish="anodised")
    g.cut(g.solids[-1], g.lathe([(-100, 14.7), (200, 14.7)], y=y, seg=40))
    for z in (-48, 78):
        ring = g.lathe([(z - 11, 20), (z - 10, 21), (z + 10, 21), (z + 11, 20)], y=y, seg=40)
        g.cut(ring, g.lathe([(-220, 16.6), (300, 16.6)], y=y, seg=40))
        g.side([(z - 11, 30), (z + 11, 30), (z + 11, y - 17), (z - 11, y - 17)], 26, 3, 1.6)
        for s in (-1, 1):
            g.box(s * 21, y, z, 6, 12, 20, 1.4)
    g.anchor["front"], g.anchor["rear"] = (0, y, 184), (0, y, -138)
    g.guard([(38, -40), (40, -62), (26, -71), (0, -72), (-16, -66), (-24, -44)], 15, 4.4)
    g.trigger(-40, 6, 24, 8, "steel", 8)
    g.grip([(-2, 16, 26, 3, 1), (18, 15.4, 21.4, 2.6, -2), (48, 16.4, 23, 2.5, 1), (86, 17, 25.6, 2.7, -2), (108, 16.4, 25, 3, -4), (111, 14.4, 22, 3, -4)], 17, -40, -46, "stipple")
    g.curved_mag(-34, 98, 112, 84, 32, 3, 0, "parkerized", floor_finish="parkerized")
    # Butt: the receiver runs through to a thick rubber pad, with the rear hand rest below.
    g.side([(-200, 24, 4), (-200, -38, 4), (-300, -42, 5), (-300, 24, 5)], 46, 5, 4, part="stock")
    g.side([(-214, -36), (-222, -78, 8), (-248, -78, 8), (-262, -36)], 26, 5, 3, finish="polymer", part="stock")
    g.loft([(-324, -14, 21, 48, 3.4), (-319, -14, 24, 52, 3.4), (-298, -12, 24.6, 47, 3.8)], "rubber", "stock")
    g.loft([(-296, 28, 17, 8, 2.8), (-290, 29, 20, 10, 2.6), (-214, 29, 20, 10, 2.6), (-208, 28, 17, 8, 2.8)], "rubber", "stock")
    # Bipod, folded back along the shroud.
    g.side([(300, -20), (328, -20), (326, -38), (302, -38)], 44, 4, 2.4)
    for s in (-1, 1):
        g.rod([(s * 19, -32, 314), (s * 22, -36, 296), (s * 22, -36, 190)], 5.4, "parkerized")
        g.lathe([(176, 6), (178, 8.4), (192, 8.4), (194, 6)], x=s * 22, y=-36, finish="rubber", seg=20)
    g.loft([(154, -26, 21, 14, 3), (160, -27, 25, 18, 2.8), (270, -26, 25, 17, 2.8), (278, -24, 21, 13, 3)], "polymer")
    g.mark("KANON .50", -1, -90, 6, 12, colour=(150, 150, 145))
    g.mark("OPLOO ARSENAAL  No 82", -1, -90, -8, 5)
    g.anchor.update(back=(0, 0, -205), optic=(0, 34, 160), comb=(0, 38, -252), grip=(0, -84, -58), gripangle=17, gripsize=(16.4, 23), fore=(0, -18, 214), foresize=(26, 27), muzzle=(0, 0, 690), eject=(27, 5, 26), hold="long",
                    handle=(44, 6, 77))
    return g
