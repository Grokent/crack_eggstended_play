#!/usr/bin/env bash
# Copy the built plugin into the game's BepInEx/plugins folder.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/CRACK}"
DLL="$ROOT/src/CrackEggstendedPlay/bin/Release/CrackEggstendedPlay.dll"

if [[ ! -f "$DLL" ]]; then
  echo "Plugin DLL not found at $DLL. Run ./build.sh first." >&2
  exit 1
fi

DEST="$GAME_DIR/BepInEx/plugins/CrackEggstendedPlay"
mkdir -p "$DEST"
cp -f "$DLL" "$DEST/"
cp -f "$ROOT"/assets/alien_glow/alienglow_linux "$DEST/"
cp -f "$ROOT"/assets/alien_glow/alienglow_windows "$DEST/"
cp -f "$ROOT"/assets/decals/phoenix_[12].png "$DEST/"
cp -f "$ROOT"/assets/decals/alien_script_[1-4].png "$DEST/"
rm -f "$DEST"/{baby_seal.mesh,pinata.mesh,ember_*.png,jade_*.png,gemini_ember.png,alien_script_variants.png}
# Remove stale asset files left by an older install.
rm -f "$DEST/robineggcoat" "$DEST"/coat_mask_*.png
echo "Installed: $DEST/CrackEggstendedPlay.dll"
