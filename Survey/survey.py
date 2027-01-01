import json
from pathlib import Path
paths=[]
interiors={}
# Candidate footprint centres in the aerial's pixel grid.
targets=[(662,300),(485,716),(650,876),(527,262)]
house_id='NL.IMBAG.Pand.1702100000003480'
house=[]
ids=set()
count=selected=0
for file in sorted(Path('Survey').glob('buildings-*.json')):
    page=json.loads(file.read_bytes())
    t=page['metadata']['transform']
    for f in page['features']:
        if f['id'] in ids: continue
        ids.add(f['id'])
        geom=[g for o in f['CityObjects'].values() for g in o.get('geometry',[])]
        # Select footprint bounds overlapping the pilot in the original aerial's pixel grid.
        vertices=[f['vertices'][i] for g in geom if g['lod']=='0'
                  for face in g['boundaries'] for ring in face for i in ring]
        if not vertices:
            continue
        x,y=zip(*[(v[0]*t['scale'][0]+t['translate'][0],
                   v[1]*t['scale'][1]+t['translate'][1]) for v in vertices])
        if max(x)<188615 or min(x)>188855 or max(y)<402000 or min(y)>402400:
            continue
        selected+=1
        count+=any(g['lod']=='2.2' and g['boundaries'] for g in geom)
        def point(i):
            x,y=[f['vertices'][i][j]*t['scale'][j]+t['translate'][j] for j in range(2)]
            return f'{2*(x-188450):.1f},{2*(402500-y):.1f}'
        for g in geom:
            if g['lod']=='0':
                for face in g['boundaries']:
                    if f["id"]==house_id:
                        house.append(len(paths))
                    pts=[tuple(map(float,point(i).split(','))) for i in face[0]]
                    xs,ys=zip(*pts)
                    for a,b in targets:
                        if abs(min(xs)+max(xs)-2*a)<3 and abs(min(ys)+max(ys)-2*b)<3:
                            if (a,b) in interiors:
                                raise ValueError('Ambiguous building')
                            interiors[a,b]=len(paths)
                    paths.append('<path d="'+''.join('M'+' '.join(map(point,r))+'Z' for r in face)+'"/>')
if len(house)!=1:
    raise ValueError("Check house footprint in survey")
print(selected,count,len(paths))

# Proposed game boundaries, independent of the surveyed footprint layer.
zones=[
 ("House","Start","Team spawn, shop and playable east garden.","#ff975e","580,612 670,612 670,658 666,658 577,670",625,573),
 ("Grotestraat","750","Central street linking both halves.","#65dcef","545,660 559,518 560,407 581,373 598,340 625,340 613,393 610,407 593,470 580,593 580,612 577,670 553,738 524,731",555,503),
 ("De Korenbloem","1,000","Restore power inside the windmill.","#ffda67","545,660 524,731 553,738 523,809 418,788 395,722 439,649",413,765),
 ("Sint Matthias","1,500","Church, graveyard, bell tower and fictional crypt.","#d3a6ff","598,340 600,244 773,244 773,326 758,354 708,393 613,393 625,340",604,222),
 ("De Oude Heerlijkheid","1,250","Community hall, forecourt and bells.","#99ed98","581,373 509,364 463,309 469,237 515,220 587,243 598,340",347,204),
 ("Watermolen","2,000","Small bridge, Tôntje d’n Dwerg and mill upgrades.","#ff91ba","577,670 666,658 721,764 714,907 612,953 523,809 553,738",603,917)
]
if set(interiors)!=set(targets):
    raise ValueError(set(targets)-set(interiors))
controls=[]
layers=[]
labels=[]
for n,(name,price,role,color,points,x,y) in enumerate(zones,1):
    cost=price if n==1 else price+' pts'
    controls.append(f'<label class="row" style="--c:{color}"><input type="checkbox" checked data-layer="z{n}"><span><strong>{n} · {name}</strong><small>{role}</small></span><b>{cost}</b></label>')
    layers.append(f'<polygon class="z{n}" points="{points}" stroke="{color}" fill="{color}"/>')
    width=222 if n==5 else 175
    labels.append(f'<g class="z{n}" transform="translate({x} {y})"><rect width="{width}" height="29" rx="6" fill="#09161d" stroke="{color}"/><text x="9" y="20" fill="{color}">{n} · {name}</text></g>')
template=Path('Survey/survey-template.html').read_text(encoding='utf8')
for key,value in dict(controls=controls,zones=layers,labels=labels,buildings=paths,
                      interiors=[paths[i] for i in interiors.values()],house=[paths[house[0]]]).items():
    template=template.replace('@@'+key,'\n'.join(value))
Path('Survey/Oploo-map.html').write_text(template,encoding='utf8')

# Share this exact crop and the zone polygons with the in-game chart. Marker
# centres are on the named features. Distances are horizontal metres.
features=[(14,-18.5),(5.5,50),(-42.35,-58.1),(29.9,143.02),(1,163),(40,-138)]
chart=[]
for zone,(east,north) in zip(zones,features,strict=True):
    outline=[]
    for pair in zone[4].split():
        x,y=map(int,pair.split(','))
        assert 330<=x<=810 and 200<=y<=1000
        outline.append(dict(x=x-330,y=y-200))
    chart.append(dict(name=zone[0],colour=zone[3],east=east,north=north,outline=outline))
Path('Game/Assets/Oploo/ZonePlan.json').write_text(
    json.dumps(dict(zones=chart),ensure_ascii=False,indent=2)+'\n',encoding='utf8')
