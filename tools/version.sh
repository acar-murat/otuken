#!/usr/bin/env bash
# The game's version, kept in one place: the VERSION file (MAJOR.MINOR.PATCH, https://semver.org).
# This script copies it into project.godot and the export presets, so every build carries it.
#
#   tools/version.sh                 print the version
#   tools/version.sh bump patch      0.3.0 -> 0.3.1   (fixes)
#   tools/version.sh bump minor      0.3.1 -> 0.4.0   (new features)
#   tools/version.sh bump major      0.4.0 -> 1.0.0   (first release, or breaking changes)
#   tools/version.sh set 1.2.3       set it outright
#   tools/version.sh sync            copy VERSION into the project files (builds run this)
#
# Android needs a growing whole number as well: version/code = MAJOR*10000 + MINOR*100 + PATCH,
# so MINOR and PATCH each stay below 100.
set -euo pipefail
cd "$(dirname "$0")/.."

current() { tr -d ' \r\n' < VERSION; }

check() {
	[[ "$1" =~ ^([0-9]+)\.([0-9]+)\.([0-9]+)$ ]] || { echo "Not a MAJOR.MINOR.PATCH version: $1" >&2; exit 1; }
	(( BASH_REMATCH[2] < 100 && BASH_REMATCH[3] < 100 )) || { echo "MINOR and PATCH must stay below 100" >&2; exit 1; }
}

sync() {
	local v code major minor patch
	v="$(current)"
	check "$v"
	IFS=. read -r major minor patch <<< "$v"
	code=$(( major * 10000 + minor * 100 + patch ))
	sed -i -E "s/^config\/version=\".*\"/config\/version=\"$v\"/" project.godot
	sed -i -E "s/^version\/name=\".*\"/version\/name=\"$v\"/; s/^version\/code=[0-9]+/version\/code=$code/" export_presets.cfg
	sed -i -E "s/^application\/(file|product)_version=\".*\"/application\/\1_version=\"$v.0\"/" export_presets.cfg   # Windows
	sed -i -E "s/^application\/(short_version|version)=\".*\"/application\/\1=\"$v\"/" export_presets.cfg   # iOS
	echo "$v (Android version code $code)"
}

case "${1:-}" in
	"") current ;;
	sync) sync ;;
	set)
		check "${2:-}"
		echo "$2" > VERSION
		sync ;;
	bump)
		v="$(current)"
		IFS=. read -r major minor patch <<< "$v"
		case "${2:-}" in
			major) v="$((major + 1)).0.0" ;;
			minor) v="$major.$((minor + 1)).0" ;;
			patch) v="$major.$minor.$((patch + 1))" ;;
			*) echo "bump what? major, minor or patch" >&2; exit 1 ;;
		esac
		echo "$v" > VERSION
		sync
		grep -q "^## $v " CHANGELOG.md || echo "Add a '## $v ($(date +%F))' section to CHANGELOG.md." ;;
	*) sed -n '2,13p' "$0"; exit 1 ;;
esac
