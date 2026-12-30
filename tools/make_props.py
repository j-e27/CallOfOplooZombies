"""Blender props for Oploo: the four zombie-drop pickups and the Juggernog machine.

Run:  blender --background --python tools/make_props.py
Writes Resources/Items/{instakill,doublepoints,nuke,maxammo}.obj and
Resources/Props/juggernog.obj. Same four material slots as the guns
(Metal, Wood, Brass, Glow) so the game can dress them with its own materials.
"""
import bpy
import math
import os
import sys
from mathutils import Vector, Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ITEMS = os.path.join(ROOT, "Game", "Assets", "Resources", "Items")
PROPS = os.path.join(ROOT, "Game", "Assets", "Resources", "Props")
BLEND = os.path.join(ROOT, "tools", "oplooprops.blend")
METAL, WOOD, ACCENT, GLOW = 0, 1, 2, 3


class Build:
    def __init__(self):
        self.v, self.f, self.m = [], [], []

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

    def cyl(self, p0, p1, r0, r1, mat, seg=14, cap=True):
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

    def sphere(self, c, r, mat, seg=12, rings=7, squash=(1, 1, 1)):
        base = len(self.v)
        for i in range(rings + 1):
            t = math.pi * i / rings
            for j in range(seg):
                p = 2 * math.pi * j / seg
                self.v.append((c[0] + r * squash[0] * math.sin(t) * math.cos(p),
                               c[1] + r * squash[1] * math.cos(t),
                               c[2] + r * squash[2] * math.sin(t) * math.sin(p)))
        for i in range(rings):
            for j in range(seg):
                a = base + i * seg + j
                b = base + i * seg + (j + 1) % seg
                c2 = base + (i + 1) * seg + (j + 1) % seg
                d = base + (i + 1) * seg + j
                self.f.append((a, b, c2, d))
                self.m.append(mat)

    def scale_to(self, target):
        hi = max(max(abs(v[0]), abs(v[1]), abs(v[2])) for v in self.v)
        if hi < 1e-6:
            return
        k = target / hi
        self.v = [(x * k, y * k, z * k) for x, y, z in self.v]


def instakill():
    b = Build()
    b.sphere((0,.042,0),.087,WOOD,18,11,(1,1.04,1.08))
    b.sphere((0,-.034,.036),.058,WOOD,14,9,(1,.91,.86))
    for s in (-1,1):
        b.sphere((s*.035,.015,.082),.031,METAL,16,9,(1,.92,.54))
        b.sphere((s*.035,.015,.098),.009,GLOW,12,7,(.78,1.05,.55))
        b.box(s*.035,.042,.085,.064,.013,.022,WOOD,roll=s*19)
        b.sphere((s*.062,-.01,.058),.018,ACCENT,12,6,(1,.65,1.2))
        b.cyl((s*.063,-.012,.059),(s*.039,-.04,.061),.013,.009,WOOD)
    # A broken hairline through the brow.
    crack=[(.01,.119,.047),(.018,.1,.07),(.005,.092,.08),(.022,.067,.091),(.019,.055,.094)]
    for a,bp in zip(crack,crack[1:]):
        b.cyl(a,bp,.0024,.0016,METAL,5)
    b.sphere((0,-.055,.075),.049,METAL,16,7,(1,.5,.23))
    for s in (-1,1):
        b.sphere((s*.056,-.014,.06),.022,WOOD)
    b.box(0,-.016,.087,.015,.022,.009,METAL)
    for j in range(-3,4):
        b.box(.013*j,-.066+.001*j*j,.077-.0018*j*j,.011,.024,.016,ACCENT)
    # Jaw hinges, a second tooth row and the split nasal cavity.
    for s in (-1, 1):
        b.box(.048*s,-.047,.041,.016,.063,.029,WOOD,roll=-s*13)
        b.sphere((s*.008,-.021,.091),.010,METAL,squash=(.82,1.34,.62))
    b.sphere((0,-.082,.054),.046,WOOD,16,7,(1,.3,.64))
    for j in range(-3,4):
        b.box(.013*j,-.045+.001*j*j,.084-.0018*j*j,.011,.014,.013,ACCENT)
    return b, .42


