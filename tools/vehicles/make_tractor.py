#!/usr/bin/env python3
"""Builds the tractor in the field: Resources/Vehicles/tractor.bytes and tractor_yellow.bytes.

A John Deere 6320 with cab and four-wheel drive. Metres, nose towards +z, the rear axle above the origin.
Wheelbase 2.40, length 4.13, tyres 18.4-34 and 13.6-24 (tractordata.com). Same file format as the cars:
see WreckModel in World/VillageLook.cs. Run it again after a change: python3 tools/vehicles/make_tractor.py
"""
import math, os, struct
from collections import defaultdict

PAINT, GLASS, TRIM, RUBBER, METAL, LAMP, RED, AMBER = range(8)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Game/Assets/Oploo/Resources/Vehicles')
SCALE = 8000.


def add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def mul(a, k): return (a[0]*k, a[1]*k, a[2]*k)
def dot(a, b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def unit(a):
    n = math.sqrt(dot(a, a))
    return mul(a, 1/n) if n > 1e-9 else (0, 0, 0)


class Model:
    def __init__(self):
        self.parts = []  # (slot, crease in degrees, triangles)

    def solid(self, slot, faces, crease=35):
        """Faces are corner lists in any order of turning. `faces` holds (corners, outward)."""
        tris = []
        for corners, out in faces:
            n = (0, 0, 0)
            for i in range(1, len(corners)-1):
                n = add(n, cross(sub(corners[i], corners[0]), sub(corners[i+1], corners[0])))
            if dot(n, out) < 0:
                corners = corners[::-1]
            for i in range(1, len(corners)-1):
                t = (corners[0], corners[i], corners[i+1])
                if dot(*(2*(cross(sub(t[1], t[0]), sub(t[2], t[0])),))) > 1e-14:
                    tris.append(t)
        self.parts.append((slot, crease, tris))

    def box(self, slot, c, size, turn=None):
        x, y, z = (size[0]/2, 0, 0), (0, size[1]/2, 0), (0, 0, size[2]/2)
        if turn:
            x, y, z = turn(x), turn(y), turn(z)
        self.slab(slot, c, x, y, z)

    def slab(self, slot, c, x, y, z):
        faces = []
        for s in (-1, 1):
            for a, b, d in ((x, y, z), (y, z, x), (z, x, y)):
                m = add(c, mul(a, s))
                faces.append(([sub(sub(m, b), d), sub(add(m, b), d), add(add(m, b), d), add(sub(m, b), d)], mul(a, s)))
        self.solid(slot, faces)

    def bar(self, slot, a, b, wide, deep, up=(0, 1, 0)):
        """A beam from a to b; `deep` is measured along `up` as far as that stands square to it."""
        z = mul(sub(b, a), .5)
        side = unit(cross(up, z))
        top = unit(cross(z, side))
        self.slab(slot, mul(add(a, b), .5), mul(side, wide/2), mul(top, deep/2), z)

    def tube(self, slot, points, radius, sides=10, caps=True):
        rings = []
        x = None
        for i, p in enumerate(points):
            way = unit(sub(points[min(i+1, len(points)-1)], points[max(i-1, 0)]))
            if x is None:
                x = unit(cross(way, (1, 0, 0) if abs(way[0]) < .9 else (0, 1, 0)))
            x = unit(sub(x, mul(way, dot(x, way))))
            y = cross(way, x)
            r = radius[i] if isinstance(radius, (list, tuple)) else radius
            rings.append([add(p, add(mul(x, r*math.cos(k*2*math.pi/sides)), mul(y, r*math.sin(k*2*math.pi/sides)))) for k in range(sides)])
        self.loft(slot, rings, caps)

    def loft(self, slot, rings, caps=True, crease=35):
        faces = []
        mid = [mul((sum(p[0] for p in r), sum(p[1] for p in r), sum(p[2] for p in r)), 1/len(r)) for r in rings]
        for i in range(len(rings)-1):
            n = len(rings[i])
            for k in range(n):
                q = [rings[i][k], rings[i][(k+1) % n], rings[i+1][(k+1) % n], rings[i+1][k]]
                c = mul(add(add(q[0], q[1]), add(q[2], q[3])), .25)
                faces.append((q, sub(c, mul(add(mid[i], mid[i+1]), .5))))
        if caps:
            faces.append((rings[0], sub(mid[0], mid[1])))
            faces.append((rings[-1], sub(mid[-1], mid[-2])))
        self.solid(slot, faces, crease)

    def lathe(self, slot, centre, profile, sides=40, crease=40):
        """Turned around an axle along x. The profile goes round the section: (x, radius), material on the right."""
        faces = []
        ring = [[(centre[0]+x, centre[1]+r*math.cos(a), centre[2]+r*math.sin(a)) for x, r in profile]
                for a in (k*2*math.pi/sides for k in range(sides))]
        for k in range(sides):
            a = (k+.5)*2*math.pi/sides
            for i in range(len(profile)-1):
                (x0, r0), (x1, r1) = profile[i], profile[i+1]
                n = (r0-r1, (x1-x0)*math.cos(a), (x1-x0)*math.sin(a))
                faces.append(([ring[k][i], ring[k][i+1], ring[(k+1) % sides][i+1], ring[(k+1) % sides][i]], n))
        self.solid(slot, faces, crease)

    def write(self, name):
        points, index, counts = {}, [[] for _ in range(8)], [0]*8
        for slot, crease, tris in self.parts:
            key = lambda p: tuple(round(v*SCALE) for v in p)
            limit = math.cos(math.radians(crease))
            normal = [unit(cross(sub(t[1], t[0]), sub(t[2], t[0]))) for t in tris]
            area = [cross(sub(t[1], t[0]), sub(t[2], t[0])) for t in tris]
            around = defaultdict(list)
            for i, t in enumerate(tris):
                for p in t:
                    around[key(p)].append(i)
            for i, t in enumerate(tris):
                if len({key(p) for p in t}) < 3:
                    continue
                for p in t:
                    n = (0, 0, 0)
                    for j in around[key(p)]:
                        if dot(normal[i], normal[j]) > limit:
                            n = add(n, area[j])
                    corner = key(p)+tuple(round(v*127) for v in unit(n))
                    index[slot].append(points.setdefault(corner, len(points)))
        assert len(points) < 65536
        flat = list(points)
        with open(os.path.join(OUT, name+'.bytes'), 'wb') as f:
            f.write(struct.pack('<iii', 1, len(flat), sum(map(len, index))))
            f.write(struct.pack('<8i', *map(len, index)))
            for p in flat: f.write(struct.pack('<3h', *p[:3]))
            for p in flat: f.write(struct.pack('<3b', *p[3:]))
            for part in index: f.write(struct.pack('<%dH' % len(part), *part))
        print(name, len(flat), 'corners', sum(map(len, index))//3, 'triangles')


def turned(x=0, y=0, z=0):
    """Unity's order: first z, then x, then y."""
    rx, ry, rz = map(math.radians, (x, y, z))
    def go(p):
        a, b, c = p
        a, b = a*math.cos(rz)-b*math.sin(rz), a*math.sin(rz)+b*math.cos(rz)
        b, c = b*math.cos(rx)-c*math.sin(rx), b*math.sin(rx)+c*math.cos(rx)
        return (a*math.cos(ry)+c*math.sin(ry), b, -a*math.sin(ry)+c*math.cos(ry))
    return go


def rounded(w, low, high, z, r, steps=4, chin=.02):
    """Section of a bonnet or roof: flat below, round shoulders on top. Counted round from the lower left."""
    ring = [(-w/2+chin, low, z), (-w/2, low+chin, z)]
    for k in range(steps+1):
        a = k/steps*math.pi/2
        ring.append((-w/2+r-r*math.cos(a), high-r+r*math.sin(a), z))
    return ring+[(-x, y, z_) for x, y, z_ in ring[::-1]]


main, yellow = Model(), Model()


def wheel(side, x, y, z, R, W, rim, lugs, steer=0):
    """`side` is the outside. The tread has slanted bars that meet in an arrow in the middle."""
    tyre, gold = Model(), Model()
    c = (0, 0, 0)
    w = W/2
    tyre.lathe(RUBBER, c, [(-w*.72, rim), (-w*.94, rim+(R-rim)*.3), (-w, rim+(R-rim)*.58), (-w*.9, R-.075), (-w*.55, R-.045),
                           (0, R-.036), (w*.55, R-.045), (w*.9, R-.075), (w, rim+(R-rim)*.58), (w*.94, rim+(R-rim)*.3), (w*.72, rim)], 44)
    for s in (-1, 1):
        for k in range(lugs):
            a0 = (k+(.5 if s > 0 else 0))*2*math.pi/lugs
            sweep = .30*.825/R
            faces, rows = [], []
            for i in range(5):
                t = i/4
                across = s*w*(-.06+1.02*t)
                a = a0+sweep*(t-.5)
                top = R-.012*t*t-.03*max(0, t-.75)*4
                base = R-.06-.05*t*t
                half = (.021+.008*t)/R
                def at(r, b): return (across, r*math.cos(b), r*math.sin(b))
                rows.append([at(base, a-half*1.5), at(top, a-half), at(top, a+half), at(base, a+half*1.5)])
            tyre.loft(RUBBER, rows, True, 30)
    # Dished rim with a flange on both sides, a disc near the outside and eight bolts.
    o = side
    def face(p): return [(o*x_, r) for x_, r in p] if o > 0 else [(o*x_, r) for x_, r in p][::-1]
    f = w*.76
    gold.lathe(PAINT, c, face([(-f, rim-.02), (-f, rim+.018), (-f+.03, rim+.005)]), 36)
    gold.lathe(PAINT, c, face([(f-.03, rim+.005), (f, rim+.018), (f+.006, rim-.008), (f-.035, rim-.03), (.02, rim-.055), (.02, rim*.66), (.055, rim*.56), (.055, rim*.24)][::1]), 36)
    gold.lathe(PAINT, c, face([(.055, rim*.24), (.03, rim*.24), (-.06, rim*.6), (-f+.05, rim-.05), (-f, rim-.02)]), 36)
    gold.lathe(PAINT, c, face([(.05, rim*.3), (.10, rim*.27), (.115, rim*.14), (.115, 0)]), 20)
    for k in range(8):
        a = k*math.pi/4
        p = (o*.055, rim*.42*math.cos(a), rim*.42*math.sin(a))
        tyre.tube(METAL, [p, add(p, (o*.028, 0, 0))], .017, 6)
    turn = turned(0, steer, 0)
    for source, target in ((tyre, main), (gold, yellow)):
        for slot, crease, tris in source.parts:
            target.parts.append((slot, crease, [tuple(add(turn(p), (x, y, z)) for p in t) for t in tris]))


REAR, FRONT = .825, .605
AXLE = 2.40
LOW = FRONT-REAR  # of the front axle, seen from the rear one
for s in (-1, 1):
    wheel(s, s*.86, 0, 0, REAR, .47, .455, 21)
    wheel(s, s*.84, LOW, AXLE, FRONT, .345, .325, 18, 24)

# ---- Under the bonnet: gearbox, engine and axles. Heights are above the rear axle.
main.loft(TRIM, [rounded(.62, -.22, .42, -.42, .08), rounded(.62, -.25, .44, .9, .08)])
main.loft(TRIM, [rounded(.50, -.27, .30, .88, .06), rounded(.46, -.25, .30, 2.05, .06)])
main.box(METAL, (0, .18, 1.5), (.60, .30, .74))
for k in range(4):
    main.tube(TRIM, [(.27, .27, 1.22+k*.18), (.36, .27, 1.22+k*.18)], .045, 8)
main.tube(TRIM, [(.37, .30, 1.14), (.37, .30, 1.86)], .05, 8)
main.tube(TRIM, [(-.80, 0, 0), (.80, 0, 0)], .155, 14)
main.tube(TRIM, [(-.62, LOW, AXLE), (-.3, LOW-.01, AXLE), (.3, LOW-.01, AXLE), (.62, LOW, AXLE)], [.075, .10, .10, .075], 12)
main.tube(TRIM, [(.08, LOW-.02, AXLE-.17), (.08, LOW-.02, AXLE+.17)], .17, 14)
for s in (-1, 1):
    main.tube(TRIM, [(s*.60, LOW, AXLE), (s*.80, LOW, AXLE)], .15, 14)
    main.tube(METAL, [(s*.12, LOW+.06, AXLE+.19), (s*.6, LOW+.05, AXLE+.21)], .022, 8)
# The frame runs forward to the weights.
main.box(TRIM, (0, -.03, 2.44), (.44, .20, 1.16))
main.box(TRIM, (0, .00, 3.02), (.56, .30, .07))
for k in range(8):
    x = -.28+k*.08
    main.loft(PAINT, [[(x+dx, y, z) for y, z in ((-.17, 3.05), (-.19, 3.20), (-.12, 3.27), (.10, 3.27), (.17, 3.22), (.17, 3.05))] for dx in (-.034, .034)])

# ---- The bonnet falls towards the nose and is narrower there.
hood = [(.84, .78, .32, 1.00), (1.15, .78, .31, .985), (1.7, .74, .30, .94), (2.3, .69, .30, .875), (2.72, .655, .33, .805), (2.90, .63, .37, .755)]
main.loft(PAINT, [rounded(w, lo, hi, z, .135, 5) for z, w, lo, hi in hood])
# Black nose with the grille and two tall lamps.
nose = [rounded(.60, .18, .735, 2.89, .12, 5), rounded(.575, .18, .69, 2.965, .12, 5), rounded(.52, .20, .62, 2.995, .11, 5)]
main.loft(RUBBER, nose)
for k in range(8):
    main.box(TRIM, (0, .245+k*.042, 2.998), (.27, .014, .016))
for s in (-1, 1):
    main.slab(LAMP, (s*.205, .50, 2.982), (.05, 0, -.012*s), (0, .085, -.008), (0, 0, .025))
    main.slab(LAMP, (s*.205, .33, 2.99), (.05, 0, -.012*s), (0, .05, 0), (0, 0, .02))
# Black louvred side screens, and the yellow line that runs along the bonnet above them.
for s in (-1, 1):
    def side(z):
        for a, b in zip(hood, hood[1:]):
            if a[0] <= z <= b[0]:
                t = (z-a[0])/(b[0]-a[0])
                return [a[i]+(b[i]-a[i])*t for i in range(1, 4)]
    for a, b in ((1.02, 1.95), (2.0, 2.62)):
        q = []
        for z in (a, b):
            w, lo, hi = side(z)
            q.append((s*(w/2+.004), lo+.04, z)); q.append((s*(w/2+.004), lo+.29, z))
        main.solid(RUBBER, [([q[0], q[1], q[3], q[2]], (s, 0, 0))])
        for k in range(6):
            z0, z1 = a+.03, b-.03
            w0, lo0, _ = side(z0); w1, lo1, _ = side(z1)
            main.bar(TRIM, (s*(w0/2+.008), lo0+.065+k*.04, z0), (s*(w1/2+.008), lo1+.065+k*.04, z1), .014, .012)
    for (z0, w0, _, h0), (z1, w1, _, h1) in zip(hood, hood[1:]):
        y0, y1 = side(z0)[1]+.325, side(min(z1, 2.899))[1]+.325-(0 if z1 < 2.8 else .03)
        if z1 > 2.8: continue
        yellow.solid(PAINT, [([(s*(w0/2+.004), y0, z0), (s*(w0/2+.004), y0+.024, z0), (s*(w1/2+.004), y1+.024, z1), (s*(w1/2+.004), y1, z1)], (s, 0, 0))])
# Exhaust on the right and the air intake.
main.tube(TRIM, [(.47, .28, .99), (.50, .55, .98), (.50, 1.02, .98)], .045, 12)
main.tube(TRIM, [(.50, .85, .98), (.50, .90, .98), (.50, 1.42, .98), (.50, 1.47, .98)], [.05, .082, .082, .05], 14)
main.tube(METAL, [(.50, 1.47, .98), (.50, 1.86, .98), (.50, 1.94, .955), (.50, 1.99, .90)], .038, 12, False)
main.tube(RUBBER, [(.50, 1.86, .98), (.50, 1.94, .955), (.50, 1.985, .905)], .03, 10)

# ---- Cab. The corner posts lean in, the front window runs from the roof down to the bonnet.
FLOOR, SILL, TOP = .12, .62, 1.72
def post(x0, z0, x1, z1, wide=.07, deep=.08, lo=FLOOR, slot=RUBBER):
    for s in (-1, 1):
        main.bar(slot, (s*x0, lo, z0), (s*x1, TOP, z1), wide, deep, (0, 0, 1))
A, B, C = ((.66, .90), (.66, .76)), ((.74, .02), (.71, .02)), ((.72, -.64), (.66, -.60))
post(*A[0], *A[1]); post(*B[0], *B[1], .06, .08); post(*C[0], *C[1], .08, .09, .5)
def at(edge, y):
    t = (y-FLOOR)/(TOP-FLOOR)
    return (edge[0][0]+(edge[1][0]-edge[0][0])*t, y, edge[0][1]+(edge[1][1]-edge[0][1])*t)
def pane(corners, thick=.012, slot=GLASS):
    n = mul(unit(cross(sub(corners[1], corners[0]), sub(corners[2], corners[0]))), thick/2)
    a, b = [add(p, n) for p in corners], [sub(p, n) for p in corners]
    faces = [(a, n), (b, mul(n, -1))]
    mid = mul(add(add(corners[0], corners[1]), add(corners[2], corners[3])), .25)
    for i in range(4):
        j = (i+1) % 4
        faces.append(([a[i], a[j], b[j], b[i]], sub(mul(add(corners[i], corners[j]), .5), mid)))
    main.solid(slot, faces)
def flip(p): return (-p[0], p[1], p[2])
# Front and rear windows, and the rear quarter windows.
for edge, low in ((A, .96), (C, .80)):
    l, h = at(edge, low), at(edge, TOP-.02)
    pane([flip(l), flip(h), h, l])
for s in (-1, 1):
    m = (lambda p: p) if s > 0 else flip
    pane([m(at(B, .66)), m(at(B, TOP-.02)), m(at(C, TOP-.02)), m(at(C, .66))])
    main.bar(RUBBER, m(at(B, .66)), m(at(C, .66)), .05, .06)
# Right door closed: glass almost to the floor, with a frame.
def frame(q, slot=RUBBER):
    for i in range(4):
        main.bar(slot, q[i], q[(i+1) % 4], .035, .035, (1, 0, 0))
hi = TOP-.03
door = [at(A, .28), at(A, hi), at(B, hi), at(B, .96)]  # cut away above the mudguard
pane(door); frame(door)
main.box(METAL, (.755, .74, .12), (.03, .035, .13))
# The left one hangs wide open on the middle post, as the driver left it.
hinge = flip(at(B, 1))
swing = turned(0, -74, 0)
open_ = [add(swing(sub(flip(p), hinge)), hinge) for p in door]
pane(open_); frame(open_)
# Floor, lower front wall and dashboard, seat and wheel.
main.box(RUBBER, (0, FLOOR-.02, .30), (1.36, .07, 1.22))
main.box(TRIM, (0, .55, .87), (1.25, .86, .05))
main.box(RUBBER, (0, .80, .74), (.50, .34, .20))
main.box(RUBBER, (0, .34, -.30), (1.28, .48, .62))
main.loft(TRIM, [rounded(.48, .66, .78, -.34, .05), rounded(.50, .66, .80, .12, .05)])
main.loft(TRIM, [[(x, y, z-.10*(y-.78)) for x, y, z in ((-.23, .78, -.34), (-.23, .78, -.24), (.23, .78, -.24), (.23, .78, -.34))],
                 [(x, y, z-.10*(y-.78)) for x, y, z in ((-.20, 1.30, -.33), (-.20, 1.30, -.25), (.20, 1.30, -.25), (.20, 1.30, -.33))]])
main.tube(RUBBER, [(0, .86, .68), (0, 1.02, .52)], .03, 8)
tilt = turned(-46, 0, 0)
main.tube(RUBBER, [add((0, 1.03, .51), tilt((.19*math.cos(k*math.pi/10), .19*math.sin(k*math.pi/10), 0))) for k in range(21)], .015, 7, False)
for k in range(3):
    main.tube(RUBBER, [(0, 1.02, .52), add((0, 1.03, .51), tilt((.19*math.cos(k*2.094+.52), .19*math.sin(k*2.094+.52), 0)))], .012, 6)
# Roof with a dark edge, lamps and a flashing light.
roof = [(-.86, 1.28, 1.76, 1.82), (-.78, 1.44, 1.72, 1.88), (-.1, 1.52, 1.72, 1.915), (.72, 1.50, 1.72, 1.89), (.98, 1.40, 1.72, 1.83), (1.03, 1.28, 1.745, 1.80)]
main.loft(PAINT, [rounded(w, lo, hi, z, min(.055, (hi-lo)*.8), 4) for z, w, lo, hi in roof])
main.box(RUBBER, (0, 1.705, .08), (1.40, .05, 1.62))
for s in (-1, 1):
    main.box(RUBBER, (s*.52, 1.76, 1.02), (.25, .09, .06)); main.box(LAMP, (s*.52, 1.76, 1.053), (.21, .06, .012))
    main.box(RUBBER, (s*.50, 1.77, -.865), (.20, .09, .06)); main.box(LAMP, (s*.50, 1.77, -.898), (.17, .06, .012))
main.tube(RUBBER, [(-.58, 1.87, -.50), (-.58, 1.97, -.50)], .03, 8)
main.tube(AMBER, [(-.58, 1.96, -.50), (-.58, 2.08, -.50), (-.58, 2.11, -.50)], [.062, .058, .03], 12)
# Mirrors on long arms.
for s in (-1, 1):
    main.tube(RUBBER, [(s*.68, 1.60, .80), (s*.98, 1.58, .98)], .014, 7)
    main.slab(RUBBER, (s*1.03, 1.42, 1.0), (.095, 0, .03*s), (0, .17, 0), (-.01*s, 0, .025))
    main.slab(GLASS, (s*1.034, 1.42, .972), (.08, 0, .026*s), (0, .15, 0), (0, 0, .004))

# ---- Green mudguards over the rear wheels, black ones in front.
def guard(slot, z0, y0, r, x0, x1, a0, a1, steps, lip, steer=0):
    turn = turned(0, steer, 0)
    for s in (-1, 1):
        rows = []
        for k in range(steps+1):
            a = math.radians(a0+(a1-a0)*k/steps)
            out = lambda rr, x: add(turn((s*(x-.84) if steer else s*x, rr*math.cos(a), rr*math.sin(a))), (s*.84 if steer else 0, y0, z0))
            rows.append([out(r, x0), out(r+.03, x0+.02), out(r+.03, x1-.03), out(r+.012, x1), out(r-lip, x1), out(r-lip, x1-.02), out(r, x1-.04)])
        main.loft(slot, rows, True, 42)
guard(PAINT, 0, 0, .915, .60, 1.13, -72, 46, 16, .05)
guard(RUBBER, AXLE, LOW, .68, .68, 1.00, -62, 38, 10, .03, 24)
for s in (-1, 1):
    # Inner side of the mudguard, closed against the cab.
    arc = [(s*.61, .93*math.cos(math.radians(a)), .93*math.sin(math.radians(a))) for a in range(-72, 47, 8)]
    base = (s*.61, .30, -.05)
    main.solid(PAINT, [([base, arc[i], arc[i+1]], (s, 0, 0)) for i in range(len(arc)-1)]+[([add(base, (-s*.02, 0, 0)), add(arc[i], (-s*.02, 0, 0)), add(arc[i+1], (-s*.02, 0, 0))], (-s, 0, 0)) for i in range(len(arc)-1)])
    main.box(RUBBER, (s*.98, .56, -.80), (.24, .12, .05), turned(-25, 0, 0))
    main.box(RED, (s*1.03, .56, -.83), (.10, .09, .03), turned(-25, 0, 0))
    main.box(AMBER, (s*.93, .56, -.83), (.08, .09, .03), turned(-25, 0, 0))

# ---- Tank and steps on the left, battery box on the right.
main.loft(RUBBER, [[(x-.60, y, z) for x, y, z in rounded(.30, -.30, .10, z, .08)] for z in (.95, 1.50)])
main.loft(RUBBER, [[(x+.58, y, z) for x, y, z in rounded(.28, -.28, .08, z, .05)] for z in (.72, 1.42)])
for k in range(3):
    main.box(TRIM, (-.74-.02*k, .02-.20*k, .74), (.24, .03, .36))
for z in (.57, .91):
    main.bar(TRIM, (-.72, .10, z), (-.80, -.42, z), .03, .05, (0, 0, 1))
main.tube(RUBBER, [(-.77, .72, .84), (-.80, .86, .88), (-.77, 1.20, .84)], .016, 7)

# ---- Three-point hitch, drawbar hook and number plate.
for s in (-1, 1):
    main.bar(TRIM, (s*.26, -.20, -.35), (s*.42, -.28, -1.12), .045, .08)
    main.tube(METAL, [(s*.33, .46, -.50), (s*.37, -.22, -.82)], .022, 8)
    main.bar(TRIM, (s*.22, .42, -.38), (s*.34, .47, -.62), .05, .07)
main.box(TRIM, (0, -.24, -.55), (.16, .22, .30))
main.box(TRIM, (0, -.32, -.80), (.10, .05, .34))
main.tube(METAL, [(0, -.38, -.92), (0, -.20, -.92)], .02, 8)
main.tube(METAL, [(0, .06, -.42), (0, .06, -.60)], .03, 10)
yellow.slab(PAINT, (.42, .62, -.72), (.13, 0, 0), (0, .07, .02), (0, 0, .006))

main.write('tractor')
yellow.write('tractor_yellow')
