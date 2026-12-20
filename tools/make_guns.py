"""Build the Oploo weapon meshes in Blender and export one OBJ per gun.

Run:  blender --background --python tools/make_guns.py

Coordinates while modelling: +x right, +y up, +z toward the muzzle, origin at the
trigger/grip. Each gun is scaled so its length matches the \"blaster unit\" the
view parents them under (parent scale 0.36, model scale 0.88), then rotated so
the OBJ export (forward -Z, up Y) reaches Unity as muzzle +Z, up +Y.
Material slots are always [Metal, Wood, Brass, Glow] in that order and every
gun uses all four so GearView.Mount can assign four shared materials and the
submesh order is deterministic (fix_obj rewrites the usemtl blocks).
Geometry goes through a bevel (2 segments, 30 deg limit) + weighted normals
pass so edges catch light. Atlas tiles are chosen per part via Build.finish and
the tile=... keyword; UVs are generated at runtime in OplooGunAtlas.cs.
"""
import bpy
import math
import os
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Game", "Assets", "Resources", "Weapons")
BLEND = os.path.join(ROOT, "tools", "opluguns.blend")

METAL, WOOD, ACCENT, GLOW = 0, 1, 2, 3
ORDER = ("OplooMetal", "OplooWood", "OplooBrass", "OplooGlow")

# Atlas tiles (mirror of OplooGunAtlas.cs).
BLUED, PARKED, ALUMINIUM, STAINLESS = 0, 1, 2, 3
WALNUT, CHECKER, BRASS, BRASS_WORN = 4, 5, 6, 7
GLOWTILE, POLYMER, LEATHER, SLEEVE, WORN, RUBBER = 8, 9, 10, 11, 12, 13

BEVEL_WIDTH = 0.004
BEVEL_SEGMENTS = 2
BEVEL_ANGLE = 30.0


