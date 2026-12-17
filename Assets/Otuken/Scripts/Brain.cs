using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Bot behaviour: picks visible foes (wounded first), keeps preferred range, strafes, seeks healing kits or camp
    /// when hurt, shadows wounded allies as healer, follows SteppeNav A* paths, and uses all six hero abilities.
    /// Ported from scripts/brain.gd.
    /// </summary>
    public static class Brain
    {
        const float M = HeroDb.M;
        const float Sight = 7.6f * M;
        static readonly float[] Pref = { 0.26f * M, 0.20f * M, 3.60f * M, 2.90f * M };

        public static UnitCmd Think(Match m, Unit u, float dt)
        {
            var A = u.Ai;
            int k = (int)u.Kit.Id;
            A.Think -= dt;
            A.StrafeT -= dt;
            A.OffT -= dt;
            if (A.StrafeT <= 0f) { A.Strafe = -A.Strafe; A.StrafeT = Random.Range(0.7f, 1.8f); }
            if (A.OffT <= 0f) { A.OffT = Random.Range(3.0f, 6.0f); A.Off = new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(-0.9f, 0.9f)) * M; }

            bool fresh = A.Think <= 0f;
            if (fresh)
            {
                A.Think = Random.Range(0.18f, 0.30f);
                Unit best = null;
                float bs = float.PositiveInfinity;
                float sight = u.HasStatus("blind") ? 0f : (u.HasStatus("nightmare") ? 6.0f : Sight);
                float campSafe2 = (m.Mode == "ffa" ? 0f : 1f) * (2.0f * M) * (2.0f * M);

                foreach (var e in m.Units)
                {
                    if (!e.Alive || e.Team == u.Team || e.Untouchable || e.HasStatus("disguise")) continue;
                    if ((e.Pos2 - e.Home).sqrMagnitude < campSafe2) continue;
                    float d = Vector2.Distance(u.Pos2, e.Pos2);
                    if (d > sight) continue;
                    float s = d - (e.HpFrac < 0.4f ? 1.2f * M : 0f);
                    if (s < bs && m.World.LineOfSight(u.Chest, e.Chest)) { bs = s; best = e; }
                }
                if (best != A.Tgt) { A.Tgt = best; A.Seen = 0f; }

                if (u.Kit.Id == KitId.Healer)
                {
                    Unit w = null;
                    float wr = 2.0f;
                    foreach (var a in m.Units)
                    {
                        if (!a.Alive || a.Team != u.Team || a == u) continue;
                        float rr = a.HpFrac - (a.IsPlayer ? 0.08f : 0f);
                        if (Vector2.Distance(u.Pos2, a.Pos2) < 11.0f * M && rr < wr) { wr = rr; w = a; }
                    }
                    A.Ward = w;
                }
            }

            Unit t = (A.Tgt != null && A.Tgt.Alive && !A.Tgt.Untouchable && !A.Tgt.HasStatus("disguise") && !u.HasStatus("blind")) ? A.Tgt : null;
            if (t != null) A.Seen += dt;

            float hpR = u.HpFrac;
            float dist = t != null ? Vector2.Distance(u.Pos2, t.Pos2) : 0f;
            Unit ward = (A.Ward != null && A.Ward.Alive) ? A.Ward : null;
            Vector2 mv = Vector2.zero;
            Vector2 goal = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            float pref = Pref[k];

            Vector2 kit = (m.Kits != null && hpR < 0.5f) ? m.Kits.Nearest(u.Pos2) : new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            if (!float.IsInfinity(kit.x) && (Vector2.Distance(u.Pos2, kit) < 9.0f || (hpR < 0.28f && Vector2.Distance(u.Pos2, kit) < Vector2.Distance(u.Pos2, u.Home))))
            {
                goal = kit;
            }
            else if (hpR < 0.28f && u.Kit.Id != KitId.Tank && m.Mode != "ffa" && Vector2.Distance(u.Pos2, u.Home) > 2.0f * M)
            {
                goal = u.Home;
            }
            else if (t != null)
            {
                Vector2 dir = (t.Pos2 - u.Pos2) / Mathf.Max(dist, 0.001f);
                if (dist > pref + 0.5f * M) mv = dist > 4.0f ? NavDir(m, u, t.Pos2, dt) : dir;
                else if (dist < pref - 0.7f * M) mv = -dir;
                float sw = (u.Kit.Id == KitId.Tank || u.Kit.Id == KitId.Wolf) ? 0.35f : 0.80f;
                mv += new Vector2(-dir.y, dir.x) * (A.Strafe * sw);
                if (u.Kit.Id == KitId.Healer && ward != null && Vector2.Distance(u.Pos2, ward.Pos2) > 1.8f * M)
                    mv = mv * 0.4f + NavDir(m, u, ward.Pos2, dt);
            }
            else if (u.Kit.Id == KitId.Healer && ward != null && Vector2.Distance(u.Pos2, ward.Pos2) > 1.6f * M && ward.HpFrac < 0.95f)
            {
                goal = ward.Pos2;
            }
            else
            {
                goal = m.GoalFor(u, A.Off);
            }

            if (!float.IsInfinity(goal.x) && Vector2.Distance(u.Pos2, goal) > 0.24f * M)
                mv = NavDir(m, u, goal, dt);

            A.Chk -= dt;
            if (A.Chk <= 0f)
            {
                A.Chk = 0.5f;
                if (Vector2.Distance(u.Pos2, A.Last) < 0.14f * M && mv.magnitude > 0.5f && t == null)
                {
                    A.UnT = 0.7f;
                    A.UnA = Random.value * Util.Tau;
                    A.Path.Clear();
                }
                A.Last = u.Pos2;
            }
            if (A.UnT > 0f)
            {
                A.UnT -= dt;
                mv = new Vector2(Mathf.Cos(A.UnA), Mathf.Sin(A.UnA));
            }
            if (mv.sqrMagnitude > 1f) mv.Normalize();

            var cmd = new UnitCmd { Move = mv };
            if (t != null)
            {
                Vector3 aim = t.Chest;
                if (!u.Kit.Melee && u.Kit.ProjSpeed > 0.1f)
                {
                    Vector2 lead = t.Vel2 * (dist / u.Kit.ProjSpeed * 0.85f);
                    aim += new Vector3(lead.x, 0f, lead.y);
                }
                Vector3 to = aim - u.Eye;
                A.Jit += (Random.Range(-1f, 1f) * u.Jitter - A.Jit) * Mathf.Min(1f, dt * 4f);
                u.Ang = Mathf.Atan2(to.z, to.x) + A.Jit;
                u.Pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) + A.Jit * 0.4f;
                float rng = u.Kit.Melee ? (u.Kit.Range + u.R + t.R * 0.6f) : u.Kit.Range * 0.92f;
                cmd.Fire = A.Seen > u.React && dist < rng;
            }
            else if (mv.sqrMagnitude > 0.0001f)
            {
                u.Ang = Util.Turn(u.Ang, Mathf.Atan2(mv.y, mv.x), dt * 8f);
                u.Pitch = Mathf.MoveTowards(u.Pitch, 0f, dt);
            }

            if (fresh || !A.AbilReady)
            {
                ChooseAbilities(m, u, t, dist, hpR);
                A.AbilReady = true;
            }
            cmd.Alt = A.WantAlt && u.AltT <= 0f;
            cmd.Skill = A.WantSkill && u.SkillT <= 0f;
            cmd.Skill2 = A.WantSkill2 && u.Skill2T <= 0f;
            cmd.Ult = A.WantUlt && u.Ult >= 100f;
            return cmd;
        }

        static void ChooseAbilities(Match m, Unit u, Unit t, float dist, float hpR)
        {
            var A = u.Ai;
            bool ready = t != null && A.Seen > u.React;
            int hurtAllies = m.CountNear(u, 15f, false, 0.5f);
            int foesNear = m.CountNear(u, 6f, true);
            A.WantAlt = A.WantSkill = A.WantSkill2 = A.WantUlt = false;
            var hs = HeroScripts.Get(u.Hero.Key);
            if (hs != null) { hs.Bot(m, u, A, t, dist, hpR, ready); return; }

            switch (u.Hero.Key)
            {
                case "alp":
                    A.WantAlt = ready && dist > 4f && dist < 16f;
                    A.WantSkill = t != null && dist < 3.2f * M && hpR < 0.85f;
                    A.WantSkill2 = ready && dist > 5f && dist < 10f;
                    A.WantUlt = foesNear >= 1 && m.CountNear(u, 12f, false) >= 2;
                    break;
                case "asena":
                    A.WantAlt = ready && dist > 3f && dist < 22f;
                    A.WantSkill = ready && dist < 10f;
                    A.WantSkill2 = ready && dist > 1.7f && dist < 4.8f;
                    A.WantUlt = t != null && dist < 4.2f * M;
                    break;
                case "mergen":
                    A.WantAlt = t != null && dist < 6f;
                    A.WantSkill = ready && dist < 30f && !t.HasStatus("mark");
                    A.WantSkill2 = t != null && (hpR < 0.4f || dist < 2.5f);
                    A.WantUlt = ready && A.Seen > u.React + 0.3f;
                    break;
                case "umay":
                    A.WantAlt = hpR < 0.55f || m.CountNear(u, 4.4f, false, 0.6f) > 0;
                    A.WantSkill = hurtAllies > 0;
                    A.WantSkill2 = ready && dist < 12f;
                    int fallen = 0;
                    foreach (var a in m.Units)
                        if (a.Team == u.Team && !a.Alive && Vector2.Distance(new Vector2(a.DeathPos.x, a.DeathPos.z), u.Pos2) < 15f) fallen++;
                    A.WantUlt = fallen >= 1 || m.CountNear(u, 6f, false, 0.5f) >= 2 || hpR < 0.3f;
                    break;
                case "tepegoz":
                    A.WantAlt = ready && dist < 5.5f;
                    A.WantSkill = t != null && hpR < 0.75f && dist < 8f;
                    A.WantSkill2 = t != null && dist < 3.6f;
                    int n = m.CountNear(u, 2.3f * M, true);
                    A.WantUlt = n >= 2 || (n >= 1 && hpR < 0.45f);
                    break;
                case "albasti":
                    A.WantAlt = ready && dist > 1.5f && dist < 4f;
                    A.WantSkill = ready && dist < 8f && t.Kit.Id != KitId.Tank;
                    A.WantSkill2 = t == null || dist > 9f;
                    A.WantUlt = m.CountNear(u, 16f, true) >= 2;
                    break;
                case "sulmus":
                    A.WantAlt = ready && dist < 9f;
                    A.WantSkill = ready && dist < 15f;
                    A.WantSkill2 = t != null && hpR < 0.45f;
                    A.WantUlt = ready && dist < 35f;
                    break;
                case "erlik":
                    A.WantAlt = ready && dist < 2.8f;
                    A.WantSkill = t != null;
                    bool low = false;
                    foreach (var a in m.Units)
                        if (a.Alive && a.Team == u.Team && a.HpFrac < 0.3f && Vector2.Distance(a.Pos2, u.Pos2) < 15f) low = true;
                    A.WantSkill2 = low;
                    A.WantUlt = foesNear >= 2 || hurtAllies >= 2;
                    break;
            }
        }

        static Vector2 NavDir(Match m, Unit u, Vector2 goal, float dt)
        {
            var A = u.Ai;
            A.PathT -= dt;
            bool stale = Vector2.Distance(A.PathGoal, goal) > 1.5f || A.PathT <= 0f || A.PathNavVer != m.World.Nav.Version || A.PathI >= A.Path.Count;
            if (stale)
            {
                m.World.Nav.FindPath(u.Pos2, goal, A.Path);
                A.PathI = 0;
                A.PathGoal = goal;
                A.PathT = 0.6f;
                A.PathNavVer = m.World.Nav.Version;
            }
            while (A.PathI < A.Path.Count && Vector2.Distance(A.Path[A.PathI], u.Pos2) < 0.8f) A.PathI++;
            if (A.PathI < A.Path.Count)
            {
                Vector2 d = A.Path[A.PathI] - u.Pos2;
                if (d.sqrMagnitude > 0.0001f) return d.normalized;
            }
            Vector2 g = goal - u.Pos2;
            return g.sqrMagnitude > 0.0001f ? g.normalized : Vector2.zero;
        }
    }
}
