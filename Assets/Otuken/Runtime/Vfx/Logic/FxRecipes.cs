using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Vfx
{
    /// <summary>The effect building blocks (SPEC 15.1). Each is pooled by the runtime.</summary>
    public enum Primitive
    {
        Glow, Sparks, Smoke, Shockwave, Ring, Beam, Pillar, Dome, FireZone, Motes, Cone, Aura, Trail, Swing,
        Burst, Dirt, Muzzle, Decal, Explosion,
    }

    /// <summary>Where a recipe layer is placed relative to the caster.</summary>
    public enum Anchor
    {
        Caster,         // feet
        CasterChest,
        CasterEye,
        CasterFront,    // 1.2 m ahead at chest height
        AboveHead,      // 2.4 m up
        TargetFoe,      // the foe nearest the aim line within Range (cosmetic pick)
        TargetAlly,     // the ally nearest the aim line within Range
        Foes,           // every living foe within Range
        Allies,         // every living ally within Range (caster included)
    }

    public enum ColorFrom { Fixed, Hero, Team }

    /// <summary>One layer of an effect recipe. Sizes in metres, life in seconds.</summary>
    public readonly struct FxLayer
    {
        public readonly Primitive Kind;
        public readonly Anchor At;
        public readonly Rgb Color;
        public readonly ColorFrom From;
        public readonly float Size;      // radius / scale / glow size / beam width
        public readonly float Life;
        public readonly int Count;       // particles for sparks, bursts, motes
        public readonly float Range;     // beam length, cone length, target search range
        public readonly bool Attach;     // follow the anchor unit

        public FxLayer(Primitive kind, Anchor at, Rgb color, float size, float life, int count = 0, float range = 0f, bool attach = false, ColorFrom from = ColorFrom.Fixed)
        {
            Kind = kind; At = at; Color = color; Size = size; Life = life; Count = count; Range = range; Attach = attach; From = from;
        }

        public override string ToString() => Kind + "@" + At + " " + Size + "m " + Life + "s";
    }

    /// <summary>
    /// Per-hero ability effects for all 12 heroes (SPEC 15.4). They play on the press (IMatchEvents.AbilityUsed);
    /// projectiles, beams to a target, zones and landing bursts come from Gameplay's own FxCues and are not
    /// repeated here. The four rebuild heroes ([U]) follow the Unity colours.
    /// </summary>
    public static class HeroRecipes
    {
        static readonly Dictionary<string, FxLayer[]> Table = new Dictionary<string, FxLayer[]>(StringComparer.Ordinal);
        static readonly FxLayer[] None = new FxLayer[0];

        static string K(string hero, AbilitySlot slot) => hero + "." + LocKeys.SlotName(slot);
        static void Set(string hero, AbilitySlot slot, params FxLayer[] layers) => Table[K(hero, slot)] = layers;

        static FxLayer L(Primitive p, Anchor a, Rgb c, float size, float life, int count = 0, float range = 0f, bool attach = false) =>
            new FxLayer(p, a, c, size, life, count, range, attach);
        static FxLayer H(Primitive p, Anchor a, float size, float life, int count = 0, float range = 0f, bool attach = false) =>
            new FxLayer(p, a, default, size, life, count, range, attach, ColorFrom.Hero);

        public static IReadOnlyList<FxLayer> For(string hero, AbilitySlot slot) =>
            hero != null && Table.TryGetValue(K(hero, slot), out var l) ? l : None;

        public static bool Has(string hero, AbilitySlot slot) => hero != null && Table.ContainsKey(K(hero, slot));

        static HeroRecipes()
        {
            const AbilitySlot Alt = AbilitySlot.Alt, S1 = AbilitySlot.Skill1, S2 = AbilitySlot.Skill2, Ult = AbilitySlot.Ult;
            // Alp Er Tunga
            Set("alp", Alt, H(Primitive.Muzzle, Anchor.CasterChest, 0.45f, 0.14f));                                   // thrown axe (projectile in Gameplay)
            Set("alp", S1, L(Primitive.Glow, Anchor.CasterFront, FxPalette.Gold, 1.6f, 0.6f, attach: true));           // Felt Shield
            Set("alp", S2, L(Primitive.Sparks, Anchor.Caster, FxPalette.Earth, 0.09f, 0.6f, 14));                      // Tiger's Leap take-off
            Set("alp", Ult, L(Primitive.Aura, Anchor.Allies, FxPalette.Lament, 0.6f, 8f, 14, 12f, true),
                            L(Primitive.Shockwave, Anchor.Caster, FxPalette.Gold, 12f, 0.5f),
                            L(Primitive.Glow, Anchor.CasterChest, FxPalette.Gold, 3f, 0.35f));
            // Asena
            Set("asena", Alt, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.SteelGrey, 0.3f, 0.12f));            // sling stone
            Set("asena", S1, L(Primitive.Glow, Anchor.CasterEye, FxPalette.Star, 3.2f, 0.35f),                       // Sirius
                             L(Primitive.Sparks, Anchor.CasterEye, FxPalette.Star, 0.09f, 0.6f, 30, 8f),
                             L(Primitive.Beam, Anchor.CasterEye, FxPalette.Star, 0.12f, 0.35f, 0, 12f),
                             L(Primitive.Glow, Anchor.Foes, FxPalette.Star, 1.2f, 0.5f, 0, 12f));
            Set("asena", S2, L(Primitive.Glow, Anchor.CasterChest, FxPalette.Star, 1.4f, 0.35f),                     // The Way Out
                             L(Primitive.Trail, Anchor.Caster, FxPalette.Star, 1.4f, 5f, 10, 0f, true));
            Set("asena", Ult, L(Primitive.Shockwave, Anchor.Caster, FxPalette.Star, 6f, 0.5f),
                              L(Primitive.Glow, Anchor.CasterChest, FxPalette.Star, 2.5f, 0.35f));
            // Mergen
            Set("mergen", Alt, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.SnareBrown, 0.3f, 0.12f));         // Snare throw
            Set("mergen", S1, H(Primitive.Aura, Anchor.TargetFoe, 0.6f, 6f, 14, 30f, true),                         // Judgment
                              H(Primitive.Glow, Anchor.TargetFoe, 1f, 0.6f, 0, 30f));
            Set("mergen", S2, L(Primitive.Glow, Anchor.CasterChest, FxPalette.White, 1.6f, 0.35f),                  // White Horse
                              L(Primitive.Smoke, Anchor.Caster, FxPalette.Dust, 1.2f, 1.4f, 14));
            Set("mergen", Ult, L(Primitive.Glow, Anchor.CasterEye, FxPalette.HuntGreen, 2.4f, 0.4f));               // Arrow of Tengri
            // Umay
            Set("umay", Alt, L(Primitive.Pillar, Anchor.Allies, FxPalette.Life, 0.5f, 1.2f, 24, 4.4f),               // Blessing
                             L(Primitive.Shockwave, Anchor.Caster, FxPalette.Life, 4.4f, 0.5f),
                             L(Primitive.Glow, Anchor.CasterChest, FxPalette.Life, 1.6f, 0.35f));
            Set("umay", S1, L(Primitive.Glow, Anchor.CasterChest, FxPalette.Life, 1.4f, 0.4f));                     // Cradle String (tether beam: Gameplay)
            Set("umay", S2, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.Tamu, 0.5f, 0.2f));                   // Od Ana's Spark (ember: Gameplay)
            Set("umay", Ult, L(Primitive.Pillar, Anchor.Allies, FxPalette.Life, 0.6f, 1.5f, 24, 40f),               // Return of the Soul
                             L(Primitive.Shockwave, Anchor.Caster, FxPalette.Life, 6f, 0.5f),
                             L(Primitive.Glow, Anchor.CasterChest, FxPalette.Life, 4f, 0.4f));
            // Tepegöz
            var earthWhite = FxPalette.Earth.Lerp(FxPalette.White, 0.45f);
            Set("tepegoz", Alt, L(Primitive.Dirt, Anchor.CasterFront, FxPalette.Dirt, 1.2f, 0.55f),                 // Stamp
                                L(Primitive.Shockwave, Anchor.CasterFront, earthWhite, 3.5f, 0.5f));
            Set("tepegoz", S1, L(Primitive.Aura, Anchor.Caster, FxPalette.Gold, 0.8f, 5f, 14, 0f, true),            // Peri's Ring
                               L(Primitive.Glow, Anchor.AboveHead, FxPalette.Gold, 1.2f, 0.5f, attach: true));
            Set("tepegoz", S2, L(Primitive.Glow, Anchor.CasterChest, FxPalette.DarkRed, 1.6f, 0.4f),                // Toll of Sheep
                               L(Primitive.Sparks, Anchor.CasterFront, FxPalette.DarkRed, 0.1f, 0.6f, 16),
                               L(Primitive.Smoke, Anchor.CasterFront, FxPalette.DarkRed.Lerp(FxPalette.GreySmoke, 0.3f), 1f, 1.4f, 14));
            Set("tepegoz", Ult, L(Primitive.Dirt, Anchor.Caster, FxPalette.Dirt, 4.81f, 0.55f),                     // Earthshaker
                                L(Primitive.Shockwave, Anchor.Caster, FxPalette.Earth, 4.81f, 0.6f),
                                L(Primitive.Smoke, Anchor.Caster, FxPalette.Dust, 4f, 2f, 24));
            // Albastı
            Set("albasti", Alt, H(Primitive.Glow, Anchor.CasterChest, 1.2f, 0.3f));                                  // Lung Thief lunge
            Set("albasti", S1, L(Primitive.Glow, Anchor.TargetFoe, FxPalette.Night, 1.4f, 0.5f, 0, 6f),             // Ride the Chest
                               L(Primitive.Smoke, Anchor.TargetFoe, FxPalette.DarkSmoke, 0.8f, 1.4f, 14, 6f),
                               L(Primitive.Sparks, Anchor.TargetFoe, FxPalette.DarkRed, 0.09f, 0.6f, 10, 6f));
            Set("albasti", S2, L(Primitive.Smoke, Anchor.Caster, FxPalette.DarkSmoke, 1.2f, 1.2f, 14));             // Shapeshift
            Set("albasti", Ult, L(Primitive.Aura, Anchor.Foes, FxPalette.Night, 0.6f, 6f, 14, 16f, true),           // Nightmare
                                L(Primitive.Shockwave, Anchor.Caster, FxPalette.Night, 16f, 0.6f),
                                L(Primitive.Smoke, Anchor.Caster, FxPalette.DarkSmoke, 6f, 2.2f, 30));
            // Şulmus
            Set("sulmus", Alt, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.Curse, 0.45f, 0.14f));             // Hex Fan
            Set("sulmus", S1, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.Curse, 0.5f, 0.14f),                // Lead Astray
                              L(Primitive.Aura, Anchor.TargetFoe, FxPalette.Curse, 0.6f, 3f, 14, 25f, true));
            Set("sulmus", S2, L(Primitive.Smoke, Anchor.Caster, FxPalette.DarkSmoke, 1.2f, 1.4f, 14),               // Up From Below
                              L(Primitive.Dirt, Anchor.Caster, FxPalette.Dirt, 1f, 0.55f));
            Set("sulmus", Ult, L(Primitive.Glow, Anchor.CasterChest, FxPalette.Curse, 2.2f, 0.4f));                 // Black Comet (comet: Gameplay cue)
            // Erlik
            Set("erlik", Alt, L(Primitive.Sparks, Anchor.CasterFront, FxPalette.Copper, 0.1f, 0.6f, 22),            // Anvil Strike
                              L(Primitive.Glow, Anchor.CasterFront, FxPalette.Copper, 1.4f, 0.35f),
                              L(Primitive.Swing, Anchor.CasterChest, FxPalette.Copper, 2.2f, 0.18f));
            Set("erlik", S1, L(Primitive.Pillar, Anchor.CasterFront, FxPalette.Tamu, 0.5f, 1.2f, 24),               // Judge of the Dead
                             L(Primitive.Smoke, Anchor.CasterFront, FxPalette.DarkSmoke, 1f, 1.4f, 14));
            Set("erlik", S2, L(Primitive.Dirt, Anchor.Caster, FxPalette.Dirt, 1f, 0.55f),                           // Hidden Soil
                             L(Primitive.Pillar, Anchor.Caster, FxPalette.Earth.Lerp(FxPalette.Copper, 0.5f), 0.5f, 1f, 16));
            Set("erlik", Ult, L(Primitive.Dome, Anchor.Caster, FxPalette.Copper, 6.5f, 8f, 0, 0f, true));           // Copper Palace
            // Bozkurt [U]
            Set("bozkurt", Alt, L(Primitive.Cone, Anchor.CasterEye, FxPalette.Grey, 0.35f, 0.8f, 40, 25f),          // Howl
                                L(Primitive.Glow, Anchor.TargetFoe, FxPalette.Grey, 1.2f, 0.6f, 0, 25f));
            Set("bozkurt", S1, L(Primitive.Trail, Anchor.Caster, FxPalette.Grey, 2.2f, 4f, 10, 0f, true),           // Ergenekon Path
                               L(Primitive.Smoke, Anchor.Caster, FxPalette.Dust, 0.9f, 1f, 10));
            Set("bozkurt", S2, L(Primitive.Ring, Anchor.Caster, FxPalette.Grey, 20f, 0.8f),                         // Keen Nose
                               L(Primitive.Glow, Anchor.Foes, FxPalette.Grey, 0.9f, 0.8f, 0, 20f));
            Set("bozkurt", Ult, L(Primitive.Shockwave, Anchor.Caster, FxPalette.Grey, 14f, 0.6f),
                                L(Primitive.Aura, Anchor.Allies, FxPalette.Grey, 0.6f, 6f, 14, 14f, true));
            // Ülgen [U]
            Set("ulgen", Alt, L(Primitive.Shockwave, Anchor.Caster, FxPalette.Sky, 4f, 0.5f),                        // Thunderclap
                              L(Primitive.Sparks, Anchor.CasterChest, FxPalette.Sky, 0.09f, 0.6f, 18));
            Set("ulgen", S1, L(Primitive.Glow, Anchor.TargetAlly, FxPalette.Sky, 1.4f, 0.5f, 0, 20f),               // Sky Ward
                             L(Primitive.Aura, Anchor.TargetAlly, FxPalette.Sky, 0.6f, 3f, 14, 20f, true));
            Set("ulgen", S2, L(Primitive.Sparks, Anchor.TargetFoe, FxPalette.Sky, 0.1f, 0.6f, 20, 30f));            // Lightning (beam: Gameplay)
            Set("ulgen", Ult, L(Primitive.Pillar, Anchor.Caster, FxPalette.Sky, 1f, 1.5f, 24),
                              L(Primitive.Shockwave, Anchor.Caster, FxPalette.Sky, 9f, 0.6f));
            // Şahmaran [U]
            Set("sahmaran", Alt, L(Primitive.Muzzle, Anchor.CasterChest, FxPalette.Venom, 0.45f, 0.14f));          // spit (zone: Gameplay)
            Set("sahmaran", S1, L(Primitive.Glow, Anchor.CasterEye, FxPalette.Venom, 1.4f, 0.4f));                 // Gaze (beam: Gameplay)
            Set("sahmaran", S2, L(Primitive.Smoke, Anchor.Caster, FxPalette.Bone, 1f, 1.2f, 14),                    // Shed Skin
                                L(Primitive.Ring, Anchor.Caster, FxPalette.Venom, 3f, 0.6f));
            Set("sahmaran", Ult, L(Primitive.Dome, Anchor.Caster, FxPalette.Venom, 6f, 6f));
            // Kara Kam [U]
            Set("kam", Alt, L(Primitive.Shockwave, Anchor.Caster, FxPalette.Drum, 6f, 0.5f));                        // Drumbeat
            Set("kam", S1, L(Primitive.Pillar, Anchor.TargetAlly, FxPalette.Spirit, 0.5f, 1.2f, 24, 20f));          // Spirit Call
            Set("kam", S2, L(Primitive.Cone, Anchor.CasterEye, FxPalette.Spirit, 0.35f, 0.8f, 30, 10f));            // Trance
            Set("kam", Ult, L(Primitive.Pillar, Anchor.Allies, FxPalette.Spirit, 0.6f, 1.5f, 24, 10f),              // Spirit Shield
                            L(Primitive.Shockwave, Anchor.Caster, FxPalette.Spirit, 10f, 0.6f));
        }
    }

    /// <summary>How a Gameplay <see cref="FxCue"/> id is drawn (SPEC 15.3). Size/colour come from the cue.</summary>
    public static class CueRecipes
    {
        /// <summary>The main primitive for a cue id (used to merge a recipe with the same-frame cue it replaces).</summary>
        public static Primitive PrimitiveOf(string id)
        {
            switch (id)
            {
                case FxIds.Beam: return Primitive.Beam;
                case FxIds.Shockwave: return Primitive.Shockwave;
                case FxIds.Sparks: return Primitive.Sparks;
                case FxIds.Pillar: return Primitive.Pillar;
                case FxIds.Smoke: return Primitive.Smoke;
                case FxIds.Ring: case FxIds.Capture: return Primitive.Ring;
                case FxIds.Zone: return Primitive.FireZone;
                case FxIds.Crater: return Primitive.Dirt;
                case FxIds.Trail: case FxIds.Comet: return Primitive.Trail;
                case FxIds.Hit: return Primitive.Sparks;
                case FxIds.Death: return Primitive.Explosion;
                case FxIds.Spawn: return Primitive.Pillar;
                case FxIds.Swing: return Primitive.Swing;
                case FxIds.Muzzle: return Primitive.Muzzle;
                default: return Primitive.Glow;
            }
        }

        /// <summary>
        /// Mesh primitives a hero recipe replaces when Gameplay raised the same one for the caster in the same
        /// frame (Gameplay's generic burst in hero colour gives way to the spec recipe, so rings never double).
        /// </summary>
        public static bool Mergeable(Primitive p) =>
            p == Primitive.Shockwave || p == Primitive.Ring || p == Primitive.Pillar || p == Primitive.Beam;

        /// <summary>Muzzle flash: glow in projectile colour, size 0.45, 0.14 s (15.3.3).</summary>
        public const float MuzzleSize = 0.45f, MuzzleLife = 0.14f;
        /// <summary>Melee swing: 0.15 s (15.3.3).</summary>
        public const float SwingLife = 0.15f;
        /// <summary>Death (15.3.2): glow 2.4, 20 sparks, grey smoke, 2 m shockwave.</summary>
        public const float DeathGlow = 2.4f, DeathShockwave = 2f; public const int DeathSparks = 20;
        /// <summary>Wall/ground hit: 4-6 sparks along the reflected direction.</summary>
        public const int WallSparks = 5;
        /// <summary>Black Comet impact: dirt 3, glow 7, 50 sparks, dark smoke.</summary>
        public const float CometDirt = 3f, CometGlow = 7f, CometCore = 2.2f; public const int CometSparks = 50;
        /// <summary>A ring longer than this is held on its unit (status rings) instead of expanding once.</summary>
        public const float HeldRingLife = 1.2f;
    }
}