class Build:
    def __init__(self):
        self.v = []
        self.f = []
        self.m = []
        self.t = []
        self.finish = BLUED
        self.wood_tile = WALNUT
        self.brass_tile = BRASS
        self.sight_front = Vector((0, 0.05, 0.2))
        self.sight_rear = Vector((0, 0.05, 0.0))
        self.grip = Vector((0, -0.04, 0.0))
        self.fore = Vector((0, -0.01, 0.15))

    def _tile(self, mat, tile):
        if tile >= 0:
            return tile
        if mat == METAL:
            return self.finish
        if mat == WOOD:
            return self.wood_tile
        if mat == ACCENT:
            return self.brass_tile
        return GLOWTILE

    def box(self, cx, cy, cz, sx, sy, sz, mat, pitch=0.0, yaw=0.0, roll=0.0, tile=-1):
        hx, hy, hz = sx / 2, sy / 2, sz / 2
        corners = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
                   (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
        rot = (Matrix.Rotation(math.radians(yaw), 3, 'Y')
               @ Matrix.Rotation(math.radians(pitch), 3, 'X')
               @ Matrix.Rotation(math.radians(roll), 3, 'Z'))
        base = len(self.v)
        for c in corners:
            p = rot @ Vector(c)
            self.v.append((p.x + cx, p.y + cy, p.z + cz))
        tt = self._tile(mat, tile)
        for q in [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]:
            self.f.append(tuple(base + i for i in q))
            self.m.append(mat)
            self.t.append(tt)

    def cyl(self, p0, p1, r0, r1, mat, seg=12, cap=True, tile=-1):
        p0, p1 = Vector(p0), Vector(p1)
        axis = p1 - p0
        if axis.length < 1e-9:
            return
        n = axis.normalized()
        up = Vector((0, 1, 0)) if abs(n.y) < 0.9 else Vector((1, 0, 0))
        a = n.cross(up).normalized()
        b = n.cross(a)
        base = len(self.v)
        for i in range(seg):
            t = 2 * math.pi * i / seg
            d = a * math.cos(t) + b * math.sin(t)
            self.v.append(tuple(p0 + d * r0))
            self.v.append(tuple(p1 + d * r1))
        tt = self._tile(mat, tile)
        for i in range(seg):
            j = (i + 1) % seg
            A, B, C, D = base + 2 * i, base + 2 * i + 1, base + 2 * j, base + 2 * j + 1
            self.f.append((A, C, D, B))
            self.m.append(mat)
            self.t.append(tt)
        if cap:
            c0 = len(self.v)
            self.v.append(tuple(p0))
            c1 = len(self.v)
            self.v.append(tuple(p1))
            for i in range(seg):
                j = (i + 1) % seg
                self.f.append((c0, base + 2 * j, base + 2 * i))
                self.m.append(mat)
                self.t.append(tt)
                self.f.append((c1, base + 2 * i + 1, base + 2 * j + 1))
                self.m.append(mat)
                self.t.append(tt)

    def tube(self, x, y, z0, z1, r, mat, seg=12, tile=-1):
        self.cyl((x, y, z0), (x, y, z1), r, r, mat, seg, tile=tile)

    def scale_z(self, target):
        lo = min(v[2] for v in self.v)
        hi = max(v[2] for v in self.v)
        span = max(hi - lo, 1e-6)
        k = target / span
        self.v = [(x * k, y * k, z * k) for x, y, z in self.v]
        self.sight_front = self.sight_front * k
        self.sight_rear = self.sight_rear * k
        self.grip = self.grip * k
        self.fore = self.fore * k


# ---------------------------------------------------------------- shared parts

def trig_guard(b, z, y, length=0.048, depth=0.030, w=0.008, thick=0.005, blade=True):
    """Trigger guard with a real opening: two posts and a bottom bar under the frame."""
    zf, zr = z + length / 2, z - length / 2
    b.box(0, y - depth / 2, zf, w, depth, thick, METAL)
    b.box(0, y - depth + thick / 2, (zf + zr) / 2, w, thick, length + thick, METAL)
    b.box(0, y - depth / 2, zr, w, depth, thick, METAL)
    if blade:
        b.box(0, y - depth * 0.42, z - 0.004, w * 0.55, depth * 0.66, thick * 0.7, ACCENT, pitch=-14)


def front_sight(b, y_top, z, w=0.008, h=0.012, mat=METAL):
    b.box(0, y_top + h * 0.5, z, w, h, 0.018, mat)
    b.box(0, y_top + h + 0.005, z, max(0.004, w * 0.5), 0.010, 0.006, mat)
    b.sight_front = Vector((0, y_top + h + 0.010, z))


def rear_sight(b, y_top, z, gap=0.006, ear=0.006, w=0.016, h=0.010, mat=METAL):
    b.box(0, y_top + 0.003, z, w, 0.006, 0.014, mat)
    for s in (-1, 1):
        b.box(s * (gap + ear) * 0.5, y_top + 0.006 + h * 0.5, z, ear, h, 0.010, mat)
    b.sight_rear = Vector((0, y_top + 0.006 + h, z))


def serr(b, x, s, y, z0, z1, n, h, thick=0.003, tile=WORN):
    span = z1 - z0
    step = span / max(1, n)
    for k in range(n):
        z = z0 + step * (k + 0.5)
        b.box(s * x, y, z, thick, h, step * 0.46, METAL, tile=tile)


def rail(b, y_top, z0, z1, w, h=0.008, teeth=6, mat=METAL):
    b.box(0, y_top + h * 0.5, (z0 + z1) / 2, w, h, z1 - z0, mat)
    step = (z1 - z0) / teeth
    for k in range(teeth):
        b.box(0, y_top + h + 0.0016, z0 + step * (k + 0.5), w * 0.82, 0.0032, step * 0.52, mat)


def magazine(b, z, y_top, length, width, depth, pitch=0.0, mat=METAL, base=ACCENT, tile=-1):
    a = math.radians(pitch)
    rot = Matrix.Rotation(a, 3, 'X')
    centre = Vector((0, y_top, z)) + rot @ Vector((0, -length / 2, 0))
    b.box(centre.x, centre.y, centre.z, width, length, depth, mat, pitch=pitch, tile=tile)
    foot = Vector((0, y_top, z)) + rot @ Vector((0, -length - 0.005, 0))
    b.box(foot.x, foot.y, foot.z, width * 1.12, 0.010, depth * 1.10, base, pitch=pitch)


def sling_loop(b, x, y, z, r=0.010, t=0.0032, mat=METAL):
    seg = 6
    for k in range(seg):
        a = 2 * math.pi * k / seg
        b.box(x, y + r * math.cos(a), z + r * math.sin(a), t, r * 0.78, t, mat,
              roll=math.degrees(a) + 90)


def hammer(b, y, z, w=0.010, mat=ACCENT):
    b.box(0, y, z, w, 0.020, 0.012, mat)
    b.box(0, y + 0.010, z - 0.010, w * 0.9, 0.008, 0.018, mat, pitch=26)


# ------------------------------------------------------------------------ guns

def op12():
    b = Build()                                            # M1911, blued steel + checkered walnut
    b.finish, b.wood_tile = BLUED, CHECKER
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .033, .070, .026, .030, .180, M)              # slide
    b.box(0, .011, .020, .025, .022, .150, M)              # frame
    b.box(0, .012, -.048, .024, .020, .036, M, pitch=-13)  # frame tang into the grip
    b.tube(0, .031, .150, .218, .0075, M, 12, tile=STAINLESS)   # barrel
    b.tube(0, .031, .208, .224, .0108, A, 12)              # bushing
    b.box(0, -.055, -.024, .026, .100, .040, M, pitch=-13)     # grip frame
    for s in (-1, 1):
        b.box(s * .0145, -.053, -.022, .006, .078, .034, W, pitch=-13)   # grip panels
        b.cyl((s * .0176, -.040, .004), (s * .0176, -.040, -.028), .0035, .0035, A, 12)
    b.box(0, -.108, -.012, .030, .010, .046, A, pitch=-13)     # magazine baseplate
    trig_guard(b, .052, -.001, length=.050, depth=.030, w=.008, thick=.005)
    hammer(b, .040, -.040, w=.010)
    front_sight(b, .048, .152, w=.007, h=.012)
    rear_sight(b, .048, -.010, gap=.005, ear=.006, w=.017, h=.010)
    serr(b, .0132, 1, .033, -.028, .022, 6, .026, thick=.003)
    serr(b, .0132, -1, .033, -.028, .022, 6, .026, thick=.003)
    b.box(.007, .0485, .082, .013, .003, .036, M, tile=RUBBER)  # ejection port
    b.box(-.0145, .026, .030, .004, .008, .036, A)             # slide stop
    b.box(-.0145, .044, -.024, .004, .008, .018, A)            # thumb safety
    sling_loop(b, 0, -.104, -.034, r=.010, t=.0035)            # lanyard loop
    b.box(.0136, .034, .070, .0025, .006, .044, G)             # charge strip
    b.grip = Vector((0, -.048, -.020))
    b.fore = Vector((0, -.082, -.006))
    return b, .42


