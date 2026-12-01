# Alien script decal (glowing glyph sheet)

A sparse, transparent decal of nine neon-blue glyphs, meant to sit **over** the alien shell
palette so the egg looks like it is covered in glowing writing. Nothing here is a skin: the
sheet is 94 % empty, so the shell's own tissue and mottling stay visible.

![the decal rendered on the alien egg shell](../assets/decals/alien_script_egg_preview.png)

Three renders: side, seam (camera on the texture wrap edge) and bottom. The egg base is the
alien palette colour `#4B2380`; the glyphs are driven as emission so they read as glow-stick
blue light rather than paint. Generated with `scripts/alien_egg_preview.py`.

![three horizontal repeats, showing the empty seam margins](images/alien_script_tiled.png)

## Four variants in game

Press **`'`** to cycle them on the overtime egg. Same nine glyphs per sheet, different
haphazard placement, two glow levels:

| Press | File | Glow |
|---|---|---|
| 1 | `alien_script_1.png` | strong |
| 2 | `alien_script_2.png` | mellow |
| 3 | `alien_script_3.png` | strong |
| 4 | `alien_script_4.png` | mellow |
| 5-6 | `phoenix_1/2.png` | flame streaks — see `phoenix-decal.md` |

![four variants](../assets/decals/alien_script_variants.png)

Placement is rejection-sampled with a minimum separation (17 % of width, 20 % of height), so
glyphs scatter without bunching. Log line: `[AlienScript] decal N/4 '<file>' applied`.

## Shipped behaviour

When `Palette = alien`, the mod picks one of the four sheets at random for each new egg
(`[Decal] Random = true`) and clears the overlay for every other palette. `[Decal] Enabled =
false` disables it entirely. `EGG SHELL random` chooses the palette per egg too.

## Asset

| Property | Value |
|---|---|
| File | `assets/decals/alien_script.png` |
| Size | 4096 × 2048 (matches the game's large skins) |
| Format | RGBA, transparent background |
| Glyphs | **9** connected marks per sheet |
| Coverage | **6.64 %** of the sheet |
| Edge alpha | **0** on all four sides (8 % margin), so the U wrap cannot show a seam |
| Palette | core `#AAF8FF`, mid `#28CDFF`, halo `#0069FF` |

## Generation

Procedural, not diffusion — the count, spacing and margins are exact and reproducible:

```bash
python3 scripts/make_alien_decal.py assets/decals/alien_script.png --seed 7
```

Each glyph is a compact angular polyline (4–7 points, constrained to its cell) with optional
circular or arc accents, drawn at 2× and downsampled. The glow is two blurred copies of the
glyph layer (radii 0.5 % and 1.4 % of width) composited under the sharp core, all in the blue
ramp above.

Layout: jittered 3×3 lattice inside a 10 % / 12 % margin. The glyph centres are jittered by
±16 % of a cell, so the sheet does not read as a grid.

## Why this avoids the seam problem

The decal never reaches the texture border: alpha is exactly zero in the outer 8 %, so no
markup crosses the U wrap. That removes the need to make the *pattern* tileable — only the
alpha needs to be empty there, which it is by construction. The tiled preview above shows
three repeats side by side with no join.

## Using it on the egg

The sheet is sized and shaped like the game's skin textures (`_EggTexture` overlay), so it can
be pushed through the same globals the seasonal skins use:

```csharp
Shader.SetGlobalTexture("_EggTexture", decal);
Shader.SetGlobalFloat("_EggTextureAmount", 1f);
```

Caveat from earlier experiments: the shell's overlay sampling is not a plain 0–1 UV on the
overtime egg — dense sheets came out flat. This decal has very large, sparse marks, so it is a
much better candidate for that path, but it has **not** been verified in game yet. The safe
fallback is to apply it as a shell *material* decal through the palette code, which is the next
integration step.

## Regenerating with different wording

- `--seed N` changes the glyph shapes and placement jitter.
- Colours and stroke weight live at the top of `scripts/make_alien_decal.py`.
- Count/layout: `cols`, `rows` and `glyph` scale in `main()`.
