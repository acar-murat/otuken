#!/usr/bin/env bash
# Downloads the pinned GDExtension add-ons into addons/, verifying each archive's SHA-256.
# Usage: tools/fetch_addons.sh [cache-dir]     (run from anywhere; works in Git Bash, Linux and macOS)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CACHE="${1:-$ROOT/.addon-cache}"
mkdir -p "$CACHE" "$ROOT/addons"

# name | url | sha256 | path inside the archive | destination under addons/
ADDONS=(
  "voxel|https://github.com/Zylann/godot_voxel/releases/download/v1.7x/GodotVoxelExtension.zip|600737572a5e25541ba6f503e842a3717ba19afafa5474510a6ceff995a1d2d8|addons/zylann.voxel|zylann.voxel"
  "terrain3d|https://github.com/TokisanGames/Terrain3D/releases/download/v1.1.0-stable/Terrain3D_v1.1.0-stable.zip|51b78bc758f5759cbc8eaaab14e5cf4e8661717e265fdd760f5abf945f15b243|addons/terrain_3d|terrain_3d"
  "effekseer|https://github.com/effekseer/EffekseerForGodot4/releases/download/1.80.5.1/EffekseerForGodot4-180_5_1.zip|1a4987f748156b4707659e9b96b9e28dad42614e2862dc63ec0da8408e089cb6|EffekseerForGodot4-180_5_1/addons/effekseer|effekseer"
)

sha() { if command -v sha256sum >/dev/null; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi; }

for entry in "${ADDONS[@]}"; do
  IFS='|' read -r name url sum inner dest <<< "$entry"
  zip="$CACHE/$(basename "$url")"
  if [ ! -f "$zip" ] || [ "$(sha "$zip")" != "$sum" ]; then
    echo "downloading $name"
    curl -fsSL --retry 3 -o "$zip" "$url"
  fi
  got="$(sha "$zip")"
  if [ "$got" != "$sum" ]; then echo "SHA-256 mismatch for $name: $got" >&2; exit 1; fi
  if [ -f "$ROOT/addons/$dest/.sha256" ] && [ "$(cat "$ROOT/addons/$dest/.sha256")" = "$sum" ]; then
    echo "$name: up to date"; continue
  fi
  tmp="$(mktemp -d)"
  unzip -q "$zip" -d "$tmp"   # whole archive: some unzip builds don't let * cross folders
  rm -rf "$ROOT/addons/$dest"
  mv "$tmp/$inner" "$ROOT/addons/$dest"
  rm -rf "$tmp"
  echo "$sum" > "$ROOT/addons/$dest/.sha256"
  echo "$name: installed (sha256 ok)"
done
