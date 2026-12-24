"""Draws the smooth anthracite roof tiles of the starting house.

    python tools/make_house_tiles.py

Writes Game/Assets/Oploo/Resources/HouseTiles.jpg and HouseTiles_nor.jpg. One repeat is four tiles wide (1.2 m) and
four courses high (1.36 m), with the eaves at the bottom.
"""
import os
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Game", "Assets", "Oploo", "Resources")
N, WIDTH, HEIGHT = 1024, 1200.0, 1360.0     # pixels, millimetres
rng = np.random.default_rng(38)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def grain(cells, seed):
    """Noise that wraps, 0..1."""
    lattice = np.random.default_rng(seed).random((cells, cells))
    at = np.arange(N) * cells / N
    i, t = at.astype(int), at % 1
    t = t * t * (3 - 2 * t)
    j = (i + 1) % cells
    rows = lattice[i] * (1 - t)[:, None] + lattice[j] * t[:, None]
    return rows[:, i] * (1 - t) + rows[:, j] * t


u = (np.arange(N) + .5) / N * 4             # tiles across
v = (np.arange(N) + .5)[::-1] / N * 4       # courses up from the eaves
u, v = np.meshgrid(u, v)
across, up = u % 1, v % 1
column, course = u.astype(int) % 4, v.astype(int) % 4

# A roll on the left third covers the joint. The rest is a shallow pan. Each course lies on the one below it.
roll = np.where(across < .36, np.clip(np.sin(np.pi * across / .36), 0, 1) ** .8 * 34, -7 * np.sin(np.pi * (across - .36) / .64))
step = 26 * (1 - up)                        # millimetres
height = roll + step
gap = 1 - smooth(0, .035, across)           # shadow in the side joint
lip = 1 - smooth(0, .05, 1 - up)            # shadow under the course above

tone = rng.normal(1, .045, (4, 4))[course, column]
fine = .5 * grain(256, 1) + .3 * grain(64, 2) + .2 * grain(16, 3)
shade = tone * (.86 + .28 * fine) * (1 - .5 * gap) * (1 - .55 * lip)
colour = np.array((88, 87, 87))[None, None] * shade[..., None]
Image.fromarray(np.clip(colour, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "HouseTiles.jpg"), quality=92)

height = height + 1.2 * fine
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * WIDTH / N)
dy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) / (2 * HEIGHT / N)
normal = np.dstack((-np.clip(dx, -1.2, 1.2), -np.clip(dy, -1.2, 1.2), np.ones_like(dx)))
normal /= np.linalg.norm(normal, axis=2, keepdims=True)
Image.fromarray(((normal * .5 + .5) * 255).round().astype(np.uint8)).save(os.path.join(OUT, "HouseTiles_nor.jpg"), quality=94)
