#!/usr/bin/env bash
# Plays the game on a running emulator or phone (adb) and checks the log. Used by the Emulator
# test workflow; works locally too with an emulator or a phone connected:
#   tools/emulator_smoke.sh [path/to.apk]
# Writes screenshots, the game's log and a summary to Builds/smoke/. Exits 1 on a crash or a
# script error.
set -uo pipefail
cd "$(dirname "$0")/.."
APK="${1:-Builds/Android/Otuken-emulator.apk}"
PKG=com.otuken.arena
OUT=Builds/smoke
mkdir -p "$OUT"
shot() { adb exec-out screencap -p > "$OUT/$1.png"; echo "screenshot $1"; }

adb install -r -g "$APK"
adb shell settings put system accelerometer_rotation 0
adb logcat -c
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null
sleep 45                       # software 3D on the emulator: first start is slow
shot 01-home
adb shell input keyevent 66    # Enter: start a match against bots
sleep 40
shot 02-match
adb shell input swipe 300 800 300 600 1500   # walk forward with the left stick
sleep 5
shot 03-moved
# random taps, swipes and keys inside the game only (seeded, so a failure can be replayed)
adb shell monkey -p "$PKG" -s 1071 --throttle 150 --pct-syskeys 0 --pct-appswitch 0 --pct-anyevent 0 \
	--monitor-native-crashes -v 1500 > "$OUT/monkey.txt" 2>&1
sleep 3
shot 04-after-monkey
adb logcat -d -s godot:V > "$OUT/godot.log"
adb logcat -d -b crash > "$OUT/crash.log"

fail=0
alive=$(adb shell pidof "$PKG" | tr -d '\r')
[ -n "$alive" ] || { echo "The game is not running any more."; fail=1; }
if grep -q "CRASH\|NOT RESPONDING" "$OUT/monkey.txt"; then echo "Monkey saw a crash or ANR."; fail=1; fi
[ -s "$OUT/crash.log" ] && grep -q "$PKG" "$OUT/crash.log" && { echo "Crash in the crash buffer."; fail=1; }
errs=$(grep -c "SCRIPT ERROR" "$OUT/godot.log" || true)
[ "$errs" -gt 0 ] && { echo "$errs script errors:"; grep -A1 "SCRIPT ERROR" "$OUT/godot.log" | head -20; fail=1; }
{
	echo "alive: ${alive:-no}"
	echo "script errors: $errs"
	grep -o "match started.*\|navmesh baked.*" "$OUT/godot.log" | head -3
	tail -3 "$OUT/monkey.txt"
} | tee "$OUT/summary.txt"
exit $fail
