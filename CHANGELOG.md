# Changelog

All player-facing changes. Versions follow SemVer.

## Unreleased

- The Ötüken logo is back: app icons on PC, Android (adaptive, legacy and round) and iOS, a logo splash at start-up,
  the logo beside the title in the home top bar, on the loading screen, and the round mark in Settings.
- Heroes can speak their voice lines in Turkish or English (following the game language) once the recorded
  clips are added; each event has up to three takes and the caption matches the take.
- The game starts straight into the home screen and runs the whole loop: pick a hero and mode, play against bots or
  host/join a LAN room, see the end screen, and go back. First launch opens Settings on the Game tab.
- Offline pause freezes the match; LAN matches start only once every player has loaded and return everyone to the
  room afterwards.
- Players joining a LAN match in progress take over a bot's seat; projectiles and spirit wolves/shades now show up
  on joined devices.
- Settings → Account: DELETE ACCOUNT (press twice to confirm), and account errors are shown.
- Career stats record each finished match (not practice or the tutorial).
- A 2 v 2 bot match plays behind the menus at dusk, filmed by a slow orbit and chase camera; it is silent and is
  cleared away before a real match or the HEROES page.
- Hero ability effects and sounds now also play for players who joined a LAN room, not only on the host.
- Sound, effects and Turkish/English text are switched on.
- Real sound effects and music (27 recorded clips) replace the synthesised beeps, and eight heroes (Albastı, Alp,
  Asena, Erlik, Mergen, Sülmüs, Tepegöz, Umay) appear as their animated 3D models instead of capsules.

## 0.6.0 (unreleased)

The Unity 6 rebuild starts.

- New foundation: the rules of combat (damage, armour and shields, statuses, ultimate charge, kills and assists)
  rebuilt to match the original game exactly, with tests.
- All twelve heroes' numbers are in: Alp Er Tunga, Asena, Mergen, Umay, Tepegöz, Albastı, Şulmus, Erlik,
  Bozkurt, Ülgen, Şahmaran and Kara Kam.
- Builds for Android, Windows and iPhone, with clear file names that carry the version.
