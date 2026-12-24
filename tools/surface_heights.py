"""Makes the height maps that give brick, paving and roof tiles their depth.

The surface sets have no height map. This adds up the slopes in each normal map instead, which
fits because every texture repeats. Bright is high. Run it again after replacing a normal map:

    python tools/surface_heights.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

SURFACES = Path(__file__).resolve().parent.parent / "Game/Assets/Oploo/Surfaces"
# Slow waves are errors that add up along the slopes. The number is the longest wave that stays,
# as a share of the picture: about the size of one stone or tile.
SETS = {"village_brick": .33, "square_brick_paving": .07, "rectangular_paving": .1, "cobblestone_floor_08": .15,
        "clay_roof_tiles_02": .15, "grey_roof_tiles": .12}
SIZE = 1024


def heights(name, longest):
    image = Image.open(SURFACES / f"{name}_nor_gl.jpg").convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    n = np.asarray(image, np.float32) / 127.5 - 1
    up = np.maximum(n[..., 2], .2)
    # Green points up in the picture while rows count down.
    across, down = -n[..., 0] / up, n[..., 1] / up
    fx = np.fft.fftfreq(SIZE)[None, :]
    fy = np.fft.fftfreq(SIZE)[:, None]
    square = fx * fx + fy * fy
    square[0, 0] = 1
    spectrum = -1j * (fx * np.fft.fft2(across - across.mean()) + fy * np.fft.fft2(down - down.mean()))
    spectrum /= 2 * np.pi * square
    spectrum *= 1 - np.exp(-square * (SIZE * longest) ** 2)
    z = np.fft.ifft2(spectrum).real
    low, high = np.percentile(z, [1, 99])
    return np.clip((z - low) / (high - low), 0, 1)


if __name__ == "__main__":
    for name, longest in SETS.items():
        z = heights(name, longest)
        Image.fromarray((z * 255).astype(np.uint8)).save(SURFACES / f"{name}_Height.jpg", quality=92)
        print(name, z.mean().round(2))
