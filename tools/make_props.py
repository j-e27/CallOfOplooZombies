"""Blender props for Oploo: the four zombie-drop pickups and the Juggernog machine.

Run:  blender --background --python tools/make_props.py
Writes Resources/Items/{instakill,doublepoints,nuke,maxammo}.obj and
Resources/Props/juggernog.obj. Same four material slots as the guns
(Metal, Wood, Brass, Glow) so the game can dress them with its own materials.
"""
import bpy
import math
import os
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
        b.sphere((s*.034,.017,.081),.028,METAL,12,7,(1,.91,.47))
        b.sphere((s*.034,.014,.092),.011,GLOW,10,6,(1,.65,.52))
        b.box(s*.038,.042,.083,.061,.012,.014,WOOD,roll=s*17)
        b.sphere((s*.056,-.014,.06),.022,WOOD)
    b.box(0,-.016,.087,.015,.022,.009,METAL)
    for j in range(-3,4):
        b.box(.013*j,-.066+.001*j*j,.077-.0018*j*j,.011,.024,.016,ACCENT)
    return b, .34


def doublepoints():
    b = Build()
    # Double-sided enamel medallion. The numeral reads from either side.
    b.cyl((0,0,-.022),(0,0,.022),.125,.125,ACCENT,32)
    for s in (-1,1):
        b.cyl((0,0,s*.022),(0,0,s*.028),.11,.106,METAL,32)
        for j in range(16):
            a=j*math.pi/8
            b.sphere((.096*math.cos(a),.096*math.sin(a),s*.028),.004,WOOD,6,4)
        # Slanted middle stroke distinguishes the two from a squared-off five.
        for y in (-.048,.048):
            b.box(-s*.033,y,s*.034,.062,.015,.013,GLOW)
        b.box(-s*.010,.031,s*.034,.016,.039,.013,GLOW)
        b.box(-s*.033,-.014,s*.034,.016,.079,.013,GLOW,roll=-s*40)
        for j in (-1,1):
            b.box(s*.042,0,s*.031,.014,.078,.012,GLOW,roll=42*j)
    return b, .38


def nuke():
    b = Build()
    b.sphere((0,.029,0),.07,WOOD,16,10,(1,1.35,1))
    b.cyl((0,-.11,0),(0,0,0),.021,.062,METAL)
    for y,r in ((.021,.073),(.046,.072),(-.113,.048)):
        b.cyl((0,y,0),(0,y+.01,0),r,r,ACCENT,20)
    b.cyl((0,.108,0),(0,.128,0),.032,.018,GLOW)
    for angle in range(0,180,45):
        b.box(0,-.086,0,.115,.062,.007,ACCENT,yaw=angle)
    return b, .38


def maxammo():
    b = Build()                                      # ammunition crate with loose rounds
    b.box(0, -.02, 0, .24, .12, .17, WOOD)                        # crate body
    b.box(0, .045, 0, .245, .022, .175, METAL)                    # lid
    b.box(0, -.02, 0, .026, .126, .176, METAL)                    # strap
    b.box(0, -.088, 0, .05, .012, .04, ACCENT)                    # latch
    for k in range(4):
        x = -.078 + k * .052
        b.cyl((x, .05, .03), (x, .125, .03), .013, .013, ACCENT, 8)     # bullets
        b.cyl((x, .125, .03), (x, .142, .03), .008, .008, GLOW, 8)       # tips
    for s in (-1,1):
        b.box(s*.095,-.016,0,.018,.144,.183,METAL)
        b.box(s*.095,.023,.093,.027,.039,.011,ACCENT)
        b.box(0,-.016,s*.09,.082,.014,.008,GLOW)
        b.box(0,-.016,s*.09,.014,.075,.008,GLOW)
    return b, .44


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
    os.makedirs(PROPS, exist_ok=True)
    for fn in (instakill, doublepoints, nuke, maxammo):
        make(fn.__name__, fn, ITEMS)
    make("juggernog", juggernog, PROPS)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("saved", BLEND)


main()
