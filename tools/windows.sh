#!/usr/bin/env bash
# Build the Windows version: Builds/Windows/Otuken-<version>/Otuken.exe, with the add-on DLLs
# beside it, plus a zip of that folder to share.
#
#   tools/windows.sh          build
#   tools/windows.sh --run    build, then start it
#
# Needs the Godot export templates for this engine version (Editor > Manage Export Templates).
# GODOT can be overridden.
set -euo pipefail
cd "$(dirname "$0")/.."

GODOT="${GODOT:-C:/Users/acar-/Tools/godot-4.7.2/Godot_v4.7.2-stable_win64_console.exe}"
VERSION="$(tools/version.sh sync | cut -d' ' -f1)"
OUT="Builds/Windows/Otuken-$VERSION"

rm -rf "$OUT"
mkdir -p "$OUT"
echo "Building $OUT/Otuken.exe ..."
"$GODOT" --headless --path . --export-release "Windows" "$PWD/$OUT/Otuken.exe" > Builds/Windows/export.log 2>&1 || {
	tail -30 Builds/Windows/export.log
	exit 1
}
cp assets/fonts/OFL.txt "$OUT/OFL-Barlow-fonts.txt"
(cd Builds/Windows && rm -f "Otuken-$VERSION-windows.zip" && powershell -NoProfile -Command \
	"Compress-Archive -Path 'Otuken-$VERSION' -DestinationPath 'Otuken-$VERSION-windows.zip'")
echo "Built $(du -sh "$OUT" | cut -f1) in $OUT, and Builds/Windows/Otuken-$VERSION-windows.zip"

if [[ " $* " == *" --run "* ]]; then
	"$OUT/Otuken.exe" &
fi
