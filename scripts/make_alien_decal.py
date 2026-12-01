#!/usr/bin/env python3
"""Generate a sparse alien-writing decal sheet for the egg shell.

9 glyphs on a jittered 3x3 lattice, fluorescent blue with a glow halo, transparent
background, large empty gaps and a wide clean margin. Deterministic: same seed, same sheet.

Usage: make_alien_decal.py <out.png> [--seed 7] [--width 4096] [--height 2048]
"""
import math
import random
import sys
from PIL import Image, ImageDraw, ImageFilter

CORE = (170, 248, 255, 255)
MID = (40, 205, 255, 255)
HALO = (0, 105, 255, 255)


def draw_glyph(draw, cx, cy, size, rng):
    """One compact rune: a connected angular path, sometimes with a ring accent."""
    points = rng.randint(4, 7)
    angle = rng.uniform(0, math.tau)
    x, y = cx, cy
    path = [(x, y)]
    limit = size * 0.5
    for _ in range(points - 1):
        angle += rng.uniform(0.5, 1.5) * rng.choice((-1, 1))
        step = size * rng.uniform(0.22, 0.38)
        nx = x + math.cos(angle) * step
        ny = y + math.sin(angle) * step
        # keep the rune compact: reflect the step back inside the cell
        if abs(nx - cx) > limit or abs(ny - cy) > limit:
            nx = x - math.cos(angle) * step * 0.7
            ny = y - math.sin(angle) * step * 0.7
        x, y = nx, ny
        path.append((x, y))
    width = max(6, int(size * rng.uniform(0.055, 0.085)))
    draw.line(path, fill=CORE, width=width, joint="curve")
    for px, py in (path[0], path[-1]):
        if rng.random() < 0.5:
            r = width * 0.9
            draw.ellipse([px - r, py - r, px + r, py + r], fill=CORE)

    if rng.random() < 0.55:
        r = size * rng.uniform(0.16, 0.26)
        offset = size * 0.28
        ox = cx + rng.uniform(-offset, offset)
        oy = cy + rng.uniform(-offset, offset)
        if rng.random() < 0.5:
            draw.ellipse([ox - r, oy - r, ox + r, oy + r], outline=CORE, width=max(5, int(size * 0.05)))
        else:
            start = rng.uniform(0, 360)
            draw.arc([ox - r, oy - r, ox + r, oy + r], start, start + rng.uniform(120, 260),
                     fill=CORE, width=max(5, int(size * 0.05)))


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "alien_script.png"
    seed = 7
    glow = "strong"
    W, H = 4096, 2048
    args = sys.argv[2:]
    for i, a in enumerate(args):
        if a == "--seed":
            seed = int(args[i + 1])
        elif a == "--width":
            W = int(args[i + 1])
        elif a == "--height":
            H = int(args[i + 1])
        elif a == "--glow":
            glow = args[i + 1]
    rng = random.Random(seed)

    # Draw at 2x then downsample: cheap anti-aliasing without numpy.
    S = 2
    canvas = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)

    margin_x, margin_y = int(W * 0.10), int(H * 0.14)
    glyph = min(W / 3.0, H / 3.0) * 0.52

    # Haphazard but non-bunching: rejection sampling with a minimum separation, so the
    # marks scatter across the sheet instead of lining up in rows.
    placed = []
    min_dx, min_dy = W * 0.17, H * 0.20
    attempts = 0
    while len(placed) < 9 and attempts < 5000:
        attempts += 1
        cx = rng.uniform(margin_x, W - margin_x)
        cy = rng.uniform(margin_y, H - margin_y)
        if all(abs(cx - px) > min_dx or abs(cy - py) > min_dy for px, py in placed):
            placed.append((cx, cy))

    for cx, cy in placed:
        size = glyph * rng.uniform(0.75, 1.15)
        draw_glyph(d, cx * S, cy * S, size * S, rng)

    core = canvas.resize((W, H), Image.LANCZOS)

    # glow: two blurred copies, additive on top of the core, all in neon blue
    mid = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    mid.paste(MID, (0, 0), core)
    mid = mid.filter(ImageFilter.GaussianBlur(radius=W * 0.005))

    halo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    halo.paste(HALO, (0, 0), core)
    halo_radius = W * 0.014 if glow == "strong" else W * 0.008
    halo = halo.filter(ImageFilter.GaussianBlur(radius=halo_radius))
    if glow == "mellow":
        # tone the halo down so the glyph reads as a mark, not a light source
        halo.putalpha(halo.getchannel("A").point(lambda v: int(v * 0.55)))
        mid.putalpha(mid.getchannel("A").point(lambda v: int(v * 0.75)))

    sheet = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sheet = Image.alpha_composite(sheet, halo)
    sheet = Image.alpha_composite(sheet, mid)
    sheet = Image.alpha_composite(sheet, core)

    sheet.save(out)
    alpha = sheet.getchannel("A")
    print(f"{out}: {W}x{H}, {len(placed)} glyphs, glow={glow}, coverage "
          f"{sum(1 for v in alpha.getdata() if v > 8) / (W * H) * 100:.2f}%")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