def k12():
    b = Build()                                            # M9 / 92FS, parkerized + walnut
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .034, .085, .024, .028, .190, M)              # slide
    b.box(0, .012, .030, .024, .020, .165, M)              # frame
    b.box(0, .013, -.040, .023, .019, .040, M, pitch=-13)
    b.tube(0, .032, .170, .216, .007, M, 12, tile=STAINLESS)
    b.tube(0, .032, .206, .222, .0102, A, 12)
    b.box(0, -.055, -.030, .024, .105, .038, M, pitch=-15)     # grip
    b.box(0, -.055, -.030, .0295, .080, .031, W, pitch=-15)    # wood panels
    b.box(0, -.108, -.015, .030, .010, .044, A, pitch=-15)     # baseplate
    trig_guard(b, .052, .002, length=.046, depth=.030, w=.008, thick=.005)
    hammer(b, .040, -.042, w=.009)
    front_sight(b, .048, .155, w=.0065, h=.012)
    rear_sight(b, .048, -.015, gap=.006, ear=.0065, w=.017, h=.010)
    serr(b, .0122, 1, .034, -.032, .016, 5, .024, thick=.003)
    serr(b, .0122, -1, .034, -.032, .016, 5, .024, thick=.003)
    b.box(.007, .0485, .098, .012, .003, .040, M, tile=RUBBER)  # ejection port
    for s in (-1, 1):
        b.box(s * .0132, .036, -.036, .004, .008, .024, A)      # safety/decocker
    sling_loop(b, 0, -.110, -.030, r=.010, t=.0035)
    b.box(.0126, .034, .070, .002, .005, .050, G)
    b.grip = Vector((0, -.050, -.026))
    b.fore = Vector((0, -.084, -.012))
    return b, .44


def wolf():
    b = Build()                                            # .44 revolver, blued + walnut
    b.finish, b.wood_tile = BLUED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.tube(0, .030, .085, .238, .0105, M, 14)              # barrel
    b.box(0, .017, .160, .016, .012, .140, M)              # ejector-rod underlug
    b.tube(0, .015, .170, .232, .0042, M, 12, tile=STAINLESS)   # ejector rod
    b.box(0, .045, .160, .014, .010, .150, M)              # top rib
    for k in range(4):
        b.box(0, .0505, .110 + k * .028, .008, .002, .014, M, tile=RUBBER)  # rib slots
    b.box(0, .055, .214, .008, .014, .020, M)              # front ramp
    b.box(0, .064, .222, .004, .009, .014, M)
    b.sight_front = Vector((0, .0685, .222))
    rear_sight(b, .052, -.004, gap=.006, ear=.007, w=.016, h=.010)
    b.cyl((0, .004, -.012), (0, .004, .050), .0245, .0245, M, 16, tile=STAINLESS)   # cylinder
    for k in range(6):
        a = k * math.pi / 3 + .26
        b.box(.0249 * math.cos(a), .004 + .0249 * math.sin(a), .019, .004, .010, .040, M,
              tile=WORN, roll=math.degrees(a) + 90)         # flutes
        b.cyl((.0135 * math.cos(a), .004 + .0135 * math.sin(a), .048),
              (.0135 * math.cos(a), .004 + .0135 * math.sin(a), .055), .0055, .0055, M, 12, tile=RUBBER)
    b.box(0, .016, -.010, .020, .034, .070, M)             # frame
    b.box(0, .031, .056, .022, .012, .034, M)              # top strap over cylinder
    b.box(0, -.050, -.042, .024, .098, .038, M, pitch=-18)     # grip frame
    b.box(0, -.052, -.040, .029, .088, .036, W, pitch=-18)     # wood grip
    b.box(0, -.086, -.034, .030, .024, .044, W, pitch=-22)     # palm swell
    b.box(0, -.108, -.024, .030, .010, .048, A, pitch=-22)     # butt cap
    hammer(b, .052, -.038, w=.010)
    trig_guard(b, .010, -.001, length=.044, depth=.030, w=.008, thick=.005)
    for s in (-1, 1):
        b.cyl((s * .0152, -.050, -.034), (s * .0170, -.050, -.034), .0065, .0065, A, 12)  # medallion
    b.box(.0118, .040, .075, .002, .005, .040, G)
    b.grip = Vector((0, -.050, -.030))
    b.fore = Vector((0, -.084, -.018))
    return b, .44


def spark():
    b = Build()                                            # MP5, parkerized + wood handguard
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .020, .040, .040, .050, .230, M)              # receiver
    b.tube(0, .026, .170, .250, .013, M, 12)
    b.box(0, .026, .180, .034, .036, .140, W)              # wooden handguard
    for k in range(3):
        for s in (-1, 1):
            b.box(s * .0172, .026, .146 + k * .028, .002, .008, .012, M, tile=RUBBER)
    b.tube(0, .028, .240, .330, .0105, M, 12, tile=STAINLESS)
    b.tube(0, .028, .318, .336, .0135, A, 12)              # muzzle
    magazine(b, .078, .000, .150, .024, .040, pitch=8, mat=M, base=A, tile=POLYMER)
    b.box(0, -.052, .000, .030, .100, .038, M, pitch=-14, tile=POLYMER)    # pistol grip
    b.box(0, -.062, -.001, .033, .014, .042, M, pitch=-14, tile=RUBBER)
    for s in (-1, 1):
        b.box(s * .014, .018, -.150, .008, .008, .160, M, tile=STAINLESS)  # stock rods
    b.box(0, -.002, -.246, .042, .100, .022, M, tile=POLYMER)              # butt
    b.box(0, -.054, -.242, .044, .016, .026, A)
    rail(b, .045, -.060, .070, .020, h=.008, teeth=5)
    b.box(0, .066, .150, .014, .016, .008, M)              # front sight base
    b.box(0, .080, .150, .007, .016, .006, M)              # post
    for s in (-1, 1):
        b.box(s * .0075, .078, .150, .003, .020, .010, M)  # hood ears
    b.sight_front = Vector((0, .088, .150))
    b.box(0, .066, -.055, .016, .014, .020, M)             # rear drum
    b.box(0, .078, -.055, .006, .008, .010, M)
    b.sight_rear = Vector((0, .082, -.055))
    trig_guard(b, .010, -.006, length=.044, depth=.030, w=.008, thick=.005)
    b.box(-.024, .040, .090, .010, .010, .014, A)          # cocking handle
    b.box(.0205, .026, .058, .004, .018, .046, M, tile=RUBBER)  # ejection port
    b.box(-.0205, .008, .020, .004, .010, .020, A)         # selector
    sling_loop(b, 0, .048, .245, r=.009, t=.0032)
    sling_loop(b, 0, -.046, -.200, r=.009, t=.0032)
    b.box(.0206, .022, .090, .002, .006, .070, G)
    b.grip = Vector((0, -.040, -.006))
    b.fore = Vector((0, .004, .180))
    return b, .56


