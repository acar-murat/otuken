#!/usr/bin/env bash
# Records gameplay takes with Godot's Movie Maker (fixed 30 fps, game sound included) into
# Builds/video/takes/<name>.avi, for tools/video/build_video.py to cut into narrated videos.
#   tools/video/record.sh            records every take below
#   tools/video/record.sh ffa tdm    records only those
# Each take is a normal autotest run, so what it shows is set by the OTUKEN_* switches
# (docs/HISTORY.md, "Test switches"). Rendering is offline: a 70 s take takes a few minutes.
set -euo pipefail
cd "$(dirname "$0")/../.."
GODOT=${GODOT:-C:/Users/acar-/Tools/godot-4.7.2/Godot_v4.7.2-stable_win64_console.exe}
OUT=Builds/video/takes
mkdir -p "$OUT"

declare -A TAKES=(
  # play page -> loading bar -> Free-for-all as Asena
  [ffa]="OTUKEN_AUTOTEST=1 OTUKEN_MENU_TAB=play OTUKEN_MAP=herkes OTUKEN_HERO=asena OTUKEN_QUIT=80"
  # home screen with the hero and music -> Team Deathmatch as Mergen; picks Umay when dead
  [tdm]="OTUKEN_AUTOTEST=1 OTUKEN_MENU_TAB=home OTUKEN_MAP=olum OTUKEN_HERO=mergen OTUKEN_DEAD_HERO=umay OTUKEN_QUIT=95"
  # the Kut Tree on Ötüken as Alp Er Tunga (craters from the ultimate)
  [kut]="OTUKEN_AUTOTEST=1 OTUKEN_MAP=otuken OTUKEN_HERO=alp OTUKEN_QUIT=75"
  # camps: corral with grazing horses and cows, huts and yurts (still camera, the animals move)
  [corral]="OTUKEN_MAP=otuken OTUKEN_LOOK=-37,3.5,-24>-44,1,-31 OTUKEN_QUIT=12"
  [camp]="OTUKEN_MAP=otuken OTUKEN_LOOK=-40,4,-13>-48,0.6,-20 OTUKEN_QUIT=12"
)

names=("$@")
[ ${#names[@]} -eq 0 ] && names=(ffa tdm kut corral camp)
for n in "${names[@]}"; do
  echo "recording $n"
  env ${TAKES[$n]} "$GODOT" --path . --resolution 1280x720 --fixed-fps 30 --write-movie "$OUT/$n.avi" \
    > "$OUT/$n.log" 2>&1 || true
  grep -E "SCRIPT ERROR" "$OUT/$n.log" | head -3 || true
  ls -la "$OUT/$n.avi"
done
