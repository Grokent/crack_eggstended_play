# Jade inclusion decals

Four mostly-transparent decals that add nephrite-style mineral features to the jade shell:
pale grey-white veins with branches, gold/yellow mineral streaks along some veins, black
flecks clustered near the veins, and a few dark-red flecks, over soft cloudy mineral patches.

![jade 2](images/jade_2_preview.png)
![jade 3](images/jade_3_preview.png)

## Assets

| File | Veins | Coverage |
|---|---|---|
| `assets/decals/jade_1.png` | 4 | 6.4 % |
| `assets/decals/jade_2.png` | 6 | 16.5 % |
| `assets/decals/jade_3.png` | 8 | 13.5 % |
| `assets/decals/jade_4.png` | 3 | 8.1 % |

4096 × 2048 RGBA.

## Palette

`[Shell] Palette = jade` is a new preset: light jade green (`#A9DFB8`, dark `#8AC79B`,
light `#CFF0D6`) with the noise layers pulled back (strength 0.30, mottle 0.10) so the
inclusions read clearly. It is also part of `Palette = random`.

## Wrap handling

Every shape is drawn three times, at `x - W`, `x` and `x + W`, so veins and flecks continue
across the shell seam. No margins are cleared — the wrap is continuous by construction.

## Generation

```bash
python3 scripts/make_jade_decal.py assets/decals/jade_1.png --seed 1  --veins 4
python3 scripts/make_jade_decal.py assets/decals/jade_2.png --seed 7  --veins 6
python3 scripts/make_jade_decal.py assets/decals/jade_3.png --seed 13 --veins 8
python3 scripts/make_jade_decal.py assets/decals/jade_4.png --seed 21 --veins 3
```

## In game

The jade palette receives one of these four at random per egg, same as the alien palette:

```
[Decal] sheet 2/4 'jade_2.png' applied.
```
