using System.Collections.Generic;

namespace Otuken.Core
{
    /// <summary>One damage call. "From" is where the hit comes from (projectile position at the start of the
    /// frame, the attacker for melee, dashes and most abilities, the zone centre for zones).</summary>
    public struct DamageEvent
    {
        public float Amount;
        public float FromX, FromZ;
        public DamageFlags Flags;

        public DamageEvent(float amount, float fromX, float fromZ, DamageFlags flags = DamageFlags.None)
        {
            Amount = amount;
            FromX = fromX;
            FromZ = fromZ;
            Flags = flags;
        }

        public bool Headshot => (Flags & DamageFlags.Headshot) != 0;
        public bool Pure => (Flags & DamageFlags.Pure) != 0;
    }

    /// <summary>What a damage call did.</summary>
    public struct DamageResult
    {
        public DamageOutcome Outcome;
        /// <summary>Post-multiplier amount including what pools absorbed (credited as dealt and as ult).</summary>
        public float Amount;
        public float FromOverhealth, FromShield, FromArmour;
        public float HealthLost;
        public bool Saved;          // Sole Survivor kept the target at 1 health
        public int SaverIndex;      // -1 when not saved
        public bool Killed;

        public bool Landed => Outcome == DamageOutcome.Applied;
    }

    /// <summary>Finds a Sole Survivor saver for a target about to die. Gameplay may supply its own.</summary>
    public interface IDeathSaveLocator
    {
        Combatant FindSaver(Combatant target);
    }

    /// <summary>Scans a list of combatants for a living Asena-type saver (the default locator).</summary>
    public sealed class RosterSaveLocator : IDeathSaveLocator
    {
        readonly IReadOnlyList<Combatant> _all;
        public RosterSaveLocator(IReadOnlyList<Combatant> all) { _all = all; }
        public Combatant FindSaver(Combatant target) => DamagePipeline.FindSoleSurvivor(_all, target);
    }