def duin():
    b = Build()                                            # MP40, parkerized + walnut
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.cyl((0, .026, .000), (0, .026, .250), .019, .019, M, 14)      # tube receiver
    b.box(0, .004, .040, .026, .022, .150, M)              # lower receiver
    b.tube(0, .026, .250, .330, .010, M, 12, tile=STAINLESS)
    b.tube(0, .026, .320, .338, .0125, A, 12)
    magazine(b, .075, .010, .155, .022, .038, pitch=0, mat=M, base=A, tile=PARKED)
    b.box(0, -.050, .005, .026, .100, .036, W, pitch=-14)  # wood grip
    b.box(0, -.062, .001, .030, .014, .040, M, pitch=-14, tile=RUBBER)
    b.box(0, .046, .040, .020, .012, .092, M)              # top cover
    for s in (-1, 1):
        b.box(s * .0100, .050, .048, .003, .010, .060, M)
    b.box(0, .058, .165, .008, .016, .010, M)
    b.box(0, .068, .165, .004, .011, .005, M)
    b.sight_front = Vector((0, .074, .165))
    rear_sight(b, .052, -.020, gap=.0055, ear=.006, w=.016, h=.009)
    b.box(-.0195, .028, .105, .005, .010, .110, M, tile=RUBBER)   # bolt slot
    b.cyl((-.020, .026, .075), (-.036, .026, .075), .0055, .0055, A, 12)
    b.cyl((-.034, .022, .075), (-.038, .022, .075), .008, .008, A, 12)
    for s in (-1, 1):
        b.box(s * .012, -.012, -.150, .008, .008, .160, M, tile=STAINLESS)   # folded stock
    b.box(0, -.038, -.224, .034, .086, .016, M)
    b.box(0, -.078, -.221, .036, .016, .020, A)
    b.box(0, -.012, .075, .026, .028, .066, M)             # magazine housing
    trig_guard(b, .020, -.010, length=.044, depth=.030, w=.008, thick=.005)
    sling_loop(b, 0, .040, .250, r=.009, t=.0032)
    sling_loop(b, 0, -.090, -.215, r=.009, t=.0032)
    b.box(.0196, .032, .140, .002, .006, .050, G)
    b.grip = Vector((0, -.045, -.002))
    b.fore = Vector((0, -.075, .075))
    return b, .55


def vespers():
    b = Build()                                            # AK-74, blued + walnut
    b.finish, b.wood_tile = BLUED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .022, .060, .042, .056, .250, M)              # receiver
    b.box(0, .056, .060, .038, .014, .230, M)              # dust cover
    b.box(0, .068, .060, .020, .010, .050, M)              # cover rib
    b.box(0, .030, .200, .036, .044, .130, W)              # upper handguard
    b.box(0, .006, .200, .032, .016, .130, W)              # lower handguard
    for k in range(3):
        for s in (-1, 1):
            b.box(s * .0185, .030, .170 + k * .030, .003, .014, .014, M, tile=RUBBER)
    b.tube(0, .034, .260, .370, .010, M, 12, tile=STAINLESS)
    b.box(0, .052, .290, .014, .016, .090, M)              # gas tube
    b.tube(0, .034, .360, .384, .014, A, 12)               # slant brake
    magazine(b, .105, .000, .150, .030, .058, pitch=12, mat=M, base=A)
    b.box(0, -.036, .150, .028, .070, .042, M, pitch=28)   # curved front of the mag
    b.box(0, -.060, -.005, .034, .104, .042, W, pitch=-16) # wood grip
    b.box(0, -.075, -.001, .038, .016, .046, M, pitch=-16, tile=RUBBER)
    b.box(0, .010, -.200, .038, .058, .200, W)             # stock
    b.box(0, -.016, -.300, .042, .092, .024, M)            # butt plate
    b.box(0, -.032, -.298, .044, .014, .028, A)
    b.box(0, .048, .345, .018, .026, .020, M)              # front sight block
    for s in (-1, 1):
        b.box(s * .008, .068, .345, .003, .022, .016, M)   # hood ears
    b.box(0, .066, .345, .004, .018, .005, M)
    b.sight_front = Vector((0, .075, .345))
    rear_sight(b, .063, .270, gap=.006, ear=.006, w=.016, h=.010)
    b.box(.0215, .028, .100, .004, .008, .060, A)          # selector
    b.cyl((.021, .038, .190), (.036, .038, .190), .005, .005, A, 12)   # charging handle
    b.tube(0, .020, .270, .350, .0035, M, 12, tile=STAINLESS)          # cleaning rod
    sling_loop(b, 0, -.064, -.220, r=.010, t=.0032)
    sling_loop(b, 0, .048, .300, r=.009, t=.0032)
    b.box(.0216, .020, .080, .002, .006, .070, G)
    b.grip = Vector((0, -.050, -.012))
    b.fore = Vector((0, -.004, .205))
    return b, .66


