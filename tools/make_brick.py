"""Draws the brick of the village: Dutch waal format in a random bond, plus the slow stains that lie over every surface.

    python tools/make_brick.py

Writes Game/Assets/Oploo/Surfaces/village_brick_{Diffuse,nor_gl}.jpg, village_brick_{Rough.jpg,Smooth.png} and
surface_stains.png. One brick tile is 1.25 m. The stains are neutral at half grey in linear light, for URP's detail map.
"""
import os
import sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, os.path.join(HERE, "characters"))
OUT = os.path.join(ROOT, "Game", "Assets", "Oploo", "Surfaces")
N, TILE = 2048, 1250.0                  # pixels, millimetres
COURSES, HALVES = 20, 12                # course height 62.5 mm, half brick 104 mm
JOINT = 10.5
rng = np.random.default_rng(1507)

FIRED = [((151, 87, 66), 5), ((139, 78, 60), 5), ((163, 98, 73), 4), ((128, 72, 58), 3), ((166, 108, 84), 1.5), ((112, 70, 60), .7), ((146, 95, 80), 2)]
MORTAR = (158, 149, 133)


def field(fy, fx=None, seed=0, octaves=4, gain=.5):
    """Smooth noise that wraps, 0..1, built in frequency space of a small lattice."""
    r = np.random.default_rng(seed)
    fx = fx or fy
    total, amp, norm = np.zeros((N, N), np.float32), 1.0, 0.0
    for _ in range(octaves):
        if max(fx, fy) > N:
            break
        lattice = r.random((fy, fx), np.float32)
        y, x = np.arange(N) * fy / N, np.arange(N) * fx / N
        iy, ix = y.astype(int), x.astype(int)
        ty, tx = y - iy, x - ix
        ty, tx = (ty * ty * (3 - 2 * ty))[:, None].astype(np.float32), (tx * tx * (3 - 2 * tx))[None].astype(np.float32)
        a, b = lattice[iy % fy], lattice[(iy + 1) % fy]
        row = a + (b - a) * ty
        c, d = row[:, ix % fx], row[:, (ix + 1) % fx]
        total += amp * (c + (d - c) * tx)
        norm += amp
        amp *= gain
        fy, fx = fy * 2, fx * 2
    return total / norm


def bond():
    """Per course the left ends of its bricks, in half bricks. Joints never stand above each other."""
    rows, last = [], set()
    for c in range(COURSES):
        for _ in range(400):
            start = (c % 2) * .5 + rng.integers(0, 2)
            at, ends, run = start, [], 0
            while at < start + HALVES:
                size = 1 if rng.random() < .36 and run < 2 else 2
                if at + size > start + HALVES:
                    size = 1
                run = run + 1 if size == 1 else 0
                ends.append((at, size))
                at += size
            joints = {a % HALVES for a, _ in ends}
            if not joints & last:
                break
        rows.append(ends)
        last = joints
    return rows


