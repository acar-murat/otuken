#!/usr/bin/env bash
# Build the Android APK on a Linux machine with nothing installed but Java and the Android SDK
# (a GitHub ubuntu runner): downloads Godot and its Android templates, the add-ons, makes a debug
# keystore, and exports.
#
#   tools/android_ci.sh             the x86_64 emulator build -> Builds/Android/Otuken-emulator.apk
#   tools/android_ci.sh --phone     the arm64 phone build     -> Builds/Android/Otuken.apk
#
# The AI testers (github.com/acar-murat/otuken-testers) use the emulator build.
set -euo pipefail
cd "$(dirname "$0")/.."

GV=4.7.2
GS=stable
V="$GV-$GS"
DL="${GODOT_DL:-$HOME/godot-dl}"
SDK="${ANDROID_SDK_ROOT:-${ANDROID_HOME:-/usr/local/lib/android/sdk}}"
JAVA="${JAVA_HOME_17_X64:-${JAVA_HOME:-}}"
mkdir -p "$DL"

base="https://github.com/godotengine/godot/releases/download/$V"
[ -f "$DL/Godot_v${V}_linux.x86_64.zip" ] || curl -fsSL --retry 3 -o "$DL/Godot_v${V}_linux.x86_64.zip" "$base/Godot_v${V}_linux.x86_64.zip"
[ -f "$DL/Godot_v${V}_export_templates.tpz" ] || curl -fsSL --retry 3 -o "$DL/Godot_v${V}_export_templates.tpz" "$base/Godot_v${V}_export_templates.tpz"
unzip -q -o "$DL/Godot_v${V}_linux.x86_64.zip" -d "$DL"
GODOT="$DL/Godot_v${V}_linux.x86_64"
chmod +x "$GODOT"

T="$HOME/.local/share/godot/export_templates/$GV.$GS"
mkdir -p "$T"
unzip -q -j -o "$DL/Godot_v${V}_export_templates.tpz" templates/android_debug.apk templates/android_release.apk templates/version.txt -d "$T"

bash tools/fetch_addons.sh

KS="$DL/debug.keystore"
[ -f "$KS" ] || keytool -genkeypair -keystore "$KS" -storepass android -alias androiddebugkey -keypass android \
	-keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US" >/dev/null 2>&1

CFG="$HOME/.config/godot"
mkdir -p "$CFG"
cat > "$CFG/editor_settings-${GV%.*}.tres" <<EOF
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/android_sdk_path = "$SDK"
export/android/java_sdk_path = "$JAVA"
export/android/debug_keystore = "$KS"
export/android/debug_keystore_user = "androiddebugkey"
export/android/debug_keystore_pass = "android"
EOF
export GODOT_ANDROID_KEYSTORE_DEBUG_PATH="$KS"
export GODOT_ANDROID_KEYSTORE_DEBUG_USER=androiddebugkey
export GODOT_ANDROID_KEYSTORE_DEBUG_PASSWORD=android

PRESET="Android emulator"
APK="Builds/Android/Otuken-emulator.apk"
if [[ " $* " == *" --phone "* ]]; then
	PRESET="Android"
	APK="Builds/Android/Otuken.apk"
fi
mkdir -p Builds/Android
bash tools/version.sh sync
"$GODOT" --headless --path . --editor --quit >/dev/null 2>&1 || true   # import, and the class cache
"$GODOT" --headless --path . --editor --quit >/dev/null 2>&1 || true
"$GODOT" --headless --path . --export-debug "$PRESET" "$PWD/$APK" 2>&1 | tail -20
test -f "$APK"
echo "Built $(du -h "$APK" | cut -f1) $APK"
