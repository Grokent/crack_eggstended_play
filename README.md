# Eggstended Play

Play on after the credits.

A standalone BepInEx 5 / Harmony plugin for **CRACK** that adds an **overtime**
loop after either story ending, plus a paid containment-bypass card reader for
the sedation puzzle.

![Eggstended Play](docs/images/banner.webp)

## ⚠️ Disclaimer

This project is **100% vibe coded** and **100% the product of AI use**. It is an
unofficial fan mod. I make **no claims of ownership** over CRACK, its code,
assets, names, or anything derived from it. **All credit and all rights belong to
Rafoli.** If you own the game, you are welcome to use this mod for private play.
No game code or game asset files are redistributed here.

## What it does

The game's two endings stop at a credits screen and a menu. This mod continues
them:

1. The credits end (or you hold **Space** / gamepad **South** to skip them).
2. The screen blacks out and the world is reset: egg terrain, shell, scaffolding,
   pickups, loose items, tool-rack contents and the ending props are put back.
   Your inventory, money and upgrades are kept.
3. The crew wakes in bed in their quarters. The old egg is gone and all loose egg
   material has been cleared.
4. Opening the quarters hatch starts the claw machine again, delivering a
   **24 m replacement egg** (the story egg is 21 m) with a fresh vein and deposit
   seed, and a robin's-egg blue shell with rust speckles.
5. The day continues. The ending can be reached again, and the loop repeats.

Both endings are supported: cooked (oven) and escaped (exit gate). The exit gate
and dispatch oven are re-armed as part of the reset.

### Containment bypass (card reader)

A small card reader appears beside the sedation computer's desk. While a
containment puzzle is active it offers to solve it immediately:

| Warning step | Price |
|---|---|
| 1st | $50 |
| 2nd | $150 |
| 3rd | $250 |

Interact with your badge: the device runs the game's own badge-insert animation,
the server validates that a puzzle is active, that you are close enough and that
you can afford it, debits you, and resets the containment. There is no new UI —
the price rides on the game's own interaction prompt.

## Install

### Recommended: Thunderstore

