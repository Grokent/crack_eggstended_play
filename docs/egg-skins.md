# Egg skins: the decal sheets, what they are called, and their limits

Everything below was read from the shipped asset files in
`CRACK_Data/resources.assets` with UnityPy, plus measurements taken from the egg in
game. Sizes are exact; anything inferred is labelled as such.

## 1. What the textures are called

There are three different things, and they are easy to confuse:

| Thing | Asset name | Purpose |
|---|---|---|
| **Skin** (decal sheet) | `TEX_EggSkin_Inventory_01` … `_12`, `TEX_EggSkin_Overtime` | The texture worn on the shell. This is what draws the number 5, hazard banner, warning triangle, pumpkin face. |
| **Shell swatch** | `TEX_UI_ShellSwatch_01` … `_12`, `_Overtime` | A 512 × 512 thumbnail for the inventory/shop UI. Not worn on the egg. |
| **Shell drop icon** | `ICON_Drop_Shell_00` … `_12`, `_Overtime` | The small item icon shown when shell material drops. |

So: **the decal texture is the "skin", not the swatch.** If you ask the game for a
"shell swatch" you get the UI picture; if you want to paint the egg you need the skin.

Separately, `HB_EggSec_*` (512 × 1024) are shell-section atlases used by another
system, not egg skins.

## 2. Sizes

| Asset | Dimensions | Megapixels |
|---|---|---|
| `TEX_EggSkin_Inventory_01`–`06` | **2048 × 1024** | 2.1 |
| `TEX_EggSkin_Inventory_07`–`12` | **4096 × 2048** | 8.4 |
| `TEX_EggSkin_Overtime` | **4096 × 2048** | 8.4 |
| `TEX_UI_ShellSwatch_*` | 512 × 512 | 0.26 |
| `ICON_Drop_Shell_*` | 192 × 192 | 0.04 |

All skins are **2:1**, never square. A square texture stretched onto them is distorted
about 2× vertically.

## 3. Why the resolution doubles

Eggs 1–6 are the small incremental eggs; 7–12 are the large ones. Doubling both axes
quadruples the pixel count (2.1 → 8.4 MP), which is what keeping a roughly constant
texel density across a much larger surface requires. It is not an engine limit; it is
an authoring choice.

**Inferred, not proven:** the numbering `_01`..`_12` maps to eggs 1..12 and
`_Overtime` to the overtime egg. The `EggSequence` ScriptableObject itself could not be
read with the available asset tools (its type tree is not shipped in the player build),
so treat the mapping as naming convention rather than a decoded reference.

## 4. What the maximum is

There is no game-specific cap. The limits are Unity's and the GPU's:

| Limit | Value | Notes |
|---|---|---|
| Unity texture importer max | 16384 px per axis | Applies to imported assets, power of two |
| Runtime GPU max | `SystemInfo.maxTextureSize` | Typically 16384 on desktop; lower on older mobile |
| Format | RGBA32 / BC7 / BC1 | Imported skins are compressed; runtime textures we create are uncompressed unless we compress them |

Memory cost for uncompressed RGBA32 (what a mod creating a texture at runtime gets):

| Size | Pixels | Memory (no mips) | With mips (~+33 %) |
|---|---|---|---|
| 2048 × 1024 | 2.1 MP | 8 MB | ~11 MB |
| 4096 × 2048 | 8.4 MP | 32 MB | ~43 MB |
| 8192 × 4096 | 33.6 MP | 128 MB | ~171 MB |
| 16384 × 8192 | 134 MP | 512 MB | not practical |

Practical answer: **4096 × 2048 is the sensible ceiling for a mod**, and 2048 × 1024 is
plenty for most decals. Going higher is possible (up to 16384 per axis) but costs
memory and upload time for detail nobody will see on a 24 m egg at typical viewing
distance. Compression would change the maths, but Unity cannot compress a runtime
`Texture2D` cheaply without an asset bundle.

## 5. How a skin is applied

`EggRecipe.skin` (a `Texture2D`) is pushed through the game's own overlay:

```csharp
// EggSkin.Wear(owner, texture)
Shader.SetGlobalTexture("_EggTexture", texture);
Shader.SetGlobalFloat("_EggTextureAmount", 1f);
```

It is a global, not a per-material property, so:

- exactly **one** skin is worn at a time for the whole egg;
- an egg can still carry many decals — they are positioned inside that one texture;
- turning `_EggTextureAmount` to 0 removes the skin (which is what this mod does for its
  shell palettes, and why the seasonal pumpkin face disappears).

## 6. Mapping (measured in game)

**Seam location:** u = 0/1 lands on the rear face of the egg, opposite the quarters exit, so
it is the least viewed part of the shell.



See `docs/images/egg_decal_mapping.png` for the diagram. Measured with digit decals:

- V runs bottom (0) to top (1)
- art centred in the sheet lands on the **quarters-facing face, upper half**
- the texture repeats per face: a 3 × 3 grid showed three rows vertically and one column
  per face, repeating on the back
- the exact U position of the seam was **not** measurable from digits alone

Authoring consequences: keep art inside roughly 0.08–0.92 on both axes, avoid placing
anything that must stay unbroken on the seam, and verify mirroring on the back face with
an asymmetric glyph before shipping lettering.

## 7. Resolution guidance for new skins

1. Author at **2:1** (2048 × 1024 or 4096 × 2048).
2. Keep dimensions powers of two so mipmapping and compression behave.
3. Leave ~8 % margins on every edge.
4. Text below ~40 px at 2048 width blurs at shell scale.
5. If using alpha, remember the overlay multiplies/overlays onto the shell colour, so
   "transparent" gaps are what let the shell base show through.

## 8. Testing in this mod

- `'` cycles four decal test sheets (2048 × 1024, 2:1, matching the game).
- Each method draws an identifiable digit in a distinct colour, so a screenshot tells you
  which sheet is loaded and where it landed.
- `/` cycles tissue tint, `;` cycles the tissue/blight matrix — unrelated to skins but
  part of the same visual surface.

## 9. Open questions

- Exact U seam position (needs a striped calibration sheet).
- Whether the back face is mirrored.
- The decoded egg-number → skin mapping from `EggSequence` (currently inferred from asset
  naming).
- Whether the game ever requests skins larger than 4096 × 2048; none of the shipped ones
  do.
