# Otuken.App

Composition root and flow. The only runtime assembly that references other modules.

- `Bootstrap` creates the `AppRoot` after the first scene loads unless one exists (the Boot scene from
  *Otuken > Set Up Project* carries one). `OTUKEN_NO_BOOT=1` skips it.
- `AppRoot` registers one implementation per contract: Settings (`SettingsHost`), `MatchEventHub`, `BotController`,
  `ModelLibrary`, `NetService` (bridge in every role, lobby, voice), `OnlineRunner` (account, stats), `UiRoot`
  (registers `IUiBridge`/`IInputSource` itself); per match `WorldService` (`IWorldQuery`, `IWorldFx`) and
  Gameplay's `MatchRunner` (match view, replicas, mode rules).
- Flow (`AppFlow`, engine-free): home → play page → offline match / LAN room → loading → playing → end screen →
  back. The host holds the runner until `NetService.ReadyToSimulate`, calls `ReturnToLobby()` after the end screen.
  Offline pause holds the runner while `UiRoot.SimulationPaused`; global time is never changed.
- `LaunchOptions`: `OTUKEN_AUTOPLAY`, `OTUKEN_MAP`, `OTUKEN_HERO`, `OTUKEN_DIFFICULTY`, `OTUKEN_PRACTICE`,
  `OTUKEN_QUIT_AFTER_MATCH`, `OTUKEN_NO_BOOT`, also as `-otuken_<name>=value`.
- `OptionalModules`: partial-method hooks for Audio, Vfx and Loc, implemented in `Installers/ModuleInstallers.cs`
  (`Localizer.FromResources` + settings, `AudioService`/`VfxService.Create` bound to the hub).
- `MenuDemo` (+ `MenuDemoLogic`: `MenuDemoConfig`, `DemoCamera`): the 2 v 2 bot match behind HOME/PLAY/STATS
  (SPEC 7.1.3) at dusk, sim at 30 Hz, events on a private hub (no HUD, sound, effects, stats or network), torn
  down completely before a real match or the HEROES page and rebuilt on the next map when back.
- `Tests/`: flow, switches, boot composition with fakes, 10 bots for 600 ticks headless on a real map, and the real
  `MatchSim` (10 bots, 600 ticks, join in progress) tagged `Category("Engine")` for the Unity Test Runner.

New UI text keys used by App: `net_in_room`, `hero_taken`, `hero_change_host_only`; by the account row:
`acc_delete`, `acc_delete_confirm`, `acc_deleted`, `acc_offline`.