Install from the [Eggstended Play listing](https://thunderstore.io/c/crack/p/Grokent/Eggstended_Play/)
with r2modman or Gale. BepInEx is pulled in automatically from the BepInExPack
dependency.

### Manual

1. Install BepInEx 5.4.23.6 (or a newer 5.x) for CRACK.
2. Download the plugin-only zip from
   [Releases](https://github.com/Grokent/crack_eggstended_play/releases/latest).
3. Copy `CrackEggstendedPlay.dll` into `BepInEx/plugins/CrackEggstendedPlay/`.
4. Native Linux only: add this once under Steam → CRACK → Properties → Launch
   Options. Native Windows needs no launch option.

   ```
   ./run_bepinex.sh %command%
   ```

The release zip contains only the plugin. It does not bundle BepInEx.

### Co-op

This mod changes the ending flow, the world reset and a server-validated
purchase, so **the host and every client should run the same version**. A late
joining client is sent the current overtime egg state when it connects.

### Uninstall

Delete `BepInEx/plugins/CrackEggstendedPlay/`. Remove BepInEx itself only if you
do not use any other BepInEx mod.

## Terminal commands

The lab computer's console (`FACS>` terminal) accepts a hidden command set. Type:

```
DOUBLESHIFT
```

then `EGG HELP` for the list. These are debugging and testing aids; they are
host-side commands and do nothing for a client.

| Command | Effect |
|---|---|
| `EGG STATUS` | Overtime state, ending state, egg height, shell, current agitation |
| `EGG AGITATE [PERCENT]` | Raise egg agitation (default 20%), so a containment puzzle can be tested |
| `EGG COOKED` | Force the cooked ending immediately, skipping the cooking sequence |
| `EGG ESCAPED` | Force the escaped ending immediately, skipping the escape |

`DOUBLESHIFT` needs no configuration. The optional letter keys described below
are off unless you edit the config.

## Config

Config file: `BepInEx/config/Grokent.CrackEggstendedPlay.cfg`. It is created on
first launch.

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Credits` | `SkipHoldSeconds` | `1.2` | How long Space / gamepad South must be held to skip the credits |
| `Credits` | `FallbackSeconds` | `600` | Start the overtime reset if the credits never signal completion (`0` disables) |
| `Egg` | `TotalHeight` | `24` | Overtime egg height in metres (story egg is 21) |
| `Egg` | `ReleaseHeightExtra` | `1` | Extra metres the claw releases the egg above its vanilla drop height |
| `Stand` | `RadiusScale` | `0.92` | Pedestal prong scale, tuned for the taller egg |
| `Stand` | `HeightScale` | `1` | Pedestal vertical scale |
| `Shell` | `RobinEgg` | `true` | Recolour the overtime shell to robin's-egg blue with rust speckles |
| `Shell` | `BaseColor` / `BaseColorDark` / `BaseColorLight` | blues | Base tints (HTML hex) |
| `Shell` | `SpeckleColor` | `#A24E2E` | Speckle colour (HTML hex) |
| `Shell` | `SpeckleScale2` | `60` | Speckle frequency; higher is finer and denser |
| `Shell` | `SpeckleStrength` | `1` | Speckle contrast |
| `Shell` | `Mottle` | `0.35` | Dark shell mottling; lower is cleaner |
| `Shell` | `NormalStrength` | `0.2` | Surface normal strength |
| `Bypass` | `Enabled` | `true` | Spawn the bypass reader on the sedation desk |
| `Bypass` | `Right` / `Forward` / `Height` | small offsets | Nudge the reader from its reference placement |
| `Debug` | `VerboseLogging` | `false` | Log overtime state transitions and reset steps |
| `Debug` | `FastCredits` | `false` | Shorten the credits for testing |
| `Debug` | `EnableKeys` | `false` | Enable the optional `B` / `N` test keys |

### Optional test keys

Only if `Debug.EnableKeys = true`:

| Key | Effect |
|---|---|
| `B` | Force the cooked ending |
| `N` | Force the escaped ending |

These are host-side and disabled by default. The `DOUBLESHIFT` console above does
the same job without touching the config. Skipping the credits is the game's own
**hold Space** prompt, and the reset starts automatically when they finish.

## Known issues

- Co-op has not been tested as thoroughly as single-player: host, client and late
  join are the remaining gate before this is considered finished.
- Robot/crew NPC positions are not part of the save, so the reset only restores
  vehicles and pushable scaffolding.
- Tools left on a Tool Rack during the reset are dropped, but tools already on the
  egg's surface can end up inside the new egg's terrain.
- The overtime marker is a sidecar file next to the save. Rolling a save back can
  keep the overtime egg for that run.

## Documentation

- [`docs/eggshell-material.md`](docs/eggshell-material.md) — the eggshell
  material's real property map, how the shell is recoloured, and what the shader
  does not expose. Useful if you want to make your own eggshell look.
- [`docs/reusing-game-objects.md`](docs/reusing-game-objects.md) — how this mod
  reuses the game's own prefabs instead of rebuilding them, including the badge
  reader's display widget, prompt system and insert animation, and the traps
  found along the way.

## Building

```bash
./setup.sh     # once: downloads a local .NET SDK + BepInEx compile refs into tools/
./build.sh     # Release build against the installed game's assemblies
./deploy.sh    # copies the plugin into BepInEx/plugins/CrackEggstendedPlay/
```

Requires the CRACK install at the Steam default path and a .NET SDK. Game
assemblies are referenced from the installation and are never committed.

## Layout

```
src/CrackEggstendedPlay/   plugin source
docs/                      design notes, banner, icon
thunderstore/              package icon and listing README/CHANGELOG
thunderstore.toml          package definition
build.sh / deploy.sh / setup.sh
```

## License and credits

The plugin's own code and documentation are MIT licensed (see `LICENSE`). BepInEx
and Harmony are compile-time references and are not redistributed. CRACK and all
of its assets belong to Rafoli; see `THIRD_PARTY_NOTICES.md`.
