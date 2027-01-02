"""The Klap v/d molenwiek: a miller's staff with the cap and sails of the Oploo mill on top. Millimetres."""
import math
import bmesh
from shapes import Gun, fillet

SHAFT = -27         # height of the staff below the axle of the sails
AXLE = 352          # where the sails turn


# The mill cap from behind: upright boards below, then the roof drawn in to a ridge.
CAP = fillet([(-27, -27), (27, -27), (34, -12), (34, 4), (27, 20), (11, 33), (3, 41), (-3, 41), (-11, 33), (-27, 20), (-34, 4), (-34, -12)], 6, 3)


def cap(g, rows, finish, part=None):
    """The outline of the cap joined along z: rows of (z, scale)."""
    bm = bmesh.new()
    g._skin(bm, [[bm.verts.new((x * k, y * k + 2, z)) for x, y in CAP] for z, k in rows])
    return g._add(bm, finish, part)


def sails(g):
    """Four sails, resting crosswise, so that the shooter looks through the gap between the upper two."""
    def turned(ob, degrees):
        return g.turn(ob, degrees, (0, 0, AXLE), "Z")
    for k in range(4):
        a = 45 + 90 * k
        # The stock runs from the axle to the tip, the lattice sits on one side of it.
        turned(g.box(0, 66, AXLE, 6.4, 124, 6, 1, finish="oldwood", part="sails"), a)
        turned(g.box(0, 124, AXLE, 6.8, 9, 6.4, .8, finish="white", part="sails"), a)
        turned(g.box(15.5, 81, AXLE + 1.5, 3, 84, 3, .6, finish="oldwood", part="sails"), a)
        turned(g.box(24, 81, AXLE + 2.4, 2.4, 84, 2.6, .5, finish="oldwood", part="sails"), a)
        for i in range(7):
            turned(g.box(11.5, 41 + 13.4 * i, AXLE + 1.6, 28, 2.4, 2.4, .4, finish="oldwood", part="sails"), a)
        # Red canvas, rolled halfway up the lattice, and a leading board.
        turned(g.box(14, 64, AXLE + 3.8, 21, 50, 1.4, .4, finish="red", part="sails"), a)
        turned(g.lathe([(38, 1.6), (39, 2.6), (89, 2.6), (90, 1.6)], axis="y", at=(25.6, 0, AXLE + 3.8), seg=12, finish="red", part="sails"), a)
        turned(g.box(-5.4, 80, AXLE, 4.6, 80, 2.2, .5, finish="enamel", part="sails"), a)
        # The wind lights up along the stock.
        turned(g.box(0, 77, AXLE - 3.6, 2.2, 74, 1.4, .4, part="chargewindsails"), a)
    g.lathe([(AXLE - 9, 9), (AXLE - 7, 11.4), (AXLE + 7, 11.4), (AXLE + 11, 9), (AXLE + 13, 5)], seg=28, finish="blued", part="sails")
    g.lathe([(AXLE + 11, 5.4), (AXLE + 17, 5), (AXLE + 21, 2.4)], seg=20, finish="brass", part="sails")


