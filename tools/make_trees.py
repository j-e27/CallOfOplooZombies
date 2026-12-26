"""Renders the leaves of the trees and tall hedges, each with a normal map so every leaf catches its own light.

    python tools/make_trees.py        (needs the bpy module, or blender --background --python)

Resources/TreeCards.png       2048 px cutout atlas, 2 x 2 tiles, Unity UV origin bottom-left:
    bottom-left   a branch of a linden             bottom-right  a branch of an oak
    top-left      a hanging branch of a birch      top-right     clipped hedge, thick with small leaves
Resources/TreeCards_nor.png   its normals, y up

A branch enters its tile at the middle of the lower edge, so a card can hang on the end of a twig.
"""
import math
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image
from scipy.ndimage import minimum_filter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from make_leaves import TEMP, U, aim, bark_material, bleed, leaf_material, put, render, rng, scene, twig  # noqa: E402
from unity_meta import write_meta  # noqa: E402
OUT = os.path.join(HERE, "..", "Game", "Assets", "Oploo", "Resources")


def blade(name, half, fold, curl, steps=16):
    """A unit-long leaf along +Y with half(t) metres to each side, folded along its middle vein."""
    verts, faces, uv = [], [], []
    for i in range(steps + 1):
        t = i / steps
        w = max(.004, half(t))
        for side in (-1, -.5, 0, .5, 1):
            ripple = .02 * math.sin(t * 19 + side * 2) * abs(side)
            verts.append((side * w, t, -curl * t * t + abs(side) * w * fold + ripple))
            uv.append((side * .5 + .5, t))
    for i in range(steps):
        for j in range(4):
            a = i * 5 + j
            faces.append((a, a + 1, a + 6, a + 5))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="uv")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uv[loop.vertex_index]
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    return mesh


def linden(t):
    """Heart-shaped, with a short point."""
    return .43 * math.sin(math.pi * min(1, t * .93 + .07) ** .62) ** .8 * (1 - .25 * t) if t < 1 else 0


def oak(t):
    """Four round lobes a side, widest above the middle."""
    return .30 * math.sin(math.pi * t ** 1.35) ** .7 * (1 + .30 * math.cos(t * 27)) if 0 < t < 1 else 0


def birch(t):
    """A small triangle with a toothed edge."""
    return .36 * min(t / .24, (1 - t) / .76) ** .85 * (1 + .1 * math.cos(t * 50)) if 0 < t < 1 else 0


def privet(t):
    return .23 * math.sin(math.pi * t ** .9) ** .8 if 0 < t < 1 else 0


def leaves_on(path, meshes, green, length, every, spread=1.0, hang=0.0):
    """Leaves left and right along a twig, and one at its end."""
    walked = 0
    for a, b in zip(path, path[1:]):
        d = (b - a).normalized()
        across = d.cross(Vector((0, 0, 1))).normalized()
        n = max(1, round((b - a).length / every))
        for k in range(n):
            p = a.lerp(b, (k + .5) / n)
            walked += 1
            side = 1 if walked % 2 else -1
            out = (d * U(.3, .9) + across * side * U(.6, 1.1) * spread + Vector((0, -hang, U(-.35, .45)))).normalized()
            leaf(p, out, meshes, green, length * U(.68, 1.15))
    leaf(path[-1], (path[-1] - path[-2]).normalized(), meshes, green, length)


def leaf(p, out, meshes, green, size):
    tip = p + out * size
    if max(abs(tip.x), abs(tip.y)) > .488:
        return
    put(rng.choice(meshes), green, Matrix.Translation(p) @ aim(out, Vector((U(-.7, .7), U(-.4, .8), 1)), U(-.35, .35)) @ Matrix.Scale(size, 4))


def grow(p, d, span, step, wander, pull):
    path = [p.copy()]
    for _ in range(max(2, round(span / step))):
        d = (d + Vector((U(-wander, wander), U(-wander, wander) + pull, U(-wander, wander)))).normalized()
        p = p + d * step
        path.append(p.copy())
    return path


