"""Seam helpers for egg-decal texture generation.

The egg shell samples a skin twice around the shell, so the left and right edges of the
image must match. MOSS has no notion of wraparound, so the fix is a post-process:

  offset_blend  roll by half a width, then cross-fade with a mirrored copy using a
                smooth ramp. Both edges end up on the same pixel, so the wrap is exact.
  mirror        left half + mirrored left half. Exact wrap, more symmetry.

Written for ComfyUI's IMAGE tensor layout [B, H, W, C], float 0..1.
"""
import torch


def _ramp(width, device, dtype):
    # 1 at x=0 -> 0 at x=width-1, smoothstep (C1 continuous, no banding)
    x = torch.linspace(0.0, 1.0, width, device=device, dtype=dtype)
    t = 1.0 - x
    return t * t * (3.0 - 2.0 * t)


class EggSeamlessHorizontal:
    @classmethod
    def INPUT_TYPES(cls):
        return {
            "required": {
                "image": ("IMAGE",),
                "method": (["offset_blend", "mirror"], {"default": "offset_blend"}),
            }
        }

    RETURN_TYPES = ("IMAGE",)
    FUNCTION = "apply"
    CATEGORY = "image/egg"

    def apply(self, image, method):
        b, h, w, c = image.shape
        if w < 4:
            return (image,)

        if method == "mirror":
            half = w // 2
            left = image[:, :, :half, :]
            out = torch.cat([left, torch.flip(left, dims=[2])], dim=2)
            return (out[:, :, :w, :],)

        # Offset by half a width: the original left/right discontinuity moves to the
        # centre, and the new edges become near neighbours from the middle of the image.
        shifted = torch.roll(image, shifts=w // 2, dims=2)
        flipped = torch.flip(shifted, dims=[2])
        ramp = _ramp(w, image.device, image.dtype).view(1, 1, w, 1)
        out = shifted * ramp + flipped * (1.0 - ramp)
        return (out,)


NODE_CLASS_MAPPINGS = {"EggSeamlessHorizontal": EggSeamlessHorizontal}
NODE_DISPLAY_NAME_MAPPINGS = {"EggSeamlessHorizontal": "Egg Seamless (horizontal)"}
