"""The Ray Gun: an own design in the style of a fifties toy blaster, crimson and steel with a green glow. Millimetres."""
import math
from shapes import Gun, rounded

BACK = 6             # height of the gauge at the back


def straal():
    g = Gun("straal")
    g.finish = "crimson"
    # A pressed steel bulb that runs out into the barrel, with a rolled band before and behind the belly.
    shell = [(-72, 9.5), (-67, 13), (-56, 17.6), (-38, 22.6), (-14, 25), (6, 24.4), (26, 21.8), (44, 18), (58, 14.6), (64, 13.6)]
    g.lathe(shell, y=2, seg=64)
    for z, r in ((-40, 22), (17, 23.2)):
        g.lathe([(z - 2.2, r - 1.6), (z - 1.4, r + .8), (z + 1.4, r + .8), (z + 2.2, r - 1.6)], y=2, seg=64, finish="steel")
    for s in (-1, 1):
        # Slanted slots with the charge behind them, each in a steel bezel.
        for k in range(3):
            z = 27 + 8.6 * k
            x = 22.2 - 1.9 * k
            for w, h, d, finish, part, out in ((3.4, 14 - 1.4 * k, 6, "steel", "body", 0), (3.4, 11 - 1.4 * k, 3.2, None, "charge", .7)):
                slot = g.box(s * (x + out - 1.2), 4, z, w, h, d, .8, finish=finish, part=part)
                g.turn(slot, 24, (0, 4, z))
                g.turn(slot, -s * 13, (s * x, 4, z), "Y")
        g.pin(-6, 50, 2.2, 3, x=s * 13.6)
        g.pin(-2, -57, 2.2, 3, x=s * 16)

    # Left: a dial in volts and the switch beside it. Right: the charge knob.
    g.lathe([(0, 11.4), (5, 11.4), (6.6, 10.2), (6.6, 9), (5.6, 8.6)], axis="x", at=(-29, 4, -12), seg=36, finish="steel")
    g.lathe([(0, 8.7), (.8, 8.7)], axis="x", at=(-28.7, 4, -12), seg=36, finish="white")
    g.lathe([(0, 1.5), (1.4, 1.5), (1.8, .9)], axis="x", at=(-29.9, 4, -12), seg=14, finish="blued")
    g.turn(g.box(-29.7, 7.2, -12, .7, 7.4, 1.1, .2, finish="red"), 38, (-29.7, 4, -12))
    for k in range(7):
        a = math.radians(-120 + 40 * k)
        g.box(-29.1, 4 + 7 * math.cos(a), -12 + 7 * math.sin(a), .7, 1.1, 1.1, .1, finish="blued")
    g.lathe([(0, 4), (3, 4), (4, 3.2)], axis="x", at=(-26, 4, 7), seg=6, finish="steel")
    g.rod([(-26, 4, 7), (-31.4, 7.4, 7)], 1.3, finish="steel")
    g.lathe([(0, 9), (3, 9), (4, 8), (8, 7.4), (9, 6.4)], axis="x", at=(22.4, 4, -25), seg=12, finish="rubber")
    g.lathe([(0, 3), (9.6, 3)], axis="x", at=(22.4, 4, -25), seg=16, finish="steel")

    # The back: a toothed collar round a lit gauge that faces the shooter, above the web of the hand.
    g.lathe([(-77, 9.6), (-76, 11.4), (-69, 11.4), (-66, 9)], y=BACK, seg=40, finish="steel")
    for k in range(12):
        tooth = g.box(0, BACK + 11.6, -72.4, 3.4, 3.8, 5.2, .6, finish="steel")
        g.turn(tooth, 30 * k + 15, (0, BACK, 0), "Z")
    g.lathe([(-76, 8.4), (-78.6, 8.8), (-80.4, 9.4), (-80.8, 10), (-80.4, 10.6), (-79, 11), (-75, 11)], y=BACK, seg=40, finish="blued")
    g.lathe([(-78.4, 9), (-75, 9)], y=BACK, seg=40, part="charge")
    for k in range(7):
        g.turn(g.box(0, BACK + 7.2, -78.6, 1, 2.2, .8, .1, finish="blued"), -120 + 40 * k, (0, BACK, 0), "Z")
    g.turn(g.box(0, BACK + 2.8, -79, 1.2, 7.4, .8, .2, finish="blued"), 34, (0, BACK, 0), "Z")
    g.lathe([(-80.4, 1), (-79.8, 1.7), (-78.4, 1.7)], y=BACK, seg=16, finish="steel")

    # Three plates on the back carry off the heat, over a strip of the charge.
    g.box(0, 26, -34, 5, 5, 34, .8, part="charge")
    for k in range(3):
        z = -46 + 12 * k
        plate = g.side([(z - 3, 18), (z + 3, 18), (z + 3, 30.6), (z - 3, 30.6)], 17, 1, .8, finish="steel")
        g.cut(plate, g.box(0, 31.5, z, 6.4, 5, 20, .1))

    # The barrel: a glowing core that shows between three cooling discs, on four rods, with a flared nozzle.
    g.lathe([(60, 14), (61, 16.6), (66, 16.6), (68, 14.6), (69, 10)], seg=44, finish="steel")
    g.lathe([(64, 9.4), (70, 9.8), (122, 7.6), (128, 6)], seg=32, part="charge")
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        x, y = math.cos(a), math.sin(a)
        g.rod([(x * 12.2, y * 12.2, 64), (x * 9.8, y * 9.8, 132)], 1.2, finish="steel")
    for z, r in ((84, 21.5), (99, 18.6), (113, 15.8)):
        g.lathe([(z - 4.4, 10.6), (z - 4, 11.6), (z - 1.7, 12.4), (z - 1.3, r - .8), (z - .7, r), (z + .7, r), (z + 1.3, r - .8), (z + 1.7, 12.4), (z + 4, 11.6), (z + 4.4, 10.6)],
                seg=48, finish="steel", part="slide")
    g.lathe([(125, 8), (127, 11), (131, 11.4), (134, 10.4), (141, 12), (149, 16), (152.6, 18.4), (153.6, 18.4), (152.6, 16.4), (147, 11.6), (140, 7.4), (136, 6)], seg=48)
    g.lathe([(151.4, 17.4), (151.8, 19.2), (154, 19.4), (155, 18.4), (154.4, 16.8), (152.4, 16.4)], seg=48, finish="steel")
    g.lathe([(136, 3), (146, 3), (149, 4.4), (153, 5.4), (157, 4.8), (160, 2.2)], seg=24, part="charge")
    # A cable from the bulb to the nozzle, under the discs.
    cable = [(0, -10 - 16 * math.sin(math.pi * k / 24) ** .6, 50 + 81 * k / 24) for k in range(25)]
    g.rod(cable, 2.1, finish="copper", seg=14)

    # Sights: a fin with a bead in front, a notch behind.
    g.side([(30, 20), (38, 36.2), (41, 36.2), (47, 17)], 2.6, .8, .5, finish="steel")
    g.lathe([(35.4, .6), (36, 2), (38.6, 2.4), (41.2, 2), (41.8, .6)], y=35.6, seg=20, finish="red")
    rear = g.side([(-68, 14), (-66, 36), (-60, 36), (-55, 18)], 14, 1.4, .9, finish="steel")
    g.cut(rear, g.box(0, 36, -62, 5.6, 9, 30, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 35.6, 38.6), (0, 35.6, -62)

    # Frame, guard and grip follow the hand, like the other sidearms.
    g.side([(50, -10), (46, -23, 5), (12, -25), (-12, -25), (-20, -32), (-43, -108, 4), (-92, -108, 4), (-72, -40), (-84, -23, 3), (-82, -14, 3), (-62, -6)],
           20, 3, 1.6)
    g.guard([(44, -21), (46, -33), (36, -45), (10, -50), (-10, -48), (-20, -39), (-24, -31)], 9.5, 3.2, finish="steel")
    for s in (-1, 1):
        g.side([(-24, -34), (-60, -34), (-70, -46), (-88, -104), (-47, -104)], 6.4, 7, 2.4, x=s * 11.6, finish="rubber")
        for k in range(8):
            y = -47 - 6.6 * k
            z = -30 - (-34 - y) * .315
            g.side([(z, y), (z - 34, y), (z - 34.9, y - 3), (z - .9, y - 3)], 1.8, .8, .6, x=s * 15, finish="rubber")
        g.pin(-40, -46, 3, 3, x=s * 14.4)
    g.trigger(-22, -2, 21, 8, "steel", 5)

    # The power cell: a steel box with two glowing bars, in from below.
    g.curved_mag(-32, -46, 80, 30, 12, -17.5, 0, "steel", ribs=False)
    d = (math.sin(math.radians(-17.5)), -math.cos(math.radians(17.5)))
    top, end = (-46 + d[0] * 12, -32 + d[1] * 12), (-46 + d[0] * 62, -32 + d[1] * 62)
    for off in (-7, 7):
        g.sweep([(top[0] + off * d[1] * -1, top[1] + off * d[0]), (end[0] + off * d[1] * -1, end[1] + off * d[0])],
                rounded(14.4, 6.4, 1.6, steps=3), part="chargecell")
    g.mark("OPLOO", 1, 1, 7, 5.2, colour=(214, 212, 198))
    g.mark("STRAALWERK", 1, 1, .6, 2.4, colour=(214, 212, 198))
    g.mark("NIET OP MENSEN RICHTEN", -1, 19, -20.6, 1.9, colour=(214, 212, 198))
    g.anchor.update(back=(0, 0, -82), optic=(0, 27, -8), grip=(0, -58, -50), gripangle=17.5, gripsize=(15.5, 25), muzzle=(0, 0, 160), eject=(11, 8, 40), hold="pistol", thumb=(-22, -27, -16))
    return g
