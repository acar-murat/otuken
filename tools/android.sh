#!/usr/bin/env bash
# Build the Android debug APK and, if a phone is connected by USB, install and start it.
#
#   tools/android.sh          build + install + run
#   tools/android.sh --log    same, then follow the game's log (Ctrl+C to stop)
#
# Paths can be overridden with GODOT, ANDROID_SDK and JAVA_HOME.
set -euo pipefail
cd "$(dirname "$0")/.."

GODOT="${GODOT:-C:/Users/acar-/Tools/godot-4.7.2/Godot_v4.7.2-stable_win64_console.exe}"
ANDROID_SDK="${ANDROID_SDK:-C:/Users/acar-/AppData/Local/Android/Sdk}"
export JAVA_HOME="${JAVA_HOME:-C:/Users/acar-/Tools/jdk/jdk-17.0.21.1+2}"
ADB="$ANDROID_SDK/platform-tools/adb.exe"
APK="Builds/Android/Otuken.apk"
PKG="com.otuken.arena"

mkdir -p Builds/Android
echo "Building $APK ..."
"$GODOT" --headless --path . --export-debug "Android" "$PWD/$APK" > Builds/Android/export.log 2>&1 || {
	tail -30 Builds/Android/export.log
	exit 1
}
echo "Built $(du -h "$APK" | cut -f1) APK."

if ! "$ADB" get-state > /dev/null 2>&1; then
	echo "No phone connected. Copy $APK to the phone and open it there, or connect it by USB"
	echo "(Developer options > USB debugging on) and run this again."
	exit 0
fi

echo "Installing on $("$ADB" shell getprop ro.product.model | tr -d '\r') ..."
"$ADB" install -r "$APK"
"$ADB" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 > /dev/null
echo "Started."

if [[ "${1:-}" == "--log" ]]; then
	"$ADB" logcat -c
	"$ADB" logcat -s godot:V
fi
