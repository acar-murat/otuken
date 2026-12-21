# Ötüken (Unity 6 rebuild): architecture

The rules of the game are in `docs/SPEC.md`. This file says where code goes, how modules talk, and the coding
rules. Several people build modules in parallel: **work only inside your module folder**, and talk to other
modules only through the contracts in `Otuken.Core`.

## 1. Targets and stack

- Unity 6000.3 LTS, URP 17.3 (Render Graph only), Input System, Netcode for GameObjects 2.14 + Unity Transport,
  glTFast 6.22, AI Navigation 2.0.17, Newtonsoft JSON, Unity Test Framework.
- Windows x64, Android (IL2CPP, arm64), iOS (IL2CPP, arm64). Landscape only.
- CI: game-ci `unity-builder@v4` / `unity-test-runner@v4` with the `unityci/editor:ubuntu-6000.3.29f1-*-4` images.

## 2. Modules and assemblies

```
Assets/Otuken/
  Runtime/
    Core/       Otuken.Core       rules, data, contracts           -> (nothing)
    Gameplay/   Otuken.Gameplay   simulation, heroes, modes        -> Core
    AI/         Otuken.AI         bot brains                       -> Core, AI Navigation
    World/      Otuken.World      maps, terrain, craters, models   -> Core, AI Navigation, glTFast, URP
    UI/         Otuken.UI         screens, HUD, input, touch       -> Core, Input System, uGUI/TextMeshPro
    Net/        Otuken.Net        NGO, LAN, lobby, voice           -> Core, Netcode, Transport, Collections
    Online/     Otuken.Online     accounts, backend, stats         -> Core, Newtonsoft.Json.dll
    Audio/      Otuken.Audio      mixer, cues, voice lines         -> Core
    Vfx/        Otuken.Vfx        effects, hit flash, shake        -> Core, URP
    Loc/        Otuken.Loc        TR/EN tables                     -> Core
    Settings/   Otuken.Settings   settings persistence and apply   -> Core, URP
    App/        Otuken.App        composition root, flow           -> every module above
  Editor/       Otuken.Editor     project setup, builds, data gen  -> Core, URP (Editor only)
  Tests/EditMode/ Otuken.Tests.EditMode                            -> Core (+ NUnit)
```

SPEC 18.3.1 names map onto these: Heroes, Abilities and Modes live in Gameplay; Maps in World; Voice in Net;
Backend in Online.

**Dependency rules**

1. A runtime module references `Otuken.Core` and packages only. **Never another module.** Only `Otuken.App`
   (and `Otuken.Editor`) may reference modules. If you need something from another module, it must be an
   interface in Core; ask for it, do not add a reference.
2. `Otuken.Core` references nothing but UnityEngine. Inside Core, `Rules/` and `Data/` are **engine-free**: no
   `using UnityEngine`, only `System`. CI greps for this. `Assets/` (ScriptableObjects) and `Contracts/` may use
   UnityEngine types (Vector3, Color, Transform).
3. Each module folder has one asmdef, `autoReferenced: false` (App: true). New sub-folders stay in the same asmdef.
4. `ModuleInfo.cs` only keeps an empty assembly compiling; delete it when the module has code.

## 3. How modules talk

- **Services registry.** `Otuken.Core.Services` is filled by App at boot: one implementation per interface
  (`Services.Register<IWorldQuery>(world)`). Modules look up interfaces with `Services.Get<T>()` /
  `TryGet<T>()`. Never `FindObjectOfType` across modules. Never register another module's interface.
- **Events.** `MatchEventHub` (one instance, registered as `IMatchEvents`) carries match notifications:
  started/ended, spawned, damaged, healed, killed, ability used, status changed, objective captured,
  announcements, FX and sound requests, craters, and **`Hit` (the single `HitEvent` for hit feedback)**.
  Gameplay raises them; UI, Audio, Vfx, Net, Online listen. Handlers never change rules state.
- **Commands.** Every unit is driven by a `PlayerCommand` per tick: the local player from `IInputSource` (UI),
  bots from `IBotController` (AI), remote humans from `INetBridge` (Net). Gameplay treats them the same.
- **Contracts and owners**

| Interface | Implemented by | Used by |
|---|---|---|
| `IUnit`, `IUnitQuery`, `IMatchView`, `IAbilityContext`, `IModeRules`, `IHeroAbilities` | Gameplay | AI, UI, Net, Audio, Vfx |
| `IReplicaTarget` (client apply), `IReplicaSource` (host capture) | Gameplay | Net |
| `IWorldQuery`, `IWorldFx`, `IModelLibrary`, `IHeroVisual` | World | Gameplay, AI, Net |
| `IBotController` | AI | Gameplay |
| `IUiBridge`, `IInputSource` | UI | App, Gameplay |
| `INetBridge`, `ILobbyService`, `IVoiceChat` | Net (also an offline implementation) | Gameplay, App, UI |
| `IAccountService`, `IStatsStore` | Online | UI, App |
| `IAudioService` | Audio | Gameplay, UI |
| `IVfxService` | Vfx | Gameplay |
| `ILocalizer` | Loc | UI, Audio |
| `ISettingsService` (`GameSettings` POCO in Core) | Settings | everyone (read) |
| `IMatchEvents` (`MatchEventHub`) | Core (instance created by App) | everyone |

