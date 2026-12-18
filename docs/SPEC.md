# One spec rebuilds Ötüken in two engines

The Godot branch of Ötüken (version 0.5.0, commit `b557cbd`, 2026-12-15) is a complete, data-driven 5v5 hero shooter. It has 8 heroes on 4 shared kits, a 112 × 72 m procedural steppe field with craters that dig into the ground, 5 modes on 3 physical maps, LAN play with a listen server for 10 players, custom proximity voice, Supabase accounts, and a TR/EN interface drawn by hand. Every rule in it is a constant that can be copied. That is why both rebuilds can share one spec. This document is that spec. It lists, as numbered and testable items, every number, rule, screen, hero, map, mode, asset and system, plus the 4 heroes (Bozkurt, Ülgen, Şahmaran, Kara Kam) that exist only in the Unity branch, for **12 heroes**. The recommended architecture differs by engine. **Unreal 5.9** gets a C++ project with GAS for abilities, a hand-written status component and damage function so Godot's exact rules survive, Character Movement prediction, a chunked runtime height-mesh for craters, and the mobile forward renderer on phones. **Unity 6000.3 LTS URP** gets ScriptableObject data, Netcode for GameObjects in host mode, a 257² runtime-edited Terrain, UI Toolkit with Painter2D for the HUD, and Render Graph-only renderer features. The ports must not copy Godot's flaws. Section 19 lists 65 bugs, doc mismatches and gaps to fix. They include several security and store problems: a client key committed to the public repo, plain-text room passwords, no Sign in with Apple, and account deletion only by GitHub issue. They also include gameplay faults, such as a replacement bot that aims perfectly and projectile radii that are never used. A "Feel constants" table (4.6) pins every game-feel number and rules that those effects stay local and cosmetic, never touching global time. One open point affects planning: research found UE 5.8 announced as the last major UE5 release, while December 2026 coverage already names a "UE 5.9 EULA". Nothing in this spec depends on a 5.9-only feature, so the Unreal team can start on 5.8 and move up.

Source keys used in citations: **G:** = the Godot repo `otuken-godot` at commit `b557cbd` (paths relative to its root). **U:** = the Unity branch at `C:/Users/acar-/Projects/otuken` (commit `a31a7d0` and later). Web sources are linked inline.

---

## 1 Overview: one field, twelve heroes, five modes

### 1.1 Identity
1.1.1 Ötüken is an original 5v5 hero shooter built on Turkic mythology: the Sky (Tengri's Host, team 0, turquoise) against the Below (Erlik's Horde, team 1, red) (G: `scripts/data.gd`, `docs/lore/heroes.md`).
1.1.2 Team names: EN "Tengri's Host" / "Erlik's Horde"; TR "Tengri'nin Ordusu" / "Erlik'in Ordası". Taglines: EN "Heroes of the Blue Sky" / "Spirits of the underworld"; TR "Gök kubbenin kahramanları" / "Yeraltının ruhları" (G: `scripts/data.gd`).
1.1.3 Side is lore and menu grouping only. **Any hero may play on either team; within one team every hero is different** (G: `scripts/match.gd:110,149-155`).
1.1.4 Turkish is the primary language and the default; English is a full second language (G: `scripts/loc.gd:9`).
1.1.5 Tone: mythic-heroic and folkloric, source-grounded. Every ability is tied to a story moment. Anything not in the sources is marked as design (G: `docs/lore/heroes.md`).

### 1.2 Baseline being rebuilt
1.2.1 Godot baseline: version 0.5.0, Godot 4.7.2, GL Compatibility renderer, GDScript, Jolt physics at 60 ticks/s with at most 4 steps per frame (G: `project.godot:16,36-43`).
1.2.2 Heroes 1–8 follow the Godot code. Heroes 9–12 (Bozkurt, Ülgen, Şahmaran, Kara Kam) follow the Unity branch and are marked **[U]**. Where the Unity branch has drifted from Godot on shared rules, the Godot value wins (section 19.9).
1.2.3 `project.godot` still calls the game a "4v4 hero brawler". The game is **5v5** (`Match.TEAM_SIZE = 5`) (G: `project.godot:13`, `scripts/match.gd:23`).

### 1.3 Conventions every item uses
1.3.1 Units are metres, seconds and radians unless stated. Simulation runs at a **fixed 60 Hz** in both ports, so every per-tick rule below holds.
1.3.2 `M = 1.85` is the world-scale factor from the first prototype. All "×M" values below are already worked out (G: `scripts/data.gd:5`).
1.3.3 Godot axes: +Y up; grid row 0 is at z = −35 ("north" = −z); yaw 0 runs along +x, 90° along +z (G: `scripts/world.gd:368`).
1.3.4 **Unreal**: Z up, centimetres. Multiply every distance and speed by 100. Map Godot (x, y, z) to UE (X = x, Y = z, Z = y) and keep one horizontal mirror consistent everywhere, including grids, spawns and yaw.
1.3.5 **Unity**: Y up, metres, left-handed. Map Godot (x, y, z) to Unity (x, y, z) with z mirrored, or mirror x. Pick one and apply it to grids, spawns, yaw and the noise sampler.
1.3.6 Tags: **[U]** = from the Unity branch. **[FIX]** = a deliberate change from Godot behaviour (section 19). **[DECIDE]** = an open design choice the team must settle before building.

