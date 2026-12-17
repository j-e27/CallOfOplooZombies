"""Generate Game/Assets/Oploo/FoliageCards.png: a 512 px alpha-cutout foliage atlas.

Layout (2 x 2 tiles, 256 px each; Unity UV origin is bottom-left):
    UV (0.0-0.5, 0.0-0.5)  bottom-left  -> tile 0: broadleaf tree cluster
    UV (0.5-1.0, 0.0-0.5)  bottom-right -> tile 1: small-leaf hedge spray
    UV (0.0-0.5, 0.5-1.0)  top-left     -> tile 2: grass / fern tuft
    UV (0.5-1.0, 0.5-1.0)  top-right    -> tile 3: pale blossom cluster (tintable)

Shapes are drawn supersampled at 2x and downscaled, so the alpha edge is clean.
Transparent pixels carry the tile's average foliage colour (not black) so mip
filtering does not bleed dark halos into the cutout.
"""
import math
import random
from PIL import Image, ImageDraw

FINAL = 512
S = 2                       # supersample factor
TILE = FINAL // 2           # 256 final px per tile
DRAW = TILE * S             # 512 px per tile on the drawing canvas
rng = random.Random(20261217)


def lerp(a, b, t):
    return a + (b - a) * t


def leaf_polygon(cx, cy, length, width, angle, taper=0.7, bend=0.0):
    """Outline of a pointed leaf centred on (cx, cy), pointing along +y before rotation."""
    pts_r = []
    pts_l = []
    steps = 16
    for i in range(steps + 1):
        t = i / steps
        y = (t - 0.5) * length
        half = 0.5 * width * (math.sin(math.pi * t) ** taper)
        offset = bend * math.sin(math.pi * t) * length
        pts_r.append((offset + half, y))
        pts_l.append((offset - half, y))
    pts = pts_r + pts_l[::-1][1:-1]
    ca, sa = math.cos(angle), math.sin(angle)
    return [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts], (ca, sa)


