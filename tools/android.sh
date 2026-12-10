#!/usr/bin/env bash
# Build the Android debug APK and, if a phone is connected by USB, install and start it.
#
#   tools/android.sh             build + install + run (phones: arm64)
#   tools/android.sh --emulator  the x86_64 build for the Android emulator
#   tools/android.sh --log       also follow the game's log (Ctrl+C to stop)
#   tools/android.sh --build-only build the APK and stop (tools/release.sh uses this)
#
# The APK is named after the version in VERSION (see tools/version.sh): Otuken-0.3.0.apk.
#
# Paths can be overridden with GODOT, ANDROID_SDK and JAVA_HOME.
set -euo pipefail
cd "$(dirname "$0")/.."

GODOT="${GODOT:-C:/Users/acar-/Tools/godot-4.7.2/Godot_v4.7.2-stable_win64_console.exe}"
ANDROID_SDK="${ANDROID_SDK:-C:/Users/acar-/AppData/Local/Android/Sdk}"
export JAVA_HOME="${JAVA_HOME:-C:/Users/acar-/Tools/jdk/jdk-17.0.21.1+2}"
ADB="$ANDROID_SDK/platform-tools/adb.exe"
VERSION="$(tools/version.sh sync | cut -d' ' -f1)"
PRESET="Android"
APK="Builds/Android/Otuken-$VERSION.apk"
if [[ " $* " == *" --emulator "* ]]; then
	PRESET="Android emulator"
	APK="Builds/Android/Otuken-$VERSION-emulator.apk"
fi
PKG="com.otuken.arena"

mkdir -p Builds/Android
echo "Building $APK ..."
"$GODOT" --headless --path . --export-debug "$PRESET" "$PWD/$APK" > Builds/Android/export.log 2>&1 || {
	tail -30 Builds/Android/export.log
	exit 1
}
echo "Built $(du -h "$APK" | cut -f1) APK."
if [[ " $* " == *" --build-only "* ]]; then
	exit 0
fi

if ! "$ADB" get-state > /dev/null 2>&1; then
	echo "No phone connected. Copy $APK to the phone and open it there, or connect it by USB"
	echo "(Developer options > USB debugging on) and run this again."
	exit 0
fi

echo "Installing on $("$ADB" shell getprop ro.product.model | tr -d '\r') ..."
"$ADB" install -r "$APK"
"$ADB" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 > /dev/null
echo "Started."

if [[ " $* " == *" --log "* ]]; then
	"$ADB" logcat -c
	"$ADB" logcat -s godot:V
fi
