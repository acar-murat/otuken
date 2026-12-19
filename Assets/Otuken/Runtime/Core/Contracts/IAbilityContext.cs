using UnityEngine;

namespace Otuken.Core
{
    /// <summary>A projectile to launch. Kind decides special impact behaviour (snare, ember, tamu, astray ...).</summary>
    public struct ProjectileSpec
    {
        public Vector3 Origin;          // usually eye + dir * (r + 0.15)
        public Vector3 Direction;       // normalised
        public float Damage;
        public float Speed;
        public float MaxRange;
        public float Radius;
        public float Gravity;
        public ProjectileKind Kind;
        public bool Pierce;
        public bool Ghost;              // terrain does not stop it
        public AbilitySlot Slot;        // which ability fired it (for impact handling)
    }

    /// <summary>A lasting area on the ground. Ticks every 0.5 s, first pulse on the first frame.</summary>
    public struct ZoneSpec
    {
        public ZoneKind Kind;
        public float X, Z;
        public float Radius;
        public float Life;
        public AbilitySlot Slot;        // ability data the zone reads its numbers from
    }

    /// <summary>A dash. Dash velocity replaces normal movement; root, swallow, hidden, death and respawn cancel it.</summary>
    public struct DashSpec
    {
        public float DirX, DirZ;        // normalised ground direction
        public float Speed;
        public float Duration;
        public float JumpUp;            // initial upward speed (Tiger's Leap)
        public float EndAfter;          // may end on landing after this many seconds (0 = never early)
        public float ContactDamage;     // once per foe touched (r + e.r + pad)
        public float ContactPad;
        public float ContactHeal;       // to the caster per foe hit (Lung Thief)
        public bool Steerable;          // move stick steers it every frame
        public AbilitySlot Slot;
    }

    /// <summary>A minion: spirit wolf or shade. Damage is credited to the owner.</summary>
    public struct SummonSpec
    {
        public SummonKind Kind;
        public Vector3 Position;
        public float Yaw;
        public float Life;
        public float Speed;
        public float TurnRate;
        public float HuntRange;
        public float Bite;
        public float BiteInterval;
        public float BitePad;
        public string ShapeHeroKey;     // shades take a hero's shape
    }

    /// <summary>
    /// Everything ability code may do. Implemented by Gameplay for each activation. Ability code must go through
    /// this (never touch other units' components) so the same code runs for players and bots, offline and host.
    /// </summary>
    public interface IAbilityContext
    {
        IUnit Caster { get; }
        AbilityData Ability { get; }
        float Time { get; }                 // match time
        bool CasterIsBot { get; }
        IWorldQuery World { get; }
        IUnitQuery Units { get; }

        DamageResult Damage(IUnit target, float amount, Vector3 from, DamageFlags flags = DamageFlags.Ability);
        float Heal(IUnit target, float amount);                 // credited to the caster
        void Give(IUnit target, StatusId status, float time);
        void Give(IUnit target, StatusId status, float time, float value);
        void GrantOverhealth(IUnit target, float atLeast);
        void Push(IUnit target, Vector3 velocity);              // knock-back / launch

        int Shoot(ProjectileSpec spec);
        int AddZone(ZoneSpec spec);
        void StartDash(DashSpec spec);
        int Summon(SummonSpec spec);
        void Dig(float x, float z, float radiusFlat);

        void Fx(FxCue cue);
        void Sound(SoundCue cue);

        /// <summary>Brings a dead ally back at a fraction of max health, with overhealth and invulnerability seconds.</summary>
        void Revive(IUnit target, float healthFraction, float overhealth, float invuln);
        /// <summary>Overwrites a status time instead of keeping the max (Earthshaker's stun is set, not max-ed).</summary>
        void SetStatus(IUnit target, StatusId status, float time);
        /// <summary>Clears a status at once.</summary>
        void RemoveStatus(IUnit target, StatusId status);
        /// <summary>Sets a living unit's health, clamped to 1..max.</summary>
        void SetHealth(IUnit target, float health);
        /// <summary>Ends the target's dash now.</summary>
        void CancelDash(IUnit target);
        /// <summary>Deterministic random number in [0, 1) from the per-match seed.</summary>
        float Random01();
    }

    /// <summary>
    /// One hero's ability code (Gameplay/Heroes/&lt;Hero&gt;Abilities.cs). TryUse returns false when the ability
    /// found no valid target: then no cooldown starts and it may be retried after 0.4 s. Ults always succeed.
    /// </summary>
    public interface IHeroAbilities
    {
        string HeroKey { get; }
        bool TryUse(AbilitySlot slot, IAbilityContext ctx);
        /// <summary>A projectile this hero fired hit something (target null: ground or end of range).</summary>
        void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target);
    }
}
