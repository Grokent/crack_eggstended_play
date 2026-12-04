# Changelog

## 0.2.0

- Added the OVERTIME (tier 7) story shop catalog, unlocked by two new work orders after the
  replacement egg lands: deposit 100 egg shells, then 100 tissue. It sells the Mining Rig Mk I
  ($500.00), Wrecker I ($25,000.00) and Chomper I ($15,000.00), each limit one per day.
- Added story-mode mining rigs: no tank or hose, flesh drops as loose pickups, shell chunks
  peel off, the rig steps down as each layer clears, it will not cut the containment plating,
  and it pops off when the area is finished.
- Mining rigs wear out after about ten minutes of work and are repaired with the wrench. The
  world-info card shows Condition instead of durability.
- Added `[Shop] Enabled` (default `true`) to remove the seventh catalog and its work orders.

## 0.1.4

- Added an always-on glow layer to the alien and phoenix decals. Alien glows light purple;
  phoenix glows red.
- The glow uses the shell's exact spherical decal mapping, so it lines up with the regular
  `_EggTexture` sheet instead of drifting across the egg.
- Alien shell base changed to dark purple, and phoenix tissue changed to bright orange.
- Added Linux and Windows glow-shader bundles; the loader selects the correct platform bundle.

## 0.1.3

- Added `EGG SHELL ORIGINAL` and `EGG DECAL ORIGINAL` to the lab console. They restore the
  game's own shell material and the current default decal — a seasonal skin when one is
  active, otherwise none.
- Fixed a conflict where the pizza-party hat delivery could take over the claw during the
  replacement egg drop. World events now wait until the egg has finished being placed.
- Fixed the pedestal's UV-revealed text floating about half a metre away after the crown was
  narrowed. The UV text and its marker decals now move inward with the stand.
- Config cleanup now removes keys left by removed prototypes, including `[BabySeal]`,
  `[Pinata]`, `[Coat]` and old debug/bypass entries.
- Corrected the `random` palette description: it picks `robin`, `phoenix` or `alien`;
  `redbird` must be selected by name.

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
