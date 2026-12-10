# Ötüken

A 5v5 hero shooter drawn from Turkic mythology, for Android phones and Windows PCs. Two sides fight over the sacred Ötüken plain and the lands around it, on ground that can be blown apart. Turkish is the default language; English is built in.

| Tengri's Host | Role | Erlik's Horde |
|---|---|---|
| Alp Er Tunga | Tank | Tepegöz |
| Asena | Damage (melee) | Albastı |
| Mergen | Damage (ranged) | Şulmus |
| Umay | Support | Erlik |

Every hero has a weapon, an alternate fire, two skills, an ultimate and a passive. Their stories and how to play them are in the game and in [docs/lore](docs/lore).

## Battlefields and modes

| Battlefield | Mode | Goal |
|---|---|---|
| Ötüken | Kut Ağacı (Kut Tree) | Hold the Kut Tree until your side's control reaches 100% |
| Orhun Yazıtları (Orkhon Steles) | Tuğ Kapma (Seize the Tuğ) | Take the enemy's horse-tail standard to your own; best of three rounds |
| Ergenekon | Göç (The Exodus) | Escort the ox cart with the smith's fire to the pass in the iron mountain, or stop it |

Each map has walled camps with several exits, low walls to shoot over, tall ruins that block sight, and healing spots (kımız skins and broth cauldrons).

## Playing

- **Against bots:** pick a hero, a battlefield and the rival strength (Easy, Normal, Hard). Bots fill every other seat.
- **Player matches:** host or join a room on the same Wi-Fi network, or join by address. Rooms can have a password. Phones play with phones and PCs with PCs. Bots take any empty seats.
- **Friends and groups:** add a player as a friend from a room; your friends list shows which room they are in. A group plays on the same team.
- **Voice chat:** in a match a voice carries about 30 m and comes from where the speaker stands, so nearby enemies can hear you too; your group always hears you. Push to talk (V on PC, the mic button on phones) or open mic. Nothing is recorded.
- **Controls:**
  - Phone: left thumb moves, right thumb looks, hold fire (drag it to aim), with buttons for the abilities.
  - PC: WASD, mouse, left click fires, right click alt fire, Space jump, E and Shift skills, Q ultimate, Esc pause.
- **Settings:** your name and portrait photo (kept on your device), third or first person, look speed, volume, voice, graphics quality, damage numbers, vibration, language.

## Tech

- **Engine:** [Godot 4.7](https://godotengine.org) with the Compatibility renderer (OpenGL ES 3), so it runs on low-end phones.
- **Physics:** Jolt.
- **Ground:** destructible voxel terrain from [Voxel Tools](https://github.com/Zylann/godot_voxel); explosions leave craters that bots path around (Recast navigation, rebaked in the background).
- **Scenery:** [Terrain3D](https://github.com/TokisanGames/Terrain3D) for the land beyond the field.
- **Effects:** [Effekseer](https://effekseer.github.io), with Godot particles as a fallback.
- **Networking:** host-authoritative ENet over UDP, with room discovery on the local network.
- **Code:** the maps, props, HUD and menus are built in GDScript at start-up. Hero models, animations, textures and sounds are files under `assets/`.

## Building

You need [Godot 4.7.2](https://godotengine.org/download) and Git Bash (Windows) or a Unix shell.

1. Fetch the add-ons. They are pinned and SHA-256-checked, not stored in the repository:
   ```
   tools/fetch_addons.sh
   ```
2. Open the project in Godot, or build from the command line.
   - Android: `tools/android.sh` builds the APK, and if a phone is connected by USB it installs and starts it. It needs the Android SDK and Godot's Android export templates.
   - Windows: `tools/windows.sh` builds `Builds/Windows/Otuken-<version>/Otuken.exe` and a zip to share. Add `--run` to start it.

## Versions

Versions follow [Semantic Versioning](https://semver.org). The current version is in [VERSION](VERSION) and [CHANGELOG.md](CHANGELOG.md) lists what changed.

**Downloads:** every release is on the [Releases page](https://github.com/acar-murat/otuken/releases), with a tag `vX.Y.Z`, the Android APK, the Windows zip and SHA-256 checksums.

**Making a release:**
1. `tools/version.sh bump patch` (fixes), `minor` (new features) or `major`. It copies the version into the project and export settings; Android's version code is `MAJOR×10000 + MINOR×100 + PATCH`.
2. Add a `## X.Y.Z (date)` section at the top of `CHANGELOG.md`, and commit.
3. `tools/release.sh --dry-run` builds both platforms and shows the release notes. `tools/release.sh` then tags `vX.Y.Z`, pushes the branch and the tag, and publishes the release with the builds attached.

**Coming next:**
- larger maze-like maps;
- tabbed settings with resolution, frame-rate limit and shadow options;
- an Overwatch-style PC HUD and a re-laid-out phone HUD;
- iPhone builds.

## License

**Proprietary, all rights reserved.** The code is public for viewing only. Using, copying, modifying or distributing it requires a paid written license from the author. See [LICENSE](LICENSE). The Barlow fonts are under the SIL Open Font License ([assets/fonts/OFL.txt](assets/fonts/OFL.txt)); the add-ons keep their own licenses.
