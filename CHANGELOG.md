# Changelog

Versions follow [Semantic Versioning](https://semver.org): MAJOR.MINOR.PATCH. While the major version is 0 the game is in early development and anything may change between minor versions.

## Unreleased

- Fixed: Continue with Google did nothing on iPhone. After choosing your account, go back to the game and it signs you in.
- Rebind your keys on PC: Settings → Controls → Key bindings.
- Accounts with an admin or developer role get a test menu (F9, or under Pause): god mode, no cooldowns, full ultimate, FPS overlay, game speed, map and mode, how many ally and enemy bots, kill all foes, restart.
- On phones your health is shown top left, where thumbs don't cover it.
- Fixed: Tepegöz and other heroes sometimes sank into the ground.
- Fixed: a light blue band across the top of the home screen on wide phones; the home screen has no sky now, just the dark night behind the scene.
- Fixed: on 3:2 laptop screens the emblem on the login page was cut off at the right edge; it now fits beside the sign-in card on every screen.
- The login pages have their own painted night steppe that fills every screen: no horizon line or dark strip showing through.
- Voice lines are no longer shown as subtitles (they can be turned back on in Settings).
- Big full-screen displays draw the 3D at most 1080 pixels tall, so laptops with built-in graphics run much faster; the HUD stays sharp.
- Fixed: installed builds (phone and PC) did not include the online settings, so they skipped sign-in and could not send feedback.
- Smoother play: the menu's background match is 2 v 2 instead of 5 v 5, bots decide 20 times a second instead of every frame, and a slow frame can no longer pile up more than 4 physics steps.
- Sign up and sign in with email and password too. After signing up you confirm your email (click the link, or type the code once emails carry one), then press I CONFIRMED, SIGN IN. Forgot your password? A code by email sets a new one.
- You sign in to play: a new login page over the night steppe, with Google (Apple coming soon), runes drifting along the edges and embers rising. Your first sign-in makes your account; a sign-up page then asks for the name other riders see and your avatar.
- Fixed: the Google, Apple and Sign out buttons, and picking an avatar, did nothing when pressed.
- Picking an avatar no longer fails with "name taken" when your device name is not a valid account name.
- On PC the game opens full screen by default; a window can still be chosen in Settings → Video.
- Sign in with Google is switched on.
- The game is connected to its Supabase project: feedback goes straight to the team.
- The home screen shows the hero from the front again, not from above.
- Ötüken's own display font, Otuken Orkhon: tall chisel-cut capitals after the Orkhon and Yenisey runes, with the Turkish letters and the real Orkhon runes. Used for titles, hero names, the logo and OYNA.
- Erlik's shade is now the fallen hero themself, risen as a see-through ghost, in place of a dark capsule.
- Zoom on the hero on the home screen and HEROES page: mouse wheel on PC, pinch with two fingers on phones.
- New fonts: carved Cinzel capitals for titles and hero names, angular Rajdhani for buttons and tabs, Inter with even-width numbers for text and stats.
- OYNA / PLAY nearly fills the gold button; the mode and map line moved just above it.
- Feedback now reaches us: it goes to the online backend, or, until that is switched on, opens a filled-in GitHub issue in your browser.
- Photo upload is gone; pick one of 48 built-in avatars (8 hero portraits, 40 Orkhon rune emblems).
- New ACCOUNT settings tab: name, avatar, and Google / Apple sign-in (switched on once the Supabase project is set up).
- The HEROES page shows the hero from the front again, at eye level.
- The menu scene fills the screen right up to the tabs (no empty band of sky), and the performance readout is one faint line at the top right, under Settings.
- Menus run much faster on phones; the top-bar tabs are bigger on touch screens; Albastı no longer blinks on the home screen; the performance readout has its own box and no longer covers text.
- The HEROES page shows the hero up close, and a hero no longer shrinks after switching.
- No more yellow ring around your own hero; rings now only show spawn protection and stuns.
- Picking a hero plays a short intro: they rise onto the dais and turn to you in a flash of their colour, the fires flare, and they greet you with their signature move.
- A STATISTICS page: your career numbers, each hero's record and each mode's, saved on your device after every match.
- A tutorial for new players (offered on the home screen, replayable from Settings), a how-to-win note the first time you play each mode, and matchups on each hero's story page.
- The score at the top has no dark plate any more, like the health bars.
- The hero's dais sits on the real ground in the middle of the screen; the grass no longer covers it.
- Heroes speak: lines for skills, ultimates (enemies hear a different, threatening one), takedowns, falling and spawning, in Turkish and English, shown as subtitles until recordings are added.
- Settings → Sound has separate sliders for master, music, sound effects, hero voice lines and ambience, plus mute in background; voice chat settings moved to their own VOICE CHAT tab.
- Voice chat noise suppression (Off / Normal / Strong), mic sensitivity, and a mic test with a live level meter in Settings → Audio. In online matches the pause menu lists voices with mute buttons.
- Online matches show a mic over each player: green and pulsing while they talk, crossed out when their voice is off or muted. The first few online matches explain that voice chat works by distance and how to talk.
- Settings → Game → Performance readout: Off, FPS (with frame time), or Full (also memory, video memory, draw calls, and battery/CPU temperature on Android).
- Your takedowns show under the crosshair with the victim's portrait, streaks (double, triple...), assists and your match count; the death screen says who took you down.
- No more coloured circles under the heroes' feet.
- Change hero in your base without pausing: the hero button (top left, H on PC) appears while you are in your spawn area and swaps your hero at once; the match keeps running. After a death you can still pick who you come back as.
- Pick your hero right on the play page before starting.
- Skill effects are calmer: they fade when right in front of the camera and glow less white, so your own skills no longer wash out the screen.
- Changing hero and reading their story moved to the HEROES page (top bar): pick a hero, then press STORY next to SELECT. The home screen keeps only the hero and PLAY.
- Craters can't become death pits any more: blasting the same spot again widens the hole instead of digging deeper (at most 1.2 m), and anyone stuck in a hole hops out by moving toward the edge.
- The dais banners are richer: ram's horns, a rhombus border, Orkhon runes, a pointed hem with tassels. The star emblem is replaced by the Kut tree (tree of life).
- The PLAY button on the home screen is smaller.
- New logo: the wolf on a rock inside a turquoise crescent, in a gold rounded-square frame, on the app icon, the splash screen, the top bar and the wolf banners of the dais.
- Turquoise instead of blue: your team, shields, ally names and the menus now use the logo's turquoise and dark teal.
- Health bars look like Overwatch's: slanted blocks of 25 points (white health, yellow armour, turquoise shields) floating over the game with no plate behind, and the big number above.

## 0.5.0 (2026-12-11)

- iPhone builds are named by semantic version: releases as Otuken-X.Y.Z, test builds as Otuken-X.Y.Z-dev.N+commit.

- The hero now stands on the Sun Dais: a round stepped stone dais with a turquoise-and-gold sun and Orkhon runes inlaid in the top, six braziers with real flickering fire that lights the hero, banners of the wolf and the eight-pointed star moving in the wind, and a stone wall behind. The home screen is at dusk; matches stay in daylight.
- Drag on the home screen to turn the hero round; they turn back to face you after a few seconds.
- Gyro aiming no longer turns the view the wrong way on the iPhone.
- The home-screen hero comes alive: each one breathes at their own pace, glances around, and every few seconds makes a move from their story. Asena sniffs the wind and howls, Mergen draws his bow, Umay raises her arms in blessing, Tepegöz and Erlik loom, Albastı flickers as if changing shape, and Şulmus shrugs and beckons. Erlik stands in black smoke, Umay among gold motes, Albastı among red embers, Asena in blowing snow. They stand on a new stand after the Göktürk memorial sites: an octagonal stone platform with a felt-red top, Orkhon runes (Tengri, Ötüken) on a gold border, and balbal stones behind.
- Names: everyone in a match has a name. You play under your own name (asked once on first launch; 3-16 letters, rude words refused) and bots get old Turkic names such as Bilge, Tonyukuk and Tomris. Names show in the kill feed with the hero's portrait, in the end-of-match table next to the hero, and above heads: allies always, enemies up close.
- New logo: a howling wolf on a turquoise crescent with a star, used for the app icon, the splash screen and the top bar.
- Phone controls: smaller buttons sized for the real screen (fire 13 mm, skills, alt fire and jump 9 mm, ultimate 10.5 mm) in a tight cluster in the bottom-right corner, so the right side is free for looking. A button layout editor in Settings → Controls lets you drag buttons, resize each one, switch to large buttons or reset; buttons too close to each other turn red. New settings: button opacity, and gyro aiming (turn the view by turning the phone) with its own speed. On phones your health panel moved to the bottom-left corner, and its portrait is no longer cut off.
- New mode: Herkes Herkese (Free-for-all) on the Ötüken plain. Eight heroes, everyone on their own, first to 20 takedowns in 7 minutes. You respawn at the spot furthest from the fighting, the score bar shows your takedowns against the leader's with your rank, and bots hunt the nearest hero. Bots only for now.
- Sound: throat-singing music on the home screen with steppe wind (a Music volume slider in Sound settings), a war horn when the match starts, and new sounds for menu taps, winning, losing, capturing, dying, respawning, shields, dashes and big heals. All clips are CC0 from Freesound and listed in assets/sounds/README.md.
- Fixed: crashes on phones with Mali graphics (such as the Huawei P30) during matches; the far mountains use a lighter backdrop on Android.
- New mode: Ölüm Maçı (Team Deathmatch) on the Ötüken plain, first side to 30 takedowns.
- One big PLAY button on the home screen opens a page to pick the mode, the rival strength, and whether to play against bots or players. Back buttons on every page, the Android back key works, and buttons are bigger on phones.
- Picking a mode no longer restarts the game, and a loading screen with a progress bar covers the map being built.
- Change hero while waiting to respawn.
- Small red arcs around the crosshair show where damage came from, and the screen edge pulses when health is low.
- Balance: every hero has 25% more health; headshots do 1.5x.
- Thrown axes, stones and snares no longer glow.
- Fixed: a crash when the map changed while bots' paths were still being worked out; bots stuck in their camp at the start on phones.
- A simpler logo.
- Settings in four tabs: Game, Graphics, Sound and Controls. Graphics has a quality preset (Low, Medium, High, or Custom once you change something), 3D resolution, a frame limit (30, 60, 90, 120 or none; phones start at 30), shadows (off, low, high) and grass (off, sparse, full); on a PC also window, borderless or full screen, the window size and VSync. Controls has a HUD size setting.
- New phone buttons: a bigger fire button set in from the edge, the two skills and the ultimate on an arc around it, alt fire and jump beside it. Cooldowns show as a dark clock wipe from 12 o'clock with the seconds (tenths in the last two), a ring pops when a long cooldown is over, a slash shows when you cannot act (stunned, underground), and the ultimate fills a warm ring and glows gently when ready.
- New PC HUD: your health at the bottom left (portrait, a big number, a notched bar with a drain trail, a red pulse when low), the ultimate as a ring at the bottom centre that turns into a lit Q, and the abilities as tiles at the bottom right with their keys on keycaps underneath. An "alive" count (5 v 4) sits above the kill feed.
- Bigger battlefields: 112 by 72 m, laid out on a 2 m grid, with cover from the steppe instead of long walls. Grassy ridges with larches on their crests split the lanes, with saddles to cross. Groves of larch (some gone autumn-gold) and white birch, raided yurts (a heap of felt with the lattice still standing, roof poles sticking out, the crown ring fallen), broken carts down on one wheel, overturned caravan wagons, and piles of chests, bales and sacks. Tree trunks and yurts are full cover, carts and chests are low cover to shoot over, and the crowns are high enough to see under. Ötüken keeps one roofless stone hall and a dry-stone ring round the Kut Tree; on the Orkhon steles the khanates' fortresses stay walled, but the central mound is ringed by balbal stones and low walls, with herders' camps on the flanks. In Ergenekon short crags line the pass with wide breaks, a plundered caravan is strung along the road, and wooded hills rise and fall along the flank paths.
- Camps come alive: horses and cows graze in wattle-fenced corrals (the heads dip and the tails swish), whole felt yurts stand beside the raided ones, and ruined mud-brick huts have a door, a window, roof beams, a sagging reed roof and a fallen corner. Carts and wagons roll on spoked wheels, the raided yurts are an open lattice with torn felt instead of a heap, and bushes are woody stems with leaves and yellow flowers.
- Swallowed by Tepegöz: you now see the giant who has you (the view pulls out in front of it), with a card naming them, a countdown to being spat out and what it costs, over a throbbing stomach-red edge. Everyone else sees the giant's belly swell, the swallowed hero's portrait over its head, and a kill-feed line; there is a gulp, and a burst when they are spat out.
- Ranged shots are easier to read: orbs are a solid ball in the thrower's colour with a faint halo in their side's colour instead of a white glare, trails are thinner, and a small flash at the thrower's hand shows where a shot came from. Ability glows and effects are smaller and dimmer, especially close to the camera.
- Faster: static props are merged into a few meshes, fewer things cast shadows, the navigation mesh is rebuilt in the background, distant heroes animate less often, and bots decide on abilities a few times a second instead of every frame.
- A new home screen. Your hero stands large in the steppe scene, with their name, title and abilities at the bottom left and Change Hero and Story buttons. A top bar has the Play and Heroes tabs, language, feedback and settings. A news card sits at the top left. Everything to start a match is in one column at the bottom right: the game mode, rival strength, Player Match, and a big Vs Bots button (Enter on a PC). H hides the interface so only the scene shows. The Heroes tab has the whole roster with every ability explained.
- The logo and app icon are turquoise instead of red: the wolf and the warrior stand in deep navy under the white crescent and star, inside the gold ring.
- An iPhone build: GitHub builds it on a Mac (Actions > iOS build), as a file you can install on your own iPhone with Sideloadly and a free Apple ID. See docs/ios.md, which also covers the Apple Developer Program from Türkiye. On iPhones, rooms are joined by the host's address until Apple grants the network permission for finding them automatically.
- A game log for tracking down problems: every run writes a file in the game's logs folder (the last eight are kept) with the version, device, graphics chip and settings, what happened in rooms and matches, and every error with where it came from. Settings on a PC has a button that opens the folder; feedback reports include the last lines.

## 0.4.0 (2026-12-10)

Friends, groups and voice chat, locked rooms, bigger maps with real cover, a new logo and new fonts.

- Voice chat in player matches. In a match a voice carries about 30 m and comes from where the speaker stands, so enemies nearby can hear you too; your group always hears you wherever they are. In the room everyone hears everyone. Push to talk (hold V on a computer, tap the mic button on a phone) or open mic, a voice volume setting, and a mute button for each player. Nothing is recorded.
- Friends: press FRIEND next to a player in a room. They are asked whether to add you back. Your friends list shows which room on your network a friend is in, with a button to join them.
- Groups: press GROUP next to a player to invite them. A group sits on the same team, changes sides together, always hears each other, and a room with your group in it is marked in the room list.
- Rooms can have a password. Locked rooms are marked in the list; a wrong or missing password is turned away with a clear message.
- A new logo: a howling grey wolf and a Göktürk warrior with a tuğ on the Ötüken ridge, under the white crescent and star on Turkish red. It is the app icon and sits beside the title in the menu.
- New fonts: Barlow for text and Barlow Condensed for titles and buttons (SIL Open Font License), sharper and easier to read on phones.
- Phones play with phones and computers with computers: a room only lists and admits players of its own kind, and says why when it turns someone away.
- The battlefields are 1.6 times larger (about 77 by 45 m), with longer round and cart timers to match.
- More cover with more than one angle: walled yards at each camp with two exits, low stone walls around the objectives that can be shot over, tall ruined walls on the flanks, and a walled gate on the cart road.
- Healing spots on every map: a small skin of kımız (+75, back in 12 s) and a big bronze cauldron of broth (+250, back in 25 s). Bots that are hurt go for them.
- The kağnı is solid cover now. Its lantern and ring show what it is doing (moving, contested, rolling back), the oxen walk, nod and swish their tails, the cart rocks on the road, and it carries a tuğ, a shaman's drum and water skins.
- Each hero moves in their own way: Tepegöz takes long, slow, heavy strides, Asena short quick ones, Albastı drifts above the ground. Heroes lean into turns and sudden starts, and other heroes turn smoothly.
- Footsteps: light, medium, heavy and armoured steps, heard in 3D. Enemies are louder than allies, your own steps quietest; Albastı makes none.
- Your own portrait: pick a photo of your face in Settings and it becomes your portrait in the HUD, the lobby, the kill feed and the end screen. It stays on your device; other players see your hero.
- Smoother ability effects: shockwaves race out and break apart instead of fading evenly, domes and beams grow in with a little overshoot, sword swings sweep across with a bright leading edge, and glows are softer so fights stay readable.

## 0.3.0 (2026-12-10)

Maps and modes, player matches, and much clearer combat.

- Three battlefields, each with its own mode:
  - Kut Ağacı on Ötüken: hold the Kut Tree.
  - Tuğ Kapma on the Orkhon steles: seize the enemy tuğ and bring it home, best of three rounds.
  - Göç in Ergenekon: escort the ox cart carrying the smith's fire to the pass in the iron mountain. A guide line on the ground, checkpoints that add time, roll-back, overtime and a progress bar.
- Player matches: rooms on the same Wi-Fi network, or join by address. Two sides of five; bots take empty seats. Ready up, the host picks the map and starts.
- The main menu offers vs bots or a player match.
- Hits are easy to read: a crosshair marker (white for a body hit, gold for a headshot, red with a ring for a kill), hit and headshot sounds, a flash on the enemy, damage numbers over their heads, and vibration on phones.
- Settings: your name, third person (default) or first person, look speed, invert look, volume, graphics quality, damage numbers, vibration, FPS counter, language.
- A feedback form, and a story page for every hero with tips on how to play them.
- Portrait tokens beside hero names in the menu, the kill feed and the scoreboard.
- A new app icon.

## 0.2.0 (2026-12-08)

The game moves to the Godot engine and becomes a first-person 5v5 shooter.

- Godot 4.7 with Jolt physics, destructible voxel ground, Terrain3D scenery, Effekseer effects and Recast navigation.
- 5v5 matches with realistic heroes, first-person hands and weapons, a kill feed and real sound effects.
- Ability buttons show icons instead of text.

## 0.1.0 (2026-11-24)

First playable version.

- 4v4 matches on the Ötüken plain: hold the Kut Tree until your side's claim reaches 100%.
- Eight heroes from Turkic mythology in two sides. Tengri's Host has Alp Er Tunga, Asena, Mergen and Umay; Erlik's Horde has Tepegöz, Albastı, Şulmus and Erlik. Each hero has a weapon, a skill and an ultimate.
- Bots fill every other seat; rival strength can be Easy, Normal or Hard.
- Touch controls (two sticks plus ability buttons), with keyboard and mouse in the editor.
- Android APK and an unsigned iPhone build for Sideloadly, built in the cloud.
