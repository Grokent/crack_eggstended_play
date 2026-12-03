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
| alien | cyan | one of four alien-writing sheets |

`Palette = random` is the default. You can also pin `redbird`, `custom`, or `original` — the
game's own shell and default decal — in the config or from the lab console.

## Containment bypass

A card reader beside the sedation desk offers to solve an active containment puzzle for
**$50 / $150 / $250**, validated and charged server-side.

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
