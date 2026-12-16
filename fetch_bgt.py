import json,urllib.request,collections
from pathlib import Path
out={}
crs='http://www.opengis.net/def/crs/EPSG/0/28992'
for layer in 'wegdeel ondersteunendwegdeel begroeidterreindeel waterdeel overbruggingsdeel vegetatieobject_punt paal scheiding_lijn'.split():
 url=f'https://api.pdok.nl/lv/bgt/ogc/v1/collections/{layer}/items?f=json&limit=1000&bbox=188615,402000,188855,402480&bbox-crs={crs}&crs={crs}'
 rows=[]
 while url:
  data=json.load(urllib.request.urlopen(url,timeout=30))
  for f in data['features']:
   p=f['properties']
   if p.get('eind_registratie') or p.get('termination_date') or p['status']!='bestaand': continue
   rows.append([p.get('functie') or p.get('type') or p.get('fysiek_voorkomen'),p.get('plus_fysiek_voorkomen'),f['geometry']])
  url=next((x['href'] for x in data['links'] if x['rel']=='next'),None)
 out[layer]=rows
 print(layer,len(rows),collections.Counter(r[0] for r in rows),collections.Counter(r[2]['type'] for r in rows))
Path('Survey/bgt.json').write_text(json.dumps(out,separators=(',',':')))
