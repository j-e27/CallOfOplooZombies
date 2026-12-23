"""Mesh helpers shared by the character build: welding, decimation, UV rasterising, occlusion."""
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def weld(v, tris, tolerance=1e-5):
    keys = np.round(v / tolerance).astype(np.int64)
    _, first, inverse = np.unique(keys, axis=0, return_index=True, return_inverse=True)
    return v[first], inverse.reshape(-1)[tris], inverse.reshape(-1)


def normals(v, tris):
    """Area weighted normals that ignore UV seams."""
    points, faces, inverse = weld(v, tris)
    a, b, c = (points[faces[:, k]] for k in range(3))
    n = np.cross(b - a, c - a)
    out = np.zeros_like(points)
    for k in range(3):
        np.add.at(out, faces[:, k], n)
    out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)
    return out[inverse]


def decimate(part, budget):
    """Collapse a part to about `budget` triangles. Weights and normals come from the full mesh."""
    if len(part.tris) <= budget:
        part.n = normals(part.v, part.tris)
        return part
    full_n = normals(part.v, part.tris)
    full_v = part.v
    tree = BVHTree.FromPolygons(part.v.tolist(), part.tris.tolist())
    points, faces, _ = weld(part.v, part.tris)
    keep = (faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 0] != faces[:, 2])
    mesh = bpy.data.meshes.new("part")
    mesh.from_pydata(points.tolist(), [], faces[keep].tolist())
    layer = mesh.uv_layers.new()
    layer.data.foreach_set("uv", part.uv[part.tris[keep].ravel()].astype(np.float32).ravel())
    ob = bpy.data.objects.new("part", mesh)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.ratio = budget / keep.sum()
    mod.use_collapse_triangulate = True
    out = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    out.calc_loop_triangles()
    count = len(out.vertices)
    v = np.empty(count * 3)
    out.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    loops = np.empty(len(out.loops), int)
    out.loops.foreach_get("vertex_index", loops)
    uv = np.empty(len(out.loops) * 2)
    out.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    tris = np.empty(len(out.loop_triangles) * 3, int)
    out.loop_triangles.foreach_get("loops", tris)
    bpy.data.objects.remove(ob)
    corner = np.c_[loops, np.round(uv * 8192)].astype(np.int64)
    _, first, inverse = np.unique(corner, axis=0, return_index=True, return_inverse=True)
    part.v, part.uv = v[loops[first]], uv[first]
    old_tris, old_w = part.tris, part.w
    part.tris = inverse.reshape(-1)[tris].reshape(-1, 3)
    own = normals(part.v, part.tris)
    w, n = np.zeros((len(part.v), old_w.shape[1])), own.copy()
    for i, p in enumerate(part.v):
        hit, _, face, _ = tree.find_nearest(Vector(p))
        t = old_tris[face]
        bary = barycentric(np.array(hit), *(full_v[t]))
        w[i] = bary @ old_w[t]
        m = bary @ full_n[t]
        m /= max(np.linalg.norm(m), 1e-9)
        if m @ own[i] > .6:
            n[i] = m
    part.w, part.n = w, n
    return part


def barycentric(p, a, b, c):
    e0, e1, e2 = b - a, c - a, p - a
    d00, d01, d11, d20, d21 = e0 @ e0, e0 @ e1, e1 @ e1, e2 @ e0, e2 @ e1
    det = d00 * d11 - d01 * d01
    if abs(det) < 1e-18:
        return np.array([1., 0, 0])
    y = np.clip((d11 * d20 - d01 * d21) / det, 0, 1)
    z = np.clip((d00 * d21 - d01 * d20) / det, 0, 1 - y)
    return np.array([1 - y - z, y, z])


def occlusion(v, tris, n, rays=40, reach=.35):
    """Ambient occlusion per vertex, from cosine distributed rays against the whole figure."""
    tree = BVHTree.FromPolygons(v.tolist(), tris.tolist())
    rng = np.random.default_rng(5)
    d = rng.normal(size=(rays, 3))
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    points, _, inverse = weld(v, tris)
    first = np.zeros(len(points), int)
    first[inverse] = np.arange(len(v))
    value = np.ones(len(points))
    for i, k in enumerate(first):
        ways = d + n[k] * 1.02
        ways /= np.linalg.norm(ways, axis=1, keepdims=True)
        origin = Vector(v[k] + n[k] * .002)
        shade = 0.
        for way in ways:
            distance = tree.ray_cast(origin, Vector(way), reach)[3]
            if distance is not None:
                shade += 1 - distance / reach * .6
        value[i] = 1 - shade / rays
    return value[inverse]


def rasterise(size, uv, tris, attributes):
    """Interpolate per-vertex attributes over the UV layout. Returns coverage and an image stack.

    Rows run bottom to top, like texture v."""
    out = np.zeros((size, size, attributes.shape[1]), np.float32)
    cover = np.zeros((size, size), bool)
    p = uv * size - .5
    for t in tris:
        a, b, c = p[t]
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 0, 0)
        hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1, size)
        if (hi <= lo).any():
            continue
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / det
        w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        w0 = 1 - w1 - w2
        inside = (w0 >= -.02) & (w1 >= -.02) & (w2 >= -.02)
        if not inside.any():
            continue
        ys, xs = y[inside], x[inside]
        w = np.stack([w0[inside], w1[inside], w2[inside]], 1)
        out[ys, xs] = w @ attributes[t]
        cover[ys, xs] = True
    return cover, out


def dilate(cover, image, steps=10):
    cover = cover.copy()
    for _ in range(steps):
        total = np.zeros_like(image)
        count = np.zeros(cover.shape, np.float32)
        for axis in (0, 1):
            for shift in (1, -1):
                c = np.roll(cover, shift, axis)
                total += np.roll(image, shift, axis) * c[..., None]
                count += c
        grow = ~cover & (count > 0)
        image[grow] = total[grow] / count[grow][:, None]
        cover |= grow
    return cover, image
