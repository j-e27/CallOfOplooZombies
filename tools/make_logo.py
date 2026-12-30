"""Typeset the menu title and Windows marks with the game's bundled face."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Game/Assets/Oploo"
FONT = ASSETS / "Resources/BarlowCondensed-Bold.ttf"
BONE = "#fff0d9"
RED = "#c22322"
INK = "#201718"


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
    # Design 14 uses a 400 by 205 grid. Typeset at 5x for the tilted edges.
    art = Image.new("RGBA", (2000, 1025))
    pen = ImageDraw.Draw(art)

    def cut(colour, *points):
        pen.polygon([(5*x, 5*y) for x, y in points], colour)

    cut(RED, (12, 32), (392, 32), (380, 146), (5, 146))
    cut(INK, (22, 29), (139, 29), (139, 60), (22, 60))
    line(art, "CALL OF", (160, 174, 490, 90), BONE, 96)
    line(art, "OPLOO", (135, 305, 1730, 380), BONE, 0)
    line(art, "ZOMBIES", (135, 765, 1730, 150), "#ffe9cc", 240)
    cut(INK, (4, 87), (216, 80), (4, 94))
    cut(INK, (385, 121), (158, 128), (385, 115))
    for x in range(256, 370, 9):
        pen.rectangle((x*5, 208, x*5+19, 252), "#f9d5a5")
    art = art.rotate(4, Image.Resampling.BICUBIC, center=(985, 520))
    art.save(ASSETS / "Resources/Title.png")


def icon():
    art = Image.new("RGBA", (1024, 1024))
    pen = ImageDraw.Draw(art)
    pen.rounded_rectangle((38, 38, 986, 986), 135, RED, INK, 30)
    line(art, "O", (208, 142, 608, 740), BONE, 0)
    pen.polygon([(28, 401), (746, 348), (28, 473)], INK)
    pen.polygon([(996, 708), (306, 731), (996, 638)], INK)
    art = art.rotate(4, Image.Resampling.BICUBIC)
    art.save(ASSETS / "Editor/OplooIcon.png")
    art.save(ROOT / "tools/installer/art/Game.ico", sizes=[(i, i) for i in (16, 24, 32, 48, 64, 128, 256)])


if __name__ == "__main__":
    title()
    icon()
