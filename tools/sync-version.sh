#!/usr/bin/env bash
# Writes VERSION into the engine settings (docs/SPEC.md 17.1.4):
#   DefaultGame.ini ProjectVersion, Android VersionDisplayName + StoreVersion, iOS VersionInfo.
# Refuses when CHANGELOG.md has neither "## Unreleased" nor a "## <version>" section.
# Usage: tools/sync-version.sh [build-number]
set -eu
cd "$(dirname "$0")/.."
v="$(tr -d '[:space:]' < VERSION)"
core="${v%%-*}"
IFS=. read -r major minor patch <<< "$core"
[ "$minor" -lt 100 ] && [ "$patch" -lt 100 ] || { echo "MINOR and PATCH must stay below 100" >&2; exit 1; }
grep -qE "^## (Unreleased|\[?$v\]?)" CHANGELOG.md || { echo "CHANGELOG.md has no section for $v" >&2; exit 1; }
build="${1:-0}"
code=$(( (major * 10000 + minor * 100 + patch) * 1000 + build % 1000 ))
sed -i -E "s/^ProjectVersion=.*/ProjectVersion=$v/" Config/DefaultGame.ini
sed -i -E "s/^VersionDisplayName=.*/VersionDisplayName=$v/; s/^StoreVersion=.*/StoreVersion=$code/; s/^VersionInfo=.*/VersionInfo=$core/" Config/DefaultEngine.ini
echo "version $v, Android versionCode $code"
