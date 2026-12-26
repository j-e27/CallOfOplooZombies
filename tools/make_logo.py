"""Paints the title of the game around the shot-up place-name sign, as one picture for the menu.

"Call of" is daubed on in chalky white above the sign and "Zombies" in blood across its lower
edge, so the three read as one thing.

    pip install numpy scipy pillow
    python tools/make_logo.py

Reads VillageSign.png (see make_sign.py) and writes Title.png next to it.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Game/Assets/Oploo/Resources"

# Pixels. The plate fills PLATE of the width, and the menu draws the plate as wide as its buttons.
WIDE, HIGH, PLATE = 1280, 1040, 1200
MARGIN = (WIDE - PLATE) // 2
SIGN_TOP = 190                 # top of the plate


def noise(size, seed):
    """Smooth noise over the picture, about -1 to 1."""
    low = np.random.default_rng(seed).standard_normal((HIGH // size + 4, WIDE // size + 4))
    low = gaussian_filter(low, 1.2)
    y, x = np.mgrid[0:HIGH, 0:WIDE].astype(np.float32)
    value = map_coordinates(low, [y / size + 1, x / size + 1], order=1)
    return (value / (value.std() + 1e-6) * .5).astype(np.float32)


def word(text, top, height, width):
    """Coverage of a word whose capitals stand `height` high and span `width`, centred."""
    font = ImageFont.truetype(str(RESOURCES / "BarlowCondensed-Bold.ttf"), 600)
    spacing = 14
    glyphs = [font.getbbox(c) for c in text]
    total = int(sum(font.getlength(c) + spacing for c in text))
    big = Image.new("L", (total + 80, 900), 0)
    draw = ImageDraw.Draw(big)
    pen = 40.0
    r = np.random.default_rng(len(text))
    for c in text:
        # Each letter sits a little crooked, as if painted by hand in a hurry.
        tile = Image.new("L", (int(font.getlength(c)) + 80, 900), 0)
        ImageDraw.Draw(tile).text((40, 700), c, font=font, fill=255, anchor="ls")
        tile = tile.rotate(r.uniform(-2.2, 2.2), Image.BICUBIC, center=(tile.width / 2, 500))
        big.paste(255, (int(pen) - 40, int(r.uniform(-12, 12))), tile)
        pen += font.getlength(c) + spacing
    ink = big.crop(big.getbbox()).resize((width, height), Image.LANCZOS)
    out = Image.new("L", (WIDE, HIGH), 0)
    out.paste(ink, ((WIDE - width) // 2, top))
    return np.asarray(out, np.float32) / 255


def torn(mask, seed, bite):
    """Ragged brush edges."""
    signed = distance_transform_edt(mask > .5) - distance_transform_edt(mask <= .5)
    signed = signed + bite * noise(9, seed) + bite * .6 * noise(3, seed + 1)
    return np.clip(signed * .8 + .5, 0, 1).astype(np.float32)


def drips(mask, seed, count, longest):
    r = np.random.default_rng(seed)
    out = Image.fromarray((mask * 255).astype(np.uint8))
    draw = ImageDraw.Draw(out)
    columns = np.nonzero(mask.max(0) > .5)[0]
    placed = []
    while len(placed) < count:
        x = int(r.choice(columns))
        if any(abs(x - other) < 40 for other in placed):
            continue
        placed.append(x)
        bottom = int(np.nonzero(mask[:, x] > .5)[0].max())
        wide, length = r.uniform(4, 8.5), r.uniform(.3, 1) * longest
        steps = int(length)
        for i in range(steps):
            k = i / max(1, steps)
            half = wide * (1 - .55 * k)
            cx = x + 1.6 * np.sin(k * 6 + x)
            draw.ellipse((cx - half, bottom + i - 12 - half, cx + half, bottom + i - 12 + half), fill=255)
        end = wide * .95
        draw.ellipse((x - end, bottom + length - 14 - end, x + end, bottom + length - 14 + end * 1.5), fill=255)
    return np.asarray(out, np.float32) / 255


def spatter(mask, seed, count):
    r = np.random.default_rng(seed)
    near = gaussian_filter(mask, 22)
    ys, xs = np.nonzero((near > .03) & (mask < .5))
    out = Image.fromarray((mask * 255).astype(np.uint8))
    draw = ImageDraw.Draw(out)
    for i in r.integers(0, len(xs), count):
        size = 1.2 + 6 * r.random() ** 4
        draw.ellipse((xs[i] - size, ys[i] - size, xs[i] + size, ys[i] + size), fill=255)
    return np.asarray(out, np.float32) / 255


def lay(picture, alpha, colour):
    """Paints `colour` over a premultiplied picture."""
    a = alpha[..., None]
    picture[..., :3] = picture[..., :3] * (1 - a) + np.asarray(colour, np.float32) * a
    picture[..., 3] = picture[..., 3] * (1 - alpha) + alpha


def paint(picture, mask, colour, seed, gloss):
    edge = distance_transform_edt(mask > .5).astype(np.float32)
    shade = np.clip(mask, 0, 1)
    # A dark rim and a shadow lift the letters off the sign and off the night.
    rim = np.clip(9 - distance_transform_edt(mask < .5), 0, 1).astype(np.float32)
    shadow = np.roll(gaussian_filter(rim, 7), (12, 7), (0, 1))
    lay(picture, np.clip(shadow * 1.1, 0, .85), (0, 0, 0))
    lay(picture, rim * .96, (.035, .006, .006))
    base = np.asarray(colour, np.float32) / 255
    body = base * (1 + .16 * noise(40, seed) + .07 * noise(5, seed + 1))[..., None]
    # Thick paint is rounded: lit from the upper left.
    height = gaussian_filter(np.minimum(edge, 12), 2.5)
    gy, gx = np.gradient(height)
    body = body + ((gx + gy) * gloss)[..., None]
    # Dry patches where the brush ran out, and grime from the road.
    dry = np.clip((noise(14, seed + 2) + .7 * noise(3, seed + 3) - .85) * 2.2, 0, 1)
    body = body * (1 - .55 * dry)[..., None]
    grime = np.clip(noise(70, seed + 4) * .5 + .15, 0, .45)[..., None]
    body = body * (1 - grime) + np.array([.16, .09, .05], np.float32) * grime
    a = shade[..., None]
    picture[..., :3] = picture[..., :3] * (1 - a) + np.clip(body, 0, 1) * a
    picture[..., 3] = picture[..., 3] * (1 - shade) + shade


def main():
    picture = np.zeros((HIGH, WIDE, 4), np.float32)

    sign = Image.open(RESOURCES / "VillageSign.png").convert("RGBA")
    # The plate is 94 of the 100 by 34 of the 40 centimetres in view.
    view = (round(PLATE * 100 / 94), round(PLATE * 40 / 94))
    sign = sign.resize(view, Image.LANCZOS)
    layer = Image.new("RGBA", (WIDE, HIGH))
    layer.paste(sign, ((WIDE - view[0]) // 2, SIGN_TOP - round(PLATE * 3 / 94)))
    plate = np.asarray(layer, np.float32) / 255
    lay(picture, np.roll(gaussian_filter(plate[..., 3], 14), 18, 0) * .7, (0, 0, 0))
    lay(picture, plate[..., 3], plate[..., :3])
    plate_high = round(PLATE * 34 / 94)

    # "Call of" hangs over the top edge.
    above = torn(word("CALL OF", SIGN_TOP - 152, 184, 720), 11, 3.4)
    above = drips(above, 5, 4, 55)
    paint(picture, above, (228, 224, 210), 20, .05)

    # "Zombies" is daubed across the bottom edge and runs down.
    below = torn(word("ZOMBIES", SIGN_TOP + plate_high - 68, 340, 1180), 31, 4.6)
    below = drips(below, 9, 11, 120)
    paint(picture, below, (178, 22, 14), 40, .08)
    # Loose drops, without the dark rim of the letters.
    lay(picture, np.clip(spatter(below, 4, 110) - below, 0, 1) * .92, (.45, .02, .015))

    alpha = picture[..., 3:]
    colour = np.where(alpha > 0, picture[..., :3] / np.maximum(alpha, 1e-4), 0)
    out = np.concatenate([np.clip(colour, 0, 1), np.clip(alpha, 0, 1)], 2)
    image = Image.fromarray((out * 255 + .5).astype(np.uint8), "RGBA")
    used = image.getchannel("A").point(lambda a: 255 if a > 4 else 0).getbbox()
    print("size", image.size, "used", used)
    image.save(Path(sys.argv[1]) if len(sys.argv) > 1 else RESOURCES / "Title.png")


if __name__ == "__main__":
    main()
