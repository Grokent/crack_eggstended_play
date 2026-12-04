![Eggstended Play](docs/images/banner.webp)

# Eggstended Play

Play on after the credits.

A standalone BepInEx 5 / Harmony plugin for **CRACK** that continues the game after either
story ending and keeps the shift going: the crew wakes in their quarters, the world is reset,
and the hatch delivers a brand-new egg with a randomly chosen shell palette, tissue colours
and mineral decal.

## ⚠️ Disclaimer

This project is **100% vibe coded** and **100% the product of AI use**. It is an unofficial fan
mod. I make **no claims of ownership** over CRACK, its code, assets, names, or anything derived
from it. **All credit and all rights belong to Rafoli.** If you own the game, you are welcome to
use this mod for private play. No game code or game asset files are redistributed here.

## What it does

1. An ending runs (cooked or escaped) and the credits roll — or you hold **Space** to skip.
2. The screen blacks out. The world is reset: egg, scaffolding, pickups, loose items, tool-rack
   contents and the ending props are put back. Your inventory, money and upgrades are kept.
3. The crew wakes in bed in their quarters. The old egg is gone.
4. Opening the quarters hatch starts the claw machine again, delivering a **24 m replacement egg**
   (the story egg is 21 m) with a fresh vein/deposit seed.
5. The day continues, and the ending can be reached again.

### Shells, tissue and decals

Each new egg rolls a palette and its matching look:

| Palette | Shell | Tissue / blight | Decal |
|---|---|---|---|
| `robin` | pale blue, rust speckles | `#ecec8c` / `#c692fe` | none |
| `phoenix` | white with yellow-orange mottling | `#FF7A00` / `#0F00CD` | one of two ember sheets |
| `alien` | dark purple shell | `#CD32CD` / `#3CEAEA` | one of four alien-writing sheets |

`Palette = random` is the default and picks robin / phoenix / alien per egg. Individual
palettes, shell colours and decal behaviour are configurable (see below). Prefer the vanilla
look? Set `Palette = original` or run `EGG SHELL ORIGINAL`; `EGG DECAL ORIGINAL` restores the
game's current default decal — a seasonal skin when one is active, otherwise none.

### Containment bypass (card reader)

A small card reader sits beside the sedation computer's desk. While a containment puzzle is
active it offers to solve it immediately — **$50 / $150 / $250** by warning step. Interact with
your badge; the server validates the puzzle, your distance and your funds, debits you, then
resets the containment. It uses the game's own badge reader, prompt and insert animation.

### Overtime shop and mining rigs

After a replacement egg lands, the work order chain unlocks the Overtime catalogs one tier at a
time. Each pair is a stretch on a used egg and comfortable on a fresh one:

- **100 egg shells → 100 tissue** unlocks **OVERTIME**.
- **$3,250 bone → 12 parasites** unlocks **OVERTIME²**.
- **$7,000 calcium → 60 crystal deposits** unlocks **OVERTIME³**.
- **$1,450 gold → breach the containment plating** unlocks **LIFETIME**.

Each completed order pays a one-time crew reward, split between players: $500, $750, $4,000,
$6,000, $7,500, $10,000, $8,000 and $25,000 in chain order.

| Catalog | Items (incremental price, one per day) |
|---|---|
| **OVERTIME** | Thumper Mk I — $6,500 · Chomper Mk I — $15,000 · Mining Rig Mk I — $500 (2x) |
| **OVERTIME²** | Thumper Mk II — $12,000 · Chomper Mk II — $30,000 · Mining Rig Mk II — $1,800 (2x) |
| **OVERTIME³** | Wrecker Mk I — $25,000 · Melter Mk I — $60,000 · Mining Rig Mk III — $5,000 (2x) |
| **LIFETIME** | Wrecker Mk II — $45,000 · Melter Mk II — $85,000 · Dynamite Launcher — $5,000 · Dynamite Mk III — $150 (2 per day) |

Story mining rigs run without a tank or hose: they cut flesh loose as pickups, peel shell
chunks, and step down as each layer clears. They refuse to cut the containment plating and pop
off when the area is finished. A rig works for about ten minutes before it needs a wrench
repair; its info card shows Condition.

The whole overtime shop can be turned off with `[Shop] Enabled = false`.

## Install

### Recommended: Thunderstore

