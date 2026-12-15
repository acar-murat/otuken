# Ötüken: development history and handbook

**Golden rule of this project: update this file after every commit.** Add what changed, why,
problems hit and how they were fixed, and screenshots (in `docs/history/`). A new session starts here.

## 1. What the game is

- Ötüken is an original 5v5 hero shooter built on Turkic mythology, with 8 heroes: Alp Er Tunga, Asena, Mergen,
  Umay (Tengri's side) and Tepegöz, Albastı, Şulmus, Erlik (Erlik's side). Their lore is in `docs/lore/`.
- **Modes, each tied to a map** (`scripts/maps.gd`, `Maps.LIST`):
  - Kut Ağacı (control) on Ötüken
  - Tuğ Kapma (capture the flag) on Orhun Yazıtları
  - Göç (escort) on Ergenekon
  - Ölüm Maçı (Team Deathmatch) on the Ötüken ground without its tree. It is added in
    `Maps._static_init`; `Maps.LIST` is a `static var`.
- **Platforms:** Android (main), Windows and iOS (unsigned .ipa). You can play against bots, or with real players
  over LAN (`scripts/net.gd`).
- **Version:** the `VERSION` file holds it (0.5.0 now). `tools/version.sh sync` stamps it into the export presets.
  The changelog is `CHANGELOG.md`; add to "## Unreleased" for every player-facing change.

## 2. Stack and tools

- **Engine:** Godot **4.7.2** with the Compatibility renderer, GDScript, and Jolt physics.
  - The Godot binary is at `C:/Users/acar-/Tools/godot-4.7.2/Godot_v4.7.2-stable_win64_console.exe`.
- **GDExtensions:** Voxel Tools (destructible ground), Terrain3D (backdrop) and Effekseer (effects).
  - Get them with `tools/fetch_addons.sh`.
- **Branch:** `godot` (GitHub acar-murat/otuken). Commit as
  `-c user.name="murat acar" -c user.email="332931458+acar-murat@users.noreply.github.com"`.
  Never credit AI in commits, code or docs.
- **Builds:**
  - Windows: `bash tools/windows.sh`, which makes `Builds/Windows/Otuken-<v>-windows.zip`.
  - Android: `bash tools/android.sh` (build, install and run on a USB phone), with `--build-only` and `--emulator`.
  - Linux CI for Android: `tools/android_ci.sh`.
  - iOS: GitHub Actions `ios.yml` (workflow_dispatch). It runs on **macos-15 with Xcode 26**, because Godot 4.7's
    iOS template needs the iOS 26 SDK. macos-26 runners kept getting cancelled for lack of capacity.
- **CI workflows:** `android.yml` (APK artifacts), `ios.yml`, and `emulator.yml`.
  - `emulator.yml` is a smoke test: it installs the APK on an API 34 emulator, presses Enter, runs a seeded
    monkey, then checks logcat for SCRIPT ERROR and crashes (`tools/emulator_smoke.sh`).
- **3D models:** **Sculta** (wrong-nebula/sculta, npm `sculta-3d@0.4.6`).
  - Sources are `assets/models/src/*.sculta`. Export with
    `npx -y sculta-3d@0.4.6 eval --scene --no-strict --out X.glb src/X.sculta`; add `--render prev.png` for a preview.
  - Its MCP server is registered user-wide, limited to `--root assets/models`. A security audit found nothing
    malicious, but file access is unrestricted without `--root`, and lookalike repos exist, so use only
    wrong-nebula/sculta.
  - Sculta is Z-up with X forward; Godot imports it Y-up, facing +X, with node names kept.
  - Use `rot()` and `scale()` **before** `move()`: they work around the world origin.
  - `mat()` must be applied to a mesh inline; it can't be defined on its own.
- **Testers:** acar-murat/otuken-testers (mobile-agent-testers) is set up but waits on the owner running
  `setup.ps1` with a Claude token.
- **Research reports** are in `C:\Users\acar-\Projects\maister\reports\`. Topics: home screen design, map cover
  objects, free testing tools, free sound effects, mobile performance, and others.

## 3. Test switches (environment variables)

| Variable | What it does |
|---|---|
| `OTUKEN_AUTOTEST=1` | A bot plays a match by itself and logs status every 5 s |
| `OTUKEN_MAP=otuken\|orhun\|ergenekon\|olum` | The map at start |
| `OTUKEN_HERO=<key>` | The autotest hero |
| `OTUKEN_QUIT=<s>` | Quit after this many seconds |
| `OTUKEN_SHOTS=<dir>` and `OTUKEN_SHOT_EVERY=<s>` | Save screenshots |
| `OTUKEN_TOUCH=1` | Phone UI on a PC |
| `OTUKEN_LOOK="x,y,z>tx,ty,tz"` | Places the menu camera (close-ups of props) |
| `OTUKEN_MENU_TAB=home\|heroes\|play` | Opens a menu page |
| `OTUKEN_SWITCH_MAP=<key>` | The autotest picks another mode on the home screen before playing |
| `OTUKEN_DEAD_HERO=<key>` | The autotest picks this hero each time it dies |
| `OTUKEN_STUCK=1` | Logs bots still near their spawn every 5 s |
| `OTUKEN_DMGLOG=1` | Logs hits of 80 damage or more, and time-to-kill per kill |
| `OTUKEN_FAKE_HIT=1` | Fakes hits from two directions (damage arcs) |
| `OTUKEN_PANEL=settings\|story\|feedback\|lobby`, `OTUKEN_SET_TAB=game\|video\|audio\|controls`, `OTUKEN_LANG=tr\|en` | Open a panel, a settings tab, a language |
| `OTUKEN_NO_VOXELS=1` and `OTUKEN_NO_T3D=1` | Plain ground or backdrop |

**Parse check:** `godot --headless --path . --check-only -s scripts/X.gd`.

**Error check on all maps:**
`for m in otuken orhun ergenekon olum; do OTUKEN_AUTOTEST=1 OTUKEN_MAP=$m OTUKEN_QUIT=40 godot --path . | grep -c "SCRIPT ERROR"; done`

## 4. Code map

- **`scripts/main.gd`**: game states (LOADING, MENU, PLAYING, PAUSED, ENDED); `on_button(id)` handles every UI
  action; the autotest; staged map loading.
  - `chosen_map` is the mode picked on the home screen. It is only applied when a match starts.
- **`scripts/screen.gd`**: all 2D UI, drawn in `_draw` (no Control nodes).
  - Home, Heroes and Play pages: `menu_tab`.
  - HUD, death screen with hero change, damage arcs (`add_hit_dir`, `_draw_hit_dirs`), and the loading screen
    with a progress bar.
  - `_ts()` makes buttons 1.3× bigger on touch screens.
- **`scripts/match.gd`**: the match (units, projectiles, damage, kills, respawn).
  - Mode rules: `ModeCtf`, `ModeEscort`, `ModeDeathmatch`; control is built in.
  - `PHYSICAL` thrown kinds (axe, stone, snare) have no glow.
- **`scripts/world.gd`**: builds the map in `BUILD_STEPS` steps (`build_step(i)`), and handles navigation baking
  on a worker thread.
  - Call `finish_jobs()` before freeing a world.
- **`scripts/scenery.gd`**: props.
  - Built from primitives: trees, yurts, carts, wagons, fences, bushes.
  - Sculta GLB models: horse, cow, hut, through `_add_animal` and `add_hut`.
  - `Props.merge()` merges static meshes into few draws; animals sit under Marker3D so they stay animated.
- **`scripts/maps.gd`**: map grids (2 m cells, 56×36), kurgans (hills) and the grid letters.
  - Grids are generated by `tools/maps/design.py`.
- **`scripts/unit.gd`**: a hero. `change_hero(h)` swaps the hero on the same node.
- **`scripts/brain.gd`**: bot AI. `_nav_dir` follows navigation; an unstick step kicks in when a bot hasn't moved.

## 5. History (newest first)

### 2026-12-15: Google sign-in on phones through a relay

- **Why:** on iOS the game is paused while Safari is open, so the `127.0.0.1:53682` listener never
  got Google's answer. Phones (`OS.has_feature("mobile")`, or `OTUKEN_RELAY=1`) now send
  `redirect_to` to the `auth-relay` Edge Function (JWT check off) with a one-time nonce. It stores the
  PKCE code in `auth_relay` (anon may only insert), and the game polls `rpc/take_code` every 1.5 s,
  which returns the code once and deletes it (and anything older than 10 minutes). The code is
  useless without the verifier that never leaves the game. The relay URL is in the Supabase
  redirect allow-list. Tested with curl: stored, taken once, table not readable. Sources in
  `backend/supabase/functions/auth-relay` and `schema.sql`.

### 2026-12-15: key bindings (#60); admin menu only for permitted accounts

![Key bindings](history/2026-12-15-key-bindings.png)

- **Keys:** Settings → Controls → Key bindings (PC): move, jump, both skills, ultimate, change hero and
  push to talk can be rebound (click, press a key, Esc cancels), saved under `controls/keys`, with
  Reset to defaults. Arrow keys always move too. Phones already had sensitivity, button opacity and
  dragging buttons (Edit layout).
- **Admin menu:** `admin_allowed()` now needs a signed-in account with the developer role or higher;
  debug builds no longer open it.

### 2026-12-15: admin / test menu (#59)

![Admin menu](history/2026-12-15-admin-menu.png)

- F9 in a match, or ADMIN / TEST under the pause menu, for developer+ roles or any debug build.
  God mode, no cooldowns, full ultimate (offline matches only: `Match.cheat_*`), FPS/perf overlay,
  game speed 1x/0.5x/2x (reset on leaving), kill all foes, restart. Map / mode (cycles `Maps.LIST`) and ally
  0–4 / enemy 1–5 bot counts (`Match.admin_allies/admin_foes`) apply on Restart match.

### 2026-12-15: phone health top left, heroes kept above the ground

- **Phone HUD:** with touch controls the health block (hero name, number, bar) sits top left under
  the pause/mic/hero buttons, since thumbs covered it at the bottom left. PC keeps it bottom left.
- **Under the ground:** units more than 0.35 m below the ground (was 1.5 m) are put back on top
  (`Unit.move_ground`), and network replicas are never drawn below the ground (`step_replica`).
  Tepegöz and others sometimes sank into slopes. Not yet checked in a screenshot of a match.

### 2026-12-11: home screen night sky without the light band

![Home on a wide phone screen](history/2026-12-11-home-night-sky.png)

- **Sky:** on wide phone screens a lighter blue strip with a hard lower edge filled the top of the
  home screen: the dusk sky above the horizon (0.2, 0.28, 0.36) was much lighter than the ground
  colour below it. `_apply_dusk()` now gives the home screen no sky at all: top, horizon and
  ground are one flat night colour, so the scene's night reaches the top edge. Checked at 1480×640 (touch).

### 2026-12-11: login emblem fits beside the card on any screen

![Login on a 3:2 PC screen](history/2026-12-11-login-emblem-pc.png)

- **Emblem:** on a 3:2 laptop screen (3000×2000) the big emblem ran off the right edge.
  `_gate_backdrop()` now centres it in the free space right of the card and sizes it to fit
  (at most 520 px, skipped when narrower than 140 px). Checked at 1500×1000 and 1560×720 (phone).

### 2026-12-11: painted login backdrop, subtitles off, 3D capped at 1080 rows

![Login over the painted night](history/2026-12-11-login-night.png)

- **Login backdrop:** the gate no longer shows the 3D scene (its far edge made a horizon line at
  some aspect ratios, and a left strip had a hard edge). `_gate_backdrop()` paints an opaque
  night: sky gradient to a teal horizon, twinkling stars, two ridges of hills, the emblem with a
  soft halo, embers and the rune friezes. Checked at 1280×720, 1560×720 (phone) and 1024×768.
  (Tried `Viewport.disable_3d` behind it: the game stopped updating, so the 3D still renders.)
- **Subtitles:** voice-line captions default to off, saved under `game/subtitles_v2` so older
  saves switch off too.
- **3D resolution cap:** the dev laptop (Intel UHD, 3000×2000 at 192 dpi) drew the 3D at full
  size once the game opened full screen. `Settings._fit_3d()` sets `scaling_3d_scale` to the
  chosen scale × min(1, 1080 / window height), again on every resize.

### 2026-12-11: exports carry backend.cfg; first performance steps (#50–#58)

- **Why the phone build let you play without signing in:** exports only pack resources plus the
  preset's `include_filter`, and `backend.cfg` was not in it, so `Backend.configured()` was false
  and the login gate stood aside (offline mode). All four presets now include it.
- **Performance research** (report in the maister repo, issues #50–#58). Measured on the dev PC
  (debug, 1600×900, bot match): 16–27 FPS; process 26–57 ms even with HUD, shadows and grass off,
  so much of the frame is outside the timed game steps (rendering CPU and node processing).
- **Done now:** the menu demo is 2 v 2 (#53); `max_physics_steps_per_frame=4` (#54); bots run
  `Brain.think` every third tick, staggered, keeping move/fire in between (#52); far lights fade
  at 40–48 m; HUD fonts cache 1024 lines. Shadows were already off for grass, VFX and rings, and
  the sun uses at most 2 splits (#55).

### 2026-12-11: email sign-up and sign-in

![Login with the email option](history/2026-12-11-login-email.png)
![Confirm your email](history/2026-12-11-email-confirm.png)

- **Login card:** under Google and Apple, an "or" divider and CONTINUE WITH EMAIL.
- **Email pages** (`Screen._gate_mode`): "email" with SIGN IN / SIGN UP tabs (email, password,
  password again; 8 characters at least); "check" (we sent an email: click the link and press
  I CONFIRMED, SIGN IN, or type the 6-digit code; send again after 60 s); "forgot" and "reset"
  (a code by email, then a new password). Text boxes come from `_field()`, are hidden after any
  frame that did not draw them, and use the email, password and number keyboards on phones.
- **Accounts:** `_auth()` posts to Supabase Auth and signs in on any reply with a session;
  `email_sign_up` (`/signup` with `redirect_to`), `email_sign_in` (password grant),
  `confirmed_sign_in` (the password is kept in memory only until then), `email_verify`
  (`/verify`, type email or recovery, then `PUT /user` for the new password), `email_resend`,
  `email_forgot`; Supabase `error_code`s map to messages.
- **Supabase:** the site URL (was `http://localhost:3000`) and a redirect entry are now
  `docs/EMAIL_CONFIRMED.md`, where the confirmation link lands.
