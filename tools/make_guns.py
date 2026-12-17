"""Build the Oploo weapon meshes in Blender and export one OBJ per gun.

Run:  blender --background --python tools/make_guns.py

Coordinates while modelling: +x right, +y up, +z toward the muzzle, origin at the
grip. Each gun is scaled so its length matches the same "blaster unit" the old
primitive guns used (the view parents them under a 0.36 scale), then rotated so
the OBJ export (forward -Z, up Y) reaches Unity as muzzle +Z, up +Y.
Material slots are always [Metal, Wood, Accent, Glow] so the game can dress the
four submeshes with its own materials.
"""
import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Game", "Assets", "Resources", "Weapons")
BLEND = os.path.join(ROOT, "tools", "opluguns.blend")

METAL, WOOD, ACCENT, GLOW = 0, 1, 2, 3


class Build:
    def __init__(self):
        self.v = []
        self.f = []
        self.m = []

    def box(self, cx, cy, cz, sx, sy, sz, mat, pitch=0.0, yaw=0.0, roll=0.0):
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
        for q in [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]:
            self.f.append(tuple(base + i for i in q))
            self.m.append(mat)

    def cyl(self, p0, p1, r0, r1, mat, seg=12, cap=True):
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
        for i in range(seg):
            j = (i + 1) % seg
            A, B, C, D = base + 2 * i, base + 2 * i + 1, base + 2 * j, base + 2 * j + 1
            self.f.append((A, C, D, B))
            self.m.append(mat)
        if cap:
            c0 = len(self.v)
            self.v.append(tuple(p0))
            c1 = len(self.v)
            self.v.append(tuple(p1))
            for i in range(seg):
                j = (i + 1) % seg
                self.f.append((c0, base + 2 * j, base + 2 * i))
                self.m.append(mat)
                self.f.append((c1, base + 2 * i + 1, base + 2 * j + 1))
                self.m.append(mat)

    def tube(self, x, y, z0, z1, r, mat, seg=12):
        self.cyl((x, y, z0), (x, y, z1), r, r, mat, seg)

    def scale_z(self, target):
        lo = min(v[2] for v in self.v)
        hi = max(v[2] for v in self.v)
        span = max(hi - lo, 1e-6)
        k = target / span
        self.v = [(x * k, y * k, z * k) for x, y, z in self.v]


def trigger(b, z=0.0, y=-0.03, w=0.008):
    b.box(0, y, z, w, w * 2.2, w, ACCENT)
    b.box(0, y - w * 1.2, z, w * 3.4, w * 0.7, w * 4.0, METAL)


def op12():
    b = Build()
    b.box(0, .033, .070, .026, .030, .180, METAL)          # slide
    b.box(0, .011, .020, .025, .022, .150, METAL)          # frame
    b.tube(0, .031, .155, .215, .0075, ACCENT)             # barrel
    b.tube(0, .031, .205, .222, .0105, METAL)              # muzzle crown
    b.box(0, -.055, -.024, .028, .100, .042, METAL, pitch=-13)   # grip
    b.box(-.0145, -.052, -.022, .004, .082, .034, WOOD, pitch=-13)
    b.box(.0145, -.052, -.022, .004, .082, .034, WOOD, pitch=-13)
    trigger(b, .052, -.004)
    b.box(0, .049, .158, .005, .007, .010, METAL)          # front sight
    b.box(0, .049, -.012, .014, .007, .012, METAL)         # rear sight
    b.box(0, .040, -.040, .012, .018, .016, ACCENT)        # hammer
    b.box(.0134, .034, .060, .0025, .006, .060, GLOW)      # charge strip
    return b, .42


def k12():
    b = Build()                                            # service pistol, 1911 flavour
    b.box(0, .034, .085, .024, .028, .190, METAL)
    b.box(0, .012, .030, .024, .020, .165, METAL)
    b.tube(0, .032, .175, .215, .007, ACCENT)
    b.box(0, -.055, -.030, .027, .105, .040, WOOD, pitch=-15)
    b.box(0, -.055, -.030, .029, .078, .030, ACCENT, pitch=-15)
    trigger(b, .050, -.004)
    b.box(0, .049, .150, .0045, .006, .009, METAL)
    b.box(0, .048, -.020, .015, .006, .010, METAL)
    b.box(.0126, .034, .070, .0022, .005, .070, GLOW)
    return b, .44