### 1.4 Targets
1.4.1 Unreal port: UE 5.9 (or 5.8 if 5.9 is not available at project start). Targets Windows x64, Android arm64 and iOS arm64. Epic announced 5.8 on 17 June 2026 as the last major UE5 release, with UE6 Early Access "early 2027-ish" ([UE 5.8 forum](https://forums.unrealengine.com/t/2729274); [DSOGaming](https://www.dsogaming.com/news/unreal-engine-5-8-released-fully-detailed/)). December 2026 coverage refers to "the new Unreal Engine 5.9 EULA" ([GamingOnLinux](https://www.gamingonlinux.com/2026/12/epic-games-get-more-generous-with-the-new-unreal-engine-5-9-eula/)). 5.9 availability is therefore unverified, and the spec uses no 5.9-only feature.
1.4.2 Unity port: a clean rebuild on Unity 6000.3 LTS with URP. Targets Windows x64, Android arm64 and iOS arm64. 6.3 LTS shipped in December 2025 ([Unity](https://docs.unity.com/en-us/engine/current/manual/whats-new/unity63)). It is not the newest stream: docs list versions up to 7000.0, and 6.7 LTS reportedly shipped around 9 December 2026 ([Unity docs](https://docs.unity.com/en-us/engine/6000.3/manual/uitoolkits/ui-system-compare)).
1.4.3 Both ports are clean rebuilds, not line-by-line translations. The Godot code is the rulebook. Engine frameworks replace its plumbing.

### 1.5 Public-repo rules (apply to every section)
1.5.1 The GitHub repository is public. **No secrets, keys, tokens or e-mail addresses** may be committed on any branch. Backend URLs and keys are injected at build time from CI secrets (section 13.1) **[FIX]**.
1.5.2 The Unreal branch **never contains engine source** (use launcher or installed engine builds) and **never contains Fab or Megascans files**, raw or imported. The Fab Standard Licence forbids redistributing raw assets ([Digital Production](https://digitalproduction.com/2026/11/13/quixel-megascans-free-again)), and imported `.uasset` files in a public repo can be extracted. Fab-sourced content lives in a private content repository that CI mounts at build time (section 17.6).
1.5.3 The same private-content rule applies to Mixamo raw files and any other asset whose licence bans redistribution, on both branches ([Adobe community FAQ](https://community.adobe.com/t5/mixamo-discussions/mixamo-faq-licensing-royalties-ownership-eula-and-tos/td-p/13234775)).
1.5.4 The code is proprietary ("all rights reserved, public for viewing only"). Fonts are SIL OFL (G: `README.md:75-76`).

---

## 2 Heroes: twelve kits on four chassis

### 2.1 Shared slot model
2.1.1 Every hero has six slots: **fire** (LMB), **alt** (RMB), **skill** (E), **skill2** (Shift), **ult** (Q) and a **passive** (G: `scripts/abilities_data.gd:7`).
2.1.2 Every attack is a melee arc check or a simulated projectile. There is **no hitscan, ammo, reload, spread or damage falloff**. `fire_cd` is the only rate limit (G: `scripts/match.gd:832-864`).
2.1.3 Cooldown timers at match start: alt 0, skill 2.0 s, skill2 1.0 s. **Cooldowns are not reset on respawn** (G: `scripts/unit.gd:63-66`).
2.1.4 An ability that finds no valid target returns false. **No cooldown starts**, and the ability can be retried after 0.4 s (G: `scripts/match.gd:871-886`).
2.1.5 Ultimates have no cooldown. They need ult charge ≥ 100 and `can_act()`. Using one sets charge to 0 (G: `scripts/match.gd:888-901`).
2.1.6 A hero's effective kit = base kit (2.2) + per-hero overrides (2.3). The kit field `skill_cd` is unused. Real cooldowns are in 2.5 (G: `scripts/abilities_data.gd:18-27`).

### 2.2 Base kits

| Kit | Role | Total HP | Move speed | Capsule radius | Fire cd | Damage | Range / reach | Melee arc (full) | Projectile speed | Proj. radius | Heal aura |
|---|---|---|---|---|---|---|---|---|---|---|---|
| TANK | Tank | 525 | 2.775 m/s | 0.592 | 0.55 | 42 | 1.295 | 1.7 rad | melee | – | 0 |
| WOLF | Damage | 262 | 3.885 | 0.4625 | 0.28 | 22 | 0.925 | 1.4 rad | melee | – | 0 |
| ARCHER | Damage | 225 | 3.2375 | 0.444 | 0.42 | 30 | 11.84 | – | 17.575 | 0.148 | 0 |
| HEALER | Support | 250 | 3.367 | 0.444 | 0.30 | 15 | 7.955 | – | 13.32 | 0.185 | 13 HP/s |

Sources: G: `scripts/data.gd:19-40`; U: `HeroDb.cs:82-104`.

2.2.1 Healer aura radius is 1.7M = **3.145 m**. The aura source heals itself at half rate (G: `scripts/match.gd:356-359`).
2.2.2 Bot difficulty multiplies all bot damage by `dmg_mul` (section 5.1). Every number in section 2 is before that multiplier.

### 2.3 Per-hero overrides
2.3.1 Tepegöz: HP 700, damage 48, fire cd 0.65, reach 0.8M = 1.48, arc 1.9 (G: `scripts/abilities_data.gd:13`).
2.3.2 Albastı: damage 24, fire cd 0.26 (G: `scripts/abilities_data.gd:14`).
2.3.3 Erlik: aura 0, projectile speed 8M = 14.8 (G: `scripts/abilities_data.gd:15`).
2.3.4 **[U]** Bozkurt: damage 21, speed × 1.05 = **4.079 m/s** (U: `Heroes/Bozkurt.cs:85-91`).
2.3.5 **[U]** Ülgen: damage 26, projectile speed × 1.15 = **20.211 m/s** (U: `Heroes/Ulgen.cs:63-67`).
2.3.6 **[U]** Şahmaran: HP 240, damage 24 (U: `Heroes/Sahmaran.cs:54-58`).
2.3.7 **[U]** Kara Kam: HP 260, aura 10 HP/s (U: `Heroes/Kam.cs:62-66`).

### 2.4 Health pools
2.4.1 Armour and shield are carved out of the kit total: `max_health = total − armour − shield` (G: `scripts/unit.gd:57-59,132-135`).

| # | Hero (key) | Side | Kit | Health | Armour | Shield | Total |
|---|---|---|---|---|---|---|---|
| 1 | Alp Er Tunga (`alp`) | 0 | Tank | 375 | 150 | 0 | 525 |
| 2 | Asena (`asena`) | 0 | Wolf | 262 | 0 | 0 | 262 |
| 3 | Mergen (`mergen`) | 0 | Archer | 225 | 0 | 0 | 225 |
| 4 | Umay (`umay`) | 0 | Healer | 175 | 0 | 75 | 250 |
| 5 | Tepegöz (`tepegoz`) | 1 | Tank | 500 | 200 | 0 | 700 |
| 6 | Albastı (`albasti`) | 1 | Wolf | 212 | 0 | 50 | 262 |
| 7 | Şulmus (`sulmus`) | 1 | Archer | 150 | 0 | 75 | 225 |
| 8 | Erlik (`erlik`) | 1 | Healer | 175 | 75 | 0 | 250 |
| 9 | Bozkurt (`bozkurt`) [U] | 0 | Wolf | 262 | 0 | 0 | 262 |
| 10 | Ülgen (`ulgen`) [U] | 0 | Archer | 225 | 0 | 0 | 225 |
| 11 | Şahmaran (`sahmaran`) [U] | 1 | Archer | 240 | 0 | 0 | 240 |
| 12 | Kara Kam (`kam`) [U] | 1 | Healer | 260 | 0 | 0 | 260 |

Sources: G: `scripts/unit.gd`; U: `HeroDb.cs:187-201` (the 4 Unity heroes have no pools).

### 2.5 Cooldowns (seconds)

| Hero | alt | skill (E) | skill2 (Shift) |
|---|---|---|---|
| Alp | 4 | 9 | 8 |
| Asena | 1.2 | 10 | 7 |
| Mergen | 10 | 9 | 8 |
| Umay | 8 | 10 | 9 |
| Tepegöz | 5 | 12 | 11 |
| Albastı | 5 | 10 | 12 |
| Şulmus | 7 | 9 | 9 |
| Erlik | 4 | 14 | 12 |
| Bozkurt [U] | 8 | 9 | 12 |
| Ülgen [U] | 6 | 12 | 9 |
| Şahmaran [U] | 8 | 12 | 14 |
| Kara Kam [U] | 9 | 10 | 12 |

Sources: G: `scripts/abilities_data.gd:18-27`; U: `Heroes/*.cs` `Cooldowns`.

### 2.6 Hero kits, slot by slot
Projectile calls use `shoot(unit, dir, damage, speed, max_range, radius, kind, pierce, ghost)` (section 3.1). "Cone" values are half-angles unless stated. "Pick" means the target nearest the aim line within range and cone, with line of sight.

**2.6.1 Alp Er Tunga — Tank, side 0, "King of the Saka"**
2.6.1.1 Pools: 525 HP = 375 health + 150 armour.
2.6.1.2 Fire, Khagan's Blade: melee sweep, 42 damage, cd 0.55, reach 1.295 m + radii, full arc 1.7 rad. Hits **every** foe in the arc (G: `scripts/match.gd:832-850`).
2.6.1.3 Alt, Short Axe (cd 4): projectile along `normalize(aim + (0, 0.1, 0))`, 50 damage, speed 21, range 32, radius 0.22, kind `axe`, gravity 9 (G: `scripts/abilities.gd:89-90`).
2.6.1.4 Skill, Felt Shield (cd 9): `shield_t = 3 s`. Frontal damage × 0.15 (blocks 85%). His move speed × 0.6 while it is up (G: `scripts/abilities.gd:135-136`, `scripts/match.gd:434-435,539-540`).
2.6.1.5 Skill2, Tiger's Leap (cd 8): dash along facing at 14 m/s for 0.9 s with a 7.5 m/s jump impulse. It ends early when `dash_t < 0.7` (after 0.2 s) and he is on the floor. On landing, foes within 2.8 m take 40 damage and are stunned 0.8 s (max with any existing stun). **No damage during flight** (G: `scripts/abilities.gd:206-208,303-318`).
2.6.1.6 Ult, Lament of the Brave: Alp gets `lament_src` for 8 s. Allies within 12 m, himself included, get `lament` (+25% damage dealt) for 8 s and overhealth raised to at least 75. If Alp dies while `lament_src` is active, every ally with `lament` gets `lament2` (+50%) for the rest of their lament time (G: `scripts/abilities.gd:329-336`, `scripts/match.gd:524-527,602-606`).
2.6.1.7 Passive, Brave Man: −25% damage from the front. Front = damage origin within 1.25 rad of his facing. It stacks multiplicatively with Felt Shield (0.75 × 0.15 = **0.1125**) (G: `scripts/match.gd:536-540`).

**2.6.2 Asena — Damage (melee), side 0, "The Gray She-Wolf"**
2.6.2.1 Pools: 262 health.
2.6.2.2 Fire, Fangs of Ergenekon: melee 22, cd 0.28, reach 0.925, arc 1.4.
2.6.2.3 Alt, Sling (cd 1.2): 20 damage, speed 34, range 26, radius 0.1, kind `stone`, gravity 3 (G: `scripts/abilities.gd:91-92`).
2.6.2.4 Skill, Sirius (cd 10): foes within 12 m and within a 0.55 rad half-angle of her facing (or touching her), with line of sight, get `blind` 2 s and `reveal` 4 s (G: `scripts/abilities.gd:61-68,140-148`).
2.6.2.5 Skill2, The Way Out (cd 7): dash at 20 m/s for 0.26 s (5.2 m). Each foe touched (`distance < u.r + e.r + 0.3`) takes 45 damage once. She gets 0.2 s invulnerability. Every 0.07 s she drops a `trail` zone (radius 1.4, life 5 s) that gives allies `haste` 0.35 for 1.2 s (G: `scripts/abilities.gd:210-213,284-299,487-489`).
2.6.2.6 Ult, Leader of the Pack: spawns 3 spirit wolves for 7 s, 0.6 m ahead at angle offsets −0.7, 0 and +0.7 rad. Allies within 15 m get `haste` 0.3 for 8 s and `sight` for 8 s (G: `scripts/abilities.gd:337-345`). Wolf rules are in 3.10.
2.6.2.7 Passive, Sole Survivor: when a living ally within 12 m (not Asena) takes a hit that would kill them, their health is set to 1 and they get 0.5 s invulnerability. **Once per Asena life**; the flag resets on her respawn or revive (G: `scripts/match.gd:547-554,588-594,1187`).

**2.6.3 Mergen — Damage (ranged), side 0, "God of the Hunt"**
2.6.3.1 Pools: 225 health.
2.6.3.2 Fire, Bow of the Seventh Sky: kind `arrow`, cd 0.42, speed 17.575, range 11.84, radius 0.148, no gravity. Damage = `lerp(30, 60, clamp((time_since_fire − 0.4) / 1.0, 0, 1))`, so full damage comes after 1.4 s without firing. If pitch < −0.05 (aiming down), arrow speed × 1.25 (G: `scripts/match.gd:856-861`).
2.6.3.3 Alt, Hunter's Snare (cd 10): lobbed (`aim + 0.2` up), speed 15, range 24, radius 0.12, kind `snare`, gravity 14. It lands as a `snare` zone: radius 1.3, life 20 s, **at most 2 per Mergen** (a third expires the oldest). The first foe on the floor inside is rooted 1.5 s and their dash is cancelled, and the snare is used up (G: `scripts/abilities.gd:93-94,407-415,490-500`).
2.6.3.4 Skill, Judgment (cd 9): pick a foe within 35 m and a 0.2 rad cone (0.4 for bots), with line of sight. Apply `mark` 6 s (+25% damage taken from everyone). No target = fail, no cooldown (G: `scripts/abilities.gd:25-41,149-153`).
2.6.3.5 Skill2, White Horse (cd 8): dash at speed × 2.9 = **9.39 m/s** for 0.8 s (≈7.5 m), along current velocity if faster than 0.5 m/s, otherwise along facing. The move stick (or facing) steers it every frame (G: `scripts/abilities.gd:214-216,279-283`).
2.6.3.6 Ult, Arrow of Tengri: kind `tengri`, 170 damage, speed 28, range 54, radius 0.26. It **pierces units** and is a **ghost** (terrain does not stop it). Homing: it steers toward the foe within 30 m whose bearing is within 0.6 rad of its velocity, lerping velocity toward that foe by `dt × 3` each frame. Trench: while within 3 m of the ground and inside the field minus 1 m, it digs a 1.1 m crater every 2.2 m of flight (G: `scripts/abilities.gd:346-348`, `scripts/match.gd:32-34,1108-1141`).
2.6.3.7 Passive, Seventh Floor: +20% damage when Mergen stands more than 1.0 m higher than the target (y difference). Applies to all his damage (G: `scripts/match.gd:532-533`). Text fix in 19.4.3.

**2.6.4 Umay — Support, side 0, "Mother of the Hearth"**
2.6.4.1 Pools: 250 HP = 175 health + 75 shield.
2.6.4.2 Fire, Tresses of Light: kind `light`, 15 damage, cd 0.3, speed 13.32, range 7.955, radius 0.185. It only skips Umay herself. **An ally it hits is healed 20 and the bolt stops** (G: `scripts/match.gd:863,1063-1085`).
2.6.4.3 Alt, Mother's Blessing (cd 8): heals 90 to every ally within 4.4 m, Umay included (G: `scripts/abilities.gd:95-98`).
2.6.4.4 Skill, Cradle String (cd 10): target = ally nearest her aim within 18 m and a 0.5 rad cone; else the most-hurt other ally (health fraction < 0.98) within 15 m with line of sight; else fail. Effect: `tether` for 5 s, healing 12.5 every 0.5 s (25 HP/s, up to ≈125). If the ally is more than 5 m away they get `pulled` (+6 m/s toward Umay). The tether breaks if the ally dies or goes beyond 18 m (G: `scripts/abilities.gd:157-170,583-594`, `scripts/match.gd:412-414`).
2.6.4.5 Skill2, Od Ana's Spark (cd 9): lobbed ember (`aim + 0.18`), speed 16, range 24, radius 0.15, gravity 14. It creates an `ember` zone (radius 3, life 4 s). Foes inside get `noheal` (refreshed to 0.6 s) and take 6 damage every 0.5 s (12 DPS, quiet, up to ≈48) (G: `scripts/abilities.gd:219-220,416-420,474-478`).
2.6.4.6 Ult, Return of the Soul: dead allies whose death position is within 15 m revive there with full armour and shields, 50% health, 50 overhealth and 2 s invulnerability; their respawn timer is cleared. Living allies within 6 m, Umay included, have health set to max (health pool only) and invulnerability raised to at least 2 s (G: `scripts/abilities.gd:349-358`, `scripts/match.gd:643-658`).
2.6.4.7 Passive, She Is Near: 13 HP/s to allies within 3.145 m; Umay herself gets 6.5 HP/s (G: `scripts/match.gd:356-359`).

**2.6.5 Tepegöz — Tank, side 1, "The One-Eyed Giant"**
2.6.5.1 Pools: 700 HP = 500 health + 200 armour.
2.6.5.2 Fire, Shepherd's Club: melee 48, cd 0.65, reach 1.48, arc 1.9.
2.6.5.3 Alt, Stamp (cd 5): foes within 6 m and a 0.7 rad half-angle, with line of sight, take 35 damage and `slow` 0.4 for 2 s (G: `scripts/abilities.gd:101-110`).
2.6.5.4 Skill, The Peri's Ring (cd 12): `ring` for 5 s. **Only headshots damage him** (×3 on him). Damage over time and body hits do nothing (G: `scripts/abilities.gd:171-172`, `scripts/match.gd:516-520`).
2.6.5.5 Skill2, Toll of Sheep (cd 11): grab the foe nearest his aim within 3.8 m and a 0.9 rad cone. The victim is `swallowed` for 2 s: untouchable, invisible, no collision, carried at the giant's position + 0.6 m. They take 15 **pure** damage every 0.5 s (≈60). Spit-out: the victim lands 2.2 m in front with velocity 6 m/s forward and 4 m/s up, and is stunned 0.4 s. If Tepegöz dies the swallow ends at once (G: `scripts/abilities.gd:221-233,553-560,599-609`, `scripts/match.gd:608-609`).
2.6.5.6 Ult, Earthshaker: digs a crater of flat radius 3 (`SLAM_CRATER`) under him. Foes within 2.5M = **4.625 m** are stunned 1.6 s (**set**, not max-ed), launched 6 m/s up, pushed 0.8M = 1.48 m outward, and take 70 damage (G: `scripts/abilities.gd:361-373`).
2.6.5.7 Passive, Giant: 700 total HP; headshots on him are × 3 instead of × 1.5 (G: `scripts/match.gd:24-25,522-523`).

**2.6.6 Albastı — Damage (melee), side 1, "The Red Night Spirit"**
2.6.6.1 Pools: 262 HP = 212 health + 50 shield.
2.6.6.2 Fire, Night Claws: melee 24, cd 0.26, reach 0.925, arc 1.4.
2.6.6.3 Alt, Lung Thief (cd 5): lunge along facing at 17 m/s for 0.2 s (3.4 m). Each foe touched takes 35, and she heals 35 per foe hit (nominal amount) (G: `scripts/abilities.gd:111-112,298-302`).
2.6.6.4 Skill, Ride the Chest (cd 10): pick a foe within 9 m and a 0.5 rad cone (0.8 for bots); fail if that foe is already `pinned`. Albastı gets `riding` 2.5 s and becomes a non-sunk ghost (invisible, no collision); the target gets `pinned` 2.5 s (cannot act, × 0.5 speed). Damage: 12.5 every 0.5 s (≈62.5). The ride ends early if the target dies or becomes untouchable. At the end she is thrown back at 4 m/s with 5 m/s up (G: `scripts/abilities.gd:175-183,561-574,610-616`). Hit-test fix in 19.4.6.
2.6.6.5 Skill2, Shapeshift (cd 12): take a random enemy hero's shape (an enemy unit with a different hero key; fail if none). `disguise` 6 s plus `haste` 0.2 for 6 s. Fire, alt, skill or ult breaks the disguise; skill2 does not (G: `scripts/abilities.gd:234-243`, `scripts/match.gd:831,878-879`).
2.6.6.6 Ult, Nightmare: every foe within 16 m (no line of sight needed) gets `nightmare` 6 s: they deal × 0.7 damage, bots see only 6 m, players see enemy markers only within 8 m (G: `scripts/abilities.gd:374-378`).
2.6.6.7 Passive, Guilt: × 1.3 damage against a unit whose `guilty[her team]` time is still in the future. **Any kill** sets the killer's `guilty[victim team] = now + 12 s` (G: `scripts/match.gd:534-535,628`).
2.6.6.8 Gait: she hovers (no footsteps). While disguised she uses the imitated hero's gait (G: `scripts/unit.gd:19,418`).

**2.6.7 Şulmus — Damage (ranged), side 1, "Erlik's Tempters"**
2.6.7.1 Pools: 225 HP = 150 health + 75 shield.
2.6.7.2 Fire, Curse Bolts: kind `curse`, 30 damage, cd 0.42, speed 17.575, range 11.84, radius 0.148 (G: `scripts/match.gd:862`).
2.6.7.3 Alt, Hex Fan (cd 7): 5 bolts at yaw offsets −0.24, −0.12, 0, +0.12, +0.24 rad; each 28 damage, speed 18.5, range 11, radius 0.15 (G: `scripts/abilities.gd:114-116`).
2.6.7.4 Skill, Lead Astray (cd 9): kind `astray`, 20 damage, speed 24, range 22, radius 0.14. A unit hit gets `astray` 2.5 s (G: `scripts/abilities.gd:184-185,425-428`).
2.6.7.5 Skill2, Up From Below (cd 9): steerable dash at 2 × speed = **6.475 m/s** for 1.5 s (≈9.7 m). `under` 1.5 s: untouchable, sunk ghost, no actions (G: `scripts/abilities.gd:245-251`).
2.6.7.6 Ult, Black Comet: aim point = a bot's current target position; for a player, the first world hit of a 45 m ray along the aim; otherwise 20 m ahead on the ground plane; clamped to the field. The comet falls for 1.2 s, digs a flat-radius-3 crater, and foes within 4.5 m take `130 × (1 − 0.6 × d / 4.5)` (130 at the centre, 52 at the edge) and get 5 m/s upward velocity (G: `scripts/abilities.gd:380-396,518-533`).
2.6.7.7 Passive, Tempter: each damaging hit she lands removes 3 ult charge from the target (floored at 0) (G: `scripts/match.gd:560-561`).

**2.6.8 Erlik — Support, side 1, "Lord of Tamag"**
2.6.8.1 Pools: 250 HP = 175 health + 75 armour.
2.6.8.2 Fire, Tamu Fire: kind `tamu`, 15 damage, cd 0.3, speed 14.8, range 7.955, radius 0.185. A unit hit gets `burn` **3 s** (2.5 every 0.5 s, ≈15). On impact (unit, ground or end of range), allies within 2.5 m of the impact point, Erlik included, are healed 12 (G: `scripts/match.gd:864,1089-1090`, `scripts/abilities.gd:421-424,578-582`).
2.6.8.3 Alt, Anvil Strike (cd 4): foes within 3 m and a 0.9 rad half-angle take 40, get 5 m/s upward velocity, and are pushed 1.6 m outward (+0.2 m up) (G: `scripts/abilities.gd:117-126`).
2.6.8.4 Skill, Judge of the Dead (cd 14): **never fails**. The shade spawns at the death position of the nearest dead foe within 15 m, in that hero's shape; otherwise 1.2 m ahead in a random enemy-side shape. It lives 8 s (G: `scripts/abilities.gd:186-199`). Shade rules in 3.10.
2.6.8.5 Skill2, Hidden Soil (cd 12): target = ally nearest his aim within 15 m and a 0.4 rad cone, else himself. `hidden` 3 s: untouchable, sunk, cannot move or act, healed 10 every 0.5 s (≈60, credited to Erlik) (G: `scripts/abilities.gd:252-260,575-577`).
2.6.8.6 Ult, Copper Palace: `dome` zone radius 6.5 for 8 s. Allies inside heal 15 per 0.5 s (30 HP/s). Foes inside get `slow` 0.45 (refreshed to 0.3 s) and take 5 per 0.5 s (10 DPS, quiet). It stops early if Erlik dies (G: `scripts/abilities.gd:397-399,479-486`).
2.6.8.7 Passive, Tribute: +8 ult whenever any unit, ally or foe, dies within 15 m of a living Erlik (G: `scripts/match.gd:629-631`).

**2.6.9 Bozkurt [U] — Damage (melee), side 0, "Guide of Ergenekon" / "Ergenekon'un Kılavuzu"**
2.6.9.1 Pools: 262 health. Speed 4.079 m/s, capsule 0.4625, reach 0.925, arc 1.4.
2.6.9.2 Fire, Grey Claws / Boz Pençeler: melee 21, cd 0.28 (U: `Heroes/Bozkurt.cs:46-47,85-91`).
2.6.9.3 Alt, Howl / Uluma (cd 8): pick a foe within 25 m, cone 0.35 rad (0.6 for bots). Apply `reveal` 5 s and `mark` 4 s (+25% damage taken). No target = fail (U: `Bozkurt.cs:93-104`).
2.6.9.4 Skill, Ergenekon Path / Ergenekon Yolu (cd 9): first place a `trail` zone (radius 2.2, life 4 s) at his start position, then dash along facing at 20 m/s for 0.26 s (5.2 m), dealing 40 damage once to each foe touched. The dash uses the shared wolf-dash rule, so it also drops radius-1.4 / 5 s trail zones every 0.07 s (Godot value, 19.9.2). Trail zones give allies `haste` 0.35 for 1.2 s. **No invulnerability**, unlike Asena (U: `Bozkurt.cs:106-111`, `Abilities.cs:339-372,543-546`).
2.6.9.5 Skill2, Keen Nose / Keskin Burun (cd 12): every foe within 20 m (no line of sight needed) gets `reveal` 4 s. He gets `haste` 0.3 for 3 s. Never fails (U: `Bozkurt.cs:113-123`).
2.6.9.6 Ult, Grey Wolf's Road / Bozkurt'un Yolu: allies within 14 m, himself included, get `haste` 0.35 for 6 s and overhealth raised to at least 50. Every foe within 30 m gets `reveal` 6 s (U: `Bozkurt.cs:125-138`).
2.6.9.7 Passive, Pack Sense / Sürü Sezgisi: × 1.15 damage against targets with `reveal` (U: `Bozkurt.cs:148-152`). Pipeline position in 3.3.
2.6.9.8 Gait: stride pace 2.1 s, lean 0.8, light footsteps (U: `Bozkurt.cs:81-83`).

**2.6.10 Ülgen [U] — Damage (ranged caster), side 0, "Lord of the Sky" / "Göğün Efendisi"**
2.6.10.1 Pools: 225 health. Speed 3.2375 m/s, capsule 0.444.
2.6.10.2 Fire, Sky Bolts / Gök Okları: bolt, 26 damage, cd 0.42, speed 20.211, range 11.84, radius 0.148. Own projectile kind `sky`, colour (0.70, 0.85, 1.0) **[FIX]** (19.9.4) (U: `Heroes/Ulgen.cs:24-25,63-67`).
2.6.10.3 Alt, Thunderclap / Gök Gürültüsü (cd 6): foes within 4 m take 30 damage and `slow` 0.4 for 1.5 s; camera shake 0.25 within 6 m. **Never fails**, even with nobody in range (U: `Ulgen.cs:69-81`).
2.6.10.4 Skill, Sky Ward / Gök Kalkanı (cd 12): player: the ally picked within 18 m and a 0.5 rad cone; bot: the most-hurt other ally below 60% within 18 m with line of sight; fallback: Ülgen himself. Target overhealth = max(current, 80). Never fails (U: `Ulgen.cs:83-98`).
2.6.10.5 Skill2, Lightning / Yıldırım (cd 9): pick a foe within 30 m, cone 0.18 rad (0.40 for bots). 60 damage and `blind` 1 s. No target = fail (U: `Ulgen.cs:100-112`).
2.6.10.6 Ult, Wrath of the Sky / Göğün Gazabı: every foe within 9 m takes 110 damage and is rooted 1.2 s; camera shake 0.6 within 14 m (U: `Ulgen.cs:114-126`).
2.6.10.7 Passive, Seat of the Sky / Göğün Katı: Ülgen takes × 0.85 damage when he stands more than 1.0 m above the damage source (y difference) (U: `Ulgen.cs:140-145`).
2.6.10.8 Gait: pace 2.6, lean 0.3, light footsteps.

**2.6.11 Şahmaran [U] — Damage (ranged control), side 1, "Queen of Serpents" / "Yılanların Şahı"**
2.6.11.1 Pools: 240 health. Speed 3.2375, capsule 0.444.
2.6.11.2 Fire, Venom Darts / Zehir Okları: dart, 24 damage, cd 0.42, speed 17.575, range 11.84, radius 0.148. Own kind `dart`, venom colour (0.35, 0.85, 0.30) **[FIX]** (19.9.4) (U: `Heroes/Sahmaran.cs:24-25`).
2.6.11.3 Alt, Venom Spit / Zehir Tükürüğü (cd 8): lob along `normalize(aim + (0, 0.12, 0))`, 0 damage, speed 16, range 24, radius 0.15, own kind `venom` with gravity **6** (19.9.3). On impact it leaves a poison pool with `ember` rules: radius 3, life 4 s, foes inside get `noheal` (refreshed 0.6 s) and 6 damage every 0.5 s (U: `Sahmaran.cs:60-65,100-107`, `Match.cs:526`).
2.6.11.4 Skill, Serpent's Gaze / Yılan Bakışı (cd 12): pick a foe within 14 m, cone 0.3 rad (0.5 for bots). `root` 1.5 s, `reveal` 3 s, and any dash is cancelled. No target = fail (U: `Sahmaran.cs:67-77`).
2.6.11.5 Skill2, Shed Skin / Deri Değiştirme (cd 14): remove `slow`, `root`, `burn` and `noheal` from herself, then heal herself 60, gain `haste` 0.5 for 2 s and invulnerability raised to at least 0.4 s. Never fails (U: `Sahmaran.cs:79-92`).
2.6.11.6 Ult, Queen of Serpents / Yılanların Şahı: a `dome` zone with Copper Palace rules, radius **6** for **6 s**: allies heal 15 per 0.5 s; foes get `slow` 0.45 (refreshed 0.3 s) and 5 damage per 0.5 s (U: `Sahmaran.cs:94-98`, `Abilities.cs:535-542`).
2.6.11.7 Passive, Venom / Zehir: every damage instance she deals, including pool and lair ticks, gives the target `noheal` 1 s (U: `Sahmaran.cs:117-121`).
2.6.11.8 Gait: pace 2.6, lean 0.3, **hover**, no footsteps.

**2.6.12 Kara Kam [U] — Support, side 1, "Shaman of the Lower World" / "Alt Dünyanın Kamı"**
2.6.12.1 Pools: 260 health. Speed 3.367, capsule 0.444.
2.6.12.2 Fire, Spirit Bolts / Ruh Okları: bolt, 15 damage, cd 0.3, speed 13.32, range 7.955, radius 0.185. Own kind `spirit`, colour (0.55, 0.85, 0.95) **[FIX]**. Unlike Umay's bolts, **they do not heal allies** (U: `Heroes/Kam.cs:23-24`, `Match.cs:478-480`).
2.6.12.3 Alt, Drumbeat / Davul Sesi (cd 9): Kam and every ally within 6 m heal 30 and get `haste` 0.25 for 3 s (U: `Kam.cs:68-79`).
2.6.12.4 Skill, Spirit Call / Ruh Çağrısı (cd 10): target = ally picked within 18 m and a 0.5 rad cone, if that ally has health fraction < 0.98 or overhealth < 30; else the most-hurt other ally (fraction < 0.98) within 15 m with line of sight; else fail. Heal 80 and overhealth = max(current, 30) (U: `Kam.cs:81-99`).
2.6.12.5 Skill2, Trance / Esrime (cd 12): foes within 10 m that are touching him or within a 60° (1.047 rad) half-angle of his facing, with line of sight, get `blind` 1.5 s and `slow` 0.3 for 1.5 s. Never fails (U: `Kam.cs:101-116`).
2.6.12.6 Ult, Spirit Shield / Ruh Kalkanı: allies within 10 m, Kam included, get invulnerability raised to at least 2.5 s and heal 50% of their maximum health pool (U: `Kam.cs:118-127`).
2.6.12.7 Passive, Spirit Drum / Ruh Davulu: aura 10 HP/s to allies within 3.145 m; Kam gets 5 HP/s. The tooltip says "3 m"; the rule is the shared aura radius (U: `Kam.cs:33-34,62-66`, `Match.cs:354-359`).
2.6.12.8 Gait: pace 2.6, lean 0.55, light footsteps.

### 2.7 Hero identity data

| Hero | Title EN / TR | UI colour | Difficulty | Mark | Strong against | Watch out for | Model in source |
|---|---|---|---|---|---|---|---|
| Alp | King of the Saka / Sakaların Hükümdarı | #E8B54A | 1 | helm | mergen, sulmus | albasti, tepegoz | alp.glb |
| Asena | The Gray She-Wolf / Boz Dişi Kurt | #C3CCD6 | 2 | – | mergen, erlik | tepegoz, alp | asena.glb |
| Mergen | God of the Hunt / Av Tanrısı | #9BE37A | 2 | – | tepegoz, erlik | asena, albasti | mergen.glb |
| Umay | Mother of the Hearth / Ocağın Anası | #F6E6B8 | 2 | – | sulmus, albasti | asena, mergen | umay.glb |
| Tepegöz | The One-Eyed Giant / Tek Gözlü Dev | #B5834F | 1 | eye | asena, umay | mergen, sulmus | tepegoz.glb |
| Albastı | The Red Night Spirit / Kızıl Gece Ruhu | #FF9A6A | 3 | hair | mergen, umay | alp, tepegoz | albasti.glb |
| Şulmus | Erlik's Tempters / Erlik'in Ayartıcıları | #B98AFF | 3 | horns | tepegoz, alp | asena, mergen | sulmus.glb |
| Erlik | Lord of Tamag / Tamu'nun Efendisi | #E0566E | 2 | horns | alp, tepegoz | asena, albasti | erlik.glb |
| Bozkurt [U] | Guide of Ergenekon / Ergenekon'un Kılavuzu | #8FA9BC | 2 | – | albasti, mergen, sahmaran | tepegoz, alp, erlik | borrows asena |
| Ülgen [U] | Lord of the Sky / Göğün Efendisi | #8FD6FF | 2 | – | erlik, albasti, asena | mergen, sulmus | borrows mergen |
| Şahmaran [U] | Queen of Serpents / Yılanların Şahı | #5FD38A | 2 | hair | umay, ulgen, albasti | mergen, asena | borrows albasti |
| Kara Kam [U] | Shaman of the Lower World / Alt Dünyanın Kamı | #D9A441 | 2 | horns | albasti, asena | mergen, sulmus | borrows umay |

Sources: G: `scripts/data.gd:43-64`, `scripts/hero_story.gd:6,85-94`; U: `HeroDb.cs:142-157`, `Heroes/*.cs` `Story`.

2.7.1 Ability names (EN / TR) are the `AbilityData` names in 2.6. The older names in Godot `data.gd` (for example "Roar of Turan" and "Bozkurt Pack") are legacy and must not ship (G: `scripts/data.gd`; 19.4.1).
2.7.2 Each hero has a story page (EN and TR), three "How to play" tips, the counters above and a 1–3 difficulty. Copy texts verbatim from G: `scripts/hero_story.gd` and U: `Heroes/*.cs` `Story`.
2.7.3 The 4 Unity heroes borrow other heroes' models. Each needs its own model before release: a grey wolf-man scout (Bozkurt), a sky god (Ülgen), a half-woman, half-serpent body on a non-humanoid lower rig (Şahmaran), and a drum shaman (Kara Kam) **[DECIDE]** on designs.
2.7.4 Showcase idle per hero [breath period s, breath size, glance°, moves]: alp [3.5, 2.0, 10, flourish/look/chest]; asena [3.0, 2.5, 14, sniff/look/howl]; mergen [3.5, 1.8, 12, draw/scan/look]; umay [4.0, 1.6, 8, bless/nod/look]; tepegoz [5.0, 3.2, 8, loom/chest/look]; albasti [3.0, 2.0, 16, flicker/lean/look]; sulmus [2.0, 1.5, 20, shrug/beckon/look]; erlik [5.0, 2.4, 6, loom/raise/nod]. Pick greetings: flourish, howl, draw, bless, loom, lean, beckon, raise (G: `scripts/showcase_pose.gd:10-21`). The 4 Unity heroes need entries **[DECIDE]**.
2.7.5 Footstep class per hero comes from its gait: light / medium / armored / heavy / none (hover) (G: `scripts/unit.gd:13-23`; section 14.4).

---

## 3 Combat and statuses: one damage function, sixteen steps

### 3.1 Projectiles
3.1.1 Projectiles spawn at `eye + dir × (r + 0.15)`, where eye = feet + 1.62 m and `r` is the shooter's capsule radius (G: `scripts/match.gd:688`, `scripts/unit.gd:26`).
3.1.2 Gravity by kind: `axe` 9, `stone` 3, `snare` 14, `ember` 14, `venom` 6 [U], all others 0 (G: `scripts/match.gd:686`).
3.1.3 Kinds: orb, arrow, axe, stone, snare, ember, curse, tamu, light, tengri, astray, plus sky, dart, venom and spirit for the Unity heroes (G: `scripts/match.gd:1319`).
3.1.4 Flight is simulated every tick as a ray from the previous to the new position, with up to 4 casts per tick for piercing. Godot never uses the stored radius in the cast **[FIX]**: the ports sweep a sphere of the projectile's radius (19.4.5).
3.1.5 Projectiles are culled when |x| > 62, |z| > 42 or y < −20 (G: `scripts/match.gd:1055`).
3.1.6 Headshot: a projectile hit more than **1.5 m above the target's feet** (`Unit.HEAD`). Piercing shots never headshot [U] (G: `scripts/unit.gd:27`, `scripts/match.gd:1086`).
3.1.7 Damage origin (`from`) is the projectile's position at the start of that tick (G: `scripts/match.gd:1088`).
3.1.8 A projectile that hits the ground or a wall makes 4–6 sparks along the reflected direction (section 15).

### 3.2 Melee
3.2.1 A melee swing hits every living foe within `reach + attacker radius + target radius` and within half the full arc of the attacker's facing (G: `scripts/match.gd:832-850`).
3.2.2 Melee headshot: the attacker's pitch is above 0.05 rad and the target is within `reach + attacker radius` (G: `scripts/match.gd:847`).
3.2.3 Abilities and area damage never headshot.
3.2.4 Melee, dashes and most abilities use the attacker's position as `from`; zones use the zone centre (G: `scripts/abilities.gd:299`).

### 3.3 Damage pipeline (exact order)
All damage goes through one server-side function. **No friendly fire and no self-damage** (G: `scripts/match.gd:509-585`).
3.3.1 Return if the target is dead, on the source's team, or is the player with admin god mode.
3.3.2 If the source is a human player, stamp `player_hit_t` on the target for assists, even if the hit is then blocked. Ports track this per human, not only for the local player **[FIX]** (19.5.4).
3.3.3 Return if the target is untouchable, unless the damage is `pure` (only swallow damage is pure).
3.3.4 Peri's Ring: return unless the hit is a headshot or pure.
3.3.5 × source `dmg_mul` (bot difficulty; 1.0 for humans).
3.3.6 Headshot: × 3.0 if the target is Tepegöz, otherwise × 1.5.
3.3.7 Source has `lament2` → × 1.5; else `lament` → × 1.25.
3.3.8 Source has `nightmare` → × 0.7.
3.3.9 Target has `mark` → × 1.25.
3.3.10 [U] Source passive hook: Bozkurt × 1.15 if the target has `reveal`; Şahmaran gives the target `noheal` 1 s (U: `Match.cs:797-798`).
3.3.11 [U] Target passive hook: Ülgen × 0.85 if he is more than 1.0 m above the source (U: `Match.cs:799-800`).
3.3.12 Source is Mergen and more than 1.0 m above the target → × 1.2.
3.3.13 Source is Albastı and the target is guilty toward her team → × 1.3.
3.3.14 Front test: the angle from the target to `from` is less than 1.25 rad off the target's facing. Then Alp → × 0.75, and Felt Shield up → × 0.15.
3.3.15 Absorb in this order: overhealth, then shield, then armour. Armour cuts each hit by 30% while it lasts; whatever spills past the armour converts back to full value (G: `scripts/unit.gd:323-336`).
3.3.16 Sole Survivor check (Asena).
3.3.17 `health −= remainder`. Source `dealt += amount` and `ult += amount / 6`, where amount is the post-multiplier value including the part absorbed by pools. Şulmus drains 3 ult from the target.
3.3.18 If health ≤ 0, kill (3.7).
3.3.19 Balance intent: median bot time-to-kill was about 8 s before pass #17. After it every hero's HP was raised 25% and headshots were set to 1.5× (G: `docs/HISTORY.md:1029-1031`).

### 3.4 Pools
3.4.1 Shields regenerate 35/s once 3 s have passed since the last absorb call. Every damage event resets the timer, even one fully blocked by pools (G: `scripts/unit.gd:340-345`).
3.4.2 Overhealth decays 3/s.
3.4.3 Overhealth is never created by healing. Only Lament (≥ 75), revive (50), Grey Wolf's Road (≥ 50) [U], Sky Ward (≥ 80) [U] and Spirit Call (≥ 30) [U] create it.

### 3.5 Healing
3.5.1 No effect on dead targets, amounts ≤ 0, or targets with `noheal` (G: `scripts/match.gd:484-504`).
3.5.2 Fill order: health → armour → shield.
3.5.3 Credit: the source gets `healed += actual` and `ult += actual / 5`. Self-heals count.
3.5.4 Uncredited heals (no ult charge): spawn area 70 HP/s within 3.3 m of your own spawn (not in FFA); escort cart 12 HP/s to attackers within 4 m; health kits (G: `scripts/match.gd:354-355`, `scripts/mode_escort.gd:19,82-85`).

### 3.6 Ultimate charge (cap 100)

| Source | Gain |
|---|---|
| Passive, while alive | 0.9 per second (≈111 s from empty) |
| Damage dealt | amount / 6 |
| Healing done | actual heal / 5 |
| Kill | +10 |
| Erlik's Tribute | +8 per death within 15 m |
| Hit by Şulmus | −3 |

3.6.1 Charge is kept through death but only builds while alive. It resets to 0 on a hero change (G: `scripts/match.gd:352,504,559,627`, `scripts/unit.gd:178`).

### 3.7 Kills, assists, streaks
3.7.1 Victim: deaths +1, death position stored, respawn timer **5 s for a human, 6 s for a bot**; all statuses, ghost state, disguise and dash cleared; anyone the victim swallowed is released (G: `scripts/match.gd:597-639`).
3.7.2 Killer: kills +1, ult +10, `guilty[victim team] = now + 12`.
3.7.3 Kill credit goes to the source of the fatal hit. Wolves and shades credit their owner; damage over time credits its caster.
3.7.4 Assist: a human hit the victim within the last 8 s, someone else made the kill, and the victim was that human's foe (G: `scripts/match.gd:633-635`).
3.7.5 Takedown streak (UI only): kills within 4 s of each other chain into DOUBLE, TRIPLE, QUADRA, PENTA, LEGENDARY (G: `scripts/main.gd:643-653`).
3.7.6 Best streak in stats = kills in one life (G: `scripts/main.gd:622-627`).

### 3.8 Status system
3.8.1 Statuses are a map from name to seconds left, plus an optional value or source. `give(s, t, v)`: `time[s] = max(time[s], t)`; if a value is given it **overwrites** the old value. There are no stacks. **Port this "longest time, last value" rule exactly** (G: `scripts/unit.gd:242-249`).
3.8.2 All periodic effects on a unit share one 0.5 s pulse clock. Zones have their own 0.5 s clock, which fires on their first tick (G: `scripts/abilities.gd:470-472,549-552`).
3.8.3 `untouchable` = invulnerability > 0, or `hidden`, `under` or `swallowed` (G: `scripts/unit.gd:253-254`).
3.8.4 `can_act` = stun ≤ 0 and none of `hidden`, `swallowed`, `pinned`, `riding`, `under` (G: `scripts/unit.gd:258-259`, `scripts/match.gd:383-388`).
3.8.5 Movement is zeroed by stun, `root` and `hidden` (G: `scripts/match.gd:389-391`).
3.8.6 Speed = `kit.speed × mode multiplier (CTF carrier 0.85) × (0.6 if Felt Shield) × (1 + haste − slow) × (0.5 if pinned)`, with a minimum of 0.3 m/s (G: `scripts/match.gd:430-439`).
3.8.7 On death and on respawn every status, ghost state, disguise and dash ends (G: `scripts/abilities.gd:645-654`).

| Status | Sources (duration, value) | Effect |
|---|---|---|
| stun (timer) | Tiger's Leap 0.8 (max); Earthshaker 1.6 (set); spat out 0.4 (max) | no move, jump or actions |
| blind | Sirius 2; Lightning 1 [U]; Trance 1.5 [U] | bots: sight 0, target cleared; player: white overlay, alpha = (left/2) × 0.7 |
| reveal | Sirius 4; Howl 5, Keen Nose 4, Grey Wolf's Road 6, Serpent's Gaze 3 [U] | HUD: health bar and diamond through terrain at any range; Bozkurt +15% [U] |
| mark | Judgment 6; Howl 4 [U] | +25% damage taken; green see-through diamond |
| sight | Leader of the Pack 8 | holder sees every foe through terrain (HUD) |
| haste | Shapeshift 0.2/6; Pack 0.3/8; trail 0.35/1.2; Keen Nose 0.3/3, Wolf's Road 0.35/6, Shed Skin 0.5/2, Drumbeat 0.25/3 [U] | speed + value |
| slow | Stamp 0.4/2; Copper Palace and Serpent lair 0.45/0.3 refreshed; Thunderclap 0.4/1.5, Trance 0.3/1.5 [U] | speed − value |
| root | Snare 1.5; Wrath of the Sky 1.2, Serpent's Gaze 1.5 [U] | no move or jump; can shoot and cast |
| astray | Lead Astray 2.5 | player move input reversed; bot wanders on (cos 1.7t, sin 1.3t); fire and alt blocked |
| nightmare | Nightmare 6 | × 0.7 damage dealt; bot sight 6 m; player sees foes only ≤ 8 m |
| pinned | Ride the Chest 2.5 | cannot act; × 0.5 speed |
| riding | Ride the Chest 2.5 (Albastı) | cannot act; carried on the target; ghost, not sunk |
| ring | Peri's Ring 5 | only headshots wound him |
| lament / lament2 / lament_src | Lament 8 | × 1.25 / × 1.5 damage dealt |
| noheal | ember / venom pools 0.6 refreshed; Venom passive 1 [U] | all healing blocked |
| burn | Tamu Fire 3 | 2.5 damage every 0.5 s (quiet) |
| swallowed | Toll of Sheep 2 | untouchable, invisible, carried; 15 pure every 0.5 s |
| tether / pulled | Cradle String 5 / 0.1 refreshed | 12.5 heal every 0.5 s; +6 m/s toward Umay beyond 5 m |
| hidden | Hidden Soil 3 | untouchable, sunk, no move or act; heal 10 every 0.5 s |
| under | Up From Below 1.5 | untouchable, sunk, no actions, steerable dash |
| disguise | Shapeshift 6 | ignored by bots and wolves; shown to enemies in their ally colour with a fake bot name; cannot pick up, return or score a flag |
| invuln (timer) | respawn 1.5; revive 2; Return of the Soul 2 (max); Way Out 0.2; Sole Survivor 0.5; Shed Skin 0.4, Spirit Shield 2.5 [U] | untouchable |
| shield_t (timer) | Felt Shield 3 | frontal × 0.15; speed × 0.6 |
| over (pool) | see 3.4.3 | absorbs first; decays 3/s |

Sources: G: `scripts/abilities.gd`, `scripts/match.gd`, `scripts/screen.gd:1604-1617,2031-2032`, `scripts/brain.gd:31,62-63`; U: `Heroes/*.cs`.

3.8.8 `reveal` and `sight` change only the human HUD in Godot; bots ignore them. Bozkurt's passive is the one gameplay use of `reveal`.
3.8.9 Each active status shows as a HUD chip (18 kinds, `st_*` loc keys; section 8.4).

### 3.9 Zones

| Zone | Radius | Life | Per tick / per 0.5 s pulse | Owner |
|---|---|---|---|---|
| trail | 1.4 (Bozkurt start zone 2.2) | 5 s (start zone 4 s) | allies inside: haste 0.35 for 1.2 s | Asena, Bozkurt |
| snare | 1.3 | 20 s, max 2 | first grounded foe: root 1.5, dash cancelled, consumed | Mergen |
| ember | 3 | 4 s | foes: noheal 0.6; pulse 6 damage (quiet) | Umay; Şahmaran venom pool [U] |
| dome | 6.5 (Erlik) / 6 (Şahmaran) | 8 s / 6 s | pulse: allies heal 15; foes slow 0.45 (0.3 s) and 5 damage (quiet) | Erlik, Şahmaran [U] |

Sources: G: `scripts/abilities.gd:470-500`; U: `Abilities.cs:526-546`.

### 3.10 Summons
3.10.1 Spirit wolf (Asena): lives 7 s; hunts the nearest foe within 9M = **16.65 m** that is not untouchable and not disguised, with no line of sight needed; turns at 10 rad/s; runs at 2.9M = **5.365 m/s**; bites 14 every 0.45 s within `target.r + 0.2`. Damage is credited to the owner. **Wolves cannot be damaged** and keep running if the owner dies (G: `scripts/match.gd:1013-1042`).
3.10.2 Shade (Erlik): lives 8 s; runs at 2.4M = **4.44 m/s**; bites 18 every 0.5 s; otherwise wolf rules; drawn as the fallen hero's model with a ghost shader (pale blue-white fresnel rim, smoky core, rising bands, flicker, trace of ember red), animated at 0.8× (G: `scripts/match.gd:1038-1042`, `docs/HISTORY.md` "Erlik's shade").

### 3.11 Health kits
3.11.1 Small kit (skin of kımız): 75 HP, back after 12 s. Big kit (bronze cauldron): 250 HP, back after 25 s. Touch radius 1.2 m (G: `scripts/health_kits.gd:8-12`).
3.11.2 Pickup: the first living unit in unit order within 1.2 m whose total (health + armour + shield + overhealth) is below `total_max − 1` (G: `scripts/health_kits.gd:29-44`).
3.11.3 Healing uses the uncredited heal (no ult). Excess is wasted.
3.11.4 A unit with `noheal` does **not** consume a kit **[FIX]** (19.4.7).
3.11.5 The host decides pickups and replicates a ready bitmask (G: `scripts/health_kits.gd:56-74`).
3.11.6 There are no other pickups.

### 3.12 Craters
3.12.1 `dig(x, z, radius_flat)`: sphere radius `r = radius_flat / 0.6`; sphere centre `y = max(height(x, z) + 0.8r, base_height(x, z) − 1.2 + r)`; each height-grid cell becomes `min(current, cy − sqrt(r² − d²))`. At the surface the bowl radius = radius_flat; single-blast depth = radius_flat / 3; walls about 37° (G: `scripts/world.gd:131-140`, `scripts/steppe.gd:73-89,141-145`).
3.12.2 Depth cap: **1.2 m below the untouched ground** (`MAX_CRATER_DEPTH`). Ten blasts on one spot give exactly 1.20 m (G: `scripts/steppe.gd:134-145`, `docs/HISTORY.md:809-830`).

| Source | radius_flat | Sphere r | Single depth |
|---|---|---|---|
| Earthshaker (Tepegöz) | 3.0 | 5.0 | 1.0 |
| Black Comet (Şulmus) | 3.0 | 5.0 | 1.0 |
| Arrow of Tengri trench, every 2.2 m | 1.1 | 1.83 | 0.37 |

3.12.3 Side effects: grass and pebbles within 1.1 × radius_flat disappear; the ground shader shows soil below world y −0.2; the nav mesh rebakes 0.6 s after the last dig; the dig is replicated as `[x, z, radius]` (G: `scripts/scenery.gd:37-59`, `shaders/ground.gdshader:115-121`, `scripts/world.gd:139-140`).
3.12.4 Obstacles and walls are not affected. Craters reset between matches (G: `scripts/world.gd:92-104,311,363`).

---
## 4 Movement and camera: kinematic capsules, shoulder view

### 4.1 Movement physics
4.1.1 Gravity 24 m/s². Jump 7.5 m/s (apex ≈ 1.17 m, airtime ≈ 0.63 s). Jump only from the floor (G: `scripts/unit.gd:25-28,361-368`).
4.1.2 Acceleration: `vel_xz += (target − vel_xz) × min(1, dt × 12)`, where target = move input (length ≤ 1) × current speed. **Air control equals ground control** (G: `scripts/match.gd:411-415`).
4.1.3 The move stick is relative to view yaw (x = strafe right, y = forward) (G: `scripts/match.gd:444-454`).
4.1.4 One speed per hero. No walk/run toggle, sprint, crouch, slide or double-jump.
4.1.5 UE mapping: GravityScale = 24 / 9.8 ≈ **2.449**, JumpZVelocity 750 cm/s, and a custom movement component that applies 4.1.2 in place of the default friction and braking model. Unity: a kinematic controller with gravity −24 and the same lerp.

### 4.2 Collision
4.2.1 Capsule: radius from the kit, height **2.0 m for every hero**, centre at y = 1.0. Floor max angle 48°, floor snap 0.6 m, minimum wall slide angle 10° (G: `scripts/unit.gd:145-156`).
4.2.2 Units collide with the world and with each other. Ghost states remove the unit's own collision layer and keep only the world in its mask (G: `scripts/unit.gd:264-270`).
4.2.3 Field clamp: x ∈ [−56 + r, 56 − r], z ∈ [−36 + r, 36 − r] (G: `scripts/steppe.gd:161-162`).
4.2.4 Anti-sink: a unit found more than 0.35 m below the ground is placed back on top (G: `scripts/unit.gd:376-379`).
4.2.5 Escape hop (#35): if a unit pushes to move at under 30% of its wanted speed while standing at least 0.4 m below the unbroken ground, on the floor or against a wall, for 0.6 s, it hops at 1.2 × jump = 9 m/s toward the push direction, then rests 0.6 s. This applies to players and bots (G: `scripts/unit.gd:389-403`).

### 4.3 Dashes
4.3.1 During a dash the dash velocity replaces normal movement. Root, swallow, hidden, death and respawn cancel dashes (G: `scripts/match.gd:401-408`).

| Dash | Speed | Time | Steerable | Damage |
|---|---|---|---|---|
| Tiger's Leap (Alp) | 14 | 0.9, ends on landing after 0.2 | no | 40 + stun on landing |
| The Way Out (Asena) | 20 | 0.26 | no | 45 per foe touched |
| Ergenekon Path (Bozkurt) [U] | 20 | 0.26 | no | 40 per foe touched |
| White Horse (Mergen) | 9.39 | 0.8 | yes | none |
| Lung Thief (Albastı) | 17 | 0.2 | no | 35 per foe + self-heal 35 |
| Up From Below (Şulmus) | 6.475 | 1.5 | yes | none |

### 4.4 Aim and look
4.4.1 Eye height 1.62 m. Aim vector = (cos yaw × cos pitch, sin pitch, sin yaw × cos pitch). Pitch limit ±1.35 rad (G: `scripts/unit.gd:225-227`, `scripts/screen.gd:29`).
4.4.2 Look rates: mouse 0.0024 rad/px; touch swipe 0.0055 rad per virtual pixel; both × sensitivity 0.4–2.0 (G: `scripts/screen.gd:27-28`).
4.4.3 Gyro (phones, optional): yaw from the rotation rate about gravity's up, pitch from the rate about the screen's horizontal axis; dead zone 0.02 rad/s; × gyro sensitivity 0.25–3.0 (G: `scripts/screen.gd:128-146`).
4.4.4 **No aim assist exists** in Godot. The ports add none in v1 **[DECIDE]** for phones later.

### 4.5 Camera
4.5.1 Default view: **third person** over the right shoulder (`Settings.third_person = true`) (G: `scripts/settings.gd:9`). One research note calls first person the default; the settings code wins.
4.5.2 Shoulder offset: pivot = eye + right × 0.666 m + up × 0.259 m; back 2.775 m. A ray pulls the camera in (minimum 0.3 m), and it eases back out at rate 4/s (G: `scripts/main.gd:1023-1040`).
4.5.3 Third-person aim: a ray from the camera through the crosshair out to 120 m, skipping the player. The hero's yaw and pitch are set toward its hit point, so shots go where the camera points (G: `scripts/main.gd:1045-1054`).
4.5.4 First person: camera at the eye. FOV 72° vertical in both views (≈ 103° horizontal at 16:9; UE uses horizontal FOV, so convert), near 0.05, far 700 (G: `scripts/main.gd:986-1020`).
4.5.5 Dead: the camera eases to 5 m above the body at rate 2 with pitch −0.9 rad. Swallowed: pulled 4.2 m in front of the giant at 2.6 m height, looking at its eye (G: `scripts/main.gd:998-1015`).
4.5.6 Shake: random yaw and pitch noise × amplitude × 0.02 rad, decaying at 2.5/s (G: `scripts/main.gd:1017-1019`).
4.5.7 First-person viewmodel: Godot cuts the forearms out of the hero GLB at runtime. **The ports author first-person arm meshes per hero** and keep Godot's hand poses as start transforms. Right / left hand camera-space position (m) and rotation (°): alp sword (0.24, −0.23, −0.42) (28, 8, −70) / shield (−0.3, −0.27, −0.5) (15, −10, 40); asena and albasti claws (0.24, −0.2, −0.44) (38, 4, −60), mirrored left; mergen draw hand (0.2, −0.22, −0.32) (30, 10, −85) / bow (−0.06, −0.2, −0.5) (4, 0, 15); umay and erlik staff (0.24, −0.3, −0.65) (30, 0, −50); tepegoz club (0.34, −0.4, −0.75) (40, 10, −76); sulmus orb (0.2, −0.2, −0.42) (35, 0, 180) (G: `scripts/viewmodel.gd:14-43`). The 4 Unity heroes need poses **[DECIDE]**.
4.5.8 Viewmodel motion: kick = 1 on a ranged shot, decaying at 8/s (z +0.06 × kick, pitch 0.1 × kick rad); melee swing = 1, decaying at 4/s (right hand rotates 0.9 × sin(πs) rad about (0.4, 0, 1)); bob while faster than 0.5 m/s: x = sin(9t) × 0.012, y = |cos(9t)| × 0.014. Hidden when dead; casts no shadow (G: `scripts/viewmodel.gd:217-230`, `scripts/main.gd:1074-1096`).
4.5.9 Menu camera: FOV 40, far 45 m; distance and height scale with hero height ÷ 1.8 m, clamped 0.8–2.2 (G: `scripts/main.gd:1157-1191`).

### 4.6 Feel constants
This is the single source of truth for game-feel numbers in both ports. Every value lives in one data asset (UE `UOtukenFeelSettings` Developer Settings / DataAsset; Unity `FeelConstants` ScriptableObject) and is exposed live in the developer panel (8.2.24) for tuning on a device. Rows marked **G** are Godot parity values and ship as they are. Rows marked **P** are proposed additions from the game-feel canon (Sakurai, Eiserloh, Thorson, Swink), summarised in the earlier vocabulary report; they are **[DECIDE]** starting values to tune, not proven numbers. Their sources are cited inline.

4.6.1 **Golden rule.** Feel effects are **local and cosmetic**. They never write server state and never change global time: no `UGameplayStatics::SetGlobalTimeDilation` / `CustomTimeDilation` on gameplay actors in UE, no `Time.timeScale` in Unity, in any multiplayer or offline match. Godot's admin "game speed 0.5/1/2×" is an offline test tool only. A CI check greps gameplay code for these calls and fails the build (20.9.4). The reason: world freezes and slow motion change time for all ten players and desync the simulation ([Godot Tween docs](https://docs.godotengine.org/en/stable/classes/class_tween.html)).
4.6.2 **Confirmation split.** Muzzle flash, shot sound, viewmodel kick and impact sparks play on the press frame, predicted. Hit marker, hit tick/headshot sound, hit flash, damage number and haptics play only on the host's confirmed hit (11.5 hit confirm). This follows Riot's split for Valorant ([Riot](https://playvalorant.com/en-us/news/dev/the-state-of-hit-registration/)).
4.6.3 Response target: visible and audible feedback within 100 ms of the press (Swink), aiming for 30 ms on phones (P).

| Constant | Value | Trigger | Scope | Src |
|---|---|---|---|---|
| Hit marker | X r0 8 (9) → r1 17 (22 head, 24 kill) px; pop 1.35× over 0.08 s; life 0.3 s (0.45 s kill); 30 px kill ring | confirmed hit | local UI | G (8.3.9) |
| Hit marker restart | a new hit restarts the marker, never stacks | confirmed hit | local UI | P |
| Damage numbers | merge per target until a 1 s gap; 34/42 px; swell 1.45× over 0.12 s; life 1.4 s | confirmed hit | local UI | G (8.3.10) |
| Hit tick | −9 dB, fixed pitch 2300→1900 Hz, 0.035 s; at most one per 50 ms | confirmed hit | local, 2D | G + P throttle |
| Headshot sound | −3 dB, 1760→1660 Hz, 0.16 s, layered on tick | confirmed headshot | local, 2D | G |
| Hit flash on victim | additive flash 80 ms; white body, GOLD headshot; one material overlay per character (MID scalar / MaterialPropertyBlock), no per-hit material copies | confirmed hit, seen by the attacker | local | P ([uhiyama-lab](https://uhiyama-lab.com/en/notes/unity/unity-game-feel-hit-feedback/)) |
| Hurt flash | six RED @12% edge bands fading 0.45 s | damage taken | local | G |
| Directional hit arc | 1.2 s fade, merge within 2 m, max 6 | damage taken | local | G |
| Camera shake (Godot) | random yaw/pitch × amplitude × 0.02 rad, decay 2.5/s | events that emit `shake` | local camera | G (4.5.6) |
| Trauma shake (ports) | shake = trauma²; trauma 0–1; damage taken +0.15; nearby explosion or enemy ult +0.3–0.6; Tepegöz landing within 8 m +0.2; own fire 0; decay 1.2/s; rotation-led, roll ≤ 1.5°; scaled so trauma 1 ≈ Godot's strongest shake; Settings slider 0–100% and off | as listed | local camera | P ([Eiserloh GDC 2016](https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing); [Bevy](https://bevy.org/examples/camera/2d-screen-shake/)) |
| Viewmodel kick | z +0.06 × kick, pitch 0.1 × kick rad; kick = 1 per ranged shot, decay 8/s | own shot | local | G (4.5.8) |
| Melee swing | 0.9 × sin(πs) rad, s decays 4/s | own melee | local | G |
| FOV kick | +4° on dash start (+6° on own ult cast), ease back over 0.2 s; never pushes FOV past 72° + 8° | own dash / ult | local camera | P |
| Local hitstop | melee and ultimate hits only, never projectiles or gunfire: 50 ms light (wolf claws), 90 ms heavy (tank melee, Tiger's Leap landing), cap 120 ms; Earthshaker test 150 ms; freezes only the attacker's viewmodel/anim and the local view of the victim's pose (UE: pause the anim instance on that mesh client-side; Unity: `Animator.speed = 0` on those two characters); input, movement and netcode keep running | confirmed melee/ult hit by or on the local player | local, cosmetic | P ([Sakurai](https://sourcegaming.info/2015/11/11/thoughts-on-hitstop-sakurais-famitsu-column-vol-490-1/)) |
| Impact frame | 1–2 frames (≈ 33 ms) near-white core flash on the effect | ultimate impact, killing blow | all clients, cosmetic | P |
| Low-HP vignette | five dark-red bands pulsing 5 rad/s below 30% | own HP | local | G |
| Haptics | kill 45 ms @0.8, headshot 18 ms @0.4; throttle one per 80 ms; body hits none | confirmed events | local | G + P throttle |
| Coyote time | jump allowed 0.1 s after leaving the floor | jump | predicted; host applies the same grace | P ([Celeste](https://maddymakesgames.com/articles/celeste_and_forgiveness/index.html)) **[DECIDE]**, changes Godot's floor-only jump (4.1.1) |
| Input buffer | jump, alt, skill, skill2 and ult presses up to 0.12 s before they become legal still fire; newest press wins | ability / jump presses | client buffer, host validates (rides on the press sequence numbers of 11.5) | P **[DECIDE]** |
| Acceleration | `vel += (target − vel) × min(1, dt × 12)`, same in air | movement | predicted, identical on host and client | G (4.1.2), do not replace with springs without a parity test |
| Slow motion | killcam, end-of-match replay and the local death screen only | — | local replay | P |

4.6.4 Settings: add "Screen shake" (0–100%, default 100%) and "Hit flash" (on/off) to the GAME tab, beside Damage numbers (9.1). Hit marker size and colour options are **[DECIDE]**.
4.6.5 Translator for feedback triage: "floaty" → acceleration rate, gravity, landing kick; "no punch" → hit flash + hit tick + local hitstop + viewmodel kick; "laggy" → prediction, input buffer, response time; "cluttered" → glow caps (15.5), marker size, effect lifetimes.

---

## 5 Bots: one utility brain at 20 Hz

### 5.1 Difficulty

| Profile | Damage × | Aim jitter (rad) | Reaction (s) |
|---|---|---|---|
| Easy / Kolay | 0.55 | 0.26 | 0.7 |
| Normal | 0.80 | 0.14 | 0.4 |
| Hard / Zor | 1.00 | 0.06 | 0.2 |
| Ally bots (always) | 0.80 | 0.13 | 0.35 |

Sources: G: `scripts/data.gd:14-17`; U: `HeroDb.cs:61-68`.

5.1.1 Difficulty changes only these three numbers. Decision logic, sight, ability rules and movement are identical.
5.1.2 A bot that replaces a departed human uses the room's difficulty profile, not jitter 0 / reaction 0 / damage 1.0 **[FIX]** (19.5.1).

### 5.2 Scheduling and targeting
5.2.1 Bots think every 3rd physics tick, staggered by unit index (20 Hz). Between thinks they reuse move, fire and alt only. One-shot presses (skill, skill2, ult, jump) are not repeated (G: `scripts/match.gd:230,369-380`).
5.2.2 Target re-evaluation every 0.18–0.3 s (G: `scripts/brain.gd:25-27`).
5.2.3 Sight range 7.6M = **14.06 m**; blind → 0; nightmare → 6 m. Line of sight required (G: `scripts/brain.gd:28-48`).
5.2.4 Ignored: untouchable foes, disguised foes, and (outside FFA) foes within 2M = 3.7 m of their own spawn.
5.2.5 Score = distance, minus 2.22 m if the target is below 40% of total HP. Lowest score wins.
5.2.6 On a target change `seen` resets. A bot fires only after `seen > reaction`.

### 5.3 Movement
5.3.1 Preferred distance: tank 0.481, wolf 0.37, archer 6.66, healer 5.365 m (G: `scripts/brain.gd:9`).
5.3.2 Approach if farther than preferred + 0.925 (straight line under 4 m, navmesh beyond). Back off if closer than preferred − 1.295 (G: `scripts/brain.gd:79-86`).
5.3.3 Strafe perpendicular with weight 0.35 (tank, wolf) or 0.8 (others); flip direction every 0.7–1.8 s.
5.3.4 Retreat: below 50% HP, go to the nearest ready kit within 9 m (or below 28% if that kit is nearer than home). Otherwise below 28%, go home, except tanks and except in FFA, when more than 3.7 m from home (G: `scripts/brain.gd:73-78`).
5.3.5 Healer ward = lowest-HP-fraction ally within 11M = 20.35 m; the human player counts 0.08 lower. With a target and more than 3.33 m from the ward: move = 0.4 × combat move + path toward the ward. Without a target: go to the ward if more than 2.96 m away and below 95% (G: `scripts/brain.gd:49-59,87-90`).
5.3.6 Idle goal: the mode objective (`goal_for`) plus a personal offset of ±0.9M per axis, re-rolled every 3–6 s (G: `scripts/brain.gd:21-23,91-92`).
5.3.7 Unstick: every 0.5 s, if the bot moved less than 0.259 m while wanting to move and had no target, it walks a random direction for 0.7 s and drops its path. Bots never press jump; only the escape hop lifts them out of craters (G: `scripts/brain.gd:96-107`).

### 5.4 Aim
5.4.1 Aim point = target chest (feet + 1.15 m). Projectile users lead by `target.vel × (distance / projectile speed × 0.85)`, horizontally only (G: `scripts/brain.gd:112-123`).
5.4.2 Jitter: low-pass filtered toward a random value in [−j, j] at rate dt × 4, added to yaw; pitch gets jitter × 0.4.
5.4.3 Fire when `seen > reaction` and the target is in range: melee range + own radius + 0.6 × target radius, or 92% of projectile range.

### 5.5 Navigation
5.5.1 Nav mesh: cell size 0.25, cell height 0.25, agent radius 0.5, agent height 1.75, max climb 0.5, max slope 42°, region minimum size 4 (G: `scripts/world.gd:207-220`).
5.5.2 Bake source: ground sampled every 0.75 m over x ∈ [−56.5, 56.5], z ∈ [−36.5, 36.5], craters included. Each obstacle is an 8-gon of radius r + 0.15; each wall a rectangle padded 0.15 m; each obstruction runs from 1 m below the ground to 4 m tall (G: `scripts/world.gd:240-285`).
5.5.3 Rebake 0.6 s after the last dig, one bake at a time, off the game thread. Finish or cancel bake jobs before freeing the world (crash #16) (G: `scripts/world.gd:139-167,225-301`).
5.5.4 Re-path when the goal moves more than 1.5 m, every 0.6 s, or when the nav version changes. A waypoint counts as reached within 0.6 m. With no mesh, walk straight at the goal (G: `scripts/brain.gd:201-221`).
5.5.5 The match waits for the nav mesh before starting (20 s timeout) (G: `scripts/main.gd:698-702`).
5.5.6 The escort cart is not in the Godot bake. The ports make it a dynamic nav obstacle **[FIX]** (19.6.5).

### 5.6 Ability rules
`ready` = a target exists and `seen > reaction`; d = distance to target; "hurt allies" = allies within 15 m below 50%. `count_near` excludes the bot itself.

| Hero | alt | skill | skill2 | ult |
|---|---|---|---|---|
| Alp | ready, 4<d<16 | target, d<5.92, own HP<85% | ready, 5<d<10 | ≥1 foe within 6 m and ≥2 allies within 12 m |
| Asena | ready, 3<d<22 | ready, d<10 | ready, 1.7<d<4.8 | target, d<7.77 |
| Mergen | target, d<6 | ready, d<30, target not marked | target and (HP<40% or d<2.5) | ready and seen > reaction + 0.3 |
| Umay | own HP<55% or an ally within 4.4 m below 60% | ≥1 hurt ally | ready, d<12 | ≥1 fallen ally within 15 m, or ≥2 allies within 6 m below 50%, or own HP<30% |
| Tepegöz | ready, d<5.5 | target, HP<75%, d<8 | target, d<3.6 | ≥2 foes within 4.255 m, or ≥1 and HP<45% |
| Albastı | ready, 1.5<d<4 | ready, d<8, target not a tank | no target or d>9 | ≥2 foes within 16 m |
| Şulmus | ready, d<9 | ready, d<15 | target and HP<45% | ready, d<35 |
| Erlik | ready, d<2.8 | any target | any ally (self included) below 30% within 15 m | ≥2 foes within 6 m or ≥2 hurt allies |
| Bozkurt [U] | ready, d<22, target not marked | ready, 3<d<10 | no target or d>12 | ≥2 allies within 14 m and ≥1 foe within 15 m |
| Ülgen [U] | target, d<4 | an ally below 60% within 18 m with LOS, or own HP<50% | ready, d<30 | ≥2 foes within 9 m, or ≥1 and HP<40% |
| Şahmaran [U] | ready, d<18 | ready, d<14 | own HP<45% | ≥2 foes within 7 m, or ≥2 allies within 6 m below 60% |
| Kara Kam [U] | own HP<60%, or ≥2 allies within 6 m below 90% | any ally within 15 m below 90% | ≥2 foes within 10 m, or ≥1 within 4 m | ≥2 allies within 10 m below 40%, or ≥3 foes within 12 m |

Sources: G: `scripts/brain.gd:129-198`; U: `Heroes/*.cs` `Bot`.

### 5.7 Bot names
5.7.1 41 Old Turkic names: Bilge, Kutlug, Tonyukuk, Kültigin, Bumin, Istemi, Tardu, Ilteriş, Köl, Bögü, Tegin, Ayaz, Toygar, Kaya, Tonga, Oguz, Kıyan, Bamsı, Beyrek, Kazan, Uruz, Selcan, Banuçiçek, Burla, Ayhan, Tomris, Börte, Alaca, Sançar, Yağmur, Kunduz, Çağrı, Arslan, Böri, Turna, Doğan, Ulaş, Atilla, Tuğrul, Kayra, Umut. Name for seat s = `NAMES[|seed + 7s| mod 41]`, with a per-match seed (G: `scripts/data.gd:139-147`; U: `HeroDb.cs:210-218`).

---

## 6 Maps and world: three fields from one template

### 6.1 Catalogue

| Key | Map (TR / EN) | Mode name (TR / EN) | Mode | Description (EN) | Sun colour |
|---|---|---|---|---|---|
| otuken | Ötüken | Kut Ağacı / Kut Tree | control | "Hold the Kut Tree on the sacred plain. The first side to reach 100% control wins." | (1.0, 0.95, 0.85) |
| orhun | Orhun Yazıtları / Orkhon Steles | Tuğ Kapma / Seize the Tuğ | ctf | "Each khanate's horse-tail standard stands by its stele. Seize the enemy tuğ and bring it to your own." | (1.0, 0.86, 0.66) |
| ergenekon | Ergenekon | Göç / The Exodus | escort | "The smith melted the iron mountain. Attackers escort the ox cart with the smith's fire to the pass; defenders stop it until time runs out." | (0.92, 0.97, 1.0) |
| olum | Ötüken ground | Ölüm Maçı / Team Deathmatch | deathmatch | "No objective: every enemy you take down scores one for your side. First to 30, or ahead when time runs out, wins." | Ötüken's |
| herkes | Ötüken ground | Herkes Herkese / Free-for-all | ffa | "Eight heroes, everyone on their own. First to 20 takedowns, or ahead when time runs out, wins." | Ötüken's |

Sources: G: `scripts/maps.gd:11-201`.

6.1.1 `olum` and `herkes` are Ötüken's record (grid, kurgans, sun, noise seed 7) with the mode switched and **no Kut Tree** (G: `scripts/maps.gd:185-201`).
6.1.2 Default map `otuken`, overridden by the saved setting or a command-line switch (G: `scripts/maps.gd:181`, `scripts/main.gd:95-98`).
6.1.3 Build one field template with a per-map data record {grid, kurgans, sun colour, mode, flag homes, cart road, noise seed, landmarks}.
6.1.4 The nine maps in `docs/lore/maps.md` (Ötüken Yış, The Steles, Kharbalgas, Blood Mountain, The Drowned Town, Burana, Copper Palace, Ukok, a breakthrough Ergenekon) are **roadmap, not spec**.

### 6.2 Shared field
6.2.1 Field: **112 m (x) × 72 m (z)** centred on the origin (HX 56, HZ 36) (G: `scripts/steppe.gd:8-9`).
6.2.2 Team spawns at (−50, 0) and (+50, 0), camp radius 3.3. Team 0 faces +x (yaw 0), team 1 faces −x (yaw π) (G: `scripts/steppe.gd:12-13`).
6.2.3 Spawn slots: angle `a = slot/5 × π − π/2 + π/10`; position = spawn + (cos a × 1.48 × (+1 team 0, −1 team 1), sin a × 1.48). Respawns pick a random slot (G: `scripts/match.gd:167-180`).
6.2.4 Control point (0, 0), radius 3.4 (G: `scripts/steppe.gd:10-11`).
6.2.5 Camp yurts: 2 whole yurts per camp at (±59.5, ±4.5), outside the clamp (scenery only), facing the centre, felt band in team colour (G: `scripts/world.gd:538-544`).
6.2.6 Camp emblem: a team-coloured shanyrak on the ground at each camp, reach 3.8 m (G: `shaders/ground.gdshader:148-155`).
6.2.7 Team colours: team 0 turquoise (0.25, 0.85, 0.80) #40D9CC; team 1 and FFA slots 2–7 red (1.0, 0.36, 0.28) #FF5C47; neutral objective gold (0.91, 0.71, 0.29) #E8B54A (G: `scripts/data.gd:10`).

### 6.3 Terrain height function
6.3.1 One function `base_height(x, z)` defines the ground, applied in this order (G: `scripts/steppe.gd:41-50,92-115`):
- Step 1: `h = noise(x, z) × 0.35`, FastNoiseLite at frequency 0.05, 3 octaves, Simplex-Smooth, FBM, lacunarity 2, gain 0.5 (the last four are Godot defaults and must be verified), seed `7 + index × 31` (Ötüken 7, Orhun 38, Ergenekon 69; olum and herkes forced to 7).
- Step 2: for each kurgan (kx, kz, R, H), if d < R, `h += H × (0.5 + 0.5 cos(π d / R))`.
- Step 3: camps: for each spawn, if d < 4.8, `h = lerp(0, h, smoothstep(3.3, 4.8, d))`.
- Step 4: flat circles at the control point and each CTF flag: if d < 4.4, `h = lerp(0, h, smoothstep(3.4, 4.4, d))`.
- Step 5: escort road: with dr = distance to the road polyline, if dr < 3.2, `h = lerp(0.12h, h, smoothstep(1.6, 3.2, dr))`.
- Step 6: banks: `e = max(|x| − 56, |z| − 36)`; if e > −1, `h += smoothstep(−1, 3.5, e) × 7`.
6.3.2 Port FastNoiseLite (Auburn's open-source library, which Godot wraps) to C++ and C# with identical settings, so heights match Godot.
6.3.3 Height grid: 0.5 m spacing, origin (−64, −44), 257 × 177 samples; bilinear inside, `base_height` outside (G: `scripts/steppe.gd:31-38,118-131`). Craters edit this grid (3.12).
6.3.4 Collision ground, nav mesh, grass, props and the cart all read the same height data.
6.3.5 Backdrop (no collision, no shadows): 512 m square, 4 m vertex spacing, staying 6 m outside the field and sinking to −12 under it. Height = `4 + 6 × rise + noise × 9 × (0.4 + rise)`, `rise = smoothstep(0, 40, e)` (noise seed 11, frequency 0.012, 4 octaves). Ötüken massif at (−20, −175): `+105 × gauss(σ 62) + ridged(seed 5, f 0.02, 4 octaves) × 38 × mass`. Northern range `+ smoothstep(−110, −200, z) × (30 + 25 × ridged)`. Snow above 62 m with an 8–10 m blend. Texture scales grass 0.12, rock 0.06, snow 0.06 (G: `scripts/ground/backdrop_terrain3d.gd`). Bake it offline into a static mesh in both ports.
6.3.6 Godot disables the Terrain3D backdrop on Android (Mali uniform-block crash) and draws a simpler 8 m mesh (mountain at (0, −170), σ 55, +70, flat colour (0.36, 0.40, 0.26)). The ports use one baked backdrop with LODs on every platform (G: `scripts/ground/backdrop_simple.gd`).

### 6.4 Layout grid
6.4.1 Each map's cover is an ASCII grid of **56 columns × 36 rows**, one character per 2 m cell. Cell centre: `x = −56 + 2c + 1`, `z = −36 + 2r + 1`. Copy the 36 strings per map from G: `scripts/maps.gd` and port `Maps.layout()` and `_wall_rects()` (G: `scripts/maps.gd:268-337`). `tools/maps/design.py` checks reachability, loops, sightlines and spawn-to-spawn walks and should come along as a CI check.
6.4.2 Constants: CELL 2.0, TALL 3.2 (blocks sight), LOW 1.1 (can be shot over).

| Char | Becomes | Collider |
|---|---|---|
| `#` | tall dry-stone wall (merged) | box, height 3.2 (+1 m buried), thickness = merged span |
| `=` | low dry-stone wall (merged) | box, height 1.1, thickness 0.8 |
| `:` | wattle fence (runs merged) | box, height 1.0, thickness 0.3 |
| `R` | rock | cylinder r 0.95, h 3.0, centre y +0.4 |
| `B` | balbal stone | cylinder r 0.6, h 2.4, centre y +0.6 |
| `T` | birch if `(73c + 151r) % 97 % 3 == 0`, else larch | cylinder r 0.42, h 6.0, centre y +2.0; jitter dx = ((hh%7)−3)×0.12, dz = ((hh%5)−2)×0.15 |
| `Y` (+`y`) | ruined yurt, 3×3 cells | cylinder r 2.2, h 3.0, centre y +0.5 |
| `U` (+`y`) | whole yurt | cylinder r 2.3, h 4.0, centre y +0.8; red band (0.62, 0.2, 0.14) |
| `H` (+`_`) | ruined adobe hut, 2×2 | box 4.2 × 2.5 × 3.6 |
| `C`/`c` + `-` | broken cart along x / z | box 3.4 × 1.25 × 1.6, offset ±1 m toward `-` |
| `W`/`w` + `+` | overturned wagon along x / z | box 4.2 × 2.3 × 2.0 |
| `X` | chests, bales, sacks | box 1.7 × 1.05 × 1.3, yaw `((37c + 11r) % 60) − 30`° |
| `k` / `K` | small / big heal kit | none |
| `*` | caragana bush | none (visual only) |
| `A` / `O` | grazing horse / cow | none |

6.4.3 Wall merging: pass 1 finds horizontal runs of ≥ 2 cells per row and extends identical runs down; pass 2 merges leftover single cells down each column. Each rectangle becomes one wall centred on it; length = long side; direction 0° or 90°; thickness = short side (tall) or 0.8 (low) (G: `scripts/maps.gd:343-384`).
6.4.4 Walls sit at the lowest `base_height` of their two ends and middle. Box (len, h + 1, thick), centre y = (h + 1)/2 − 1 (1 m sunk) (G: `scripts/world.gd:351-396`).
6.4.5 Kut Tree (control only): extra obstacle at (0, 0), cylinder collider r 0.55, h 3.0, centre y +1.0; gold omni light at y 3.4 (range 8, energy 1.4) that turns to the owner's colour (G: `scripts/maps.gd:229-230`, `scripts/world.gd:399-421,547-552`).
6.4.6 Mirroring is off on all maps; the grids are already drawn symmetric.

**Per-map contents** (parsed from the grids; verify against the port):

| | Ötüken (olum, herkes) | Orhun | Ergenekon |
|---|---|---|---|
| Symmetry | x and z | x and z | asymmetric |
| Tall / low / fence boxes | 24 / 8 / 16 | 12 / 8 / 4 | 42 / 1 / 5 |
| Rocks / balbals / trees | 16 / 12 / 40 | 12 / 20 / 36 | 3 / 2 / 79 |
| Ruined yurts / yurts / huts | 8 / 4 / 4 | 4 / 4 / 4 | 2 / 1 / 1 |
| Carts / wagons / crates | 8 / 12 / 20 | 4 / 4 / 4 | 2 / 1 / 2 |
| Bushes / horses / cows | 36 / 8 / 4 | 24 / 8 / 4 | 6 / 3 / 3 |
| Small kits | (±35, ±21) | (±23, ±15) | (−47, −11), (17, 17) |
| Big kits | (±3, ±29) | (±3, ±33) | (−11, −11) |
| Whole yurts | (±49, ±29) | (±9, ±29) | (−3, −29) |
| Adobe huts | (±43, ±33) | (±19, ±27) | (11, 21) |

6.4.7 Ötüken merged walls: `#` at (±12, ±31) L8, (±21, ±23) L6, (±10, ±23) L4, and (±23, ±29), (±19, ±31), (±9, ±25) L2, all along x with thickness 2. `=` at (±9, ±11) L6 0° and (±11, ±8) L4 90°: four L-shaped low walls framing the centre.
6.4.8 Orhun merged walls: `#` at (±49, ±17) L14 0°, (±34, ±17) L4 0°, (±33, ±11) L10 90° (each khanate's fortress round its tuğ, with gates); `=` at (±43, ±6) L4 90° and (±11, ±9) L6 90°. Ergenekon: 42 tall boxes as ruined ramparts and one low wall at (−26, 1) L4.
6.4.9 Kurgans (x, z, R, H). Ötüken, west: (−36, −24, 4.0, 2.2), (−20, 0, 3.5, 1.6), (−29, −16, 5.5, 2.8), (−12, −16, 4.5, 2.4), (−36, 24, 4.0, 2.2), (−29, 16, 5.5, 2.8), (−12, 16, 4.5, 2.4), plus their x-mirror (14 total). Orhun: (0, 0, 4.4, 2.0); west (−30, −27, 3.5, 2.0), (−36, −20, 5.0, 2.6), (−16, −21, 5.0, 2.6), (−30, 27, 3.5, 2.0), (−36, 20, 5.0, 2.6), (−16, 21, 5.0, 2.6), plus x-mirror (13 total). Ergenekon: (−6, −22, 4.0, 2.5), (14, 20, 4.5, 3.0), (−30, 20, 3.5, 2.0), (−44, −24, 5.0, 2.6), (−24, −28, 5.0, 2.4), (−24, 6, 5.0, 2.6), (24, 22, 5.0, 2.4), (24, −26, 5.0, 2.6), (44, 20, 5.0, 2.4), (0, 22, 4.0, 2.0) (G: `scripts/maps.gd:61,116,172`).
6.4.10 Orhun flag homes: (−43, 0) team 0, (43, 0) team 1.
6.4.11 Ergenekon cart road: (−48, 0) → (−36, −12) → (−20, −12) → (−10, 6) → (6, 6) → (16, −10) → (32, −10) → (40, 4) → (48, 0). Segment lengths 16.97, 16.0, 20.59, 16.0, 18.87, 16.0, 16.12, 8.94; **total 129.5 m** (G: `scripts/maps.gd:175-176`).

### 6.5 Landmarks built in code
6.5.1 Orhun: a stele at (±54.5, ground, 0) (team 0 west) with a box collider 1.6 × 4.2 × 1.4 (centre y 2.0), yawed 90°: stone turtle, 3.3 × 1.3 × 0.42 slab, rounded crown, team-coloured ibex plate, 7 rune rows. Altars at (±39, 0), no collider. "Carved couples" (pairs of r 0.32 balbals) at (±46, ±12) with ±0.32 m z offsets. A ring of 12 stones round every kurgan at 0.75R. The Orkhon river: a 130 × 0.1 × 5 box at (0, 0.4, −46.5), colour (0.3, 0.5, 0.62, α 0.85), roughness 0.08, metallic 0.3, lined by 14 rocks at x = −60 + 9i, z = −43.5 − (i%3) × 0.7 (G: `scripts/world.gd:451-476,559-593`).
6.5.2 Ergenekon: smith's forge at (−52, 9) (emissive fire (1, 0.5, 0.15) × 3, omni range 6, energy 1.6); iron mountain of 20 boxes at z = −40 + 4.2i, skipping |z| < 2.5 for the pass, x 63–68, height 12–22, size 5–8 × 4–6, RNG seed 840, metallic 0.7, roughness 0.45; molten cleft (emissive 6 × 6 × 1.6 box at (65, 3, 0), colour (1, 0.42, 0.12), energy 2, omni at (61, 3, 0), range 12, energy 2); valley cliffs from x −66 to 62 every 4.5–6.5 m, height 9–17, rows at z +53…+56 and −42.5…−45 (seed 552, triplanar rock scale 0.12); torches every 3.6 m from d = 3 m, alternating sides 2.7 m off the road (1.6 m pole and flame); a 2 m rail fence every 3rd step on the other side, 1.05 m off the road, both skipped where blocked; wolf stone (a rock with a stone wolf) at (52, −10) (G: `scripts/world.gd:478-677`). Follow the numbers, not the "north" comment (19.6.1).

### 6.6 Environment and lighting
6.6.1 Sky: procedural; top (0.22, 0.42, 0.72), horizon (0.78, 0.74, 0.62), ground horizon (0.5, 0.45, 0.35), ground bottom (0.2, 0.18, 0.15), sun angle max 20°. Ambient from the sky at 0.8. Filmic tonemapping (G: `scripts/main.gd:199-230`).
6.6.2 Fog: colour (0.72, 0.7, 0.62), exponential density 0.0035, sky affect 0.15.
6.6.3 Sun: rotation (−48°, −35°, 0), default colour (1.0, 0.92, 0.8) replaced by the map's sun colour, energy 1.15. No lux or exposure is defined; match the look by eye under each engine's exposure.
6.6.4 Matches are always in daylight. The home screen blends to dusk over 1 s: sky (0.07, 0.1, 0.13), ambient 0.45, sun energy 0.3, sun colour (0.62, 0.72, 1.0), fog (0.13, 0.18, 0.25) (G: `scripts/main.gd:1105-1126`).
6.6.5 Per-map skies and fog are not in Godot; adding them is new art work **[DECIDE]**.

### 6.7 Ground and scenery look
6.7.1 Ground material: four ambientCG CC0 sets (grass Grass004 at 2.6 m, moss Ground037 at 2.2 m, soil Ground054 at 1.6 m, rock Rock030), each sampled at two scales (the larger rotated by (0.8, 0.6) and × 3.7) mixed by noise; macro noise (× 0.07, × 0.23) adds dry-gold patches (smoothstep 0.45–0.8); soil below y −0.2; triplanar rock on slopes by `1 − n.y` from 0.22 to 0.5; tints grass (0.92, 0.94, 0.72), dry (1.14, 1.0, 0.74), soil (0.46, 0.33, 0.24), road (0.95, 0.8, 0.62); roughness 0.92, specular 0.25, normal strength 0.9 (G: `shaders/ground.gdshader`).
6.7.2 Markings become decals in the ports: the sacred circle (two gold rings with 48 rune notches) at the control point, and shanyrak emblems at the camps. Godot painted them in the shader only because its renderer lacked decals (G: `shaders/ground.gdshader:5-6`).
6.7.3 Worn road: a sinusoid `z = 1.9 sin(x / 50 × π)` between camps on the Ötüken and Orhun grounds. On Ergenekon the worn track follows the cart road instead **[FIX]** (19.6.2).
6.7.4 Grass: grid spacing 0.58 m ± 0.26 jitter over the field + 1.5 m, RNG seed 1071. Excluded: camps (r < 3.1), the control-point centre (r < 1.9), obstacles (r + 0.25), walls (< 0.35), kits (1.1, +0.5 for big), slopes over ~42°, 85% of tufts within 0.9 m of the worn road, and the Ergenekon cart track (< 1.5 m). Mix: 12% feather grass at × 1.4 scale, tint (1.25, 1.18, 0.98); 33% drying (1.12, 1.0, 0.8); rest (0.95, 1.05, 0.85). Scale 0.75–1.25, height × 0.85–1.2. Three crossed 0.5 × 0.3 m cards with 5 cut blades, root colour (0.13, 0.16, 0.07) to tip (0.52, 0.54, 0.30). Wind sway `(sin 0.7t + 0.3 sin(2.7t + z)) × gust × h² × 0.16`, gust 0.6–1.0. Fade by shrinking into the ground 15–25 m from the camera. No shadows. Density 0 / 0.5 / 1.0 thins evenly from a shuffled list (G: `scripts/scenery.gd:64-158`, `shaders/grass.gdshader`).
6.7.5 Pebbles: 160 instances (90 on mobile), scale 0.08–0.32 (10% × 2.2); use all three generated meshes **[FIX]** (G: `scripts/scenery.gd:224-256`).
6.7.6 Kut Tree: crooked birch (trunk to 3 m, 5 limbs of depth 3 plus a leader), leaf cards 4 per tip at 0.8 m with a 7 × 7 oval-leaf pattern (35% gold), wishing rags in 5 colours between y 2.2 and 4.6, a ring of 14 ovoo stones at r 0.95, bark texture Bark007 (G: `scripts/scenery.gd:324-427`).
6.7.7 Yurt: radius 2.2, wall 1.5, top 2.75, door, shanyrak torus, 3.8 m tuğ pole; felt with a team-colour band and a ram's-horn ornament repeated 22×. Larch: 4 cone tiers from 2.6 m, trunk 7.2 m, gold if `seed % 5 == 0`. Birch: trunk 5.4 m, banded. Ruined yurt burnt if `seed % 3 == 0`. Balbal: carved face, cup in the right hand, left hand on the belt, sword (G: `scripts/scenery.gd:476-719`, `shaders/balbal.gdshader`, `shaders/felt.gdshader`).
6.7.8 Herd: horses (1 in 3 saddled, coat recoloured) and cows graze with neck and tail motion on a `0.35t + phase` cycle (G: `scripts/world.gd:192-202`).
6.7.9 Omni lights fade from 40 m over 8 m (G: `scripts/world.gd:414-416`).
6.7.10 World build order behind the loading screen: ground → grass and pebbles → obstacles and walls → Kut Tree, landmarks, camps, herd → static batching → navigation. Loading waits until the ground near both spawns and the centre is ready (G: `scripts/world.gd:27-58,112-128`).

---

## 7 Modes: control, CTF, escort, team deathmatch, free-for-all

### 7.1 Roster and match flow
7.1.1 Offline: the human (team 0) + 4 ally bots (ally profile) vs 5 enemy bots (chosen difficulty) (G: `scripts/match.gd:117-124`).
7.1.2 Bot heroes are drawn at random from all **12** heroes. The ally pool excludes the human's hero. The enemy pool excludes nothing, so mirror heroes across teams are allowed. Heroes are unique within a team (G: `scripts/match.gd:149-155`).
7.1.3 Menu demo: 2v2 Normal bots behind the home screen (G: `scripts/match.gd:125-129`).
7.1.4 Respawn: human 5 s, bot 6 s. On respawn: statuses cleared, pools refilled, 1.5 s invulnerability, Sole Survivor flag reset, placed at a random slot (G: `scripts/match.gd:601,1182-1194`).
7.1.5 Hero change: while dead, the pick applies at respawn; while alive within 10 m of your home spawn, it is instant. It resets ult to 0. The ports enforce uniqueness within a team on change and implement online hero change **[FIX]** (19.5.6) (G: `scripts/match.gd:328-336`, `scripts/main.gd:1131-1135`).
7.1.6 Practice and tutorial: bots get no input and the match never ends (G: `scripts/match.gd:79,366-367,1252`).
7.1.7 Shared objective rule: hidden and swallowed units never count on objectives; disguised units cannot touch flags (G: `scripts/match.gd:1148`, `scripts/mode_ctf.gd:48,56`).
7.1.8 Mode rules share one interface: `setup`, `update`, `time_left`, `hud`, `marks`, `goal_for`, `speed_mul`, `snap`/`apply` (network), `replica_tick`.

### 7.2 Control — Kut Ağacı (otuken)
7.2.1 Match time 360 s. Point = circle r 3.4 at (0, 0), 2D distance.
7.2.2 Counting: alive units that are not `hidden` or `swallowed`. Disguised and `under` units count.
7.2.3 Progress runs −100 (team 1) … +100 (team 0). One side alone: progress moves toward it at `16 + 6n` per second (n = that side's count). Both sides: frozen. Empty: drifts at 12/s back to the owner's ±100, or to 0 if unowned. Ownership flips only at ±100.
7.2.4 Score: the owner gains 1.4 %/s; 100% wins. While any enemy stands on the point, the owner's score is capped at 99%.
7.2.5 Timeout: higher score wins; equal scores → the current owner wins; no owner → draw.
7.2.6 Derived checks: one hero claims a neutral point in ≈ 4.5 s and flips an enemy point in ≈ 9.1 s; five heroes claim in ≈ 2.2 s; an uncontested hold from 0 to 100% takes 71.4 s.
7.2.7 On capture: feed line, banner, gong, ring effect, tree light and ground circle recoloured. Bot goal: point + personal offset (G: `scripts/match.gd:28-31,1144-1179,1210-1248`).

### 7.3 CTF — Tuğ Kapma (orhun)
7.3.1 Rounds of 180 s. First to **2 round wins**; at most 5 rounds (drawn rounds count); 4 s break, then everyone respawns at camp (G: `scripts/mode_ctf.gd:7-13,188-217`).
7.3.2 Touch radius 1.5 m (pick up and return). Score: within 2.1 m of your own home while your own flag is at home (not carried, not dropped).
7.3.3 Carrier speed × 0.85. The flag drops where the carrier dies or becomes hidden or swallowed. Your own team touching a dropped flag returns it; the enemy touching it picks it up again; auto-return after 12 s.
7.3.4 Per-unit check order each tick: return own dropped flag → seize enemy flag → score.
7.3.5 A round that times out is a drawn round. After round 5, most round wins takes the match; equal = draw.
7.3.6 The UI text "best of three" becomes "first to 2 rounds" **[FIX]** (19.4.4).
7.3.7 Visuals: home disc r 2.1 (team colour, α 0.4), always visible. Tuğ: 3.2 m pole, gilded tip, 9-strand black and white horse tail, 0.78 × 0.55 team banner, omni (range 4, energy 1.2). Carried 0.3 m up, 0.35 m behind, 0.45 m left, tilted 0.35 rad; a dropped tuğ spins at 0.6 rad/s (G: `scripts/mode_ctf.gd:31,222-259`).
7.3.8 Bot goals: carrier → own home; everyone chases an enemy carrier holding our flag, or goes to our dropped flag; with a friendly carrier out, escort it; otherwise raiders attack and the rest guard 2.5 m in front of home. Raider = random offset y > 0, **or the hero is a Wolf kit**, because Godot's `speed > 5` alternative never triggers **[FIX]** (G: `scripts/mode_ctf.gd:118-130`).

### 7.4 Escort — Göç (ergenekon)
7.4.1 Attackers are always team 0; offline the human is always the attacker (G: `scripts/mode_escort.gd:13-22`).
7.4.2 Start time 240 s. Checkpoints at 30% and 62% of the road (38.85 m and 80.29 m); each adds 90 s: `deadline = max(deadline, now) + 90`. There are **2 checkpoints**, not 3 **[FIX]** (19.4.4).
7.4.3 Escort radius 4.0 m (2D, from the cart's road point). Speed with 0 / 1 / 2 / 3+ attackers: 0 / 0.95 / 1.1 / 1.25 m/s. Any defender within 4 m stops it.
7.4.4 The cart heals attackers within 4 m by 12 HP/s.
7.4.5 Rollback: after 10 s with no attacker in range, the cart rolls back at 0.4 m/s, never past the last checkpoint reached.
7.4.6 Overtime: at the deadline, if an attacker is in range, overtime starts; it ends 3 s after the last attacker leaves.
7.4.7 Win: attackers at the end of the road; defenders when time (and overtime) runs out.
7.4.8 Shown score: attack = 100 × distance / length; defence = 100 × time_left / 240 (can exceed 100).
7.4.9 Derived checks: the full road at 1.25 m/s takes 103.6 s, at 0.95 m/s 136.3 s; best-case total time 420 s.
7.4.10 Cart: two-wheeled kağnı, wheel radius 0.62 (spin = distance / 0.62); two oxen with 4 jointed legs (stride `+= moved × 2.6`, swing 0.42 rad); collider a kinematic box 3.0 × 1.9 × 1.9 at local (−0.1, 1.0, 0) that blocks heroes and shots (the oxen do not); faces along the road using points 1.2 m ahead and behind. Lantern and ground ring: grey idle (0.85, 0.82, 0.76), gold contested (1, 0.78, 0.25) with a pulse, attacker colour moving, defender colour rolling back. Fire omni range 6, energy 1.6; sparks every 0.25 s moving, 0.6 s still (G: `scripts/mode_escort.gd:350-511`).
7.4.11 Route: ground ribbon 2.3 m wide, sampled every 0.4 m, 0.1 m above ground, edge lines at 0.72–0.92 of the half-width, chevrons every 2.2 m sliding at 0.35 on the part still to go, done colour = attacker (α 0.85), to-go gold (1, 0.84, 0.4, 0.95), a bright band ±1.2 m at the cart. Start and end arches: 3.2 m pillars at ±1.9 m, 4.4 m beam at 3.45 m, team banners. Checkpoint posts: 2.2 m pillars whose lamps light in the attacker colour when reached (G: `scripts/mode_escort.gd:266-340`, `shaders/route.gdshader`).
7.4.12 Bot goals: attackers → cart + offset × 0.45; defenders → the road point 3.5 m ahead + offset × 0.6.

### 7.5 Team Deathmatch — Ölüm Maçı (olum)
7.5.1 480 s; first team to **30** kills (sum of kills) wins; at timeout more kills wins; equal = draw. Bot goal with no target: enemy spawn × 0.35 + offset × 1.6 (x ≈ ±17.5) (G: `scripts/mode_deathmatch.gd:5-65`).

### 7.6 Free-for-all — Herkes Herkese (herkes)
7.6.1 **8** heroes, each its own side (team = unit index; the human is 0), drawn from the 12. 420 s; first to **20** kills. A shared top score has no leader, so a tie at 20 does not end the match; a tie at timeout is a draw (G: `scripts/mode_ffa.gd:7-42`).
7.6.2 Spawns: 16 candidates, 12 on an outer ellipse with radii (39.2, 24.5) and 4 inner with radii (16.8, 12.6), at 45°-offset angles, each snapped to the nav mesh within 8 m. A respawn takes the spot with the largest `nearest living hero distance + random(0, 6)`, facing the centre (G: `scripts/match.gd:200-222`).
7.6.3 No spawn healing. Bots hunt the nearest living hero and never retreat home.
7.6.4 FFA is **offline only** in v1; the PLAYER MATCH button is hidden for it (G: `scripts/match.gd:1295-1301`).

### 7.7 Statistics
7.7.1 Saved on the device at the end of real matches (not the demo or tutorial): career matches, wins, losses, draws, kills, deaths, assists, damage dealt, healed, best streak, time; per hero matches, wins, kills, deaths, time; per mode matches, wins (G: `scripts/stats.gd:7-65`).
7.7.2 The end table sorts by team, then kills (G: `scripts/main.gd:976-977`).

---

## 8 UI, HUD and menus: one canvas, about twenty screens

### 8.1 Canvas, fonts, palette and widgets
8.1.1 Virtual canvas **1280×720**, stretched by height with the width expanding (UE: DPI curve keyed on the short side = 720; Unity: CanvasScaler "Scale With Screen Size", reference 1280×720, match = 1). Landscape only (sensor landscape), screen kept on. On phones a safe-area rectangle (`safe`) bounds every edge-anchored element (G: `project.godot:27-32`, `scripts/screen.gd:342-353`).
8.1.2 Godot draws every screen in immediate mode with a per-frame hit-rectangle list. The ports use retained widgets (UMG/CommonUI; UI Toolkit), but keep the **string-id button dispatch** (`on_button("tab:play")` etc.) as an event bus, so the screen logic and tests carry over. Buttons fire on release only when release and press land on the same id; later-drawn items win the hit test (G: `scripts/screen.gd:388-389,2480-2484,2606-2614`).
8.1.3 Fonts (all SIL OFL, all with Turkish letters): body Inter Variable at weight 460 with tabular figures; labels and buttons Rajdhani Bold with tabular figures; titles "Otuken Orkhon" (the project's own display font, chisel-cut capitals on a 6×14 grid, lowercase mapped to capitals with i→İ, ı→I, plus the 73 Orkhon runes U+10C00–10C48 from Noto Sans Old Turkic). Rule: bold text ≥ 26 px uses the title face at 95% of the asked size; smaller bold uses Rajdhani; non-bold uses Inter (G: `scripts/screen.gd:91-118,358-372`; `tools/font/build_orkhon_display.py`).
8.1.4 Palette:

| Name | Hex (alpha) | Use |
|---|---|---|
| NIGHT | #0B181A | loading background, page dimming |
| FELT | #14282B @94% | panels, tiles |
| FELT2 | #1F3D42 @96% | selected tile, rows |
| BONE | #F0E6D1 | main text |
| ASH | #8C9EA1 | secondary text |
| GOLD | #E8B54A | accent, primary buttons |
| INK | #1A1205 | text on gold |
| LINE | #F0E6D1 @16% | 1 px frames |
| RED | #FF5C47 | danger, enemy team, kills |
| ULT_COL | #FF9933 | ultimate charge ring |
| ARMOR_COL | #FFAD38 | armour blocks |
| SHIELD_COL | #80EDF2 | shield blocks |
| OVER_COL | #73FFB8 | overhealth |
| Team 0 | #40D9CC | Tengri's Host; FFA "you" |
| Team 1 / FFA 1–7 | #FF5C47 | Erlik's Horde; FFA rivals |
| HUD card | #0A171A @75–92% | HUD cards |
| Dark card | #0F2124 | news card |
| Hover tile | #1A3438 @94% | hover |
| Modal backdrop | #05080D @78% (70% behind the layout editor) | modals |
| OK green | #73F280 | talking, progress, new-player card |

Source: G: `scripts/screen.gd:7-16,221-223`, `scripts/data.gd:10`.

8.1.5 Hero accent colours: Alp #E8B54A, Asena #C3CCD6, Mergen #9BE37A, Umay #F6E6B8, Tepegöz #B5834F, Albastı #FF9A6A, Şulmus #B98AFF, Erlik #E0566E; Bozkurt #8FA9BC, Ülgen #8FD6FF, Şahmaran #5FD38A, Kara Kam #D9A441 [U] (G: `scripts/data.gd:43-64`; U: `HeroDb.cs`).
8.1.6 Widgets:
- `button`: rectangle; GOLD fill when primary, FELT2 when selected, else #1F3D42 @85%; 12% lighter while pressed; GOLD frame (2 px when selected) or LINE 1 px; centred bold label, INK on primary, BONE otherwise; default label 20 px.
- `sbutton`: parallelogram leaning right with a 10 px skew; normal #14282B @82%; selected #29484D @92% with a 3 px gold underline; +10% on hover, −10% while pressed.
- `stext`: text with a 1.5 px black shadow @55% for HUD text over the game.
- `label`: 12 px section label with a 4 px NIGHT outline. `rule`: gold line with a centre diamond. `spinner`: ring with a 1.8 rad gold arc turning at 5 rad/s.
- `token`: round hero portrait in a coloured ring. Ability icons: white SVG, tinted when drawn.
- Slanted buttons and health blocks need a skew material (UMG) or a custom mesh `VisualElement`/Painter2D path (Unity); 9-slice images cannot do it.
(G: `scripts/screen.gd:277-279,392-399,683-687,806-809,1222-1232,1420-1422,2077-2107`.)
8.1.7 Touch scale: menu buttons × 1.3 in touch mode. Touch mode is on for mobile builds, an `OTUKEN_TOUCH=1` switch, or after any touch. Hover exists only outside touch mode (G: `scripts/screen.gd:89,1213-1218,2560-2561`).
8.1.8 No gamepad support and no focus navigation exist in Godot. The ports may add gamepad later, but v1 parity does not require it **[DECIDE]**.

### 8.2 Screens
8.2.1 State machine: LOADING → MENU (with a 2v2 bot demo behind it) → LOADING → PLAYING ↔ PAUSED → ENDED → MENU. Builds with a backend put a sign-in gate (login, then sign-up for new players) in front of MENU (G: `scripts/main.gd:4,86-191`).
8.2.2 First launch with no saved name: generate "Alp/Bögü/Kaya/Tonga/Bilge/Ilteriş/Toygar/Ayaz" + two digits, and open Settings → Game. First hero is **Bozkurt** (U commit a31a7d0).
8.2.3 Loading: full-screen NIGHT; mode name in upper case 30 px BONE centred at 42% height − 70; map name 16 px GOLD; bar min(520, 60% vw) × 10 (background #1F393D, GOLD fill, LINE frame); "Raising the steppe… NN%" 13 px ASH. Progress: world build 0–60%, ground readiness up to +30%, nav mesh +10%, 20 s timeout (G: `scripts/screen.gd:468-480`, `scripts/main.gd:676-702`).
8.2.4 Login backdrop (opaque): sky gradient #04090E → #122B33 to a horizon at 68% vh, ground #050D0F, 140 twinkling stars, two ridges (#0D1F24 far, #050E11 near), the emblem centred right of the card (≤ 520 px, hidden under 140 px) with a 14-ring halo, a dark gradient over the left 62%, 46 rising embers, top and bottom rune friezes (Orkhon runes 20 px, GOLD @20%, scrolling 14 px/s in opposite directions between GOLD @14% lines) (G: `scripts/screen.gd:612-679`).
8.2.5 Login card: `ts` = 1.12 on touch; width min(470·ts, 50% safe width) at x = safe.x + max(40, 6% safe width). Above it the logo (emblem + "ÖTÜKEN" at 78 px, 56 px on short or touch screens, 44 px when tight), a gold rule and the tagline (15 px). Card #0D1C1F @88% with a 3 px GOLD top strip. Top right: language button and, on PC only, QUIT GAME. Card heights: login 420, signup 400, email 420 (sign-in) / 470 (sign-up), check 420, forgot 340, reset 450 (G: `scripts/screen.gd:548-606,899-907`).
8.2.6 Login page: title 28 px; Google button (white, four-colour G, 54·ts tall); Apple button (black). In Godot Apple is disabled with "SOON"; **the iOS ports must ship working Sign in with Apple** **[FIX]** (19.7.2). Then an "or" divider, CONTINUE WITH EMAIL (46·ts), status text (red, gold for offline) with TRY AGAIN, the new-player line, and the legal line with tappable Terms and Privacy links. While busy: spinner, "Signing in…", CANCEL (G: `scripts/screen.gd:690-734`).
8.2.7 Email sub-pages: "email" (SIGN IN / SIGN UP tabs; Email, Password, Password again); "check" (code field + VERIFY, "I CONFIRMED, SIGN IN", resend link with a 60 s countdown); "forgot"; "reset". Validation: e-mail contains "@" and "."; password ≥ 8 characters; passwords match. Every card has "‹ BACK" top right. Fields: Inter 18 px, #050F12 @90%, GOLD @70% 1 px border (2 px full gold on focus), 14 px side margins, 42 px tall, correct phone keyboard type, Enter submits (G: `scripts/screen.gd:936-1120`).
8.2.8 Sign-up: "CHOOSE YOUR NAME", "Signed in as <e-mail>", avatar circle (r 34·ts) with CHOOSE AVATAR, name field (Rajdhani 20 px, max 20 characters, 48·ts tall, pre-filled from the device name or the e-mail start if valid), rule text red while invalid, gold ENTER ÖTÜKEN (56·ts), small SIGN OUT (G: `scripts/screen.gd:812-869`).
8.2.9 Top bar (56 px): NIGHT @55%→0 gradient; left logo (38 px) + "ÖTÜKEN" 30 px, replaced by a slanted "‹ BACK" on sub-pages; tabs HOME / HEROES / STATISTICS (17 px PC, 22 px touch with the whole bar height tappable; active BONE with a 3 px GOLD underline, inactive ASH); right SETTINGS, FEEDBACK and a language toggle showing the *other* language (slanted, 13 px / 30 px tall PC, 16 px / 44 px touch) (G: `scripts/screen.gd:1235-1269`).
8.2.10 Home: shading NIGHT 72%→0 on the left half, 0→62% on the right 38%, 0→70% over the bottom 45%. News card top left, min(340, 30% vw) × 92, #0F2124 @78%, 4 px GOLD left edge, slanted "NEW" tag. New-player card (until the tutorial is done): 96 px, green left edge, "New to Ötüken?", gold "Start the tutorial", "×" dismiss (G: `scripts/screen.gd:1272-1298`).
8.2.11 Home hero block bottom left: "ROLE · NNN HEALTH" 13 px GOLD; hero name in the title face 64 px (vw ≥ 1100, else 52), shrunk in 4 px steps to ≥ 36 to fit 42% vw; title 16 px ASH; six 40×40 kit tiles 46 px apart (fire, alt, skill, skill2, ult, passive). On a hero change the name slides in from −40 px, ease-out cubic, 0.35 s, fading in (G: `scripts/screen.gd:1302-1321`).
8.2.12 PLAY button bottom right: width clamp(21% vw, 230, 290) × 1.08 on touch; height 78·ts; 32 px from the safe right edge, 26 px from the bottom; gold parallelogram with a 16 px skew; pulse halo `sin(2.4t)` growing the shape 3–5 px at α 0.18–0.28; white 26 px shine band @18% sweeping at 260 px/s; label "OYNA"/"PLAY" in the title face sized so capitals fill ≈ 70% of the height; "Mode · Map" above (13·ts shadowed); "ENTER" hint on PC. Footer "v<version> · <engine> · …" plus "H hide interface", 10 px ASH @70%. H hides all UI except "H show interface"; any tap restores (G: `scripts/screen.gd:505-509,1325-1360`).
8.2.13 Sun Dais (3D behind the menus): three round stone steps, sun/rune top, turquoise rhombus band, six brazier pillars at ±62°/±112°/±158° with flickering lights, four swaying banners, a low wall, rune text "𐱅𐰭𐰼𐰃 ⁚ 𐰇𐱅𐰜𐰤" (Tengri ⁚ Ötüken); per-hero ambient particles. Dusk lighting (6.6.4). Hero at screen centre, 6.6 m. Living idle: per-hero breath period, breath size and glance, plus a bag of three moves every 6–12 s. Pick greeting per hero (Alp flourish, Asena howl, Mergen draw, Umay bless, Tepegöz loom, Albastı lean, Şulmus beckon, Erlik raise; Bozkurt howl, Ülgen raise, Şahmaran lean, Kara Kam bless **[DECIDE]** for the 4 new heroes). Pick intro ≈ 0.6 s: scale from 0.9×, rise from −0.35 m (back ease-out), turned away then facing the camera; 5 m omni flash in the hero colour fading over 1.4 s; braziers flare. Drag to turn 0.01 rad/px; after 5 s idle ease back with a ±40° sway at 0.7 rad/s. Zoom: wheel × 0.9 per notch, pinch; range 0.35–1.5, reset on page change; zooming in raises the aim to 86% of hero height (G: `scripts/showcase.gd`, `scripts/showcase_pose.gd:10-21`, `scripts/main.gd:757-763,1100-1102,1140-1265`).
8.2.14 Play page: NIGHT @82%; "HOW DO YOU WANT TO PLAY?" 22·ts; two columns min((W − 24)/2, 520). Left: GAME MODE list of 5 rows (56·ts; selected #29484D with a 5 px gold bar; mode name upper case 17·ts, map 12·ts gold) and YOUR HERO squares (min(64·ts, fit), gold frame on selected; **12 heroes in two rows of 6** on narrow screens). Right: RIVAL STRENGTH (Easy / Normal / Hard, TR Kolay / Normal / Zor), big gold pulsing VS BOTS (84·ts), PLAYER MATCH (60·ts, hidden for FFA). Enter = start (G: `scripts/screen.gd:1365-1416`).
8.2.15 HEROES page: left strip NIGHT @88%, "CHOOSE YOUR HERO" 12 px ASH, 2-column grid of cards (54 px tall, 8 px gap; 21 px token, name 18 px, role 11 px GOLD; 12 cards must fit 720 px: 6 rows × 62 px = 372 px), the PC/phone control help below if it fits. Right panel min(430, 33% vw), FELT + LINE: "ROLE · HP", token + name 36 px (28 if needed), title, lore, six ability rows (slot label 10 px GOLD, 26 px icon, name 14 px, description 11 px ASH), STORY (42%) and gold SELECT (58%, back to home). 3D hero centred in the gap at 3.4 m (G: `scripts/screen.gd:1425-1477`).
8.2.16 Story panel 760×640: role, token, name 34 px; "STRONG AGAINST" (#8CFF99) and "WATCH OUT FOR" (RED) with counter tokens (2.7); title; "IN THE MYTHS" story 14 px; "HOW TO PLAY" tips; "Difficulty: ●●○"; gold CLOSE (G: `scripts/screen.gd:3507-3546`).
8.2.17 STATISTICS page: NIGHT @90%. Left "CAREER", 12 tiles in 3 columns, 74 px (FELT, 3 px left bar gold on the first three, 11 px ASH label, 28 px value): matches, wins, win rate, takedowns, deaths, K/D, assists, damage dealt, healing, best streak, time played, losses/draws. Right: hero table (rows 40 px at 44 px pitch; Matches / Win rate / Takedowns / K/D at x + 220/300/380/460; drop columns that do not fit; the most-played hero gets FELT2, a gold edge and ★; 12 rows must scroll or fit) and five mode cards "N · win%" (G: `scripts/screen.gd:1125-1196`).
8.2.18 Match start: banner 440×72 at 20% vh (#0A171A @80%), title 30 px BONE, subtitle 13 px ASH, shown 2.8 s, fading over the last 0.6 s; per-mode text (tutorial, ctf, dm, ffa, escort attack/defend, control); horn; mouse captured. First match in each mode: "how to win" note for 12 s. First three online matches: proximity-voice note for 9 s (G: `scripts/screen.gd:1818-1824`, `scripts/main.gd:290-320,918-921`).
8.2.19 Pause: HUD stays under #081112 @80%. Panel 420×362: "PAUSED" 40 px; RESUME (gold, 52 px); SETTINGS and FEEDBACK side by side; LEAVE MATCH. Developer accounts: "ADMIN / TEST (F9)" under the panel. Online: a 300 px "Voices" list with each player's mic state and MUTE/MUTED. Offline pause freezes the simulation; online pause does not (G: `scripts/screen.gd:2347-2389`).
8.2.20 In-match hero picker (spawn area only; the game keeps running): band at 10–72% vh (#081112 @60%), "CHANGE HERO" 34 px, the note "You are in your spawn area: the change is instant.", cards for your side's heroes (width min(180, fit), height 1.25 × width, 14 px gap, selected 3 px gold frame), BACK. Closes automatically when you leave (alive and within 10 m of spawn) (G: `scripts/screen.gd:2394-2418`, `scripts/main.gd:1131-1135`).
8.2.21 Death overlay: card 320×76 at 40% vh ("FALLEN" 32 px, "Back at camp in N" 14 px); above it "Taken down by Name (Hero)" with the killer token in RED lightened 30%; a row of hero cards to pick the next spawn (64 px touch, 54 px PC), **offline and online** in the ports (G: `scripts/screen.gd:1828-1859`).
8.2.22 End screen: dim #081112 @82%; panel min(660, vw − 40) × min(vh − 40, 600); "VICTORY" GOLD / "DEFEAT" RED / "DRAW" BONE at 60 px; subtitle with the final score (claim % in control); scoreboard HERO | K | D | DAMAGE | HEALING at 0 / .5 / .6 / .7 / .85 of the width, rows ≤ 26 px with a 3 px team bar, token, name (bold gold "(you)"), hero name 11 px ASH; sort team then kills; 10 rows, 8 in FFA. Buttons REMATCH (gold) and CHANGE HERO. CHANGE HERO opens the **Play page** with the hero row focused, not the home screen **[FIX]** (19.4.8) (G: `scripts/screen.gd:2426-2475`).
8.2.23 Tutorial (always on the open Ötüken field): steps move (8 m), look (4 rad of turning), jump, fire (3 hits on a dummy 7 m ahead), alt, skill, skill2, ult (meter filled for you), takedown (dummy drops to 35%), done. A step advances when progress = 1 and it has run > 0.6 s, with a gong. Prompt card min(620, vw − 40) × 92 at safe.y + 96 (#0A171A @85%, GOLD @80% 1.5 px frame; "STEP n OF 9" 11 px GOLD; instruction 20 px; device hint 13 px; 4 px green progress bar); "Skip (F1)" 90×30. End card 210 px at 26% vh: "You're ready!", PLAY A MATCH (gold), Home (G: `scripts/tutorial.gd:8,53-85`, `scripts/screen.gd:2972-2998`).
8.2.24 Admin / test (F9 or pause button; developer role or higher): panel 460×590; God mode, No cooldowns, Full ultimate, FPS/perf overlay; Game speed 1 → 0.5 → 2×; Map/mode cycle; Ally bots 0–4 and Enemy bots 1–5 (on restart); Kill all foes; Restart match; CLOSE. Offline matches only. Localise its labels **[FIX]** (19.4.10). Role is checked on the server, never only on the client (G: `scripts/screen.gd:3577-3654`).
8.2.25 Feedback 640×560: type Bug / Idea / Other, five stars, multi-line text (Inter 16), SEND, CLOSE. Saved locally first, then inserted into the backend `feedback` table; with no backend it opens a pre-filled GitHub issue URL (G: `scripts/screen.gd:3447-3476,3841-3876`).
8.2.26 Avatar picker: 8-column grid (cell min(84, fit)) of **52 avatars**: 12 hero tokens, then 40 Orkhon-rune emblems on 8 palettes with notched rings. Index stored locally and on the account (G: `scripts/avatars.gd:1-76`, extended for 12 heroes).
8.2.27 Lobby "PLAYER MATCH" 760×560. Browser: tabs ROOMS ON THIS NETWORK / FRIENDS (n); up to 3 room rows with JOIN; ROOM PASSWORD + HOST (or HOST A LOCKED ROOM); JOIN BY ADDRESS (IP field, placeholder 192.168.1.20); CLOSE. Room view: 5 map buttons (host only); two team columns of 5 seats (token, GROUP / FRIEND / MUTE mini-buttons, ready ✓ or "…", empty seats "Bot"); SWITCH SIDE, READY, START / WAITING… (host), LEAVE; hero token row. Group and friend requests appear as YES/NO cards above the panel (G: `scripts/screen.gd:3056-3239`).
8.2.28 Android back: close the open panel; else sub-page → home; else toggle pause (G: `scripts/main.gd:582-591`).

### 8.3 Match HUD
8.3.1 Style: no backing plates, shadowed text, slanted 25-point health blocks. **No minimap.**
8.3.2 Health bar: blocks of 25 points (big) or 50 (over-head); gap 3 px / 1 px; parallelograms skewed 45% / 30% of bar height; fill order health (white; team colour over heads) → armour #FFAD38 → shield #80EDF2 → overhealth #73FFB8 past the end; empty blocks white @20% / @28%; drop shadow 1.5 px black @30% / 1 px @45%. PC only: ghost trail #FF8C73 @75% that waits 0.4 s, then drains at max(60, 3 × gap) points/s (G: `scripts/screen.gd:231-273,2299-2309`).
8.3.3 PC health panel (scale k = HUD size): base (safe.x + 24k, safe.bottom − 26k); avatar token r 28k at base + (28, −44)k; at x + 66k the hero name upper case 14k, total HP 40k (RED below 30%, pulsing toward BONE at 8 rad/s), "/ max +over" 15k, bar 260k × 14k (G: `scripts/screen.gd:2299-2326`).
8.3.4 Phone health panel: **top left**, under the pause/mic/hero buttons at (safe.x + 12, safe.y + 72 + 92k): token r 20, number 24 px, "/ max" 12 px, bar 200 × 12. Godot's code still draws it bottom left at (safe.x + 36, safe.bottom − 72) although HISTORY says it moved; follow HISTORY **[FIX]** (19.4.9).
8.3.5 PC ability tiles: three 60k tiles, 12k gaps, right edge at safe.right − 24k, order alt, skill2, skill. Bevelled hexagon (9k corner cuts), fill #0D1A1C @78%; ready: GOLD @16% wash (40% while held) and GOLD @95% outline; not ready: BONE @28% outline. Icon 78% of the tile, 35% while cooling. Cooldown: clockwise dark wipe (black @60%) from 12 o'clock with digits 22k (whole seconds, tenths under 2 s). Blocked (stunned, underground): red slash. Ready pop: +8% and a white flash over 0.22 s, only for cooldowns ≥ 3 s. Keycaps 20k tall, lit when ready (BONE @92%, INK text). **Keycaps show the current binding** (Godot hard-codes "E", "Shift", "Q") **[FIX]** (G: `scripts/screen.gd:2140-2172,2228-2266`).
8.3.6 PC ultimate: bottom centre, r 44k, centre safe.bottom − 26k − r. Charging: 7 px track (white @12%) filled clockwise in ULT_COL, icon @38%, percentage 20k ("%42" TR, "42%" EN). Full: gold disc, INK icon, white rim, lit keycap, breathing halo `sin(3t)`. On ready: expanding gold ring over 0.45 s (G: `scripts/screen.gd:2271-2294`).
8.3.7 Phone abilities: round buttons with backing #081112 @62% × opacity, icon at 1.12r; ring GOLD 3 px ready / BONE @30% 2 px otherwise; clock wipe with digits at 0.5r; held = gold fill + outer ring at r + 4; ready pop = ring expanding to 1.35r over 0.3 s. Phone ult: 6 px ULT_COL ring, percentage at 0.32r, gold disc + halo when full. Fire (RED ring) and jump (BONE ring): fill @45% held, @20% otherwise (G: `scripts/screen.gd:2068-2073,2185-2224`).
8.3.8 Crosshair: four 9 px arms with a 5 px gap, white @90% 2 px over black @50% 4 px, 1.6 px centre dot; only while alive (G: `scripts/screen.gd:1635-1643`).
8.3.9 Hit marker: an X from r0 = 8 (9 head or kill) to r1 = 17 (22 head, 24 kill) px; white body, GOLD head, RED kill; 3 px (4 px head or kill); pop 1.35× over 0.08 s; life 0.3 s (0.45 s kill); a kill adds a 30 px red ring (G: `scripts/screen.gd:1647-1661`).
8.3.10 Damage numbers (setting): hits on one target sum until a 1 s gap; drawn 2.75 m above the target rising 0.5 m/s; 34 px (42 head or kill), swelling 1.45× per hit over 0.12 s; BONE / GOLD head / RED kill; life 1.4 s (last 0.4 s fades); at most 12 (G: `scripts/screen.gd:161-199`).
8.3.11 Hurt flash: six edge bands RED @12%, fading over 0.45 s. Directional hit arcs: radius 16% of min(vw, vh); width 3–8 px and span ±10–18° scaled by damage fraction; RED @55% with an arrowhead; 1.2 s fade; hits from within 2 m merge; at most 6. Low-health vignette below 30%: five dark-red bands pulsing at 5 rad/s. Phone vibration 18 ms on a headshot, 45 ms on a kill (if enabled) (G: `scripts/screen.gd:300-335,1575-1583`, `scripts/main.gd:964-965`).
8.3.12 Score panel (top centre, no plate): width min(580, vw − 300), 64 px tall, at safe.y + 10; per side the team label 11 px ("TENGRİ'NİN ORDUSU (SEN)"), big value 26 px in team colour, 7 px slanted progress bar; centre timer "m:ss" 24 px and status 11 px. Per mode: control claim % (CONTESTED gold, CLAIMING %n, TREE UNCLAIMED, YOUR TREE / ENEMY TREE); CTF rounds won, tuğ states, ROUND n; escort route % and checkpoint n/2 (THE CART MOVES / CONTESTED / ROLLS BACK) plus a route bar; TDM takedowns, "First to 30 takedowns" (#9E998F); FFA your takedowns vs the leader's, "To 20 · you are #r of n", labels YOU / LEADER (G: `scripts/screen.gd:1691-1710`, `scripts/match.gd:1223-1248`, mode files).
8.3.13 Escort route bar: 6 px slanted track, attacker-coloured fill, checkpoint ticks 4 × 16, orange end dot, cart dot RED contested / team colour moving / BONE otherwise (G: `scripts/screen.gd:203-218`).
8.3.14 Objective markers: 10 px dark disc + 8 px coloured disc + 11 px label; off screen they clamp to a circle of radius 42% of min(vw, vh) (G: `scripts/screen.gd:1666-1676`).
8.3.15 Over-head info: small bar width clamp(total_max / 5, 36, 64), 6 px tall, 2.35 m above the unit; name 11 px in team colour lightened 35%; allies always; enemies within 22 m. Enemies drawn only with line of sight within 45 m, unless marked or revealed (diamond). Floating combat text 20 px. Online mic icons over heads (green pulsing while talking, crossed when muted) (G: `scripts/screen.gd:1595-1631,2941-2958`).
8.3.16 Alive counter "ours v theirs" 18 px at (safe.right − 12, y + 84) (G: `scripts/screen.gd:2330-2344`).
8.3.17 Kill feed from y + 112: rows 330 × 24 at 28 px pitch, #0A171A @75%, 3 px team strip on the right; text right to left "victim ▸ killer" in team colours with 9 px tokens; gold frame when you are involved; at most 5 rows, each 6 s (G: `scripts/screen.gd:1768-1792`, `scripts/main.gd:601-621`).
8.3.18 Takedown notices at 60% vh: "TAKEDOWN name" #FF6B57 or "ASSIST name" #BFE6E0; newest 20 px, older 14 px; takedowns within 4 s build DOUBLE / TRIPLE / QUADRA / PENTA / LEGENDARY; pop 1.25×, fade over 2.4 s; at most 3 lines plus "N takedowns this match" (G: `scripts/screen.gd:1864-1890`, `scripts/main.gd:643-653`).
8.3.19 Top-left buttons 52 × 52: pause "II" at safe + (12, 10); mic at +72 (online only; green while talking with a level ring and a "V" hint on PC); hero button at +72 or +132 with the mic (spawn area only, "H" hint and CHANGE HERO label); talking list from y + 144 (G: `scripts/screen.gd:1490-1491,1714-1747`).
8.3.20 Status chips at (safe.x + 12, y + 140): 20 px tall, #0A171A @80%, 11 px gold text, one per active status (18 kinds, keys `st_*`). On phones place them under the health panel (G: `scripts/screen.gd:2047-2058`).
8.3.21 Status screen effects: blind = white fill (3.10); nightmare, hidden, underground, swallowed = radial vignettes; astray = purple edges #9E61FF; swallowed = throbbing red edge plus a 460 × 96 card "X SWALLOWED YOU" with a countdown bar (G: `scripts/screen.gd:1988-2045`).
8.3.22 Notes and captions: mode note (600 × 84) and voice note (560 × 66) at safe.y + 96, the mode note waiting for the voice note; voice-line captions "Name: words" from 74% vh stacking up, 14 px or 17 px with a gold frame for ultimates (G: `scripts/screen.gd:3002-3052`).
8.3.23 Perf overlay: FPS and ms in #8CFF99 at ≥ 50 FPS, gold ≥ 30, red below; "Full" adds RAM / VRAM, draw calls / triangles and, on Android, battery and CPU temperature; at safe + (12, 72) in a match (G: `scripts/screen.gd:1902-1952`).
8.3.24 Over-head bars: project in screen space every frame (UMG WidgetComponent in Screen space, or a pooled manual projection; Unity `Camera.WorldToScreenPoint` into a pooled UI Toolkit layer). Cooldown wipes: material parameter (UMG) or Painter2D arc (UI Toolkit).

---

## 9 Settings and controls

### 9.1 Settings panel
9.1.1 Modal 660 × 640, title "SETTINGS" 30 px, six equal tabs at y + 62 (40 px tall): ACCOUNT, GAME, GRAPHICS, SOUND, VOICE CHAT, CONTROLS. Row pitch min(54, (h − 210)/7) from y + 122; label 15 px in the left 40%; controls from 42% width. Two row types only: choice rows (segmented buttons) and steppers (56 px "−" and "+" with a 16 px gold value). Bottom: a note line (red or ash; mic failure or echo note) and a gold CLOSE (G: `scripts/screen.gd:2812-2826,3271-3399`).
9.1.2 Storage: one settings file (Godot `user://settings.cfg`: section `game`, bindings under `controls/keys`, language under `ui/lang`). Clamp every value on load. Keep the key names in the ports (UE: `UGameUserSettings` subclass + SaveGame; Unity: JSON in `persistentDataPath`) (G: `scripts/settings.gd:7,95-203`).

| Tab | Setting | Key | Default | Range / options |
|---|---|---|---|---|
| Account | Your name | player_name | random "Alp42" style | text, max 16 characters, cleaned; claimed on the account when signed in |
| Account | Avatar | avatar | 0 | 0–51 |
| Account | Sign in | — | — | Google / Apple / e-mail, role shown, SIGN OUT, **DELETE ACCOUNT** [FIX] |
| Game | Camera | third_person | true | Third / First person |
| Game | Damage numbers | damage_numbers | true | Off / On |
| Game | Performance readout | perf | 0 | Off / FPS / Full |
| Game | Language | ui/lang | "tr" | Türkçe / English |
| Game | Play the tutorial again; OPEN THE LOG FOLDER (PC) | — | — | buttons |
| Graphics | Quality preset | quality | High on PC, Medium on mobile | Low / Medium / High / Custom (read-only) |
| Graphics | 3D resolution | render_scale | from preset | 50–100%, steps of 5 |
| Graphics | Frame limit | fps_cap | 0 (none) PC, 30 mobile | 30 / 60 / 90 / 120 / None |
| Graphics | Shadows | shadows | from preset | Off / Low / High |
| Graphics | Grass | grass | from preset | Off / Sparse / Full (0 / 0.5 / 1.0) |
| Graphics (PC) | Display | window_mode_v2 | 1 (borderless) | Window / Borderless / Full screen |
| Graphics (PC) | Window size | resolution | "" | 1280x720 … 3840x2160 stepper; sets windowed |
| Graphics (PC) | VSync | vsync | true | Off / On |
| Graphics (phone) | note in place of PC rows | — | — | "Lower 3D resolution and a 30 frame limit keep the phone cool and the battery lasting." |
| Sound | Master | volume | 0.8 | 0–100%, steps of 10 |
| Sound | Music | music_volume | 0.6 | 0–100% |
| Sound | Sound effects | sfx_volume | 1.0 | 0–100% |
| Sound | Hero voice lines | lines_volume | 1.0 | 0–100% |
| Sound | Ambience | ambience_volume | 0.6 | 0–100% |
| Sound | Mute in background | bg_mute | true | Off / On |
| Sound | Subtitles | subtitles_v2 | false | Off / On |
| Voice | Voice chat | voice_mode | "ptt" | Off / Push to talk / Open mic |
| Voice | Voice volume | voice_volume | 1.0 | 0–150% |
| Voice | Noise suppression | noise_sup | 1 | Off / Normal / Strong |
| Voice | Mic sensitivity | mic_sens | 1.0 | 50–250%, steps of 25 |
| Voice | Test mic | — | — | toggle; meter with a gold gate tick |
| Controls | Look sensitivity | sensitivity | 1.0 | 0.4–2.0×, steps of 0.1 |
| Controls | Invert vertical look | invert_y | false | Off / On |
| Controls | HUD size | hud_scale | 1.0 | 70–140%, steps of 5 |
| Controls (PC) | Key bindings | controls/keys | see 9.3 | rebind panel |
| Controls (touch) | Button opacity | button_opacity | 0.8 | 30–100% |
| Controls (touch) | Gyro aiming / speed | gyro / gyro_sens | false / 1.0 | Off / On; 0.25–3.0×, steps of 0.25 |
| Controls (touch) | Vibration | vibration | true | Off / On (40 ms buzz on change) |
| Controls (touch) | EDIT BUTTON LAYOUT | touch_layout | {} | editor (9.4) |

Source: G: `scripts/settings.gd`, `scripts/screen.gd:3271-3762`.

### 9.2 Graphics presets
9.2.1 Godot presets `[render_scale, shadows, grass]`: Low [0.67, 0, 1], Medium [0.85, 1, 1], High [1.0, 2, 2]. Changing render scale, shadows or grass by hand re-matches a preset or switches to Custom (G: `scripts/settings.gd:66-88`).
9.2.2 3D resolution never exceeds **1080 rows**; the HUD stays native (G: `scripts/settings.gd:269-279`).
9.2.3 Shadows Low = one 35 m orthographic cascade, 1024 atlas; High = 60 m, two splits, 2048 atlas.
9.2.4 The ports keep the three named presets and the same five user rows, mapping them to engine tiers in 18.2.8 and 18.3.9. Phones default to Medium and 30 FPS.

### 9.3 Keyboard and mouse
9.3.1 Defaults: forward W, back S, left A, right D, jump Space, skill E, skill2 Left Shift, ult Q, hero H, talk V. Arrow keys always move too. LMB fire (when the mouse is captured), RMB alt (G: `scripts/settings.gd:29-35`).
9.3.2 Rebind panel: 520 px wide, rows 44 px apart; click a row, press a key; Esc cancels; "Reset to defaults". Store physical key codes. UE: Enhanced Input player-mappable keys; Unity: Input System `PerformInteractiveRebinding` with overrides saved as JSON.
9.3.3 Fixed keys: menu H hide UI, Enter PLAY / start, Esc home; match Esc or P pause, F1 skip tutorial, F9 admin. A click while the mouse is free hits pause / skip / hero, or captures the mouse (G: `scripts/screen.gd:2615-2647`).

### 9.4 Touch controls and the layout editor
9.4.1 Buttons are sized and placed in **millimetres** from the bottom-right safe corner:

| Button | Diameter | Default centre (x, y mm) |
|---|---|---|
| fire | 13 | (−21, −19) |
| jump | 9 | (−9.5, −9.5) |
| alt | 9 | (−9, −26) |
| skill | 9 | (−35.4, −20.3) |
| skill2 | 9 | (−29.9, −30.4) |
| ult | 10.5 | (−18.4, −33.8) |

Source: G: `scripts/screen.gd:17-29`.

9.4.2 px/mm = min(vw, vh) / (screen short side in mm from DPI, clamped 50–220 mm). A PC testing the phone layout pretends to be 68 mm tall. Radius = mm/2 × px/mm × hud_scale × button scale; centre = safe bottom-right + pos_mm × px/mm × hud_scale, clamped to the safe area (G: `scripts/screen.gd:1503-1536`).
9.4.3 Touch routing: a new touch goes to pause / skip / hero / mic if it lands on them; else to the nearest button within radius + 2 mm; else, if x < 42% vw and no stick is active, it becomes the **floating move stick** (origin where the thumb lands); else it becomes the look finger. Each finger keeps the control it first took (G: `scripts/screen.gd:2496-2515,2650-2701`).
9.4.4 Stick: 20 mm; dead zone 12% of radius; the origin follows a thumb that slides past 1.4× radius; drawn as a white @45% ring with a 4.5 mm knob; a faint hint ring at (22, −22) mm from the bottom-left for the first 15 s of a match.
9.4.5 Fire is held while the finger is down, and dragging the fire finger also turns the view. Alt repeats while held. Phone mic is tap to talk, tap to stop.
9.4.6 The engines' built-in fixed joysticks are not enough: build a custom multi-touch input widget in both ports (UE: `UUserWidget::NativeOnTouch*` routing; Unity: `EnhancedTouch` with finger ownership).
9.4.7 Layout editor (Settings → Controls → EDIT BUTTON LAYOUT): backdrop dim 70%; move zone (left 42%) tinted #40D9CC @6% with "MOVE", "LOOK" on the right; each button drawn with its icon; selected = GOLD 4 px ring; buttons closer than 2 mm to a neighbour = RED ring. Toolbar min(vw − 40, 980) × 104 with nine 52 px cells: "−", "SIZE nn%", "+", "◐ −", "◐ +", LARGE (toggles HUD scale 1.3 / 1.0), RESET, DONE (gold). Drag snaps to 0.5 mm, clamped to the safe area; size 0.7–1.6 in 0.1 steps; saved when the finger lifts; RESET clears the layout, HUD scale 1.0, opacity 0.8. Stored as `{key: [x_mm, y_mm, scale]}` (G: `scripts/screen.gd:2838-2903,3736-3744`).

### 9.5 Accessibility
9.5.1 Present: subtitles, HUD size 70–140%, button opacity, damage numbers toggle, invert Y, vibration toggle, mute in background, tabular figures.
9.5.2 Missing in Godot and recommended for the ports **[DECIDE]**: colour-blind team colours (turquoise/red is fairly safe, but add a palette option), text size, crosshair options.

---

## 10 Localisation

10.1 Two languages, `tr` (default) and `en`. Lookup: current language → English → the key itself (G: `scripts/loc.gd:6-9,265-297`).
10.2 About 400 keys per language in G: `scripts/loc.gd:12-136` (EN) and `:137-261` (TR). **Export them to CSV by script; do not retype.** Import into a UE String Table and a Unity Localization String Table Collection with the same keys.
10.3 Key groups to carry: pitch/home, tabs, ability slots, status chips (18 `st_*`), swallow, feed, control, CTF, escort, DM/FFA, modes/help, lobby/net (about 55 `net_*`), tutorial (with `_pc` and `_touch` variants), stats, story, voice, settings, keys, layout editor, feedback, login, e-mail, account, match flow.
10.4 Placeholders `%s`, `%d`, `%.1f` become `{0}`, `{1}` (UE `FText::Format`; Unity Smart Strings).
10.5 `tk_multi` ("DOUBLE|TRIPLE|QUADRA|PENTA|LEGENDARY" / "ÇİFTE|ÜÇLÜ|DÖRTLÜ|BEŞLİ|DESTANSI") is split into five keys.
10.6 Turkish upper case maps i → İ and ı → I (UE `FText::ToUpper` under culture "tr"; .NET `ToUpper(new CultureInfo("tr-TR"))`). Never upper-case with the invariant culture.
10.7 Percent: "%42" in Turkish, "42%" in English (UE `FText::AsPercent` with "tr-TR"; Unity a `pct()` helper).
10.8 Data texts (hero names, titles, lore, ability names and descriptions, stories, tips, voice lines, map names, mode names, map descriptions) are `{tr, en}` pairs in G: `scripts/data.gd`, `abilities_data.gd`, `hero_story.gd`, `voice_lines.gd`, `maps.gd`. Export them too. The 4 Unity heroes take their texts from U: `Heroes/*.cs` and `HeroDb.cs`.
10.9 Team names: "Tengri's Host" / "Tengri'nin Ordusu"; "Erlik's Horde" / "Erlik'in Ordası".
10.10 Representative pairs to verify after import: PLAY / OYNA; RIDE OUT / ATLAN!; FALLEN / DÜŞTÜN; "Back at camp in %d" / "%d sn sonra obaya dönüyorsun"; VICTORY / ZAFER; DEFEAT / YENİLGİ; DRAW / BERABERE; K / ÖLDÜRME; D / ÖLÜM; tagline "Five riders a side. One steppe. Under the Blue Sky." / "Her yanda beş akıncı. Tek bozkır. Gök Tengri'nin altında."
10.11 Fixes: localise the admin menu, perf overlay labels, keycaps and provider names (19.4.10); `vnote_change` must point to the VOICE CHAT tab, not "Settings → Game"; drop the unused legacy keys (`set_face`, `face_*`, `sound_on/off`, `set_quality`); lay out the legal line per language instead of the English-only "." special case; fonts cover ÇĞİÖŞÜçğıöşü and runes U+10C00–10C48 (G: `scripts/loc.gd:62-66,92,217`).

---

## 11 Online play over LAN: a listen server for ten

### 11.1 Model
11.1.1 One player's game is the authority (listen server). It runs the whole simulation, bots included. No dedicated server, internet relay, NAT traversal or matchmaking exist in Godot, and none is required for v1 parity (G: `scripts/net.gd:6`, `scripts/main.gd:265,834-835`).
11.1.2 Constants: game port **UDP 27615**; discovery port **UDP 27616**; **10 players** per room (host + 9 clients); snapshot rate **15 Hz** in Godot; protocol version **5**, a mismatch is refused; voice range **30 m**; physics 60 Hz (G: `scripts/net.gd:25-30`).
11.1.3 The ports keep the same ports and the 10-player limit, and use their engine's replication instead of Godot's RPC layer (UE: listen server, replicated actors, `OnlineSubsystemNull` LAN sessions; Unity: NGO host mode on Unity Transport). Each port starts its own protocol number at **100** (Unreal) and **200** (Unity) so the three engines can never admit each other.

### 11.2 Room discovery
11.2.1 The host broadcasts one UDP JSON beacon per second to 255.255.255.255:27616 while not in a match: `{game:"otuken", v:<protocol>, name, map, n:<player count>, pf:"pc"|"mobile", lock:<bool>, ids:[player uids]}`. The ports add **`eng:"unreal"|"unity"|"godot"`**, and browsers ignore other engines. The password never goes in the beacon, only `lock` (G: `scripts/net.gd:9,100-102,158-164`).
11.2.2 A browser listens on 27616, keeps beacons whose `game`, protocol, platform (and in the ports, engine) match, keys rooms by sender IP, and drops a room after **3.5 s** of silence (G: `scripts/net.gd:147-180`).
11.2.3 `ids` lets the FRIENDS tab show which room a friend is in (G: `scripts/net.gd:582-586`).
11.2.4 Join by address: an IP field connects to `address:27615`.
11.2.5 iOS: UDP broadcast needs Apple's multicast networking entitlement (paid account, granted on request); until it is granted, iPhones join by IP. Ship `NSLocalNetworkUsageDescription` in EN and TR (G: `docs/ios.md:33-37`). Request the entitlement for the ports **[FIX]**.
11.2.6 UE note: `OnlineSubsystemNull` LAN search uses its own beacon; either keep it and add the custom fields as session settings, or run the custom beacon from 11.2.1 beside a direct `open <ip>` travel. Unity note: NGO has no LAN discovery, so implement 11.2.1 with a `UdpClient`.

### 11.3 Admission and lobby
11.3.1 `host(hero, password, map)`: room name "Room of <name>"; host is player 1 on team 0 and starts ready (G: `scripts/net.gd:86-105`).
11.3.2 On connect the client sends hello `(name, hero, protocol, platform, uid, password, group_tag)`. The host refuses, **in this order**: wrong protocol → wrong platform (phones only with phones, PCs only with PCs, "so touch players never face mouse aim") → missing or wrong password → match in progress → room full. It sends the reason, then disconnects the peer (G: `scripts/net.gd:7-8,209-226`).
11.3.3 The password travels **hashed with a per-room salt, over an encrypted channel** (UE: `bEncryption` / DTLS-like packet handler; Unity: UTP with DTLS or a challenge-response HMAC). Godot sends it in plain text **[FIX]**.
11.3.4 Team assignment: back to your group's team if it has room, else the smaller team. Names cut to 16 characters, uids and group tags to 32 (G: `scripts/net.gd:227-237`).
11.3.5 Lobby state on the host: `players = {id: {name, hero, team, ready, loaded, uid, group, mic}}`, pushed whole and reliably after every change together with map, difficulty, room name and lock (G: `scripts/net.gd:37-38,309-323`).
11.3.6 Client requests (reliable): set hero/team/ready (a group switches sides together; full sides refused); set mic state; group or friend request; accept group; leave group; loaded (G: `scripts/net.gd:255-299,381-386,485-560`).
11.3.7 Friends and groups: a random 8-byte hex player id stored in settings; friends = local map uid → name; group tag = the leader's uid, remembered between rooms (G: `scripts/settings.gd:215-222`, `scripts/net.gd:454-578`).

### 11.4 Match start and departures
11.4.1 Only the host starts. It builds 10 seats team by team; duplicates within a team are swapped for a free hero; empty seats become bots with shuffled free heroes (G: `scripts/net.gd:336-363`).
11.4.2 Start is broadcast reliably with `(roster, map, difficulty)`. Every peer reports loaded; the host waits up to **25 s** before simulating (G: `scripts/net.gd:366-392`).
11.4.3 A peer that leaves mid-match becomes a bot in its seat (`seat_to_bot`), using the room's difficulty profile **[FIX]** (19.5.1).
11.4.4 Host leaving ends the match for everyone with the `net_host_left` message. Host migration is not required.

### 11.5 In-match traffic

| Message | Direction | Channel | Rate | Content |
|---|---|---|---|---|
| Input | client → host | unreliable, sequenced | 60 Hz | move (x, y), yaw, pitch, fire, alt held; **button presses as edge events with sequence numbers, repeated until acknowledged** [FIX] |
| Snapshot | host → all | unreliable, sequenced | 15 Hz Godot (ports: 20–30 Hz) | match time; per unit 18 values: pos x, y, z, yaw, pitch, hp, alive, vel x, z, shield_t, stun, invuln, attack counter, respawn timer, visibility code (ghost code + 4 × (disguise hero + 1)), armour, shield, overhealth; projectiles (id, source, kind, pos, vel); wolves and shades (id, x, z, angle, shade code, owner); score A/B, owner, progress, counts on point; mode state; kit bitmask; over/winner |
| Stats | host → all | reliable | every 8th snapshot and at match end | per unit ult charge, kills, deaths, damage dealt, healed, alt/skill/skill2/fire cooldowns |
| Effects | host → all | reliable | with snapshots | recorded effect calls `[name, args]` replayed on clients (ports: GAS Gameplay Cues / one RPC per effect) |
| Dig | host → all | reliable | per crater | `[x, z, radius]`; clients dig locally |
| Kill / feed | host → all | reliable | per event | killer hero, team, victim hero, team, names |
| Hit confirm | host → one client | unreliable | per hit | target, amount, headshot, killed |
| Voice | client → host → clients | unreliable, separate channel | 60 ms frames while talking | section 12 |

Source: G: `scripts/net.gd:396-430,592-620`, `scripts/match.gd:1315-1351`, `scripts/main.gd:838-970`.

11.5.1 Late joiners are not supported (match in progress is refused), so no full-state sync of craters is needed; a rejoin design would send the dig list.
11.5.2 Godot clients simulate nothing: drawn positions ease toward snapshot pos + vel × 0.05 s with `lerp(…, min(1, dt × 14))`, kept above the ground; only the local yaw and pitch are local; remote projectiles are dead-reckoned (G: `scripts/match.gd:1468-1519`).
11.5.3 **Ports predict the local player's movement** and reconcile against the host (UE: Character Movement Component with the custom acceleration of 4.1.2 inside its saved-move pipeline; Unity: own input buffer, replay on correction; NGO does not predict for you). Remote units interpolate with a 100 ms buffer **[FIX]**.
11.5.4 **Ports add lag compensation** for melee and projectile spawn checks: the host rewinds target capsules up to 200 ms to the shooter's view time **[FIX]**. Godot has none.
11.5.5 Third-person aim: the client sends the yaw and pitch from its crosshair ray (4.5.3), so the host fires where the camera points.
11.5.6 Bandwidth target: under 64 kB/s down per client at 30 Hz snapshots with quantised positions (16-bit) and angles (8–12-bit).
11.5.7 Self-test switches carry over as command-line arguments: `-net=host|join:<addr>|browse`, `-netmin=N`, `-group`, `-pid=`, `-platform=pc|mobile` (G: `scripts/main.gd:851-912`).

---

## 12 Proximity voice chat

12.1 Model: each talker's audio goes to the host, which relays it to the listeners in range. Players never learn each other's addresses (G: `scripts/net.gd:12-13,592-620`).
12.2 Routing: in a match, a listener receives a talker if they are in the same **group** (always, heard 2D "beside you") or within **30 m** of the talker's hero (enemies included); in the lobby everyone hears everyone, 2D (G: `scripts/main.gd:797-816`).
12.3 Playback: a 3D emitter at the talker's hero + 1.6 m; inverse-distance falloff with reference distance 6 m, max distance 30 m, panning strength 0.8, +4 dB, routed to the Voice bus; listener = camera. **The routing range and the audible range must stay equal** (G: `scripts/voice.gd:118-126,207-222`).
12.4 Godot codec (reference only): mic downmixed to mono, box-filtered to 12 kHz, 720-sample (60 ms) frames, continuous μ-law (μ = 255) after ×1.6 gain, 720 bytes per frame = 12 kB/s while talking; no FEC, no sequence numbers (G: `scripts/voice.gd:3-15,176-195,299-307`).
12.5 **Ports use Opus** at 16–24 kbit/s, 20 ms frames, with FEC on, and sequence numbers for a small jitter buffer **[FIX]**. UE: the engine VoIP (Opus) over the listen server, with a custom talker-to-listener filter implementing 12.2, or EOS Voice (free, needs internet). Unity: an Opus binding (e.g. Concentus, a managed Opus port) over Unity Transport, because Vivox needs an internet login and LAN play must work offline.
12.6 Pre-processing, kept from Godot: noise suppression Off / Normal (high-pass 100 Hz, low-pass 5.5 kHz) / Strong (180 Hz, 4 kHz); noise floor follows quieter levels at dt × 4 and louder at dt × 0.05, clamped 0.002–0.2; gate threshold max(0.025 / mic_sens, floor × 2 Normal or × 3.2 Strong); gated gain 1.0 / 0.25 / 0 slewed at 12/s; hang 0.35 s. Add echo cancellation where the platform offers it (iOS voice-processing I/O; Android `AcousticEchoCanceler`), which Godot lacks (G: `scripts/voice.gd:16-17,156-161,245-264`).
12.7 Modes: Off / Push to talk (default; hold **V** on PC, rebindable; tap-toggle on phones) / Open mic (sending follows the gate hang) (G: `scripts/voice.gd:8-9,166-169`).
12.8 Indicators: per-talker level from packet peak decaying at 2.5/s; "speaking" expires 0.4 s after the last packet; mic state off/ptt/open is shared and drawn over heads and in the pause Voices list; per-player mute (G: `scripts/voice.gd:102-117,198-204,236-240`).
12.9 Mic failure: no frames for 2.5 s → mic shown "off" to others and the device logged (G: `scripts/voice.gd:141-148`).
12.10 Permissions: Android `RECORD_AUDIO` requested at first use; iOS microphone usage text in EN and TR.
12.11 Onboarding: the proximity-voice note shows in the first 3 online matches for 9 s.
12.12 Test switches: `-voicetest` sends a 440 Hz tone in place of the mic; `-mictest` opens the mic test.
12.13 The privacy policy must say voice is **relayed through the host player's device and not stored**. Godot's PRIVACY.md wrongly says it goes directly between players **[FIX]** (19.7.6).

---

## 13 Accounts and backend: Supabase over plain HTTPS

### 13.1 Configuration
13.1.1 Backend: Supabase project in the EU (eu-west-1), Free plan; Auth (GoTrue) + PostgREST + one Edge Function (G: `docs/HISTORY.md:272-293`).
13.1.2 Builds without backend configuration run fully offline and skip the sign-in gate.
13.1.3 **Keys are never committed.** Godot commits `backend.cfg` holding the project URL and a publishable key. Publishable keys are designed for clients, but the public-repo rule bans all keys: CI writes the config at build time from repository secrets (`SUPABASE_URL`, `SUPABASE_PUBLISHABLE_KEY`) into a generated, git-ignored file (UE: `Config/DefaultBackend.ini` generated in the build step; Unity: a ScriptableObject generated by a pre-build script). A secret scan (e.g. gitleaks) runs on every push and fails the build on a hit **[FIX]** (19.7.1).
13.1.4 The service-role key is never in any client, repo or CI log.
13.1.5 REST headers: `apikey: <publishable>`, `Content-Type: application/json`, `Prefer: return=minimal`, and `Authorization: Bearer <access token>` only when signed in (G: `scripts/backend.gd:33-39`).
13.1.6 Client: UE `FHttpModule` + `FJsonObject`; Unity a thin `UnityWebRequest` client (the official supabase-csharp needs NuGetForUnity and System.Net.Http, which adds weight for four endpoints) ([Supabase Unity quickstart](https://supabase.com/docs/guides/getting-started/quickstarts/unity)).

### 13.2 Sign-in flows
13.2.1 Google, PC: PKCE. 64-character random verifier, SHA-256 base64url challenge; open `/auth/v1/authorize?provider=google&redirect_to=http://127.0.0.1:53682/cb&code_challenge=…&code_challenge_method=s256` in the system browser; a loopback listener on 127.0.0.1:53682 receives the code and answers with a small branded page; exchange with `POST /auth/v1/token?grant_type=pkce {auth_code, code_verifier}`; timeout **300 s** (G: `scripts/accounts.gd:13,84-124,182-220`).
13.2.2 Google, phones: Godot redirects to the `auth-relay` Edge Function with a 32-character nonce and polls `rpc/take_code` every **1.5 s** (the code is useless without the verifier). **Ports replace the relay with the native flow**: iOS `ASWebAuthenticationSession`, Android Custom Tabs, both with a custom-scheme redirect `otuken://auth` and the same PKCE exchange. Keep the relay only as a fallback **[FIX]** (19.7.4).
13.2.3 **Sign in with Apple** works on iOS (native `AuthenticationServices`, ID token exchanged with Supabase `grant_type=id_token`). Apple requires it when Google sign-in is offered. Godot draws the button disabled **[FIX]** (19.7.2).
13.2.4 E-mail sign-up `POST /auth/v1/signup?redirect_to=<confirmed page>`; password kept in memory only until confirmed; sign-in `POST /auth/v1/token?grant_type=password`; resend `/auth/v1/resend`; forgot `/auth/v1/recover`; 6-digit codes `POST /auth/v1/verify {type, email, token}` then `PUT /auth/v1/user {password}` for recovery. The 6-digit codes need custom SMTP and `{{ .Token }}` templates, not yet configured (G: `scripts/accounts.gd:294-360`).
13.2.5 Session: store the refresh token in secure storage (Windows DPAPI / Credential Manager, iOS Keychain, Android Keystore-backed storage), never in a plain settings file as Godot's `account.cfg` does **[FIX]**. Access token in memory. Refresh at start-up, on retry, **and before expiry while running** (Godot refreshes only at start-up) **[FIX]** (19.7.5). A 4xx on refresh clears the session; offline keeps it.
13.2.6 Map Supabase `error_code` values to localised messages: email_not_confirmed, invalid_credentials, weak_password, user_already_exists, otp_expired, rate limits (G: `scripts/accounts.gd:364-380`).

### 13.3 Profile, roles and schema
13.3.1 Profile read: `GET /rest/v1/profiles?id=eq.<uid>&select=username,avatar,role`. Null username = new player → sign-up page. The account's name and avatar overwrite the device's (G: `scripts/accounts.gd:383-404`).
13.3.2 Profile write: `PATCH /rest/v1/profiles?id=eq.<uid>` with `{username, avatar}`; errors map to "once a week", "name taken", "name rule".
13.3.3 Name rule: **3–20 characters**, `[A-Za-z0-9_ÇĞİÖŞÜçğıöşü]`; change at most once per 7 days. Avatar 0–63 in the database (52 used) (G: `scripts/accounts.gd:77-80`, `backend/supabase/schema.sql:11`).
13.3.4 Roles in order: player < developer < maintainer < admin. Developer or higher unlocks the admin/test menu.
13.3.5 Schema (keep as is, with the fixes):
- `user_role` enum.
- `profiles` (id → auth.users on delete cascade; username unique with length and charset check; avatar 0–63; role default player; name_changed_at; created_at). RLS on; select for all; update own row only; column grants `update(username, avatar)`.
- `guard_role()` trigger: only admin/service may change `role`; username change once per 7 days, stamping `name_changed_at`.
- `pending_roles` (e-mail → role), filled by hand, never readable from the API.
- `new_profile()` trigger on new auth users, applying and deleting any pending role (security definer, fixed `search_path`).
- `feedback` (kind bug/idea/other, rating 0–5, text ≤ 4000, info jsonb, user_id default `auth.uid()` set null on delete); insert for anyone, select for maintainer/admin.
- `auth_relay` (nonce 16–64 characters, code < 200) and `take_code(n)` deleting rows older than 10 minutes and returning-and-deleting the row for n.
(G: `backend/supabase/schema.sql`.)
13.3.6 Fixes: expose a `public_profiles` view without `role` to anon and stop granting `role` to anon (anyone can list staff accounts today) **[FIX]**; rate-limit anonymous feedback (one insert per 30 s per IP via an Edge Function or a per-user limit; text length already capped) **[FIX]**; add an in-app **DELETE ACCOUNT** that calls an Edge Function deleting the auth user (cascade removes the profile; feedback user_id goes null), required by both stores; Godot's process is "open a GitHub issue within 30 days" **[FIX]** (19.7.3).
13.3.7 Feedback payload: kind, rating, text, version, OS, device model, language, hero, in_match, quality, view, FPS, time, settings summary and the last 200 log lines; always saved locally first; with no backend, open a pre-filled GitHub issue URL (body capped at 1,800 characters) (G: `scripts/screen.gd:3841-3876`).

### 13.4 Local storage

| File | Content |
|---|---|
| settings | about 40 keys: view, sensitivity, volumes, graphics, HUD and touch layout, gyro, perf, damage numbers, map, player name, avatar, last hero, vibration, player id, friends, group leader, voice mode/volume/tips, noise suppression, mic sensitivity, tutorial done, modes seen, key bindings, language |
| account | username, avatar (refresh token moves to secure storage in the ports) |
| stats | career, per-hero and per-mode statistics (7.7) |
| feedback/*.json | every feedback sent |
| logs/otuken-*.log | last 8 run logs |

Source: G: `scripts/settings.gd:7`, `scripts/accounts.gd:14,69-74`, `scripts/stats.gd:7`, `scripts/log.gd:21-24`.

13.4.1 No server-side stats, match history, leaderboards or cloud saves exist; none are required for parity.

### 13.5 Logging and diagnostics
13.5.1 One file logger per run: levels DEBUG/INFO/WARN/ERROR; 8 files kept; above 8 MB only warnings and errors; 300 lines in memory for feedback; flush on warn/error, else once a second; line format `HH:MM:SS.mmm LEVEL category message`, mirrored to the console as `[OTUKEN] …`; start header with version, engine, build type, OS, device, CPU, GPU and driver, screen, RAM, locale. Engine errors are captured too (G: `scripts/log.gd`).
13.5.2 No analytics or crash SDK exists. The ports add a crash reporter (UE Crash Reporter to a self-hosted endpoint or Sentry; Unity Cloud Diagnostics or Sentry) and list it in the privacy policy and store forms **[DECIDE]**.
13.5.3 About 60 `OTUKEN_*` test switches exist (autoplay, map, hero, screenshots, UI pages, language, touch UI on PC, network, voice, accounts, feature toggles, diagnostics). The ports expose the same names as command-line arguments (`-otuken_map=orhun`) so CI scripts carry over (G: `docs/HISTORY.md:53-76`).

---

## 14 Audio

### 14.1 Buses
14.1.1 User buses under Master: **Music, SFX, Lines, Voice, Ambience**; internal buses Mic (muted capture) and LinesEcho (Erlik: delay taps 180 ms at −8 dB and 360 ms at −14 dB, no feedback). Linear sliders mapped to dB; a bus ≤ 0.001 is muted. "Mute in background" also applies when a PC window loses focus (G: `scripts/settings.gd:226-240`, `scripts/voice_lines.gd:113-124`). UE: Submixes + Sound Classes + MetaSounds; Unity: one AudioMixer with these groups.
14.1.2 Music: the home-screen throat-singing loop at −8 dB, menus only. No match music exists or is planned. Ambience: steppe wind loop, −14 dB on the home screen, −20 dB in a match (G: `scripts/sfx.gd:189-223`).
14.1.3 Pools: 12-voice 2D round robin and 14-voice 3D pool (footsteps). Most combat sounds are 2D and play only for the local player's own events.

### 14.2 Effect clips

| Clip | dB | Pitch ± | File | Synth fallback (f0→f1 Hz, s, wave) | Trigger |
|---|---|---|---|---|---|
| swing | −4 | 0.08 | yes | 180→90, 0.08, saw | melee attack |
| hit | −5 | 0.07 | yes | 140→60, 0.1, square | melee hit landed |
| arrowhit | −5 | 0.07 | yes | — | ranged hit landed |
| bow | −3 | 0.06 | yes | 520→240, 0.07, triangle | arrow fired |
| orb | −6 | 0.05 | yes | 700→900, 0.08, sine | orb or other projectile fired |
| strike | −6 | 0.05 | yes | — | curse/tamu shots, shade attack |
| skill | −5 | 0.04 | yes | 300→600, 0.2, triangle | skill cast |
| ult | −2 | 0 | yes | 110→440, 0.6, saw | ultimate cast |
| kill | −7 | 0 | yes | 660→990, 0.18, triangle | your takedown |
| hurt | −4 | 0.08 | yes | 90→50, 0.15, saw | you took damage; snare bite |
| boom | −1 | 0.06 | yes | 70→30, 0.45, saw | Tiger's Leap landing, Earthshaker, Black Comet |
| howl | −6 | 0.05 | yes | — | spirit wolf; Bozkurt Howl [U] |
| fire | −6 | 0.05 | yes | — | ember lands |
| sparkle | −6 | 0 | yes | — | revive, soul return |
| tick | −9 | 0 | synth | 2300→1900, 0.035, sine | every hit you deal (fixed pitch) |
| headshot | −3 | 0 | synth | 1760→1660, 0.16, sine, with tick | your headshot |
| tap | −8 | 0.03 | ui_click | 900→700, 0.04, sine | UI clicks, lobby notices |
| win / lose | −4 / −5 | 0 | yes | 330→660 / 330→110, 0.9, triangle | match end |
| cap | −6 | 0 | gong | 440→880, 0.4, sine | point captured; tutorial step |
| horn | −5 | 0 | yes | — | match start |
| death | −4 | 0.05 | yes | — | you die |
| respawn | −7 | 0 | yes | — | you respawn |
| shield | −5 | 0.05 | yes | — | Felt Shield |
| dash | −5 | 0.06 | yes | — | dashes |
| heal | −9 | 0.03 | yes | — | you get ≥ 15 HP in one heal, 1.5 s gap |
| jump | −9 | 0.08 | yes | — | jump |
| swallow / spit | 0 | 0 | synth | 240→55, 0.38, sine / 80→320, 0.22, saw | Toll of Sheep |

Source: G: `scripts/sfx.gd:32-75`.

14.2.1 Synth method: exponential frequency sweep, envelope (1 − t)² with a 100-sample attack, 16-bit mono 22,050 Hz. Bake every synthesised clip to WAV for both ports (UE may keep MetaSound graphs) (G: `scripts/sfx.gd:8,96-119`).
14.2.2 27 Ogg files (all CC0, Freesound, loudness-normalised): arrowhit, boom, bow, dash, death, fire, gong, heal, hit, horn, howl, hurt, jump, kill, lose, menu_music, orb, respawn, shield, skill, sparkle, strike, swing, ui_click, ult, win, wind. Source ids and authors are in G: `assets/sounds/README.md`; carry that README into the licence register (16.5).
14.2.3 New heroes need sounds for thunder (Thunderclap, Lightning), drum (Drumbeat), hiss/spit (Şahmaran) and a lower wolf howl (Bozkurt). Fetch CC0 clips with the same tool (`tools/freesound_fetch.py`) or reuse `boom`, `strike`, `skill` until then **[DECIDE]**.

### 14.3 Footsteps (procedural, 3D)

| Class | Thump Hz | Thump | Grit | Bright | Length s | Jingle | Low weight | dB | Audible m |
|---|---|---|---|---|---|---|---|---|---|
| light | 130 | 0.12 | 0.34 | 0.45 | 0.08 | 0 | 0 | −9 | 18 |
| medium | 95 | 0.3 | 0.3 | 0.3 | 0.11 | 0 | 0.05 | −8 | 22 |
| armored | 90 | 0.3 | 0.28 | 0.3 | 0.12 | 0.09 | 0.05 | −7 | 24 |
| heavy | 52 | 0.75 | 0.24 | 0.14 | 0.24 | 0 | 0.3 | −4 | 30 |

14.3.1 Each step: sine thump with a downward glide, low-passed noise with heel-then-toe envelopes, optional armour jingle (3 partials 2.7–4.7 kHz), a 150 Hz weight layer for phone speakers. 5 seeded variants per class (seed 2207), never the same twice in a row, pitch ±6%. Offsets: self −10 dB, ally −7 dB, enemy 0 dB. Inverse distance, reference 4 m (G: `scripts/sfx.gd:18-30,122-176`). Bake the 20 variants to WAV.
14.3.2 Gait class per hero comes from 2.7 (Bozkurt light, Ülgen medium, Şahmaran light, Kara Kam medium [U] **[DECIDE]** where the Unity files are silent).

### 14.4 Hero voice lines
14.4.1 Events: skill, skill2, ult, ult_enemy, kill, death, spawn. Chances: skill 0.55, skill2 0.55, ult 1.0, kill 0.6, death 0.8, spawn 0.35. Ultimates are heard by everyone, 2D, +3 dB, enemies hear `ult_enemy`. Other lines are 3D from the hero + 1.6 m, only within **22 m**. 4 s cooldown per hero (ultimates excepted). Your own lines play 2D (G: `scripts/voice_lines.gd:7-18,384-422`).
14.4.2 Emitters: one 2D and six 3D players (reference 6 m, max 30 m). Pitch per hero: alp 0.97, asena 1.04, mergen 1.0, umay 1.05, tepegoz 0.78, albasti 1.1, sulmus 0.92, erlik 0.86 (+ LinesEcho).
14.4.3 Files: `lines/<hero>/<event>_<tr|en>_<1..4>.ogg`, one take at random; mono, 44.1/48 kHz, peaks about −3 dBFS, dry. **No recordings exist**; every line is caption-only. Keep the line table as data (DataTable / ScriptableObject) generated from G: `scripts/voice_lines.gd` (EN and TR text at lines 266–339).
14.4.4 Line text for the 8 Godot heroes (EN skill / skill2 / ult / ult_enemy / kill / death / spawn):
- Alp: "Felt holds, steel breaks!" / "Tonga leaps!" / "Brave men, tear your collars! To me!" / "Hear the lament of the brave!" / "The tiger does not miss." / "The world... is turning..." / "The Saka stand with me."
- Asena: "See the dog star!" / "Follow me out!" / "The pack runs with us!" / "You hear the pack. Run." / "The wolf feeds." / "Ergenekon... remember..." / "The grey wolf leads."
- Mergen: "Judged." / "White horse, ride!" / "Tengri guides this arrow!" / "No shield stops Tengri's arrow." / "As it was meant." / "I missed... once." / "My eye is clear."
- Umay: "Hold the cradle string!" / "Burn, Od Ana!" / "Your souls are in my keeping. Rise!" / "The Mother calls her children home." / "Go to the earth." / "My children..." / "I watch over you."
- Tepegöz: "Mother's ring!" / "Tribute!" / "The earth shakes!" / "I'll grind you into the ground!" / "Sixty sheep, one more man." / "My eye! My eye!" / "Bring me young men."
- Albastı: "Sleep... I'm on your chest." / "Who am I now?" / "Dream with me..." / "Close your eyes. Close them." / "Sweet dreams." / "My hair... untied..." / "They're asleep. Good."
- Şulmus: "Wrong way!" / "Down below!" / "A black star falls!" / "Look up. It's coming." / "Lost forever." / "Back to the dark..." / "Erlik sends me."
- Erlik: "The underworld answers." / "Rise, servants." / "All souls come to me in the end!" / "Your soul is already mine." / "Another for my halls." / "I'll be waiting below." / "The khan of the underworld walks."
14.4.5 The 4 Unity heroes have no line table; writers produce 7 events × TR/EN for each, in the same tone, before recording **[DECIDE]**.
14.4.6 Captions: "Name: words", team colour lightened 35%, at most 3, 2.6 s (3.2 s and larger with a gold edge for ultimates); default off.
14.4.7 Voice source (actors or TTS) is undecided; Turkish Piper TTS voices have unclear licences, so do not ship them without a checked licence **[DECIDE]**.

### 14.5 Haptics
14.5.1 Phones with vibration on: 45 ms at strength 0.8 on a kill, 18 ms at 0.4 on a headshot, 40 ms when the vibration setting is switched on.

---

## 15 Visual effects

### 15.1 Primitives
Godot builds every effect from parametric primitives; each becomes one Niagara system (UE) or one VFX Graph / particle prefab (Unity) with the same exposed parameters (G: `scripts/vfx.gd`, `scripts/fx.gd`).

| Primitive | Construction | Parameters |
|---|---|---|
| soft sprite | 64×64 radial gradient (alpha 1 → 0.55 at 0.35 → 0), unlit, additive, billboard, vertex colour, distance fade 0.8–3.2 m | — |
| colour ramp | white-hot birth (lerp to white by hot × 0.25), true colour at 18%, darker at 55%, alpha × 0.75 overall | colour, hot |
| glow | 1 particle, no velocity; size min(size × 0.6, 1.6) × near-camera factor; alpha × 0.3 | size, life 0.35 |
| sparks | one-shot burst, gravity −9.8, spread 70° | n, speed, dir, life 0.6, size 0.09 |
| smoke | sphere emission, rising (gravity +0.3), damped, alpha × 0.42, **alpha blend** | radius, n 14, life 1.4 |
| shockwave | ground plane; ease-out-expo ring radius, faint fill, noise erosion breaks the ring, white-hot start, fades within ~3 m of the camera | radius, life 0.5, width 0.12 |
| beam | 8-sided cylinder; fresnel-centred, flowing band (UV.y × 40 − t × 18), additive; thickness eases in (ease-out-back, 0.16 s), fades with k² | a, b, width, life |
| pillar | ground-up beam + 24 rising ring motes | height, radius |
| dome | hemisphere 32×12; rim fresnel, 14 lat/long lines, vertical sine wave, alpha blend, hash-cell erosion holes with bright edges at the end, see-through within 0.6–3 m, ease-out-back pop-in, plus a shockwave | radius, life |
| fire_zone | 16–70 flame particles (by radius²), warm white → colour → dark, omni light (range 2.5 r, energy 1.2), shockwave | radius, life, colour |
| motes | continuous slow rising points, no light | rate 10 |
| aura | ring emitter parented to a hero, rising motes | radius 0.6, rate 14 |
| trail | parented emitter, world-space particles, shrinking | size, rate, life |
| core | additive billboard quad, alpha × 0.5 | size |
| ring | ground-hugging 40-segment annulus at ground + 0.12, radius ease-out-expo r0 → r1, white-hot start, alpha × (1 − k²) | r0, r1, life, colour |
| swing | melee arc 0.9 m up; head crosses in the first 35% of life (ease-out-expo), tail catches up, brightest at the leading edge | colour, life 0.15 |
| burst | unlit 0.12 m cubes, gravity −12, life 0.55 s | n, colour |
| dirt | crater debris: brown burst (0.38, 0.27, 0.17) of 14 × radius cubes + tan ring (0.6, 0.5, 0.35, 0.8) | radius |

### 15.2 Palette

| Name | Linear RGB | Use |
|---|---|---|
| GOLD | (1.0, 0.78, 0.35) | Alp, Tepegöz ring, armour hits |
| STAR | (0.75, 0.88, 1.0) | Asena, spirit wolves, revive pillar, stun pillar |
| NIGHT | (0.45, 0.12, 0.35) | Albastı |
| CURSE | (0.62, 0.38, 1.0) | Şulmus |
| TAMU | (1.0, 0.32, 0.18) | Erlik's black fire, shades |
| COPPER | (0.95, 0.52, 0.22) | Anvil, Copper Palace |
| EARTH | (0.42, 0.31, 0.2) | Tepegöz, leaps, burrowing |
| LIFE | (1.0, 0.93, 0.7) | heals, soul return |
| GREY [U] | (0.62, 0.72, 0.80) | Bozkurt |
| SKY [U] | (0.70, 0.85, 1.0) | Ülgen |
| VENOM [U] | (0.35, 0.85, 0.30) | Şahmaran |
| DRUM [U] | (0.85, 0.64, 0.25) | Kara Kam |
| SPIRIT [U] | (0.55, 0.85, 0.95) | Kara Kam's spirits, Spirit Shield |

Source: G: `scripts/abilities.gd:12-19`; U: `Heroes/*.cs`.

### 15.3 Combat effects
15.3.1 Hit on a unit: 7 sparks + small glow in the **attacker's hero colour**; damage text colour (1, 0.48, 0.4). Armour absorbs: 6 GOLD sparks. Shield block: small bone-white ring in front of the target (G: `scripts/match.gd:519,541,562-578`).
15.3.2 Death: team-colour glow 2.4 + 20 sparks + grey smoke + a 2 m team-colour shockwave. Revive/soul return: LIFE pillar 4 m. Stun: STAR pillar 2.5 m (G: `scripts/match.gd:553,614-618,655`).
15.3.3 Projectile hits ground or wall: 4–6 sparks in dust or projectile colour along the reflected direction; LIFE glow for heals. Crater: `dirt`. Capture: team-colour ring from the point outward. Muzzle: glow in projectile colour, size 0.45, 0.14 s. Melee: `swing` in hero colour, 0.15 s (G: `scripts/match.gd:706,833,1082-1115,1171`).
15.3.4 Projectile looks: arrow = brown 0.8 m shaft, steel head, two fletchings in hero colour, thin trail; Arrow of Tengri 2.2× with core 1.6 and big trail; axe = spinning handle + steel blade; stone = small grey sphere; snare = brown torus (physical throws have no glow); magic orbs = **unlit solid sphere** in projectile colour + team-colour halo core + short trail, sizes light 0.45, orb 0.5, curse 0.55, tamu 0.6, astray 0.6, ember 0.75; new kinds [U] sky 0.5 (SKY), dart 0.3 (GREY), spirit 0.5 (SPIRIT), venom 0.45 (VENOM) **[FIX]** (19.9.4). Pool projectiles per "hero|kind" (G: `scripts/match.gd:720-798`).

### 15.4 Ability effects

| Hero | Slot | Recipe |
|---|---|---|
| Alp | alt | thrown axe |
| Alp | skill Felt Shield | GOLD glow in front, `shield` sound |
| Alp | skill2 Tiger's Leap | EARTH sparks at take-off; landing dirt 1.4 + GOLD shockwave 3 m + `boom` |
| Alp | ult Lament | orange (1, 0.45, 0.2) auras on allies 8 s, GOLD shockwave 12 m, GOLD glow 3 |
| Asena | alt Sling | stone projectile |
| Asena | skill Sirius | STAR glow 3.2 at the eyes, 30 sparks in a cone, STAR beam 12 m, glows on blinded foes |
| Asena | skill2 The Way Out | STAR glow; trail zone of STAR motes (1.4 m, 5 s) |
| Asena | ult | STAR shockwave 6 m + glow; spirit wolves (STAR core + trail, `howl`) |
| Mergen | alt Snare | lobbed torus; trigger: grey sparks + green (0.6, 0.9, 0.5) glow, `hurt` |
| Mergen | skill Judgment | aura on target 6 s, thin beam to it, glow above its head |
| Mergen | skill2 White Horse | white glow + dust smoke; dash puffs smoke |
| Mergen | ult Arrow of Tengri | pale-green (0.85, 1, 0.7) glow; giant arrow |
| Umay | alt Blessing | LIFE pillars on allies, LIFE shockwave 4.4 m, glow |
| Umay | skill Cradle String | LIFE beam tether 5 s + glow |
| Umay | skill2 Od Ana's Spark | lobbed ember (TAMU trail) → fire zone r 3, 4 s, colour (1, 0.45, 0.12), `fire` |
| Umay | ult Return of the Soul | LIFE pillars at fallen allies, LIFE shockwave 6 m, glow 4 |
| Tepegöz | alt Stamp | rolling dirt bursts + EARTH-white shockwave 3.5 m |
| Tepegöz | skill Peri's Ring | GOLD aura 5 s + glow above the eye |
| Tepegöz | skill2 Toll of Sheep | glow + dark-red sparks + red smoke, `swallow`; spit: red sparks + dust, `spit` |
| Tepegöz | ult Earthshaker | crater dirt, EARTH shockwave 4.81 m, big dust smoke, `boom`, crater |
| Albastı | alt Lung Thief | lunge glow in hero colour |
| Albastı | skill Ride the Chest | NIGHT glow + near-black smoke on target; dark-red sparks while riding |
| Albastı | skill2 Shapeshift | dark smoke puff at start and end |
| Albastı | ult Nightmare | NIGHT auras on foes 6 s, NIGHT shockwave 16 m, huge dark smoke |
| Şulmus | alt Hex Fan | curse projectiles |
| Şulmus | skill Lead Astray | astray projectile → CURSE aura on the target |
| Şulmus | skill2 Up From Below | burrow dark smoke + dirt; resurface dirt |
| Şulmus | ult Black Comet | comet with CURSE core 2.2 + trail; ground marker ring 4.5 m; impact dirt 3 + glow 7 + 50 sparks + dark smoke + CURSE shockwave 6 m + `boom` |
| Erlik | alt Anvil Strike | 22 COPPER sparks + glow + COPPER arc |
| Erlik | skill Judge of the Dead | TAMU pillar + dark smoke where the shade rises; shade = fallen enemy's model with a ghost material (pale blue-white fresnel rim, smoky core, rising bands, flicker, ember red) |
| Erlik | skill2 Hidden Soil | dirt + EARTH/COPPER pillar |
| Erlik | ult Copper Palace | COPPER dome r 6.5 m for 8 s (ends if Erlik dies) |
| Bozkurt [U] | alt Howl | GREY cone of motes 25 m, mark glow on targets |
| Bozkurt [U] | skill Ergenekon Path | GREY trail zone motes; dash smoke |
| Bozkurt [U] | skill2 Keen Nose | GREY ring 20 m + reveal diamonds |
| Bozkurt [U] | ult | GREY shockwave 14 m, auras on allies 6 s |
| Ülgen [U] | alt Thunderclap | SKY shockwave 4 m + sparks |
| Ülgen [U] | skill Sky Ward | SKY glow on the ally + aura |
| Ülgen [U] | skill2 Lightning | SKY beam from 12 m above to the target + sparks |
| Ülgen [U] | ult | SKY pillar + shockwave 9 m |
| Şahmaran [U] | alt spit | VENOM orb → VENOM fire zone r 3, 4 s |
| Şahmaran [U] | skill Gaze | VENOM beam to the target + glow |
| Şahmaran [U] | skill2 Shed Skin | pale smoke + VENOM ring |
| Şahmaran [U] | ult | VENOM dome r 6, 6 s |
| Kara Kam [U] | alt Drumbeat | DRUM shockwave 6 m |
| Kara Kam [U] | skill Spirit Call | SPIRIT pillar on the ally |
| Kara Kam [U] | skill2 Trance | SPIRIT cone of motes 10 m |
| Kara Kam [U] | ult Spirit Shield | SPIRIT pillars + shockwave 10 m |

Source: G: `scripts/abilities.gd` (line ranges in the research notes); U: `Heroes/*.cs`. The [U] recipes follow the Unity colours; where the Unity files give no recipe, the closest Godot primitive is chosen **[DECIDE]**.

### 15.5 Readability rules (keep in both ports)
15.5.1 Glows capped (alpha × 0.3, size ≤ 1.6); ramps alpha × 0.75; effects fade near the camera (0.8–3.2 m) so fights stay readable.
15.5.2 Magic projectiles are unlit solid colour, not glows, so they read in sunlight.
15.5.3 Effects cast no shadows; grass and rings cast none either.
15.5.4 Under UE auto-exposure and URP bloom, clamp emissive so no effect clips to white: set fixed exposure in matches, or limit bloom threshold, and test every effect in the noon sun of each map.
15.5.5 Godot has an unused Effekseer path for "hit", "death" and "crater"; no files ship, so the particle fallback above is the spec.

---

## 16 Art direction and assets

### 16.1 Direction
16.1.1 Look: **turquoise and gold on night teal**, after Göktürk and Kazakh/Kyrgyz felt and tilework. Turquoise is the player's side, coral-red the enemy, gold the primary accent, bone-white the text (palette in 8.1.4) (G: `scripts/screen.gd`, `docs/HISTORY.md` "turquoise").
16.1.2 Godot mixes semi-realistic MakeHuman heroes with a low-poly primitive environment over photo-scanned ground, so it does not read as one style. The ports pick **stylised realism**: scanned ground and rocks, hand-modelled cultural props, and heroes with realistic proportions but readable silhouettes and hero colours. Write a one-page style bible and build one vertical slice (one hero, one map corner) before scaling the art **[DECIDE]** (earlier report: *Ultra realistic graphics for Ötüken*).
16.1.3 Cultural motifs to keep: the Kut Tree (sacred birch with wishing rags), balbal stones, kurgans with stone rings, yurts with shanyrak and felt bands, ram's-horn (koshkar muyuz) ornament, rhombus chains, sun and crescent from Altai shaman drums, Orkhon runes reading "Tengri ⁚ Ötüken ⁚ kagan".
16.1.4 Sensitivity rule from the owner: no eight-pointed star made of two squares (it read as a Star of David), and no candelabra-like tree silhouette (the first Kut tree read as a menorah). Review new emblems against this (G: `docs/HISTORY.md` "detailed dais banners").
16.1.5 Logo: a gold-framed rounded-square medallion with a grey howling wolf on a rock inside a turquoise crescent, a turquoise star, a starry night and "ÖTÜKEN" in gold. Derivatives come from `tools/make_logo.py` (crop (84, 80)–(938, 942), corner radius 8.5%): logo 256/512, icons 1024/256/192 on #0E191E, Android adaptive foreground 432 (medallion 280 px) and background, splash 720² (medallion 420 px). **Its author and licence are undocumented.** Record the provenance before any store release **[FIX]** (19.8.1).

### 16.2 Heroes
16.2.1 Godot ships 8 hero GLBs, generated in headless Blender (MakeHuman CC0 bodies through MPFB 2.0.18 with the `game_engine` rig, procedural garments and weapons, 256 px procedural garment textures, 1024 px skins). 26–33k triangles each, one skin of **53 joints** with Unreal Mannequin-style names (Root, pelvis, spine_01–03, clavicle/upperarm/lowerarm/hand, 15 finger bones per hand, neck_01, head, thigh/calf/foot/ball), and only **3 clips** (idle 2.0 s, run 0.6 s, attack 0.5 s). The 4 Unity heroes reuse Godot models (Bozkurt → asena, Ülgen → mergen, Şahmaran → albasti, Kara Kam → umay) and need their own (G: `assets/heroes/`, `tools/heroes/`; U: `HeroDb.cs`).
16.2.2 Costume brief: the built looks (G: `tools/heroes/build_heroes.py` docstrings) are canon unless the team decides otherwise. Alp: Saka "Golden Man" cap, red kaftan, bronze lamellar, long straight sword, round red felt shield. Asena: grey wolf-pelt hood with fangs, dark lamellar, steel claws. Mergen: green kaftan, fur-brimmed börk with a feather, composite bow. Umay: white robe, saukele headdress with sun disc, swan wings, sun staff. Tepegöz: 2.15 m, fleece kilt, blind mask and one great amber eye on the brow, tree-limb club. Albastı: pale, long red hair, torn dark-red shroud, black claws, barefoot. Şulmus: ash-violet skin, horns, black robe with violet runes, caged curse orb. Erlik: 2.0 m, black beard, bull horns, iron crown of 9 spikes, black robe with blood-red bands, skull staff in black fire.
16.2.3 Design-vs-build mismatches to settle first (docs/lore/heroes.md vs the models): Mergen white-and-silver coat vs green kaftan; Umay yellow-gold robes and 60 tresses vs white robe and one braid; Alp tiger pelt and scale coat vs Golden Man look; Asena twin curved blades vs claws; Erlik copper robes and boar-tusk mask vs black/red robe and horns; Tepegöz crook-club and visible peri ring vs tree club and no ring **[DECIDE]**.
16.2.4 New 4 heroes: Bozkurt (wolf-man scout, grey #8FA9BC), Ülgen (sky god, sky blue #8FD6FF, white and silver), Şahmaran (serpent queen, half-woman half-snake, green #5FD38A, hover gait), Kara Kam (black shaman with drum, gold #D9A441). Write a costume brief per hero in the same format as 16.2.2 **[DECIDE]**.
16.2.5 Budgets (starting points to profile): **15–25k triangles** on PC and high-tier phones, a mobile LOD of **6–10k**, 1K–2K ASTC textures on phones, 2K–4K on PC; three LODs halving triangles each step; skeleton mapped to the UE Mannequin (IK Retargeter) and to a Unity Humanoid avatar. One mobile studio reports 5,000–8,000 triangles as enough for an AAA mobile shooter character ([Azur Games](https://azurgames.com/blog/optimizing-midcore-games-balancing-high-quality-graphics-and-performance-polygon-management)); Google advises detail in normal maps and about 50% fewer triangles per LOD ([Android Developers](https://developer.android.com/games/optimize/geometry)).
16.2.6 Animation set per hero (minimum): idle, walk/run blend (8 directions), jump start/loop/land, hit react (front/back), death, stun, one clip per ability (alt, skill, skill2, ult), menu greeting, three menu idle moves, first-person arms for fire/alt/skill/ult. Base locomotion may come from Mixamo (free, royalty-free, raw files not redistributable, so kept in the private content repo, 17.6) ([Adobe](https://helpx.adobe.com/au/creative-cloud/faq/mixamo-faq.html)).
16.2.7 Menu idle data per hero (breath period s, breath size, glance °, moves): alp 3.5, 2.0, 10, flourish/look/chest; asena 3.0, 2.5, 14, sniff/look/howl; mergen 3.5, 1.8, 12, draw/scan/look; umay 4.0, 1.6, 8, bless/nod/look; tepegoz 5.0, 3.2, 8, loom/chest/look; albasti 3.0, 2.0, 16, flicker/lean/look; sulmus 2.0, 1.5, 20, shrug/beckon/look; erlik 5.0, 2.4, 6, loom/raise/nod. Showcase particles: Erlik smoke, Umay gold, Albastı embers, Asena snow, Tepegöz dust, Şulmus violet (G: `scripts/showcase_pose.gd:10-19`).
16.2.8 MetaHuman: allowed royalty-free in Unity below USD 1M a year and native in Unreal, but strand hair, face rigs and triangle counts need heavy cuts for phones; use only for human heroes on PC/high tier, with a custom mobile LOD **[DECIDE]**. Character Creator 5 (USD 299 perpetual, Unity export in its standard licence) is the smoother route for the Unity team (earlier report: *Ultra realistic graphics for Ötüken*).

### 16.3 World assets
16.3.1 Ground: four ambientCG CC0 sets (Grass004, Ground037, Ground054, Rock030) and Bark007 for the Kut Tree, 1K JPG with colour, OpenGL normal and height. The ports may replace them with Megascans, which have been free on Fab for any engine since 12 Nov 2026 under the Fab Standard Licence (commercial use allowed, raw redistribution banned) ([Digital Production](https://digitalproduction.com/2026/11/13/quixel-megascans-free-again)). Fab files stay in the private content repo (1.5.2).
16.3.2 Props built in code in Godot (trees, yurts, carts, wagons, fences, bushes, kurgans, balbals, Kut Tree, steles, forge, iron mountain) become authored meshes with LODs, keeping the dimensions in 6.4–6.7. Megascans has no yurts or balbals; model or commission them. Megaplants (procedural trees) is Unreal 5.7+ only, so the Unity team sources larch and birch elsewhere.
16.3.3 Sculta props: horse (204 KB), cow (235 KB), ruined hut (97 KB), own work, no skeleton (code animates neck and tail by part name). Re-author with a small skeleton for grazing.
16.3.4 Podium textures (dais top, rhombus band, pillar, wolf and tree banners, flame) are generated by `tools/podium_textures.py` (seed 552), own work.
16.3.5 Tokens: 256² round hero portraits rendered from the models; regenerate for 12 heroes from the new models.

### 16.4 Icons and fonts
16.4.1 Ability icons: 49 SVGs (6 per Godot hero + `any_jump`) from game-icons.net, **CC BY 3.0**, black background removed, tinted at runtime. Credit text, shown in an in-game Credits page and the store listing: "Icons by Lorc, Delapouite, Skoll, Sbed, Willdabeast and Zeromancer from game-icons.net, CC BY 3.0." The 4 new heroes need 24 icons from the same source, added to the credit list (G: `assets/icons/README.md`).
16.4.2 Fonts (SIL OFL 1.1, licence files shipped beside them): Otuken Orkhon Display (own), Rajdhani Bold, Inter Variable, Noto Sans Old Turkic. Cinzel and Barlow are shipped but unused; drop them (19.8.2). Set variable-font axes by OpenType tag (`wght`).

### 16.5 Licence register
16.5.1 Keep one register file per branch (as the Unity branch does under `docs/licences/`) listing every third-party asset: path, source URL, author, licence, date checked, and where the credit appears. CC0 sounds and textures need no credit but stay listed. CI fails if a file under the content folders has no register entry **[FIX]**.
16.5.2 Obligations: one CC BY 3.0 attribution (icons), OFL notices (fonts), engine notices (UE EULA attribution where required; Unity splash rules per licence tier), nothing for CC0 or MakeHuman CC0.

---

## 17 Build, CI and versioning

### 17.1 Version
17.1.1 One `VERSION` file per branch holding SemVer `MAJOR.MINOR.PATCH`. The ports start at **0.6.0-alpha.N** and drop the suffix when the acceptance checklist (20) passes. Godot stays on its own line (0.5.x).
17.1.2 Android versionCode = `(MAJOR × 10000 + MINOR × 100 + PATCH) × 1000 + (build number mod 1000)`; MINOR and PATCH stay below 100. Godot uses `MAJOR × 10000 + MINOR × 100 + PATCH` (500 for 0.5.0); the ×1000 keeps every port build above any Godot upload to the same package (G: `tools/version.sh`).
17.1.3 iOS: `CFBundleShortVersionString` = X.Y.Z, `CFBundleVersion` = build number. Windows file/product version X.Y.Z.build.
17.1.4 A sync script writes VERSION into every engine setting (UE `DefaultGame.ini` ProjectVersion and platform ini files; Unity `PlayerSettings.bundleVersion` and per-platform codes) and refuses to bump without a CHANGELOG section.

### 17.2 Tags and releases
17.2.1 Tags are repo-global, so each engine prefixes its own: Godot `vX.Y.Z`, Unreal `unreal-vX.Y.Z`, Unity `unity-vX.Y.Z`. Each tag gets its own GitHub Release, marked "latest" only for the engine chosen as current.
17.2.2 Release script (port of `tools/release.sh`): check SemVer, clean tree, tag absent locally and remotely, CHANGELOG section present, versions synced; build Windows and Android (and iOS from CI); write `SHA256SUMS`; create an annotated tag; push; create the release with all artifacts.

### 17.3 Artifact names
Pattern: `otuken-<semver>[+<build>]-<platform>-<arch|variant>.<ext>`

| Artifact | Example |
|---|---|
| Android phone APK (sideload) | `otuken-0.6.0+42-android-arm64.apk` |
| Android emulator APK (CI) | `otuken-0.6.0+42-android-x86_64.apk` |
| Android store bundle | `otuken-0.6.0+42-android-arm64.aab` |
| iOS unsigned | `otuken-0.6.0-ios-unsigned.ipa` |
| iOS signed (TestFlight) | `otuken-0.6.0+42-ios-arm64.ipa` |
| Windows | `otuken-0.6.0-windows-x64.zip` |
| Windows symbols | `otuken-0.6.0-windows-symbols.zip` |
| Checksums | `SHA256SUMS` |

17.3.1 Dev builds use `X.Y.Z-dev.<run>+<sha7>` in place of the version. Release builds must match VERSION and the tag, or CI fails. Godot's `Otuken-X.Y.Z-ios-unsigned.ipa` capital-O naming is replaced.
17.3.2 Windows zips contain the game folder, the OFL licences, the licence register and the credits. They are not code-signed in v1 (SmartScreen warning); signing is **[DECIDE]**.

### 17.4 CI
17.4.1 Triggers: pushes to the engine branch that touch code, content or config; manual dispatch; engine-prefixed tags. Self-hosted runners only for protected-branch pushes and tags, **never for pull requests from forks**, because a public repo would let strangers run code on them.
17.4.2 Unreal: a self-hosted Windows runner with an installed engine build for Windows and Android; a Mac runner (or remote build over SSH) for iOS; or Epic's `ghcr.io/epicgames/unreal-engine` images, which need every CI identity linked to an Epic account ([Epic containers](https://dev.epicgames.com/documentation/unreal-engine/quick-start-guide-for-using-container-images-in-unreal-engine)). **No engine source in the repo, ever.** BuildCookRun for Shipping; Gauntlet for automated tests.
17.4.3 Unity: game-ci `unity-builder` (MIT) with `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` as repository secrets; Android on Linux, Windows on Windows, iOS project on Linux then an Xcode 26 archive on macOS ([game-ci](https://www.github.com/game-ci/unity-builder)).
17.4.4 Emulator smoke test on every push (port of `tools/emulator_smoke.sh`): API 34, google_apis, pixel_6 profile, swiftshader GPU, no audio; install with permissions; launch; wait 45 s; screenshot home; Enter starts a bot match; wait 40 s; screenshot; swipe the left stick forward; screenshot; then **1,500 monkey events, seed 1071, throttle 150 ms**, no system keys or app switching. Fail if the process died, monkey saw a crash or ANR, the crash buffer names the package, or any engine script/ensure error appears in logcat (G: `.github/workflows/emulator.yml`, `tools/emulator_smoke.sh`).
17.4.5 Headless checks per push: unit tests (20.2), every map with autoplay for 40 s counting errors, secret scan (gitleaks), licence-register check, global-time-scale grep (4.6.1), asset budget validator (16.2.5).
17.4.6 iOS needs Xcode 26 (the iOS 26 SDK). Add an iOS Simulator boot-and-launch test, which Godot lacks.

### 17.5 Store and privacy needs
17.5.1 Google Play: AAB, a **release keystore kept in CI secrets** (Godot uses a debug keystore), target API at Play's current minimum, Play Asset Delivery if the base exceeds the size limit, Data Safety form (e-mail, user id, chosen name, voice transient and not stored, diagnostics with log tail, device info, no ads, no sale).
17.5.2 App Store: Apple Developer Program, distribution certificate and profile (fastlane match), bundle `com.otuken.arena`, **Sign in with Apple**, **in-app account deletion**, microphone and local-network usage texts in EN and TR, the multicast entitlement for LAN discovery, privacy nutrition label matching 17.5.1.
17.5.3 Privacy policy and terms updated for the ports: e-mail accounts, voice relayed through the host and not stored, crash reporting if added, in-app deletion, EU data location.
17.5.4 Package ids: keep `com.otuken.arena` for whichever engine ships to the stores; internal test builds of the other engine use `com.otuken.arena.unreal` / `.unity` so they can sit side by side **[DECIDE]**.

### 17.6 Private content repository
17.6.1 Fab/Megascans, Mixamo, purchased marketplace assets, MetaHuman/CC5 source files and any other non-redistributable asset live in a **private** repository (or private LFS storage). CI checks it out with a read-only deploy key stored as a secret, into a git-ignored folder (UE `Content/Private/`, Unity `Assets/Private/`). The public branches hold only own work, CC0/CC BY/OFL assets and code.
17.6.2 Builds made without the private repo must still run, with grey placeholder meshes, so contributors and fork CI can build.
17.6.3 Cooked builds are distributed as games, which the Fab Standard Licence allows; raw or imported asset files are never published.

---

## 18 Per-engine architecture

### 18.1 Shared principles
18.1.1 The **simulation core is data + one damage function + one status map**, written once per engine and unit-tested against the Godot numbers (20.2). Engine frameworks carry networking, input, UI, audio and rendering.
18.1.2 Fixed 60 Hz simulation for gameplay rules (statuses, zones, cooldowns, objectives); render at any rate.
18.1.3 All tunables live in data assets generated from one exported JSON of the Godot data (`data.gd`, `abilities_data.gd`, `maps.gd`, `loc.gd`, `voice_lines.gd`, `hero_story.gd`) plus the Unity `HeroDb.cs` for heroes 9–12. A converter script produces UE DataTables/DataAssets and Unity ScriptableObjects from the same JSON, so the two ports cannot drift.
18.1.4 Same seeds, same noise: port FastNoiseLite and Godot's RNG (PCG32) where layout depends on them (grass seed 1071, prop seeds 840/552, footsteps 2207); otherwise maps are deterministic from the grids.

### 18.2 Unreal Engine 5.9 (5.8 acceptable)
18.2.1 Project: C++ project from the Third Person template; Lyra used only as a reference (Common UI layer stack, input tag binding, health component pattern). Modules: `OtukenCore` (data, damage, statuses, no engine gameplay dependencies beyond Core/CoreUObject), `OtukenGame` (characters, abilities, modes, bots), `OtukenUI`, `OtukenNet` (beacon, lobby), `OtukenBackend`, `OtukenVoice`. Automation tests in `OtukenTests`.
18.2.2 Abilities: GAS. One Ability System Component on the PlayerState (survives respawn); attribute set with Health, Armour, Shield, Overhealth, MoveSpeedMul, UltCharge; each hero ability a `UGameplayAbility` with its cooldown as a Gameplay Effect; hero definitions as `UPrimaryDataAsset`. Gameplay Cues carry VFX/SFX (one cue per 15.1 primitive with parameters).
18.2.3 Statuses and damage: **do not** model the status rules as stacking Gameplay Effects. Godot's rule is "keep the max time, last value wins" with a fixed 16-step damage order (3.3); a custom `UOtukenStatusComponent` (a FastArray of {status, until, value}) and one C++ `ApplyDamage()` implementing 3.3 exactly are simpler and testable. GAS tags mirror active statuses for ability blocking (`can_act`).
18.2.4 Movement: Character Movement Component subclass. GravityScale 2.449, JumpZVelocity 750 cm/s, MaxWalkSpeed per hero × 100, the acceleration lerp of 4.1.2 in `CalcVelocity` (same on ground and in air), dashes as a custom movement mode carried in saved moves so they predict, capsule half-height 100 cm. Escape hop (4.2.5) and anti-sink in the same component.
18.2.5 Terrain and craters: a chunked runtime mesh (Geometry Script dynamic mesh or a procedural mesh component) over the 257 × 177 height grid in 16 × 16-cell chunks; a dig rebuilds only touched chunks and their collision. Landscape is not used because runtime sculpting of a Landscape in packaged builds is not supported in the way the crater rule needs. The 512 m backdrop is a baked static mesh with LODs.
18.2.6 Navigation: Recast nav mesh with runtime generation **Dynamic**, agent radius 50 cm, height 175 cm, step 50 cm, slope 42°, cell 25 cm; rebuild tiles around a crater 0.6 s after the last dig; the escort cart as a dynamic obstacle. Bots: an AIController running the utility brain of section 5 in C++ at 20 Hz (a Behavior Tree adds nothing for this brain); bots activate the same GAS abilities as players.
18.2.7 Networking: listen server; `OnlineSubsystemNull` for sessions plus the custom beacon of 11.2; replicated characters with CMC prediction; projectiles as replicated actors or a pooled projectile manager replicating spawn events (prefer events: 15 Hz positions were enough in Godot); lag compensation by a rewind buffer of capsule transforms on the server. Packet encryption on for the password exchange. Net update 30 Hz for characters.
18.2.8 Rendering: Windows on DX12 with Lumen and virtual shadow maps on High only; Medium with baked/distance-field lighting; mobile on the **mobile forward renderer** (no Nanite, no Lumen: Lumen does not run on iOS and only experimentally on high-end Android with the desktop renderer) ([Epic](https://dev.epicgames.com/documentation/unreal-engine/using-lumen-global-illumination-on-mobile-in-unreal-engine)). Device profiles map Low/Medium/High (9.2) to r.ScreenPercentage (67/85/100), shadow distance and cascades, and grass density. Grass: Procedural Foliage or HISM with the placement rules of 6.7.4, culled at 25 m.
18.2.9 UI: UMG with Common UI for the menu layer stack and Android back; HUD as one `UUserWidget` per region drawing with `NativePaint` where shapes are skewed (health blocks, cooldown wipes), or materials. String Tables imported from the exported CSV.
18.2.10 Voice: engine VoIP (Opus) on the listen server with a custom per-listener filter (12.2) and a positional `UVoipTalker` attenuation matching 12.3; EOS Voice only if online play is added.
18.2.11 Backend: `FHttpModule` client for 13.x; loopback listener on PC through `FTcpListener`; iOS `ASWebAuthenticationSession` and Android Custom Tabs via small platform modules; Sign in with Apple through the iOS platform module.
18.2.12 Audio: Submixes per bus, MetaSounds for synth clips (or baked WAV), attenuation assets per 14.x.
18.2.13 Licensing: 5% royalty on lifetime gross above USD 1M per product (Epic Games Store revenue excluded) ([Epic](https://www.unrealengine.com/en-US/license)); the December 2026 EULA update reportedly raised other thresholds ([GamingOnLinux](https://www.gamingonlinux.com/2026/12/epic-games-get-more-generous-with-the-new-unreal-engine-5-9-eula/)); read the current EULA before release. UE6 Early Access is expected around early 2027, so plan a migration decision within about a year.
18.2.14 Repo: `.gitignore` for Binaries, Intermediate, Saved, DerivedDataCache, `Content/Private`; Git LFS for `.uasset`/`.umap` of own content; no engine source, no Fab files (1.5.2).

### 18.3 Unity 6000.3 LTS, URP
18.3.1 Layout: `Assets/Otuken/{Core, Heroes, Abilities, Modes, Net, AI, UI, Maps, Audio, Voice, Backend}` each with an `.asmdef`; `Core` references nothing; `Tests/EditMode` and `Tests/PlayMode` with Unity Test Framework.
18.3.2 Data: `HeroDefinition`, `AbilityDefinition`, `MapDefinition`, `ModeDefinition` ScriptableObjects generated from the shared JSON; runtime state never written back into them. Prefabs loaded with Addressables.
18.3.3 Simulation: a plain C# `MatchSim` stepped in `FixedUpdate` at 60 Hz (`Time.fixedDeltaTime = 1/60`), holding units, statuses, zones, projectiles and modes, with MonoBehaviours as views. This keeps the host simulation and unit tests independent of scenes.
18.3.4 Movement: kinematic controller (Unity `CharacterController` or a custom capsule sweep) implementing 4.1–4.3 exactly; own client prediction with an input buffer and replay on correction (NGO does not predict) **[FIX]**. FishNet is the fallback if prediction and lag compensation must come built in.
18.3.5 Terrain: Unity Terrain with a **257 × 257** heightmap covering the field plus banks (or a chunked mesh like 18.2.5 if the 257 × 177 grid must stay exact); digs use `TerrainData.SetHeightsDelayLOD` on the touched region, then `SyncHeightmap` once per frame. Backdrop baked as a mesh.
18.3.6 Navigation: AI Navigation `NavMeshSurface` with the 5.5.1 settings; `UpdateNavMesh` (async) 0.6 s after the last dig, on the host only; NavMeshObstacle with carving on the cart.
18.3.7 Networking: Netcode for GameObjects + Unity Transport in host mode; custom UDP beacon (11.2); custom messages for snapshots of projectiles and effects to keep bandwidth low; `NetworkVariable` only for slow state (score, mode state); server RPCs for ability presses with sequence numbers; DTLS or HMAC challenge for the password.
18.3.8 UI: **UI Toolkit** for menus and HUD, with `Painter2D` (generateVisualContent) for skewed health blocks, cooldown wipes and rings; one `PanelSettings` at reference 1280 × 720, match height; Localization package String Tables from the exported CSV. uGUI is acceptable for the touch layer if UI Toolkit multi-touch routing falls short.
18.3.9 Rendering: URP, **Render Graph only** (Compatibility Mode is gone in 6.3, so every custom renderer feature must use the Render Graph API). Quality tiers (starting points to profile): Low = render scale 0.67, Simple Lit, 1 hard cascade, baked lighting, grass sparse; Medium = 0.85, Lit, 1 soft cascade 35 m, APV, grass sparse; High phone = 1.0 (STP on Vulkan/Metal), 2 cascades 60 m, half-res SSAO After Opaque, grass full; PC = native or STP, 4 cascades, volumetric light via CristianQiu's open-source URP package (Render Graph ready), dense GPU grass (earlier report: *Ultra realistic graphics for Ötüken*). STP needs compute and does not run on OpenGL ES, so Low keeps bilinear.
18.3.10 Input: Input System actions asset; custom multi-touch layer for the floating stick and the fire-drag look (9.4.6); `PerformInteractiveRebinding` for keys.
18.3.11 Voice: Opus (Concentus or a native binding) over a separate UTP pipeline; positional `AudioSource` per talker with a logarithmic-to-inverse curve matching 12.3. Vivox only if internet play is added (free up to 5,000 PCU, but needs a login) ([Unity](https://docs.unity.com/en-us/vivox-unity/developer-guide/channels/positional-channels)).
18.3.12 Backend: a thin `UnityWebRequest` client for the five auth and three REST calls; loopback with `HttpListener` on Windows; platform plugins for ASWebAuthenticationSession, Custom Tabs and Sign in with Apple.
18.3.13 Heroes: glTFast editor import into prefabs with a Humanoid avatar; runtime glTF only for mods.
18.3.14 Audio: one AudioMixer with the 14.1 groups; synth clips baked to WAV.
18.3.15 Unity branch reuse: the current Unity branch's four hero scripts are the source for heroes 9–12 data, but the clean rebuild does not inherit its code or its drift (19.9).

### 18.4 Mapping table

| Godot 4.7 | Unreal 5.9 | Unity 6.3 |
|---|---|---|
| Node / scene tree | Actor + ActorComponents | GameObject + Components |
| PackedScene | Blueprint class / Level | Prefab / Scene |
| Signal | multicast delegate; GAS events and tags | C# event / Action |
| Autoload | GameInstance / World Subsystem | bootstrap service object |
| Resource / const dictionaries | DataAsset / DataTable | ScriptableObject |
| GDScript | C++ (+ Blueprint for content) | C# |
| Godot shader | Material graph / HLSL custom node | Shader Graph / HLSL |
| `@rpc`, ENet | UFUNCTION Server/Client/NetMulticast, replicated properties | NGO RPCs, NetworkVariable, custom messages |
| NavigationRegion3D | Recast (dynamic) | NavMeshSurface |
| Control `_draw()` | UMG / Common UI, NativePaint | UI Toolkit, Painter2D |
| InputMap | Enhanced Input | Input System |
| CPUParticles3D | Niagara | VFX Graph / Particle System |
| AudioServer buses | Submixes / Sound Classes | AudioMixer groups |
| `_physics_process` 60 Hz | fixed-step tick for the sim; CMC for movement | FixedUpdate at 1/60 |
| OS env switches | `FParse::Param` command-line flags | `Environment.GetCommandLineArgs` |

---

## 19 Fixes versus Godot

Every item is a deliberate change. Items marked **[DECIDE]** need a design call; the rest are required.

### 19.1 Networking
19.1.1 Predict the local player's movement and abilities; reconcile against the host (11.5.3).
19.1.2 Send button presses as sequence-numbered edge events, repeated until acknowledged, so no press is lost (11.5).
19.1.3 Lag compensation with a 200 ms rewind cap (11.5.4).
19.1.4 Snapshot or replication rate 20–30 Hz with quantisation (11.5.6).
19.1.5 Beacon carries an engine field; protocol numbers per engine (11.1.3, 11.2.1).

### 19.2 Voice
19.2.1 Opus with FEC and sequence numbers in place of 96 kbit/s μ-law (12.5).
19.2.2 Echo cancellation where the platform provides it (12.6).

### 19.3 Rendering and platform
19.3.1 One baked backdrop with LODs on every platform, in place of Terrain3D on desktop and a simple mesh on Android (6.3.6).
19.3.2 Ground markings as decals, not shader paint (6.7.2).
19.3.3 Use all three pebble meshes (6.7.5).
19.3.4 First-person arms authored per hero, not cut from the third-person mesh at runtime (4.5.7).
19.3.5 Prop and hero LODs (Godot has none) (16.2.5).

### 19.4 Rules, text and UI
19.4.1 Ship the `AbilityData` names; the legacy names in `data.gd` ("Roar of Turan", "Bozkurt Pack" and others) never appear (2.7.1).
19.4.2 Describe the game as 5v5 everywhere (`project.godot` still says "4v4 hero brawler") (1.2.3).
19.4.3 Seventh Floor text: say "+20% damage from more than 1 m above the target; arrows shot downward fly faster". Godot's text says "faster arrows from higher ground", but in code faster arrows come from aiming down (pitch < −0.05) and the damage bonus from height, two independent conditions (2.6.3.7).
19.4.4 CTF says "first to 2 rounds (at most 5)", not "best of three"; escort says "2 checkpoints", not three (7.3.6, 7.4.2).
19.4.5 Projectiles sweep a sphere of their stored radius; Godot ray-casts and never uses the radius (3.1).
19.4.6 A riding Albastı is hittable by projectiles at her carried position (proxy capsule on the target's back). In Godot she is a ghost with no collision, so projectiles pass through her while melee and area damage still hit her (2.6.6.4).
19.4.7 A unit with `noheal` does not consume a health kit (3.11.4).
19.4.8 End-screen CHANGE HERO opens the Play page with the hero row focused; Godot goes to the menu (8.2.22).
19.4.9 Phone health panel top left, as HISTORY intends; the Godot code still draws it bottom left (8.3.4).
19.4.10 Localise the admin menu, perf overlay, keycaps and provider names (8.2.24, 10.11).
19.4.11 PC keycaps show the current bindings, not hard-coded "E", "Shift", "Q" (8.3.5).
19.4.12 `vnote_change` points to the VOICE CHAT tab (10.11).
19.4.13 Bushes: Godot's comment promises concealment but no code reads it. Either implement concealment (hide enemies inside a bush from enemies more than 4 m away) or remove the claim **[DECIDE]** (6.4.2).
19.4.14 Turkish legal line laid out per language (10.11).

### 19.5 Bots and match flow
19.5.1 A bot replacing a departed human uses the room difficulty profile, not jitter 0 / reaction 0 / damage ×1, which made it stronger than Hard (5.1.2, 11.4.3).
19.5.2 CTF raiders include Wolf-kit heroes; Godot's `speed > 5` test never triggers because the top speed is 3.885 (7.3.8).
19.5.3 Bots can use an off-mesh jump link out of deep craters, in addition to the escape hop **[DECIDE]** (5.3.7).
19.5.4 Assists are tracked for every human (and bot) for the end table and stats, not only for the local player (3.7).
19.5.5 FFA: a tie at 20 kills does not end the match in Godot; keep it, but show "SUDDEN DEATH" in the status line so players understand **[DECIDE]** (7.6.1).
19.5.6 Hero change keeps heroes unique within a team and works online (7.1.5).
19.5.7 The death-screen hero row works online too (8.2.21).

### 19.6 Maps
19.6.1 Ergenekon landmarks follow the coordinates, not the code comment that calls −z "north" for the forge side (6.5.2).
19.6.2 The worn road follows each map's real route: the cart road on Ergenekon, the sinusoid elsewhere (6.7.3).
19.6.3 Per-map skies and fog are new art work, not parity **[DECIDE]** (6.6.5).
19.6.4 Verify the FastNoiseLite defaults (Simplex-Smooth, FBM, lacunarity 2, gain 0.5) against Godot output with a height-sample test (6.3.1, 20.3.1).
19.6.5 The escort cart is a dynamic nav obstacle; Godot leaves it out of the bake (5.5.6).
19.6.6 Drop the unused mirroring code path; the grids are already symmetric (6.4.6).

### 19.7 Security, privacy and stores
19.7.1 No keys in the repo; CI injects backend config; secret scan on every push (13.1.3).
19.7.2 Working Sign in with Apple on iOS (8.2.6, 13.2.3).
19.7.3 In-app account deletion through an Edge Function (13.3.6).
19.7.4 Native mobile OAuth (ASWebAuthenticationSession / Custom Tabs, `otuken://auth`), relay as fallback only (13.2.2).
19.7.5 Refresh the access token before expiry during long sessions (13.2.5).
19.7.6 Privacy policy states that voice is relayed through the host and not stored (12.13).
19.7.7 Privacy policy mentions e-mail accounts, not only Google and Apple (17.5.3).
19.7.8 Hide `role` from anonymous reads through a view (13.3.6).
19.7.9 Rate-limit anonymous feedback (13.3.6).
19.7.10 Room password hashed and sent over an encrypted channel (11.3.3).
19.7.11 Refresh token in platform secure storage (13.2.5).
19.7.12 Release keystore and AAB for Play; signing material only in CI secrets (17.5.1).
19.7.13 Request the iOS multicast entitlement for LAN discovery (11.2.5).
19.7.14 Admin role checked by the server-side profile, never trusted from a local file (8.2.24).

### 19.8 Assets and documentation
19.8.1 Record the logo's author and licence before release (16.1.5).
19.8.2 Drop the unused Cinzel and Barlow fonts (16.4.2).
19.8.3 Settle the design-vs-build hero looks (16.2.3).
19.8.4 Give Şulmus a lore entry with sources or mark it as design (G: `docs/lore/heroes.md` has none).
19.8.5 Keep a licence register checked by CI (16.5.1).

### 19.9 Unity-branch drift (Godot wins on shared rules)
19.9.1 Stone projectiles use gravity **3** (Godot), not 6 (Unity).
19.9.2 Wolf-dash trail zones drop every **0.07 s** (Godot), not 0.08 (2.6.9.4).
19.9.3 Şahmaran's spit is its own kind `venom` with gravity **6**, keeping the Unity behaviour for the new hero without changing `stone` (2.6.11).
19.9.4 The 4 new heroes' shots get their own kinds (sky, dart, spirit, venom) and colours, instead of Unity's fallback to purple "curse" (15.3.4).
19.9.5 Erlik's tamu burn lasts **3 s** (Godot), not 2.5 s.
19.9.6 Mergen's faster-arrow rule follows Godot (aim pitch < −0.05), not the Unity rule.
19.9.7 Dash contact distance is reach + **0.3** (Godot), not 0.35.

That is 65 items: 61 required and 4 open design calls (19.4.13, 19.5.3, 19.5.5, 19.6.3).

---

## 20 Acceptance checklist

Each item is a pass/fail test. Run the automated ones in CI on every push (17.4.5).

### 20.1 Build and repository
20.1.1 Artifacts are named exactly as in 17.3 and the version matches VERSION and the tag.
20.1.2 Android versionCode for 0.6.0 build 42 is 600042.
20.1.3 The secret scan finds no keys, tokens, passwords or e-mail addresses in the repository history of the port branch.
20.1.4 The Unreal branch contains no engine source and no Fab/Megascans/Mixamo files; a CI check rejects `.uasset` files under Fab-named folders and any file larger than 100 MB.
20.1.5 A build without the private content repo launches and plays a bot match with placeholders.
20.1.6 The emulator smoke test (17.4.4) passes: 1,500 events, seed 1071, no crash, no ANR, no script error.

### 20.2 Simulation unit tests
20.2.1 Alp takes a 100-damage frontal hit with Felt Shield up: 11.25 damage (× 0.1125).
20.2.2 Headshot on Tepegöz × 3, on anyone else × 1.5; with The Peri's Ring, a body hit does 0.
20.2.3 Pools absorb in the order overhealth → shield → armour, with armour cutting each hit by 30% (3.4).
20.2.4 Every step of the 16-step damage pipeline (3.3) has a test that fails if the order changes.
20.2.5 Status refresh keeps the max time and the last value (3.8).
20.2.6 Ult charge caps at 100 and the per-hero rates of 3.6 match.
20.2.7 Every hero's pools and cooldowns match the tables of 2.4 and 2.5 (data-driven test over all 12; it fails on an empty hero list).
20.2.8 Jump apex 1.17 m ± 0.02 and airtime 0.63 s ± 0.02 with gravity 24 and jump 7.5.

### 20.3 World
20.3.1 `base_height` matches Godot at 100 sampled points per map within 1 cm.
20.3.2 Ten blasts on one spot give a crater exactly 1.20 m deep; one blast of flat radius 3 gives 1.0 m.
20.3.3 Nav mesh rebuilds within 0.6 s + bake time after the last dig, and a bot routes around a new crater.
20.3.4 The Ergenekon road length is 129.5 m ± 0.1.
20.3.5 Grid parsing reproduces the per-map counts of 6.4.

### 20.4 Modes
20.4.1 Control: one hero claims a neutral point in 4.5 s ± 0.1, flips an enemy point in 9.1 s ± 0.1; five heroes claim in 2.2 s ± 0.1; an uncontested hold from 0 reaches 100% in 71.4 s ± 0.2; score caps at 99% while contested.
20.4.2 CTF: carrier speed × 0.85; dropped flag returns after 12 s; first to 2 rounds wins; a 5-round draw ends as a draw.
20.4.3 Escort: three attackers push the full road in 103.6 s ± 0.5, one in 136.3 s ± 0.5; checkpoints at 38.85 m and 80.29 m each add 90 s; rollback starts after 10 s at 0.4 m/s and stops at the last checkpoint; overtime ends 3 s after the last attacker leaves.
20.4.4 TDM ends at 30 kills or 480 s; FFA at 20 kills or 420 s with 8 heroes.

### 20.5 Bots
20.5.1 At 20 Hz think rate, Easy/Normal/Hard bots use the jitter and reaction of 5.1; a replacement bot uses the room's profile.
20.5.2 A 5v5 Normal bot match on each map finishes without a bot stuck for more than 10 s (logged by the stuck detector).
20.5.3 Median time-to-kill in a Normal 5v5 bot match is within ±15% of the Godot build on the same map (Godot's intent was about 8 s before pass #17, 3.3.19).

### 20.6 Feel and HUD
20.6.1 Hit marker life 0.3 s (0.45 s on a kill); damage numbers merge within 1 s; hurt arcs fade in 1.2 s.
20.6.2 No feel effect writes server state; the global-time-scale grep finds nothing in gameplay code (4.6.1).
20.6.3 Local hitstop never exceeds 120 ms (150 ms for the Earthshaker test value) and never pauses input.
20.6.4 Every screen in 8.2 exists in TR and EN and fits 1280 × 720 and a 19.5:9 phone with a notch.
20.6.5 Touch buttons measure their mm sizes (9.4.1) within ±0.5 mm on two phones with different DPI.

### 20.7 Online and voice
20.7.1 Ten players (mixed PCs, or mixed phones) join one LAN room and finish a match; a PC and a phone are refused each other with the platform message.
20.7.2 Refusal order: protocol → platform → password → in match → full.
20.7.3 A room disappears from the browser 3.5 s after its host closes.
20.7.4 With 100 ms added latency and 2% loss, no skill press is lost in 200 presses, and the local player's movement shows no visible rubber-banding on flat ground.
20.7.5 Voice: a talker at 29 m is heard, at 31 m is not; group mates are heard at any range; per-player mute works.
20.7.6 A departing client's seat becomes a bot within one second.

### 20.8 Accounts and stores
20.8.1 Google sign-in works on Windows (loopback), Android (Custom Tabs) and iOS (ASWebAuthenticationSession); Apple sign-in works on iOS.
20.8.2 A name breaking the rule (3–20 characters, allowed set) is refused; a second change inside 7 days is refused with the "once a week" message.
20.8.3 DELETE ACCOUNT removes the auth user and profile.
20.8.4 An anonymous request cannot read `role`.
20.8.5 A session open for longer than the access-token lifetime can still save a profile change.

### 20.9 Performance
20.9.1 Simulation steps at a fixed 60 Hz on all targets.
20.9.2 PC High holds 60 FPS at 1080p in a 10-unit fight on a mid-range GPU **[DECIDE]** the reference GPU.
20.9.3 Phones hold the 30 FPS cap on Medium on a reference mid-range Android phone and an iPhone 13 class device for a full match, with battery temperature logged.
20.9.4 CI rejects gameplay code that calls global time dilation (`SetGlobalTimeDilation`, `Time.timeScale`).

---

## Conclusion

The Godot build is a better port source than its renderer suggests. Its gameplay is a small set of hard constants, one damage function and one status map, so the real risk in the ports is not missing features but quiet drift. The Unity branch has already drifted in seven places in only four heroes. The strongest safeguard in this spec is therefore not any engine choice. It is the shared JSON export with converters into both engines, plus unit tests pinned to Godot's numbers (Felt Shield 0.1125, 1.20 m craters, 71.4 s holds, 103.6 s escort pushes). With those in place, either team can replace any plumbing and still prove the game is the same game.

The second takeaway is that the work that makes the ports better than Godot is mostly outside the art. Prediction, button-edge input, lag compensation, Opus voice, native sign-in, Sign in with Apple, in-app account deletion and keys out of the public repo are the changes that let Ötüken pass store review and feel fair online. They should be scheduled ahead of the realism pass, not after it. Feel effects follow one rule: they stay local and cosmetic and never touch global time. That keeps the juice from breaking a ten-player match.