def draw_leaf(layer, cx, cy, length, width, angle, colour, vein=None, taper=0.7, bend=0.0, vein_width=3):
    draw = ImageDraw.Draw(layer)
    pts, (ca, sa) = leaf_polygon(cx, cy, length, width, angle, taper, bend)
    draw.polygon(pts, fill=colour + (255,))
    if vein is not None:
        x0 = cx - sa * length * 0.42
        y0 = cy + ca * length * 0.42
        x1 = cx + sa * length * 0.42
        y1 = cy - ca * length * 0.42
        draw.line([(x0, y0), (x1, y1)], fill=vein + (95,), width=max(1, vein_width // 2))
        for k in range(2, 6):
            t = (k / 7.0 - 0.5) * 0.7
            px = cx + sa * length * t
            py = cy - ca * length * t
            for side in (-1, 1):
                ex = px + (ca * side + sa * 0.55) * width * 0.32
                ey = py + (sa * side - ca * 0.55) * width * 0.32
                draw.line([(px, py), (ex, ey)], fill=vein + (55,), width=1)


def new_tile(base):
    return Image.new("RGBA", (DRAW, DRAW), base + (0,))


def composite(atlas, layer, col, row):
    """col,row in final-image tile grid (row 0 = top)."""
    atlas.alpha_composite(layer, (col * DRAW, row * DRAW))


def shade(colour, factor):
    return tuple(max(0, min(255, int(round(c * factor)))) for c in colour)


# ---------------------------------------------------------------- tile 0: broadleaf
def broadleaf():
    base = (64, 96, 38)
    layer = new_tile(base)
    cx = cy = DRAW / 2
    palette = [(52, 82, 34), (64, 98, 38), (78, 112, 42), (92, 124, 48), (106, 132, 52), (126, 142, 60)]
    leaves = []
    for i in range(38):
        r = DRAW * 0.40 * math.sqrt(rng.random())
        a = rng.random() * math.tau
        x = cx + math.cos(a) * r
        y = cy + math.sin(a) * r * 0.92
        length = DRAW * rng.uniform(0.27, 0.40)
        width = length * rng.uniform(0.36, 0.50)
        ang = rng.uniform(-math.pi, math.pi)
        depth = rng.random()
        leaves.append((depth, x, y, length, width, ang))
    leaves.sort()
    for depth, x, y, length, width, ang in leaves:
        col = palette[min(len(palette) - 1, int(depth * (len(palette) - 1) + rng.random() * 1.4))]
        vein = shade(col, 1.75)
        draw_leaf(layer, x, y, length, width, ang, col, vein, taper=rng.uniform(0.62, 0.86),
                  bend=rng.uniform(-0.06, 0.06), vein_width=4)
    return layer, base


# ---------------------------------------------------------------- tile 1: hedge spray
def hedge_spray():
    base = (42, 72, 34)
    layer = new_tile(base)
    draw = ImageDraw.Draw(layer)
    palette = [(38, 68, 32), (48, 82, 36), (58, 94, 40), (70, 106, 44), (84, 118, 50), (104, 132, 58)]
    twigs = 8
    for t in range(twigs):
        a0 = t * math.tau / twigs + rng.uniform(-0.22, 0.22)
        sx = DRAW * 0.5 + math.cos(a0) * DRAW * 0.06
        sy = DRAW * 0.5 + math.sin(a0) * DRAW * 0.06
        ex = DRAW * 0.5 + math.cos(a0) * DRAW * 0.40
        ey = DRAW * 0.5 + math.sin(a0) * DRAW * 0.40
        mx = (sx + ex) * 0.5 + math.cos(a0 + 1.57) * DRAW * rng.uniform(-0.07, 0.07)
        my = (sy + ey) * 0.5 + math.sin(a0 + 1.57) * DRAW * rng.uniform(-0.07, 0.07)
        draw.line([(sx, sy), (mx, my), (ex, ey)], fill=(58, 48, 30, 255), width=6)
        for k in range(16):
            u = (k + rng.random() * 0.8) / 16.0
            if u > 1:
                u = 1.0
            px = (1 - u) ** 2 * sx + 2 * (1 - u) * u * mx + u * u * ex
            py = (1 - u) ** 2 * sy + 2 * (1 - u) * u * my + u * u * ey
            side = 1 if k % 2 == 0 else -1
            ang = a0 + math.pi / 2 + side * rng.uniform(0.45, 1.05)
            length = DRAW * rng.uniform(0.15, 0.22) * (1.15 - 0.3 * u)
            width = length * rng.uniform(0.46, 0.62)
            col = palette[rng.randrange(len(palette))]
            draw_leaf(layer, px, py, length, width, ang, col, shade(col, 1.35),
                      taper=0.85, bend=rng.uniform(-0.08, 0.08), vein_width=3)
    # centre leaves close the middle of the spray
    for i in range(34):
        a = rng.random() * math.tau
        r = DRAW * 0.27 * math.sqrt(rng.random())
        x = DRAW * 0.5 + math.cos(a) * r
        y = DRAW * 0.5 + math.sin(a) * r
        length = DRAW * rng.uniform(0.15, 0.21)
        col = palette[rng.randrange(len(palette))]
        draw_leaf(layer, x, y, length, length * 0.52, rng.uniform(-math.pi, math.pi), col,
                  shade(col, 1.35), taper=0.85, vein_width=3)
    return layer, base


# ---------------------------------------------------------------- tile 2: grass tuft
def grass_tuft():
    base = (102, 128, 56)
    layer = new_tile(base)
    palette = [(78, 108, 44), (92, 122, 50), (108, 136, 56), (124, 146, 62), (140, 152, 74), (152, 150, 88)]
    bx, by = DRAW * 0.5, DRAW * 0.985
    blades = 110
    order = list(range(blades))
    rng.shuffle(order)
    for i in order:
        t = i / (blades - 1)
        spread = (t - 0.5) * 1.35 + rng.uniform(-0.1, 0.1)
        ang = -math.pi / 2 + spread
        length = DRAW * rng.uniform(0.42, 0.90) * (1.0 - 0.5 * abs(spread))
        base_w = DRAW * rng.uniform(0.036, 0.062)
        col = palette[rng.randrange(len(palette))]
        lean = spread * rng.uniform(0.35, 0.75)
        dx, dy = math.cos(ang), math.sin(ang)
        nx, ny = -dy, dx
        pts_r = []
        pts_l = []
        steps = 10
        for k in range(steps + 1):
            u = k / steps
            curve = lean * length * u * u * 0.5
            x = bx + dx * length * u + curve
            y = by + dy * length * u + abs(lean) * length * u * u * 0.12
            hw = base_w * 0.5 * (1 - u) ** 0.7
            pts_r.append((x + nx * hw, y + ny * hw))
            pts_l.append((x - nx * hw, y - ny * hw))
        pts = pts_r + pts_l[::-1]
        ImageDraw.Draw(layer).polygon(pts, fill=col + (255,))
    return layer, base


# ---------------------------------------------------------------- tile 3: blossoms
def blossoms():
    base = (236, 232, 220)
    layer = new_tile(base)
    draw = ImageDraw.Draw(layer)
    petal = [(246, 243, 232), (240, 236, 222), (250, 248, 240), (234, 228, 212)]
    centres = []
    for i in range(9):
        for attempt in range(40):
            x = DRAW * rng.uniform(0.16, 0.84)
            y = DRAW * rng.uniform(0.16, 0.84)
            if all((x - c[0]) ** 2 + (y - c[1]) ** 2 > (DRAW * 0.24) ** 2 for c in centres):
                centres.append((x, y))
                break
    # pale foliage sprays between blossoms
    for i in range(16):
        a = rng.random() * math.tau
        r = DRAW * rng.uniform(0.10, 0.42)
        x = DRAW * 0.5 + math.cos(a) * r
        y = DRAW * 0.5 + math.sin(a) * r
        length = DRAW * rng.uniform(0.12, 0.19)
        col = (198, 210, 182)
        draw_leaf(layer, x, y, length, length * 0.42, rng.uniform(-math.pi, math.pi), col,
                  shade(col, 1.12), taper=0.85, vein_width=2)
    for (x, y) in centres:
        count = rng.choice((5, 6, 6))
        petal_len = DRAW * rng.uniform(0.105, 0.145)
        petal_w = petal_len * rng.uniform(0.72, 0.92)
        phase = rng.random() * math.tau
        for p in range(count):
            ang = phase + p * math.tau / count
            px = x + math.cos(ang) * petal_len * 0.42
            py = y + math.sin(ang) * petal_len * 0.42
            col = petal[rng.randrange(len(petal))]
            draw_leaf(layer, px, py, petal_len, petal_w, ang + math.pi / 2, col,
                      shade(col, 0.9), taper=0.55, vein_width=2)
        # small warm centre
        cr = DRAW * 0.021
        draw.ellipse([x - cr, y - cr, x + cr, y + cr], fill=(226, 196, 116, 255))
        draw.ellipse([x - cr * 0.55, y - cr * 0.55, x + cr * 0.55, y + cr * 0.55], fill=(196, 158, 84, 255))
    return layer, base


def main():
    atlas = Image.new("RGBA", (DRAW * 2, DRAW * 2), (0, 0, 0, 0))
    for (col, row), builder in (
        ((0, 1), broadleaf),   # bottom-left
        ((1, 1), hedge_spray),  # bottom-right
        ((0, 0), grass_tuft),   # top-left
        ((1, 0), blossoms),     # top-right
    ):
        layer, base = builder()
        composite(atlas, layer, col, row)
    final = atlas.resize((FINAL, FINAL), Image.LANCZOS)
    out = "Game/Assets/Oploo/FoliageCards.png"
    final.save(out)
    # Report alpha coverage per tile (sanity check for the cutout).
    px = final.load()
    for name, (x0, y0) in (("broadleaf", (0, 256)), ("hedge", (256, 256)),
                           ("grass", (0, 0)), ("blossom", (256, 0))):
        covered = 0
        for y in range(y0, y0 + 256):
            for x in range(x0, x0 + 256):
                if px[x, y][3] > 96:
                    covered += 1
        print(f"{name}: {covered / (256 * 256) * 100:.1f}% opaque")
    print("wrote", out, final.size, final.mode)


if __name__ == "__main__":
    main()