    /// <summary>
    /// The single damage function (docs/SPEC.md 3.3). Order is fixed and must not change:
    /// <code>
    ///  1. target dead, same team as source (no friendly fire, no self damage) or god mode: nothing
    ///  2. stamp the source's hit time on the target (assists), even if blocked below
    ///  3. target untouchable and not pure: nothing
    ///  4. target has Ring and the hit is neither headshot nor pure: nothing
    ///  5. x source DamageMul (bot difficulty)
    ///  6. headshot: x target HeadshotMul (1.5, Tepegöz 3)
    ///  7. source Lament2 x1.5, else Lament x1.25
    ///  8. source Nightmare x0.7
    ///  9. target Mark x1.25
    /// 10. source passive hook: PackSense x1.15 on a revealed target; Venom gives the target NoHeal 1 s
    /// 11. target passive hook: SeatOfTheSky x0.85 when more than 1 m above the source
    /// 12. source SeventhFloor and more than 1 m above the target: x1.2
    /// 13. source Guilt and target guilty toward the source's team: x1.3
    /// 14. "from" within 1.25 rad of target facing: BraveMan x0.75; FeltShield x0.15
    /// 15. pools: overhealth, then shield, then armour (takes 70%, spill converted back to full value)
    /// 16. Sole Survivor: would die and a saver is near: health stays at 1, 0.5 s invuln
    /// 17. health -= rest; source Dealt += amount, Ult += amount / 6; Tempter drains 3 ult from the target
    /// 18. health &lt;= 0: Killed (then call KillRules.Apply)
    /// </code>
    /// Passive numbers come from the hero's passive AbilityData (Combatant.PassiveValue/Range/Time).
    /// </summary>
    public static class DamagePipeline
    {
        public static DamageResult Apply(Combatant src, Combatant tgt, DamageEvent e, float now, IDeathSaveLocator saver = null)
        {
            var r = new DamageResult { SaverIndex = -1 };

            // 1
            if (!tgt.Alive) { r.Outcome = DamageOutcome.TargetDead; return r; }
            if (src != null && src.Team == tgt.Team) { r.Outcome = DamageOutcome.SameTeam; return r; }
            if (tgt.GodMode) { r.Outcome = DamageOutcome.GodMode; return r; }

            // 2
            if (src != null && src.Index >= 0 && src.Index < tgt.LastHitBy.Length) tgt.LastHitBy[src.Index] = now;

            // 3, 4
            if (!e.Pure && tgt.Status.Untouchable) { r.Outcome = DamageOutcome.Untouchable; return r; }
            if (tgt.Status.Has(StatusId.Ring) && !e.Headshot && !e.Pure) { r.Outcome = DamageOutcome.RingBlocked; return r; }

            float amt = e.Amount;
            if (src != null) amt *= src.DamageMul;                                 // 5
            if (e.Headshot) amt *= tgt.HeadshotMul;                                // 6
            if (src != null)
            {
                if (src.Status.Has(StatusId.Lament2)) amt *= CombatRules.Lament2Mul;   // 7
                else if (src.Status.Has(StatusId.Lament)) amt *= CombatRules.LamentMul;
                if (src.Status.Has(StatusId.Nightmare)) amt *= CombatRules.NightmareMul; // 8
            }
            if (tgt.Status.Has(StatusId.Mark)) amt *= CombatRules.MarkMul;         // 9
            if (src != null)                                                        // 10
            {
                if (src.Passive == PassiveKind.PackSense && tgt.Status.Has(StatusId.Reveal)) amt *= src.PassiveValue;
                if (src.Passive == PassiveKind.Venom && src.PassiveTime > 0f) tgt.Status.Give(StatusId.NoHeal, src.PassiveTime);
                if (tgt.Passive == PassiveKind.SeatOfTheSky && tgt.Y > src.Y + tgt.PassiveRange) amt *= tgt.PassiveValue; // 11
                if (src.Passive == PassiveKind.SeventhFloor && src.Y - tgt.Y > src.PassiveRange) amt *= src.PassiveValue;  // 12
                if (src.Passive == PassiveKind.Guilt && IsGuiltyToward(tgt, src.Team, now)) amt *= src.PassiveValue;        // 13
            }
            if (CombatMath.IsFrontal(tgt.X, tgt.Z, tgt.Yaw, e.FromX, e.FromZ))   // 14
            {
                if (tgt.Passive == PassiveKind.BraveMan) amt *= tgt.PassiveValue;
                if (tgt.Status.Has(StatusId.FeltShield)) amt *= CombatRules.FeltShieldMul;
            }

            r.Amount = amt;

            // 15
            float rest = Absorb(tgt, amt, ref r);

            // 16
            if (rest >= tgt.Health && saver != null)
            {
                var s = saver.FindSaver(tgt);
                if (s != null)
                {
                    rest = tgt.Health - 1f;
                    if (rest < 0f) rest = 0f;
                    tgt.Status.Give(StatusId.Invuln, s.PassiveTime > 0f ? s.PassiveTime : 0.5f);
                    s.SaveUsed = true;
                    r.Saved = true;
                    r.SaverIndex = s.Index;
                }
            }

            // 17
            tgt.Health -= rest;
            r.HealthLost = rest;
            r.Outcome = DamageOutcome.Applied;
            if (src != null)
            {
                src.Dealt += amt;
                src.AddUlt(amt / CombatRules.UltDamageDivisor);
                if (src.Passive == PassiveKind.Tempter) tgt.AddUlt(-src.PassiveValue);
            }

            // 18
            if (tgt.Health <= 0f)
            {
                tgt.Health = 0f;
                r.Killed = true;
            }
            return r;
        }

        /// <summary>
        /// Overhealth first, then shield, then armour. Armour takes 70% of what reaches it; damage that spills
        /// past the armour is converted back to full value. Resets the shield-regen delay even when everything
        /// was absorbed. Returns what is left for health.
        /// </summary>
        public static float Absorb(Combatant t, float d, ref DamageResult r)
        {
            t.SinceAbsorb = 0f;
            if (d <= 0f) return 0f;
            if (t.Overhealth > 0f)
            {
                float take = d < t.Overhealth ? d : t.Overhealth;
                t.Overhealth -= take;
                d -= take;
                r.FromOverhealth = take;
            }
            if (d > 0f && t.Shield > 0f)
            {
                float take = d < t.Shield ? d : t.Shield;
                t.Shield -= take;
                d -= take;
                r.FromShield = take;
            }
            if (d > 0f && t.Armour > 0f)
            {
                float keep = 1f - CombatRules.ArmourCut;
                float cut = d * keep;
                float take = cut < t.Armour ? cut : t.Armour;
                t.Armour -= take;
                r.FromArmour = take;
                d = (cut - take) / keep;
            }
            return d;
        }

