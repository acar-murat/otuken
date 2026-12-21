# Otuken.Audio

Implements `IAudioService` (`AudioService`, SPEC 14). Cosmetic only.

- Wiring (App): `var a = AudioService.Create(); a.Bind(hub); Services.Register<IAudioService>(a); a.SetMusic("menu");`
  It reads `ISettingsService` itself on Start (group volumes) and `ILocalizer` for the line language.
- Volume groups without a mixer: Master, Music, Sfx, Lines, Voice, Ambience (`SetVolume`). Settings already drives the
  engine master and background mute, so the group Master starts at 1.
- Pools: 12 × 2D, 14 × 3D effects, 14 × 3D footsteps, 1 + 6 voice-line sources. Clips from
  `Resources/Audio/<file>`; a missing file falls back to the 14.2 synth recipe (exponential sweep, (1−t)² envelope).
- Hit feedback only from `IMatchEvents.Hit` (host-confirmed): tick (50 ms throttle), headshot layer, hit/arrowhit,
  kill; `hurt` when you are hit; `heal` for ≥ 15 HP (1.5 s gap). Over-time pulses are quiet.
- Footsteps: class from the hero's `Gait` (hover = silent), one step per half stride walked, surface from ground vs
  base height (crater = dirt), 5 seeded variants never repeated, self −10 / ally −7 / enemy 0 dB.
- Voice lines (`VoiceLineRules`): chances, 4 s cooldown per speaker, ult 2D +3 dB (enemies hear `ult_enemy`), others
  3D within 22 m, own lines 2D; `SubtitleShown(hero, "voice.<hero>.<event>")`. No recordings exist: captions only
  until `Resources/Audio/lines/<hero>/<event>_<tr|en>_<1..4>` files are added.
- Godot sounds (27 CC0 Freesound .ogg, ~2 MB) are committed in `Assets/Otuken/Resources/Audio`, named as the
  `File` column of `SoundTable` (credits in `THIRD_PARTY.md`). `AudioImportSettings` (an asset postprocessor)
  sets their import settings on every import, since no .meta files are committed: music and wind stream, effects
  decompress on load in mono. To refresh them from the Godot game: menu *Otuken > Import Godot Audio*, or batch
  `-executeMethod Otuken.EditorTools.GodotAudioImporter.ImportFromEnvironment` with `OTUKEN_GODOT_AUDIO`.
