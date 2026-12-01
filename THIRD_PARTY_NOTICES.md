# Third-party notices

This repository contains only the Eggstended Play plugin's own source code and
documentation. No game files or third-party binaries are committed here. The
project-local toolchain (`tools/`), build output (`bin/`, `obj/`), local design
notes, the scrapped Unity experiment under `unity/` and the research archive
under `archive/` are not part of the shipped package.

The Thunderstore package contains only the plugin DLL and listing files. It
declares `BepInEx-BepInExPack-5.4.2305` as a dependency and does **not** bundle
BepInEx.

The plugin is compiled against the following projects:

## BepInEx 5.4.23.6 — LGPL-2.1

- Project: https://github.com/BepInEx/BepInEx
- License: GNU Lesser General Public License v2.1
- License text: https://github.com/BepInEx/BepInEx/blob/master/LICENSE

BepInEx is loaded by the game at runtime and is not redistributed here.

## HarmonyX / 0Harmony — MIT

- Project: https://github.com/BepInEx/HarmonyX
- License: MIT
- License text: https://github.com/BepInEx/HarmonyX/blob/master/LICENSE

Harmony is a runtime reference only and is not redistributed here.

## CRACK — all rights reserved by its author (Rafoli)

This mod is unofficial and is not affiliated with or endorsed by the game's
author or publisher. It references the installed game's assemblies at compile
time and modifies game objects at runtime. No game code, assets, text or data
files are redistributed in this repository or in the published package.

"CRACK" and all related names and assets belong to their respective owners.
