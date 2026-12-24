#!/usr/bin/env python3
"""Makes colourless copies of the surfaces that carry a painted or dyed colour.

A tint multiplies the photographed colour. On navy denim or dark steel every tint turned almost
black. These copies keep the wear and the grain of the photo, but their average is a light grey, so
that the tint in Editor/SurfaceBake.cs is the colour that you see.

Run from anywhere:  python tools/neutral_surfaces.py   (needs numpy and Pillow)
"""
import pathlib
import re
import uuid

import numpy as np
from PIL import Image

FOLDER = pathlib.Path(__file__).resolve().parents[1] / "Game/Assets/Oploo/Surfaces"
# surface: average brightness in linear light, how much of the photo's contrast stays
SETS = {
    "denim_fabric_03": (.72, .55),
    "brown_leather": (.72, .6),
    "rusty_metal_02": (.66, .7),
    "worn_plaster_wall": (.6, 1.4),
    "brown_planks_05": (.66, .8),
    "worn_asphalt": (.5, .8),
}
SIZE = 1024


def copy_meta(source, target):
    text = pathlib.Path(f"{source}.meta").read_text()
    path = pathlib.Path(f"{target}.meta")
    if not path.exists():
        path.write_text(re.sub(r"(?m)^guid: \w+", f"guid: {uuid.uuid4().hex}", text))


for name, (level, contrast) in SETS.items():
    calm = FOLDER / f"{name}_Calm.png"
    photo = Image.open(calm if calm.exists() else FOLDER / f"{name}_Diffuse.jpg").convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    a = np.asarray(photo, np.float32) / 255
    light = np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4) @ np.array([.2126, .7152, .0722], np.float32)
    ratio = (np.maximum(light, 1e-4) / light.mean()) ** contrast
    grey = np.clip(ratio / ratio.mean() * level, 0, 1)
    out = np.where(grey <= .0031308, grey * 12.92, 1.055 * grey ** (1 / 2.4) - .055)
    target = FOLDER / f"{name}_Neutral.jpg"
    Image.fromarray((out * 255 + .5).astype(np.uint8)).convert("RGB").save(target, quality=90)
    copy_meta(FOLDER / f"{name}_Diffuse.jpg", target)
    # Painted metal shines like paint. The metal channel would make it black in the shade.
    metal = FOLDER / f"{name}_Metal.png"
    if metal.exists():
        mask = Image.open(metal).convert("RGBA").resize((SIZE, SIZE), Image.LANCZOS)
        black = Image.new("L", mask.size)
        painted = FOLDER / f"{name}_Smooth.png"
        Image.merge("RGBA", (black, black, black, mask.getchannel("A"))).save(painted)
        copy_meta(metal, painted)
    print(name, round(float(grey.mean()), 3), f"{target.stat().st_size // 1024} KB")
