#!/usr/bin/env python3
"""Jade inclusion decals: mostly transparent, with nephrite-style mineral features.

Layers, all drawn wrap-aware (every shape is also drawn at x-W and x+W, so the edges continue
across the shell seam):

  1. pale grey-white mineral veins with small branches
  2. gold / yellow mineral streaks following some of those veins
  3. black flecks, clustered near the veins
  4. a few dark-red flecks

Usage: make_jade_decal.py <out.png> [--seed 1] [--veins 5]
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

WHITE = (236, 239, 232, 210)
GOLD = (206, 168, 62, 225)
BLACK = (16, 16, 16, 215)
RED = (122, 38, 30, 205)


def wrap_draw(fn, x, y, w, h):
    """Call fn at x, x-W and x+W so shapes cross the seam continuously."""
    for shift in (-w, 0, w):
        fn(x + shift, y)


def vein(draw, x0, y0, length, width, rng, W, H):
    points = [(x0, y0)]
    angle = rng.uniform(-0.9, 0.9)
    x, y = x0, y0
    steps = rng.randint(6, 12)
    for _ in range(steps):
        angle += rng.uniform(-0.45, 0.45)
        step = length / steps
        x += math.cos(angle) * step
        y += math.sin(angle) * step * 0.7
        points.append((x, y))
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        for shift in (-W, 0, W):
            draw.line([(ax + shift, ay), (bx + shift, by)], fill=WHITE,
                      width=max(1, int(width)), joint="curve")
    # one or two short branches
    for _ in range(rng.randint(0, 2)):
        bx, by = rng.choice(points)
        ba = rng.uniform(0, math.tau)
        bl = length * rng.uniform(0.15, 0.35)
        ex, ey = bx + math.cos(ba) * bl, by + math.sin(ba) * bl * 0.7
        for shift in (-W, 0, W):
            draw.line([(bx + shift, by), (ex + shift, ey)], fill=WHITE,
                      width=max(1, int(width * 0.6)), joint="curve")
    return points


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "jade.png"
    seed, veins = 1, 5
    W, H = 4096, 2048
    args = sys.argv[2:]
    for i, a in enumerate(args):
        if a == "--seed":
            seed = int(args[i + 1])
        elif a == "--veins":
            veins = int(args[i + 1])
    rng = np.random.default_rng(seed)
    import random
    py = random.Random(seed)
    S = 2

    layer = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    vein_paths = []
    for _ in range(veins):
        x0 = py.uniform(0, W) * S
        y0 = py.uniform(0.1, 0.9) * H * S
        length = py.uniform(0.18, 0.42) * W * S
        width = py.uniform(0.004, 0.012) * W * S
        vein_paths.append((vein(d, x0, y0, length, width, py, W * S, H * S), width))

    # gold streaks along a few veins, thinner and slightly offset
    for points, width in vein_paths:
        if py.random() > 0.55:
            continue
        offset = py.uniform(-0.004, 0.004) * W * S
        for (ax, ay), (bx, by) in zip(points, points[1:]):
            for shift in (-W * S, 0, W * S):
                d.line([(ax + shift + offset, ay), (bx + shift + offset, by)], fill=GOLD,
                       width=max(1, int(width * 0.45)), joint="curve")

    # flecks: black clustered near vein points, red sparse
    def fleck(colour, count, size_range, near=None):
        for _ in range(count):
            if near and py.random() < 0.6:
                px, py_ = py.choice(near)
                px += py.uniform(-0.03, 0.03) * W * S
                py_ += py.uniform(-0.03, 0.03) * H * S
            else:
                px, py_ = py.uniform(0, W) * S, py.uniform(0, H) * S
            r = py.uniform(*size_range) * S
            for shift in (-W * S, 0, W * S):
                d.ellipse([px + shift - r, py_ - r * 0.8, px + shift + r, py_ + r * 0.8], fill=colour)

    all_points = [p for points, _ in vein_paths for p in points]
    fleck(BLACK, 150, (0.0022, 0.0085), all_points)
    fleck(RED, 50, (0.0018, 0.0055), all_points)

    # soft cloudy mineral patches under the veins
    clouds = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    cd = ImageDraw.Draw(clouds)
    for _ in range(veins * 3):
        px, py_ = py.uniform(0, W) * S, py.uniform(0, H) * S
        r = py.uniform(0.02, 0.06) * W
        # irregular cloud: several overlapping ellipses, then blurred as a group
        for _ in range(4):
            ox, oy = py.uniform(-0.5, 0.5) * r, py.uniform(-0.5, 0.5) * r
            rx, ry = r * py.uniform(0.6, 1.1), r * py.uniform(0.45, 0.9)
            cd.ellipse([(px + ox - rx) * S, (py_ + oy - ry) * S,
                        (px + ox + rx) * S, (py_ + oy + ry) * S], fill=(214, 222, 212, 45))
    clouds = clouds.filter(ImageFilter.GaussianBlur(W * 0.01))

    base = Image.alpha_composite(clouds, layer)
    img = base.resize((W, H), Image.LANCZOS)
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img.save(out)

    a = np.asarray(img)[..., 3]
    print(f"{out}: {W}x{H}, {veins} veins, coverage {(a > 8).mean() * 100:.1f}%")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