def branch(name, shape, ramp, length, every, fans, hang=0.0, pull=0.0, rough=.45):
    """A twig from the lower edge that splits towards the top and the sides."""
    scene(56)
    green, bark = leaf_material("leaf", ramp, .9, .35, rough), bark_material()
    meshes = [blade("leaf%d" % i, shape, f, c) for i, (f, c) in enumerate(((.25, .2), (.4, .05), (.15, .4), (.3, .3)))]
    stem = grow(Vector((0, -.49, 0)), Vector((0, 1, 0)), .80, .05, .09, 0)
    twig(stem, .0052, bark)
    leaves_on(stem[8:], meshes, green, length, every, hang=hang)
    for i in range(fans):
        t = i / (fans - 1)
        at = stem[min(len(stem) - 2, 2 + int(t * (len(stem) - 4)))]
        side = 1 if i % 2 else -1
        angle = side * (1.18 - .75 * t + U(-.13, .13))
        d = Vector((math.sin(angle), math.cos(angle), U(-.35, .35))).normalized()
        span = (.44 - .15 * t) * U(.85, 1.1)
        side_twig = grow(at, d, span, .04, .11, pull)
        twig(side_twig, .0031, bark)
        leaves_on(side_twig, meshes, green, length, every, hang=hang)
        for j in range(3):
            q = side_twig[min(len(side_twig) - 1, 2 + j * 3)]
            a2 = angle + (1 if j % 2 else -1) * U(.45, .85)
            small = grow(q, Vector((math.sin(a2), math.cos(a2), U(-.4, .4))).normalized(), span * .42, .03, .1, pull)
            twig(small, .0022, bark)
            leaves_on(small, meshes, green, length * .92, every, hang=hang)
    return shoot(name)


def hedge():
    scene(56)
    green = leaf_material("leaf", [(0, (.030, .066, .016)), (.55, (.052, .105, .026)), (.9, (.095, .165, .042)), (1, (.17, .16, .055))], .8, .25, .35)
    bark = bark_material()
    meshes = [blade("leaf%d" % i, privet, f, c, 8) for i, (f, c) in enumerate(((.3, .2), (.2, .35), (.4, .1)))]
    for _ in range(105):
        a = U(0, math.tau)
        r = .33 * math.sqrt(U(0, 1))
        foot = Vector((r * math.cos(a), r * math.sin(a), U(-.2, .1)))
        d = Vector((math.cos(a) * r * 2.2 + U(-.5, .5), math.sin(a) * r * 2.2 + U(-.2, .8), U(.0, .7))).normalized()
        path = grow(foot, d, U(.09, .2), .022, .12, .01)
        twig(path, .0022, bark)
        leaves_on(path, meshes, green, .062, .013)
    return shoot("hedge2")


def shoot(name):
    """Colour first, then the same leaves painted with the way they face."""
    colour = render(name, 1024)
    normal = bpy.data.materials.new("normal")
    normal.use_nodes = True
    n, l = normal.node_tree.nodes, normal.node_tree.links
    n.clear()
    geo, half, emit, out = (n.new(t) for t in ("ShaderNodeNewGeometry", "ShaderNodeVectorMath", "ShaderNodeEmission", "ShaderNodeOutputMaterial"))
    half.operation = "MULTIPLY_ADD"
    half.inputs[1].default_value = half.inputs[2].default_value = (.5, .5, .5)
    l.new(geo.outputs["Normal"], half.inputs[0])
    l.new(half.outputs[0], emit.inputs[0])
    l.new(emit.outputs[0], out.inputs[0])
    s = bpy.context.scene
    s.view_layers[0].material_override = normal
    s.view_settings.view_transform = "Raw"
    s.cycles.samples = 12
    return colour, render(name + "_normal", 1024)


def clean(path):
    """Pixels on the rim of a leaf hold too few samples for a true colour. Let bleed() fill them."""
    a = np.asarray(Image.open(path).convert("RGBA")).copy()
    inside = minimum_filter(a[..., 3], 3) > 250
    solid = a.copy()
    solid[..., 3] = np.where(inside, 255, 0)
    filled = np.asarray(bleed(Image.fromarray(solid, "RGBA"))).copy()
    filled[..., 3] = a[..., 3]
    return Image.fromarray(filled, "RGBA")


def main():
    tiles = [
        (branch("linden", linden, [(0, (.050, .105, .022)), (.5, (.080, .150, .032)), (.88, (.125, .200, .048)), (1, (.21, .20, .06))], .105, .036, 9), (0, 1024)),
        (branch("oak", oak, [(0, (.040, .088, .018)), (.5, (.066, .125, .026)), (.9, (.105, .165, .040)), (1, (.19, .16, .05))], .125, .034, 8), (1024, 1024)),
        (branch("birch", birch, [(0, (.066, .125, .028)), (.5, (.100, .175, .040)), (.85, (.150, .215, .055)), (1, (.26, .23, .06))], .068, .024, 10, .5, -.03), (0, 0)),
        (hedge(), (1024, 0)),
    ]
    colour, normal = Image.new("RGBA", (2048, 2048)), Image.new("RGB", (2048, 2048))
    for (a, b), at in tiles:
        colour.paste(clean(a), at)
        normal.paste(clean(b).convert("RGB"), at)
    for name, image, linear in (("TreeCards.png", colour, False), ("TreeCards_nor.png", normal, True)):
        path = os.path.join(OUT, name)
        image.save(path)
        write_meta(path, os.path.dirname(HERE), linear=linear, cut=not linear)


if __name__ == "__main__":
    main()
