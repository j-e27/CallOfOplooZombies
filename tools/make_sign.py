"""Models and renders the shot-up place-name sign of Oploo that serves as the game's logo.

The plate is real geometry: every bullet pushes the sheet inwards before it tears through, so the
dents catch the light. Paint, rust, dirt and blood are painted from the same bullet holes.

    pip install bpy numpy scipy pillow
    python tools/make_sign.py

Writes VillageSign.png and VillageSignCrossed.png to Game/Assets/Oploo/Resources, and the small sign
of the installer. With a folder as argument it writes everything there instead.
"""
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter, map_coordinates

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Game/Assets/Oploo/Resources"

# Millimetres. The plate is 94 by 34 cm, like the one along the road.
WIDE, HIGH, CORNER = 940.0, 340.0, 25.0
BORDER = 17.0
DOT = 4                         # paint pixels in a millimetre
STEP = 0.6                      # distance between two points of the sheet
VIEW_WIDE, VIEW_HIGH = 1000.0, 400.0
PIXELS = 1500

# Where the bullets went through: x and y from the top left, and the calibre of the hole.
HOLES = [(118, 92, 13), (262, 262, 15), (402, 60, 12), (463, 214, 14), (655, 96, 15),
         (760, 268, 12.5), (858, 128, 14)]
# A load of shot at the lower left, and three bullets that did not make it through.
PELLETS = [(88, 236, 5), (121, 262, 5.5), (74, 283, 4.5), (142, 226, 4.8), (112, 298, 5), (165, 281, 4.6), (52, 252, 4.6)]
DENTS = [(330, 128, 12), (590, 280, 13), (806, 58, 10)]


def paint_grid():
    y, x = np.mgrid[0:int(HIGH * DOT), 0:int(WIDE * DOT)].astype(np.float32)
    return (x + .5) / DOT, (y + .5) / DOT