Adding to a contract: add the member in Core with a doc comment, then tell the implementing module. Do not
change an existing member's meaning.

## 4. Simulation model

- **Authority.** Offline and host run the simulation; clients are replicas (SPEC 11). `INetBridge.IsAuthority`.
- **Tick.** Fixed 60 Hz (`Time.fixedDeltaTime = 1/60`, `WorldConst.SimulationHz`). Gameplay keeps a plain C#
  match simulation stepped from `FixedUpdate`; MonoBehaviours are views. Bots think every 3rd tick (20 Hz),
  staggered by unit index; target re-evaluation every 0.18–0.3 s. Snapshots host → clients 15 Hz minimum.
  Shared damage/heal-over-time pulse 0.5 s (`PulseClock`; zones fire on their first frame).
- **Rules live in Core and nowhere else.** `DamagePipeline.Apply` (SPEC 3.3, exact order), `HealRules`,
  `PoolRules`, `KillRules`, `StatusSet` (max time, last value wins), `MovementRules`, `ControlPoint`,
  `MatchRules`, `BotProfile`. Gameplay copies transforms into each unit's `Combatant` (X, Y, Z, Yaw) before
  calling them. Do not re-implement a multiplier anywhere else.
- **Determinism.** Rules use `System.MathF` and floats only, no `UnityEngine.Random`, no frame-time
  dependence: pass `dt` and `now`. Seeded randomness uses a per-match seed.

## 5. Units and conventions

- Metres, seconds, radians, kilograms. Y-up, Unity left-handed.
- **Yaw** 0 looks along +Z, positive turns clockwise from above: forward = (sin yaw, 0, cos yaw)
  (`CombatMath.Forward`). Godot yaw g converts with `CombatMath.YawFromGodot` (π/2 − g). Positions keep the
  Godot X/Z numbers (the field is mirrored north/south, which is harmless). Team 0 spawns at x = −50 facing +X.
- Field 112 × 72 m centred on the origin (`WorldConst.FieldHalfX/Z`). Capsule height 2 m, eye 1.62 m,
  headshot line 1.5 m above the feet.
- Cones: `AbilityData.Arc` is the full arc for melee, the half-angle for cones and targeted picks.
- Percentages are fractions (0.35 = 35%). Speeds m/s, rates per second.

## 6. Data

- **Baseline in code:** `HeroCatalog` (Core/Data) holds every hero number from SPEC 2 for all 12 heroes as
  `HeroSpec` = `HeroStats` + six `AbilityData` (Fire, Alt, Skill1, Skill2, Ult, Passive). Extra numbers go in
  `AbilityData.Extra` under keys from `AbilityKeys` (never inline strings).
- **Assets:** menu *Otuken > Data > Generate Missing Hero Assets* writes `Assets/Otuken/Data/Heroes/<key>.asset`
  (`HeroDefinition`, abilities as sub-assets) and `Resources/Otuken/HeroRoster.asset`. Designers tune the assets;
  *Regenerate All* overwrites them with the baseline. `HeroRoster.Load()` falls back to the catalog when no
  asset exists (fresh clone, tests).
- **Feel:** `FeelConstants` asset at `Resources/Otuken/FeelConstants` (defaults in `FeelDefaults`).
- ScriptableObjects are **read-only at run time**. Copy values into runtime state (`Combatant`, components).
- Text never lives in data: Loc keys come from `LocKeys` (`hero.<key>.title`, `ability.<key>.<slot>.name` ...).
- Network sends heroes by catalog index; keys (`"alp"`) are stable ids.

## 7. Coding rules

- C# 9, namespaces `Otuken.<Module>`; Editor code in `Otuken.EditorTools`. PascalCase for types, public
  members and public serialized fields; `_camelCase` for private fields; one ScriptableObject or MonoBehaviour
  per file, file name = class name.
- No reflection to find hero code (IL2CPP stripping): list implementations by hand.
- No `FindObjectOfType`, no static mutable state outside `Services` and explicit caches.
- No allocations per tick in the simulation (reuse lists; `IUnitQuery` methods fill caller lists).
- Never write secrets, keys, tokens or e-mail addresses into the repo. Backend keys come from untracked config.
- Comments say why, in plain English. No tool credits in code, commits or docs.
- Every rule change gets an EditMode test; tests use spec numbers.

## 8. Game feel (SPEC 4.6)

- **Feel is local and cosmetic.** Hitstop, shake, FOV kick, viewmodel kick, flashes, markers, numbers, haptics
  never change host state and never feed back into rules.