def brak():
    b = Build()                                            # AN-94, parkerized + polymer
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .022, .060, .040, .056, .260, M)
    b.box(0, .032, .215, .036, .042, .130, M, tile=POLYMER)    # handguard
    for k in range(7):
        for s in (-1, 1):
            b.box(s*.0185,.033,.168+k*.016,.004,.019,.008,M,pitch=-16,tile=RUBBER)
    b.tube(0,.016,.274,.351,.006,M,tile=PARKED)
    b.box(0,.028,.341,.021,.037,.020,M)
    b.box(0,.051,.056,.034,.013,.224,M,tile=BLUED)
    b.box(0, .004, .215, .026, .016, .100, W)              # wooden palm swell under the handguard
    b.tube(0, .034, .275, .372, .0095, M, 12, tile=STAINLESS)
    b.tube(0, .034, .360, .388, .0135, A, 12)              # muzzle brake
    for s in (-1, 1):
        b.box(s * .014, .034, .370, .004, .010, .014, M, tile=RUBBER)
    magazine(b, .085, .000, .150, .026, .046, pitch=8, mat=M, base=A)
    b.box(0, -.058, .005, .032, .102, .042, M, pitch=-16, tile=POLYMER)
    b.box(0, -.073, .001, .036, .016, .046, M, pitch=-16, tile=RUBBER)
    b.box(0, .014, -.145, .040, .060, .200, M, tile=POLYMER)   # stock
    b.box(0, .052, -.150, .034, .016, .140, M, tile=POLYMER)   # cheek rest
    b.box(0, -.020, -.262, .044, .110, .028, M)            # butt plate
    b.box(0, -.032, -.260, .046, .014, .030, A)
    rail(b, .050, -.030, .055, .024, h=.008, teeth=4)
    # Open sight line above the two-stage barrel assembly.
    rear_sight(b,.058,-.03,gap=.010,h=.013)
    front_sight(b,.046,.34,h=.026)
    for s in (-1,1):
        b.box(s*.010,.065,.34,.004,.037,.012,M,roll=s*9)
        b.box(s*.020,.012,-.158,.006,.035,.121,M,tile=RUBBER)
        b.cyl((s*.019,.013,-.064),(s*.026,.013,-.064),.016,.016,M,tile=WORN)
    for j in range(2):
        b.tube(0,.034,.36+j*.016,.369+j*.016,.016,M,tile=BLUED)
    trig_guard(b, .018, -.006, length=.044, depth=.030, w=.008, thick=.005)
    b.box(.0205, .026, .075, .004, .008, .050, A)          # selector
    sling_loop(b, 0, -.072, -.200, r=.010, t=.0032)
    sling_loop(b, 0, .050, .275, r=.009, t=.0032)
    b.box(.0206, .024, .075, .002, .006, .080, G)
    b.grip = Vector((0, -.046, -.006))
    b.fore = Vector((0, -.002, .215))
    return b, .66


def peel():
    b = Build()                                            # M16A1, parkerized + walnut furniture
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .016, .060, .040, .052, .240, M)              # receiver
    b.box(0, .054, .070, .026, .014, .150, M)              # carry handle
    b.box(0, .044, .130, .014, .014, .030, M)
    b.box(0, .044, .010, .014, .014, .030, M)
    b.box(0, .064, -.008, .022, .014, .016, A)             # rear sight drum
    b.sight_rear = Vector((0, .071, -.008))
    b.box(0, .020, .210, .038, .048, .170, W)              # wooden handguard
    for k in range(3):
        for s in (-1, 1):
            b.box(s * .0195, .020, .160 + k * .050, .003, .040, .012, M, tile=WALNUT)
    b.tube(0, .024, .290, .410, .0085, M, 12, tile=STAINLESS)
    b.tube(0, .024, .400, .436, .0115, A, 12)              # flash hider
    for k in range(2):
        for s in (-1, 1):
            b.box(s * .0112, .024, .410 + k * .014, .003, .004, .006, M, tile=RUBBER)
    b.box(0, .050, .300, .016, .026, .018, M)              # front sight base
    for s in (-1, 1):
        b.box(s * .0065, .066, .300, .005, .034, .014, M, roll=s * 8)
    b.box(0, .080, .300, .004, .020, .005, M)
    b.sight_front = Vector((0, .090, .300))
    magazine(b, .085, .000, .150, .024, .046, pitch=4, mat=M, base=A, tile=PARKED)
    b.box(0, -.058, -.005, .030, .098, .040, W, pitch=-15, tile=CHECKER)
    b.box(0, -.070, -.002, .034, .014, .044, M, pitch=-15, tile=RUBBER)
    b.box(0, .008, -.180, .038, .056, .210, W)             # wooden stock
    b.box(0, .020, -.290, .040, .104, .022, M)             # butt plate
    b.box(0, .008, -.289, .042, .014, .026, A)
    b.cyl((.020, .040, .100), (.028, .040, .100), .007, .007, A, 12)   # forward assist
    b.box(.0205, .022, .075, .004, .016, .050, M, tile=RUBBER)         # ejection port
    b.box(.0205, .050, .085, .004, .010, .016, M)          # case deflector
    trig_guard(b, .020, -.010, length=.044, depth=.030, w=.008, thick=.005)
    sling_loop(b, 0, -.052, -.200, r=.010, t=.0032)
    sling_loop(b, 0, .045, .270, r=.009, t=.0032)
    b.box(.0206, .016, .080, .002, .006, .080, G)
    b.grip = Vector((0, -.050, -.008))
    b.fore = Vector((0, -.004, .205))
    return b, .68