def doublepoints():
    b = Build()
    # Double-sided enamel medallion. The numeral reads from either side.
    b.cyl((0,0,-.022),(0,0,.022),.125,.125,ACCENT,32)
    for s in (-1,1):
        b.cyl((0,0,s*.022),(0,0,s*.028),.11,.106,METAL,32)
        # Copper sunburst sunk into a concentric enamel field.
        for j in range(24):
            a=j*math.pi/12
            b.cyl((.081*math.cos(a),.081*math.sin(a),s*.028),
                  (.101*math.cos(a),.101*math.sin(a),s*.028),.001,.004,ACCENT,5)
        for j in range(12):
            a=(j+.25)*math.pi/6
            b.sphere((.096*math.cos(a),.096*math.sin(a),s*.028),.004,WOOD,6,4)
        # Slanted middle stroke distinguishes the two from a squared-off five.
        for y in (-.048,.048):
            b.box(-s*.033,y,s*.034,.062,.015,.013,GLOW)
        b.box(-s*.010,.031,s*.034,.016,.039,.013,GLOW)
        b.box(-s*.033,-.014,s*.034,.016,.076,.013,GLOW,roll=-s*40)
        for j in (-1,1):
            b.box(s*.042,0,s*.031,.014,.078,.012,GLOW,roll=42*j)
    # Milled edge and two raised gold rims.
    for j in range(40):
        a=j*math.pi/20
        b.box(.125*math.cos(a),.125*math.sin(a),0,.009,.009,.038,WOOD,roll=9*j)
    for s in (-1,1):
        for j in range(32):
            def rim(k):
                a=k*math.pi/16
                return (.107*math.cos(a),.107*math.sin(a),s*.028)
            b.cyl(rim(j),rim(j+1),.003,.003,ACCENT,6)
    return b, .46


def nuke():
    b = Build()
    b.sphere((0,.029,0),.07,WOOD,16,10,(1,1.35,1))
    b.cyl((0,-.11,0),(0,0,0),.021,.062,METAL)
    for y,r in ((.021,.073),(.046,.072),(-.113,.048)):
        b.cyl((0,y,0),(0,y+.01,0),r,r,ACCENT,20)
    b.cyl((0,.108,0),(0,.124,0),.034,.024,METAL,20)
    b.cyl((0,.124,0),(0,.133,0),.019,.016,GLOW,16)
    for j in range(12):
        a=j*math.pi/6
        b.sphere((.072*math.cos(a),.038,.072*math.sin(a)),.0035,METAL,6,4)
        b.cyl((.073*math.cos(a),.06,.073*math.sin(a)),
              (.06*math.cos(a),.083,.06*math.sin(a)),.002,.001,ACCENT,5)
    for s in (-1,1):
        b.cyl((0,-.008,s*.061),(0,-.008,s*.068),.037,.036,METAL,24)
    for angle in range(0,180,45):
        b.box(0,-.086,0,.115,.062,.007,ACCENT,yaw=angle)
    # Finned tail and a trefoil on each side of the casing.
    for s in (-1,1):
        b.cyl((0,-.093,s*.067),(0,-.039,s*.047),.006,.004,GLOW)
        b.cyl((0,-.008,s*.065),(0,-.008,s*.073),.033,.032,ACCENT,24)
        for j in range(3):
            a=2*math.pi*j/3
            b.cyl((.01*math.sin(a),-.008+.01*math.cos(a),s*.074),
                  (.025*math.sin(a),-.008+.025*math.cos(a),s*.074),.005,.012,METAL,8)
        b.sphere((0,-.008,s*.074),.005,METAL)
    return b, .48


