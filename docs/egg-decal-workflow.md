# Egg decal generator (ComfyUI workflow)

Generates a seamless, horizontally tileable egg-skin decal at **4096 × 2048** from a
MOSS-Image pass at 1024 × 512 plus a 4× model upscale.

![generated decal](images/eggdecal_test02.png)

![horizontally tiled preview](images/eggdecal_test02_tiled_h.png)

## Files

| File | Purpose |
|---|---|
| `assets/workflows/egg_decal_generator.json` | UI workflow (ComfyUI workflows folder) |
| `assets/workflows/egg_decal_generator_api.json` | API prompt, runnable with `POST /prompt` |
| `assets/comfyui/egg-decal-nodes/` | source of `EggSeamlessHorizontal` (copy into `ComfyUI/custom_nodes/`) |
| `scripts/egg_workflow_to_api.py` | converts the saved UI workflow into an API prompt |

## Settings

| Stage | Value |
|---|---|
| Diffusion model | `moss_image_sft_int8_convrot.safetensors` |
| Text encoder | `qwen3.5_9b_w4a8_gptq.safetensors` (`type = moss_image`) |
| VAE | `flux2-vae_small.safetensors` |
| LoRA | `lora.safetensors` at 1.0 |
| Latent | `EmptyFlux2LatentImage` 1024 × 512 (0.5 MP) |
| Sampler | `er_sde`, `simple`, **8 steps, CFG 1.0**, denoise 1 |
| Upscale | `4x-UltraSharp.pth` → 4096 × 2048 |
| Save | `egg_decal/egg_decal` |

8 steps / CFG 1 is the fast path from the existing MOSS workflows. Measured run time on
this machine (RTX 3070 Ti): **19.1 s** end to end including the 4× upscale.

The 2B text encoder fails with a shape error on this model (`116x2048` vs `4096x3072`);
use the 9B encoder above.

## Prompt

Positive:

> seamless tileable texture map of a large eggshell surface, flat orthographic top-down
> view, pale cool white to very light blue-grey calcium shell, fine dense speckling and
> mottling in dark red, crimson and rust brown, speckles concentrated in the lower third
> and fading to clean pale shell at the top, subtle vertical gradient, matte chalky
> finish, natural organic distribution, no text, no numbers, no logos, no symbols, no
> objects, no shadows, no border, uniform diffuse lighting, texture only, 2:1 aspect ratio

Negative:

> text, numbers, letters, logo, watermark, border, frame, drop shadow, 3d, perspective,
> egg shape, silhouette, background, object, seam, straight line, grid, yellow, orange cast

Bottom-weighted speckling comes from describing the concentration explicitly and naming
the clean top; the model follows it closely at 1024 × 512.

## Seam technique

MOSS does not know the shell wraps, so the image is made periodic afterwards:

1. Generate 1024 × 512.
2. `EggSeamlessHorizontal` (`offset_blend`): roll the image by half a width, then
   cross-fade with its horizontal mirror using a smoothstep ramp over the full width.
   Both edges end up on the same pixel, so the wrap is exact, and the mirror contributes
   no visible ghosting at the centre where the ramp is 0.5.
3. Upscale 4× with `4x-UltraSharp`.
4. `EggSeamlessHorizontal` again, because the upscaler is not wrap-aware and can nudge
   edge pixels.

Measured on the generated sheet:

- wrap seam: **mean |column 0 − column 1023| = 0.0** (adjacent columns differ by ~4.8)
- horizontal 4× tile preview shows no visible joins
- vertical edges are **not** wrapped on purpose: V is the egg's top (clean) and bottom
  (speckled), they are not meant to meet.

Speckle energy by vertical band (top → bottom), standard deviation of luminance:

| Band | Mean | Std |
|---|---|---|
| top 25 % | 234.8 | 1.5 |
| upper-mid | 233.6 | 3.5 |
| lower-mid | 226.1 | 7.6 |
| bottom 25 % | 214.5 | 13.0 |

That is the requested look: almost clean at the top, dense speckling at the bottom.

## Running it

1. Install the custom node once:
   `cp -r assets/workflows` no — copy the `custom_nodes/egg-decal-nodes` folder into
   `ComfyUI/custom_nodes/`, then restart ComfyUI.
2. Open **egg_decal_generator** in the ComfyUI workflows list and queue it, or run the
   API prompt:

```bash
python3 - <<'PY'
import json, urllib.request
p = json.load(open("assets/workflows/egg_decal_generator_api.json"))["prompt"]
req = urllib.request.Request("http://127.0.0.1:8188/prompt",
                            data=json.dumps({"prompt": p}).encode(),
                            headers={"Content-Type": "application/json"})
print(json.load(urllib.request.urlopen(req))["prompt_id"])
PY
```

3. Output lands in `ComfyUI/output/egg_decal/`.

## Using the result on the egg

- Size: 4096 × 2048 matches `TEX_EggSkin_Inventory_07…12` and `TEX_EggSkin_Overtime`
  (see `docs/egg-skins.md`).
- The sheet is opaque; the game's overlay multiplies/overlays it onto the shell colour.
  For decorative decals on an existing palette, generate the art on white and composite
  it yourself, or use alpha where the overlay supports it.
- Keep important art out of the extreme left/right 8 % if you re-export by hand; the
  workflow's seam node already guarantees the join.

## Caveats

- 4×-UltraSharp adds sharpness but no new structure; very fine speckle may look slightly
  "crisped" at 4096.
- The seam node is horizontal only, matching the shell's U wrap.
- Reference-based control (img2img, IP-Adapter) is not wired in; this is text-to-texture.
  Adding an image prompt would need a second MOSS pass and a denoise around 0.3–0.5.

## Verification

The shipped UI workflow was converted back to an API prompt and executed, so the file in
`assets/workflows/` is the file that runs, not a hand-written mock:

```
python3 scripts/egg_workflow_to_api.py \
  ~/ComfyUI/user/default/workflows/egg_decal_generator.json /tmp/egg.json
# POST /prompt -> success, 4096x2048, wrap seam 0.0, band std [1.5, 3.5, 7.6, 13.0]
```

Same seed (77123) reproduces the same numbers as the direct API run.
