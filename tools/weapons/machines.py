"""The drink machines, the Pack-a-Punch and the mill generator.

Written in millimetres as the player sees them: x right, y up, z away, so that fronts face -z. The origin is
the machine's site in the game. They are stored at a quarter of their size, so that grain and wear keep
their scale; GunMesh users show them at 4 times.
"""
import math
import bpy
import bmesh
from mathutils import Matrix
from shapes import Gun, rounded

TAU = 2 * math.pi


class Machine(Gun):
    def ring(self, x, y, w, h, border, z0, z1, r, finish="steel", part=None, edge=5):
        """A frame round an opening."""
        outer = self.along(rounded(w, h, r, x, y, 6), z0, z1, edge, finish, part)
        return self.cut(outer, self.along(rounded(w - 2 * border, h - 2 * border, max(4, r - border), x, y, 6), z0 - 50, z1 + 50, 1))

    def disc(self, x, y, z, rows, finish="steel", part=None, seg=24):
        """(towards the player, radius) pairs, turned round an axis that points at the player."""
        return self.lathe([(-p, r) for p, r in reversed(rows)], at=(x, y, z), seg=seg, finish=finish, part=part)

    def screw(self, x, y, z, r=7, finish="steel"):
        self.disc(x, y, z, [(-2, r), (2, r), (4.5, r * .7), (5, r * .2)], finish, seg=10)

    def bar(self, a, b, r, finish="steel", part=None, seg=14):
        return self.rod([a, b], r, finish, part, seg)

    def text(self, words, x, y, z, size, finish="white", part=None):
        """Raised lettering on a front."""
        curve = bpy.data.curves.new("t", "FONT")
        curve.body, curve.size, curve.align_x, curve.align_y = words, size, "CENTER", "CENTER"
        curve.extrude, curve.resolution_u = 2.2, 3
        ob = bpy.data.objects.new("t", curve)
        bpy.context.scene.collection.objects.link(ob)
        mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(ob)
        mesh.transform(Matrix(((1, 0, 0, x), (0, 1, 0, y), (0, 0, -1, z), (0, 0, 0, 1))))
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.01)
        return self._add(bm, finish, part)

    def dial(self, x, y, z, r, needle):
        """A pressure gauge or meter with a brass rim."""
        self.disc(x, y, z, [(-12, r * .9), (10, r), (22, r), (26, r * .95), (26, r * .86), (15, r * .85), (15, r * .2)], "brass", seg=36)
        self.disc(x, y, z, [(-10, r * .8), (16, r * .86)], "white", seg=36)
        for k in range(11):
            a = math.radians(225 - 27 * k)
            tick = self.box(x, y + r * .70, z - 16.5, 2.4 if k % 5 else 4, r * (.10 if k % 5 else .17), 1.6, .3, "polymer")
            self.turn(tick, math.degrees(a) - 90, (x, y, 0), "Z")
        hand = self.box(x, y + r * .27, z - 18.5, 4, r * .72, 1.8, .4, "red")
        self.turn(hand, needle, (x, y, 0), "Z")
        self.disc(x, y, z - 17, [(0, 7), (4, 6), (5, 2)], "brass", seg=14)

    def done(self):
        for ob in self.solids:
            ob.data.transform(Matrix.Scale(.25, 4))
        self.offset = {k: tuple(c * .25 for c in v) for k, v in self.offset.items()}
        return self


def bottle(g, x, y, z, turn):
    """A contour bottle, 190 high, standing on y."""
    g.lathe([(0, 22), (3, 27), (30, 28), (62, 25), (92, 29), (112, 27), (134, 17), (152, 11.5), (178, 11), (180, 9)], axis="y", at=(x, y, z), seg=16, finish="syrup", part="bottles")
    g.lathe([(66, 26.2), (67, 27), (90, 29.6), (91, 29)], axis="y", at=(x, y, z), seg=16, finish="white")
    g.lathe([(177, 13.8), (179, 14.6), (184, 13), (186, 11), (186.5, 3)], axis="y", at=(x, y, z), seg=12, finish="brass", phase=turn)


