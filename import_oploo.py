"""Build the editor import cache. Run from repository root."""
import json
from pathlib import Path
import struct
import numpy as np
from mapbox_earcut import triangulate_float64

def triangles(vertices, face):
    # Project onto the dominant plane, retaining inner rings and original winding.
    ring = vertices[face[0]]
    normal = np.cross(ring, np.roll(ring, -1, axis=0)).sum(axis=0)
    axis = np.argmax(abs(normal))
    indices = np.concatenate(face)
    plane = np.delete(vertices[indices], axis, axis=1)
    ends = np.cumsum(list(map(len, face)), dtype=np.uint32)
    result = indices[triangulate_float64(plane, ends)].reshape(-1, 3)
    if np.linalg.norm(normal)<1e-9:
        print("Skipped zero-area ring",face)
        return np.empty((0,3,3))
    if not len(result):
        raise ValueError(f"Degenerate surface {face}")
    # Earcut produces positive planar winding. Swapping north and height
    # flips the normal, so reverse the source winding for Unity.
    if normal[axis] * (-1 if axis == 1 else 1) > 0:
        result = result[:, ::-1]
    return vertices[result][:, :, [0, 2, 1]]

def buildings():
    seen = set()
    for path in sorted(Path('Survey').glob('buildings-*.json')):
        page = json.loads(path.read_bytes())
        t = page['metadata']['transform']
        for f in page['features']:
            if f['id'] in seen:
                continue
            seen.add(f['id'])
            v = np.array(f['vertices']) * t['scale'] + t['translate']
            geometry = [g for obj in f['CityObjects'].values() for g in obj.get('geometry', [])]
            footprint = v[[i for g in geometry if g['lod']=='0'
                           for face in g['boundaries'] for ring in face for i in ring]]
            x,y,_ = footprint.T
            if max(x)<188615 or min(x)>188855 or max(y)<402000 or min(y)>402480:
                continue
            # Temporary level ground until AHN terrain is imported.
            v -= [188735,402200,0]
            surfaces = [[], []]
            for g in geometry:
                if g['lod'] != '2.2':
                    continue
                assert g['type']=='Solid'
                sem = g['semantics']
                for shell, labels in zip(g['boundaries'],sem['values'],strict=True):
                    for face, label in zip(shell,labels,strict=True):
                        roof = sem['surfaces'][label]['type']=='RoofSurface'
                        surfaces[roof].append(triangles(v,face))
            roofs = np.concatenate(surfaces[1])
            assert np.cross(roofs[:,1]-roofs[:,0],roofs[:,2]-roofs[:,0])[:,1].sum() > 0, f['id']
            parts = [np.concatenate(a) for a in surfaces]
            base = parts[0][:,:,1].min()
            for part in parts:
                part[:,:,1] -= base
            yield int(f['id'].split('.')[-1]), [a.astype('<f4') for a in parts]

if __name__ == '__main__':
    data = sorted(buildings())
    assert len(data)==228
    cache = Path('Build/Oploo.bin')
    cache.parent.mkdir(exist_ok=True)
    with cache.open('wb') as out:
        out.write(struct.pack('<i',len(data)))
        for key, parts in data:
            out.write(struct.pack('<q',key))
            for part in parts:
                assert np.isfinite(part).all()
                out.write(struct.pack('<i',len(part)*3))
                out.write(part.tobytes())
    print(len(data), 'buildings,',sum(len(p) for _,parts in data for p in parts),'triangles')
