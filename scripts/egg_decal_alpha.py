#!/usr/bin/env python3
"""Turn a flat RGB decal sheet into a sparse RGBA sticker.

The generator paints red marks on a dark background. This script keys the background out by
red dominance (R - max(G,B)) instead of luminance, which survives lighting variations in the
generated image, then feathers the result and clears a margin so the decal never reaches the
wrap seam.

Usage: egg_decal_alpha.py <in.png> <out.png> [--coverage-threshold T] [--margin 0.08]
"""
import sys
import numpy as np
from PIL import Image


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    src, dst = sys.argv[1], sys.argv[2]
    threshold = 0.06
    margin = 0.08
    args = sys.argv[3:]
    for i, a in enumerate(args):
        if a == "--coverage-threshold":
            threshold = float(args[i + 1])
        elif a == "--margin":
            margin = float(args[i + 1])

    im = Image.open(src).convert("RGB")
    a = np.asarray(im, dtype=np.float32) / 255.0
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    redness = r - np.maximum(g, b)

    alpha = np.clip((redness - threshold) / 0.10, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)

    h, w = alpha.shape
    mx, my = int(w * margin), int(h * margin)
    alpha[:, :mx] = 0.0
    alpha[:, -mx:] = 0.0
    alpha[:my, :] = 0.0
    alpha[-my:, :] = 0.0

    # keep the original colours but normalise so the sticker is saturated, not muddy
    out = np.dstack([a, alpha])
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(dst)

    print(f"{dst}: {w}x{h}, coverage {(alpha > 0.03).mean() * 100:.1f}%, "
          f"margin {margin:.0%}, edge max {alpha[:, :int(w*0.05)].max():.2f}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
