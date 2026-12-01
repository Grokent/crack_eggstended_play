# Eggshell material: what the shell shader actually exposes

**Status: verified in game.** Everything here was read from the shipped material and
confirmed by changing it and looking at the egg. It is written down so nobody has to
re-derive it, and so a future "custom eggshell" mod starts from facts instead of guesses.

Source of truth for the working implementation: `src/CrackEggstendedPlay/EggPalette.cs`
(recolour only). Egg dimensions and terrain recipe are in the README's egg facts and
in `EggEnlargement.cs`.

---

## 1. What the shell is made of

| Thing | Where it lives |
|---|---|
| Surface material | private `Material _shellMaterial` on `EggShellManager` |
| Peelable material (chipped layers) | private `Material _peelableMaterial` on `EggShellManager` |
| Chunk renderers | 14 bucket renderers via `EggShellManager.GetBucketRenderer(i)` |
| Authored shell mesh + children | renderers whose material name contains `EggShell` / `EggShell_Peelable`, under the egg root |

Both fields are private, so reach them with `AccessTools.Field(...)` and set them back. The
bucket renderers are easy to miss: recolour the material only, and roughly half the shell
keeps the old look. Walking the hierarchy **and** the 14 buckets is what makes it uniform.

Renderers identify themselves by **material name**, not by object name:

```
current.name.Contains("EggShell_Peelable")  -> peelable material
current.name.Contains("EggShell")           -> shell material
```

That is a string match on the assigned material, and it works because the shipped
materials are named `MAT_EggShell` and `MAT_EggShell_Peelable`.

## 2. Property map

All of these exist on the shipped material. Set them through `HasProperty` — the material
is a game shader and property sets vary with the pipeline.

| Property | Type | Meaning | Gotcha |
|---|---|---|---|
| `_BaseColor` | Color | base albedo tint | there is also a `_Color`; set both |
| `_Color` | Color | legacy alias for the same tint | set both or the look diverges |
| `_BaseColorDark` | Color | shadowed/underside tint | — |
| `_BaseColorLight` | Color | highlight tint | — |
| `_SurfaceColor1` | Color | **primary surface layer tint** | this is the main colour of the shell. Vanilla uses orange here, not in `_BaseColor` |
| `_SurfaceColor2` | Color | **secondary layer tint** — the speckles | putting the speckle colour in `_SurfaceColor1` tints the whole egg |
| `_SurfaceScale1` | float | layer-1 noise frequency | used at ~8 |
| `_SurfaceScale2` | float | layer-2 (speckle) frequency | higher = finer, denser speckles; used at ~60 |
| `_SurfaceIntensity1` | float | layer-1 contrast/blend weight | drives the mottled look; used at ~0.35 |
| `_SurfaceIntensity2` | float | layer-2 contrast | 1 = full-strength speckles |
| `_SurfaceBlend` | float | blend between the two layers | match to `_SurfaceIntensity1` |
| `_PatternIntensity` | float | overall pattern strength | used at ~1.5 |
| `_NoiseScale` | float | noise frequency for the pattern | used at ~20 |
| `_NormalStrength` | float | normal-map strength | vanilla blotching is high; ~0.2 reads cleaner |

The important correction, and the one every new attempt gets wrong: **the shell's colour
comes from the two `_SurfaceColor*` layers, not from `_BaseColor`.** `_BaseColor` alone
leaves the egg looking vanilla.

## 3. The seasonal overlay is a global