- **Still needed:** Supabase's built-in mailer only reaches the project's team and sends a few
  emails an hour, and its templates cannot be edited. A custom SMTP provider fixes both; then the
  Confirm sign-up and Reset password templates get `{{ .Token }}` so the in-game code works
  (password reset needs the code).

### 2026-12-11: login and sign-up pages; account buttons fixed

![Login page](history/2026-12-11-login.png)
![Sign-up page, phone layout](history/2026-12-11-signup-phone.png)

- **Sign-in is required to play (#43):** `Screen.login_gate()` puts a page in place of the home
  screen: "login" while signed out or while the profile loads, "signup" after a first sign-in whose
  profile has no username yet. Builds without `backend.cfg` play offline. Test runs (autotest,
  `OTUKEN_SHOTS`, `OTUKEN_NET`) skip the gate; `OTUKEN_LOGIN=login|signup` forces a page.
- **The pages:** the steppe scene with the hero moved to the right (`menu_hero_vx` 0.72), the
  left darkened for the card, Orkhon-rune friezes that scroll along the top and bottom, and
  rising embers. The card has Google's white button with the four-colour G, Apple shown as
  coming soon, a spinner while signing in, Cancel while the browser is open, Try again when
  offline with a kept session, and tappable Terms and Privacy links. Sign-up has the avatar (opens
  the grid), a name box (3–20 letters, digits or _; suggested from the device name or the email)
  and ENTER ÖTÜKEN. Language and quit (PC) sit top right.
- **Why the account buttons did nothing:** `Main.on_button` only passed `set:`, `panel:` and
  `fb:` ids on to `Screen.on_panel_button`, so `acc:google`, `acc:out` and `avatar:N` were
  dropped. Now `acc:`, `avatar:`, `login:` and `signup:` go through too.
- **Accounts:** `busy`, `profile_ready` and `new_player` flags; the account's name and avatar
  overwrite the device's after sign-in; `claim_name` (messages for taken, invalid, once a week)
  and `save_avatar` replace `save_profile`, which sent the device name with every avatar change
  and failed when that name broke the database rule. A second press restarts the listener; the
  callback reads `error`/`error_description`; a spare browser connection without a callback is
  ignored. `OTUKEN_SIGNIN=google` plus `OTUKEN_NO_BROWSER=1` starts a sign-in and prints the link.
- Checked: the listener answered an error callback and closed; the game's own authorize link
  redirects to Google with our client ID; both pages at 1280×720 and the phone layout.

### 2026-12-11: PC opens full screen

- `Settings.window_mode` now defaults to 1 (borderless full screen). It is saved under a new key,
  `game/window_mode_v2`, so saves that only held the old windowed default open full screen too.
- Test runs stay windowed: `--resolution`, `OTUKEN_SHOTS`, `OTUKEN_AUTOTEST` or `--autotest`.
- Checked on the dev PC: the window covers the 1500×1000 screen.

### 2026-12-11: Google sign-in switched on, first admin

- The Google OAuth app is published (In production), so any Google account can sign in, and
  the Google provider is enabled in Supabase. The authorize call now redirects to Google.
- **Roles can be set ahead of sign-up:** a new `pending_roles` table (email, role) is read by
  the new-profile trigger, which gives a new account its waiting role and clears the entry. The
  table has row level security and no grants, so the API cannot read it. The owner's email lives
  only in the database, not in this repo.
- **The role guard lets the SQL editor through:** `guard_role` no longer runs as security
  definer, so `current_user` is the caller; only the `anon` and `authenticated` API roles need an
  admin to change a role.

### 2026-12-11: privacy policy and terms, for Google sign-in

- Google's sign-in screen needs a home page, a privacy policy and terms before the app can leave
  testing. Added `docs/PRIVACY.md` and `docs/TERMS.md`, linked from the Google Auth Platform branding page.
- **The privacy policy says what is stored:**
  - nothing without an account, except feedback the player sends;
  - with an account: the Google or Apple account ID and e-mail, the chosen name, avatar and role, on
    Supabase in the EU;
  - feedback includes device details and the end of the log;
  - voice chat is not recorded;
  - no ads, no selling data, no AI training;
  - account deletion through a GitHub issue, within 30 days.

### 2026-12-11: Supabase project live

- The owner created the Supabase account and set the database password.
- **Done in the dashboard:**
  - organization "Otuken" on the Free plan;
  - project `otuken` in Europe (eu-west-1, Ireland), at `https://ysfktqkoybcusjkjbbmh.supabase.co`;
  - `backend/supabase/schema.sql` run in the SQL editor, with "Success";
  - redirect URL `http://127.0.0.1:53682/cb` added.
- **Schema changes:** explicit `grant`s are added, because the project was created without automatic API
  access to new tables. Players may read profiles, update only their own `username` and `avatar`, and
  insert feedback; reading feedback is left to row-level security (staff only). The two
  `security definer` functions now pin `search_path = public`.
- `backend.cfg` holds the URL and the **publishable** key (`sb_publishable_…`), which is safe in the
  client. The secret key is never used in the game.
- **Fix:** `Backend.headers()` sent the key as `Authorization: Bearer`, but publishable keys are not JWTs.
  Authorization is now sent only with a signed-in player's token.
- **Checked with curl:**
  - feedback insert → 201;
  - reading feedback as anon → permission denied (correct);
  - profiles readable;
  - the enabled providers are email only, so Google is next.

### 2026-12-11: the home screen sees the hero from the front too

- **Owner:** "why am i seeing hero from top it should show in front of it".
- **Problem:** the home view (6.6 m away) still used the steeper height factor (about 2.0) from the
  "fill the background" change.
- **Fix:** every page now uses the original near-eye-level factor of 1.4. A band of night sky shows above
  the trees again; seeing the hero from the front matters more to the owner.

![Home from the front](history/home_front_view.png)

### 2026-12-11: our own display font, Otuken Orkhon

- **Owner request:** a clean, geometric display face inspired by the Orkhon and Yenisey runes. Tall and
  narrow, uniform cap height, monoline chisel-cut strokes with sharp 45° angles, forked terminals,
  minimal curves, medium-bold. Latin capitals with the Turkish letters, plus the real runes.
- `tools/font/build_orkhon_display.py` (fontTools + shapely) builds `assets/fonts/OtukenOrkhon-Display.ttf`:
  - **Latin:** every letter is polylines on a 6 × 14 grid (cap height 14 = 700 units). Strokes are
    2.1 steps wide, with mitred joins bevelled past 1.6 (a chisel cut, never a spike) and a small
    V notch cut into each stroke end (the forked terminal).
  - **Curves** are 45° chamfers. Diagonals are squared off at the baseline and cap height.
  - **Turkish letters:** Ö Ü İ get solid marks above the cap; Ğ gets an angular breve; Ç and Ş get an
    angular cedilla.
  - **Lowercase** maps to the capitals (i → İ, ı → I). It is a display face, not for body text.
  - **Also included:** digits and common punctuation.
  - **Runes:** all 73 Orkhon runes (U+10C00–10C48) are taken from Noto Sans Old Turkic (SIL OFL) and
    scaled to the same cap height.
  - **Spacing:** T, Y, V, W, A and L sit closer to their neighbours.
- `screen.gd` uses it as the title font (bold 26 and up), in place of Cinzel, drawn at 95%. Licence:
  `assets/fonts/OFL-OtukenOrkhon.txt`.
- **Problems found while building it:**
  - mitre joins poked below the baseline on N, V and W;
  - double-notched dots looked like crumbs;
  - the space was too narrow;
  - T left gaps.
  
  All four are fixed in the builder.

![The font](history/orkhon_display_font.png)
![In the menu](history/orkhon_display_ui.png)

### 2026-12-11: OYNA fills the PLAY button

- **Owner:** "OYNA must nearly fill the button".
- **Fix:** the mode and map line ("Tuğ Kapma · Orhun Yazıtları") moved out of the button to just above it,
  as shadowed text. The label is now centred in the whole button at 1.2 × its height, which Cinzel draws
  at 82%. That puts the capitals at about 70% of the button's height, shrunk only if they would be wider
  than the button minus 40 px.

![OYNA fills the button](history/oyna_fills.png)

### 2026-12-11: stone buttons rolled back

- Owner: "didnt like the new play button rollback". Commit fd72a2d is reverted (`git revert`). PLAY and
  the primary buttons are gold slanted buttons again, with the big label from #46. The entry below is
  kept as a record.

### 2026-12-11: Erlik's shade is the fallen hero's ghost (#34)

- **Owner:** "erlik shade should more like a human because they are dead human make more detailed".
- **Before:** a dark capsule with two glowing eyes.
- **Now:** `_build_shade(soul, team)` builds the fallen enemy's own hero model with `Unit.build_model`,
  playing its run animation at 0.8× speed. Every mesh gets a ghost shader (`_shade_shader`, unshaded):
  - a pale blue-white rim (fresnel) over a dark, smoky core;
  - bands drifting up the body and a slight flicker;
  - a trace of Erlik's ember red;
  - no shadows; the ember trail is kept.
- **Abilities:** the Judge of the Dead passes the nearest fallen enemy's hero. With nobody fallen, the
  shade takes a random hero of the other side.
- **Network:** clients learn the shade's hero through the shade field, which is now 2 + the hero's index
  (0 = wolf). `PROTOCOL` goes 4 → 5.
- Tested with `OTUKEN_AUTOTEST=1 OTUKEN_HERO=erlik OTUKEN_CAST=1`: ghosts of Şulmus and Albastı appeared,
  with no script errors.

![Erlik's shades](history/erlik_shade_human.png)

### 2026-12-11: zoom in and out on the menu hero (#48)

- On the home screen and the HEROES page, you can zoom with:
  - the mouse wheel;
  - a trackpad pinch (`InputEventMagnifyGesture`);
  - two fingers on a phone (`_pinch` tracks two touches in `screen.gd`; one-finger spin is paused
    while pinching).
- `main.menu_zoom` scales the page's camera distance between 0.35 and 1.5, and resets to 1 when the page
  changes.
- **Problem:** fully zoomed in, the head was cut off at the top.
  **Fix:** while zooming in, the camera's aim rises from the chest to 86% of the model's height (the face).
- New test switch: `OTUKEN_ZOOM=<0.35..1.5>` starts each page at that zoom.

![Zoomed in on the HEROES page](history/hero_zoom.png)

### 2026-12-11: PLAY and the main buttons become carved Orkhon stone

- **Owner request:** "for play button instead of yellow use rock kinda structure based on orkhun inscriptions
  and use similar places".
- New `_stone()` in `screen.gd`, used for PLAY and for every primary `button()` / `_sbutton()` (SEÇ,
  BOTLARA KARŞI, KAPAT, send, and the rest). It draws:
  - a chipped granite polygon, with chips fixed per button so they don't flicker;
  - a grey gradient with speckles;
  - a chiselled edge: light on top and left, shadow on bottom and right;
  - on buttons at least 52 px tall, carved bands of Old Turkic runes;
  - the label cut into the face (dark, with a light lip under it).
- Hover and the PLAY "breath" are a turquoise glow round the stone, in place of the gold pulse and shine.
- On PLAY, the mode line and the ENTER hint are light grey, and only the top rune band is drawn, so the
  mode line has room.

![Stone buttons](history/stone_buttons.png)

### 2026-12-11: new fonts from the owner's typography guide (#42)

- The fonts in `screen.gd` are now:
  - **titles, logo and hero names** (bold text of size 26 and up): **Cinzel** weight 700, drawn at 82% of
    the asked size because it is wider than the old condensed face;
  - **buttons, tabs and labels:** **Rajdhani Bold**. It is about as narrow as Barlow Condensed, so the
    fixed-width buttons still fit. Chakra Petch was tried first but is much wider;
  - **body text and numbers:** **Inter** variable at weight 460, with tabular figures (`tnum`).
- All three are SIL OFL; the licences are in `assets/fonts/OFL-*.txt`. Every Turkish letter
  (ÇĞİÖŞÜçğıöşü) was checked with fontTools.
- **Problem:** the first try drew Cinzel thin. `variation_opentype` ignores string keys like `"wght"`.
  **Fix:** the keys must be OpenType tags (`TextServer.name_to_tag("wght")`).

![New fonts](history/fonts_cinzel_rajdhani_inter.png)

### 2026-12-11: PLAY label, feedback that arrives, 48 avatars, account tab with Supabase sign-in (#43–#47, #49)

- **#46 PLAY label.**
  - The button is 78 px tall (was 62).
  - The label is sized at 62% of the button's height, shrunk only if it would overflow the width.
  - The mode and map line sits in the bottom quarter.
- **#47 "feedback section not working".**
  - **Problem:** `FEEDBACK_URL` was empty, so feedback was only ever saved in `user://feedback/` on the
    player's own device. Nobody received it.
  - **Fix:** feedback is still saved locally, then:
    - with a backend configured, it is POSTed to the Supabase `feedback` table;
    - otherwise, a filled-in GitHub issue opens in the browser (title, text, rating, version, device).
- **#49 avatars.**
  - The photo picker, `Settings.face*` and `user://face.png` are removed; an old photo is deleted on load.
  - `scripts/avatars.gd` draws 48 avatars:
    - the 8 hero portraits;
    - 40 emblems, each one Old Turkic letter (Noto Sans Old Turkic) on one of 8 palettes, with a notched
      ring whose count changes per row.
  - Chosen in an 8×6 grid (`panel:avatar`), and saved as `game/avatar`.
- **#43 / #44 / #45 accounts, on Supabase (owner's choice).**
  - `scripts/backend.gd` reads `res://backend.cfg` (project URL and anon key). Without that file the
    game stays offline.
  - `scripts/accounts.gd` signs in with Google or Apple through Supabase OAuth with PKCE:
    - the browser opens the authorize page, and the redirect lands on a loopback listener at
      `127.0.0.1:53682/cb`;
    - the code is exchanged for a session, and the refresh token is kept in `user://account.cfg`;
    - the profile (username, avatar, role) is loaded from and saved to `profiles`.
  - `backend/supabase/schema.sql` holds the tables and rules:
    - `profiles` with a `user_role` enum (player, developer, maintainer, admin);
    - row-level security, plus a trigger that only lets admins change roles and allows one username
      change a week;
    - names of 3–20 letters (Turkish allowed), unique;
    - the `feedback` table, readable by maintainers and admins only.
  - Setup steps: `backend/supabase/README.md`.
  - New ACCOUNT tab in Settings: name, avatar, Google / Apple buttons or e-mail, role and sign out.
  - Still to do:
    - the owner creates the Supabase project and the Google/Apple provider keys;
    - a deep link (`otuken://auth`) for iOS, which suspends the app while the browser is open.
- Test note: `OTUKEN_PANEL=settings:<tab>` no longer opens the settings panel (already the case before
  this change). Use `OTUKEN_PANEL=settings OTUKEN_SET_TAB=<tab>`.

![Avatars and the bigger PLAY label](history/avatars_play.png)
![Account tab](history/account_tab.png)

### 2026-12-11: the gameplay video recorder is in the repo

- `tools/video/record.sh` records gameplay takes (free-for-all, team deathmatch, Kut Tree, corral, camp)
  with Godot's Movie Maker at a fixed 30 fps. It writes them to `Builds/video/takes/` for the trailer cuts.
  Each take is an autotest run set up with the `OTUKEN_*` switches.

### 2026-12-11: the HEROES page sees the hero from the front again

- **Owner report: "character view changed in podium ... we should see from in front, not top of chars".**
  - **Problem:** the steeper menu camera from the change below also applied to the HEROES page close-up,
    so the hero was seen from above.
  - **Fix:** the camera's height now depends on its distance. Close-ups (HEROES page, 3.4 m) use the
    old eye-level factor of 1.4. The wide home view blends up to 2.4, so its scenery still reaches the tabs.

![HEROES page from the front](history/heroes_front_view.png)

### 2026-12-11: the menu scene fills the screen, the readout moves under Settings

- **Owner report: "there is a gap between tabs and background ... whole background should be covered".**
  - **Problem:** the menu camera looked almost level, so a wide band of empty night sky sat between the
    tabs and the scenery. A dark gradient (92% at the top) behind the tabs made that band look like a
    separate strip.
  - **Fix:** the camera now stands higher and looks down more (height factor 1.4 → 3.0 × distance/6.6). The
    hero stays centred, and trees and banners now reach the top edge. The tab backing is a light 55%
    gradient only as tall as the bar.
- **Owner request: "performance details should be right top under settings, kinda transparent".**
  - In menus the readout is one line (FPS, ms and draw calls) at the top right, just under the Settings
    button, on an 18% backing. It clears the hero panel on the HEROES page. In a match it stays where it was.
- Phone after the change: home 26 FPS / 436 draws, heroes 24 FPS / 586 draws. That is about the same as
  before; the steeper view shows more ground and trees.

![Menu scene fills the screen](history/menu_full_bg.png)

### 2026-12-11: faster menus on phones, bigger tabs, a calmer Albastı, the readout out of the way

- **Owner report: "switching between tabs seems so slow" (Android).**
  - Measured on the phone with the readout: the menu ran at **18 FPS** with 800+ draw calls and about 1M
    triangles. The whole map and the demo match were drawn behind the dais.
  - **Fix:** the menu camera's far plane is now 45 m (the game camera puts 700 m back).
  - Tested on PC at 700 / 70 / 45 m: 34 / 39 / 51 FPS. The three views look nearly the same, and draw calls
    fell to about 450.
- **Owner report: "tab buttons so small" on Android.**
  - **Fix:** on touch screens the tabs are 22 px (were 17) and take the whole bar height to tap. The right
    buttons are 16 px and 44 px tall.
- **Owner report: "Albastı seems glitchy" after picking her.**
  - **Cause:** her shape-shift move blinked the model off and on, which read as a rendering bug.
  - **Fix:** no blinking, just a slow uneasy sway. Her pick greeting is now a lean.
- **Owner report: "the performance readout overlaps text"; make it off by default.**
  - It was already off by default; it had been turned on on the phone only for the measurement.
  - It now sits in its own dark box: under the pause and hero buttons in a match, and at the bottom middle
    in the menus, where no page has text.

![phone tabs and readout](history/phone_tabs.png)

### 2026-12-11: heroes page framing; hero no longer shrinks after a switch

- **Owner report: "character so small in the HEROES tab".**
  - **Cause:** the camera stood 8.5 m back.
  - **Fix:** it now stands at 3.4 m. The camera's height also scales with distance (`1.4 × dist / 6.6`), so
    close views look at the hero instead of down at the dais.
- **Owner report: "after changing to another hero, hero gets small".**
  - **Cause:** today's pick intro tweened the model's scale to 1. Hero models are scaled by `GameData.M`, so
    they shrank.
  - **Fix:** it now grows back to the model's own scale.
- **Then:** at 3.4 m the giant Tepegöz's head was cut off.
  - **Fix:** the menu camera now frames each hero by its measured height (`_model_height`, from the mesh
    bounds). Distance and focus height scale with height ÷ 1.8 m (0.8-2.2×).

![heroes page up close](history/heroes_closeup.png)

### 2026-12-11: no yellow ring around your own hero

- Owner request: remove the yellow circle around the hero if it isn't useful.
- It was a permanent "this is you" marker. With the camera always behind you, it told you nothing.
- **Removed** from `Unit` (the `is_player` case).
- **Kept:** the ring that carries information. It pulses pale during spawn protection and is yellow on anyone
  who is stunned.

![no player ring](history/no_player_ring.png)

### 2026-12-11: a hero greets you when picked (#30 finished)

- **The intro**, about 2.5 s:
  - The new hero starts slightly small and sunk into the dais, rises onto it (0.6 s, with a small overshoot)
    and turns in to face you from behind.
  - A light in their colour flashes over the dais and fades.
  - Every brazier flares (`FlameLight.flare`).
  - Half a second in, they play their signature move: Alp flourishes, Asena howls, Mergen draws, Umay
    blesses, Tepegöz looms, Albastı flickers, Şulmus beckons, Erlik raises his arms.
- **Already in place from before:** a breathing idle at each hero's own tempo, glances, and 3 story moves
  every 6-12 s (`ShowcasePose`).
- **The pedestal:** the Sun Dais from the owner's reference replaced the planned "Kurgan Dais".
  Customising it per hero is future issue #31.
- **Test switch:** `OTUKEN_PICK=<hero>` picks that hero on the home screen at 6 s.

![hero intro](history/hero_intro.png)

### 2026-12-11: player statistics (#21)

- **Storage:** `scripts/stats.gd` keeps the career totals, each hero's record and each mode's record in
  `user://stats.cfg`, on the device.
- **Recording:** each real match is recorded when it ends (not the demo or the tutorial). Recorded: result,
  takedowns, deaths, assists, damage dealt, healing, the best streak (takedowns in one life) and the time
  played.
- **New top-bar page, STATISTICS:**
  - 12 career tiles: matches, wins, win rate, takedowns, deaths, K/D, assists, damage, healing, best streak,
    time, losses/draws.
  - A table for the 8 heroes, with the most played marked by a gold edge and ★.
  - A card for each of the 5 modes.
  - Columns that don't fit on a narrow screen are dropped instead of overlapping.
- **Test:** `OTUKEN_END=<s>` ends an autotest match early with the player's side winning. The test entry was
  then deleted from this PC's stats file.
- **Later:** sync to the server profile once accounts exist.

![stats page](history/stats_page.png)

### 2026-12-11: new-player guide (#37); score without a plate; the dais on real ground, centred

- **The practice round** (`scripts/tutorial.gd`) is your hero on the first map with `Match.practice`: bots
  stand still and the match never ends.
  - Nine steps, each with phone and PC wording and a progress bar: move 8 m, look around, jump, land 3 hits
    on an enemy placed 7 m ahead, second attack, skill, skill 2, ultimate (filled for you), and a takedown
    (the dummy drops to 35%).
  - Your own bots wait in a row behind you.
  - Skip at any time with a button, or F1 on PC.
  - The end card offers PLAY A MATCH or Home.
- **New players** see a card on the home screen ("New to Ötüken?") until they finish or dismiss it. Settings →
  Game has "Play the tutorial again".
- **Mode notes:** the first match in each mode shows how it is won (Kut Tree, Tuğ, caravan, deathmatch, FFA)
  under the score for 12 s. It waits until the voice note is gone.
- **Hero story page:** STRONG AGAINST and WATCH OUT FOR, with portraits. The data is in
  `HeroStory.COUNTERS` and follows the kits.
- **Score panel** (owner request): no plate, like the health bars. Shadowed text and slanted bars with a
  faint shadow; the caravan route bar is restyled to match.
- **Dais bug** (owner report: "not centred, kinda broken"):
  - It sat at `base_height`, which is below the real bumpy ground, so the grass covered most of its top.
  - It also stayed at the first map's height when the home screen later ran on another map.
  - **Fix:** it now sits at the highest point of `Steppe.height` under its footprint, worked out again each
    time the home screen loads.
  - The home camera now centres it (it used to sit at about 54% across).
- **Test:** `OTUKEN_TUTORIAL=1|walk` (`walk` passes each step after 3 s for screenshots).
- **Problem:** the test hook sat after the `if not _autotest: return` in `_auto_tick`, so it never ran.
  **Fix:** moved above it.

![tutorial step](history/tutorial_step.png)
![tutorial end](history/tutorial_done.png)
![score without plate](history/score_noplate.png)
![matchups](history/matchups.png)
![dais centred](history/dais_centred.png)

### 2026-12-11: hero voice lines: words, rules and subtitles (#40, part 2)

- **Words:** each of the 8 heroes has a Turkish and an English line for skill, skill 2, ultimate, the enemy
  version of the ultimate, a takedown, falling, and spawning. They follow the myths: Alp's lament, Asena's
  Ergenekon, Tepegöz's sheep tribute, Albastı on the sleeper's chest, Erlik's halls.
- **Code:** `scripts/voice_lines.gd`. `Match.line(u, event)` is emitted from the real cast, ultimate,
  takedown, death and respawn code.
- **Rules:**
  - An ultimate is heard by everyone, loud and without distance; enemies hear the `ult_enemy` version.
  - Other lines are heard within 22 m, from the hero.
  - Each hero waits 4 s between lines, and only some casts get one (55% for skills, 60% for takedowns,
    35% for respawns).
- **Hero voices:** each hero gets a pitch (Tepegöz 0.78, Albastı 1.1 and so on). Erlik's lines go through a
  `LinesEcho` bus with a two-tap delay. Everything ends on the Lines bus, under the Hero voice lines slider.
- **Subtitles** (Settings → Sound, on by default): "Name: words" low in the middle, up to three lines.
  Ultimates are larger with a gold edge.
- **Recordings:** they go in `assets/lines/<hero>/<event>_<lang>_<n>.ogg` and are picked at random when
  present. The script for voice actors is in `docs/voice_lines.md`, generated from the code.
- **Not decided yet:** where the voices come from. The open Turkish Piper TTS voices have unclear or
  non-commercial licences.
- **Problem:** the `OTUKEN_CAST` test calls abilities directly and bypassed the new signal. **Fix:** it now
  emits the line itself. A new `class_name` also needs `--import` before `--check-only` can see it.

![line captions](history/line_captions.png)

### 2026-12-11: a proper Sound page with one slider per group (#40, part 1)

- **Buses:** every sound now goes through its own bus under Master: Music, SFX, Lines, Voice and Ambience.
  `Settings.apply_audio()` creates them once and sets their volumes.
- **Settings → SOUND:** Master, Music, Sound effects, Hero voice lines (ready for the lines), Ambience (wind,
  fire), and **Mute in background** (on by default). Background mute applies when the app is sent away on a
  phone and when the window loses focus on PC.
- **Settings → VOICE CHAT** (a new tab): voice chat mode, voice volume, noise suppression, mic sensitivity and
  the mic test, moved off the Sound page.
- **Wind** used to follow the music slider; it now has its own Ambience slider, which starts at the old music
  value.
- **Test switches:** `OTUKEN_PANEL=settings OTUKEN_SET_TAB=audio|voice`. Background mute is skipped in
  autotest and network test runs, because those sit in the background.

![sound page](history/sound_page.png)
![voice chat page](history/voice_page.png)

### 2026-12-11: voice noise suppression and its settings (#39)

- **The Mic bus** now has a high-pass filter (100 Hz, or 180 Hz on Strong) against rumble, wind and desk
  knocks, and a low-pass filter (5.5 kHz, or 4 kHz) against hiss. Both are built-in Godot effects, so they
  cost almost nothing on phones.
- **A noise gate that learns the room:**
  - The noise floor follows quiet moments within a fraction of a second and loud ones only very slowly, so
    speech hardly moves it.
  - The gate opens at the larger of your sensitivity setting and 2× the floor (3.2× on Strong).
  - With push to talk, background noise between words drops to 25% (Normal) or silence (Strong), with a
    short fade so words aren't clipped.
  - With open mic, the gate decides when you are talking.
- **Settings → Audio:**
  - Noise suppression: Off / Normal / Strong.
  - Mic sensitivity: 50–250%.
  - **Test mic:** you hear yourself after the filters and gate. A live meter shows your level (green =
    heard, grey = gated) and a gold tick where the gate opens.
  - While testing, a note says phone speakers can echo and headphones are best. Godot has no echo
    cancellation yet.
- **CPU:** the gate is one pass over the mic samples per frame, the same loop that was already measuring
  loudness. The loopback runs only during the test.
- **Test:** `OTUKEN_PANEL=settings OTUKEN_SET_TAB=audio OTUKEN_MICTEST=1`.
- **Problem:** this PC's microphone can't be read by Godot ("WASAPI: unsupported channel count"), so the
  sound itself still has to be checked on a phone.

![noise settings](history/noise_settings.png)

### 2026-12-11: proximity voice note and mic icons over heads (#38)

- **The note:** in the first three online matches, a card under the score says that voice chat goes by
  distance, how to talk (hold V, tap the mic on phones, or open mic) and where to change it. It counts down
  only while the match is on screen.
- **Over each player's head** in an online match:
  - a green mic that pulses and grows with their voice while they talk;
  - a crossed-out mic when their voice chat is off or you muted them;
  - a faint mic when it is on but they are quiet.
  - Bots show nothing.
- **Your own mic button** gets a green ring that grows with your voice.
- **How it works:**
  - Each player's mic state ("off", "ptt" or "open") goes to the host (`Net.set_mic`) and is shared with the
    room list. The network protocol is now 4.
  - Voice levels are measured from the received packets (`Voice.level`).
  - `Main.unit_peer()` finds the player sitting in a hero.
- **Test:** two instances on one PC. The host sends a test tone as voice, and the joiner saw the green mic
  over the host (`heard=163` packets). Test switch: `OTUKEN_VOICENOTE=1` shows the note offline.
- **Problems:**
  - The first note never appeared: its 9 s ran out during the loading screen. **Fix:** count down only while
    playing.
  - Later two-instance runs failed to connect because a Godot left over from an earlier run kept the host
    stuck. **Fix:** kill stale Godot processes before a network test.
- **Muting during a match:** the pause menu in an online match has a "Voices" list beside it. It shows each
  other player's mic state and a Mute/Unmute button, the same toggle as in the room list.

![voice note](history/voice_note.png)
![mic over a head](history/head_mic.png)

### 2026-12-11: performance readout (#23)

- Settings → Game → **Performance readout**: Off / FPS / Full. It replaces the old "Show FPS" switch, and the
  old setting carries over.
- FPS shows the frame rate and frame time, coloured green (50+), gold (30+) or red.
- Full adds the game's RAM, video memory, draw calls and triangles. On Android it also shows battery and CPU
  temperature, read from the kernel files phones let apps read every 2 s. On PC and iOS there is no
  temperature line.
- It sits under the pause and hero buttons in a match and under the top bar in menus, as small shadowed text
  without a plate.
- Test switch: `OTUKEN_PERFHUD=0|1|2` overrides the setting.
- **Problem:** the old FPS text sat at a fixed 140 px, where it overlapped the hero button label.
  **Fix:** the readout now goes 72 px below the safe-area top in a match.

![performance readout](history/perf_overlay.png)

### 2026-12-11: takedown notices, assists and "taken down by" (#22)

![Triple takedown and an assist under the crosshair](history/takedowns.png)

- **Under the crosshair** (`screen._draw_takedowns`): for each of your takedowns, the victim's portrait and
  "TAKEDOWN <name>" in red, popping in and fading after 2.4 s; takedowns within 4 s of each other make
  a streak title (DOUBLE / TRIPLE / QUADRA / PENTA / LEGENDARY, Turkish ÇİFTE / ÜÇLÜ / DÖRTLÜ / BEŞLİ /
  DESTANSI); assists in pale turquoise ("ASSIST <name>"); under them "N takedowns this match".
  The newest line is 20 px, older ones 14 px. The existing kill sound plays.
- **Assists:** `Match.damage()` stamps `player_hit_t` on a foe the player hurts; when an ally takes that
  foe down within 8 s, `Match.assist` fires.
- **Death screen:** "Taken down by <name> (<hero>)" with the killer's portrait (`main.killed_by`).
- **Test:** `OTUKEN_TAKEDOWN=1` stages a triple takedown, an assist and the player's death; the log
  shows "takedown: … streak 1/2/3" and "assist: …".

### 2026-12-11: change hero in your base, without pausing

- **Owner feedback:** "I don't want to pause the game to change hero, I want to change at base."
- **Now (as in Overwatch's spawn room):** the hero button (top left, `H` on PC) shows only while you are
  alive in your base (`main.can_change_now()`: within 10 m of your spawn point). It opens
  `_draw_hero_pick()` over the live game, state stays PLAYING, and a pick swaps the hero at once. The
  picker closes itself when you leave the base, die or the match ends. CHANGE HERO is gone from the
  pause menu; the death screen keeps its picker for your next respawn. While the picker is open,
  taps and clicks go to its buttons (`screen._on_touch` / mouse branch check `hero_pick`).
- **Test:** `OTUKEN_HEROPICK=<hero>` opens the picker 1 s into the match and picks that hero 2 s later;
  the log shows the state stays PLAYING and the hero changes in the spawn area. (The screenshots of
  that run came out black: the PC screen had locked; the log is the evidence.)

### 2026-12-11: easy hero choice before and during a match; skill effects toned down

![Hero picker in a match, play page with the hero row, phone HUD with the hero button](history/hero_pick.png)

- **Owner feedback:** choosing a hero before a match and changing it in a match must be easy ("couldn't
  find the change in game"). It was only on the death screen, offline.
- **In a match:** a hero button next to pause (and the mic): your portrait, `H` on PC; also CHANGE HERO in
  the pause menu. Both open `_draw_hero_pick()` (big cards of your side's heroes, over the pause
  screen; `screen.hero_pick`). `main.can_change_now()`: alive and within 10 m of your spawn point →
  the change is instant (`Unit.change_hero`, as in Overwatch's spawn room); otherwise the pick waits
  for the next respawn (`match.next_hero`) and "Next: X" shows beside the button. Online matches say
  it is coming soon (the net code does not sync a hero change yet). Picking returns to the match.
- **Before a match:** the play page shows a row of all eight heroes ("YOUR HERO") under the modes.
- **Skill brightness (owner: "some skills so bright they nearly cover half the screen"):** `vfx.gd`.
  All particle sprites fade out within 0.8–3.2 m of the camera (`distance_fade_mode` PIXEL_ALPHA on
  the shared additive material), and the shockwave, beam and dome shaders fade by `length(VERTEX)`
  the same way; less white-hot (ramps 0.5 → 0.25, ring 1.7 white → tinted), particles 25% dimmer,
  beams 0.6 → 0.4, glow cores 0.7 → 0.5, fire zones start orange not white. Measured with a new
  test hook `OTUKEN_CAST=1` (the player casts alt/skill/skill2/ult in turn every 2 s) and a screen
  wash metric: Umay's light pillars, the worst case, went from white flares to pale shafts. Effects
  as relevant objects (real arrows, wolf spirits) are a bigger art job, still to do.
- **Team discs removed:** the coloured disc under every hero's feet (`Unit.build_model`, a 2 cm cylinder
  in the team colour) is gone; the owner did not want "blue shadow circles" under players. Sides
  still show by names, health bars and the kill feed. The gold ring under your own hero (and the
  stun/heal pulse rings) stay.
- **Also filed (owner's list):** #37 new-player guide, #38 proximity chat notice and mic icons,
  #39 noise cancelling, #40 voice lines and a full Sound settings page; #4 (photo to hero) closed
  for now.

### 2026-12-11: health bars exactly like Overwatch / Marvel Rivals, no plate (#32 redone)

![PC](history/ow_health_pc.png) ![Phone](history/ow_health_phone.png)

- **Owner feedback:** the dark plate added for #32 was a misunderstanding: no dark background at all;
  the bar should look exactly like Overwatch's (reference: slanted 25-point blocks, white health,
  yellow armour, blue shields, a big "400 / 400" above).
- **`health_bar()` rewritten:** slanted blocks (`_block()`, a parallelogram leaning right) of 25 points
  (50 on the small bars over heads) with gaps; each pool fills its blocks in its colour (health white
  or team colour, armour yellow, shields turquoise, overhealth green past the end); missing points
  are dim white blocks; a faint 1–2 px drop shadow per block, no plate. The PC panel's "points just
  lost" flash is now drawn inside the blocks (`ghost` argument).
- **Panels:** the phone panel's felt plate and the PC panel's dark backing are gone; the number and
  name are drawn with `stext()` (text with a 1.5 px shadow). The phone panel shows the big number
  over the blocks like the PC one.

### 2026-12-11: hero change and story live on the HEROES page

![Home](history/home_no_buttons.png) ![Heroes page with the story button](history/heroes_story.png)

- **Owner feedback:** choosing heroes belongs with the other tabs at the top, and the story inside the
  hero page, so you pick a hero and then read about them.
- **Home (`_draw_home`):** the CHANGE HERO and STORY buttons under the hero's name are gone (KAHRAMANLAR
  in the top bar opens the hero page). The name, title and kit icons sit lower, stacked up from the
  bottom edge.
- **Heroes page (`_draw_heroes_page`):** the small STORY button in the panel's corner became a full button
  next to SELECT at the bottom (42% / 58% of the width).

### 2026-12-11: craters no longer become death pits (#35)

- **Research:** maister `reports/Destructible terrain pit traps.md` (Battlefield 3's painted crater
  depth limit, Valheim's ~8 m dig limit, Deep Rock Galactic's ledge grab, unstuck commands, Godot
  techniques). Its main points: prevent bad holes rather than rescue players, and repeated blasts
  on one spot stack.
- **Cause, confirmed in code:** `Steppe.crater_sphere()` put the carving sphere 0.8 r above the
  *current* ground, so a single blast made a gentle bowl (a 3 m crater: 6 m across, 1 m deep, walls
  ~37°), but every further blast on the same spot went another metre down. A fight around one
  point dug a steep-walled pit.
- **Fix 1, a floor:** `Steppe.MAX_CRATER_DEPTH = 1.2`. The sphere's centre is at least `base_height −
  1.2 + r`, so it never cuts below 1.2 m under the unbroken ground; at the floor, more blasts widen
  the bowl. The voxel ground, the mesh fallback and the height grid all use the same sphere, and
  network clients replay the same digs, so they agree.
- **Fix 2, the escape hop:** `Unit._unstick()` after `move_and_slide()`. Pushing to move, moving at under
  30% of the wanted speed, standing 0.4 m+ below the unbroken ground, on the floor or a wall, for
  0.6 s → a jump of 1.2× the normal one toward where they push, then 0.6 s rest. Below the unbroken
  ground is the test that tells a pit from a hillside. Bots get it too.
- **Test:** `OTUKEN_PIT=1` with the autotest blasts (-6, 1.5) ten times and drops the player in the
  bottom: depth 1.20 m (was about 10 m), the player walked out in 2.2 s.
- **Not done (later, if needed):** craters healing over time, an auto-mantle, a navmesh mark per
  crater for bots.

### 2026-12-11: detailed dais banners, no star; smaller PLAY button

![Banners and the smaller PLAY button](history/banners_v2.png)

- **Owner feedback:** the eight-pointed star on the banners (two overlapping squares) read like a Star
  of David; banners should be as detailed as the reference picture; the OYNA (PLAY) button was too big.
- **`tools/podium_textures.py` `banner()`** (now 384×960): cloth with soft vertical folds and a darker
  foot, a gold edge, a border band with a rhombus chain, a header of ram's horns (koshkar muyuz,
  `horns()`/`spiral()`), the emblem in a double gold lozenge with turquoise studs, Ötüken in Orkhon
  runes between rows of rhombi, a band of triangles, a three-pointed hem with a gold fringe and three
  beaded tassels.
- **Emblems:** the logo (wolf) and the **Kut tree** (`kut_tree()`): roots, a stout trunk, branches into
  a full round crown of leaves, the sun and a crescent moon on either side, as on Altai shaman drums.
  The first tree, with upturned arms ending in dots, looked like a menorah, so it was redrawn with a
  round crown. `banner_star.png` is gone; `banner_tree.png` replaces it.
- **PLAY button:** width `clamp(vw × 0.21, 230, 290)` (was 0.3, 300–400) and height 62 (was 84).

### 2026-12-11: turquoise instead of blue, dark health-bar plates, the new logo (#32, #33, #36)

![PC HUD](history/turquoise_hud_pc.png) ![Phone HUD](history/turquoise_hud_phone.png) ![Logo](history/logo_v2.png)

- **#36 logo:** the owner's rounded-square medallion (`assets/app_icon/logo_source_v2.png`).
  `tools/make_logo.py` crops the gold frame (box 84,80–938,942) and writes `logo_256/512` (transparent
  outside the rounded frame: top bar, the dais's wolf banner), `icon_1024/256/192` (frame on the
  source's own dark ground, 14,25,30), the Android adaptive `fg_432` (medallion 280 px in the safe
  zone) and `bg_432`, and `splash.png`. The boot splash colour now matches that ground.
- **#33 turquoise:** `GameData.TEAM_COLOR[0]` is `Color(0.25, 0.85, 0.8)` (was sky blue 0.37, 0.69, 1.0);
  shader defaults in `felt.gdshader` and `ground.gdshader` follow. Shields are pale turquoise, ally
  names and the move-zone tint too. The menus' navy panels and buttons (32 colours in `screen.gd`
  with max channel ≤ 0.36 and blue on top) were turned to hue 188°, the dark teal of the logo,
  keeping their saturation and brightness; ASH lost its blue tint. The sky, Umay's star light and
  the purple curse stayed.
- **#32 health bars:** `health_bar()` now sits on a solid dark plate (88%) with a thin light rim,
  and the missing part is a dark slot instead of 8% white. Over heads it read as "no background" on
  grass and sky. The PC panel's dark backing is stronger.
- **Release:** these came after v0.5.0, so they go in the next version.

### 2026-12-11: version 0.5.0, semantic version names for iPhone builds

- **Why:** the owner asked for semantic versioning in the iOS packages too. Every iPhone build since
  0.4.0 was called `Otuken-0.4.0-ios-unsigned.ipa`, so builds could not be told apart, and a lot
  had shipped since 0.4.0 (free-for-all, usernames, mobile controls, gyro, living heroes, Sun Dais).
- **`tools/version.sh bump minor`:** 0.4.0 → 0.5.0 (Android version code 500). CHANGELOG
  "Unreleased" became "0.5.0 (2026-12-11)".
- **`.github/workflows/ios.yml` Version step:** a `v*` tag build must match `VERSION` (it fails
  otherwise) and is named `Otuken-X.Y.Z-ios-unsigned.ipa`; any other run is a SemVer pre-release,
  `Otuken-X.Y.Z-dev.<run number>+<commit>-ios-unsigned.ipa`. Inside the app iOS only allows
  numbers, so `CFBundleShortVersionString`/`CFBundleVersion` stay `X.Y.Z`.
- **Released** as v0.5.0 with `tools/release.sh` (the owner approved). The first try stopped on an uncommitted file (the new logo source for #36), which was then committed.

### 2026-12-11: the Sun Dais, dusk home screen, drag to turn the hero, gyro fix

![Sun Dais at dusk](history/sun_dais.png)

- **Why:** the owner sent a reference picture (a round turquoise-and-gold dais with rune rings,
  brazier pillars and banners at night) and asked for that stand with working fire light. The
  Kurgan Dais (octagon, felt top, balbals) from phase 1 of #30 is replaced.
- **`scripts/showcase.gd` `build_dais()`:** three round stone steps (the lowest 0.7 m deep so it
  never floats over uneven ground), the top inlaid with `assets/podium/dais_top.png` on a
  PlaneMesh with alpha scissor (a 16-ray gold sun, a rhombus band, a ring of Orkhon runes), a
  turquoise rhombus band on the top step's side (open CylinderMesh, `cap_top/cap_bottom = false`),
  six brazier pillars at ±62°/±112°/±158° (none in front of the hero), four banners (wolf
  medallion from the logo, eight-pointed star) and a low stone wall behind.
- **Fire:** `_fire()` is a CPUParticles3D of soft puffs (`flame.png`), additive, yellow to red to
  nothing. Each brazier has a `FlameLight` (`scripts/flame_light.gd`, OmniLight3D, no shadows)
  that flickers with two out-of-step sine waves plus noise.
- **Banners** sway in the wind with `shaders/banner.gdshader` (top edge fixed, more movement lower).
- **Textures** are drawn by `tools/podium_textures.py` (Pillow, seeded, rerunnable).
- **Dusk:** `main._apply_dusk()` blends sky, sun, ambient and fog to dusk while the showcase is
  visible and back to daylight for matches, over a second. In daylight the fire light did not show
  and additive fire turned white.
- **Drag to turn:** a drag that starts off every button on the menu turns the hero
  (`screen._can_spin`, `_spin_id` per finger, `_spin_mouse` for the mouse; `main.spin_showcase`).
  The idle sway fades out while dragging and the hero drifts back to the front after 5 s.
- **Gyro fix:** on the iPhone both axes were reversed. Godot rotates CoreMotion's rotation rate
  for landscape on iOS and the result came out mirrored. Now yaw is the rotation rate about
  "up" (minus gravity, which arrives in the same axes) and pitch the rate about the horizontal
  axis across the screen, so the platform's axis convention no longer matters.
- **Problems:** Python patches of `screen.gd` failed at first because the Read view adds a
  tab after the line number. Asena's snow quads read as white squares against the dark sky
  (minor, not fixed yet).
- **Future (issue):** a customisable dais per hero.

### 2026-12-11: living home-screen heroes and the Kurgan Dais (#30, phase 1)

![Kurgan Dais](history/kurgan_dais_umay.png) ![Moves: Asena howl, Mergen draw, Erlik raise](history/showcase_moves.png)

- **Research:** maister `reports/Hero idle poses and Turkic pedestal.md` (summarised in issue #30).
- **`scripts/showcase_pose.gd` (`ShowcasePose`, a `SkeletonModifier3D` under the hero's Skeleton3D):** runs after the idle clip and turns bones about the model's axes (Y up, facing +Z). `_turn()` converts a model-space rotation into the bone's local pose, `parent_global⁻¹ · R · global`, so it works on every hero's skeleton without knowing the bone axes.
  - Per hero, `STYLE` gives the breath period and size, how far the hero glances, and a bag of moves. Each move is played once before any repeats, every 6-12 s, with a smoothstep sine envelope.
  - Moves: look, sniff, howl, chest, flourish, draw, scan, bless, nod, loom, lean, flicker, shrug, beckon, raise.
  - Signs were checked on screenshots: +X bows forward, +Y turns to the hero's left, −X on an upper arm raises it forward.
  - The `move` signal tells main to flicker Albastı (the model is hidden 3 times with a Tween).
- **`scripts/showcase.gd` (`Showcase`):**
  - `build_dais()`: two octagonal CylinderMesh steps (`radial_segments = 8`, triplanar rock texture), an ochre border and a felt-red top.
  - 8 flat Label3Ds on the border in Noto Sans Old Turkic (`assets/fonts`, OFL) read "𐱅𐰭𐰼𐰃 ⁚ 𐰇𐱅𐰜𐰤" (Tengri ⁚ Ötüken). Each label's basis is x = (−n)×up, y = −n, z = up, so the letters stand upright for someone outside the stand. The runes first sat on the vertical sides, where the camera only sees a sliver, so they moved to the top.
  - 7 balbal boxes stand in an arc behind (seed 552).
  - `ambience(key)` adds CPUParticles3D: Erlik smoke, Umay gold, Albastı embers, Asena snow, Tepegöz dust, Şulmus violet.
- **main.gd:** `_set_showcase` hides the team disc under the feet (the stand has its own felt) and adds the pose and the ambience. `OTUKEN_SHOWCASE=<hero>` puts that hero on the home screen, and `OTUKEN_FIDGET=<move>` repeats one move.
- **Not yet (later phases of #30):** real animation clips per hero (Quaternius UAL CC0 retargeted), myth moments with sound, the intro when a hero is picked, the turtle head and the ibex tamga (its exact shape still needs checking).

### 2026-12-11: usernames (#25)

- **Data:** `GameData.BOT_NAMES` (41 old Turkic names) and `bot_name(i, seed)`, which steps by 7 so names don't repeat in a match. `GameData.clean_name()` keeps letters (Turkish included), digits, space, `_` and `-`, needs 3-16 characters and rejects a short list of rude words. It is used by the Settings name box.
- **Units:** `Unit.player_name` is now set for everyone and `display_name()` falls back to the hero name. `Match._name_units(seed)` gives the player `Settings.player_name` and gives bots names. Offline the seed is random; online it is the sum of the roster's hero-key hashes, so every peer computes the same bot names without sending them. A player who leaves mid-match is replaced by a named bot.
- **Kill feed:** the `kill_feed` signal gained `killer_name` and `victim_name`, and the network event `kill` carries them as args 4 and 5 (older peers simply don't send them). Feed items keep the hero name in `ah`/`bh` for the portrait lookup (`_key_of`) and show the person's name.
- **End table:** the name, then the hero name in grey.
- **Over heads:** the name with a 1 px shadow above the health bar; allies always, enemies within 22 m. A disguised Albastı shows a made-up ally name.
- **First launch:** when no name is saved yet, the game makes one up and opens Settings → Game so it can be changed (not during autotests or when `OTUKEN_PANEL` is set).

### 2026-12-11: new logo, phone controls rework (#24), gyro aiming

![Phone HUD in mm](history/phone_hud_mm.png) ![Layout editor](history/layout_editor.png)

- **Logo:** the user's wolf, crescent and star medallion. The source is in `assets/app_icon/logo_source.png`. PIL crops it to the medallion (bounding box against the background colour (20,28,37), circle mask → `logo_round.png`) and writes `icon_1024/256/192.png`, the Android adaptive `fg_432.png` (medallion at 300 px, inside the 72/108 safe zone) with `bg_432.png` (flat colour), the top-bar `logo_256.png`, and `splash.png` (`boot_splash/image`, `fullsize=false`). `config/icon` is now the PNG.
- **Why the controls felt huge:** sizes were in viewport pixels, and the skills and ultimate sat on a wide arc around fire, with the ultimate reaching mid-screen height. The research (maister `reports/Mobile control sizing and layout editor.md`, summarised in issue #24) corrected the earlier 15-18 mm fire to 13 mm, with skills at 9 mm.
- **Code (`screen.gd`):**
  - `BTN_MM` holds the diameters and `BTN_POS` the default centres, in mm from the bottom-right safe corner.
  - `_calc_pxmm()` converts mm to virtual pixels from `screen_get_dpi` and `screen_get_size` on phones; a PC with `OTUKEN_TOUCH` pretends to be a 68 mm tall phone.
  - `btn_r`, `btn_c` and `stick_r` apply `Settings.hud_scale` and the per-button `Settings.touch_layout[key] = [x_mm, y_mm, scale]`.
  - `_game_region` picks the nearest button within radius + 2 mm (`SLOP_MM`).
  - The move stick is 20 mm with a 12% dead zone, in the left 42% of the screen.
- **Touch ownership:** each finger already belonged to whatever it first touched, and fire drags to look. Kept as is.
- **Opacity:** `Settings.button_opacity` (default 0.8) scales the backing, ring and icon alphas in `_round_button`, `_touch_ability` and `_touch_ult`.
- **Gyro:** `project.godot` sets `input_devices/sensors/enable_gyroscope=true`.
  - In `screen._process`, `yaw -= g.y*dt*k` and `pitch += g.x*dt*k`, with a 0.02 rad/s dead zone per axis. It assumes Godot gives screen-aligned axes in landscape.
  - Untested on a real phone. If turning goes the wrong way, flip the signs there.
- **Layout editor:** panel `layout` (`_draw_layout`, `_layout_touch`, `_lay_move`).
  - Drag with a finger or the mouse (index -2), tap to select, then − / + to change size (0.7-1.6).
  - Also: opacity, the LARGE preset (hud_scale 1.3), RESET, and DONE (back to Settings).
  - Buttons closer than 2 mm get a red ring. Settings are saved when the finger lifts.
- **Phone health panel:** moved from the top left (its portrait was cut by the screen edge) to the bottom-left corner, inset 36 px so the portrait stays on screen. The move stick floats wherever the thumb lands, so the panel doesn't block it.
- **Test:** `OTUKEN_TOUCH=1 OTUKEN_PANEL=layout` opens the editor on a PC; `OTUKEN_PANEL=settings OTUKEN_SET_TAB=controls` shows the new rows.

### 2026-12-11: Free-for-all deathmatch (#19)

![Free-for-all HUD](history/ffa_hud.png)

- **Mode:** map key `herkes`, mode `ffa`, added in `Maps._static_init` as a copy of Ötüken (the Steppe noise seed treats `olum` and `herkes` as Ötüken's ground). Rules are in `scripts/mode_ffa.gd`: `SIZE=8`, `KILLS_TO_WIN=20`, `MATCH_TIME=420`. The leader wins at 20, or whoever is ahead at time out; a tie is a draw.
- **The trick:** each unit's `team` is its own index (0 = the player, 1..7 = bots). Every `a.team == b.team` check in the game (targeting, healing allies, shots passing through allies, kill credit) then means "same hero" with no other changes. Arrays indexed by team were grown to 8: `GameData.TEAM_COLOR` (0 blue, the rest red), `Unit.guilty`, `Match._team_rids`, the `respawn_all` slots. `GameData.team_name` clamps to 0..1. `1 - team` (Albastı's disguise colour) became `int(team == 0)`.
- **Spawns:** `Unit.home` replaces `Steppe.SPAWN[u.team]` everywhere (brain, main's stuck check). In FFA, `Match._ffa_spot` builds 16 spots (12 on an outer ellipse, 4 inner) snapped to the nav mesh, and picks the one furthest from living heroes plus a little randomness. There is no healing zone at the spawn in FFA, and bots don't retreat "home".
- **HUD:** `hud()` returns [your takedowns, the best of the others] and the status "To 20 · you are #3 of 8". `main.team_label` becomes YOU / LEADER. The alive counter is now "your side v the rest", which works for both kinds of mode.
- **Online:** the PLAYER MATCH button is hidden for FFA (`net.gd` still assumes two teams of 5).
- **Tested:** autotest `OTUKEN_MAP=herkes OTUKEN_HERO=<key>` with all 8 heroes, 100 s each: no script errors, the player got 2-4 takedowns each time, 16-20 takedowns in total per run. Parallel runs print a WASAPI audio error, which comes from three games sharing the sound device and can be ignored.
- **Problem:** GDScript couldn't infer the type of `var a := TAU * (i if c else x + 0.5) / ...` (an int/float mix in a ternary). Fixed by typing it explicitly: `var a: float = ...` with both branches float.

### 2026-12-11: sounds and home music (#6, #9)

- **What:** 13 CC0 clips from Freesound in `assets/sounds/` (menu_music, wind, ui_click, horn, win, lose, jump, shield, heal, death, respawn, dash, gong). Every source and author is listed in `assets/sounds/README.md`.
- **Tool:** `tools/freesound_fetch.py <name> "<query>" <max_s> [--music] [--skip N]`. It searches Freesound, opens the sound page to confirm the CC0 licence, downloads the public HQ preview (no API key needed), trims it, runs ffmpeg loudnorm, writes .ogg and adds a README row. Needs ffmpeg on PATH.
- **Code:** `sfx.gd` has MIX entries per sound and a `FILE` alias map (`tap`→ui_click, `cap`→gong). `set_music(menu)` plays the looping menu music plus wind on the home screen; in a match the music stops and the wind gets quieter. `Settings.music_volume` (default 0.6) has a slider in the Sound tab (`set:mvol` → `sfx.refresh_music()`).
- **Hooks:** main.gd calls `set_music(true)` when the demo scene starts (home) and `set_music(false)` + `play("horn")` when a match starts. match.gd emits `death`/`respawn` for the player; `heal` when the player gets ≥15 HP in one heal with a 1.5 s gap (so the healing aura's trickle stays silent). abilities.gd emits `shield` and `dash` for the player.
- **Problem:** `dash` was first emitted through a variable that does not exist in that function; it now goes through `u.get_parent() as Match`.
- **Why not an MCP:** no sound MCP was safer or simpler than Freesound's CC0 filter plus a licence check per clip. Other CC0 sources if more are needed: Kenney audio packs, OpenGameArt (filter CC0), Sonniss GDC bundles (royalty-free licence, read it first).

### 2026-12-11: Android crash (#13) found and fixed

- **Cause:** the game's own logs on the phone (`adb exec-out run-as com.otuken.arena cat files/logs/<file>`)
  showed `SceneShaderGLES3: Program linking failed: L0005 Max uniform block size exceeded` 3 to 7 times per run
  on the Huawei P30 (Mali-G76, GLES 3.2). Every crashed session's log ended abruptly mid-match.
  - The system crash buffer was empty: Godot's file log is the place to look.
- **What it was not:** lowering `rendering/limits/opengl/max_renderable_lights` and `max_lights_per_object`
  for Android changed nothing, so that was reverted.
- **What it was:** Terrain3D's shader (the far backdrop) is too big for Mali. With Terrain3D off on Android
  (`world.gd`: not `OS.has_feature("android")`, which falls back to `backdrop_simple.gd`), the error count is 0.
  A 1000-event adb monkey stress test then ran with the game still alive and no errors.
- **How to read phone logs:** list them with `adb exec-out run-as com.otuken.arena ls -t files/logs`. The output
  is on one line, so split it before use.
- **#12:** screenshots of settings (all tabs), story, feedback and the lobby, in Turkish and English, showed no
  overlaps. New test switches: `OTUKEN_PANEL`, `OTUKEN_SET_TAB` (game, video, audio, controls), and
  `OTUKEN_LANG`.

### 2026-12-11: bug-fix round (issues #5 to #18), deathmatch, logo, home flow

- **#10, mode selection restarted the game.** Picking a mode called `_reset_and_start("demo")`, which rebuilt
  the world.
  - Fix: it now only sets `chosen_map`; the map is built when PLAY is pressed.
- **#11, loading progress bar.** The world build was one long frame, so players watched the scene render.
  - Fix: `World.build_step` runs one step per frame behind a dark loading screen showing the mode, the map and
    a progress bar. The ground's readiness and the navigation mesh are part of the bar.
- **#16 (and probably #13), crash after a map change.** A navigation bake on a worker thread finished on a freed
  world.
  - Fix: `world.finish_jobs()` waits for the task before the world is freed.
- **#5, change hero while dead.** The death screen has hero buttons; the pick applies at respawn through
  `Unit.change_hero`.
- **#7, axes glowed.** Physical throws lost the hand flash, the additive trail and the coloured sparks.
  - Note: `vfx.trail` is additive, so even a grey trail glows. Don't use it for solid objects.
- **#8, bots stuck at the start.** On phones the navigation mesh is not ready when the match begins, and bots
  without a mesh walk straight into the camp's yurts and fences.
  - Fix: the match starts only once `world.nav_ready` (20 s timeout). On PC no bot stayed in camp at the start.
- **#14 and #15.**
  - A back button in the top bar on sub pages; the Android back key works (`quit_on_go_back=false`).
  - Bigger buttons on touch screens.
- **Home flow (user request).** One big PLAY button opens a "how do you want to play" page with the modes,
  rival strength, VS BOTS and PLAYER MATCH.
- **#12, overlapping text.** The hero title overlapped the big name; the layout now stacks up from the buttons.
  Other screens still need checking.
- **#17, balance.** Measured with `OTUKEN_DMGLOG`: no real one-shots between bots (median time-to-kill about
  8 s).
  - Still raised every hero's health by 25% and set headshots to 1.5×.
- **#18, damage feedback.** Small, semi-transparent red arcs around the crosshair point to the attacker. They
  show only when health is actually lost. The screen edge pulses below 30% health.
- **Team Deathmatch "Ölüm Maçı"** (`scripts/mode_deathmatch.gd`): first to 30 takedowns or ahead after 8 min.
  Free-for-all is issue #19.
- **Simpler logo:** a white crescent and star over one dark ridge on turquoise.
  - Change `assets/app_icon/fg.svg`, then run `godot --headless -s tools/render_icon.gd`.
  - `icon_256.png` (the Windows exe icon) is made separately from `icon_1024.png`.
- **Still open:** #6 home music and #9 sound effects, and future items #1 to #4 and #19.

![home](history/home.png)
![play page](history/play_page.png)
![heroes](history/heroes_page.png)
![logo](history/logo.png)
![hit arcs, first version (later made smaller)](history/hit_arcs_first_version.png)

### 2026-12-10: camps, Sculta models, iOS, testing

- **Steppe cover instead of walls:** trees, kurgans, raided and whole yurts, carts, wagons, crates, huts,
  fences, bushes, and horse and cow herds that graze (the neck and tail animate).
- **Horse, cow and hut modelled in Sculta.** First attempts had problems:
  - Swapped axes made the horse wide and flat.
  - Parts were misplaced because rot and scale work around the origin.
  - The hut was a plain box.
- **Imported GLB parts kept an owner,** which caused warnings when reparented. Set `mi.owner = null` first.
- **iOS build:**
  - The Xcode 16 link failed with missing `_CADynamicRange` and `_MTLTensorDomain`; it needs Xcode 26.
  - The .ipa name was missing its version: `version.sh sync` printed nothing on the Mac runner, so the workflow
    now falls back to the `VERSION` file.
- **Sideloading on Windows:**
  - Sideloadly's installer was unsigned and its hash didn't match the one winget expects, so it wasn't used.
  - Impactor (CLARATION/Impactor) was installed through winget with a verified hash.
  - Impactor showed "No Device" until **Apple Mobile Device Support** was installed
    (`winget install Apple.AppleMobileDeviceSupport`).
  - Apple ID errors:
    - -22406: wrong password, or the account isn't activated yet.
    - 423: too many SMS codes requested; wait.
- **Android on the owner's phone** (Huawei P30, ELE-L29):
  - `adb install -r -g Builds/Android/Otuken-0.4.0.apk`.
  - USB debugging must be allowed on the phone, otherwise it shows "unauthorized".
- **Home screen** in the style of a modern hero shooter, and a turquoise logo.
- **Emulator smoke-test CI;** testing-tools research.

![corral](history/corral.png)
![camp and hut](history/camp_hut.png)

### 2026-11-24 to 2026-12-09: foundations

- Started as a 4v4 brawler and became a 5v5 hero shooter.
- Added LAN multiplayer, semantic versioning, the device-test CI, the Windows build, maze maps (later replaced
  by steppe cover), the swallow mechanic, readable projectiles, and performance work (merged props, fewer
  shadows, background navigation, animation LOD).
- See `git log` and `CHANGELOG.md` for every step.

## 6. Known problems and how to fix them

- **Godot reports "Cannot call method on a previously freed instance" in `_bake_job`:** a world was freed during
  a bake. Always call `world.finish_jobs()` first.
- **Python string replaces that insert code before a line:** the old text can also match inside a longer, more
  indented line. Check indentation afterwards (this happened in `main.gd`).
- **adb "unauthorized":** allow USB debugging on the phone.
- **GitHub macOS runners not starting:** use macos-15, which has Xcode 26 too.
- **winget hash mismatch:** don't bypass it. Download from the official release and compare with the
  published hash.