def wolf():
    b = Build()                                            # .44 revolver
    b.box(0, .036, .075, .020, .026, .150, METAL)          # top strap / barrel rib
    b.tube(0, .030, .050, .210, .0105, METAL, 14)          # barrel
    b.box(0, .030, .120, .022, .012, .150, METAL)          # vent rib
    b.cyl((0, .004, -.010), (0, .004, .044), .024, .024, ACCENT, 14)   # cylinder
    for k in range(6):
        a = k * math.pi / 3
        b.cyl((.0245 * math.cos(a), .004 + .0245 * math.sin(a), -.006),
              (.0245 * math.cos(a), .004 + .0245 * math.sin(a), .040), .0035, .0035, METAL, 6)
    b.box(0, .014, -.006, .018, .030, .070, METAL)         # frame
    b.box(0, -.050, -.040, .024, .098, .036, WOOD, pitch=-18)
    b.box(0, .052, -.038, .010, .022, .018, ACCENT)        # hammer spur
    trigger(b, .012, -.006)
    b.box(0, .058, .190, .006, .008, .010, ACCENT)         # front sight
    b.box(.0115, .036, .070, .002, .005, .050, GLOW)
    return b, .44


def spark():
    b = Build()                                            # SMG, MP5 silhouette
    b.box(0, .020, .040, .040, .050, .230, METAL)          # receiver
    b.box(0, .028, .175, .034, .036, .150, METAL)          # handguard
    b.tube(0, .030, .240, .330, .0115, METAL)              # barrel
    b.tube(0, .030, .318, .336, .014, ACCENT)              # muzzle
    b.box(0, -.040, .070, .026, .150, .046, METAL, pitch=6)   # magazine
    b.box(0, -.055, .000, .032, .100, .040, METAL, pitch=-14)  # pistol grip
    b.box(0, .020, -.170, .036, .052, .150, METAL)         # stock tube
    b.box(0, -.002, -.250, .040, .100, .020, METAL)        # butt plate
    b.box(0, .052, .020, .022, .014, .120, METAL)          # top rail
    b.box(0, .072, .150, .006, .016, .008, METAL)          # front sight
    b.box(0, .070, -.060, .016, .014, .020, METAL)         # rear sight
    trigger(b, .010, -.030)
    b.box(.0205, .022, .090, .002, .006, .110, GLOW)
    return b, .56


def duin():
    b = Build()                                            # SMG, MP40 silhouette
    b.cyl((0, .026, .000), (0, .026, .250), .019, .019, METAL, 14)    # tube receiver
    b.tube(0, .026, .250, .330, .010, METAL)
    b.tube(0, .026, .320, .338, .0125, ACCENT)
    b.box(0, -.045, .075, .022, .160, .040, METAL)         # straight magazine
    b.box(0, -.050, .005, .024, .100, .036, WOOD, pitch=-14)
    b.box(0, .046, .040, .020, .012, .090, METAL)
    b.box(0, .048, .165, .006, .012, .008, METAL)
    b.box(0, .047, -.020, .016, .012, .014, METAL)
    b.box(0, .004, -.150, .026, .024, .155, METAL)         # folded wire stock
    b.box(0, -.036, -.222, .032, .086, .016, METAL)
    for s in (-1, 1):
        b.box(s * .0245, .032, .080, .003, .010, .070, GLOW if s > 0 else WOOD)
    trigger(b, .020, -.030)
    return b, .55


def vespers():
    b = Build()                                            # rifle, AK silhouette
    b.box(0, .022, .060, .042, .056, .250, METAL)          # receiver
    b.box(0, .030, .200, .036, .044, .130, WOOD)           # handguard
    b.box(0, .008, .200, .030, .014, .130, METAL)          # lower handguard lip
    b.tube(0, .034, .260, .370, .010, METAL)               # barrel
    b.box(0, .052, .290, .014, .014, .090, METAL)          # gas tube
    b.tube(0, .034, .360, .380, .014, ACCENT)              # slant brake
    b.box(0, -.040, .105, .032, .170, .060, METAL, pitch=14)  # curved magazine
    b.box(0, -.030, .150, .030, .060, .046, METAL, pitch=30)
    b.box(0, -.060, -.005, .034, .104, .042, WOOD, pitch=-16)
    b.box(0, .010, -.190, .038, .058, .200, WOOD)          # stock
    b.box(0, -.016, -.290, .040, .086, .022, METAL)
    b.box(0, .058, .350, .007, .026, .010, METAL)          # front sight post
    b.box(0, .058, .260, .014, .018, .014, METAL)
    trigger(b, .030, -.038)
    b.box(.0215, .020, .080, .002, .006, .100, GLOW)
    return b, .66


