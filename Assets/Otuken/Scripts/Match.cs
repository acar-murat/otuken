using System;
using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public struct PlayerInput
    {
        public Vector2 Move; // local: x = strafe right, y = forward
        public float Yaw, Pitch;
        public bool HasAngles;
        public bool Jump, Fire, Alt, Skill, Skill2, Ult;
    }

    public sealed class Match
    {
        public const int TeamSize = 5;
        public const float HeadshotMul = 1.5f, EyeMul = 3.0f;
        public const float M = HeroDb.M;
        public const float MatchTime = 360f;
        public const float CaptureBase = 16f, CapturePerUnit = 6f, ScoreRate = 1.4f;
        public const float SlamCrater = 3.0f, TrenchCrater = 1.1f, TrenchStep = 2.2f;
        const int BrainEvery = 3;

        sealed class Proj
        {
            public Vector3 Pos, Vel;
            public float Speed, Grav, Dmg, R, MaxRange, Dist, TrenchNext;
            public int Team;
            public Unit Src;
            public string Kind;
            public bool Pierce, Ghost;
            public Color Col;
            public readonly HashSet<Unit> Hit = new HashSet<Unit>();
            public Transform Node;
        }

        sealed class SpiritWolf
        {
            public Vector2 P;
            public float Ang, Life, Bite;
            public int Team;
            public bool Shade;
            public Unit Owner;
            public Transform Node;
            public GlbAnimator Anim;
        }

        public Transform Root { get; private set; }
        public World World { get; private set; }
        public Fx Fx { get; private set; }
        public HealthKits Kits { get; private set; }
        public readonly List<Unit> Units = new List<Unit>();
        public Unit Player { get; private set; }

        public bool Demo, Practice, Over, Replica;
        public int Winner = -1;
        public float Time, Prog;
        public int OwnerTeam = -1;
        public readonly float[] Score = { 0f, 0f };
        public readonly int[] OnPoint = { 0, 0 };
        public readonly List<MatchZone> Zones = new List<MatchZone>();
        public readonly Dictionary<string, int> Uses = new Dictionary<string, int>();
        public readonly Dictionary<int, PlayerInput> RemoteInputs = new Dictionary<int, PlayerInput>();

        public string Mode = "control";
        public IModeRules Rules;
        public Hero NextHero;
        public bool HeroChanged;

        // Admin / Test menu switches (#59)
        public bool CheatGod, CheatCd, CheatUlt;
        public static int AdminAllies = -1, AdminFoes = -1;

        // Signals / callbacks
        public Action<Vector2, float> OnHurtFrom;
        public Action<string, int> OnFeed;
        public Action<string, string> OnAssist;
        public Action<string, int, string, int, bool, bool, string, string> OnKillFeed;
        public Action<string, string> OnBanner;
        public Action<int> OnEnded;
        public Action<string> OnSound;
        public Action<Unit, string> OnLine;
        public Action<float> OnShake;
        public Action<bool, bool> OnHitConfirm;
        public Action<Unit, float, bool, bool> OnDealt;

        readonly List<Proj> projs = new List<Proj>();
        readonly List<SpiritWolf> wolves = new List<SpiritWolf>();
        readonly Dictionary<Unit, UnitCmd> brainLast = new Dictionary<Unit, UnitCmd>();
        readonly List<Vector2> ffaSpots = new List<Vector2>();
        int tickCount;
        float healSndT = -10f, tickSndT = -1f;

        public void Setup(Transform parent, World world, Fx fx, bool isDemo, Hero playerHero, int difficulty, List<NetPlayerInfo> netRoster = null)
        {
            Root = new GameObject("Match").transform;
            if (parent != null) Root.SetParent(parent, false);
            World = world;
            Fx = fx;
            Demo = isDemo;
            Mode = Maps.Mode;
            difficulty = Mathf.Clamp(difficulty, 0, 2);

            if (netRoster != null && netRoster.Count > 0)
            {
                int slot0 = 0, slot1 = 0;
                foreach (var np in netRoster)
                {
                    var h = HeroDb.Find(np.HeroKey);
                    int slot = np.Team == 0 ? slot0++ : slot1++;
                    var u = SpawnUnit(h, np.Team, np.IsLocal, slot, np.IsBot ? (np.Team == 0 ? HeroDb.AllySkill : HeroDb.Difficulty[difficulty]) : Vector3.zero);
                    u.Peer = np.PeerId;
                    u.PlayerName = np.Name;
                    if (np.IsLocal) Player = u;
                }
            }
            else if (!Demo && Mode == "ffa")
            {
                Player = SpawnUnit(playerHero, 0, true, 0, Vector3.zero);
                var rivals = PickHeroes(ModeFfa.Size - 1, new List<Hero> { playerHero });
                for (int i = 0; i < rivals.Count; i++)
                    SpawnUnit(rivals[i], i + 1, false, 0, HeroDb.Difficulty[difficulty]);
            }
            else if (!Demo)
            {
                Player = SpawnUnit(playerHero, 0, true, 0, Vector3.zero);
                int allyCount = AdminAllies < 0 ? TeamSize - 1 : Mathf.Clamp(AdminAllies, 0, 7);
                int foeCount = AdminFoes < 0 ? TeamSize : Mathf.Clamp(AdminFoes, 1, 8);
                var allies = PickHeroes(allyCount, new List<Hero> { playerHero });
                for (int i = 0; i < allies.Count; i++)
                    SpawnUnit(allies[i], 0, false, i + 1, HeroDb.AllySkill);
                var foes = PickHeroes(foeCount, new List<Hero>());
                for (int i = 0; i < foes.Count; i++)
                    SpawnUnit(foes[i], 1, false, i, HeroDb.Difficulty[difficulty]);
            }
            else
            {
                // Menu background demo: lighter 2v2 (#53)
                for (int t = 0; t < 2; t++)
                {
                    var team = PickHeroes(2, new List<Hero>());
                    for (int i = 0; i < team.Count; i++)
                        SpawnUnit(team[i], t, false, i, HeroDb.Difficulty[1]);
                }
            }

            World.SetPointOwner(-1);
            NameUnits(UnityEngine.Random.Range(0, 10000));

            switch (Mode)
            {
                case "ctf": Rules = new ModeCtf(); break;
                case "escort": Rules = new ModeEscort(); break;
                case "deathmatch": Rules = new ModeDeathmatch(); break;
                case "ffa": Rules = new ModeFfa(); break;
            }
            Rules?.Setup(this);
            Kits = new HealthKits(this);
        }

        static List<Hero> PickHeroes(int count, List<Hero> exclude)
        {
            var pool = new List<Hero>();
            foreach (var h in HeroDb.Heroes)
                if (!exclude.Contains(h)) pool.Add(h);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
            }
            var outList = new List<Hero>(count);
            for (int i = 0; i < count; i++)
            {
                if (pool.Count == 0) pool.AddRange(HeroDb.Heroes);
                outList.Add(pool[i % pool.Count]);
            }
            return outList;
        }

        Unit SpawnUnit(Hero h, int team, bool isPlayer, int slot, Vector3 skill)
        {
            var go = new GameObject(h.Name);
            go.transform.SetParent(Root, false);
            var u = go.AddComponent<Unit>();
            u.Setup(h, team, isPlayer, skill);
            PlaceAtSpawn(u, slot);
            Units.Add(u);
            return u;
        }

        void PlaceAtSpawn(Unit u, int slot)
        {
            if (Mode == "ffa")
            {
                Vector2 p = FfaSpot(u);
                u.Place(p);
                u.Home = p;
                u.Ang = Mathf.Atan2(-p.y, -p.x);
                u.Pitch = 0f;
                return;
            }
            Vector2 s = Steppe.Spawn[Mathf.Clamp(u.Team, 0, 1)];
            u.Home = s;
            float idx = slot < 0 ? UnityEngine.Random.value * TeamSize : slot;
            float a = idx / TeamSize * Mathf.PI - Mathf.PI * 0.5f + Mathf.PI / (2f * TeamSize);
            u.Place(s + new Vector2(Mathf.Cos(a) * 0.8f * M * (u.Team == 0 ? 1f : -1f), Mathf.Sin(a) * 0.8f * M));
            u.Ang = u.Team == 0 ? 0f : Mathf.PI;
            u.Pitch = 0f;
        }

        Vector2 FfaSpot(Unit u)
        {
            if (ffaSpots.Count == 0)
            {
                for (int i = 0; i < 16; i++)
                {
                    bool inner = i >= 12;
                    float a = Util.Tau * (inner ? (i - 12 + 0.5f) : i) / (inner ? 4f : 12f);
                    ffaSpots.Add(new Vector2(Mathf.Cos(a) * Steppe.HX * (inner ? 0.3f : 0.7f), Mathf.Sin(a) * Steppe.HZ * (inner ? 0.35f : 0.68f)));
                }
            }
            Vector2 best = ffaSpots[0];
            float bs = float.NegativeInfinity;
            foreach (var p in ffaSpots)
            {
                float near = float.PositiveInfinity;
                foreach (var e in Units)
                    if (e != u && e.Alive) near = Mathf.Min(near, Vector2.Distance(e.Pos2, p));
                float sc = near + UnityEngine.Random.value * 6f;
                if (sc > bs) { bs = sc; best = p; }
            }
            return best;
        }

        void NameUnits(int seed)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u.IsPlayer && u.Peer <= 0 && !Replica)
                    u.PlayerName = !string.IsNullOrEmpty(Settings.PlayerName) ? Settings.PlayerName : u.Hero.Name;
                else if (string.IsNullOrEmpty(u.PlayerName))
                    u.PlayerName = HeroDb.BotName(i, seed);
            }
        }

        public void AdminKillFoes()
        {
            if (Player == null) return;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u.Alive && u.Team != Player.Team) Kill(u, Player);
            }
        }

        public void Step(float dt, PlayerInput pc, Camera cam)
        {
            if (Replica)
            {
                Time += dt;
                TickVisuals(dt, cam);
                return;
            }

            Time += dt;
            tickCount++;
            for (int i = 0; i < Units.Count; i++)
                UpdateUnit(Units[i], i, dt, pc);

            Abilities.TickZones(this, dt);
            UpdateWolves(dt);
            UpdateProjs(dt);

            if (!Over)
            {
                if (Rules != null) Rules.Update(dt);
                else UpdateControlPoint(dt);
                Kits?.Update(dt);
            }

            TickVisuals(dt, cam);
        }

        public void TickVisuals(float dt, Camera cam)
        {
            World?.TickVisuals(Time);
            Fx?.Tick(dt);
            Kits?.TickVisuals(dt, Time);
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                u.SyncVisuals(Time, dt, cam);
                if (!string.IsNullOrEmpty(u.StepDue)) u.StepDue = "";
            }
            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.Node == null) continue;
                p.Node.position = p.Pos;
                p.Node.gameObject.SetActive(p.Dist > 0.9f);
                if (p.Vel.sqrMagnitude > 0.01f)
                    p.Node.rotation = Quaternion.LookRotation(p.Vel.normalized, Vector3.up);
                if (p.Kind == "axe" && p.Node.childCount > 0)
                    p.Node.GetChild(0).Rotate(Vector3.right, -dt * 900f, Space.Self);
            }
            for (int i = 0; i < wolves.Count; i++)
            {
                var w = wolves[i];
                if (w.Node == null) continue;
                float bob = w.Shade ? 0f : Mathf.Abs(Mathf.Sin(Time * 14f + w.P.x)) * 0.12f;
                w.Node.position = new Vector3(w.P.x, Steppe.Height(w.P.x, w.P.y) + bob, w.P.y);
                w.Node.rotation = Quaternion.Euler(0f, Util.Yaw(w.Ang), 0f);
                w.Anim?.Step(dt);
            }
        }

        void UpdateUnit(Unit u, int unitIndex, float dt, PlayerInput pc)
        {
            if (u == Player)
            {
                if (CheatCd) { u.AltT = 0f; u.SkillT = 0f; u.Skill2T = 0f; }
                if (CheatUlt) u.Ult = 100f;
            }
            if (!u.Alive)
            {
                u.Respawn -= dt;
                if (u.Respawn <= 0f)
                {
                    if (u == Player && NextHero != null && NextHero.Key != u.Hero.Key)
                    {
                        u.ChangeHero(NextHero);
                        HeroChanged = true;
                    }
                    NextHero = null;
                    Respawn(u, -1);
                }
                return;
            }

            u.FireT -= dt; u.AltT -= dt; u.SkillT -= dt; u.Skill2T -= dt;
            u.SinceFire += dt; u.Stun -= dt; u.ShieldT -= dt; u.Invuln -= dt;

            Abilities.TickUnit(this, u, dt);
            if (!u.Alive) return;

            u.Ult = Mathf.Min(100f, u.Ult + dt * 0.9f);
            u.TickPools(dt);

            if (Mode != "ffa" && Vector2.Distance(u.Pos2, Steppe.Spawn[Mathf.Clamp(u.Team, 0, 1)]) < Steppe.SpawnR)
                Heal(null, u, 70f * dt);

            if (u.Kit.Aura > 0f)
            {
                foreach (var a in Units)
                    if (a.Alive && a.Team == u.Team && Vector2.Distance(a.Pos2, u.Pos2) < 1.7f * M)
                        Heal(u, a, u.Kit.Aura * dt * (a == u ? 0.5f : 1f));
            }

            UnitCmd c;
            if (u.IsPlayer && u.Ai == null)
                c = FromPlayer(u, pc);
            else if (u.Peer > 0 && RemoteInputs.TryGetValue(u.Peer, out var rInp))
                c = FromPlayer(u, rInp);
            else if (Practice && !u.IsPlayer)
                c = default;
            else
            {
                int slot = (tickCount + unitIndex) % BrainEvery;
                if (slot == 0 || !brainLast.TryGetValue(u, out var last))
                {
                    c = Brain.Think(this, u, dt * BrainEvery);
                    brainLast[u] = c;
                }
                else
                    c = new UnitCmd { Move = last.Move, Fire = last.Fire };
            }

            if (!u.CanAct || u.HasStatus("under"))
                c.Fire = c.Alt = c.Skill = c.Skill2 = c.Ult = false;
            if (u.Stun > 0f || u.HasStatus("root") || u.HasStatus("hidden"))
            {
                c.Move = Vector2.zero;
                c.Jump = false;
            }
            if (u.HasStatus("astray"))
            {
                c.Move = u.Ai == null ? -c.Move : new Vector2(Mathf.Cos(Time * 1.7f + u.R * 20f), Mathf.Sin(Time * 1.3f + u.R * 20f));
                c.Fire = c.Alt = false;
            }

            if (u.HasStatus("swallowed") || u.HasStatus("riding"))
            {
                // Carried by Abilities.TickUnit
            }
            else if (u.Dashing)
            {
                u.MoveGround(u.DashVel, dt, u.DashJump);
                u.DashJump = false;
                u.DashT -= dt;
                Abilities.DashTick(this, u, dt, c);
                if (u.DashT <= 0f) { u.Dashing = false; Abilities.DashEnd(this, u); }
            }
            else
            {
                Vector2 target = c.Move * SpeedOf(u);
                if (u.HasStatus("pulled") && u.Stv.TryGetValue("pulled", out var pv) && pv is Vector2 pullPos)
                    target += (pullPos - u.Pos2).normalized * 6.0f;
                u.MoveGround(Vector2.Lerp(u.Vel2, target, Mathf.Min(1f, dt * 12f)), dt, c.Jump);
            }

            if (c.Fire) TryFire(u);
            if (c.Alt) TrySlot(u, "alt");
            if (c.Skill) TrySlot(u, "skill");
            if (c.Skill2) TrySlot(u, "skill2");
            if (c.Ult) TryUlt(u);
        }

        public float SpeedOf(Unit u)
        {
            float s = u.Kit.Speed;
            if (Rules != null) s *= Rules.SpeedMul(u);
            if (u.ShieldT > 0f) s *= 0.6f;
            s *= 1f + u.ValFloat("haste", 0f) - u.ValFloat("slow", 0f);
            if (u.HasStatus("pinned")) s *= 0.5f;
            return Mathf.Max(0.3f, s);
        }

        static UnitCmd FromPlayer(Unit u, PlayerInput p)
        {
            if (p.HasAngles) { u.Ang = p.Yaw; u.Pitch = p.Pitch; }
            Vector2 fwd = new Vector2(Mathf.Cos(u.Ang), Mathf.Sin(u.Ang));
            // In Unity left-handed (+X east, +Z north, +Y up), right vector on XZ is (sin(ang), -cos(ang))
            Vector2 right = new Vector2(Mathf.Sin(u.Ang), -Mathf.Cos(u.Ang));
            Vector2 mv = right * p.Move.x + fwd * p.Move.y;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            return new UnitCmd { Move = mv, Jump = p.Jump, Fire = p.Fire, Alt = p.Alt, Skill = p.Skill, Skill2 = p.Skill2, Ult = p.Ult };
        }

        public bool InSpawn(Unit u)
            => u != null && Mode != "ffa" && Vector2.Distance(u.Pos2, Steppe.Spawn[Mathf.Clamp(u.Team, 0, 1)]) < Steppe.SpawnR + 0.8f;

        void TryFire(Unit u)
        {
            if (u.FireT > 0f) return;
            Abilities.RevealDisguise(this, u);
            u.FireT = u.Kit.FireCd;
            u.PlayAttack();

            if (u.Kit.Melee)
            {
                if (u.IsPlayer) OnSound?.Invoke("swing");
                Fx.Swing(u.Pos2, u.Ang, u.Kit.Arc, u.Kit.Range + u.R, 0.14f, u.Hero.Color);
                foreach (var e in Units)
                {
                    if (!e.Alive || e.Team == u.Team || e.Untouchable) continue;
                    Vector2 d = e.Pos2 - u.Pos2;
                    float dist = d.magnitude;
                    if (dist <= u.Kit.Range + u.R + e.R && (dist < u.R + e.R || Util.AngDiff(Mathf.Atan2(d.y, d.x), u.Ang) <= u.Kit.Arc * 0.55f))
                        if (World.LineOfSight(u.Chest, e.Chest))
                            Damage(u, e, u.Kit.Damage, u.Pos2);
                }
            }
            else
            {
                float dmg = u.Kit.Damage;
                float spd = u.Kit.ProjSpeed;
                string kind = "bolt";
                if (u.Hero.Key == "mergen")
                {
                    float draw = Mathf.Clamp01(u.SinceFire / 0.85f);
                    dmg = Mathf.Lerp(30f, 60f, draw);
                    if (u.transform.position.y > Steppe.BaseHeight(0f, 0f) + 1.0f) spd *= 1.2f;
                    kind = "arrow";
                    if (u.IsPlayer) OnSound?.Invoke("bow");
                }
                else if (u.Hero.Key == "umay") { kind = "light"; if (u.IsPlayer) OnSound?.Invoke("orb"); }
                else if (u.Hero.Key == "erlik") { kind = "tamu"; if (u.IsPlayer) OnSound?.Invoke("fire"); }
                else { kind = "curse"; if (u.IsPlayer) OnSound?.Invoke("orb"); }

                Shoot(u, u.AimDir, dmg, spd, u.Kit.Range, u.Kit.ProjRadius, kind);
            }
            u.SinceFire = 0f;
            CountUse(u, "fire");
        }

        void TrySlot(Unit u, string slot)
        {
            float cd = slot == "alt" ? u.AltT : (slot == "skill" ? u.SkillT : u.Skill2T);
            if (cd > 0f) return;
            if (slot != "skill2" || u.Hero.Key != "albasti")
                Abilities.RevealDisguise(this, u);
            if (!Abilities.Use(this, u, slot)) return;

            u.PlayAttack();
            float nextCd = AbilityData.Cooldown(u.Hero.Key, slot);
            if (slot == "alt") u.AltT = nextCd;
            else if (slot == "skill") { u.SkillT = nextCd; OnLine?.Invoke(u, "skill"); if (u.IsPlayer) OnSound?.Invoke("skill"); }
            else { u.Skill2T = nextCd; OnLine?.Invoke(u, "skill2"); if (u.IsPlayer) OnSound?.Invoke("skill"); }
            CountUse(u, slot);
        }

        void TryUlt(Unit u)
        {
            if (u.Ult < 100f) return;
            Abilities.RevealDisguise(this, u);
            u.Ult = 0f;
            u.PlayAttack();
            Abilities.Ult(this, u);
            OnLine?.Invoke(u, "ult");
            OnSound?.Invoke("ult");
            OnFeed?.Invoke(Loc.Tf("feed_ult", u.Hero.Name, AbilityData.NameOf(u.Hero.Key, "ult")), u.Team);
            CountUse(u, "ult");
        }

        void CountUse(Unit u, string slot)
        {
            string k = u.Hero.Key + ":" + slot;
            Uses[k] = Uses.TryGetValue(k, out int v) ? v + 1 : 1;
        }

        public void Shoot(Unit src, Vector3 dir, float dmg, float speed, float maxRange, float radius, string kind, bool pierce = false, bool ghost = false)
        {
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
            float grav = (kind == "axe" || kind == "snare" || kind == "ember") ? 14f : (kind == "stone" ? 6f : 0f);
            Color col = src.Hero.Color;
            if (kind == "tamu") col = Abilities.Tamu;
            else if (kind == "curse" || kind == "astray") col = Abilities.Curse;
            else if (kind == "light") col = Abilities.Life;

            var node = BuildProjVisual(kind, col, radius);
            Vector3 start = src.Eye + dir * 0.45f;
            node.position = start;

            projs.Add(new Proj
            {
                Pos = start, Vel = dir * speed, Speed = speed, Grav = grav,
                Dmg = dmg, R = radius, MaxRange = maxRange, Team = src.Team, Src = src,
                Kind = kind, Pierce = pierce, Ghost = ghost, Col = col, Node = node
            });
        }

        Transform BuildProjVisual(string kind, Color col, float r)
        {
            var holder = new GameObject("Proj_" + kind).transform;
            holder.SetParent(Root, false);
            if (kind == "axe")
            {
                var spin = new GameObject("Spin").transform;
                spin.SetParent(holder, false);
                Prim.Make(PrimitiveType.Cube, spin, Vector3.zero, new Vector3(0.05f, 0.35f, 0.08f), new Color(0.4f, 0.27f, 0.16f), shadows: false);
                Prim.Make(PrimitiveType.Cube, spin, new Vector3(0f, 0.14f, 0.08f), new Vector3(0.04f, 0.14f, 0.20f), new Color(0.75f, 0.77f, 0.80f), shadows: false);
            }
            else if (kind == "arrow" || kind == "tengri")
            {
                float len = kind == "tengri" ? 1.4f : 0.65f;
                Prim.Make(PrimitiveType.Cube, holder, Vector3.zero, new Vector3(0.05f, 0.05f, len), col, shadows: false);
            }
            else
            {
                Prim.Make(PrimitiveType.Sphere, holder, Vector3.zero, Vector3.one * Mathf.Max(0.16f, r * 2.1f), col, shadows: false);
            }
            return holder;
        }

        void UpdateProjs(float dt)
        {
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var p = projs[i];
                if (p.Kind == "tengri")
                {
                    // Gentle homing on Arrow of Tengri
                    Unit seek = null;
                    float bestDot = 0.88f;
                    Vector3 fwd = p.Vel.normalized;
                    foreach (var e in Units)
                    {
                        if (!e.Alive || e.Team == p.Team || p.Hit.Contains(e)) continue;
                        Vector3 to = (e.Chest - p.Pos).normalized;
                        float dot = Vector3.Dot(fwd, to);
                        if (dot > bestDot) { bestDot = dot; seek = e; }
                    }
                    if (seek != null)
                        p.Vel = Vector3.RotateTowards(p.Vel.normalized, (seek.Chest - p.Pos).normalized, dt * 1.4f, 0f) * p.Speed;

                    p.TrenchNext -= p.Speed * dt;
                    if (p.TrenchNext <= 0f)
                    {
                        p.TrenchNext = TrenchStep;
                        float gy = Steppe.Height(p.Pos.x, p.Pos.z);
                        if (p.Pos.y < gy + 3.2f)
                        {
                            World.Dig(p.Pos.x, p.Pos.z, TrenchCrater);
                            Fx.Dirt(new Vector3(p.Pos.x, gy, p.Pos.z), 0.75f);
                        }
                    }
                }

                p.Vel.y -= p.Grav * dt;
                Vector3 next = p.Pos + p.Vel * dt;
                float stepDist = (next - p.Pos).magnitude;
                bool remove = false;

                // World / ground collision
                if (!p.Ghost)
                {
                    if (World.RayWorld(p.Pos, next, out var wHit))
                    {
                        Abilities.Impact(this, p.Src, p.Kind, wHit.point, null);
                        Fx.Sparks(wHit.point, p.Col, 5, 3f, 0.06f);
                        remove = true;
                        next = wHit.point;
                    }
                    else
                    {
                        float gy = Steppe.Height(next.x, next.z);
                        if (next.y <= gy)
                        {
                            Vector3 gp = new Vector3(next.x, gy, next.z);
                            Abilities.Impact(this, p.Src, p.Kind, gp, null);
                            Fx.Sparks(gp, p.Col, 5, 3f, 0.06f);
                            remove = true;
                        }
                    }
                }

                // Unit hits
                if (!remove || p.Pierce)
                {
                    for (int u = 0; u < Units.Count; u++)
                    {
                        var t = Units[u];
                        if (!t.Alive || t == p.Src || p.Hit.Contains(t)) continue;

                        bool ally = t.Team == p.Team;
                        if (ally && p.Kind != "light") continue;
                        if (!ally && t.Untouchable) continue;

                        Vector3 closest = ClosestOnSegment(p.Pos, next, t.Chest);
                        Vector2 d2 = new Vector2(closest.x - t.Pos2.x, closest.z - t.Pos2.y);
                        if (d2.magnitude <= t.R + p.R + 0.12f && closest.y >= t.transform.position.y - 0.1f && closest.y <= t.transform.position.y + 2.15f)
                        {
                            p.Hit.Add(t);
                            if (ally && p.Kind == "light")
                            {
                                Heal(p.Src, t, 20f);
                                Fx.Sparks(closest, Abilities.Life, 6, 3f, 0.06f);
                            }
                            else
                            {
                                bool head = closest.y - t.transform.position.y >= Unit.HeadHeight && !p.Pierce;
                                if (p.Dmg > 0f) Damage(p.Src, t, p.Dmg, new Vector2(p.Pos.x, p.Pos.z), head);
                                if (p.Kind == "tamu") t.Give("burn", 2.5f, p.Src);
                                Abilities.Impact(this, p.Src, p.Kind, closest, t);
                            }
                            if (!p.Pierce) { remove = true; break; }
                        }
                    }
                }

                p.Pos = next;
                p.Dist += stepDist;
                if (p.Dist >= p.MaxRange) remove = true;

                if (remove)
                {
                    if (p.Node != null) UnityEngine.Object.Destroy(p.Node.gameObject);
                    projs.RemoveAt(i);
                }
            }
        }

        static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 1e-6f) return a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
        }

        public void AddZone(string kind, Unit src, Vector2 pos, float r, float life, GameObject node)
        {
            Zones.Add(new MatchZone { Kind = kind, Src = src, Pos = pos, R = r, Life = life, Tick = 0.1f, Node = node });
        }

        public void AddWolf(Unit owner, Vector2 at, float ang, float life, bool shade, Hero soul)
        {
            var holder = new GameObject(shade ? "Shade" : "SpiritWolf").transform;
            holder.SetParent(Root, false);
            GlbAnimator anim = null;
            if (shade && soul != null)
            {
                // #34: Erlik's shade wears the fallen hero's own shape as a translucent ghost
                Unit.BuildHeroVisual(soul, owner.Team, 0.25f, holder, out anim);
                foreach (var r in holder.GetComponentsInChildren<Renderer>())
                    r.sharedMaterial = Prim.Lit(new Color(0.85f, 0.24f, 0.28f, 0.7f));
            }
            else
            {
                Color c = shade ? Abilities.Tamu : Abilities.Star;
                Prim.Make(PrimitiveType.Capsule, holder, new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.55f, 0.42f), c, new Vector3(90f, 0f, 0f), shadows: false);
                Prim.Make(PrimitiveType.Cube, holder, new Vector3(0f, 0.62f, 0.48f), new Vector3(0.28f, 0.26f, 0.36f), c, shadows: false);
            }
            wolves.Add(new SpiritWolf { P = at, Ang = ang, Life = life, Team = owner.Team, Shade = shade, Owner = owner, Node = holder, Anim = anim });
            if (!shade && owner.IsPlayer) OnSound?.Invoke("howl");
        }

        void UpdateWolves(float dt)
        {
            for (int i = wolves.Count - 1; i >= 0; i--)
            {
                var w = wolves[i];
                w.Life -= dt;
                w.Bite -= dt;
                if (w.Life <= 0f)
                {
                    if (w.Node != null) UnityEngine.Object.Destroy(w.Node.gameObject);
                    wolves.RemoveAt(i);
                    continue;
                }
                Unit best = null;
                float bd = 24f;
                foreach (var e in Units)
                {
                    if (!e.Alive || e.Team == w.Team || e.Untouchable) continue;
                    float d = Vector2.Distance(w.P, e.Pos2);
                    if (d < bd) { bd = d; best = e; }
                }
                if (best != null)
                {
                    Vector2 dir = (best.Pos2 - w.P).normalized;
                    w.Ang = Mathf.Atan2(dir.y, dir.x);
                    if (bd > 1.0f) w.P = Steppe.ClampToField(w.P + dir * (dt * (w.Shade ? 5.6f : 7.2f)), 0.4f);
                    if (w.Anim != null) w.Anim.MoveBlend = bd > 1.0f ? 1f : 0f;
                    if (bd < 1.35f && w.Bite <= 0f)
                    {
                        w.Bite = 0.65f;
                        w.Anim?.PlayAttack();
                        if (w.Owner != null) Damage(w.Owner, best, w.Shade ? 22f : 18f, w.P);
                    }
                }
            }
        }

        public int CountNear(Unit u, float radius, bool foes, float hpBelow = 2.0f)
        {
            int n = 0;
            foreach (var a in Units)
            {
                if (!a.Alive || a == u || (a.Team == u.Team) == foes) continue;
                if (Vector2.Distance(a.Pos2, u.Pos2) < radius && a.HpFrac < hpBelow) n++;
            }
            return n;
        }

        public void Heal(Unit src, Unit t, float amt)
        {
            if (t == null || !t.Alive || amt <= 0f || t.HasStatus("noheal")) return;
            float a = Mathf.Min(amt, t.MaxHp - t.Hp);
            if (t.IsPlayer && a >= 15f && Time - healSndT > 1.5f)
            {
                healSndT = Time;
                OnSound?.Invoke("heal");
            }
            t.Hp += a;
            float rest = amt - a;
            float b = Mathf.Min(rest, t.ArmorMax - t.Armor); t.Armor += b; rest -= b;
            float c = Mathf.Min(rest, t.ShieldMax - t.Shield); t.Shield += c;
            float total = a + b + c;
            if (total <= 0f) return;
            if (src != null)
            {
                src.Healed += total;
                src.Ult = Mathf.Min(100f, src.Ult + total / 5f);
            }
        }

        public void Damage(Unit src, Unit t, float amt, Vector2 from, bool headshot = false, bool quiet = false, bool pure = false)
        {
            if (src == null || t == null || !t.Alive || t.Team == src.Team || (CheatGod && t == Player)) return;
            if (src.IsPlayer) t.PlayerHitT = Time;
            if (!pure && t.Untouchable) return;
            if (t.HasStatus("ring") && !headshot && !pure)
            {
                if (!quiet) Fx.Sparks(t.Chest, Abilities.Gold, 6, 4f);
                return;
            }

            amt *= src.DmgMul;
            if (headshot) amt *= t.Hero.Key == "tepegoz" ? EyeMul : HeadshotMul;
            if (src.HasStatus("lament2")) amt *= 1.5f;
            else if (src.HasStatus("lament")) amt *= 1.25f;
            if (src.HasStatus("nightmare")) amt *= 0.7f;
            if (t.HasStatus("mark")) amt *= 1.25f;
            var hsS = HeroScripts.Get(src.Hero.Key);
            if (hsS != null) amt = hsS.DamageDealt(this, src, t, amt);
            var hsT = HeroScripts.Get(t.Hero.Key);
            if (hsT != null) amt = hsT.DamageTaken(this, src, t, amt);
            if (src.Hero.Key == "mergen" && src.transform.position.y - t.transform.position.y > 1.0f) amt *= 1.2f;
            if (src.Hero.Key == "albasti" && src.Team >= 0 && src.Team < t.Guilty.Length && t.Guilty[src.Team] > Time) amt *= 1.3f;

            bool front = Util.AngDiff(Mathf.Atan2(from.y - t.Pos2.y, from.x - t.Pos2.x), t.Ang) < 1.25f;
            if (front && t.Hero.Key == "alp") amt *= 0.75f;
            if (front && t.ShieldT > 0f)
            {
                amt *= 0.15f;
                Fx.RingAt(t.Pos2 + t.Dir2 * (t.R * 1.8f), 0.1f, 0.5f, 0.2f, Ui.Bone, 0.08f);
            }

            float hd = t.Absorb(amt);
            if (t.Hp - hd <= 0f)
            {
                Unit guard = FindSoleSurvivor(t);
                if (guard != null)
                {
                    guard.SavedUsed = true;
                    hd = Mathf.Max(0f, t.Hp - 1f);
                    t.Invuln = Mathf.Max(t.Invuln, 0.5f);
                    Fx.Pillar(t.transform.position, Abilities.Star, 2.5f, 0.4f, 0.8f);
                    OnFeed?.Invoke(Loc.Tf("feed_saved", guard.Hero.Name, t.Hero.Name), t.Team);
                }
            }

            if (src.IsPlayer && !quiet) OnHitConfirm?.Invoke(headshot, t.Hp - hd <= 0f);
            t.Hp -= hd;
            src.Dealt += amt;
            src.Ult = Mathf.Min(100f, src.Ult + amt / 6f);
            if (src.Hero.Key == "sulmus") t.Ult = Mathf.Max(0f, t.Ult - 3f);

            if (!quiet) Fx.Sparks(t.Chest, src.Hero.Color, 6, 4.5f, 0.07f);

            if (src.IsPlayer && amt >= 0.5f)
            {
                OnDealt?.Invoke(t, amt, headshot, t.Hp <= 0f);
                if (Settings.DamageNumbers)
                    Fx.Text(t.transform.position + new Vector3(0f, 2.25f, 0f), Mathf.RoundToInt(amt).ToString(), headshot ? Ui.Gold : Color.white, headshot);
                if (!quiet)
                {
                    OnSound?.Invoke(src.Kit.Melee ? "hit" : "arrowhit");
                    if (Time - tickSndT > 0.07f) { tickSndT = Time; OnSound?.Invoke(headshot ? "headshot" : "tick"); }
                    if (headshot && t.Hp > 0f) Settings.Buzz();
                    t.Flash(headshot ? new Color(1f, 0.85f, 0.35f) : Color.white);
                }
            }

            if (t.IsPlayer && amt >= 0.5f && !quiet)
            {
                OnShake?.Invoke(0.25f);
                OnSound?.Invoke("hurt");
                if (hd >= 0.5f) OnHurtFrom?.Invoke(src.Pos2, hd / Mathf.Max(1f, t.Kit.Hp));
            }

            if (t.Hp <= 0f) Kill(t, src);
        }

        Unit FindSoleSurvivor(Unit t)
        {
            foreach (var a in Units)
                if (a.Alive && a != t && a.Team == t.Team && a.Hero.Key == "asena" && !a.SavedUsed && Vector2.Distance(a.Pos2, t.Pos2) < 12f)
                    return a;
            return null;
        }

        void Kill(Unit t, Unit src)
        {
            t.Deaths++;
            t.Hp = 0f;
            t.DeathPos = t.transform.position;
            t.Respawn = t.IsPlayer ? 5.0f : 6.0f;

            if (t.HasStatus("lament_src"))
            {
                foreach (var a in Units)
                    if (a.Team == t.Team && a.HasStatus("lament")) a.Give("lament2", a.St["lament"]);
            }
            foreach (var v in Units)
                if (v.HasStatus("swallowed") && v.ValUnit("swallowed") == t) v.St["swallowed"] = 0.001f;

            Abilities.ClearAll(this, t);
            t.Dashing = false; t.ShieldT = 0f; t.Stun = 0f;

            Color tc = HeroDb.TeamColor[Mathf.Clamp(t.Team, 0, HeroDb.TeamColor.Length - 1)];
            Fx.Sparks(t.Chest, tc, 18, 6f, 0.1f);
            Fx.Shockwave(t.transform.position, 2.0f, tc, 0.5f);
            t.SetAlive(false);
            OnLine?.Invoke(t, "death");
            if (t.IsPlayer) OnSound?.Invoke("death");

            src.Kills++;
            src.Ult = Mathf.Min(100f, src.Ult + 10f);
            if (t.Team >= 0 && t.Team < src.Guilty.Length) src.Guilty[t.Team] = Time + 12f;

            foreach (var e in Units)
                if (e.Alive && e.Hero.Key == "erlik" && Vector2.Distance(e.Pos2, t.Pos2) < 15f)
                    e.Ult = Mathf.Min(100f, e.Ult + 8f);

            OnKillFeed?.Invoke(src.Hero.Name, src.Team, t.Hero.Name, t.Team, src.IsPlayer, t.IsPlayer, src.DisplayName, t.DisplayName);
            if (!src.IsPlayer && Player != null && t.Team != Player.Team && Time - t.PlayerHitT < 8.0f)
            {
                Player.Assists++;
                OnAssist?.Invoke(t.Hero.Name, t.DisplayName);
            }
            t.PlayerHitT = -99f;
            OnLine?.Invoke(src, "kill");
            if (src.IsPlayer) { OnSound?.Invoke("kill"); Settings.Buzz(); }
        }

        public void Revive(Unit a, Unit by)
        {
            a.SetAlive(true);
            a.Place(new Vector2(a.DeathPos.x, a.DeathPos.z));
            a.Refill();
            a.Hp = a.MaxHp * 0.5f;
            a.Over = 50f;
            a.Invuln = 2.0f;
            a.SavedUsed = false;
            Fx.Pillar(a.transform.position, Abilities.Life, 3.0f, 0.45f, 0.9f);
            if (by != null) OnFeed?.Invoke(Loc.Tf("feed_revived", by.Hero.Name, a.Hero.Name), a.Team);
            if (a.IsPlayer) OnSound?.Invoke("respawn");
        }

        void Respawn(Unit u, int slot)
        {
            u.SetAlive(true);
            u.Refill();
            u.FireT = u.AltT = u.SkillT = u.Skill2T = 0f;
            u.Invuln = 2.0f;
            u.SavedUsed = false;
            PlaceAtSpawn(u, slot);
            OnLine?.Invoke(u, "spawn");
            if (u.IsPlayer) OnSound?.Invoke("respawn");
        }

        public void RespawnAll()
        {
            int s0 = 0, s1 = 0;
            foreach (var u in Units)
            {
                Abilities.ClearAll(this, u);
                Respawn(u, u.Team == 0 ? s0++ : s1++);
            }
        }

        void UpdateControlPoint(float dt)
        {
            OnPoint[0] = OnPoint[1] = 0;
            foreach (var u in Units)
            {
                if (!u.Alive || u.Untouchable || u.Team < 0 || u.Team > 1) continue;
                if (Vector2.Distance(u.Pos2, Steppe.Point) <= Steppe.PointR) OnPoint[u.Team]++;
            }

            bool p0 = OnPoint[0] > 0, p1 = OnPoint[1] > 0;
            if (p0 && !p1 && OwnerTeam != 0)
            {
                Prog += (CaptureBase + CapturePerUnit * OnPoint[0]) * dt;
                if (Prog >= 100f) TakePoint(0);
            }
            else if (p1 && !p0 && OwnerTeam != 1)
            {
                Prog -= (CaptureBase + CapturePerUnit * OnPoint[1]) * dt;
                if (Prog <= -100f) TakePoint(1);
            }
            else if (!p0 && !p1)
                Prog = Mathf.MoveTowards(Prog, 0f, 18f * dt);

            Prog = Mathf.Clamp(Prog, -100f, 100f);

            if (OwnerTeam >= 0 && !(OwnerTeam == 0 && p1) && !(OwnerTeam == 1 && p0))
            {
                Score[OwnerTeam] = Mathf.Min(100f, Score[OwnerTeam] + ScoreRate * dt);
                if (Score[OwnerTeam] >= 100f) { EndMatch(OwnerTeam); return; }
            }

            if (Time >= MatchTime)
            {
                int w = Mathf.Approximately(Score[0], Score[1]) ? OwnerTeam : (Score[0] > Score[1] ? 0 : 1);
                EndMatch(w);
            }
        }

        void TakePoint(int team)
        {
            OwnerTeam = team;
            Prog = 0f;
            World.SetPointOwner(team);
            Fx.RingAt(Steppe.Point, 0.5f, Steppe.PointR * 1.4f, 0.9f, HeroDb.TeamColor[team], 0.22f);
            OnSound?.Invoke("gong");
            OnFeed?.Invoke(Loc.Tf("feed_took", HeroDb.GetTeamName(team)), team);
            if (Player != null)
            {
                if (team == Player.Team) OnBanner?.Invoke(Loc.T("taken_title"), Loc.T("taken_sub"));
                else OnBanner?.Invoke(Loc.T("lost_title"), Loc.T("lost_sub2"));
            }
        }

        public Vector2 GoalFor(Unit u, Vector2 off)
        {
            if (Rules != null) return Rules.GoalFor(u, off);
            return Steppe.Point + off;
        }

        public ModeHudInfo Hud(int viewer)
        {
            if (Rules != null) return Rules.Hud(viewer);
            viewer = Mathf.Clamp(viewer, 0, 1);
            string st;
            Color col = new Color(0.62f, 0.60f, 0.56f);
            if (OnPoint[0] > 0 && OnPoint[1] > 0) { st = Loc.T("contested"); col = Ui.Gold; }
            else if (Mathf.Abs(Prog) >= 1f)
            {
                int claiming = Prog > 0f ? 0 : 1;
                st = Loc.Tf("claiming", Loc.Pct(Mathf.RoundToInt(Mathf.Abs(Prog))));
                col = HeroDb.TeamColor[claiming];
            }
            else if (OwnerTeam < 0) st = Loc.T("unclaimed");
            else if (OwnerTeam == viewer) { st = Loc.T("our_tree"); col = HeroDb.TeamColor[viewer]; }
            else { st = Loc.T("enemy_tree"); col = HeroDb.TeamColor[1 - viewer]; }

            return new ModeHudInfo
            {
                Big0 = Loc.Pct(Mathf.RoundToInt(Score[0])),
                Big1 = Loc.Pct(Mathf.RoundToInt(Score[1])),
                Frac0 = Score[0] / 100f, Frac1 = Score[1] / 100f,
                Status = st, StatusCol = col,
                TimeLeft = Mathf.Max(0f, MatchTime - Time),
            };
        }

        public void CollectMarks(List<WorldMark> outMarks)
        {
            outMarks.Clear();
            if (Rules != null) Rules.CollectMarks(outMarks);
            else
            {
                Color c = OwnerTeam < 0 ? Ui.Gold : HeroDb.TeamColor[OwnerTeam];
                outMarks.Add(new WorldMark { Pos = new Vector3(0f, World.HeightAt(0f, 0f) + 4.4f, 0f), Label = Loc.T("kut_tree"), Col = c });
            }
        }

        public void EndMatch(int winTeam)
        {
            if (Over || Practice) return;
            Over = true;
            Winner = winTeam;
            OnEnded?.Invoke(winTeam);
        }

        public void ShakeNear(Unit src, float amt, float radius) => ShakeAt(src.Pos2, amt, radius);

        public void ShakeAt(Vector2 at, float amt, float radius)
        {
            if (Player == null || !Player.Alive) return;
            float d = Vector2.Distance(Player.Pos2, at);
            if (d < radius) OnShake?.Invoke(amt * (1f - d / radius));
        }

        public void Destroy()
        {
            if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
        }
    }
}
