# Changelog

All notable changes to the Unreal Engine version of Ötüken. Versions follow SemVer; tags are `unreal-vX.Y.Z`.

## Unreleased

- Sound: shots, hits (with a dry tick on every hit you land and a bright ding on headshots), abilities and
  ultimates, kills, deaths, respawns, heals, jumps, dashes, craters, fire zones, captures, the war horn at the
  start and a fanfare or lament at the end. Every hero has footsteps that match how they move, armoured, light or
  heavy, and you hear enemies louder than allies. The home screen plays throat singing over the steppe wind.
- Effects: projectiles are now visible in flight (arrows, axes, stones and glowing orbs with your team's colour
  round them), with sparks where they land. Hits spark in the attacker's colour and flash the target briefly;
  kills burst in team colour. Abilities have their own looks: shockwaves, beams, pillars of light, the copper and
  venom domes, fire on the ground, crater dirt, smoke and coloured auras on buffed or cursed heroes.
- The game now starts on a home screen (Bozkurt first) with a menu on the left: pick any of the 12 heroes from the
  roster, choose a mode, map and rival strength, and start a bot match. In a match you get a full HUD (health,
  ammo, abilities, ultimate meter, crosshair, hit marker, kill feed, score bar, Tab scoreboard, reload and respawn
  messages), a pause menu and a win/lose screen. Settings (mouse sensitivity, field of view, first/third-person
  default, controls list, graphics quality, volume, Turkish/English) are saved. Phones show icon-only touch buttons.
- Bots fill every empty seat, so a full 5v5 (or an 8-hero free-for-all) runs offline in every mode. They fight,
  take the point, carry and defend flags, push or block the cart, grab health kits or fall back when hurt, and use
  their abilities and ultimates. Choose Easy, Normal or Hard; your own team's bots are always Normal-plus.
- Heroes no longer sink into the ground or get stuck in craters (a short hop lifts you out), and can't leave the field.
  Bots can now find their way across the whole map.
- Real rocks, standing stones, steles, trees, bushes, crates and the forge's fire pit replace the plain shapes
  on every map. Yurts, animals, huts, walls and banners are still simple shapes for now.
- The five battlefields are built: Ötüken, Orkhon Steles, Ergenekon and the two Ötüken-ground modes, with their
  mounds, walls, low cover, trees, yurts, wrecks, bushes that hide you from enemies further than 4 m, health-kit
  spots and landmarks. Blasts dig craters, never deeper than 1.2 m. Each map has its own light: clear noon,
  golden hour, misty overcast morning, blood-red dusk and a dust-wind afternoon.
- New Unreal Engine 5.9 project for Ötüken, aimed at Windows, Android and iOS.
- The game rules are in: all 12 heroes with their health, armour, shields, cooldowns and passives;
  damage, healing, statuses, kills, assists and ultimate charge work exactly as in the original game.
- Automated checks for damage, statuses and every hero's numbers.
- Heroes are playable: move, jump, fight and use all six abilities of every hero, with the host deciding every
  hit, in team deathmatch, free-for-all, control, escort and capture the flag. Health kits heal, except while
  healing is blocked.
- PC controls in the usual hero-shooter layout: WASD, mouse look, left/right mouse to fire, Shift, E and Q for
  abilities, Space to jump, R to reload, V to switch between first and third person (B swaps the shoulder).
  Mouse sensitivity setting; keys can be rebound. Touch controls are only used on phones and tablets.
- First-person view with hands that kick on each shot and swing for melee, screen shake when hit and a short
  field-of-view kick on dashes and ultimates. Third person shows the whole hero over the shoulder and still
  aims exactly where the crosshair points.
- Change from the original: ranged heroes now have magazines and reload (R, or automatically when empty);
  using an ability cancels a reload. Melee heroes and Mergen's charged bow have no ammo.
- Change from the original: jumping is more forgiving: you can still jump for 0.1 s after stepping off an edge,
  and a jump pressed up to 0.12 s before landing still happens.
- The Ötüken logo is now the app icon on Windows, Android and iOS, and shows on the start-up splash screen.