def wiek():
    g = Gun("wiek")
    g.finish = "walnut"
    # The staff: turned oak, a little irregular, with brass rings. The end leaves the view when aiming.
    g.lathe([(-176, 13), (-174, 14.4), (-60, 15), (60, 15.4), (196, 15.8), (200, 14.6)], y=SHAFT, seg=32)
    g.lathe([(-470, 12), (-466, 13.4), (-300, 14.2), (-180, 14.4), (-177, 13)], y=SHAFT, seg=32, part="stock")
    g.lathe([(-492, 7), (-488, 11), (-468, 15.4), (-452, 15.8), (-450, 14)], y=SHAFT, seg=32, finish="brass", part="stock")
    for z in (-56, -44, 40, 104, 198):
        g.lathe([(z - 4, 14.6), (z - 3, 17.4), (z + 3, 17.4), (z + 4, 14.6)], y=SHAFT, seg=32, finish="brass")
    # Leather under both hands.
    for z0, n in ((-162, 12), (118, 9)):
        for k in range(n):
            z = z0 + 8.4 * k
            g.lathe([(z, 15.2), (z + 1.4, 17), (z + 6.8, 17), (z + 8.2, 15.2)], y=SHAFT, seg=28, finish="leather")

    # Trigger and guard, hung from a brass plate under the staff.
    g.side([(-34, -39), (-34, -44), (42, -44), (42, -39)], 14, .8, .6, finish="brass")
    g.guard([(38, -43), (36, -56), (24, -66), (4, -68), (-14, -62), (-24, -52), (-30, -43)], 9, 3, finish="brass")
    g.trigger(-42, 0, 19, 7, "steel", 4)

    # The wind barrel: a brass bellows bottle in a cradle ahead of the guard. It holds the next gusts.
    g.side([(52, -36), (52, -52, 2), (92, -52, 2), (92, -36)], 34, 1.4, 1.2, finish="blued")
    for y0, r in ((-54, 17), (-128, 17)):
        g.lathe([(y0 - 5, r - 2), (y0 - 4, r), (y0 + 4, r), (y0 + 5, r - 2)], axis="y", at=(0, 0, 72), seg=32, finish="brass", part="mag")
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        x, z = 15 * math.cos(a), 72 + 15 * math.sin(a)
        g.rod([(x, -54, z), (x, -128, z)], 1.7, finish="brass", part="mag")
    g.lathe([(-141, 5), (-139, 9), (-133, 13), (-131, 13)], axis="y", at=(0, 0, 72), seg=28, finish="blued", part="mag")
    g.lathe([(-125, 11), (-122, 12.4), (-60, 12.4), (-57, 11)], axis="y", at=(0, 0, 72), seg=28, part="chargewindmag")

    # The mill cap: a boat-shaped roof of dark boards on a white ring, closed by a storm door at the back.
    g.lathe([(196, 17), (202, 21), (214, 25), (222, 25), (226, 22)], y=SHAFT, seg=8, finish="blued", phase=math.pi / 8)
    cap(g, [(212, .80), (213, .83), (224, .93), (250, 1), (284, 1), (314, .90), (334, .74), (339, .70)], "oldwood")
    for z, k in ((222, .955), (264, 1.045), (308, .97)):
        cap(g, [(z - 3, k - .04), (z - 2, k), (z + 2, k), (z + 3, k - .04)], "enamel")
    # Ridge board, and white boards round the front.
    g.side([(226, 40), (228, 45), (300, 45), (326, 36), (326, 30), (300, 38)], 5, 1.4, 1, finish="enamel")
    cap(g, [(331, .74), (332, .80), (336, .79), (336.8, .75)], "white")
    g.lathe([(209, 14), (207, 17), (209, 20.4), (214, 21)], y=3, seg=36, finish="white")
    # The lamp behind the storm door is the part of the charge that the shooter always sees.
    g.lathe([(204, 3), (205, 9), (208, 14.4), (214, 15)], y=3, seg=32, part="chargewind")
    for a in (0, 90):
        g.turn(g.box(0, 3, 205.4, 2.2, 32, 2.4, .5, finish="blued"), a, (0, 3, 205.4), "Z")
    g.lathe([(336, 15), (340, 13), (344, 9.6), (346, 7)], seg=28, finish="blued")
    # Boards along the cap with a name, as on the beard of the mill.
    for s in (-1, 1):
        g.box(s * 36, -2, 264, 2.6, 15, 78, .8, finish="enamel")
    g.mark("KLAP V/D MOLENWIEK", 1, 264, .4, 4.4, colour=(214, 190, 120))
    g.mark("KLAP V/D MOLENWIEK", -1, 264, .4, 4.4, colour=(214, 190, 120))
    g.mark("OPLOO", 1, 264, -6.6, 4, colour=(214, 212, 198))
    g.mark("OPLOO", -1, 264, -6.6, 4, colour=(214, 212, 198))
    sails(g)

    # Sights: a ring on a post and a weather vane on the ridge.
    g.rod([(0, SHAFT + 14, 44), (0, 50, 44)], 2, finish="brass")
    ring = [(math.cos(2 * math.pi * i / 32) * 8, 58 + math.sin(2 * math.pi * i / 32) * 8, 44) for i in range(33)]
    g.rod(ring, 1.3, finish="brass", seg=10)
    g.side([(262, 43), (259, 48), (263, 57), (267, 48), (264, 43)], 2, .4, .3, finish="brass")
    g.lathe([(0, .6), (1.4, 1.9), (3, 1.9), (4.4, .6)], y=58, at=(0, 0, 260.8), seg=14, finish="white")
    g.anchor["front"], g.anchor["rear"] = (0, 59.9, 263), (0, 58, 44)
    g.anchor.update(back=(0, 0, -150), optic=(0, 40, 200), comb=(0, SHAFT + 14, -300), grip=(0, SHAFT, -112), gripangle=78, gripsize=(17, 17),
                    fore=(0, SHAFT, 156), foresize=(17, 17), muzzle=(0, 0, 380), eject=(20, 0, 60), hold="long", axle=(0, 0, AXLE), thumb=(-12, -1, -66),
                    magtop=(0, -50, 72), maghold=(0, -96, 72), magend=(0, -141, 72), magdir=(0, -1000, 0))
    return g
