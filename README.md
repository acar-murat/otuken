# Ötüken (Unreal Engine 5.9)

A Turkic-myth 5v5 hero shooter: twelve heroes, five modes, bots, LAN play. This branch (`unreal`) is the
Unreal Engine 5.9 port, rebuilt from the shared design in [docs/SPEC.md](docs/SPEC.md). Targets: Windows
(Win64), Android and iOS.

Version: see [VERSION](VERSION) (currently 0.6.0). Tags: `unreal-vX.Y.Z`.

## Layout

| Path | What |
|---|---|
| `Otuken.uproject` | C++ project, engine 5.9 |
| `Source/OtukenCore` | Engine-light rules and data (Core module only): enums, statuses (`FStatusSet`), the 18-step damage pipeline (`DamagePipeline::Apply`), healing, pools, kills, match rules, the 12-hero catalog, feel defaults. Units are the spec's metres; gameplay converts to centimetres (x100) and uses CMC `GravityScale` 2.449 |
| `Source/OtukenGameplay` | Characters, abilities, modes, fixed 60 Hz sim (stub) |
| `Source/OtukenAI` | Bots, utility brain at 20 Hz (stub) |
| `Source/OtukenWorld` | `AOtukenWorldBuilder` builds the five maps at runtime from OtukenCore's map data (`MapCatalog`, `MapLayout`, `FHeightField`, `MapNoise`): chunked procedural terrain with collision, walls and cover, bushes (concealment), camps, objectives, landmarks, per-map light, sky and fog; craters replicate as events. Models come through `IOtukenModelLookup` (placeholders until the GLBs are imported). **Axes:** UE X = rule z, Y = rule x, Z = height, x100 (`Otuken::MapSpace`), the match simulation's mapping; SPEC 1.3.4 suggests X = x, Y = z, so this is a deliberate, consistent mirror |
| `Source/OtukenUI` | Menus and HUD (stub) |
| `Source/OtukenNet` | Listen server, LAN beacon, lobby, voice relay (stub) |
| `Source/OtukenOnline` | Accounts over HTTPS (stub) |
| `Source/OtukenAudio` | `UOtukenAudioSubsystem`: the SPEC 14.2 clip table (`AudioMix`), hit tick and headshot, ability, kill, capture and match-end sounds, heal and jump, footsteps per gait (4 classes x 5 variants, 3D), home-screen music and steppe wind. Driven by the gameplay events, cosmetic only |
| `Source/OtukenVfx` | `UOtukenVfxSubsystem`: the SPEC 15 primitives (glow, sparks, smoke, rings, shockwaves, beams, pillars, domes, fire zones, motes, bursts, dirt, swings), projectile looks, status auras and the hit flash. CPU particles drawn with a few instanced meshes instead of Niagara assets, so they can be built and tested from code; `otuken.fx.demo 1|2` shows them in front of the camera |
| `Source/OtukenLoc`, `OtukenSettings` | Localisation, settings (stubs) |
| `Source/OtukenApp` | Primary game module |
| `Source/OtukenEditor` | Editor tools (stub) |
| `Source/OtukenTests` | Automation tests for the core rules |
| `Config/` | Engine, game and input settings (Enhanced Input only) |
| `tools/` | `check-rules.sh` (code rules), `artifact-name.sh`, `bake_sounds.py` and `bake_fx.py` (sound and effect sources), `import_audio_fx.py` and `import_props.py` (editor imports) |

Rules that hold everywhere:

- Feel effects (hitstop, shake, flashes) are local and cosmetic. Game code never changes time dilation;
  `tools/check-rules.sh` fails the build if it does.
- Rendering: Windows on DX12 with Lumen and virtual shadow maps; Android and iOS on the mobile forward
  renderer with no Nanite and no Lumen.
- The repo is public: no engine source, no Fab/Megascans/Quixel raw assets, no keys. Private content goes in
  the git-ignored `Content/Private/` from a private repo. See [THIRD_PARTY.md](THIRD_PARTY.md).

## Build (Windows)

Needs Unreal Engine 5.9 (installed build) and Visual Studio 2022 with the C++ game workloads.
Set `UE` to the engine folder, for example `C:\Program Files\Epic Games\UE_5.9`.

```bat
"%UE%\Engine\Build\BatchFiles\Build.bat" OtukenEditor Win64 Development -Project="%CD%\Otuken.uproject" -WaitMutex
```

Project files for Visual Studio: right-click `Otuken.uproject` > Generate Visual Studio project files, or

```bat
"%UE%\Engine\Build\BatchFiles\Build.bat" -projectfiles -project="%CD%\Otuken.uproject" -game -engine
```

## Tests

Headless automation run of the core rules (damage pipeline, statuses, pools and cooldowns of all 12 heroes):

```bat
"%UE%\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" "%CD%\Otuken.uproject" -ExecCmds="Automation RunTests Otuken; Quit" -unattended -nullrhi -nosplash -log
```

Results are in `Saved/Logs/Otuken.log` (`Test Completed. Result={Success}` per test). In the editor:
Tools > Session Frontend > Automation, filter `Otuken`.

## Packaging and artifact names

Pattern: `otuken-<semver>[+<build>]-<platform>-<arch|variant>.<ext>`, e.g. `otuken-0.6.0-windows-x64.zip`,
`otuken-0.6.0+42-android-arm64.apk`, `otuken-0.6.0-ios-unsigned.ipa`. `tools/artifact-name.sh` prints the name.

```bat
"%UE%\Engine\Build\BatchFiles\RunUAT.bat" BuildCookRun -project="%CD%\Otuken.uproject" -platform=Win64 -clientconfig=Shipping -build -cook -stage -pak -archive -archivedirectory="%CD%\dist"
```

Android needs the Android SDK/NDK set up for UE 5.9; iOS needs a Mac with Xcode 26 (or remote build over SSH).

## CI

`.github/workflows/unreal-ci.yml` runs on manual dispatch only and checks the code rules (no time
dilation in gameplay, no keys, no engine files, VERSION and CHANGELOG in step). It does **not** build the
game yet, because GitHub-hosted runners have no Unreal Engine. Options:

1. **Self-hosted Windows runner** with UE 5.9 installed: builds Windows and Android, runs the automation
   tests. Only for protected-branch pushes and `unreal-v*` tags, never for pull requests from forks (public repo).
2. **Mac runner** (self-hosted or remote build over SSH from the Windows runner) for iOS.
3. **Epic's container images** (`ghcr.io/epicgames/unreal-engine`): need every CI identity linked to an Epic
   Games account with access to the engine source on GitHub; image pulls are large.

The commented `build-windows` job in the workflow is the starting point for option 1.
