"""The Ray Gun: an own design, somewhere between a radio valve and a kermis prize. Millimetres."""
import math
from shapes import Gun, rounded


def straal():
    g = Gun("straal")
    g.finish = "enamel"
    # Pressed steel shell, two halves with a bead along the seam.
    shell = [(-76, 7), (-74, 9.5), (-60, 12.5), (-42, 16), (-18, 20), (8, 22.5), (34, 22.5), (54, 19.5), (64, 16), (66, 14)]
    g.lathe(shell, y=1, seg=56)
    for z, r in ((-46, 16.4), (-6, 22.2), (44, 22.2)):
        g.lathe([(z - 2.4, r - 1.4), (z - 1.6, r + .7), (z + 1.6, r + .7), (z + 2.4, r - 1.4)], y=1, seg=56, finish="brass")
    for s in (-1, 1):
        # Cooling louvres, a valve window and its bezel.
        for k in range(4):
            g.turn(g.box(s * 17.6, 11.6, 6 + 8 * k, 1.8, 7, 3.4, .5, finish="steel"), s * 35, (s * 17.6, 11.6, 6 + 8 * k), "Z")
        g.pin(-3, 53, 2.2, 3, x=s * 19.4)
        g.pin(-3, -57, 2.2, 3, x=s * 13)
    # Pressure gauge on the left, charge knob on the right.
    g.lathe([(0, 12.6), (4, 12.6), (5.6, 11.4), (5.6, 10), (4.6, 9.6)], axis="x", at=(-25.5, 2, 21), seg=36, finish="brass")
    g.lathe([(0, 9.7), (.8, 9.7)], axis="x", at=(-25.2, 2, 21), seg=36, finish="white")
    g.lathe([(0, 1.6), (1.4, 1.6), (1.8, 1)], axis="x", at=(-26.4, 2, 21), seg=14, finish="brass")
    needle = g.box(-26.2, 5.4, 21, .7, 8, 1.1, .2, finish="red")
    g.turn(needle, 38, (-26.2, 2, 21))
    for k in range(7):
        a = math.radians(-120 + 40 * k)
        g.box(-25.6, 2 + 7.9 * math.cos(a), 21 + 7.9 * math.sin(a), .7, 1.2, 1.2, .1, finish="blued")
    g.lathe([(0, 9), (3, 9), (4, 8), (8, 7.4), (9, 6.4)], axis="x", at=(20.5, 2, 21), seg=12, finish="rubber")
    g.lathe([(0, 3), (9.6, 3)], axis="x", at=(20.5, 2, 21), seg=16, finish="brass")
    # Rear cap round a pilot lamp, the one part of the charge that the shooter always sees.
    g.lathe([(-79, 5.2), (-81, 6), (-81, 7.2), (-77, 8), (-76, 9.6), (-72, 10.4), (-69, 9)], y=1, seg=32, finish="brass")
    g.lathe([(-88, 1.2), (-87, 3.4), (-84.5, 5), (-78, 5.2)], y=1, seg=24, part="charge")

    # The emitter: a glowing valve in a cage of rods and copper coils, and a dish at the end.
    g.lathe([(62, 13), (64, 17.6), (72, 17.6), (75, 15.6), (77, 15.6)], y=0, seg=40, finish="brass")
    g.lathe([(74, 6), (77, 9.4), (84, 10.4), (108, 9.4), (122, 7), (128, 4.6)], seg=32, part="charge")
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        x, y = math.cos(a), math.sin(a)
        g.rod([(x * 13.4, y * 13.4, 72), (x * 13.4, y * 13.4, 104), (x * 10.4, y * 10.4, 129)], 1.35, finish="steel")
    for z, r in ((86, 14.2), (96, 14.2), (106, 13.8)):
        ring = [(math.cos(2 * math.pi * i / 40) * r, math.sin(2 * math.pi * i / 40) * r, z) for i in range(41)]
        g.rod(ring, 2.5, finish="copper", part="slide", seg=12)
    dish = g.lathe([(124, 6.4), (126, 9), (130, 12), (134, 12.4), (140, 15.5), (145, 18.6), (146.4, 18.6), (145.6, 16.6), (139, 10.4), (135, 6.4), (131, 5)], seg=44, finish="brass")
    g.lathe([(131, 3.4), (142, 3.4), (145, 4.6), (149, 5.2), (152, 4.6), (154, 2.4)], seg=24, part="charge")

    # Sight spine.
    spine = g.side([(-58, 12), (-52, 22), (-30, 26.5), (40, 26.5), (56, 20), (60, 14)], 7, 3, 1.2, finish="brass")
    front = g.side([(38, 25), (50, 23), (47, 33.4), (43.6, 33.4)], 3, .6, .4, finish="brass")
    g.lathe([(0, 1.9), (1, 1.9)], y=31.2, x=0, at=(0, 0, 42.6), seg=16, finish="white")
    rear = g.box(0, 28.6, -36, 16, 10, 7, 1, finish="brass")
    g.cut(rear, g.box(0, 34, -36, 3.8, 9, 20, .1))
    g.anchor["front"], g.anchor["rear"] = (0, 33.4, 45), (0, 33.4, -36)

    # Frame, guard and grip follow the hand, like the other sidearms.
    frame = g.side([(46, -12), (44, -23, 4), (12, -24), (-12, -24), (-20, -32), (-43, -108, 4), (-92, -108, 4), (-72, -40), (-84, -23, 3), (-84, -13, 3), (-62, -6)],
                   20, 3, 1.6, finish="blued")
    g.guard([(32, -22), (36, -34), (28, -46), (8, -50), (-10, -48), (-20, -39), (-24, -31)], 9.5, 3, finish="brass")
    for s in (-1, 1):
        g.side([(-24, -34), (-60, -34), (-70, -46), (-88, -104), (-47, -104)], 7, 7, 2.6, x=s * 11.8, finish="walnut")
        g.pin(-46, -40, 3, 3, "brass", x=s * 15)
        g.pin(-94, -62, 3, 3, "brass", x=s * 15)
    g.trigger(-22, -2, 21, 8, "brass", 5)

    # The power cell: a brass box with two glowing bars, in from below.
    g.curved_mag(-32, -46, 80, 30, 12, -17.5, 0, "brass", ribs=False)
    d = (math.sin(math.radians(-17.5)), -math.cos(math.radians(17.5)))
    top, end = (-46 + d[0] * 12, -32 + d[1] * 12), (-46 + d[0] * 62, -32 + d[1] * 62)
    for off in (-7, 7):
        g.sweep([(top[0] + off * d[1] * -1, top[1] + off * d[0]), (end[0] + off * d[1] * -1, end[1] + off * d[0])],
                rounded(14.4, 6.4, 1.6, steps=3), part="chargecell")
    g.mark("OPLOO", 1, -30, 4, 6, colour=(214, 190, 120))
    g.mark("STRAALWERK", 1, -28, -3, 2.8, colour=(214, 190, 120))
    g.mark("NIET OP MENSEN RICHTEN", -1, 24, -18.2, 2.0, colour=(214, 212, 198))
    g.anchor.update(back=(0, 0, -88), optic=(0, 26.5, -8), grip=(0, -58, -50), gripangle=17.5, gripsize=(15.5, 25), muzzle=(0, 0, 154), eject=(11, 8, 40), hold="pistol", thumb=(-22, -27, -16))
    return g