def eclipse():
    b = Build()                                            # RPD LMG, blued + walnut
    b.finish, b.wood_tile = BLUED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .022, .060, .052, .070, .300, M)              # receiver
    b.box(0, .060, .060, .042, .012, .240, M)              # dust cover
    b.box(0, -.058, .060, .046, .110, .130, M, tile=PARKED)    # ammunition box
    b.box(0, -.058, -.006, .040, .014, .132, A)            # ammo box latch
    for k in range(5):
        b.box(-.012 + k * .012, .006, .055, .009, .020, .010, A)       # belt links
        b.box(0, -.075, .030 + k * .018, .044, .008, .010, M, tile=RUBBER)
    b.box(0, .034, .250, .042, .048, .160, W)              # wooden forend
    for k in range(2):
        for s in (-1, 1):
            b.box(s * .0215, .034, .232 + k * .052, .003, .016, .014, M, tile=RUBBER)
    b.tube(0, .036, .320, .500, .012, M, 12, tile=STAINLESS)
    b.tube(0, .036, .480, .514, .017, A, 12)
    b.box(0, .082, .110, .014, .014, .180, M)              # carry handle
    b.box(0, .072, .030, .014, .026, .014, M)
    b.box(0, .072, .190, .014, .026, .014, M)
    b.box(0, .062, .430, .016, .026, .016, M)              # front sight
    for s in (-1, 1):
        b.box(s * .007, .082, .430, .003, .024, .014, M)
    b.box(0, .080, .430, .004, .016, .005, M)
    b.sight_front = Vector((0, .088, .430))
    rear_sight(b, .066, .120, gap=.006, ear=.006, w=.016, h=.010)
    b.box(0, -.060, -.020, .034, .104, .044, W, pitch=-15)
    b.box(0, -.075, -.018, .038, .016, .048, M, pitch=-15, tile=RUBBER)
    b.box(0, .010, -.200, .044, .062, .220, W)             # wooden stock
    b.box(0, -.020, -.320, .046, .100, .026, M)
    b.box(0, -.032, -.318, .048, .014, .030, A)
    for s in (-1, 1):
        b.cyl((s * .026, -.030, .400), (s * .026, .050, .300), .006, .006, M, 12)  # bipod legs
        b.box(s * .026, .052, .296, .014, .010, .014, M)
    trig_guard(b, .022, -.013, length=.044, depth=.032, w=.008, thick=.005)
    sling_loop(b, 0, -.072, -.220, r=.010, t=.0032)
    b.box(.0266, .022, .100, .002, .006, .080, G)
    b.grip = Vector((0, -.050, -.020))
    b.fore = Vector((0, .006, .250))
    return b, .72


def cinder():
    b = Build()                                            # Remington 870, blued + walnut
    b.finish, b.wood_tile = BLUED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.tube(0, .034, .020, .430, .0125, M, 14)              # barrel
    b.box(0, .050, .225, .010, .006, .390, M)              # vent rib
    for k in range(6):
        b.box(0, .0545, .090 + k * .056, .006, .002, .030, M, tile=RUBBER)
    b.tube(0, .010, .040, .330, .0125, M, 14)              # magazine tube
    b.tube(0, .010, .322, .344, .0145, A, 12)              # magazine cap
    b.box(0, .022, .020, .044, .060, .210, M)              # receiver
    b.box(.0225, .030, .060, .003, .020, .050, M, tile=RUBBER)   # ejection port
    b.box(0, .020, .205, .046, .040, .120, W)              # pump forend
    for k in range(5):
        b.box(0, .020, .158 + k * .024, .048, .042, .010, W, tile=CHECKER)
    for s in (-1, 1):
        b.box(s * .020, -.004, .150, .004, .010, .160, M, tile=STAINLESS)   # action bars
    b.box(0, .006, -.020, .032, .098, .040, W, pitch=-18)  # wrist
    b.box(0, .000, -.110, .040, .060, .170, W, pitch=4)    # stock
    b.box(0, -.026, -.200, .042, .104, .024, M)            # butt plate
    b.box(0, -.040, -.198, .044, .014, .028, A)
    b.box(0, .060, .420, .005, .008, .008, A)              # bead
    b.sight_front = Vector((0, .066, .420))
    rear_sight(b, .052, -.060, gap=.010, ear=.005, w=.018, h=.006)
    trig_guard(b, .040, -.008, length=.046, depth=.032, w=.008, thick=.005)
    sling_loop(b, 0, -.072, -.170, r=.010, t=.0032)
    sling_loop(b, 0, .010, .332, r=.010, t=.0032)
    b.box(.0226, .026, .060, .002, .006, .060, G)
    b.grip = Vector((0, .002, -.022))
    b.fore = Vector((0, -.006, .205))
    return b, .62


def donder():
    b = Build()                                            # AA-12, parkerized + polymer + drum
    b.finish, b.wood_tile = PARKED, CHECKER
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .024, .060, .050, .080, .260, M)              # receiver
    b.box(0, .058, .060, .044, .014, .220, M)              # top cover
    b.cyl((0, -.030, .070), (0, -.030, .130), .050, .050, M, 16, tile=PARKED)   # drum
    for k in range(6):
        a = k * math.pi / 3
        b.box(.0505 * math.cos(a), -.030 + .0505 * math.sin(a), .100, .007, .014, .066, M,
              roll=math.degrees(a) + 90, tile=WORN)
    b.cyl((0, -.030, .128), (0, -.030, .142), .034, .034, A, 16)       # drum face
    b.cyl((0, -.030, .070), (0, -.030, .060), .020, .020, M, 14, tile=RUBBER)
    b.tube(0, .036, .190, .340, .0165, M, 14, tile=STAINLESS)
    b.tube(0, .036, .328, .352, .019, A, 14)
    for s in (-1, 1):
        b.box(s * .019, .036, .338, .004, .014, .014, M, tile=RUBBER)
    rail(b, .065, -.040, .060, .022, h=.008, teeth=5)
    b.box(0, -.042, -.030, .032, .100, .042, M, pitch=-14, tile=POLYMER)   # grip
    b.box(0, -.056, -.027, .036, .016, .046, M, pitch=-14, tile=RUBBER)
    b.box(0, .012, -.150, .040, .056, .120, M, tile=POLYMER)               # stock
    b.box(0, .014, -.214, .042, .100, .026, M)
    b.box(0, .002, -.212, .044, .014, .030, A)
    b.box(0, -.010, .215, .034, .064, .080, M, tile=POLYMER)               # foregrip mount
    b.box(0, -.062, .215, .026, .056, .060, W, tile=CHECKER)               # wooden foregrip
    b.box(0, .062, .300, .008, .016, .010, M)              # front sight
    b.box(0, .075, .300, .004, .012, .005, M)
    b.sight_front = Vector((0, .082, .300))
    rear_sight(b, .065, .150, gap=.006, ear=.006, w=.016, h=.010)
    trig_guard(b, .020, -.016, length=.050, depth=.034, w=.008, thick=.005)
    sling_loop(b, 0, .000, -.170, r=.010, t=.0032)
    b.box(.0256, .026, .100, .002, .006, .090, G)
    b.grip = Vector((0, -.045, -.034))
    b.fore = Vector((0, -.068, .215))
    return b, .60