def brak():
    b = Build()                                            # modern rifle, AN-94 silhouette
    b.box(0, .022, .060, .040, .056, .260, METAL)
    b.box(0, .032, .215, .036, .040, .130, METAL)          # handguard
    b.tube(0, .034, .275, .365, .0095, METAL)
    b.tube(0, .034, .352, .378, .013, ACCENT)
    b.box(0, -.045, .085, .028, .160, .050, METAL, pitch=8)
    b.box(0, -.058, .005, .032, .102, .042, METAL, pitch=-16)
    b.box(0, .014, -.140, .040, .060, .200, METAL)         # polymer stock
    b.box(0, -.020, -.256, .042, .110, .026, METAL)
    b.box(0, .054, .040, .024, .014, .160, METAL)          # rail
    b.box(0, .072, .150, .010, .018, .030, ACCENT)         # optic
    b.box(0, .062, .240, .006, .016, .008, METAL)
    trigger(b, .018, -.032)
    b.box(.0205, .024, .090, .002, .006, .120, GLOW)
    return b, .66


def peel():
    b = Build()                                            # M16-style rifle
    b.box(0, .016, .060, .040, .052, .240, METAL)
    b.box(0, .042, .075, .028, .026, .150, ACCENT)         # carry handle
    b.box(0, .020, .210, .036, .046, .170, METAL)          # handguard
    b.tube(0, .024, .290, .410, .0085, METAL)
    b.tube(0, .024, .400, .430, .011, ACCENT)              # flash hider
    b.box(0, .058, .300, .010, .018, .010, METAL)          # front sight tower
    b.box(0, -.050, .085, .026, .150, .050, METAL, pitch=4)
    b.box(0, -.058, -.005, .030, .098, .040, WOOD, pitch=-15)
    b.box(0, .008, -.180, .038, .056, .210, WOOD)          # fixed stock
    b.box(0, -.020, -.288, .040, .092, .020, METAL)
    trigger(b, .020, -.032)
    b.box(.0205, .016, .080, .002, .006, .100, GLOW)
    return b, .68


def eclipse():
    b = Build()                                            # LMG, belt-fed silhouette
    b.box(0, .022, .060, .052, .070, .300, METAL)          # receiver
    b.box(0, -.058, .060, .046, .120, .130, ACCENT)        # ammunition box
    b.box(0, .034, .250, .042, .048, .160, METAL)          # forend
    b.tube(0, .036, .320, .500, .012, METAL)               # heavy barrel
    b.tube(0, .036, .480, .510, .017, ACCENT)              # flash hider
    b.box(0, .070, .430, .012, .026, .012, METAL)          # front sight
    b.box(0, .064, .150, .016, .022, .016, METAL)          # rear sight
    b.box(0, .078, .090, .016, .014, .180, METAL)          # carry handle
    b.box(0, -.060, -.020, .034, .104, .044, METAL, pitch=-15)
    b.box(0, .010, -.200, .044, .062, .220, WOOD)          # stock
    b.box(0, -.020, -.310, .046, .100, .024, METAL)
    for s in (-1, 1):
        b.box(s * .0340, .020, .260, .004, .010, .100, GLOW if s > 0 else METAL)
        b.cyl((s * .026, -.030, .400), (s * .026, .050, .300), .006, .006, METAL, 8)   # folded bipod leg
    trigger(b, .022, -.040)
    return b, .72


