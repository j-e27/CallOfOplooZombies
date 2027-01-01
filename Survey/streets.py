"""Prepare clipped BGT ground polygons and planting points for OplooBuild."""
from collections import defaultdict
from pathlib import Path
import json
import random
import struct
import numpy as np
import shapely as geo
from shapely.affinity import translate

clip = geo.box(-120,-200,120,200)
rng = random.Random(3912)
groups = defaultdict(list)
plants = []
road_areas = []

def pieces(poly):
    if isinstance(poly,geo.Polygon):
        if poly.area > .002:
            yield poly
    elif hasattr(poly,'geoms'):
        for g in poly.geoms:
            yield from pieces(g)

def add(name, poly, height):
    for triangle in geo.constrained_delaunay_triangles(poly).geoms:
        # Clockwise in XZ produces upward normals in Unity.
        ring = geo.orient_polygons(triangle,exterior_cw=True).exterior
        for x,z in list(ring.coords)[:3]:
            groups[name].append((x,height,z))

def plant(poly, kind):
    if poly.area < 4:
        return
    a,b,c,d = poly.bounds
    shrub = kind in ('heesters','bodembedekkers','planten')
    for _ in range(min(350,int(poly.area/(1.7 if shrub else 24))+2)):
        x,z = rng.uniform(a,c),rng.uniform(b,d)
        pt=geo.Point(x,z)
        if not poly.contains(pt) or poly.boundary.distance(pt)<(.18 if shrub else .65):
            continue
        if any((x-i)**2+(z-j)**2 < (1 if shrub else 28) for i,j,h in plants):
            continue
        plants.append((x,z,rng.uniform(.45,1.05) if shrub else rng.uniform(5,10)))

for layer, rows in json.loads(Path('Survey/bgt.json').read_text()).items():
    for role, finish, obj in rows:
        if obj['type']!='Polygon':
            continue
        shape=translate(geo.geometry.shape(obj),-188735,-402200)
        for area in pieces(geo.make_valid(shape).intersection(clip)):
            if layer=='wegdeel':
                road_areas.append(area)
                mat={'voetpad':'Footway','fietspad':'Cycle','inrit':'Drive','parkeervlak':'Parking'}.get(role,'Asphalt' if finish=='asfalt' else 'Pavers')
                y={'Footway':.10,'Drive':.055,'Parking':.04}.get(mat,.028)
                add(mat,area,y)
                if mat=='Footway':
                    for edge in pieces(area.difference(area.buffer(-.14))):
                        add('Kerb',edge,.114)
                    for ring in [area.exterior,*area.interiors]:
                        for (x,z),(u,v) in zip(ring.coords, list(ring.coords)[1:]):
                            a,b,c,d=(x,0,z),(x,.114,z),(u,.114,v),(u,0,v)
                            groups['Kerb'].extend([a,b,c,a,c,d,c,b,a,d,c,a])
            elif layer=='waterdeel':
                add('Water',area,.035)
            elif layer=='overbruggingsdeel':
                add('Deck',area,.135)
            else:
                add('Grass',area,.020)
                plant(area,finish)

# The aerial covers the full survey. Within the walking area, use a grass
# underlay so gaps between the mapped surfaces show no aerial roof shadows.
add('Grass', clip, .008)
roads=geo.union_all(road_areas)

# Approximate the verge and driveway apron outside House. These sit below
# the surveyed path and road, following the kerb on the south side.
def apron(points, finish='Footway'):
    for piece in pieces(geo.Polygon(points).difference(roads)):
        add(finish, piece, .038)

apron([(8,-30.4),(9.32,-30.4),(9.32,-28.98),(19.65,-28.98),
       (19.65,-27.86),(37.4,-27.86),(37.4,-29.3),(20.3,-29.3),
       (20.3,-30.5),(9.45,-30.5),(9.45,-34),(8,-34)])
apron([(37.4,-27.28),(45.71,-27.28),(45.71,-32.72),(37.4,-33.5)], 'Drive')

# Infer planting pits from small enclosed gaps between neighbouring road surfaces.
for gap in pieces(clip.difference(roads)):
    if .85 < gap.area < 2.4 and gap.minimum_rotated_rectangle.area < gap.area*1.15:
        pt=gap.centroid
        if gap.contains(pt) and all((pt.x-x)**2+(pt.y-z)**2>5 for x,z,_ in plants):
            add('Soil',gap,.065)
            plants.append((pt.x,pt.y,rng.uniform(4.5,6.2)))

with Path('Build/Streets.bin').open('wb') as out:
    out.write(struct.pack('<i',len(groups)))
    for key,points in groups.items():
        out.write(bytes([len(key)])+key.encode()+struct.pack('<i',len(points)))
        out.write(np.asarray(points,dtype='<f4').tobytes())
    out.write(struct.pack('<i',len(plants)))
    out.write(np.asarray(plants,dtype='<f4').tobytes())
print({key:len(v)//3 for key,v in groups.items()},len(plants),'plants')
