"""Original seamless greyscale material patterns for the village meshes."""
from pathlib import Path
import struct
import zlib
import numpy as np

def chunk(tag, data):
    return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))

def tile(name, cols, rows, stagger=True):
    size=512
    rng=np.random.default_rng(2026)
    y,x=np.mgrid[:size,:size]/size
    base = 229 + rng.normal(0,8,(size,size))
    for frequency in [8,32,128]:
        coarse=rng.normal(0,4,(frequency,frequency))
        base+=coarse.repeat(size//frequency,0).repeat(size//frequency,1)
    if cols:
        fy=y*rows
        fx=x*cols+(.5*(fy.astype(int)%2) if stagger else 0)
        base+=rng.normal(0,10,(rows,cols))[fy.astype(int),fx.astype(int)%cols]
        base[(fy%1<.055)|(fx%1<.03)]*=.58
        base[(fy%1>.94)|(fx%1>.97)]+=13
    raw=b''.join(b'\0'+row.tobytes() for row in np.clip(base,0,255).astype('uint8'))
    data=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',size,size,8,0,0,0,0))
    Path(f'Game/Assets/Oploo/{name}.png').write_bytes(data+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))

tile('Brickwork',9,26)
tile('Paving',10,20)
tile('Slabs',6,6,False)
tile('Roofing',8,6,False)
tile('Grain',0,0)
