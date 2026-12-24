#!/usr/bin/env python3
"""Makes the tiling ripple map of the water: slope x and y in red and green, height in blue."""
import pathlib
import numpy as np
from PIL import Image

N = 512
OUT = pathlib.Path(__file__).resolve().parent.parent / "Game/Assets/Oploo/Resources/WaterRipples.png"


def main():
    rng = np.random.default_rng(7)
    f = np.fft.fftfreq(N, 1 / N)
    fy, fx = np.meshgrid(f, f, indexing="ij")
    k = np.hypot(fx, fy)
    k[0, 0] = 1
    # Wind ripples: a band of wave lengths, a little stronger across the wind than along it.
    band = np.exp(-(np.log(k / 9) / .62) ** 2)
    spread = .35 + .65 * (fy / k) ** 2
    spectrum = band * spread * np.exp(2j * np.pi * rng.random((N, N)))
    h = np.fft.ifft2(spectrum).real
    h /= h.std()
    # Sharper crests than troughs, as on real water.
    h = h + .22 * h * h
    h = (h - h.mean()) / h.std()
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    s = 4 * max(dx.std(), dy.std())
    rgb = np.stack([.5 + .5 * dx / s, .5 + .5 * dy / s, .5 + h / 8], -1)
    # Rows run downwards in the file and upwards in the texture.
    rgb[..., 1] = 1 - rgb[..., 1]
    Image.fromarray((rgb.clip(0, 1) * 255 + .5).astype("uint8")).save(OUT)


main()
