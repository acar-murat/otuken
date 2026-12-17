# Changelog

Versions follow [Semantic Versioning](https://semver.org): MAJOR.MINOR.PATCH. While the major version is 0 the game is in early development and anything may change between minor versions.

## Unreleased

The Unity version catches up with the Godot version's game (0.5.0):

- Four new heroes, 12 in all (6 a side). Tengri's Host: Bozkurt, the grey wolf of Ergenekon (scout: howl marks and reveals, a dash that leaves a haste trail), and Ülgen, lord of the sky (lightning, overhealth shields, a sky-wrath ultimate). Erlik's Horde: Şahmaran, queen of serpents (poison pools, a rooting gaze, a healing lair), and Kara Kam, a black shaman (drum heals and haste, a blinding trance, a shield that makes allies untouchable). For now they borrow other heroes' models.
- The home screen opens on Bozkurt.
- No Unity splash screen at start-up.
- More realistic look: the game now renders with Unity's Universal Render Pipeline, with filmic tonemapping, light colour grading and a soft vignette. On the High preset: sunlight shafts through a light haze (volumetric light), soft bloom, and dense swaying grass blades across the steppe (on devices with compute shaders).
- Capes, cloaks, mantles, braids and wings swing as heroes move (off on Low).
- Craters throw out chunks of earth and stone.
- Five-a-side matches with the 8 heroes as real 3D models, on the Ötüken steppe with its terrain, camps and cover.
- All maps and modes from the Godot version: Kut Tree control, capture the flag, escort, team deathmatch and free-for-all.
- Each hero's full kit (weapon, two skills, ultimate) and the smarter bots.
- New menus and HUD: home screen with the hero on the Sun Dais, HEROES and STATISTICS pages, Overwatch-style health bars, takedown notices.
- Settings with key bindings, touch controls, sound sliders, Turkish and English.
- Sign in with Google or email, pick your name and avatar, and send feedback, using the same Supabase backend as the Godot version.
- An admin / test menu for permitted accounts (F9).
- LAN matches and proximity voice chat.

## 0.1.0 (2026-11-24)

First playable version.

- 4v4 matches on the Ötüken plain: hold the Kut Tree until your side's claim reaches 100%.
- Eight heroes from Turkic mythology in two sides. Tengri's Host has Alp Er Tunga, Asena, Mergen and Umay; Erlik's Horde has Tepegöz, Albastı, Şulmus and Erlik. Each hero has a weapon, a skill and an ultimate.
- Bots fill every other seat; rival strength can be Easy, Normal or Hard.
- Touch controls (two sticks plus ability buttons), with keyboard and mouse in the editor.
- Android APK and an unsigned iPhone build for Sideloadly, built in the cloud.
