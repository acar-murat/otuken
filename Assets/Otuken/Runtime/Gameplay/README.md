# Otuken.Gameplay

Match simulation on the authority, replica mode on clients. References Core only.

- `Sim/` — `MatchRunner` (scene entry, 60 Hz FixedUpdate, registers the contracts), `MatchSim` (IMatchView, IUnitQuery,
  IReplicaSource, IReplicaTarget; partials for combat, entities and replication), `Unit` (IUnit, CharacterController
  movement, dash, input buffer), `AbilityContext` (IAbilityContext for hero code).
- `Heroes/` — one `<Hero>Abilities` class per hero (IHeroAbilities), shared `Moves`, hand-written `HeroRegistry`.
- `Modes/` — Control, CTF, Escort, Deathmatch, FFA (IModeRules).
- `Logic/` — engine-free state machines tested in EditMode: `InputBuffer`, `CameraFeel`, `KitField`, `CtfRules`,
  `EscortCart`, `KillRace`, `SimMath`.
- `View/CameraRig` — local camera, trauma shake, FOV and viewmodel kick. Cosmetic only; never touches time.

Rules (damage, healing, statuses, kills) are Core's; Gameplay copies transforms into each `Combatant` and calls them.
