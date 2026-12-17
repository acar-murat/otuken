using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public sealed class MatchZone
    {
        public string Kind;
        public Unit Src;
        public Vector2 Pos;
        public float R, Life, Tick;
        public GameObject Node;
    }

    public struct UnitCmd
    {
        public Vector2 Move;
        public bool Jump, Fire, Alt, Skill, Skill2, Ult;
    }

    /// <summary>
    /// Execution and ongoing status/zone ticks for every hero's alt fire, two skills, and ultimate.
    /// Ported from scripts/abilities.gd.
    /// </summary>
    public static class Abilities
    {
        public const float SwallowTime = 2.0f;
        const float M = HeroDb.M;

        public static readonly Color Gold = new Color(1.0f, 0.78f, 0.35f);
        public static readonly Color Star = new Color(0.75f, 0.88f, 1.0f);
        public static readonly Color Night = new Color(0.45f, 0.12f, 0.35f);
        public static readonly Color Curse = new Color(0.62f, 0.38f, 1.0f);
        public static readonly Color Tamu = new Color(1.0f, 0.32f, 0.18f);
        public static readonly Color Copper = new Color(0.95f, 0.52f, 0.22f);
        public static readonly Color Earth = new Color(0.42f, 0.31f, 0.20f);
        public static readonly Color Life = new Color(1.0f, 0.93f, 0.70f);

        public static Unit Pick(Match m, Unit u, bool foes, float maxD, float coneRad)
        {
            Unit best = null;
            float bestAng = coneRad;
            Vector3 aim = u.AimDir;
            foreach (var e in m.Units)
            {
                if (!e.Alive || e == u || (e.Team != u.Team) != foes) continue;
                if (foes && e.Untouchable) continue;
                Vector3 to = e.Chest - u.Eye;
                float dist = to.magnitude;
                if (dist > maxD || dist < 0.01f) continue;
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(aim, to / dist), -1f, 1f));
                if (ang < bestAng && m.World.LineOfSight(u.Eye, e.Chest))
                {
                    bestAng = ang;
                    best = e;
                }
            }
            return best;
        }

        public static List<Unit> FoesIn(Match m, Unit u, Vector2 at, float radius)
        {
            var list = new List<Unit>();
            foreach (var e in m.Units)
                if (e.Alive && e.Team != u.Team && !e.Untouchable && Vector2.Distance(e.Pos2, at) < radius)
                    list.Add(e);
            return list;
        }

        public static List<Unit> AlliesIn(Match m, Unit u, Vector2 at, float radius)
        {
            var list = new List<Unit>();
            foreach (var a in m.Units)
                if (a.Alive && a.Team == u.Team && Vector2.Distance(a.Pos2, at) < radius)
                    list.Add(a);
            return list;
        }

        static List<Unit> FoesAhead(Match m, Unit u, float radius, float halfCone)
        {
            var list = new List<Unit>();
            foreach (var e in FoesIn(m, u, u.Pos2, radius))
            {
                Vector2 d = e.Pos2 - u.Pos2;
                if (d.magnitude < u.R + e.R || Util.AngDiff(Mathf.Atan2(d.y, d.x), u.Ang) < halfCone)
                    if (m.World.LineOfSight(u.Chest, e.Chest)) list.Add(e);
            }
            return list;
        }

        public static Vector3 GroundAt(Vector2 p, float lift = 0.05f) => new Vector3(p.x, Steppe.Height(p.x, p.y) + lift, p.y);

        public static bool Use(Match m, Unit u, string slot)
        {
            switch (slot)
            {
                case "alt": return DoAlt(m, u);
                case "skill": return DoSkill(m, u);
                case "skill2": return DoSkill2(m, u);
                default: return false;
            }
        }

        static bool DoAlt(Match m, Unit u)
        {
            var hs = HeroScripts.Get(u.Hero.Key);
            if (hs != null) return hs.Alt(m, u);
            switch (u.Hero.Key)
            {
                case "alp":
                    m.Shoot(u, (u.AimDir + new Vector3(0f, 0.10f, 0f)).normalized, 50f, 21f, 32f, 0.22f, "axe");
                    break;
                case "asena":
                    m.Shoot(u, u.AimDir, 20f, 34f, 26f, 0.10f, "stone");
                    break;
                case "mergen":
                    m.Shoot(u, (u.AimDir + new Vector3(0f, 0.20f, 0f)).normalized, 0f, 15f, 24f, 0.12f, "snare");
                    break;
                case "umay":
                    foreach (var a in AlliesIn(m, u, u.Pos2, 4.4f))
                    {
                        m.Heal(u, a, 90f);
                        m.Fx.Pillar(a.transform.position, Life, 2.4f, 0.35f, 0.55f);
                    }
                    m.Fx.Shockwave(u.transform.position, 4.4f, Life, 0.55f);
                    break;
                case "tepegoz":
                {
                    Vector3 fwd = new Vector3(Mathf.Cos(u.Ang), 0f, Mathf.Sin(u.Ang));
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = u.transform.position + fwd * (1.2f + i * 1.4f);
                        m.Fx.Dirt(GroundAt(new Vector2(p.x, p.z), 0.1f), 0.6f + i * 0.15f);
                    }
                    m.Fx.Shockwave(u.transform.position + fwd * 2.5f, 3.5f, Color.Lerp(Earth, Color.white, 0.3f), 0.45f, 0.18f);
                    foreach (var e in FoesAhead(m, u, 6.0f, 0.7f))
                    {
                        m.Damage(u, e, 35f, u.Pos2);
                        e.Give("slow", 2.0f, 0.4f);
                    }
                    m.ShakeNear(u, 0.35f, 9f);
                    break;
                }
                case "albasti":
                    StartDash(m, u, "lunge", u.Dir2, 17f, 0.20f, 35f);
                    break;
                case "sulmus":
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 d = Quaternion.AngleAxis(i * 7f, Vector3.up) * u.AimDir;
                        m.Shoot(u, d, 28f, 18.5f, 11f, 0.15f, "curse");
                    }
                    break;
                case "erlik":
                {
                    Vector3 hit = u.Chest + u.AimDir * 1.4f;
                    m.Fx.Sparks(hit, Copper, 20, 7f, 0.1f);
                    m.Fx.Swing(u.Pos2, u.Ang, 1.8f, 3.0f, 0.18f, Copper);
                    foreach (var e in FoesAhead(m, u, 3.0f, 0.9f))
                    {
                        m.Damage(u, e, 40f, u.Pos2);
                        Vector2 d = (e.Pos2 - u.Pos2).normalized;
                        e.Velocity.y = 5f;
                        e.Place(Steppe.ClampToField(e.Pos2 + d * 1.6f, e.R));
                    }
                    if (u.IsPlayer) m.OnSound?.Invoke("swing");
                    break;
                }
            }
            return true;
        }

        static bool DoSkill(Match m, Unit u)
        {
            var hs = HeroScripts.Get(u.Hero.Key);
            if (hs != null) return hs.Skill(m, u);
            switch (u.Hero.Key)
            {
                case "alp":
                    u.ShieldT = 3.0f;
                    if (u.IsPlayer) m.OnSound?.Invoke("shield");
                    break;
                case "asena":
                {
                    Vector3 eye = u.Eye + u.AimDir * 0.6f;
                    m.Fx.Sparks(eye, Star, 24, 11f, 0.08f);
                    m.Fx.Beam(eye, eye + u.AimDir * 12f, Star, 0.35f, 0.30f);
                    foreach (var e in FoesAhead(m, u, 12f, 0.55f))
                    {
                        e.Give("blind", 2.0f);
                        e.Give("reveal", 4.0f);
                    }
                    break;
                }
                case "mergen":
                {
                    var t = Pick(m, u, true, 35f, u.IsPlayer ? 0.22f : 0.40f);
                    if (t == null) return false;
                    t.Give("mark", 6.0f);
                    m.Fx.Beam(u.Eye + u.AimDir * 0.5f, t.Chest, u.Hero.Color, 0.06f, 0.35f);
                    break;
                }
                case "umay":
                {
                    var a = Pick(m, u, false, 18f, 0.5f);
                    if (a == null)
                    {
                        float low = 0.98f;
                        foreach (var b in AlliesIn(m, u, u.Pos2, 15f))
                            if (b != u && b.HpFrac < low && m.World.LineOfSight(u.Chest, b.Chest)) { low = b.HpFrac; a = b; }
                    }
                    if (a == null) return false;
                    EndTether(u);
                    u.Give("tether", 5.0f, a);
                    u.Stv["tether_fx"] = m.Fx.Beam(u.Chest, a.Chest, Life, 0.07f, 5.0f);
                    break;
                }
                case "tepegoz":
                    u.Give("ring", 5.0f);
                    m.Fx.Shockwave(u.transform.position, 2.2f, Gold, 0.4f);
                    break;
                case "albasti":
                {
                    var t = Pick(m, u, true, 9.0f, u.IsPlayer ? 0.5f : 0.8f);
                    if (t == null || t.HasStatus("pinned")) return false;
                    u.Give("riding", 2.5f, t);
                    t.Give("pinned", 2.5f, u);
                    u.SetGhost(true, false);
                    m.Fx.Smoke(t.Chest, new Color(0.15f, 0.02f, 0.10f, 0.8f), 1.1f, 10, 1.0f);
                    break;
                }
                case "sulmus":
                    m.Shoot(u, u.AimDir, 20f, 24f, 22f, 0.14f, "astray");
                    break;
                case "erlik":
                {
                    Vector2 at = u.Pos2 + u.Dir2 * 1.2f;
                    float bd = 15f;
                    Hero soul = null;
                    foreach (var e in m.Units)
                        if (!e.Alive && e.Team != u.Team)
                        {
                            Vector2 dp = new Vector2(e.DeathPos.x, e.DeathPos.z);
                            float d = Vector2.Distance(dp, u.Pos2);
                            if (d < bd) { bd = d; at = dp; soul = e.Hero; }
                        }
                    m.Fx.Pillar(GroundAt(at), Tamu, 3.2f, 0.4f, 0.7f);
                    m.AddWolf(u, at, u.Ang, 8.0f, true, soul);
                    break;
                }
            }
            return true;
        }

        static bool DoSkill2(Match m, Unit u)
        {
            var hs = HeroScripts.Get(u.Hero.Key);
            if (hs != null) return hs.Skill2(m, u);
            switch (u.Hero.Key)
            {
                case "alp":
                    StartDash(m, u, "leap", u.Dir2, 14f, 0.9f, 0f);
                    u.DashJump = true;
                    m.Fx.Dirt(u.transform.position, 1.0f);
                    break;
                case "asena":
                    StartDash(m, u, "wolf", u.Dir2, 20f, 0.26f, 45f);
                    u.Invuln = Mathf.Max(u.Invuln, 0.2f);
                    break;
                case "mergen":
                {
                    Vector2 d = u.Vel2.magnitude > 0.5f ? u.Vel2.normalized : u.Dir2;
                    StartDash(m, u, "horse", d, u.Kit.Speed * 2.9f, 0.8f, 0f);
                    m.Fx.Smoke(u.transform.position + new Vector3(0f, 0.3f, 0f), new Color(0.75f, 0.68f, 0.55f, 0.7f), 0.8f, 8, 0.9f);
                    break;
                }
                case "umay":
                    m.Shoot(u, (u.AimDir + new Vector3(0f, 0.18f, 0f)).normalized, 0f, 16f, 24f, 0.15f, "ember");
                    break;
                case "tepegoz":
                {
                    var t = Pick(m, u, true, 3.8f, 0.9f);
                    if (t == null) return false;
                    t.Give("swallowed", SwallowTime, u);
                    t.SetGhost(true, false);
                    t.Dashing = false;
                    m.Fx.Sparks(t.Chest, new Color(0.6f, 0.1f, 0.08f), 18, 5f);
                    m.OnSound?.Invoke("strike");
                    m.OnFeed?.Invoke(Loc.Tf("feed_swallowed", u.Hero.Name, t.Hero.Name), u.Team);
                    break;
                }
                case "albasti":
                {
                    var shapes = new List<Hero>();
                    foreach (var e in m.Units)
                        if (e.Team != u.Team && e.Hero.Key != u.Hero.Key) shapes.Add(e.Hero);
                    if (shapes.Count == 0) return false;
                    u.Give("disguise", 6.0f);
                    u.Give("haste", 6.0f, 0.2f);
                    u.SetDisguise(shapes[Random.Range(0, shapes.Count)]);
                    m.Fx.Smoke(u.Chest, new Color(0.15f, 0.04f, 0.08f, 0.85f), 1.0f, 12, 0.9f);
                    break;
                }
                case "sulmus":
                {
                    Vector2 d = u.Vel2.magnitude > 0.5f ? u.Vel2.normalized : u.Dir2;
                    StartDash(m, u, "under", d, u.Kit.Speed * 2.0f, 1.5f, 0f);
                    u.Give("under", 1.5f);
                    u.SetGhost(true, true);
                    m.Fx.Dirt(u.transform.position, 0.9f);
                    break;
                }
                case "erlik":
                {
                    var a = Pick(m, u, false, 15f, 0.4f) ?? u;
                    a.Give("hidden", 3.0f, u);
                    a.SetGhost(true, true);
                    a.Dashing = false;
                    m.Fx.Dirt(a.transform.position, 1.0f);
                    m.Fx.Pillar(a.transform.position, Color.Lerp(Earth, Copper, 0.4f), 2.0f, 0.45f, 0.55f);
                    break;
                }
            }
            return true;
        }

        public static void StartDash(Match m, Unit u, string kind, Vector2 dir, float speed, float t, float dmg)
        {
            u.Dashing = true;
            if (u.IsPlayer) m.OnSound?.Invoke("dash");
            u.DashKind = kind;
            u.DashT = t;
            u.DashVel = dir.normalized * speed;
            u.DashDmg = dmg;
            u.DashHit.Clear();
            u.DashDrop = 0f;
        }

        public static void DashTick(Match m, Unit u, float dt, UnitCmd c)
        {
            string kind = u.DashKind;
            if (kind == "horse" || kind == "under")
            {
                Vector2 d = c.Move.magnitude > 0.2f ? c.Move : u.Dir2;
                u.DashVel = d.normalized * u.DashVel.magnitude;
            }
            if (kind == "wolf")
            {
                u.DashDrop -= dt;
                if (u.DashDrop <= 0f)
                {
                    u.DashDrop = 0.08f;
                    m.AddZone("trail", u, u.Pos2, 1.4f, 5.0f, m.Fx.ZoneVisual(u.Pos2, 0.6f, Star, 5.0f));
                }
            }
            if (u.DashDmg > 0f)
            {
                foreach (var e in m.Units)
                {
                    if (!e.Alive || e.Team == u.Team || u.DashHit.Contains(e) || e.Untouchable) continue;
                    if (Vector2.Distance(e.Pos2, u.Pos2) < u.R + e.R + 0.35f)
                    {
                        u.DashHit.Add(e);
                        m.Damage(u, e, u.DashDmg, u.Pos2 - u.DashVel);
                        if (kind == "lunge")
                        {
                            m.Heal(u, u, u.DashDmg);
                            m.Fx.Beam(e.Chest, u.Chest, new Color(0.9f, 0.2f, 0.25f), 0.05f, 0.3f);
                        }
                    }
                }
            }
            if (kind == "leap" && u.DashT < 0.7f && u.IsOnFloor) u.DashT = 0f;
        }

        public static void DashEnd(Match m, Unit u)
        {
            if (u.DashKind == "leap")
            {
                m.Fx.Dirt(u.transform.position, 1.4f);
                m.Fx.Shockwave(u.transform.position, 3.0f, Gold, 0.45f, 0.18f);
                foreach (var e in FoesIn(m, u, u.Pos2, 2.8f))
                {
                    m.Damage(u, e, 40f, u.Pos2);
                    e.Stun = Mathf.Max(e.Stun, 0.8f);
                }
                m.ShakeNear(u, 0.4f, 8f);
                if (u.IsPlayer) m.OnSound?.Invoke("boom");
            }
            else if (u.DashKind == "under")
            {
                m.Fx.Dirt(u.transform.position, 0.9f);
            }
            u.DashKind = "";
        }

        public static void Ult(Match m, Unit u)
        {
            var hs = HeroScripts.Get(u.Hero.Key);
            if (hs != null) { hs.Ult(m, u); return; }
            switch (u.Hero.Key)
            {
                case "alp":
                    u.Give("lament_src", 8.0f);
                    foreach (var a in AlliesIn(m, u, u.Pos2, 12f))
                    {
                        a.Give("lament", 8.0f);
                        a.Over = Mathf.Max(a.Over, 75f);
                    }
                    m.Fx.Shockwave(u.transform.position, 12f, Gold, 0.8f, 0.1f);
                    break;
                case "asena":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = u.Ang + (i - 1) * 0.7f;
                        m.AddWolf(u, u.Pos2 + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.6f, a, 7.0f, false, null);
                    }
                    foreach (var a in AlliesIn(m, u, u.Pos2, 15f))
                    {
                        a.Give("haste", 8.0f, 0.3f);
                        a.Give("sight", 8.0f);
                    }
                    m.Fx.Shockwave(u.transform.position, 6.0f, Star, 0.6f);
                    break;
                case "mergen":
                    m.Shoot(u, u.AimDir, 170f, 28f, 54f, 0.26f, "tengri", true, true);
                    break;
                case "umay":
                    foreach (var a in m.Units)
                    {
                        if (a.Team != u.Team) continue;
                        if (!a.Alive && Vector2.Distance(new Vector2(a.DeathPos.x, a.DeathPos.z), u.Pos2) < 15f)
                            m.Revive(a, u);
                        else if (a.Alive && Vector2.Distance(a.Pos2, u.Pos2) < 6.0f)
                        {
                            a.Hp = a.MaxHp;
                            a.Invuln = Mathf.Max(a.Invuln, 2.0f);
                            m.Fx.Pillar(a.transform.position, Life, 3.0f, 0.4f, 0.8f);
                        }
                    }
                    m.Fx.Shockwave(u.transform.position, 6.0f, Life, 0.8f);
                    break;
                case "tepegoz":
                    m.World.Dig(u.Pos2.x, u.Pos2.y, Match.SlamCrater);
                    m.Fx.Dirt(u.transform.position, Match.SlamCrater);
                    m.Fx.Shockwave(u.transform.position, 2.6f * M, Color.Lerp(Earth, Color.white, 0.4f), 0.6f, 0.14f);
                    m.OnSound?.Invoke("boom");
                    foreach (var e in FoesIn(m, u, u.Pos2, 2.5f * M))
                    {
                        Vector2 d = (e.Pos2 - u.Pos2).normalized;
                        e.Stun = 1.6f;
                        e.Velocity.y = 6f;
                        e.Place(Steppe.ClampToField(e.Pos2 + d * (0.8f * M), e.R));
                        m.Damage(u, e, 70f, u.Pos2);
                    }
                    m.ShakeNear(u, 0.7f, 7f * M);
                    break;
                case "albasti":
                    foreach (var e in FoesIn(m, u, u.Pos2, 16f))
                        e.Give("nightmare", 6.0f);
                    m.Fx.Shockwave(u.transform.position, 16f, Night, 0.9f, 0.08f);
                    m.Fx.Smoke(u.Chest, new Color(0.08f, 0f, 0.06f, 0.9f), 2.5f, 18, 1.8f);
                    break;
                case "sulmus":
                {
                    Vector2 at = u.Pos2 + u.Dir2 * 20f;
                    if (u.Ai != null && u.Ai.Tgt != null && u.Ai.Tgt.Alive) at = u.Ai.Tgt.Pos2;
                    else if (m.World.RayWorld(u.Eye, u.Eye + u.AimDir * 45f, out var hit))
                        at = new Vector2(hit.point.x, hit.point.z);
                    at = Steppe.ClampToField(at, 1.0f);
                    var comet = Prim.Make(PrimitiveType.Sphere, m.Root, GroundAt(at) + new Vector3(-8f, 30f, 0f), Vector3.one * 1.1f, Curse, shadows: false);
                    m.Fx.RingAt(at, 4.5f, 4.5f, 1.2f, Curse, 0.16f);
                    m.AddZone("comet", u, at, 4.5f, 1.2f, comet);
                    break;
                }
                case "erlik":
                    m.AddZone("dome", u, u.Pos2, 6.5f, 8.0f, m.Fx.ZoneVisual(u.Pos2, 6.5f, Copper, 8.0f, true));
                    break;
            }
        }

        public static void Impact(Match m, Unit src, string kind, Vector3 at, Unit hitUnit)
        {
            HeroScripts.Get(src.Hero.Key)?.Impact(m, src, kind, at, hitUnit);
            switch (kind)
            {
                case "snare":
                {
                    int mine = 0, first = -1;
                    for (int i = 0; i < m.Zones.Count; i++)
                        if (m.Zones[i].Kind == "snare" && m.Zones[i].Src == src) { if (first < 0) first = i; mine++; }
                    if (mine >= 2 && first >= 0) m.Zones[first].Life = 0f;
                    Vector2 p = new Vector2(at.x, at.z);
                    var node = Prim.Make(PrimitiveType.Cylinder, m.Root, GroundAt(p, 0.04f), new Vector3(0.9f, 0.04f, 0.9f), new Color(0.32f, 0.24f, 0.16f), shadows: false);
                    m.AddZone("snare", src, p, 1.3f, 20f, node);
                    break;
                }
                case "ember":
                {
                    Vector2 p = new Vector2(at.x, at.z);
                    if (src.IsPlayer) m.OnSound?.Invoke("fire");
                    m.AddZone("ember", src, p, 3.0f, 4.0f, m.Fx.ZoneVisual(p, 3.0f, new Color(1.0f, 0.45f, 0.12f), 4.0f));
                    break;
                }
                case "tamu":
                    m.Fx.Sparks(at, Tamu, 10, 4f);
                    foreach (var a in AlliesIn(m, src, new Vector2(at.x, at.z), 2.5f))
                        m.Heal(src, a, 12f);
                    break;
                case "astray":
                    if (hitUnit != null) hitUnit.Give("astray", 2.5f);
                    break;
            }
        }

        public static void TickZones(Match m, float dt)
        {
            for (int i = m.Zones.Count - 1; i >= 0; i--)
            {
                var z = m.Zones[i];
                z.Life -= dt;
                z.Tick -= dt;
                bool pulse = z.Tick <= 0f;
                if (pulse) z.Tick = 0.5f;

                switch (z.Kind)
                {
                    case "ember":
                        foreach (var e in FoesIn(m, z.Src, z.Pos, z.R))
                        {
                            e.Give("noheal", 0.6f);
                            if (pulse) m.Damage(z.Src, e, 6.0f, z.Pos, false, true);
                        }
                        break;
                    case "dome":
                        if (pulse) foreach (var a in AlliesIn(m, z.Src, z.Pos, z.R)) m.Heal(z.Src, a, 15f);
                        foreach (var e in FoesIn(m, z.Src, z.Pos, z.R))
                        {
                            e.Give("slow", 0.3f, 0.45f);
                            if (pulse) m.Damage(z.Src, e, 5.0f, z.Pos, false, true);
                        }
                        break;
                    case "trail":
                        foreach (var a in AlliesIn(m, z.Src, z.Pos, z.R))
                            a.Give("haste", 1.2f, 0.35f);
                        break;
                    case "snare":
                        foreach (var e in FoesIn(m, z.Src, z.Pos, z.R))
                            if (e.IsOnFloor)
                            {
                                e.Give("root", 1.5f);
                                e.Dashing = false;
                                m.Fx.Sparks(e.transform.position + new Vector3(0f, 0.3f, 0f), Color.white, 10, 4f);
                                z.Life = 0f;
                                if (e.IsPlayer) m.OnSound?.Invoke("hurt");
                                break;
                            }
                        break;
                    case "comet":
                        if (z.Node != null)
                        {
                            float k = Mathf.Clamp01(1f - z.Life / 1.2f);
                            Vector3 g = GroundAt(z.Pos);
                            z.Node.transform.position = Vector3.Lerp(g + new Vector3(-8f, 30f, 0f), g, k * k);
                        }
                        if (z.Life <= 0f) CometLands(m, z);
                        break;
                }

                if (z.Life <= 0f)
                {
                    if (z.Node != null) Object.Destroy(z.Node);
                    m.Zones.RemoveAt(i);
                }
            }
        }

        static void CometLands(Match m, MatchZone z)
        {
            m.World.Dig(z.Pos.x, z.Pos.y, 3.0f);
            Vector3 at = GroundAt(z.Pos, 0.3f);
            m.Fx.Dirt(at, 3.0f);
            m.Fx.Sparks(at, Curse, 36, 12f, 0.14f);
            m.Fx.Shockwave(at, 6.0f, Curse, 0.6f, 0.14f);
            m.OnSound?.Invoke("boom");
            foreach (var e in FoesIn(m, z.Src, z.Pos, z.R))
            {
                float d = Vector2.Distance(e.Pos2, z.Pos);
                m.Damage(z.Src, e, 130f * (1f - 0.6f * d / z.R), z.Pos);
                e.Velocity.y = 5f;
            }
            m.ShakeAt(z.Pos, 0.8f, 22f);
        }

        static readonly List<string> EndedBuf = new List<string>(8);
        static readonly List<string> KeysBuf = new List<string>(8);

        public static void TickUnit(Match m, Unit u, float dt)
        {
            EndedBuf.Clear();
            KeysBuf.Clear();
            foreach (var k in u.St.Keys) KeysBuf.Add(k);
            for (int i = 0; i < KeysBuf.Count; i++)
            {
                string k = KeysBuf[i];
                float left = u.St[k] - dt;
                u.St[k] = left;
                if (left <= 0f) EndedBuf.Add(k);
            }
            for (int i = 0; i < EndedBuf.Count; i++)
            {
                string s = EndedBuf[i];
                u.St.Remove(s);
                OnStatusEnd(m, u, s);
                u.Stv.Remove(s);
            }

            if (!u.Alive) return;
            u.DotT -= dt;
            bool pulse = u.DotT <= 0f;
            if (pulse) u.DotT = 0.5f;

            if (u.HasStatus("swallowed"))
            {
                var g = u.ValUnit("swallowed");
                if (g != null && g.Alive)
                {
                    u.transform.position = g.transform.position + new Vector3(0f, 0.6f, 0f);
                    u.Velocity = Vector3.zero;
                    g.Belly = 1.0f;
                    if (pulse) m.Damage(g, u, 15f, g.Pos2, false, false, true);
                }
            }
            if (u.HasStatus("riding"))
            {
                var t = u.ValUnit("riding");
                if (t == null || !t.Alive || t.Untouchable) u.St["riding"] = 0f;
                else
                {
                    Vector2 f = t.Dir2;
                    u.transform.position = t.transform.position + new Vector3(f.x * 0.75f, 0.35f, f.y * 0.75f);
                    u.Velocity = Vector3.zero;
                    u.Ang = t.Ang + Mathf.PI;
                    u.Pitch = -0.25f;
                    if (pulse) m.Damage(u, t, 12.5f, u.Pos2);
                }
            }
            if (u.HasStatus("hidden") && pulse)
            {
                var by = u.ValUnit("hidden") ?? u;
                m.Heal(by, u, 10f);
            }
            if (u.HasStatus("burn") && pulse)
            {
                var b = u.ValUnit("burn");
                if (b != null) m.Damage(b, u, 2.5f, b.Pos2, false, true);
            }
            if (u.HasStatus("tether"))
            {
                var a = u.ValUnit("tether");
                if (a == null || !a.Alive || Vector2.Distance(a.Pos2, u.Pos2) > 18f) u.St["tether"] = 0f;
                else
                {
                    if (u.Stv.TryGetValue("tether_fx", out var bmv)) m.Fx.PlaceBeam(bmv as GameObject, u.Chest, a.Chest);
                    if (pulse) m.Heal(u, a, 12.5f);
                    if (Vector2.Distance(a.Pos2, u.Pos2) > 5.0f) a.Give("pulled", 0.1f, u.Pos2);
                }
            }
        }

        static void OnStatusEnd(Match m, Unit u, string s)
        {
            switch (s)
            {
                case "swallowed":
                {
                    u.SetGhost(false);
                    if (u.Stv.TryGetValue("swallowed", out var gv) && gv is Unit g && g != null && u.Alive)
                    {
                        Vector2 p = Steppe.ClampToField(g.Pos2 + g.Dir2 * 2.2f, u.R);
                        u.Place(p);
                        u.Velocity = new Vector3(g.Dir2.x * 6f, 4f, g.Dir2.y * 6f);
                        u.Stun = Mathf.Max(u.Stun, 0.4f);
                        m.Fx.Sparks(u.Chest, new Color(0.55f, 0.12f, 0.08f), 18, 6f);
                    }
                    break;
                }
                case "riding":
                    u.SetGhost(false);
                    u.Velocity = new Vector3(-u.Dir2.x * 4f, 5f, -u.Dir2.y * 4f);
                    if (u.Stv.TryGetValue("riding", out var tv) && tv is Unit t && t != null)
                    {
                        t.St.Remove("pinned");
                        t.Stv.Remove("pinned");
                    }
                    break;
                case "disguise":
                    u.ClearDisguise();
                    if (u.Alive) m.Fx.Smoke(u.Chest, new Color(0.15f, 0.04f, 0.08f, 0.85f), 1.0f, 10, 0.9f);
                    break;
                case "hidden":
                case "under":
                    u.SetGhost(false);
                    if (u.Alive) m.Fx.Dirt(u.transform.position, 0.8f);
                    break;
                case "tether":
                    EndTether(u);
                    break;
            }
        }

        static void EndTether(Unit u)
        {
            if (u.Stv.TryGetValue("tether_fx", out var bmv) && bmv is GameObject go && go != null)
                Object.Destroy(go);
            u.Stv.Remove("tether_fx");
        }

        public static void RevealDisguise(Match m, Unit u)
        {
            if (!u.HasStatus("disguise")) return;
            u.St.Remove("disguise");
            OnStatusEnd(m, u, "disguise");
            u.Stv.Remove("disguise");
        }

        public static void ClearAll(Match m, Unit u)
        {
            var keys = new List<string>(u.St.Keys);
            foreach (var s in keys) OnStatusEnd(m, u, s);
            u.St.Clear();
            u.Stv.Clear();
            u.SetGhost(false);
            u.ClearDisguise();
            u.Dashing = false;
            u.DashKind = "";
        }
    }
}