        public static float Absorb(Combatant t, float d)
        {
            var r = new DamageResult();
            return Absorb(t, d, ref r);
        }

        public static bool IsGuiltyToward(Combatant c, int team, float now)
            => team >= 0 && team < c.GuiltyUntil.Length && c.GuiltyUntil[team] > now;

        /// <summary>
        /// A living SoleSurvivor unit on the target's team, not the target itself, within its PassiveRange
        /// (12 m), whose save is unused. First in list order wins.
        /// </summary>
        public static Combatant FindSoleSurvivor(IReadOnlyList<Combatant> all, Combatant target)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || a == target || !a.Alive || a.SaveUsed) continue;
                if (a.Passive != PassiveKind.SoleSurvivor || a.Team != target.Team) continue;
                if (a.DistanceTo(target) <= a.PassiveRange) return a;
            }
            return null;
        }
    }

    /// <summary>Healing: health, then armour, then shield. Never creates overhealth.</summary>
    public static class HealRules
    {
        /// <summary>Returns the amount actually healed. src may be null (spawn area, cart, kits: no ult charge).</summary>
        public static float Apply(Combatant src, Combatant tgt, float amount)
        {
            if (!tgt.Alive || amount <= 0f || tgt.Status.Has(StatusId.NoHeal)) return 0f;
            float left = amount;
            left = Fill(ref tgt.Health, tgt.MaxHealth, left);
            left = Fill(ref tgt.Armour, tgt.MaxArmour, left);
            left = Fill(ref tgt.Shield, tgt.MaxShield, left);
            float actual = amount - left;
            if (src != null && actual > 0f)
            {
                src.Healed += actual;
                src.AddUlt(actual / CombatRules.UltHealDivisor);
            }
            return actual;
        }

        static float Fill(ref float pool, float max, float amount)
        {
            float room = max - pool;
            if (room <= 0f || amount <= 0f) return amount;
            float add = amount < room ? amount : room;
            pool += add;
            return amount - add;
        }

        /// <summary>Raise overhealth to at least this much (Lament 75, revive 50, Sky Ward 80 ...).</summary>
        public static void GrantOverhealth(Combatant tgt, float atLeast)
        {
            if (tgt.Overhealth < atLeast) tgt.Overhealth = atLeast;
        }
    }

    /// <summary>Per-tick pool upkeep and passive ult charge.</summary>
    public static class PoolRules
    {
        public static void Tick(Combatant c, float dt)
        {
            if (!c.Alive) return;
            c.SinceAbsorb += dt;
            if (c.Overhealth > 0f)
            {
                c.Overhealth -= CombatRules.OverhealthDecayPerSecond * dt;
                if (c.Overhealth < 0f) c.Overhealth = 0f;
            }
            if (c.SinceAbsorb >= CombatRules.ShieldRegenDelay && c.Shield < c.MaxShield)
            {
                c.Shield += CombatRules.ShieldRegenPerSecond * dt;
                if (c.Shield > c.MaxShield) c.Shield = c.MaxShield;
            }
            c.AddUlt(CombatRules.UltPerSecond * dt);
        }
    }

    /// <summary>What a kill changed.</summary>
    public struct KillResult
    {
        public int KillerIndex;      // -1 when nobody gets credit
        public int VictimIndex;
        public bool LamentFallen;    // the victim's Lament turned into Lament2 on allies
        public int AssistCount;
        public int[] Assists;        // unit indices
        public int TributeCount;     // Tribute holders that gained ult
        public int KillerStreak;
    }

    /// <summary>Death rules. Gameplay still releases swallowed victims, drops flags, plays effects.</summary>
    public static class KillRules
    {
        public const float TributeRadius = 15f;

        /// <param name="killer">The src of the fatal hit (wolves, shades and damage over time credit their owner). May be null.</param>
        public static KillResult Apply(Combatant victim, Combatant killer, float now, IReadOnlyList<Combatant> all)
        {
            var r = new KillResult { KillerIndex = killer != null ? killer.Index : -1, VictimIndex = victim.Index };

            victim.Alive = false;
            victim.Deaths++;
            victim.Streak = 0;
            victim.DeathX = victim.X;
            victim.DeathZ = victim.Z;
            victim.RespawnTimer = victim.IsHuman ? MatchRules.RespawnHuman : MatchRules.RespawnBot;

            // Alp fell during his ult: allies keep the rest of their Lament time as Lament2.
            if (victim.Status.Has(StatusId.LamentSource))
            {
                r.LamentFallen = true;
                for (int i = 0; i < all.Count; i++)
                {
                    var a = all[i];
                    if (a == null || a == victim || !a.Alive || a.Team != victim.Team) continue;
                    float left = a.Status.Time(StatusId.Lament);
                    if (left > 0f) a.Status.Give(StatusId.Lament2, left);
                }
            }

            victim.Status.ClearAll();
            victim.Overhealth = 0f;

            if (killer != null && killer != victim)
            {
                killer.Kills++;
                killer.AddUlt(CombatRules.UltPerKill);
                if (victim.Team >= 0 && victim.Team < killer.GuiltyUntil.Length)
                    killer.GuiltyUntil[victim.Team] = now + CombatRules.GuiltTime;
                killer.Streak++;
                if (killer.Streak > killer.BestStreak) killer.BestStreak = killer.Streak;
                killer.LastKillTime = now;
                r.KillerStreak = killer.Streak;
            }

            // Tribute: every living holder within its range gains ult, for any death.
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || !a.Alive || a.Passive != PassiveKind.Tribute) continue;
                float range = a.PassiveRange > 0f ? a.PassiveRange : TributeRadius;
                if (CombatMath.Distance2D(a.X, a.Z, victim.DeathX, victim.DeathZ) <= range)
                {
                    a.AddUlt(a.PassiveValue);
                    r.TributeCount++;
                }
            }

            // Assists: a foe of the victim, not the killer, who hit the victim within the window.
            var list = new List<int>();
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || a == killer || a == victim || a.Team == victim.Team) continue;
                if (CombatRules.AssistHumansOnly && !a.IsHuman) continue;
                if (a.Index < 0 || a.Index >= victim.LastHitBy.Length) continue;
                if (now - victim.LastHitBy[a.Index] <= CombatRules.AssistWindow)
                {
                    a.Assists++;
                    list.Add(a.Index);
                }
            }
            r.Assists = list.ToArray();
            r.AssistCount = r.Assists.Length;
            return r;
        }

        /// <summary>Back to life at spawn: statuses cleared, pools full, 1.5 s protection, save flag reset.</summary>
        public static void Respawn(Combatant c)
        {
            c.Alive = true;
            c.RespawnTimer = 0f;
            c.Status.ClearAll();
            c.Refill();
            c.Status.Set(StatusId.Invuln, MatchRules.SpawnProtection);
            c.SaveUsed = false;
            for (int i = 0; i < c.LastHitBy.Length; i++) c.LastHitBy[i] = -999f;
        }

        /// <summary>Umay's Return of the Soul on a dead ally: full armour and shields, 50% health, 50 overhealth, 2 s invuln.</summary>
        public static void Revive(Combatant c, float healthFraction = 0.5f, float overhealth = 50f, float invuln = 2f)
        {
            c.Alive = true;
            c.RespawnTimer = 0f;
            c.Status.ClearAll();
            c.Armour = c.MaxArmour;
            c.Shield = c.MaxShield;
            c.Health = c.MaxHealth * healthFraction;
            c.Overhealth = overhealth;
            c.Status.Give(StatusId.Invuln, invuln);
            c.SaveUsed = false;
        }

        /// <summary>Changing hero resets ult charge to 0.</summary>
        public static void ChangeHero(Combatant c, HeroStats hero, AbilityData passive)
        {
            c.ApplyHero(hero, passive);
            c.Ult = 0f;
            c.Status.ClearAll();
        }
    }
}