def reiger():
    b = Build()                                            # DSR-50, parkerized + walnut
    b.finish, b.wood_tile = PARKED, WALNUT
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    b.box(0, .022, .060, .040, .056, .300, W)              # stock bed
    b.tube(0, .034, .080, .520, .011, M, 14, tile=STAINLESS)   # barrel
    b.tube(0, .034, .495, .534, .014, A, 14)               # muzzle brake
    for k in range(3):
        b.box(0, .034, .502 + k * .012, .026, .006, .005, M, tile=RUBBER)
    b.box(0, .020, .430, .022, .016, .090, M)              # barrel shroud
    b.box(0, .030, .080, .036, .050, .180, M)              # receiver
    b.box(.0225, .034, .110, .004, .020, .050, M, tile=RUBBER)   # ejection port
    b.cyl((0, .084, .010), (0, .084, .230), .019, .019, M, 14, tile=RUBBER)    # scope tube
    b.cyl((0, .084, .222), (0, .084, .250), .024, .024, M, 14)                 # objective
    b.cyl((0, .084, .250), (0, .084, .258), .021, .021, A, 14)
    b.cyl((0, .084, -.012), (0, .084, .010), .021, .021, A, 14)                # eyepiece
    b.cyl((0, .104, .100), (0, .116, .100), .011, .011, A, 12)                 # elevation turret
    b.cyl((.018, .084, .100), (.034, .084, .100), .011, .011, A, 12)           # windage turret
    for z in (.040, .190):
        b.box(0, .062, z, .016, .028, .016, M)
        b.box(0, .062, z, .020, .008, .020, M, tile=RUBBER)
    b.box(.026, .034, .100, .034, .012, .030, M)           # bolt handle
    b.cyl((.044, .028, .100), (.050, .028, .100), .010, .010, A, 12)   # bolt knob
    b.box(0, -.050, .030, .034, .098, .042, W, pitch=-16)  # grip
    b.box(0, -.066, .032, .038, .016, .046, M, pitch=-16, tile=RUBBER)
    b.box(0, .004, -.200, .042, .060, .240, W)             # stock
    b.box(0, .040, -.140, .036, .024, .120, W)             # cheek riser
    b.box(0, -.026, -.326, .044, .112, .026, M)            # butt plate
    b.box(0, -.040, -.324, .046, .014, .030, A)
    b.box(0, .052, .480, .007, .016, .012, M)              # front sight
    b.box(0, .063, .480, .004, .010, .005, M)
    b.sight_front = Vector((0, .069, .480))
    rear_sight(b, .058, .090, gap=.006, ear=.006, w=.016, h=.010)
    for s in (-1, 1):
        b.cyl((s * .022, -.026, .430), (s * .030, .048, .360), .005, .005, M, 12)   # bipod legs
        b.box(s * .030, .050, .356, .012, .010, .014, M)
    trig_guard(b, .026, -.006, length=.046, depth=.032, w=.008, thick=.005)
    sling_loop(b, 0, -.072, -.220, r=.010, t=.0032)
    b.box(.0206, .024, .130, .002, .005, .090, G)
    b.grip = Vector((0, -.050, .022))
    b.fore = Vector((0, .000, .200))
    return b, .86


def msmc():
    b = Build()
    b.finish, b.wood_tile = PARKED, POLYMER
    M = METAL
    # Short receiver, grip-fed magazine, hinged foregrip and twin stock rails.
    b.box(0,.026,.057,.046,.054,.262,M)
    b.box(0,.049,.044,.038,.020,.222,M,tile=BLUED)
    b.box(0,.002,.112,.043,.033,.132,WOOD)
    b.box(0,-.045,.001,.038,.107,.054,WOOD,pitch=-6)
    magazine(b,-.006,-.084,.060,.030,.041,mat=M,base=ACCENT)
    trig_guard(b,.050,-.012,length=.054,depth=.032)
    b.box(0,-.043,.136,.030,.084,.040,WOOD,pitch=9)
    for j in range(5):
        b.box(0,-.024-j*.014,.136+j*.002,.032,.006,.043,M,pitch=9,tile=RUBBER)
    for s in (-1,1):
        for j in range(5):
            b.box(s*.023,.029,.092+j*.019,.004,.021,.010,M,pitch=-18,tile=RUBBER)
        b.box(s*.018,.026,-.128,.009,.017,.127,M,tile=WORN)
        b.box(s*.022,.015,-.066,.008,.040,.021,M,tile=BLUED)
        b.box(s*.019,-.050,.002,.003,.064,.033,M,pitch=-6,tile=RUBBER)
        b.box(s*.024,.042,.018,.004,.006,.029,GLOW)
    b.box(0,-.011,-.194,.042,.123,.028,WOOD,pitch=6)
    b.box(0,-.012,-.207,.044,.120,.012,M,pitch=6,tile=RUBBER)
    b.tube(0,.031,.18,.224,.011,M)
    b.tube(0,.031,.211,.238,.015,M,tile=BLUED)
    rail(b,.059,-.046,.134,.025,teeth=12)
    rear_sight(b,.059,-.05,h=.014)
    front_sight(b,.053,.165,h=.018)
    b.grip=Vector((0,-.045,0))
    b.fore=Vector((0,-.042,.136))
    return b,.48


