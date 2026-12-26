"""Paints the worn paint of the carousel and Cycloon seats: Resources/Atlases/KermisWorn.png.

Needs numpy and Pillow. python3 worn.py
Each cell is about 1.2 m of paint, with the ground at its lower edge. The order is FairKit.WornHues.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

CELL = 512
OUT = Path(__file__).parents[2] / 'Game/Assets/Oploo/Resources/Atlases/KermisWorn.png'
# Paint, and what shows where it has chipped off.
METAL, WOOD, FOAM = '#3a302a', '#8a6038', '#544c3c'
CELLS = [
    ('#e6e1d2', WOOD), ('#c9202a', METAL), ('#5c3a22', WOOD), ('#f0bd22', METAL),
    ('#cfc096', WOOD), ('#2a9fb0', METAL), ('#33323a', WOOD), ('#d33a7c', METAL),
    ('#64309a', METAL), ('#e06f1e', METAL), ('#2650b0', METAL), ('#bf8f34', METAL),
    ('#1d1d20', FOAM), ('#a9b2b4', METAL), ('#8a5630', WOOD), ('#2b7f46', METAL),
]


def rgb(code):
    return np.array([int(code[i:i + 2], 16) / 255 for i in (1, 3, 5)], np.float32)


def noise(rng, across, up, octaves=4):
    """Soft noise from 0 to 1, with the given number of blobs across and up."""
    total, weight = np.zeros((CELL, CELL), np.float32), 0
    for i in range(octaves):
        grid = rng.random((min(up << i, CELL) + 1, min(across << i, CELL) + 1)).astype(np.float32)
        total += np.asarray(Image.fromarray(grid).resize((CELL, CELL), Image.BICUBIC)) * .5 ** i
        weight += .5 ** i
    total /= weight
    low, high = np.percentile(total, (1, 99))
    return np.clip((total - low) / (high - low), 0, 1)


def step(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def lines(rng, count, longest, width):
    """Scratches, mostly along the direction in which people climb in and out."""
    layer = Image.new('L', (CELL, CELL))
    draw = ImageDraw.Draw(layer)
    for _ in range(count):
        x, y = rng.random(2) * CELL
        a, n = rng.normal(0, .5), rng.uniform(.15, 1) * longest
        bend = rng.normal(0, n * .08)
        dx, dy = np.cos(a) * n, np.sin(a) * n
        draw.line([(x, y), (x + dx / 2 - bend * np.sin(a), y + dy / 2 + bend), (x + dx, y + dy)],
                  fill=int(rng.uniform(90, 255)), width=width)
    return np.asarray(layer.filter(ImageFilter.GaussianBlur(.6)), np.float32) / 255


def cell(index, paint, under):
    rng = np.random.default_rng(100 + index)
    paint, under = rgb(paint), rgb(under)
    height = np.linspace(1, 0, CELL, dtype=np.float32)[:, None]
    out = np.ones((CELL, CELL, 3), np.float32) * paint

    def blend(colour, amount):
        nonlocal out
        out = out + (np.asarray(colour, np.float32) - out) * amount[..., None]

    grey = paint.mean()
    # Sun-bleached patches and older, darker coats of paint.
    blend(np.clip(paint * .62 + grey * .22 + .17, 0, 1), .6 * step(.45, .85, noise(rng, 3, 3)))
    blend(paint * .55, .5 * step(.5, .9, noise(rng, 4, 3)))
    out *= (.9 + .2 * noise(rng, 48, 40, 3))[..., None]
    # Fine and coarse scratches.
    blend(np.clip(paint * .6 + .3, 0, 1), .55 * lines(rng, 130, 90, 1))
    blend(under, .75 * lines(rng, 26, 130, 2))
    # Chips, in clusters where hands and shoes go, with a pale rim of primer around them.
    chips = noise(rng, 26, 26, 3) * .62 + noise(rng, 4, 4, 2) * .5
    blend(np.clip(paint * .45 + .42, 0, 1), .8 * step(.8, .82, chips))
    blend(under * .9, step(.835, .85, chips))
    # Dust, greasy smudges, dirt that ran down with the rain, and mud from below.
    blend(rgb('#6e5f49'), .42 * step(.35, .95, noise(rng, 5, 5, 5)))
    blend(rgb('#2a211a'), .5 * step(.62, .95, noise(rng, 6, 5, 4)))
    streaks = noise(rng, 44, 2, 2) * (.45 + .55 * noise(rng, 5, 4, 2))
    blend(rgb('#33281e'), .42 * step(.48, .85, streaks))
    mud = noise(rng, 9, 7, 5) * .16 + noise(rng, 60, 60, 2) * .05
    blend(rgb('#43341f'), .85 * step(-.06, .07, mud - height))
    blend(rgb('#43341f'), .7 * step(.9, .94, noise(rng, 70, 70, 2) - height * .22))
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))


sheet = Image.new('RGB', (CELL * 4, CELL * 4))
for i, (paint, under) in enumerate(CELLS):
    sheet.paste(cell(i, paint, under), (i % 4 * CELL, i // 4 * CELL))
sheet.save(OUT)
