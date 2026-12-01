#!/usr/bin/env python3
"""Dense ember decal: hundreds of angled red strokes rising from the bottom edge.

Modelled on the Gemini reference: every stroke starts on Y=0, leans at a similar angle, and
tapers into a dry, feathery tip. Transparent background; a narrow side margin keeps the wrap
seam from showing.

Usage: make_ember_decal.py <out.png> [--seed 1] [--strokes 120] [--lean 0.45]
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HOT = np.array([1.0, 0.29, 0.23], dtype=np.float32)
MID = np.array([0.78, 0.09, 0.09], dtype=np.float32)
DARK = np.array([0.35, 0.02, 0.03], dtype=np.float32)


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "ember.png"
    seed, strokes, lean = 1, 120, 0.45
    W, H = 4096, 2048
    args = sys.argv[2:]
    for i, a in enumerate(args):
        if a == "--seed":
            seed = int(args[i + 1])
        elif a == "--strokes":
            strokes = int(args[i + 1])
        elif a == "--lean":
            lean = float(args[i + 1])
    rng = np.random.default_rng(seed)
    S = 2  # supersample

    layer = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(layer)
    margin = W * 0.03

    for _ in range(strokes):
        x0 = rng.uniform(margin, W - margin)
        y0 = H * rng.uniform(0.985, 1.0)
        length = H * rng.uniform(0.40, 0.55)  # ~50-60% of the sheet; ~65% of the egg
        tip_y = max(H * 0.05, y0 - length)
        direction = 1.0 if rng.random() < 0.95 else -1.0
        dx = direction * lean * (y0 - tip_y) * rng.uniform(0.5, 1.4)
        base_w = rng.uniform(W * 0.006, W * 0.014)

        steps = 34
        prev = None
        for i in range(steps):
            t = i / (steps - 1)
            y = y0 + (tip_y - y0) * t
            x = x0 + dx * (t ** 1.25)
            w = base_w * (1.0 - t) ** 1.5
            if w < 0.6:
                break
            if prev:
                for shift in (-W, 0, W):
                    d.line([((prev[0] + shift) * S, prev[1] * S), ((x + shift) * S, y * S)],
                           fill=255, width=max(1, int(w * S)))
            prev = (x, y)

    core = layer.resize((W, H), Image.LANCZOS)
    alpha = np.asarray(core, dtype=np.float32) / 255.0

    # dry-brush breakup: punch short holes so the strokes look pulled, not filled
    grain = rng.random((H, W // 6)).astype(np.float32)
    grain_img = Image.fromarray((grain * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)
    grain_img = grain_img.filter(ImageFilter.GaussianBlur(1.0))
    grain = np.asarray(grain_img, dtype=np.float32) / 255.0
    comb = 0.25 + 0.75 * smoothstep(0.30, 0.72, grain)
    alpha = alpha * comb

    # dense pool along the bottom edge, like the reference
    yy = np.arange(H, dtype=np.float32)[:, None] / H
    pool = smoothstep(0.88, 1.0, yy) * (0.75 + 0.25 * grain)
    alpha = np.clip(np.maximum(alpha, pool * 0.95), 0, 1)

    # colour: hot at the base, dark at the tips
    t = np.clip(1.0 - yy, 0, 1)[..., None]
    colour = np.where(t < 0.45, HOT * (1 - t / 0.45) + MID * (t / 0.45),
                      MID * (1 - (t - 0.45) / 0.55) + DARK * ((t - 0.45) / 0.55))
    colour = np.broadcast_to(colour, (H, W, 3)).copy()

    # wrap-aware: strokes are drawn at x-W, x and x+W, so no margin is needed

    rgba = np.dstack([np.clip(colour, 0, 1), np.clip(alpha, 0, 1)])
    img = Image.fromarray((rgba * 255).astype(np.uint8), "RGBA")
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img.save(out)

    a = np.asarray(img)[..., 3]
    ys = np.nonzero(a > 8)[0]
    print(f"{out}: {W}x{H}, {strokes} strokes, lean {lean}, reaches "
          f"{(1 - ys.min() / H) * 100:.0f}% of height, coverage {(a > 8).mean() * 100:.1f}%")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
