#!/usr/bin/env python3
"""Generate a phoenix-style egg decal: red/orange streaks rising from the bottom.

Each streak is a tapered curve that starts wide and hot at the base and narrows to a point
about 65 % of the way up the sheet. Streaks are spaced with a minimum gap and kept clear of
the left/right margins, so the wrap seam stays empty. Transparent background.

Usage: make_phoenix_decal.py <out.png> [--seed 3] [--streaks 14] [--style taper|round]
"""
import math
import random
import sys
from PIL import Image, ImageDraw, ImageFilter

HOT = (255, 156, 46, 255)
MID = (238, 92, 28, 255)
TIP = (150, 18, 24, 255)


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))


def draw_streak(draw, x, y0, y1, width, rng, S, style="taper"):
    """A continuous tapered ribbon from (x, y0) up to a point at y1."""
    steps = 40
    lean = rng.uniform(-0.10, 0.10) * (y0 - y1)
    wobble = rng.uniform(0.015, 0.045)
    phase = rng.uniform(0, math.tau)

    def centre(t):
        cx = x + lean * t + math.sin(phase + t * 5.0) * wobble * (y0 - y1)
        cy = y0 + (y1 - y0) * t
        return cx, cy

    def half_width(t):
        if style == "round":
            # tie-dye: keep body, pull in slightly, and finish with a round cap
            return max(0.0, width * (0.62 + 0.38 * (1.0 - t)) / 2.0)
        return max(0.0, width * (1.0 - t) ** 1.35 / 2.0)

    for i in range(steps - 1):
        t0, t1 = i / (steps - 1), (i + 1) / (steps - 1)
        c0, c1 = centre(t0), centre(t1)
        w0, w1 = half_width(t0), half_width(t1)
        if w0 < 0.5 and w1 < 0.5:
            break
        colour = lerp(HOT, MID, min(1.0, t0 * 1.6)) if t0 < 0.55 else lerp(MID, TIP, (t0 - 0.55) / 0.45)
        poly = [
            ((c0[0] - w0) * S, c0[1] * S),
            ((c0[0] + w0) * S, c0[1] * S),
            ((c1[0] + w1) * S, c1[1] * S),
            ((c1[0] - w1) * S, c1[1] * S),
        ]
        draw.polygon(poly, fill=colour)

    if style == "round":
        cx, cy = centre(1.0)
        r = max(1.0, half_width(1.0)) * S
        draw.ellipse([cx * S - r, cy * S - r, cx * S + r, cy * S + r], fill=TIP)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "phoenix.png"
    seed, streaks, style = 3, 14, "taper"
    W, H = 4096, 2048
    args = sys.argv[2:]
    for i, a in enumerate(args):
        if a == "--seed":
            seed = int(args[i + 1])
        elif a == "--streaks":
            streaks = int(args[i + 1])
        elif a == "--style":
            style = args[i + 1]
    rng = random.Random(seed)
    S = 2

    canvas = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)

    # 65 % of the frame height, measured from the bottom
    tip_y = H * 0.33
    base_y = H * 0.985
    margin = W * 0.10
    positions = []
    min_gap = W * 0.045
    attempts = 0
    while len(positions) < streaks and attempts < 4000:
        attempts += 1
        x = rng.uniform(margin, W - margin)
        if all(abs(x - px) > min_gap for px in positions):
            positions.append(x)

    for x in positions:
        top = tip_y + rng.uniform(-0.02, 0.04) * H
        width = rng.uniform(H * 0.018, H * 0.045)
        draw_streak(d, x, base_y, top, width, rng, S, style)

    core = canvas.resize((W, H), Image.LANCZOS)

    # subtle warm bloom so the streaks sit on the shell instead of looking like vector art
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    glow.paste((255, 120, 40, 255), (0, 0), core)
    glow = glow.filter(ImageFilter.GaussianBlur(radius=W * 0.006))
    glow.putalpha(glow.getchannel("A").point(lambda v: int(v * 0.45)))

    sheet = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sheet = Image.alpha_composite(sheet, glow)
    sheet = Image.alpha_composite(sheet, core)
    sheet.save(out)

    alpha = sheet.getchannel("A")
    ys = [y for y in range(H) if any(alpha.getpixel((x, y)) > 8 for x in range(0, W, 32))]
    print(f"{out}: {W}x{H}, {len(positions)} streaks ({style}), top {min(ys) / H * 100:.0f}% from top, "
          f"coverage {sum(1 for v in alpha.getdata() if v > 8) / (W * H) * 100:.2f}%")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
