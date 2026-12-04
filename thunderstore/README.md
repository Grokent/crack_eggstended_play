![Eggstended Play](https://raw.githubusercontent.com/Grokent/crack_eggstended_play/main/docs/images/banner.webp)

# Eggstended Play

Play on after the credits.

CRACK's two endings stop at a credits screen and a menu. This mod continues them: the crew
wakes in their quarters, the world is reset, and opening the hatch delivers a brand-new
**24 m egg** with a randomly rolled shell, tissue colours and mineral decal.

## What it does

1. The credits end, or you hold **Space** to skip.
2. The world resets — egg, scaffolding, pickups, loose items, tool-rack contents and ending
   props — while inventory, money and upgrades are kept.
3. The crew wakes in bed in the quarters. The old egg is gone.
4. The hatch starts the claw machine again and delivers the replacement egg.
5. The day continues; the ending can be reached again.

Both endings work: cooked and escaped.

## Shells and decals

Each new egg rolls one of three looks, with matching flesh colours:

| Palette | Shell | Decal |
|---|---|---|
| robin | pale blue with rust speckles | none |
| phoenix | white with yellow-orange mottling | one of two ember sheets |
| alien | dark purple | one of four alien-writing sheets |

`Palette = random` is the default. You can also pin `redbird`, `custom`, or `original` — the
game's own shell and default decal — in the config or from the lab console.

## Containment bypass

A card reader beside the sedation desk offers to solve an active containment puzzle for
**$50 / $150 / $250**, validated and charged server-side.

## Overtime shop and mining rigs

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

The whole overtime shop can be turned off with `[Shop] Enabled = false` in the config.

## Console

At the lab computer's `FACS>` terminal, type `DOUBLESHIFT`, then `EGG HELP`:

`EGG STATUS`, `EGG SHELL [name]`, `EGG DECAL [1-4]`, `EGG DECAL ORIGINAL`,
`EGG AGITATE [percent]`, `EGG TOSS`.

`EGG SHELL ORIGINAL` restores the game's own shell material. `EGG TOSS` replaces the egg
immediately without waiting for an ending. The mod binds no keys.

## Install

Install with r2modman or Gale. BepInEx is pulled in automatically from the BepInExPack
dependency.

**Co-op:** the host and every client should run the same version. Late join is supported.

## Notes

- Further multiplayer testing may be required.
- The new glow shader has not been thoroughly tested on Windows yet.
- The reset returns robots to their starting positions and carts to their original spots, and
  removes player-built scaffolding.

## Source and documentation

<https://github.com/Grokent/crack_eggstended_play>

This is an unofficial fan mod, fully AI-generated. CRACK and all of its assets belong to Rafoli.
