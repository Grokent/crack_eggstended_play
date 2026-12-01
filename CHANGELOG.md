# Changelog

## 0.1.2

- Configuration reduced to player-facing options: shell palette, custom colours and decals.
  Egg size, pedestal fit, bypass placement and credit timings are fixed design values and no
  longer appear in the config file; stale keys are removed automatically on first launch.
- Corrected the known-issues notes: robots return to their start positions, carts to their
  original spots, and player-built scaffolding is removed.

## 0.1.1

- Random overtime egg: each new egg rolls one of three looks — `robin`, `phoenix` or `alien` —
  with matching tissue and blight colours and its own decal set.
- Finalised tissue/blight colours: robin `#ecec8c` / `#c692fe`, phoenix `#00BECD` / `#0F00CD`,
  alien `#CD32CD` / `#3CEAEA`.
- Alien shell brightened to cyan, with one of four alien-writing decals applied per egg.
- Phoenix shell ships two ember decals, applied per egg.
- Added `EGG TOSS` to the lab console: rebuild the egg immediately, without the ending or credits.
- Fixed repeat resets keeping the previous egg look (palette guard + renderer fallback after a
  checkpoint reload) and the crew being left at a terminal instead of the quarters.
- Removed the prototype test features and every keybind; all controls live in the lab console.

## 0.1.0

- Added the post-ending overtime loop: credits → blackout → world reset → wake in quarters →
  hatch delivers a replacement egg.
- The overtime egg is 24 m tall (story egg: 21 m) with a fresh vein/deposit seed; pedestal and
  claw release height adjust to the larger shell.
- Robin's-egg shell palette with configurable colours, speckle scale and mottling.
- Ending props are re-armed after the reset, so both endings can be played again.
- Added the containment-bypass card reader: a paid, server-validated instant solve for the
  sedation puzzle, using the game's own badge reader, prompt and insert animation.
- Added the `DOUBLESHIFT` lab-computer console with `EGG` test commands.
