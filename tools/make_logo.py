"""Typeset the menu title and Windows marks with the game's bundled face."""
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Game/Assets/Oploo"
FONT = ASSETS / "Resources/BarlowCondensed-Bold.ttf"
BONE = "#f3ecd9"
RUST = "#e55438"


def line(canvas, word, bounds, colour, tracking):
    font = ImageFont.truetype(str(FONT), 600)
    mask = Image.new("L", (4000, 900))
    pen = ImageDraw.Draw(mask)
    cursor = 0
    for letter in word:
        pen.text((cursor, 0), letter, font=font, fill=255)
        cursor += font.getlength(letter) + tracking
    x, y, w, h = bounds
    mask = mask.crop(mask.getbbox()).resize((w, h), Image.Resampling.LANCZOS)
    canvas.paste(colour, (x, y, x+w, y+h), mask)


def title():
    art = Image.new("RGBA", (1280, 1040))
    pen = ImageDraw.Draw(art)
    line(art, "CALL OF", (344, 90, 592, 96), BONE, 115)
    for x in (40, 1000):
        pen.rectangle((x, 134, x+240, 142), RUST)
    line(art, "OPLOO", (40, 237, 1200, 420), BONE, 4)
    line(art, "ZOMBIES", (40, 704, 1200, 216), RUST, 75)
    # A few broken ink strokes, with the type edges left crisp at menu size.
    rng = Random(23)
    for _ in range(4200):
        x, y = rng.randrange(1280), rng.randrange(210, 930)
        pen.line((x, y, x+rng.randrange(1, 10), y-2), fill=0, width=rng.choice([1, 1, 2, 4]))
    art.save(ASSETS / "Resources/Title.png")


def icon():
    art = Image.new("RGBA", (1024, 1024))
    pen = ImageDraw.Draw(art)
    pen.rounded_rectangle((14, 14, 1010, 1010), 180, "#10262b", BONE, 26)
    line(art, "O", (208, 112, 608, 800), BONE, 0)
    # Three cuts running through the O.
    for i in range(3):
        x = 70 + 97*i
        pen.polygon([(x, 942), (x+557, 92), (x+646, 58), (x+93, 902)], RUST)
    art.save(ASSETS / "Editor/OplooIcon.png")
    art.save(ROOT / "tools/installer/art/Game.ico", sizes=[(i, i) for i in (16, 24, 32, 48, 64, 128, 256)])


if __name__ == "__main__":
    title()
    icon()
