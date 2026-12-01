# Eggstended Play

Play on after the credits.

CRACK's two endings stop at a credits screen and a menu. This mod continues them:

1. The credits end, or you hold **Space** to skip them.
2. The world resets: egg, scaffolding, pickups, loose items and ending props are
   put back. Your inventory, money and upgrades are kept.
3. The crew wakes in bed in their quarters. The old egg is gone.
4. Open the quarters hatch and the claw machine delivers a **24 m replacement
   egg** (the story egg is 21 m), with a fresh vein seed and a robin's-egg blue
   shell with rust speckles.
5. The day continues, and the ending can be reached again.

Both endings are supported: cooked and escaped.

## Containment bypass

A small card reader appears beside the sedation computer's desk. While a
containment puzzle is active it offers to solve it immediately: **$50 / $150 /
$250** depending on the warning step. Interact with your badge; the server
validates the puzzle, your distance and your funds before charging you.

## Console commands

At the lab computer's `FACS>` terminal, type:

```
DOUBLESHIFT
```

then `EGG HELP`. Commands are `EGG STATUS`, `EGG AGITATE`, `EGG COOKED` and
`EGG ESCAPED`. They are testing aids and are host-side.

## Install

Install with r2modman or Gale. BepInEx is pulled in automatically from the
BepInExPack dependency.

**Co-op:** the host and every client should run the same version. Late join is
supported.

## Notes

- The overtime egg is taller than the story egg; the pedestal and claw are
  adjusted to match. Shell colours are configurable.
- Unknown bugs: co-op is the least tested area, and tools already on the egg's
  surface can end up inside the new egg's terrain.
- The optional `B` / `N` test keys are disabled by default and only exist if
  `Debug.EnableKeys` is set in the config file. `DOUBLESHIFT` needs no config.

## Source and details

Source, configuration reference and the eggshell/prefab documentation:
<https://github.com/Grokent/crack_eggstended_play>

This is an unofficial fan mod, fully AI-generated. CRACK and all of its assets
belong to Rafoli.