- **Never change `Time.timeScale`** (or any global time) in game code. Slow motion exists only in killcam,
  replay and the local death screen, as a local replay. Hitstop = `Animator.speed = 0` on the attacker and the
  victim's local view for `HitEvent.Hitstop` seconds. CI fails on `Time.timeScale` under `Runtime/`.
- **Confirmation split:** muzzle flash, shot sound, viewmodel kick and impact sparks on the press frame;
  marker, tick, headshot sound, hit flash, damage numbers and haptics only on the host-confirmed `HitEvent`.
- Exceptions that are simulation, not feel: coyote time (0.1 s) and the input buffer (0.12 s) run identically
  on host and clients.

### Feel constants

| Group | Values (defaults in `FeelDefaults`, tunable in `FeelConstants`) |
|---|---|
| Hit marker | life 0.3 s (kill 0.45 s), pop 1.35× over 0.08 s, restart not stack |
| Damage numbers | merge until 1 s gap, swell 1.45× over 0.12 s, life 1.4 s |
| Hit tick | at most one per 50 ms; headshot sound layered |
| Hit flash | 80 ms additive, white body, gold headshot, one overlay per character |
| Hitstop | melee/ult only: 50 ms light, 90 ms heavy, cap 120 ms (Earthshaker test 150 ms), never projectiles |
| Impact frame | 33 ms on ult impact and killing blow |
| Trauma shake | shake = trauma²; damage +0.15, explosion +0.3, enemy ult +0.6, slam within 8 m +0.2, own fire 0; decay 1.2/s; roll ≤ 1.5° |
| FOV kick | +4° dash, +6° own ult, back over 0.2 s, never past 72° + 8° |
| Viewmodel kick | z +0.06, pitch 0.1 rad per shot, decay 8/s |
| Haptics | kill 45 ms, headshot 18 ms, throttle 80 ms, body hits none |
| Simulation | coyote 0.1 s, input buffer 0.12 s (newest press wins) |

## 9. How to add a hero

1. Add a `HeroSpec` builder to `HeroCatalog` (stats, six `AbilityData`, passive kind) and add it to `Build()`.
   New extra numbers get an `AbilityKeys` constant. New passive rules: add a `PassiveKind` and its step in
   `DamagePipeline`/`HealRules`/`KillRules` exactly where SPEC puts it.
2. Extend the data tests (`Pools_AreCarvedOutOfTheKitTotal`, `Cooldowns_MatchTheSpecTable_ForAll12`) and add a
   test for any new pipeline step.
3. Gameplay: `Heroes/<Name>Abilities.cs` implementing `IHeroAbilities`, using only `IAbilityContext`; register
   it in the hand-written hero list.
4. AI: bot ability rules for the hero.
5. Loc: `hero.<key>.*` and `ability.<key>.<slot>.*` in TR and EN.
6. World: model under its `ModelKey` (or borrow one); Audio: voice lines; Vfx: effect colours.
7. Run *Otuken > Data > Generate Missing Hero Assets*; add the player-facing change to `CHANGELOG.md`.

## 10. Builds and versions

- `VERSION` holds SemVer (`0.6.0`, may carry `-alpha.N`). *Otuken > Set Up Project* (`ProjectSetup.Run`) sets
  company/product "Ötüken", bundle id `com.otuken.arena`, no Unity splash, IL2CPP arm64, landscape, Input System
  only, URP assets for PC and Mobile, the Boot scene with the app root first in the build list, and Always
  Included / Preloaded shaders for everything found by name at run time (URP Lit/Unlit/Simple Lit/Particles,
  Skybox/Procedural, glTFast's URP variants). It is idempotent and headless: every `CiBuild.Build*Ci` method runs
  it in the same editor session before building, and the tests workflow runs `CiBuild.SetupCi` before the test
  runner. Only `ProjectSettings/ProjectVersion.txt` and a minimal `ProjectSettings.asset` (Input System active,
  so a fresh editor starts with it) are committed; Unity fills in the rest with defaults and setup adjusts them.
- Android versionCode = (MAJOR×10000 + MINOR×100 + PATCH) × 1000 + build % 1000; iOS build number = CI run.
- Artifacts: `otuken-<semver>[+<build>]-<platform>-<arch|variant>.<ext>`, e.g.
  `otuken-0.6.0+42-android-arm64.apk`, `otuken-0.6.0+42-android-x86_64.apk`, `otuken-0.6.0-windows-x64.zip`,
  `otuken-0.6.0-ios-unsigned.ipa`. `+<build>` is the CI run number, left out for the release tag
  `unity-vX.Y.Z` (which must match VERSION). Logic in `Editor/BuildVersion.cs` and `.github/scripts/version.sh`.
- CI methods: `Otuken.EditorTools.CiBuild.BuildAndroidCi`, `BuildAndroidTestCi`, `BuildWindowsCi`, `BuildIosCi`,
  `BuildIosSimCi`. Workflows: `build-android.yml` (push to unity-v2), `build-windows.yml`, `build-ios.yml`
  (manual and tags), `tests.yml` (EditMode tests and code-rule greps).