def cola():
    """A 1950s drink machine. The cabinet ("paint") and the bottles take the colour of the brand in the game."""
    g = Machine("cola")
    g.offset = {}
    # Plinth and feet.
    g.box(0, -1168, 400, 1010, 100, 600, 8, "parkerized")
    for x in (-440, 440):
        for z in (140, 660):
            g.lathe([(-1220, 34), (-1214, 38), (-1204, 38), (-1196, 20), (-1180, 20)], axis="y", at=(x, 0, z), seg=20, finish="rubber")

    # The cabinet, with a display window and a delivery hatch cut out.
    shell = g.along(rounded(1090, 1990, 95, 0, -125, 8), 50, 730, 34, "lacquer", "paint")
    g.cut(shell, g.along(rounded(560, 660, 34, -140, -140, 5), -100, 262, 1), g.along(rounded(600, 190, 30, -120, -880, 5), -100, 230, 1))
    # The line of the door, and its hinges.
    for y in (-1010, 218):
        g.cut(shell, g.box(0, y, 50, 1300, 5, 16, .5))
    for y in (-900, 120):
        g.lathe([(-60, 9), (-57, 11), (57, 11), (60, 9)], axis="y", at=(-545, y, 78), seg=14, finish="steel")

    # Lining of the window and three shelves of bottles in front of a lit panel.
    for x in (-418, 138):
        g.box(x, -140, 160, 5, 656, 196, 1, "steel")
    for y in (-468, 187):
        g.box(-140, y, 160, 556, 5, 196, 1, "steel")
    g.box(-140, -140, 257, 556, 656, 5, 1, part="glowback", finish="white")
    for k in range(3):
        y = -462 + 215 * k
        for z in (110, 150, 190, 230):
            g.bar((-416, y, z), (136, y, z), 3.4, "steel", seg=8)
        g.box(-140, y + 8, 92, 552, 24, 3, 1, "steel")
        for i in range(6):
            bottle(g, -372 + 93 * i, y + 4, 158 + (6 if (i + k) % 3 else -8), i * .7 + k)
    g.ring(-140, -140, 618, 718, 34, 18, 66, 58)
    g.along(rounded(556, 656, 30, -140, -140, 4), 60, 66, 1, "glass", "frontGlass")
    for x in (-428, 148):
        for y in (-478, 198):
            g.screw(x, y, 17)

    # Coin panel.
    g.along(rounded(280, 718, 26, 330, -140, 5), 26, 60, 6, "steel")
    for x in (208, 452):
        for y in (-482, 202):
            g.screw(x, y, 25, 6)
    g.along(rounded(216, 108, 12, 330, 20, 4), 12, 40, 4, "polymer")           # behind the price
    g.ring(330, 20, 232, 124, 9, 8, 40, 18, "steel", edge=3)
    # Slot with worn brass round it.
    g.disc(286, 142, 26, [(-4, 42), (6, 42), (12, 36), (13, 8)], "brass", seg=32)
    g.box(286, 142, 12.4, 5, 42, 3, .5, "rubber")
    # Six buttons with a name strip each.
    for k in range(6):
        y = -86 - 38 * k
        g.box(296, y, 25, 150, 26, 6, 2, "white")
        g.disc(420, y, 26, [(-4, 14), (6, 14), (7, 11), (14, 10), (15, 7)], "red" if k == 0 else "steel", seg=18)
    # Lamp that burns while the drink is for sale.
    g.disc(404, 142, 26, [(-4, 22), (5, 22), (9, 18), (9, 15)], "steel", seg=20)
    g.disc(404, 142, 26, [(-3, 15), (10, 15), (18, 10), (21, 3)], "white", "ready", seg=16)
    # Change cup and the lock.
    cup = g.along(rounded(130, 96, 26, 330, -392, 5), 8, 60, 6, "steel")
    g.cut(cup, g.along(rounded(100, 66, 18, 330, -392, 4), -40, 46, 1))
    g.disc(442, -330, 26, [(-4, 15), (8, 15), (12, 12), (12, 3)], "brass", seg=20)
    g.box(442, -330, 13.6, 3, 14, 2, .4, "rubber")

    # Delivery hatch: frame, lining, a flap on a hinge rod, a rubber stop.
    g.ring(-120, -880, 660, 250, 32, 14, 66, 46)
    for x in (-417, 177):
        g.box(x, -880, 145, 5, 186, 168, 1, "steel")
    for y in (-972, -788):
        g.box(-120, y, 145, 596, 5, 168, 1, "steel")
    g.box(-120, -880, 226, 596, 186, 5, 1, "rubber")
    flap = g.along(rounded(580, 150, 14, -120, -872, 4), 60, 68, 2, "steel")
    g.turn(flap, -14, (0, -797, 64), "X")
    g.bar((-414, -797, 66), (174, -797, 66), 7)
    # Bottle opener with a tray for the caps.
    g.along(rounded(70, 84, 16, 330, -640, 4), 20, 56, 5, "steel")
    g.rod([(306, -628, 22), (308, -614, 0), (330, -606, -8), (352, -614, 0), (354, -628, 22)], 5, "steel", seg=10)
    tray = g.box(330, -840, 24, 190, 150, 70, 14, "steel")
    g.cut(tray, g.box(330, -800, 20, 172, 160, 54, 10))

    # Bright bands round the cabinet.
    for y, h in ((250, 26), (-560, 14), (-592, 14), (-624, 14)):
        if h > 20:
            g.along(rounded(1108, h, 8, 0, y, 3), 36, 706, 7, "steel")
        else:
            g.along(rounded(720, h, 6, -184, y, 3), 38, 60, 5, "steel")

    # The lit sign on top.
    g.along(rounded(1130, 470, 110, 0, 565, 8), -30, 250, 26, "lacquer", "paint")
    g.ring(0, 565, 1070, 410, 30, -58, 0, 92, edge=8)
    g.along(rounded(1014, 354, 66, 0, 565, 8), -46, 0, 14, "white", "glowsign")
    for x in (-505, 505):
        g.screw(x, 565, -58)

    # Louvres and screws in the sides.
    for s in (-1, 1):
        for k in range(9):
            slat = g.box(s * 548, -960 + 30 * k, 420, 10, 20, 360, 3, "parkerized")
            g.turn(slat, s * 24, (s * 548, -960 + 30 * k, 0), "Z")
        g.box(s * 545, -840, 420, 5, 300, 410, 1.5, "steel")
    return g.done()


