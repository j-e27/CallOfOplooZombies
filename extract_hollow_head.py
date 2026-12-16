"""Extract the head from MakeHuman hm08 base.obj (CC0, see README)."""
import struct
import sys
from pathlib import Path

vertices = [None]
faces = []
group = ""
for line in Path(sys.argv[1]).read_text().splitlines():
    fields = line.split()
    if not fields:
        continue
    if fields[0] == "v":
        vertices.append(tuple(map(float, fields[1:])))
    elif fields[0] == "g":
        group = fields[1]
    elif fields[0] == "f" and group == "body":
        face = [int(token.split("/")[0]) for token in fields[1:]]
        if min(vertices[i][1] for i in face) > 5.94:
            faces.append(face)

index = {v: i for i, v in enumerate(sorted(set().union(*faces)))}
out = Path("Game/Assets/Oploo/Resources/HollowHead.bytes")
with out.open("wb") as stream:
    stream.write(struct.pack("<I", len(index)))
    for i in index:
        stream.write(struct.pack("<3f", *vertices[i]))
    for face in faces:
        for i in range(1, len(face)-1):
            stream.write(struct.pack("<3H", index[face[0]], index[face[i]], index[face[i+1]]))
print(len(index), len(faces), out.stat().st_size)