# Radius to receiver skin, fastener line, rear and front pin positions.
RECEIVERS = {
    "op12": (.013,.032,-.005,.098), "k12": (.012,.034,.002,.105),
    "wolf": (.010,.018,-.028,.013), "spark": (.020,.024,-.042,.085),
    "duin": (.019,.026,.014,.137), "vespers": (.021,.027,-.035,.112),
    "brak": (.020,.033,-.047,.118), "peel": (.020,.021,-.039,.101),
    "eclipse": (.026,.025,-.054,.129), "cinder": (.022,.018,-.060,.073),
    "donder": (.025,.035,-.044,.114), "reiger": (.020,.025,-.056,.109),
    "msmc": (.023,.025,-.046,.066)
}


def furniture(b, name):
    x,y,start,end = RECEIVERS[name]
    # Machined inset with contrasting bevel, socket screws and witness marks.
    for s in (-1,1):
        centre=(start+end)/2
        span=end-start
        b.box(s*x,y,centre,.003,.013,span*.69,METAL,tile=BLUED)
        b.box(s*(x+.0015),y+.005,centre,.001,.0017,span*.62,METAL,tile=WORN)
        for z in (start,end):
            b.cyl((s*x,y,z),(s*(x+.0025),y,z),.005,.0045,METAL,10,tile=STAINLESS)
            b.cyl((s*(x+.0025),y,z),(s*(x+.003),y,z),.002,.002,METAL,6,tile=RUBBER)
        for j in range(3):
            b.box(s*(x+.0016),y-.001,start+span*(.24+j*.075),.001,.005,.002,METAL,pitch=22,tile=BRASS_WORN)
    _,h,z=b.sight_front
    b.box(0,h-.003,z-.003,.003,.003,.002,GLOW)


GUNS = [op12, k12, wolf, spark, duin, vespers, brak, peel, eclipse, cinder, donder, reiger, msmc]


def make(name, builder):
    b, target = builder()
    furniture(b,name)
    b.scale_z(target)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(b.v, [], b.f)
    for mat in ORDER:
        mesh.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    mesh.update()
    for poly, index in zip(mesh.polygons, b.m):
        poly.material_index = index
    # Export the atlas tile per face as a neutral UV marker: u = (tile + .5) / 16,
    # v = .5 (V-flip proof). OplooGunAtlas.RewriteUv reads it and projects real UVs.
    layer = mesh.uv_layers.new(name="Tile")
    for poly, tile in zip(mesh.polygons, b.t):
        for loop_index in poly.loop_indices:
            layer.data[loop_index].uv = ((tile + 0.5) / 16.0, 0.5)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.rotation_euler = (math.radians(90), 0, 0)
    # Make sure every face points outwards.
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    for poly in obj.data.polygons:
        poly.use_smooth = True
    # Bevel + weighted normals (harden_normals keeps large flats dead flat and
    # blends the bevel strips into them).
    bev = obj.modifiers.new("Bevel", 'BEVEL')
    bev.width = BEVEL_WIDTH
    bev.segments = BEVEL_SEGMENTS
    bev.limit_method = 'ANGLE'
    bev.angle_limit = math.radians(BEVEL_ANGLE)
    bev.use_clamp_overlap = True
    bev.harden_normals = True
    wn = obj.modifiers.new("WeightedNormal", 'WEIGHTED_NORMAL')
    wn.keep_sharp = True
    wn.weight = 50
    bpy.ops.object.modifier_apply(modifier="Bevel")
    bpy.ops.object.modifier_apply(modifier="WeightedNormal")
    return obj, b


def fix_obj(path):
    """Rewrite the OBJ so the four usemtl blocks appear in the fixed order."""
    with open(path, "r", encoding="utf-8", newline="") as f:
        lines = f.read().splitlines()
    head = []
    blocks = {name: [] for name in ORDER}
    cur = None
    for line in lines:
        s = line.strip()
        if not s:
            continue
        if s.startswith("usemtl"):
            cur = s.split(None, 1)[1].strip()
            continue
        if s.startswith("f "):
            if cur not in blocks:
                raise RuntimeError(f"{path}: unexpected material {cur!r}")
            blocks[cur].append(line)
        elif cur is None:
            head.append(line)
    for name in ORDER:
        if not blocks[name]:
            raise RuntimeError(f"{path}: no faces for {name}")
    out = list(head)
    for name in ORDER:
        out.append(f"usemtl {name}")
        out.extend(blocks[name])
    # keep the mtllib/usemtl ordering deterministic for Unity's importer
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    for fn in GUNS:
        name = fn.__name__
        obj, b = make(name, fn)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        path = os.path.join(OUT, name + ".obj")
        bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True,
                              export_materials=True, export_normals=True,
                              export_uv=True, apply_modifiers=False,
                              forward_axis='NEGATIVE_Z', up_axis='Y')
        fix_obj(path)
        faces = len(obj.data.polygons)
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        print(f"GUN {name}: {faces} faces ({tris} tris) -> {path}")
        print("RIG %s: sight=%.4f,%.4f,%.4f grip=%.4f,%.4f,%.4f fore=%.4f,%.4f,%.4f" % (
            name, b.sight_front.x, b.sight_front.y, b.sight_front.z,
            b.grip.x, b.grip.y, b.grip.z, b.fore.x, b.fore.y, b.fore.z))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("saved", BLEND)


main()
