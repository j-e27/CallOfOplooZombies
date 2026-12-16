"""Generate original tileable materials for the village and its sky."""
from pathlib import Path
import struct
import zlib
import numpy as np

def chunk(tag, data):
    return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))

def save(name, values):
    height, width = values.shape[:2]
    colour = 2 if values.ndim == 3 else 0
    raw = b''.join(b'\0'+row.tobytes() for row in np.clip(values,0,255).astype('uint8'))
    data = b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',width,height,8,colour,0,0,0))
    Path(f'Game/Assets/Oploo/{name}.png').write_bytes(data+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))

def noise(rng, grid, size=512):
    # Periodic bilinear interpolation prevents a seam at tile boundaries.
    field = rng.normal(0,1,(grid,grid))
    t = np.arange(size)*grid/size
    i = t.astype(int)
    frac = t-i
    frac = frac*frac*(3-2*frac)
    cols = field[:,i]*(1-frac)+field[:,(i+1)%grid]*frac
    return cols[i]*(1-frac[:,None])+cols[(i+1)%grid]*frac[:,None]

def tile(name, cols, rows, stagger=True):
    size=1024 if name=='Brickwork' else 512
    rng=np.random.default_rng(2026)
    y,x=np.mgrid[:size,:size]/size
    base = 229 + rng.normal(0,8,(size,size))
    for frequency in [8,32,128]:
        coarse=rng.normal(0,4,(frequency,frequency))
        base+=coarse.repeat(size//frequency,0).repeat(size//frequency,1)
    if cols:
        fy=y*rows
        fx=x*cols+(.5*(fy.astype(int)%2) if stagger else 0)
        base+=rng.normal(0,14 if name=='Brickwork' else 10,(rows,cols))[fy.astype(int),fx.astype(int)%cols]
        u,v=fx%1,fy%1
        if name=='Brickwork':
            base -= 14
            edge = np.minimum(u*2.85,v)+rng.normal(0,.015,base.shape)
            base[edge<.18]-=32
            base[(v>.93)|(u>.975)]+=17
            rgb=np.repeat(base[:,:,None],3,axis=2)
            mortar=edge<.12
            rgb[mortar]=[212,242,252]+rng.normal(0,9,(mortar.sum(),1))
            save(name,rgb)
            return
        if name=='Roofing':
            base += 22*np.cos(2*np.pi*u)-24*np.sin(2*np.pi*u)-22*(1-v)
            base[v<.14]*=.62
            base[u<.06]*=.66
            base[v>.92]+=22
        else:
            base[(v<.055)|(u<.03)]*=.58
            base[(v>.94)|(u>.97)]+=13
    save(name,base)

tile('Brickwork',9,26)
tile('Paving',10,20)
tile('Slabs',6,6,False)
tile('Roofing',8,6,False)
tile('Grain',0,0)

rng=np.random.default_rng(38)
save('Clouds', 123+sum(amplitude*noise(rng,n) for n,amplitude in
                       [(5,53),(10,32),(20,21),(40,13),(80,9),(160,5),(320,3)]))
# Layer clusters with small contrasting leaves and fine variations in the grass.
leaf=177+29*noise(rng,13)+19*noise(rng,38)+27*noise(rng,118)
leaf+=rng.normal(0,13,(512,512))
for _ in range(5100):
    i,j=rng.integers(0,512,size=2)
    angle=rng.uniform(-1.5,1.5)
    dx,dy=np.mgrid[-7:8,-7:8]
    a,b=np.sin(angle),np.cos(angle)
    along,across=dx*a+dy*b,dy*a-dx*b
    sel=(along**2/42+across**2/10)<1
    leaf[(i+dx[sel])%512,(j+dy[sel])%512]=rng.uniform(125,233)+across[sel]*12
save('Foliage',leaf)
save('Lawn',207+9*noise(rng,4)+8*noise(rng,27)+11*noise(rng,140)+rng.normal(0,30,(512,512)))
