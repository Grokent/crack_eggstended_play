# Changelog

## 0.3.3

- Fixed Overtime work-order progress not surviving a save reload. The saved step key,
  progress and target are captured before `DailyTaskManager.LoadSaveData`, then re-applied
  after the Overtime track is installed if the live manager did not land on the stored step.
  This also retries safely when the track is installed after the save data is read.

## 0.3.2

- Fixed overtime saves loading with a fully repaired egg. The saved 24 m egg size is now
  applied at `EggTerrain.Start`, immediately before the terrain grid is built, instead of
  only during `sceneLoaded` when the egg objects could still be inactive. Excavation,
  shell damage and deposit removals now restore normally.

## 0.3.1

- The deposit machine's pickup reach is now a uniform server-side scan around the belt
  entrance, so the enlarged reach works on the left side too, not only the front and right.
- Removing the badge from the reader now leaves the pickup active for 30 seconds, so a
  bucket already on its way to the belt is not stranded. Both behaviours are configurable
  under `[Deposit]`: `ExtendedPickup` (default `true`) and `BadgeGraceSeconds` (default `30`,
  `0` disables).
- Fixed loading an overtime save: the 24 m egg's terrain grid is applied before the save's
  terrain is restored, so existing overtime saves no longer fail with "the saved egg's
  terrain couldn't be restored". A mismatched snapshot now rebuilds a fresh egg instead of
  aborting the whole load.

## 0.3.0

- Added three more Overtime shop catalogs: **OVERTIME²**, **OVERTIME³** and **LIFETIME**.
- **OVERTIME** now sells Thumper Mk I, Chomper Mk I and Mining Rig Mk I.
- **OVERTIME²** sells Thumper Mk II, Chomper Mk II and Mining Rig Mk II.
- **OVERTIME³** sells Wrecker Mk I, Melter Mk I and Mining Rig Mk III.
- **LIFETIME** sells Wrecker Mk II and Melter Mk II, plus the Dynamite Launcher and
  Dynamite Mk III (two per day).
- Tools use the game's incremental prices; mining rigs cost **double** their incremental
  price: Mining Rig Mk I $500, Mk II $1,800, Mk III $5,000. Every item is limited to one
  purchase per day and uses the game's own authored item renders as its store icon.
- All three rigs use the same story-mode behaviour (no bin or hose, loose flesh and peeled
  shell, layer descent, containment protection, auto-detach, wrench repair); only their
  built-in mining radius and dig rate differ.
- The Overtime catalogs now unlock one tier at a time: 100 shells → 100 tissue for
  **OVERTIME**, $3,250 bone → 12 parasites for **OVERTIME²**, $7,000 calcium → 60 crystal
  deposits for **OVERTIME³**, and $1,450 gold → breaching the containment plating for
  **LIFETIME**.
- The deposit machine's conveyor pickup trigger is 1 m wider on each horizontal side
  (`[Deposit] BeltReachExtra`, default `1.0`; set `0` for vanilla), so buckets are pulled in
  from slightly farther away.
- Planted mining rigs are now detached and thrown off the egg during the ending reset, so
  they can no longer be sealed inside the replacement egg. Broken and finished rigs are
  included.
- Fixed the workday clock staying stopped after the replacement egg arrived. The ending
  freezes the day clock and that freeze survived the checkpoint load; it is now cleared
  during the reset and the clock resumes when the hatch opens.
- Repeat eggs no longer reset the Overtime work-order chain. The hatch only jumps to the
  first shell order when the chain has not started, so progress and already unlocked shop
  tiers survive later endings.
- Every Overtime work order now pays a one-time crew reward: $500 shells, $750 tissue,
  $4,000 bone, $6,000 parasites, $7,500 calcium, $10,000 crystals, $8,000 gold, and $25,000
  for breaching containment.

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
