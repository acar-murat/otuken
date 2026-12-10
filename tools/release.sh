#!/usr/bin/env bash
# Publish a release on GitHub: checks, builds, tags and uploads, in that order, so a failed build
# leaves no tag behind.
#
#   tools/release.sh            release the version in VERSION
#   tools/release.sh --dry-run  run the checks and builds, print the notes, publish nothing
#
# Before running it:
#   1. tools/version.sh bump patch|minor|major
#   2. rename "## Unreleased" in CHANGELOG.md to "## X.Y.Z (YYYY-MM-DD)" (or add that section)
#   3. commit everything (the tree must be clean)
#
# What it publishes: an annotated tag vX.Y.Z on the current commit, pushed with the branch, and a
# GitHub release "Ötüken X.Y.Z" whose notes are that CHANGELOG section, with the Android APK, the
# Windows zip and SHA256SUMS.txt attached. Needs the GitHub CLI (gh), signed in.
set -euo pipefail
cd "$(dirname "$0")/.."

DRY=0
[[ " $* " == *" --dry-run "* ]] && DRY=1
VERSION="$(tr -d ' \r\n' < VERSION)"
TAG="v$VERSION"
fail() { echo "release: $*" >&2; exit 1; }

# --- checks
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "VERSION is not MAJOR.MINOR.PATCH: '$VERSION'"
command -v gh > /dev/null || fail "the GitHub CLI (gh) is not installed"
if [ "$DRY" = 0 ]; then
	[ -z "$(git status --porcelain)" ] || fail "commit or stash your changes first"
	git rev-parse -q --verify "refs/tags/$TAG" > /dev/null && fail "tag $TAG already exists here"
	git ls-remote --exit-code --tags origin "$TAG" > /dev/null 2>&1 && fail "tag $TAG already exists on GitHub"
fi
NOTES="$(awk -v v="$VERSION" '$0 ~ "^## " v "( |$)" {p=1; next} /^## / {if (p) exit} p' CHANGELOG.md)"
[ -n "$(echo "$NOTES" | tr -d '[:space:]')" ] || fail "CHANGELOG.md has no '## $VERSION' section"
tools/version.sh sync > /dev/null
if [ "$DRY" = 0 ] && [ -n "$(git status --porcelain)" ]; then
	git checkout -- project.godot export_presets.cfg
	fail "the project files did not carry version $VERSION: run tools/version.sh sync and commit"
fi

# --- builds
tools/android.sh --build-only
tools/windows.sh
APK="Builds/Android/Otuken-$VERSION.apk"
ZIP="Builds/Windows/Otuken-$VERSION-windows.zip"
[ -f "$APK" ] && [ -f "$ZIP" ] || fail "a build is missing"
SUMS="Builds/SHA256SUMS-$VERSION.txt"
(cd Builds/Android && sha256sum "Otuken-$VERSION.apk"; cd ../Windows && sha256sum "Otuken-$VERSION-windows.zip") | sed 's/ \*/  /' > "$SUMS"

BODY="$(mktemp)"
{
	echo "$NOTES"
	echo
	echo "---"
	echo "**Android (phones, arm64):** download \`Otuken-$VERSION.apk\` and open it on the phone (allow installs from your browser or file manager)."
	echo "**Windows 10/11 (64-bit):** download \`Otuken-$VERSION-windows.zip\`, unzip it anywhere and run \`Otuken.exe\`. If SmartScreen warns (the file is not code-signed), choose *More info → Run anyway*."
	echo
	echo "Check a download with \`SHA256SUMS.txt\`."
} > "$BODY"

if [ "$DRY" = 1 ]; then
	echo "--- dry run: would tag $TAG on $(git rev-parse --short HEAD) and publish:"
	cat "$BODY"
	ls -la "$APK" "$ZIP" "$SUMS"
	exit 0
fi

# --- publish
BRANCH="$(git rev-parse --abbrev-ref HEAD)"
git tag -a "$TAG" -m "Ötüken $VERSION"
git push origin "$BRANCH"
git push origin "$TAG"
cp "$SUMS" Builds/SHA256SUMS.txt
gh release create "$TAG" --verify-tag --title "Ötüken $VERSION" --notes-file "$BODY" --latest \
	"$APK" "$ZIP" Builds/SHA256SUMS.txt
rm -f "$BODY"
echo "Released $TAG."