def main():
    mm = TILE / N
    course, half = TILE / COURSES, TILE / HALVES
    warp_x, warp_y = (field(24, seed=3) - .5) * 5, (field(24, seed=4) - .5) * 4
    rough_edge = (field(170, seed=5, octaves=3) - .5) * 5
    grain, pits, cloud = field(512, seed=6, octaves=2), field(230, seed=7, octaves=3), field(20, 34, seed=8, octaves=4)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) * mm

    colour = np.empty((N, N, 3), np.float32)
    colour[:] = np.array(MORTAR, np.float32) * (.86 + .28 * field(120, seed=9, octaves=4)[..., None])
    height = 1.1 * field(200, seed=10, octaves=3)
    gloss = np.full((N, N), 28, np.float32)
    weights = np.array([w for _, w in FIRED])
    whole = []
    for c, ends in enumerate(bond()):
        y0 = c * course
        for at, size in ends:
            w, h = size * half - JOINT, course - JOINT
            w, h = w + rng.uniform(-3, 2), h + rng.uniform(-2, 1.5)
            cx, cy = (at + size / 2) * half + rng.uniform(-1.5, 1.5), y0 + course / 2 + rng.uniform(-1, 1)
            if size == 2 and h / 2 < cy < TILE - h / 2:
                whole.append((cx % TILE / TILE, 1 - cy / TILE))
            pad = 6
            rows = np.arange(int((cy - h / 2 - pad) / mm), int((cy + h / 2 + pad) / mm) + 1)
            cols = np.arange(int((cx - w / 2 - pad) / mm), int((cx + w / 2 + pad) / mm) + 1)
            block = np.ix_(rows % N, cols % N)
            turn = rng.normal(0, .004)
            dx, dy = (cols * mm - cx)[None].astype(np.float32), (rows * mm - cy)[:, None].astype(np.float32)
            dx, dy = dx + dy * turn + warp_x[block], dy - dx * turn + warp_y[block]
            r = 3.5
            qx, qy = np.abs(dx) - w / 2 + r, np.abs(dy) - h / 2 + r
            edge = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r + rough_edge[block]
            on = np.clip(.5 - edge / 1.4, 0, 1)
            tone = np.array(FIRED[rng.choice(len(FIRED), p=weights / weights.sum())][0], np.float32) * rng.uniform(.94, 1.05)
            # Fire marks: one side of a brick is a little darker, and sand from the mould stays pale.
            lean = np.clip(dx / w * rng.uniform(-.28, .28) + dy / h * rng.uniform(-.12, .12), -.2, .2)
            shade = 1 + lean + (cloud[block] - .5) * .34 + (grain[block] - .5) * .22
            sand = np.clip((pits[block] - .57) * 3.2, 0, 1) * rng.uniform(.05, .42)
            hole = np.clip((.235 - pits[block]) * 9, 0, 1)
            face = tone * shade[..., None]
            face = face * (1 - sand[..., None]) + np.array((186, 150, 122), np.float32) * sand[..., None]
            face *= (1 - .42 * hole)[..., None]
            # The rim is worn and slightly lighter.
            face *= (1 + .10 * np.clip(1 + edge / 5, 0, 1))[..., None]
            colour[block] = colour[block] * (1 - on[..., None]) + face * on[..., None]
            tilt = dx / w * rng.normal(0, .9) + dy / h * rng.normal(0, .7)
            top = 6 + rng.normal(0, .5) + tilt - 1.6 * np.clip(1 + edge / 4.5, 0, 1) ** 2 - 1.8 * hole + (grain[block] - .5) * 1.1 + (cloud[block] - .5) * 1.2
            height[block] = height[block] * (1 - on) + top * on
            gloss[block] = gloss[block] * (1 - on) + (62 + 40 * (cloud[block] - .5) - 30 * hole) * on
    # Soot lies in the joints and under the arrises.
    soft = np.asarray(Image.fromarray(height).resize((N // 8, N // 8), Image.BOX).resize((N, N), Image.BICUBIC))
    colour *= np.clip(1 + (height - soft) * .035, .72, 1.08)[..., None]

    step = 2 * mm
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / step
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / step
    normal = np.stack([-gx, gy, np.full_like(gx, 1.0)], -1)       # rows run down, green points up
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    base = os.path.join(OUT, "village_brick_")
    diffuse = np.clip(colour, 0, 255).astype(np.uint8)
    Image.fromarray(diffuse).save(base + "Diffuse.jpg", quality=92, subsampling=0)
    Image.fromarray(((normal * .5 + .5) * 255 + .5).astype(np.uint8)).save(base + "nor_gl.jpg", quality=92, subsampling=0)
    smooth = np.clip(gloss, 0, 255).astype(np.uint8)
    Image.fromarray(255 - smooth).save(base + "Rough.jpg", quality=90)
    mask = np.zeros((N, N, 4), np.uint8)
    mask[..., 3] = smooth
    Image.fromarray(mask[::2, ::2]).save(base + "Smooth.png")
    print("brick mean", diffuse.reshape(-1, 3).mean(0).round(), "smoothness", smooth.mean().round())

    # World/HouseEntrance.cs stands these up in its lintels.
    print("whole bricks", ", ".join(f"new({u:.3f}f,{v:.3f}f)" for u, v in whole[::5]))

    # Broad damp and dust, and narrow streaks that run down. Mean .5.
    broad, patch, streak = field(3, seed=21, octaves=5, gain=.55), field(9, seed=22, octaves=4), field(5, 60, seed=23, octaves=3)
    stain = .5 + (broad - broad.mean()) * .62 + (patch - patch.mean()) * .28 + (streak - streak.mean()) * .10
    stain = np.clip(stain - stain.mean() + .5, .2, .8)
    tint = np.stack([stain * 1.012, stain, .5 + (stain - .5) * .92], -1)
    size = 1024
    image = Image.fromarray(np.clip(tint * 255, 0, 255).astype(np.uint8)).resize((size, size), Image.BOX)
    image.save(os.path.join(OUT, "surface_stains.png"))
    print("stain range", stain.min().round(2), stain.max().round(2))


if __name__ == "__main__":
    main()