`_EggTextureAmount` is a **shader global**, not a material property. It drives the seasonal
skin (jack-o'-lantern at Halloween, etc.) which is painted over the shell. A custom palette
will be covered by it unless it is cleared:

```csharp
Shader.SetGlobalFloat("_EggTextureAmount", 0f);
```

This is global to the whole session, so anything else that expects the seasonal skin will
also lose it — acceptable here, worth knowing if another feature starts depending on it.

## 4. Application order

Applied once per built shell manager, and again after the egg is rebuilt:

```
ResetForScene()      // drop references, Destroy() the cloned materials
ApplyOvertimeShell() // clone -> set properties -> assign to _shellMaterial/_peelableMaterial -> RefreshRenderers()
```

`ApplyOvertimeShell` is guarded by an `_appliedTo == shell` check so it is idempotent; the
overtime flow calls it after `EggShellManager.RebuildForRecipe`, when the manager is new.

Materials must be cloned, not edited in place:

```csharp
Material mat = new Material(source) { name = "MAT_EggShell_Overtime" };
```

Editing the shipped material would recolour the vanilla egg in every save, and `Destroy`
the clone in `ResetForScene` so a scene reload does not leak one per load. `new Material`
takes a `Material` (not just a shader), which preserves the game shader's keywords and
render state — this is what keeps the shell looking like the game's shell rather than like a
flat URP Lit object.

Colours go through `ColorUtility.TryParseHtmlString` and must be converted for linear space:

```csharp
QualitySettings.activeColorSpace == ColorSpace.Linear ? parsed.linear : parsed
```

Without the `.linear` conversion the config hex values come out washed out.

## 5. What does **not** exist

Worth stating plainly, because it is the assumption people arrive with:

- **There is no texture pipeline in this code.** No `SetTexture`, no albedo override, no
  asset bundle loading. The speckles are the game shader's own noise layers driven by
  `_SurfaceScale2` / `_SurfaceIntensity2`; the mod turns knobs, it does not supply pixels.
- **The material's texture slots were not mapped.** Which slots exist and whether an
  albedo can be swapped on this shader is unverified. Anything claiming to "load a custom
  eggshell texture" first has to answer that question, and if the answer is "no albedo
  slot", the honest fallback is a recolour preset, not a texture pack.
- **The change is local.** It mutates materials on the client that runs it. Nothing here
  synchronises a palette to other players; a host with a custom shell and a client without
  will see two different eggs.

## 5b. Decal layers: tried and rejected

Two attempts at arbitrary shell art, both removed. Recorded so nobody spends another
afternoon on them.

1. **The game's `_EggTexture` overlay.** `EggSkin` paints the whole egg with a global
   texture plus `_EggTextureAmount`, which is how the seasonal jack-o'-lantern works.
   Pointing that at a generated gradient or crop-circle texture produced a flat tint:
   on this shell the overlay samples almost uniformly, so patterns collapse into one
   colour.
2. **A decal mesh we build ourselves.** Merging every shell chunk into one mesh at
   1.004x, with a mod-owned unlit transparent material and UVs recomputed in root
   space, renders correctly — the mapping works. But shell damage **removes shell
   geometry chunk by chunk**, so the decal keeps floating over the exposed inner
   layers instead of chipping away with them. Hiding or rebuilding decal patches per
   peel event would still leave markings over holes, because the decal has no depth.

The conclusion is the same one the scrapped player coat reached: anything that has to
behave like the shell must live inside the shell's own material and geometry. A layer
on top can only decorate an intact surface.

## 6. Recipe

Minimal working recolour, in order:

```csharp
Material shell = (Material)AccessTools.Field(typeof(EggShellManager), "_shellMaterial").GetValue(manager);
Material peel  = (Material)AccessTools.Field(typeof(EggShellManager), "_peelableMaterial").GetValue(manager);

Shader.SetGlobalFloat("_EggTextureAmount", 0f);

Material mine = new Material(shell) { name = "MAT_EggShell_Custom" };
mine.SetColor("_BaseColor",      baseCol);
mine.SetColor("_Color",          baseCol);
mine.SetColor("_BaseColorDark",  darkCol);
mine.SetColor("_BaseColorLight", lightCol);
mine.SetColor("_SurfaceColor1",  baseCol);      // primary tint
mine.SetColor("_SurfaceColor2",  speckleCol);   // speckles
mine.SetFloat("_SurfaceScale1",     8f);
mine.SetFloat("_SurfaceScale2",    60f);        // finer = denser
mine.SetFloat("_SurfaceIntensity1", 0.35f);     // mottle
mine.SetFloat("_SurfaceIntensity2", 1f);
mine.SetFloat("_SurfaceBlend",      0.35f);
mine.SetFloat("_PatternIntensity",  1.5f);
mine.SetFloat("_NoiseScale",       20f);
mine.SetFloat("_NormalStrength",    0.2f);
// then assign to both private fields AND walk renderers  (see § 1)
```

Defaults used by the overtime egg: base `#8FD4D9`, dark `#5EA6AD`, light `#BAE6E8`,
speckle `#A24E2E`.

## 7. If someone wants a real texture pack

The path, in order of honesty:

1. Establish whether the shell shader has an albedo/`_MainTex` slot at all (open
   `MAT_EggShell` with UnityPy against `sharedassets*`, list its `m_SavedProperties` and
   `m_TexEnvs`).
2. If yes, decide how a user texture arrives: Unity asset bundle (version-locked to
   6000.3.9f1, breaks on game updates) or runtime PNG decode into a `Texture2D`.
3. Decide what "everyone sees it" means. Shell materials are client-side; without a
   network sync, a texture pack is a local cosmetic and must say so in its listing.
4. Keep it a **separate, optional mod**. The overtime flow should not hard-depend on a
   cosmetic helper; a soft hook (public static API + presence check) is the safer pattern.
