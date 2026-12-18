# Ötüken

A 5v5 hero shooter from Turkic myth. Twelve heroes of Tengri's Host and Erlik's Horde fight on the steppe
in five modes: hold the Kut Tree, seize the enemy tuğ, escort the smith's cart, team deathmatch and
free-for-all. Play against bots or with friends on the same network. Turkish and English.

This branch (`unity-v2`) is a clean rebuild in Unity 6. It is early: the rules core and the build pipeline
are in place, the game itself is being built.

## Play

Builds appear as GitHub Actions artifacts and releases:

- Android: `otuken-<version>-android-arm64.apk` (install by sideloading).
- Windows: `otuken-<version>-windows-x64.zip` (unzip, run `Otuken.exe`; not code-signed yet).
- iPhone: `otuken-<version>-ios-unsigned.ipa` (sideload with your own Apple ID).

## Develop

- Unity **6000.3 LTS** (CI uses 6000.3.29f1). Open the folder, then run **Otuken > Set Up Project** once and
  commit `ProjectSettings/`.
- **Otuken > Data > Generate Missing Hero Assets** writes the hero data assets from the built-in baseline.
- Tests: Window > General > Test Runner > EditMode.
- Read `docs/SPEC.md` (the rules) and `docs/ARCHITECTURE.md` (modules, contracts, coding rules) first.
- CI needs the repository secrets `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD`.

The code is proprietary, all rights reserved; it is public for viewing only.