Install from the [Eggstended Play listing](https://thunderstore.io/c/crack/p/Grokent/Eggstended_Play/)
with r2modman or Gale. BepInEx is pulled in automatically from the BepInExPack dependency.

### Manual

1. Install BepInEx 5.4.23.6 (or a newer 5.x) for CRACK.
2. Download the plugin-only zip from
   [Releases](https://github.com/Grokent/crack_eggstended_play/releases/latest).
3. Copy `CrackEggstendedPlay.dll`, the decal PNGs, and the matching `alienglow_linux` or
   `alienglow_windows` bundle into `BepInEx/plugins/CrackEggstendedPlay/`.
4. Native Linux only: add this once under Steam → CRACK → Properties → Launch Options.

   ```
   ./run_bepinex.sh %command%
   ```

The release zip contains only the plugin and its decal art. It does not bundle BepInEx.

### Co-op

The host and every client should run the same version. A late-joining client is sent the current
overtime egg state when it connects.

### Uninstall

Delete `BepInEx/plugins/CrackEggstendedPlay/`. Remove BepInEx itself only if you do not use any
other BepInEx mod.

## Terminal commands

The lab computer's console (`FACS>` terminal) accepts a hidden command set. Type:

```
DOUBLESHIFT
```

then `EGG HELP`. Host-side commands:

| Command | Effect |
|---|---|
| `EGG STATUS` | Active palette, decal sheet and agitation |
| `EGG SHELL [NAME]` | Set palette: `original`, `robin`, `redbird`, `phoenix`, `jade`, `alien`, `random` |
| `EGG DECAL [1-4]` | Force a sheet of the active palette's decal set |
| `EGG DECAL ORIGINAL` | Restore the game's default decal state (the current seasonal skin, or none) |
| `EGG AGITATE [PERCENT]` | Raise egg agitation (default 20) |
| `EGG TOSS` | Replace the egg now, without the ending or credits |

The mod binds no keys.

## Config

Config file: `BepInEx/config/Grokent.CrackEggstendedPlay.cfg`.

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Shell` | `Palette` | `random` | `original` (the game's own shell material), `robin`, `redbird`, `phoenix`, `jade`, `alien`, `custom`, or `random` (robin, phoenix or alien) |
| `Shell` | `RobinEgg` | `true` | Recolour the overtime shell at all |
| `Shell` | `BaseColor` / `BaseColorDark` / `BaseColorLight` | blues | Tints for `custom` (HTML hex) |
| `Shell` | `SpeckleColor` / `SpeckleScale2` / `SpeckleStrength` | | Speckle look for `custom` |
| `Shell` | `Mottle` / `NormalStrength` | `0.35` / `0.2` | Surface look for `custom` |
| `Decal` | `Enabled` | `true` | Apply a palette-matching decal (alien glyphs, phoenix embers) |
| `Decal` | `Random` | `true` | Pick a sheet at random per egg |
| `Shop` | `Enabled` | `true` | Add the four Overtime catalogs and their full work-order chain |
| `Deposit` | `ExtendedPickup` | `true` | Widen the conveyor pickup and add the uniform magnet scan; `false` restores the vanilla pickup |
| `Deposit` | `BeltReachExtra` | `1.0` | Metres added to each horizontal side of the pickup trigger |
| `Deposit` | `BadgeGraceSeconds` | `30` | Seconds the belt pickup stays active after the badge is removed; `0` disables the grace |

## Known issues

- Further multiplayer testing may be required.
- The new glow shader has not been thoroughly tested on Windows yet.
- The reset returns robots to their starting positions and carts to their original spots, and
  removes player-built scaffolding.

## Documentation

- [`docs/egg-skins.md`](docs/egg-skins.md) — shell decal sheets: names, sizes, UV mapping, limits.
- [`docs/eggshell-material.md`](docs/eggshell-material.md) — the eggshell material property map.
- [`docs/alien-script-decal.md`](docs/alien-script-decal.md) — how the alien glyph decals work.
- [`docs/phoenix-decal.md`](docs/phoenix-decal.md) — phoenix flame-streak decal notes.
- [`docs/jade-decal.md`](docs/jade-decal.md) — jade mineral decal notes.
- [`docs/reusing-game-objects.md`](docs/reusing-game-objects.md) — reusing the game's own
  prefabs, prompts and animations instead of rebuilding them.

## Building

```bash
./setup.sh     # once: local .NET SDK + BepInEx compile refs into tools/
./build.sh
./deploy.sh    # game/BepInEx/plugins/CrackEggstendedPlay/
```

## Layout

```
src/CrackEggstendedPlay/   plugin source
assets/decals/             shipped decal sheets
docs/                      design notes and images
thunderstore/              package icon, listing README and changelog
thunderstore.toml          package definition
```

## License and credits

The plugin's own code and documentation are MIT licensed (see `LICENSE`). BepInEx and Harmony
are compile-time references and are not redistributed. CRACK and all of its assets belong to
Rafoli; see `THIRD_PARTY_NOTICES.md`.