def cinder():
    b = Build()                                            # pump shotgun
    b.tube(0, .034, .020, .430, .0125, METAL, 14)          # barrel
    b.tube(0, .010, .040, .330, .0125, METAL, 14)          # magazine tube
    b.tube(0, .010, .320, .340, .014, ACCENT)
    b.box(0, .022, .020, .044, .060, .210, METAL)          # receiver
    b.box(0, .020, .205, .046, .040, .120, WOOD)           # pump forend
    for k in range(4):
        b.box(0, .020, .165 + k * .026, .048, .042, .010, METAL)
    b.box(0, .000, -.090, .040, .058, .180, WOOD, pitch=6)  # stock
    b.box(0, -.026, -.186, .042, .104, .022, METAL)
    b.box(0, .006, -.020, .032, .098, .040, WOOD, pitch=-18)   # wrist
    b.box(0, .054, .400, .008, .010, .010, ACCENT)         # bead
    trigger(b, .040, -.036)
    b.box(.0225, .026, .060, .002, .006, .080, GLOW)
    return b, .62


def donder():
    b = Build()                                            # automatic shotgun, drum fed
    b.box(0, .024, .060, .050, .080, .260, METAL)          # boxy receiver
    b.cyl((0, -.030, .070), (0, -.030, .130), .052, .052, ACCENT, 16)   # drum
    b.tube(0, .036, .190, .340, .0165, METAL, 14)
    b.tube(0, .036, .330, .350, .019, ACCENT)
    b.box(0, .074, .060, .020, .016, .180, METAL)          # top rail / shroud
    b.box(0, -.040, -.030, .034, .100, .042, METAL, pitch=-14)
    b.box(0, .012, -.150, .040, .056, .120, METAL)         # short stock
    b.box(0, -.016, -.212, .042, .092, .020, METAL)
    b.box(0, .078, .300, .008, .016, .010, METAL)
    b.box(0, .074, .150, .014, .018, .014, METAL)
    trigger(b, .020, -.044)
    b.box(.0255, .026, .100, .002, .006, .100, GLOW)
    return b, .60


def reiger():
    b = Build()                                            # bolt-action sniper
    b.box(0, .022, .060, .040, .056, .300, WOOD)           # stock bed
    b.tube(0, .034, .080, .520, .011, METAL, 14)           # barrel
    b.tube(0, .034, .495, .530, .014, ACCENT)              # muzzle brake
    b.box(0, .030, .080, .036, .050, .180, METAL)          # receiver
    b.cyl((0, .080, .020), (0, .080, .220), .019, .019, METAL, 14)     # scope tube
    b.cyl((0, .080, .212), (0, .080, .238), .024, .024, METAL, 14)     # objective bell
    b.cyl((0, .080, .000), (0, .080, .016), .021, .021, ACCENT, 14)    # eyepiece
    for z in (.060, .180):
        b.box(0, .062, z, .014, .026, .014, METAL)         # scope rings
    b.box(.026, .034, .100, .034, .012, .030, METAL)       # bolt handle
    b.box(.044, .026, .100, .012, .022, .012, ACCENT)      # bolt knob
    b.box(0, -.050, .030, .034, .098, .042, WOOD, pitch=-16)
    b.box(0, .004, -.200, .042, .060, .240, WOOD)          # stock
    b.box(0, -.026, -.316, .044, .110, .024, METAL)        # butt plate
    b.box(.030, .020, .480, .007, .014, .012, METAL)       # front sight
    trigger(b, .026, -.040)
    b.box(.0205, .024, .130, .002, .005, .110, GLOW)
    for s in (-1, 1):
        b.cyl((s * .022, -.026, .430), (s * .030, .048, .360), .005, .005, METAL, 8)
    return b, .86