def maxammo():
    b = Build()                                      # ammunition crate with loose rounds
    b.box(0, -.02, 0, .24, .12, .17, WOOD)                        # crate body
    b.box(0, .045, 0, .245, .022, .175, METAL)                    # lid
    b.box(0, -.02, 0, .026, .126, .176, METAL)                    # strap
    b.box(0, -.088, 0, .05, .012, .04, ACCENT)                    # latch
    for k in range(4):
        x = -.078 + k * .052
        b.cyl((x, .05, .03), (x, .125, .03), .013, .013, ACCENT, 8)     # bullets
        b.cyl((x,.115,.03),(x,.12,.03),.0135,.0135,METAL,12)
        b.cyl((x,.125,.03),(x,.132,.03),.013,.008,ACCENT,12)
        b.cyl((x,.132,.03),(x,.153,.03),.008,.002,ACCENT,12)
        b.cyl((x,.06,.03),(x,.068,.03),.015,.015,METAL,12)
    for s in (-1,1):
        b.box(s*.095,-.016,0,.018,.144,.183,METAL)
        b.box(s*.095,.023,.093,.027,.039,.011,ACCENT)
        b.box(0,-.016,s*.09,.137,.087,.009,METAL)
        for x in (-.032,0,.032):
            b.box(x,-.025,s*.096,.017,.034,.005,GLOW)
            b.box(x,-.049,s*.096,.021,.005,.005,ACCENT)
            b.cyl((x,-.005,s*.096),(x,.014,s*.096),.008,.001,GLOW,8)
        for y in (-.074,.042):
            b.box(0,y,s*.088,.244,.009,.01,METAL)
        for y in (-.054,-.032,-.01,.012):
            b.box(s*.121,y,0,.008,.01,.115,METAL)
    # Reinforced corners, rivets and a folded bail handle.
    for s in (-1,1):
        for x in (-.095,.095):
            for y in (-.066,.022):
                b.sphere((x,y,s*.096),.005,ACCENT,8,4)
        b.cyl((s*.064,.054,-.032),(s*.064,.095,-.032),.007,.007,ACCENT)
    b.cyl((-.064,.095,-.032),(.064,.095,-.032),.009,.009,METAL)
    return b, .52


def juggernog():
    b = Build()                                      # red vending machine, front toward +Z
    w, h, d = .96, 1.92, .70
    b.box(0, h / 2 - .06, d / 2, w, h - .12, d, METAL)             # cabinet body
    b.box(0, .06, d / 2 - .01, w + .04, .14, d + .06, GLOW)        # glowing base seam
    b.box(0, h - .02, d / 2, w + .06, .16, d + .05, METAL)         # top cap
    b.box(0, h + .10, d / 2, w - .10, .16, d - .12, WOOD)          # marquee sign
    b.box(0, h + .10, d - .055, w - .16, .13, .03, GLOW)           # lighted marquee
    b.box(0, h - .16, d - .02, w - .12, .05, .04, ACCENT)          # top trim
    for s in (-1, 1):
        b.box(s * (w / 2 + .01), h / 2 - .06, d / 2, .045, h - .18, d + .02, METAL)   # corner posts
        b.box(s * .30, .62, d - .03, .055, .70, .05, GLOW)         # bottle window lights
    b.box(0, .62, d - .015, .56, .78, .02, METAL)                  # door inset
    b.cyl((0, .60, d - .03), (0, .60, d + .02), .072, .072, GLOW, 16)  # bottle roundel
    b.cyl((0, .60, d + .02), (0, .60, d + .045), .045, .04, ACCENT, 16)
    b.box(0, .36, d + .03, .30, .10, .05, ACCENT)                  # price plate
    b.box(0, .10, d + .015, .52, .17, .10, METAL)                  # dispenser opening
    b.box(0, .10, d + .02, .40, .10, .08, WOOD)                    # shelf inside
    b.box(0, -.20, d + .01, .30, .34, .04, METAL, pitch=8)         # dispensing flap
    for k in range(3):
        b.box(0, h - .34 - k * .07, d + .01, .40, .022, .035, ACCENT)  # vents
    b.box(0, -.42, d + .03, .34, .05, .07, GLOW)                   # foot light
    b.box(-.34, .42, d + .035, .05, .30, .03, ACCENT)              # coin panel
    b.box(-.34, .50, d + .045, .03, .03, .03, GLOW)
    return b, 1.0


def make(name, builder, folder, use_materials=True):
    b, target = builder()
    b.scale_to(target)
    used = set(b.m)
    for mat in (0, 1, 2, 3):
        if mat not in used:
            b.box(0, 0, 0, .006, .006, .006, mat)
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
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    path = os.path.join(folder, name + ".obj")
    bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True, export_materials=use_materials,
                          export_normals=True, export_uv=False, apply_modifiers=False,
                          forward_axis='NEGATIVE_Z', up_axis='Y')
    print(f"PROP {name}: {len(obj.data.polygons)} faces -> {path}")
    return obj


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(ITEMS, exist_ok=True)
    for fn in (instakill, doublepoints, nuke, maxammo):
        make(fn.__name__, fn, ITEMS)
    if "--drops-only" in sys.argv:
        return
    os.makedirs(PROPS, exist_ok=True)
    make("juggernog", juggernog, PROPS)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("saved", BLEND)


main()