def helix(g, x, z, y0, y1, r, wire, turns, finish="copper", part=None):
    n = turns * 14
    g.rod([(x + r * math.cos(TAU * k / 14), y0 + (y1 - y0) * k / n, z + r * math.sin(TAU * k / 14)) for k in range(n + 1)], wire, finish, part, 7)


def gear(g, x, y, z, r, teeth, thick, finish="steel", phase=0.):
    points = []
    for k in range(teeth):
        for t, q in ((-.25, .90), (-.14, 1), (.14, 1), (.25, .90)):
            a = TAU * (k + t + phase) / teeth
            points.append((x + r * q * math.cos(a), y + r * q * math.sin(a)))
    wheel = g.along(points, z, z + thick, 2, finish)
    g.cut(wheel, *[g.lathe([(z - 40, r * .17), (z + thick + 40, r * .17)], at=(x + r * .52 * math.cos(TAU * k / 5), y + r * .52 * math.sin(TAU * k / 5), 0), seg=18) for k in range(5)])
    g.disc(x, y, z, [(-thick, r * .22), (12, r * .22), (16, r * .18), (16, r * .05)], "brass", seg=22)


def punch():
    """The Pack-a-Punch: a feed table between two riveted columns, with coils, gears and gauges."""
    g = Machine("punch")
    g.offset = {}
    for s in (-1, 1):
        x = s * 1120
        # Columns of channel iron on a stepped foot.
        g.box(x, -1300, 120, 520, 90, 780, 14, "parkerized")
        g.box(x, -1220, 120, 430, 90, 620, 14, "parkerized")
        column = g.box(x, -40, 120, 300, 2320, 420, 16, "blued")
        g.cut(column, g.box(x, -60, -90, 170, 1980, 120, 10), g.box(x + s * 150, -60, 120, 90, 1980, 250, 10))
        for k in range(13):
            for d in (-118, 118):
                g.screw(x + d, -1010 + 158 * k, -91, 14, "parkerized")
        for dx in (-190, 190):
            for z in (-130, 370):
                g.lathe([(-1255, 26), (-1230, 26), (-1226, 15), (-1212, 13)], axis="y", at=(x + dx, 0, z), seg=6, finish="steel")
        # A coil round a glowing core in each column.
        g.lathe([(-560, 26), (-540, 34), (440, 34), (460, 26)], axis="y", at=(x, 0, -30), seg=20, finish="white", part="glowcoil")
        helix(g, x, -30, -520, 420, 52, 9, 20)
        for y in (-575, 475):
            g.lathe([(y - 26, 50), (y - 22, 62), (y + 22, 62), (y + 26, 50)], axis="y", at=(x, 0, -30), seg=24, finish="brass")
        # Porcelain insulators carry the bus bars over the lintel.
        g.box(x, 1150, 120, 380, 70, 500, 12, "brass")
        rows = [(1184, 60)]
        for k in range(4):
            y = 1200 + 44 * k
            rows += [(y, 40), (y + 12, 74 - 6 * k), (y + 20, 74 - 6 * k), (y + 34, 40)]
        g.lathe(rows + [(1376, 30)], axis="y", at=(x, 0, 120), seg=28, finish="white")
        g.lathe([(1372, 34), (1376, 38), (1410, 38), (1416, 30), (1430, 12)], axis="y", at=(x, 0, 120), seg=20, finish="copper")

    # Lintel: a lattice girder.
    for y in (960, 1100):
        g.box(0, y, 120, 1960, 44, 300, 6, "blued")
    for k in range(8):
        a = (-900 + 225 * k, 978, -20)
        b = (-675 + 225 * k, 1082, -20)
        if k % 2:
            a, b = (a[0], b[1], -20), (b[0], a[1], -20)
        g.bar(a, b, 12, "blued", seg=8)
    for k in range(15):
        for y in (960, 1100):
            g.screw(-945 + 135 * k, y, -31, 11, "parkerized")
    for z in (70, 170):
        g.rod([(-1120 + 112 * k, 1398 - 95 * (1 - (k / 10 - 1) ** 2), z) for k in range(21)], 13, "copper", seg=10)

    # Lower cabinet with a hatch, vents and trims.
    low = g.along(rounded(1900, 780, 46, 0, -840, 5), -400, 400, 26, "enamel")
    g.cut(low, g.along(rounded(900, 420, 26, 0, -830, 4), -500, -388, 1))
    g.box(0, -1268, 20, 1820, 110, 740, 10, "parkerized")
    g.box(0, -830, -392, 880, 400, 20, 14, "blued")
    for k in range(9):
        slat = g.box(0, -990 + 40 * k, -404, 780, 26, 10, 3, "parkerized")
        g.turn(slat, 28, (0, -990 + 40 * k, -404), "X")
    for x in (-420, 420):
        for y in (-1010, -650):
            g.screw(x, y, -402, 9, "brass")
    for s in (-1, 1):
        g.box(s * 690, -830, -404, 300, 470, 14, 12, "enamel")
        for dx in (-132, 132):
            for dy in (-215, 0, 215):
                g.screw(s * 690 + dx, -830 + dy, -411, 8, "brass")
        g.along(rounded(210, 96, 12, s * 690, -720, 4), -424, -404, 4, "brass")
        g.rod([(s * 690 - 60, -900, -410), (s * 690 - 60, -900, -446), (s * 690 + 60, -900, -446), (s * 690 + 60, -900, -410)], 9, "steel")
    g.text("MOLEN", -690, -720, -425, 46, "polymer")
    g.text("OPLOO", 690, -720, -425, 46, "polymer")

    # Table top and feed rollers in bearing blocks.
    g.box(0, -400, -20, 1960, 80, 900, 12, "walnut")
    g.box(0, -400, -474, 1964, 86, 12, 3, "brass")
    for s in (-1, 1):
        g.box(s * 640, -330, -230, 60, 80, 470, 8, "parkerized")
    for k in range(6):
        z = -420 + 78 * k
        g.lathe([(-600, 14), (-598, 26), (-590, 30), (590, 30), (598, 26), (600, 14)], axis="x", at=(0, -308, z), seg=22, finish="steel" if k % 2 else "rubber")
        for s in (-1, 1):
            g.lathe([(-20, 17), (-18, 20), (18, 20), (20, 17)], axis="x", at=(s * 660, -308, z), seg=14, finish="brass")

    # Upper housing: back wall, two cheeks, gears behind the rollers, a lamp over the bay.
    g.box(0, 0, 250, 1900, 760, 260, 16, "enamel")
    g.box(0, -60, 114, 1330, 520, 14, 4, "rubber")
    gear(g, -300, -60, 84, 170, 22, 24, "steel")
    gear(g, 22, 0, 84, 150, 19, 24, "blued", .3)
    gear(g, 330, -70, 84, 158, 20, 24, "steel", .1)
    for s in (-1, 1):
        cheek = g.along(rounded(270, 560, 30, s * 800, -80, 5), -330, 200, 22, "enamel")
        g.dial(s * 800, 20, -332, 84, -s * 50)
        g.disc(s * 800, -170, -330, [(-4, 36), (8, 36), (12, 30), (12, 8)], "steel", seg=24)
        g.lathe([(-90, 12), (-88, 16), (88, 16), (90, 12)], axis="y", at=(s * 640, -80, -150), seg=14, finish="white", part="glowcoil")
        helix(g, s * 640, -150, -165, 5, 27, 5, 9)
        for y in (-178, 18):
            g.lathe([(y - 9, 28), (y - 7, 33), (y + 7, 33), (y + 9, 28)], axis="y", at=(s * 640, 0, -150), seg=18, finish="brass")
    # Valve wheel on the left, throw lever on the right.
    for k in range(5):
        a = TAU * k / 5
        g.bar((-800, -170, -362), (-800 + 52 * math.cos(a), -170 + 52 * math.sin(a), -362), 5, "red", seg=8)
    g.rod([(-800 + 56 * math.cos(TAU * k / 24), -170 + 56 * math.sin(TAU * k / 24), -362) for k in range(25)], 8, "red", seg=10)
    g.bar((-800, -170, -330), (-800, -170, -370), 10)
    g.rod([(800, -170, -330), (800, -170, -360), (806, -130, -384), (818, -60, -404)], 11, "steel")
    g.lathe([(-26, 8), (-20, 20), (0, 27), (20, 20), (26, 8)], axis="y", at=(822, -38, -410), seg=20, finish="red")
    g.lathe([(-600, 14), (-596, 20), (596, 20), (600, 14)], axis="x", at=(0, 160, -120), seg=16, finish="white", part="glowchamber")
    for x in (-600, -300, 0, 300, 600):
        g.lathe([(-8, 24), (-6, 28), (6, 28), (8, 24)], axis="x", at=(x, 160, -120), seg=18, finish="brass")
        g.bar((x, 170, -120), (x, 230, -120), 8, "brass", seg=10)
    # Leather strips hang in front of the gears.
    for k in range(15):
        x = -565 + 80.7 * k
        strip = g.box(x, 66, 52, 70, 260 + 26 * math.sin(k * 2.1), 5, 2, "strap")
        g.turn(strip, 5 * math.sin(k * 1.7), (x, 190, 52), "X")

    # The sign, framed in brass with a row of bulbs.
    g.along(rounded(1860, 620, 150, 0, 510, 8), -360, 200, 30, "enamel")
    g.ring(0, 510, 1800, 560, 74, -386, -340, 128, "brass", edge=7)
    g.along(rounded(1650, 410, 56, 0, 510, 6), -372, -340, 5, "blued")
    lamps = [(-770 + 140 * k, y) for k in range(12) for y in (267, 753)] + [(s * 862, y) for s in (-1, 1) for y in (420, 510, 600)]
    for x, y in lamps:
        g.disc(x, y, -386, [(-4, 17), (5, 17), (8, 13)], "brass", seg=14)
        g.disc(x, y, -392, [(-2, 12), (6, 16), (15, 16), (22, 11), (25, 3)], "white", "glowbulbs", seg=14)
    # Conduits from the cabinet to the columns.
    for s in (-1, 1):
        for y, z in ((-560, 60), (-640, 160)):
            g.bar((s * 930, y, z), (s * 990, y, z), 26, "copper", seg=18)
            for x in (944, 976):
                g.lathe([(-9, 30), (-7, 36), (7, 36), (9, 30)], axis="x", at=(s * x, y, z), seg=6, finish="brass")
    return g.done()