def cloud(size, seed, stretch=1.0):
    """Smooth noise over the paint, about -1 to 1. The size is in millimetres."""
    shape = (int(HIGH * DOT), int(WIDE * DOT))
    small = max(1, int(size * DOT / 4))
    low = np.random.default_rng(seed).standard_normal((shape[0] // small + 4, shape[1] // small + 4))
    low = gaussian_filter(low, (1.6 * stretch, 1.6))
    y, x = np.mgrid[0:shape[0], 0:shape[1]].astype(np.float32)
    value = map_coordinates(low, [y / small + 1, x / small + 1], order=1)
    return (value / (value.std() + 1e-6) * .5).astype(np.float32)


def ragged(angle, seed, rough):
    """The torn outline of a hole: a wobble with a handful of splits in the sheet."""
    r = np.random.default_rng(seed)
    out = np.ones_like(angle)
    for k in range(2, 9):
        out += rough / k * r.uniform(.5, 1.4) * np.sin(k * angle + r.uniform(0, 6.28))
    for _ in range(r.integers(4, 7)):
        gap = np.abs((angle - r.uniform(-np.pi, np.pi) + np.pi) % (2 * np.pi) - np.pi)
        out += r.uniform(.25, .6) * np.clip(1 - gap / .2, 0, 1) ** 1.5
    return out


def corners(x, y, grow=0.0):
    """Signed distance to the outline of the plate, negative inside."""
    radius = max(1.0, CORNER + grow)
    dx = np.abs(x - WIDE / 2) - (WIDE / 2 + grow - radius)
    dy = np.abs(y - HIGH / 2) - (HIGH / 2 + grow - radius)
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - radius


def shape(x, y):
    """Height of the sheet at a point, and whether there is any sheet left."""
    # Years of wind and one car have left the plate slightly twisted, with a folded corner.
    z = 3.5 * np.sin(x / WIDE * 5.1 + .6) * np.cos(y / HIGH * 2.2) + 1.2 * np.sin(x / 71 + y / 53)
    fold = np.clip(((x - WIDE) * .62 + (y - HIGH) * .78 + 78) / 78, 0, None)
    z -= 42 * fold ** 1.7
    fold = np.clip((-x * .75 - y * .66 + 46) / 46, 0, None)
    z += 14 * fold ** 1.6
    there = corners(x, y) < 0
    for i, (cx, cy, r) in enumerate(HOLES + PELLETS):
        small = r < 8
        angle = np.arctan2(y - cy, x - cx)
        far = np.hypot(x - cx, y - cy)
        lean = 1 + .18 * np.cos(angle - i * 2.1)
        edge = r * ragged(angle, 100 + i, .1)
        reach = r * (2.1 if small else 2.5) * lean
        # A wide funnel, a sharp lip where the metal gave way, and a faint swelling around it.
        z -= r * (1.0 if small else 1.45) * np.exp(-(far / reach) ** 2)
        z -= r * 1.3 * np.exp(-np.clip(far - r * .9, 0, None) / (r * .28))
        z += r * .12 * np.exp(-((far - reach * 1.75) / (r * .8)) ** 2)
        there &= far > edge
    for i, (cx, cy, r) in enumerate(DENTS):
        far = np.hypot(x - cx, (y - cy) * 1.08)
        z -= r * 1.25 * np.exp(-(far / (r * 1.35)) ** 2) + r * .4 * np.exp(-(far / (r * 3)) ** 2)
        z += r * .1 * np.exp(-((far - r * 2.9) / (r * .7)) ** 2)
    return z, there


def over(base, colour, amount):
    return base + (np.asarray(colour, np.float32) - base) * amount[..., None]


def lettering(crossed):
    """Clean paint, drawn large and brought back so that the edges are smooth."""
    big = 2
    size = (int(WIDE * DOT * big), int(HIGH * DOT * big))
    image = Image.new("L", size, 0)
    draw = ImageDraw.Draw(image)
    s = DOT * big
    font = ImageFont.truetype(str(RESOURCES / "SignLettering.ttf"), round(HIGH * .43 / .7 * s))
    left, _, right, _ = draw.textbbox((0, 0), "Oploo", font=font, anchor="ls")
    capital = draw.textbbox((0, 0), "l", font=font, anchor="ls")
    # The capitals stand slightly high, which leaves room for the tail of the p.
    base = HIGH * .455 * s - (capital[1] + capital[3]) / 2
    draw.text((size[0] / 2 - (left + right) / 2, base), "Oploo", font=font, fill=255, anchor="ls")
    white = np.asarray(image.resize((size[0] // big, size[1] // big), Image.LANCZOS), np.float32) / 255
    x, y = paint_grid()
    white = np.maximum(white, np.clip(corners(x, y, -BORDER) * DOT + .5, 0, 1))
    red = np.zeros_like(white)
    if crossed:
        w, h = WIDE - 2 * BORDER, HIGH - 2 * BORDER
        long = np.hypot(w, h)
        away = np.abs((x - WIDE / 2) * h + (y - HIGH / 2) * w) / long
        red = np.clip((HIGH * .05 - away) * DOT + .5, 0, 1) * np.clip(-corners(x, y, -BORDER) * DOT + .5, 0, 1)
    return white, red


def blood_mask(x, y):
    """Thrown from the right: drops stretched along their flight, then runs under the heavy ones."""
    r = np.random.default_rng(12)
    ox, oy = 806.0, 196.0
    field = np.zeros_like(x)

    def drop(cx, cy, long, wide, angle, weight=1.0):
        reach = max(long, wide) * 2.6
        x0, x1 = int(max(0, cx - reach) * DOT), int(max(0, cx + reach) * DOT)
        y0, y1 = int(max(0, cy - reach) * DOT), int(max(0, cy + reach) * DOT)
        if x1 <= x0 or y1 <= y0:
            return
        dx, dy = x[y0:y1, x0:x1] - cx, y[y0:y1, x0:x1] - cy
        if dx.size == 0:
            return
        a = dx * np.cos(angle) + dy * np.sin(angle)
        b = dy * np.cos(angle) - dx * np.sin(angle)
        field[y0:y1, x0:x1] += weight * np.exp(-((a / long) ** 2 + (b / wide) ** 2) * .7)

    for _ in range(26):
        angle = r.uniform(0, 6.28)
        far = 27 * r.random() ** .7
        size = r.uniform(7, 17)
        drop(ox + far * np.cos(angle) * 1.5, oy + far * np.sin(angle), size * r.uniform(1, 1.5), size, angle)
    for _ in range(330):
        angle = r.normal(np.pi, .7) if r.random() < .66 else r.uniform(0, 6.28)
        far = 38 + abs(r.normal(0, 92))
        size = r.uniform(.7, 2.1) + 2.8 * r.random() ** 7
        drop(ox + far * np.cos(angle), oy + far * np.sin(angle) * .8, size * r.uniform(1.2, 1 + min(far, 90) / 40), size, angle, 1.5)
    for _ in range(9):
        cx = ox + r.uniform(-44, 40)
        y0, length, wide = oy + r.uniform(4, 24), r.uniform(35, 120), r.uniform(1.8, 3.4)
        t = np.linspace(0, 1, 70)
        for k in t:
            drop(cx + 1.3 * np.sin(k * 5 + cx), y0 + length * k, 3, wide * (1 - .45 * k), 0, .5)
        drop(cx + 1.3 * np.sin(5 + cx), y0 + length, wide * 1.9, wide * 1.15, np.pi / 2, 1.2)
    ragged_edge = field + .07 * cloud(3, 71)
    return np.clip((ragged_edge - .5) * 7, 0, 1), field


def paint(crossed):
    x, y = paint_grid()
    white, red = lettering(crossed)
    blue = np.array([.0055, .058, .285], np.float32)
    colour = np.broadcast_to(blue, x.shape + (3,)).copy()
    colour = over(colour, (.80, .80, .76), white)
    colour = over(colour, (.62, .012, .008), red)
    rough = np.full_like(x, .42)
    metal = np.zeros_like(x)

    fine, middle, wide = cloud(1.2, 1), cloud(9, 2), cloud(70, 3)
    colour *= (1 + .10 * wide + .05 * middle)[..., None]
    # The sun has bleached the top.
    colour = over(colour, (.24, .30, .42), np.clip(.07 - y / HIGH * .12 + .03 * wide, 0, 1))

    # Paint gone down to the metal, first with a rim of primer around it.
    bare = np.full_like(x, -9.0)
    for i, (cx, cy, r) in enumerate(HOLES + PELLETS + DENTS):
        far = np.hypot(x - cx, y - cy)
        angle = np.arctan2(y - cy, x - cx)
        spread = 1.55 if r < 8 else 1.75
        if i >= len(HOLES) + len(PELLETS):
            spread = .75
        flake = r * spread * ragged(angle, 300 + i, .5)
        bare = np.maximum(bare, flake - far + 2.4 * middle + .8 * fine)
    rim = corners(x, y)
    bare = np.maximum(bare, rim + 1.0 + 3.4 * np.clip(middle - .35, 0, None) + .8 * fine)
    rng = np.random.default_rng(94)
    skip = cloud(6, 23)
    for _ in range(30):
        # Scratches from branches and from whoever tried to take the sign home.
        cx, cy, length = rng.uniform(0, WIDE), rng.uniform(0, HIGH), 14 + 130 * rng.random() ** 2.2
        angle = rng.normal(-.35, .28)
        a = (x - cx) * np.cos(angle) + (y - cy) * np.sin(angle)
        b = np.abs((y - cy) * np.cos(angle) - (x - cx) * np.sin(angle) + .003 * a * a * rng.uniform(-1, 1))
        width = rng.uniform(.1, .5) * np.clip(1 - np.abs(a) / length * 2, 0, 1) + .17 * np.minimum(skip, .5)
        bare = np.maximum(bare, np.where(np.abs(a) < length / 2, width - b + .22 * fine, -9))
    chips = np.clip(cloud(5, 21) * .8 + cloud(45, 22) * .7 - 1.42, 0, None) * 9
    bare = np.maximum(bare, np.where(chips > 0, chips, -9))

    primer = np.clip((bare + 1.3) * 2.2, 0, 1)
    steel = np.clip(bare * 2.2, 0, 1)
    colour = over(colour, (.34, .33, .30), primer * .85)
    colour = over(colour, (.36, .35, .33), steel)
    colour *= (1 - .22 * steel * np.clip(cloud(2.5, 31), 0, 1))[..., None]
    metal = np.maximum(metal, steel * .85)
    rough = rough + (.36 - rough) * steel

    # Rust starts on the bare metal and washes down with the rain.
    patch = np.clip(cloud(7, 41) * 1.1 + .15, 0, 1) * steel
    run = np.zeros_like(x)
    r = np.random.default_rng(7)
    for cx, cy, size in HOLES + PELLETS + DENTS[:2]:
        for _ in range(6 if size > 8 else 3):
            sx = cx + r.uniform(-1.1, 1.1) * size
            length, w = r.uniform(2, 8.5) * size, r.uniform(.12, .42) * size
            down = (y - cy - size * .7) / length
            fade = np.where((down > 0) & (down < 1), (1 - np.clip(down, 0, 1)) ** 1.3 * np.clip(down * 12, 0, 1), 0)
            run += fade * np.exp(-((x - sx - 1.5 * np.sin(y / 23 + sx)) / w) ** 2) * r.uniform(.3, .8)
    run = np.clip(run * (1 + .35 * cloud(4, 43, 4)), 0, .85)
    colour = over(colour, (.115, .036, .010), run)
    colour = over(colour, (.17, .052, .013), patch * .9)
    rough = rough + (.85 - rough) * np.maximum(patch, run * .7)
    metal *= 1 - patch

    # Dirt: a film with streaks where water ran, and mud thrown up from the road.
    streak = np.clip(.5 + cloud(10, 51, 9) * .55, 0, 1)
    film = np.clip(.10 + .16 * streak + .10 * wide + .20 * np.clip((y / HIGH - .55) * 1.8, 0, 1), 0, .6)
    film += .30 * np.exp(-np.clip(-rim - BORDER * .1, 0, None) / 9) * np.clip(.6 + middle, 0, 1)
    colour = over(colour, (.066, .040, .018), np.clip(film * 1.15 + .10 * streak * white, 0, .75))
    mud = np.zeros_like(x)
    r = np.random.default_rng(31)
    for _ in range(520):
        size = r.uniform(.4, 1.3) + 4.2 * r.random() ** 9
        cx, cy = r.uniform(0, WIDE), HIGH - abs(r.normal(0, 85))
        x0, x1 = int(max(0, cx - 3 * size) * DOT), int((cx + 3 * size) * DOT)
        y0, y1 = int(max(0, cy - 4 * size) * DOT), int((cy + 4 * size) * DOT)
        spot = np.hypot(x[y0:y1, x0:x1] - cx, (y[y0:y1, x0:x1] - cy) * .75)
        mud[y0:y1, x0:x1] = np.maximum(mud[y0:y1, x0:x1], np.clip((size - spot) * 1.6 + .35 * middle[y0:y1, x0:x1], 0, 1))
    splash = np.clip((.75 * cloud(16, 61) + .3 * middle + .3 * cloud(2.6, 63) + (y - HIGH + 20) / 30) * 1.5, 0, 1)
    mud = np.maximum(mud * .9, splash * .85) * np.clip(.85 + .3 * cloud(1.6, 64), 0, 1)
    colour = over(colour, (.080, .040, .014), mud)
    rough = rough + (.92 - rough) * np.maximum(mud, film * .5)

    blood, thick = blood_mask(x, y)
    deep = np.clip(thick - .5, 0, 1.2) / 1.2
        # Thin blood is still red, thick blood has dried nearly black.
    dried = np.array([.19, .005, .004], np.float32) * (1 - .8 * np.clip(deep * 1.3 + .22 * middle, 0, 1))[..., None]
    alpha = blood[..., None]
    colour = colour * (1 - alpha) + dried * alpha
    rough = rough + (.24 + .12 * middle.clip(0, 1) - rough) * blood
    metal *= 1 - blood
    lift = .55 * blood * (.5 + deep) + .22 * mud - .35 * steel + .03 * fine
    return np.clip(colour, 0, 1), np.clip(rough, .08, 1), np.clip(metal, 0, 1), lift


def as_image(name, data, linear):
    data = np.asarray(data, np.float32)
    if data.ndim == 2:
        data = np.repeat(data[..., None], 3, 2)
    h, w = data.shape[:2]
    image = bpy.data.images.new(name, w, h, float_buffer=True)
    # The paint is worked out in linear light, which is what a float image holds.
    image.colorspace_settings.name = "Non-Color" if linear else "Linear Rec.709"
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :3] = data[::-1]
    image.pixels.foreach_set(rgba.ravel())
    image.update()
    return image


def build_sheet():
    nx, ny = int(WIDE / STEP) + 1, int(HIGH / STEP) + 1
    x, y = np.meshgrid(np.linspace(0, WIDE, nx), np.linspace(0, HIGH, ny))
    z, there = shape(x, y)
    points = np.stack([x - WIDE / 2, HIGH / 2 - y, z], -1).reshape(-1, 3) / 1000
    keep = there[:-1, :-1] & there[1:, :-1] & there[:-1, 1:] & there[1:, 1:]
    row, column = np.nonzero(keep)
    first = row * nx + column
    faces = np.stack([first, first + nx, first + nx + 1, first + 1], -1)
    mesh = bpy.data.meshes.new("Sign")
    mesh.vertices.add(len(points))
    mesh.vertices.foreach_set("co", points.astype(np.float32).ravel())
    mesh.loops.add(faces.size)
    mesh.loops.foreach_set("vertex_index", faces.astype(np.int32).ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set("loop_start", np.arange(0, faces.size, 4, dtype=np.int32))
    layer = mesh.uv_layers.new(name="Paint")
    uv = np.stack([x / WIDE, 1 - y / HIGH], -1).reshape(-1, 2)[faces.ravel()]
    layer.data.foreach_set("uv", uv.astype(np.float32).ravel())
    mesh.update(calc_edges=True)
    mesh.shade_smooth()
    sheet = bpy.data.objects.new("Sign", mesh)
    bpy.context.collection.objects.link(sheet)
    solid = sheet.modifiers.new("Thickness", "SOLIDIFY")
    solid.thickness = .0018
    solid.offset = -1
    return sheet


def dress(sheet, crossed):
    colour, rough, metal, lift = paint(crossed)
    material = bpy.data.materials.new("Paint")
    material.use_nodes = True
    nodes, links = material.node_tree.nodes, material.node_tree.links
    surface = nodes["Principled BSDF"]

    def picture(name, data, linear):
        node = nodes.new("ShaderNodeTexImage")
        node.image = as_image(name, data, linear)
        node.extension = "EXTEND"
        return node.outputs["Color"]

    links.new(picture("Colour", colour, False), surface.inputs["Base Color"])
    links.new(picture("Roughness", rough, True), surface.inputs["Roughness"])
    links.new(picture("Metal", metal, True), surface.inputs["Metallic"])
    surface.inputs["Specular IOR Level"].default_value = .32
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Distance"].default_value = .001
    bump.inputs["Strength"].default_value = .8
    links.new(picture("Lift", lift, True), bump.inputs["Height"])
    links.new(bump.outputs["Normal"], surface.inputs["Normal"])
    sheet.data.materials.clear()
    sheet.data.materials.append(material)


def light(name, place, size, power, colour):
    lamp = bpy.data.lights.new(name, "AREA")
    lamp.shape = "RECTANGLE"
    lamp.size, lamp.size_y = size
    lamp.energy = power
    lamp.color = colour
    thing = bpy.data.objects.new(name, lamp)
    thing.location = place
    from mathutils import Vector
    thing.rotation_euler = (-Vector(place)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(thing)


def stage(samples):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.resolution_x = PIXELS
    scene.render.resolution_y = round(PIXELS * VIEW_HIGH / VIEW_WIDE)
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    camera = bpy.data.cameras.new("Camera")
    camera.type = "ORTHO"
    camera.ortho_scale = VIEW_WIDE / 1000
    eye = bpy.data.objects.new("Camera", camera)
    eye.location = (0, 0, 2)
    scene.collection.objects.link(eye)
    scene.camera = eye
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (.55, .65, .85, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = .3
    scene.world = world
    # A low sun from the upper left rakes over the dents.
    light("Sun", (-1.5, 1.25, .95), (.35, .35), 78, (1, .93, .82))
    light("Sky", (.7, .9, 1.6), (1.6, .8), 14, (.75, .85, 1))
    return scene


def finish(path):
    """Closes the holes with darkness, so that no bright background shows through them."""
    picture = np.asarray(Image.open(path).convert("RGBA"), np.float32) / 255
    h, w = picture.shape[:2]
    y, x = np.mgrid[0:h, 0:w]
    x = (x + .5) / w * VIEW_WIDE - (VIEW_WIDE - WIDE) / 2
    y = (y + .5) / h * VIEW_HIGH - (VIEW_HIGH - HIGH) / 2
    hole = np.zeros((h, w), np.float32)
    for cx, cy, r in HOLES + PELLETS:
        hole = np.maximum(hole, np.clip((r * 2.2 - np.hypot(x - cx, y - cy)) / 2, 0, 1))
    alpha = picture[..., 3]
    whole = np.maximum(alpha, hole * .93)
    share = np.where(whole > 0, alpha / np.maximum(whole, 1e-4), 0)[..., None]
    picture[..., :3] = picture[..., :3] * share + np.array([.012, .012, .014]) * (1 - share)
    picture[..., 3] = whole
    image = Image.fromarray((np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8), "RGBA")
    image.save(path, optimize=True)
    return image


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    samples = int(sys.argv[2]) if len(sys.argv) > 2 else 96
    scene = stage(samples)
    sheet = build_sheet()
    for name, crossed in (("VillageSign", False), ("VillageSignCrossed", True)):
        dress(sheet, crossed)
        path = (folder or RESOURCES) / f"{name}.png"
        scene.render.filepath = str(path)
        bpy.ops.render.render(write_still=True)
        image = finish(path)
        if not crossed:
            small = Image.new("RGBA", (160, 160))
            shrunk = image.resize((160, round(160 * VIEW_HIGH / VIEW_WIDE)), Image.LANCZOS)
            small.paste(shrunk, (0, (160 - shrunk.height) // 2))
            small.save((folder or ROOT / "tools/installer/art") / "sign.png")


if __name__ == "__main__":
    main()