def detail(name, b):
    """Second pass of small parts: ports, pins, serrations, rails, hardware."""
    M, W, A, G = METAL, WOOD, ACCENT, GLOW
    if name == "op12":
        for k in range(4):
            for s in (-1, 1):
                b.box(s * .0138, .033, -.022 + k * .010, .0035, .026, .006, A)
        b.box(.009, .0505, .085, .012, .004, .036, A)
        b.cyl((-.0165, .012, .040), (.0165, .012, .040), .004, .004, A, 8)
        b.box(0, .053, .150, .004, .004, .018, M)
    elif name == "k12":
        for k in range(3):
            for s in (-1, 1):
                b.box(s * .0128, .034, -.020 + k * .011, .0035, .024, .007, A)
        b.box(.008, .0495, .095, .011, .004, .034, A)
        b.cyl((-.0155, .013, .050), (.0155, .013, .050), .0038, .0038, A, 8)
        b.box(-.014, .030, .020, .004, .008, .022, A)
    elif name == "wolf":
        b.cyl((0, .020, .055), (0, .020, .210), .0045, .0045, M, 8)
        b.box(0, .006, .060, .012, .012, .030, M)
        b.box(.0, .050, .040, .010, .004, .004, A)
    elif name == "spark":
        for k in range(3):
            for s in (-1, 1):
                b.box(s * .0172, .028, .150 + k * .042, .003, .014, .022, A)
        b.box(.0205, .026, .050, .004, .020, .050, A)
        b.box(-.0205, .006, .010, .006, .012, .022, A)
        b.box(0, .040, -.090, .030, .010, .030, A)
    elif name == "duin":
        b.box(.0195, .032, .140, .004, .014, .040, A)
        b.box(0, .047, .105, .014, .006, .020, A)
        b.cyl((.021, .026, .060), (.021, .032, .060), .004, .004, A, 8)
        b.box(0, .046, .270, .010, .010, .020, A)
    elif name == "vespers":
        b.box(.0215, .030, .120, .004, .016, .060, A)
        b.box(.0215, .006, .155, .004, .010, .014, A)
        b.box(0, .056, .060, .022, .012, .050, A)
        b.box(0, .050, .215, .016, .010, .100, A)
    elif name == "brak":
        for k in range(5):
            b.box(0, .062, -.020 + k * .026, .022, .004, .014, A)
        b.box(.0205, .026, .075, .004, .018, .056, A)
        b.box(-.0205, .010, .040, .004, .012, .020, A)
        b.cyl((.0205, .036, .150), (.0205, .036, .150), .006, .006, A, 8)
    elif name == "peel":
        b.box(.0205, .022, .080, .004, .016, .048, A)
        b.box(0, .046, .150, .014, .010, .030, A)
        b.box(-.0205, .044, .020, .008, .008, .020, A)
        for k in range(4):
            b.box(0, .044, .320 + k * .022, .012, .006, .012, A)
    elif name == "eclipse":
        for k in range(6):
            b.box(-.012 + k * .010, .020, .150, .004, .012, .014, A)
            b.box(0, -.058 + .130, .080 + k * .020, .048, .008, .010, A)
        b.box(.0265, .020, .120, .003, .020, .070, A)
        b.box(0, .090, .300, .012, .010, .012, M)
    elif name == "cinder":
        b.box(.0225, .034, .300, .004, .016, .060, A)
        b.box(0, .000, .330, .020, .010, .030, A)
        b.cyl((0, .006, .330), (0, .006, .400), .004, .004, A, 8)
        b.box(0, .048, .030, .016, .010, .040, A)
    elif name == "donder":
        for k in range(6):
            a = k * math.pi / 3
            b.box(.052 * math.cos(a), -.030 + .052 * math.sin(a), .100, .008, .016, .070, M,
                  roll=math.degrees(a))
        b.box(.0255, .030, .170, .004, .018, .050, A)
        b.box(0, .082, .060, .014, .006, .150, A)
    elif name == "reiger":
        b.cyl((0, .100, .120), (0, .100, .130), .013, .013, A, 10)
        b.cyl((.018, .080, .120), (.036, .080, .120), .011, .011, A, 10)
        b.box(.0205, .036, .090, .004, .016, .040, A)
        b.box(0, .070, -.060, .036, .022, .090, W)
        b.cyl((0, .034, .470), (0, .034, .520), .0135, .0135, M, 14)


GUNS = [op12, k12, wolf, spark, duin, vespers, brak, peel, eclipse, cinder, donder, reiger]


def make(name, builder):
    b, target = builder()
    detail(name, b)
    b.scale_z(target)
    bpy.ops.wm.read_factory_settings(use_empty=True) if False else None
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(b.v, [], b.f)
    for mat in ("OplooMetal", "OplooWood", "OplooBrass", "OplooGlow"):
        mesh.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    mesh.update()
    for poly, index in zip(mesh.polygons, b.m):
        poly.material_index = index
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
    return obj


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    for fn in GUNS:
        name = fn.__name__
        obj = make(name, fn)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        path = os.path.join(OUT, name + ".obj")
        bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True,
                              export_materials=True, export_normals=True,
                              export_uv=False, apply_modifiers=False,
                              forward_axis='NEGATIVE_Z', up_axis='Y')
        faces = len(obj.data.polygons)
        print(f"GUN {name}: {faces} faces -> {path}")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("saved", BLEND)


main()