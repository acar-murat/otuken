#!/usr/bin/env bash
# Prints a build artifact name: otuken-<semver>[+<build>]-<platform>-<arch|variant>.<ext> (docs/SPEC.md 17.3).
# Usage: tools/artifact-name.sh <platform> <arch|variant> <ext> [build-number]
#   tools/artifact-name.sh windows x64 zip          -> otuken-0.6.0-windows-x64.zip
#   tools/artifact-name.sh android arm64 apk 42     -> otuken-0.6.0+42-android-arm64.apk
# Dev builds: set OTUKEN_DEV_VERSION=X.Y.Z-dev.<run>+<sha7> to replace the version.
set -eu
cd "$(dirname "$0")/.."
[ $# -ge 3 ] || { echo "usage: $0 <platform> <arch|variant> <ext> [build]" >&2; exit 2; }
version="${OTUKEN_DEV_VERSION:-$(tr -d '[:space:]' < VERSION)}"
build="${4:-}"
if [ -n "$build" ] && [ -z "${OTUKEN_DEV_VERSION:-}" ]; then version="$version+$build"; fi
echo "otuken-$version-$1-$2.$3"