def power():
    """The mill generator: a switch cabinet with a flywheel. Lever and flywheel are separate parts."""
    g = Machine("power")
    g.offset = {}
    case = g.along(rounded(1480, 1690, 34, 0, -395, 5), 140, 620, 20, "hammer")
    g.box(0, -1280, 380, 1400, 100, 440, 8, "parkerized")
    # Doors: a seam down the middle and round both leaves, hinges, a latch.
    for x in (-690, 100, 690):
        g.cut(case, g.box(x, -820, 140, 6, 700, 16, .5))
    for y in (-472, -1168):
        g.cut(case, g.box(0, y, 140, 1386, 6, 16, .5))
    for y in (-560, -1080):
        g.lathe([(-55, 11), (-52, 14), (52, 14), (55, 11)], axis="y", at=(704, y, 134), seg=14, finish="steel")
    g.disc(160, -780, 140, [(-4, 30), (6, 30), (10, 24), (10, 8)], "steel", seg=24)
    g.turn(g.box(160, -780, 118, 18, 110, 16, 5, "steel"), -18, (160, -780, 0), "Z")
    for k in range(8):
        slat = g.box(430, -1110 + 40 * k, 136, 380, 26, 12, 3, "parkerized")
        g.turn(slat, 28, (0, -1110 + 40 * k, 136), "X")
    # Warning plate.
    plate = g.along([(330, -700), (530, -700), (430, -530)], 130, 142, 2, "brass")
    g.along([(422, -590), (446, -590), (432, -622), (450, -622), (416, -682), (424, -638), (408, -638)], 126, 132, .5, "polymer")

    # Slate board with the knife switch, meters and lamps.
    g.box(0, 10, 118, 1300, 780, 50, 10, "polymer")
    for x in (-620, 620):
        for y in (-350, 370):
            g.disc(x, y, 93, [(-4, 24), (6, 24), (10, 18), (16, 16), (18, 8)], "brass", seg=20)
    for s in (-1, 1):
        g.dial(s * 430, 262, 93, 92, s * 34 + 20)
        g.disc(s * 430, 20, 93, [(-4, 118), (8, 118), (16, 104), (30, 100), (32, 92), (20, 84), (20, 10)], "brass", seg=36)
        for k in range(3):
            a = math.pi * (k / 3)
            c, d = 98 * math.cos(a), 98 * math.sin(a)
            g.rod([(s * 430 + c * math.cos(t), 20 + d * math.cos(t), 66 - 88 * math.sin(t)) for t in [math.pi * i / 12 for i in range(13)]], 4, "steel", seg=8)
        # Jaws and bus bars of the switch.
        for y in (-150, 170):
            g.box(s * 95, y, 88, 74, 90, 14, 4, "copper")
            for dx in (-14, 14):
                g.box(s * 95 + dx, y, 58, 8, 66, 60, 2, "copper")
        g.box(s * 95, -270, 90, 34, 170, 10, 3, "copper")
        # Porcelain fuses.
        for k in range(3):
            x = s * (250 + 120 * k)
            g.box(x, -250, 88, 84, 190, 16, 6, "white")
            g.lathe([(-62, 18), (-58, 26), (58, 26), (62, 18)], axis="y", at=(x, -250, 62), seg=18, finish="white")
            for y in (-324, -176):
                g.box(x, y, 66, 30, 22, 40, 3, "copper")
    g.along(rounded(400, 84, 12, 0, 330, 4), 84, 96, 3, "brass")
    g.text("DE KORENBLOEM", 0, 344, 83, 38, "polymer")
    g.text("380 V", 0, 308, 83, 26, "polymer")
    g.box(0, 446, 330, 1540, 40, 560, 10, "hammer")
    # Conduits into the wall.
    for x in (-520, -400, 480):
        g.rod([(x, 440, 480), (x, 700, 480)] + [(x, 700 + 90 * math.sin(a), 570 - 90 * math.cos(a)) for a in [k * math.pi / 12 for k in range(1, 7)]] + [(x, 790, 760)], 26, "steel", seg=16)
        for y in (480, 680):
            g.lathe([(y - 14, 30), (y - 12, 36), (y + 12, 36), (y + 14, 30)], axis="y", at=(x, 0, 480), seg=18, finish="parkerized")
    # Bearing block behind the flywheel.
    g.disc(-450, -740, 140, [(-10, 120), (6, 120), (14, 108), (14, 40)], "parkerized", seg=36)
    for k in range(6):
        g.screw(-450 + 96 * math.cos(TAU * k / 6), -740 + 96 * math.sin(TAU * k / 6), 126, 11)

    # The lever hangs on the origin and swings about x.
    g.part = "lever"
    g.lathe([(-150, 14), (-146, 18), (146, 18), (150, 14)], axis="x", at=(0, 0, 0), seg=18, finish="steel")
    for s in (-1, 1):
        g.side([(-14, -34), (16, -34), (16, 20), (-70, 196), (-100, 196), (-104, 180), (-20, 10)], 12, 6, 2, x=s * 95, finish="copper")
    g.box(0, 188, -86, 230, 30, 22, 6, "blued")
    g.rod([(0, 186, -92), (0, 220, -112), (0, 262, -120)], 13, "steel")
    g.lathe([(-120, 14), (-114, 22), (-60, 25), (0, 22), (60, 25), (114, 22), (120, 14)], axis="x", at=(0, 282, -120), seg=22, finish="red")

    # The flywheel turns about y, at its own origin.
    g.part = "rotor"
    g.offset["rotor"] = (0, -2600, 0)
    first = len(g.solids)
    g.rod([(228 * math.cos(TAU * k / 48), 0, 228 * math.sin(TAU * k / 48)) for k in range(49)], 24, "parkerized", seg=14)
    for k in range(5):
        a = TAU * k / 5
        path = [(r * math.cos(a + .35 * math.sin(math.pi * r / 220)), 0, r * math.sin(a + .35 * math.sin(math.pi * r / 220))) for r in (30, 70, 110, 150, 190, 222)]
        g.rod(path, 14, "parkerized", seg=10)
    g.lathe([(-60, 24), (-56, 42), (50, 42), (54, 30), (62, 28), (64, 20)], axis="y", seg=26, finish="steel")
    g.lathe([(-68, 14), (-64, 20), (-58, 20)], axis="y", seg=16, finish="brass")
    g.box(222, -20, 0, 34, 14, 40, 4, "red")
    for ob in g.solids[first:]:
        ob.data.transform(Matrix.Translation(g.offset["rotor"]))
    return g.done()
