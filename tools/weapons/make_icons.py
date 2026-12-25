"""Draws the outline of every gun for the list of kills, straight from the models in the game.

    python tools/weapons/make_icons.py [key ...]        needs: pip install numpy pillow

Reads Game/Assets/Oploo/Resources/Arms/<key>.bytes and writes Resources/Kills/<key>.png, with the
muzzle to the right. Run it after build_weapons.py for a new or changed gun.
"""
import io
import re
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "tools/characters"))
from unity_meta import write_meta  # noqa: E402

ARMS = ROOT / "Game/Assets/Oploo/Resources/Arms"
OUT = ROOT / "Game/Assets/Oploo/Resources/Kills"
TALL, LONG, FINE = 64, 224, 8


def read(path):
    file = io.BytesIO(path.read_bytes())
    number = lambda: struct.unpack("<i", file.read(4))[0]
    assert file.read(4) == b"OPW1", path
    parts = []
    for _ in range(number()):
        file.read(file.read(1)[0])                  # the name of the part
        count, corners = number(), number()
        points = np.frombuffer(file.read(count * 32), "<f4").reshape(-1, 8)[:, :3]
        parts.append((points, np.frombuffer(file.read(corners * 2), "<u2").reshape(-1, 3)))
    return parts


def draw(key):
    faces = np.concatenate([points[index][:, :, [2, 1]] for points, index in read(ARMS / f"{key}.bytes")])
    low, high = faces.min((0, 1)), faces.max((0, 1))
    scale = min((LONG - 4) / (high[0] - low[0]), (TALL - 4) / (high[1] - low[1])) * FINE
    size = np.ceil((high - low) * scale / FINE).astype(int) + 4
    image = Image.new("L", tuple(int(v) * FINE for v in size))
    pen = ImageDraw.Draw(image)
    flat = (faces - low) * scale + 2 * FINE
    flat[..., 1] = image.height - flat[..., 1]
    for face in flat:
        pen.polygon([tuple(p) for p in face.tolist()], fill=255, outline=255)
    alpha = image.resize(tuple(int(v) for v in size), Image.LANCZOS)
    icon = Image.new("RGBA", alpha.size, "white")
    icon.putalpha(alpha)
    icon.save(OUT / f"{key}.png", optimize=True)
    write_meta(str(OUT / f"{key}.png"), str(ROOT), cut=True)
    return icon


def main():
    source = (HERE / "build_weapons.py").read_text()
    keys = re.findall(r'"(\w+)"', re.search(r"KEYS = \[(.*?)\]", source, re.S)[1])
    guns = keys[:int(re.search(r"GUNS = (\d+)", source)[1])]
    OUT.mkdir(exist_ok=True)
    write_meta(str(OUT), str(ROOT))
    for key in sys.argv[1:] or guns:
        draw(key)


if __name__ == "__main__":
    main()
