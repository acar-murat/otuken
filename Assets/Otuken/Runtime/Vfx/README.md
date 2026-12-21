# Otuken.Vfx

Implements `IVfxService` (`VfxService`, SPEC 15 and the hit side of 4.6). Cosmetic only; never touches time scale.

- Wiring (App): `var v = VfxService.Create(); v.Bind(hub); Services.Register<IVfxService>(v);`
  `v.ShakeRequested += (at, amount, r) => cameraRig.Feel.AddTrauma(...)`; `v.HurtFlashRequested` → HUD.
  Camera shake stays in Gameplay's CameraRig and the hurt vignette in UI; Vfx only forwards.
- Primitives built in code: shared world-space ParticleSystems (sparks, glow, motes, smoke, flames, cubes) fed with
  `Emit`, and a 160-item mesh pool (ring, shockwave, beam, pillar, dome, swing arc, decal). Materials are made
  from URP `Particles/Unlit` and `Unlit`; if no material in the build uses them, add both to
  *Graphics > Always Included Shaders*. Particle materials fade within 0.8-3.2 m of the camera.
- Press-frame: Gameplay's FxCues (muzzle, swing, wall sparks, trails...) and the per-hero recipes in `HeroRecipes`
  (all 12 heroes, alt/skill/skill2/ult) on `AbilityUsed`. A recipe replaces Gameplay's generic same-frame
  shockwave/ring/pillar/beam for that caster instead of doubling it.
- Confirmed (`IMatchEvents.Hit` only): 80 ms additive overlay on the hit unit's renderers (white, gold headshot, one
  per character, restarts), 7 sparks in the attacker's colour (6 gold + bone ring when pools absorbed it), and
  hitstop = `Animator.speed = 0` on attacker and victim, capped at 120 ms.
- Note: clients do not receive `AbilityUsed` yet, so hero recipes show on the host/offline only.
