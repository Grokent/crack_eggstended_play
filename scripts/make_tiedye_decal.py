#!/usr/bin/env python3
"""Tie-dye decal with the focal point pushed below the sheet.

Keeps the radial wedge construction that looked good, but the origin sits under the texture
(`--origin` × height, default 1.35), so inside the frame the dye enters as fanning bands from
the bottom edge instead of a sunburst centred on the egg. Empty side margins and a tip cutoff
keep the wrap seam clean.

Usage: make_tiedye_decal.py <out.png> [--seed 4] [--wedges 16] [--origin 1.35] [--tip 0.50]
"""
import math
import sys

import numpy as np
from PIL import Image, ImageFilter

RED = np.array([0.741, 0.094, 0.122], dtype=np.float32)
ORANGE = np.array([0.949, 0.416, 0.129], dtype=np.float32)
YELLOW = np.array([1.0, 0.761, 0.278], dtype=np.float32)
CREAM = np.array([1.0, 0.941, 0.847], dtype=np.float32)
PALETTE = [RED, ORANGE, YELLOW, CREAM, ORANGE, RED]


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def noise_field(h, w, rng, scale, radius=0):
    small = rng.random((max(2, h // scale), max(2, w // scale))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    if radius:
        img = img.filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(img, dtype=np.float32) / 255.0


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "tiedye.png"
    seed, wedges, origin, tip = 4, 16, 1.35, 0.50
    W, H = 4096, 2048
    args = sys.argv[2:]
    for i, a in enumerate(args):
        if a == "--seed":
            seed = int(args[i + 1])
        elif a == "--wedges":
            wedges = int(args[i + 1])
        elif a == "--origin":
            origin = float(args[i + 1])
        elif a == "--tip":
            tip = float(args[i + 1])
    rng = np.random.default_rng(seed)

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # focal point below the sheet: the dye fans in from the bottom edge
    cx = W * 0.5 + rng.uniform(-0.08, 0.08) * W
    cy = H * origin

    radius = abs(cy - H * tip)          # distance to the tip line
    dx = (xx - cx) / radius
    dy = (yy - cy) / radius
    r = np.sqrt(dx * dx + dy * dy)
    theta = np.arctan2(dy, dx)

    # angular wedges, noisy edges
    phase = (theta / (2 * math.pi)) * wedges + 0.5
    frac = np.mod(phase + noise_field(H, W, rng, 30, 2) * 0.28, 1.0)
    duty = 0.66
    inside = smoothstep(duty, duty - 0.20, frac) * smoothstep(0.0, 0.05, frac)

    # only the part between the bottom edge and the tip line
    inner = smoothstep(0.0, 0.04, (cy - yy) / H)
    tip_fade = smoothstep(1.04, 0.80, r)
    ragged = 0.80 + 0.20 * noise_field(H, W, rng, 20, 1)
    blotch = smoothstep(0.22, 0.60, noise_field(H, W, rng, 46, 5))
    grain = noise_field(H, W, rng, 4, 1)

    alpha = inside * inner * tip_fade * ragged * (0.45 + 0.55 * blotch) * (0.80 + 0.20 * grain)

    # keep the wrap edges and the area above the tips empty
    mx = int(W * 0.10)
    alpha[:, :mx] = 0
    alpha[:, -mx:] = 0
    alpha[:int(H * (1.0 - tip) - 0.02 * H)] = 0

    # colour by wedge, warmed toward the bottom
    wedge_index = np.floor(phase).astype(np.int32) % wedges
    colour = np.zeros((H, W, 3), dtype=np.float32)
    for i in range(wedges):
        colour[wedge_index == i] = PALETTE[i % len(PALETTE)]
    tint = noise_field(H, W, rng, 44, 3)[..., None]
    colour = np.clip(colour * (0.80 + 0.35 * tint), 0, 1)

    rgba = np.dstack([colour, alpha])
    img = Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA")
    img = img.filter(ImageFilter.GaussianBlur(radius=1.2))
    img.save(out)

    a = np.asarray(img)[..., 3]
    ys = np.nonzero(a > 8)[0]
    print(f"{out}: {W}x{H}, {wedges} wedges, origin {origin:.2f}H, tip {tip:.0%} "
          f"(reaches {(1 - ys.min() / H) * 100:.0f}% of sheet), coverage {(a > 8).mean() * 100:.1f}%")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
