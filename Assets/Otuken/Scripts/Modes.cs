using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public struct WorldMark
    {
        public Vector3 Pos;
        public string Label;
        public Color Col;
    }

    public struct ModeHudInfo
    {
        public string Big0, Big1;
        public float Frac0, Frac1;
        public string Status;
        public Color StatusCol;
        public float TimeLeft;
        public bool HasRoute;
        public float RouteFrac;
        public float[] RouteCheckpoints;
        public bool RouteContested, RouteMoving;
    }

    public interface IModeRules
    {
        void Setup(Match m);
        void Update(float dt);
        float TimeLeft();
        float SpeedMul(Unit u);
        Vector2 GoalFor(Unit u, Vector2 off);
        ModeHudInfo Hud(int viewerTeam);
        void CollectMarks(List<WorldMark> outMarks);
    }

    /// <summary>Tuğ Kapma (Capture the Flag), best of three rounds, ported from scripts/mode_ctf.gd.</summary>
    public sealed class ModeCtf : IModeRules
    {
        const float RoundTime = 180f, Touch = 1.5f, AutoReturn = 12f, CarrySlow = 0.85f, BreakTime = 4f;
        const int RoundsToWin = 2, MaxRounds = 5;

        sealed class FlagState
        {
            public Vector2 Home, Pos;
            public Unit Carrier;
            public float DroppedT = -1f;
            public Transform Node;
        }

        Match m;
        readonly FlagState[] flags = new FlagState[2];
        public readonly int[] RoundsWon = { 0, 0 };
        public int RoundNo = 1;
        float roundStart, breakUntil = -1f;

        public void Setup(Match match)
        {
            m = match;
            var homes = Maps.GetMap().Flags ?? new[] { new Vector2(-43f, 0f), new Vector2(43f, 0f) };
            for (int t = 0; t < 2; t++)
            {
                var f = new FlagState { Home = homes[t], Pos = homes[t], Node = BuildTug(t) };
                flags[t] = f;
                PlaceFlag(f);
                float hy = m.World.HeightAt(f.Home.x, f.Home.y) + 0.03f;
                Prim.Make(PrimitiveType.Cylinder, m.Root, new Vector3(f.Home.x, hy, f.Home.y),
                    new Vector3((Touch + 0.6f) * 2f, 0.03f, (Touch + 0.6f) * 2f), new Color(HeroDb.TeamColor[t].r, HeroDb.TeamColor[t].g, HeroDb.TeamColor[t].b, 0.4f), shadows: false);
            }
        }

        public float TimeLeft() => Mathf.Max(0f, RoundTime - (m.Time - roundStart));

        public void Update(float dt)
        {
            if (breakUntil > 0f)
            {
                if (m.Time >= breakUntil) { breakUntil = -1f; StartRound(); }
                return;
            }
            for (int t = 0; t < 2; t++)
            {
                var f = flags[t];
                if (f.Carrier != null)
                {
                    if (!f.Carrier.Alive || f.Carrier.HasStatus("hidden") || f.Carrier.HasStatus("swallowed")) Drop(t);
                    else f.Pos = f.Carrier.Pos2;
                }
                else if (f.DroppedT >= 0f && m.Time - f.DroppedT > AutoReturn)
                    ReturnFlag(t, null);
                PlaceFlag(f);
            }

            foreach (var u in m.Units)
            {
                if (!u.Alive || u.HasStatus("hidden") || u.HasStatus("swallowed") || u.HasStatus("disguise") || u.Team > 1)
                    continue;
                var own = flags[u.Team];
                var foe = flags[1 - u.Team];

                if (own.Carrier == null && own.DroppedT >= 0f && Vector2.Distance(u.Pos2, own.Pos) < Touch)
                    ReturnFlag(u.Team, u);

                if (foe.Carrier == null && Vector2.Distance(u.Pos2, foe.Pos) < Touch)
                {
                    foe.Carrier = u;
                    foe.DroppedT = -1f;
                    m.OnFeed?.Invoke(Loc.Tf("feed_seized", u.Hero.Name), u.Team);
                    m.OnSound?.Invoke("gong");
                    if (m.Player != null)
                    {
                        if (u.Team == m.Player.Team) m.OnBanner?.Invoke(Loc.T("tug_seized"), Loc.T("tug_seized_sub"));
                        else m.OnBanner?.Invoke(Loc.T("tug_taken"), Loc.T("tug_taken_sub"));
                    }
                }

                if (foe.Carrier == u && own.Carrier == null && own.DroppedT < 0f && Vector2.Distance(u.Pos2, own.Home) < Touch + 0.6f)
                {
                    RoundWon(u.Team, u);
                    return;
                }
            }
            if (TimeLeft() <= 0f) RoundWon(-1, null);
        }

        public float SpeedMul(Unit u) => (flags[0].Carrier == u || flags[1].Carrier == u) ? CarrySlow : 1f;

        public Vector2 GoalFor(Unit u, Vector2 off)
        {
            int t = Mathf.Clamp(u.Team, 0, 1);
            var own = flags[t];
            var foe = flags[1 - t];
            if (foe.Carrier == u) return own.Home;
            if (own.Carrier != null) return own.Carrier.Pos2;
            if (own.DroppedT >= 0f) return own.Pos;
            if (foe.Carrier != null) return foe.Carrier.Pos2 + off * 0.6f;
            bool raider = off.y > 0f || u.Kit.Speed > 3.5f;
            return raider ? (foe.Pos + off * 0.5f) : (own.Home + off * 0.7f + (t == 0 ? Vector2.right : Vector2.left) * 2.5f);
        }

        public ModeHudInfo Hud(int viewer)
        {
            viewer = Mathf.Clamp(viewer, 0, 1);
            var own = flags[viewer];
            var foe = flags[1 - viewer];
            string st;
            Color col = new Color(0.62f, 0.60f, 0.56f);
            if (breakUntil > 0f) st = Loc.Tf("round_next", RoundNo + 1);
            else if (foe.Carrier != null && own.Carrier != null) { st = Loc.T("tug_both"); col = Ui.Gold; }
            else if (foe.Carrier != null) { st = Loc.T("tug_ours_have"); col = HeroDb.TeamColor[viewer]; }
            else if (own.Carrier != null) { st = Loc.T("tug_they_have"); col = HeroDb.TeamColor[1 - viewer]; }
            else st = Loc.Tf("round_n", RoundNo);

            return new ModeHudInfo
            {
                Big0 = RoundsWon[0].ToString(), Big1 = RoundsWon[1].ToString(),
                Frac0 = RoundsWon[0] / (float)RoundsToWin, Frac1 = RoundsWon[1] / (float)RoundsToWin,
                Status = st, StatusCol = col, TimeLeft = TimeLeft(),
            };
        }

        public void CollectMarks(List<WorldMark> outMarks)
        {
            for (int t = 0; t < 2; t++)
            {
                var f = flags[t];
                outMarks.Add(new WorldMark
                {
                    Pos = new Vector3(f.Pos.x, m.World.HeightAt(f.Pos.x, f.Pos.y) + 3.4f, f.Pos.y),
                    Label = f.Carrier == null ? Loc.T("tug") : Loc.T("tug_carried"),
                    Col = HeroDb.TeamColor[t],
                });
            }
        }

        void Drop(int t)
        {
            var f = flags[t];
            if (f.Carrier != null) f.Pos = f.Carrier.Pos2;
            f.Carrier = null;
            f.DroppedT = m.Time;
            m.OnFeed?.Invoke(Loc.Tf("feed_dropped", HeroDb.GetTeamName(t)), t);
        }

        void ReturnFlag(int t, Unit by)
        {
            var f = flags[t];
            f.Carrier = null;
            f.DroppedT = -1f;
            f.Pos = f.Home;
            m.OnFeed?.Invoke(Loc.Tf("feed_returned", HeroDb.GetTeamName(t)), t);
            if (by != null) m.Fx.RingAt(f.Home, 0.3f, 2.5f, 0.6f, HeroDb.TeamColor[t], 0.14f);
        }

        void RoundWon(int w, Unit by)
        {
            if (w >= 0)
            {
                RoundsWon[w]++;
                m.Score[w] = 100f * RoundsWon[w] / RoundsToWin;
                if (by != null) m.OnFeed?.Invoke(Loc.Tf("feed_captured", by.Hero.Name, HeroDb.GetTeamName(w)), w);
                m.Fx.RingAt(flags[w].Home, 0.5f, 5.0f, 0.9f, HeroDb.TeamColor[w], 0.2f);
            }
            m.OnSound?.Invoke("gong");
            if (RoundsWon[0] >= RoundsToWin || RoundsWon[1] >= RoundsToWin)
            {
                m.EndMatch(RoundsWon[0] > RoundsWon[1] ? 0 : 1);
                return;
            }
            if (RoundNo >= MaxRounds)
            {
                m.EndMatch(RoundsWon[0] == RoundsWon[1] ? -1 : (RoundsWon[0] > RoundsWon[1] ? 0 : 1));
                return;
            }
            if (m.Player != null)
            {
                int pt = Mathf.Clamp(m.Player.Team, 0, 1);
                string title = w < 0 ? Loc.T("round_draw") : (w == pt ? Loc.T("round_won") : Loc.T("round_lost"));
                m.OnBanner?.Invoke(title, $"{RoundsWon[pt]} – {RoundsWon[1 - pt]}");
            }
            for (int t = 0; t < 2; t++)
            {
                flags[t].Carrier = null;
                flags[t].DroppedT = -1f;
                flags[t].Pos = flags[t].Home;
                PlaceFlag(flags[t]);
            }
            breakUntil = m.Time + BreakTime;
        }

        void StartRound()
        {
            RoundNo++;
            roundStart = m.Time;
            m.RespawnAll();
            if (m.Player != null) m.OnBanner?.Invoke(Loc.Tf("round_n", RoundNo), Loc.T("ctf_sub"));
        }

        void PlaceFlag(FlagState f)
        {
            if (f.Node == null) return;
            if (f.Carrier != null)
            {
                Vector3 back = new Vector3(Mathf.Cos(f.Carrier.Ang), 0f, Mathf.Sin(f.Carrier.Ang));
                Vector3 left = new Vector3(-Mathf.Sin(f.Carrier.Ang), 0f, Mathf.Cos(f.Carrier.Ang));
                f.Node.position = f.Carrier.transform.position + new Vector3(0f, 0.3f, 0f) - back * 0.35f + left * 0.45f;
                f.Node.rotation = Quaternion.Euler(18f, Util.Yaw(f.Carrier.Ang), 0f);
            }
            else
            {
                f.Node.position = new Vector3(f.Pos.x, m.World.HeightAt(f.Pos.x, f.Pos.y), f.Pos.y);
                f.Node.rotation = f.DroppedT >= 0f ? Quaternion.Euler(0f, m.Time * 35f, 0f) : Quaternion.identity;
            }
        }

        Transform BuildTug(int t)
        {
            var n = new GameObject("Tug" + t).transform;
            n.SetParent(m.Root, false);
            Color tc = HeroDb.TeamColor[t];
            Prim.Make(PrimitiveType.Cylinder, n, new Vector3(0f, 1.6f, 0f), new Vector3(0.10f, 1.6f, 0.10f), new Color(0.35f, 0.24f, 0.14f));
            Prim.Make(PrimitiveType.Sphere, n, new Vector3(0f, 3.25f, 0f), Vector3.one * 0.22f, Ui.Gold);
            for (int i = 0; i < 8; i++)
            {
                float a = Util.Tau * i / 8f;
                Prim.Make(PrimitiveType.Cylinder, n, new Vector3(Mathf.Cos(a) * 0.1f, 2.75f, Mathf.Sin(a) * 0.1f),
                    new Vector3(0.08f, 0.38f, 0.08f), i % 2 == 0 ? new Color(0.92f, 0.90f, 0.86f) : new Color(0.12f, 0.10f, 0.09f), shadows: false);
            }
            Prim.Make(PrimitiveType.Cube, n, new Vector3(0.42f, 2.25f, 0f), new Vector3(0.78f, 0.55f, 0.04f), tc, shadows: false);
            return n;
        }
    }

    /// <summary>Göç (Escort the Kağnı ox cart), ported from scripts/mode_escort.gd.</summary>
    public sealed class ModeEscort : IModeRules
    {
        const int Attack = 0;
        const float StartTime = 240f, CheckpointTime = 90f, Near = 4.0f, HealRate = 12f, Rollback = 0.4f, RollbackDelay = 10f, OvertimeGrace = 3f;
        static readonly float[] Checkpoints = { 0.30f, 0.62f };
        static readonly float[] Speeds = { 0f, 0.95f, 1.10f, 1.25f };

        Match m;
        Vector2[] path;
        float length, dist, floorD, deadline = StartTime, otLeft, idle, shownD, walk;
        int nextCp, escorts, blockers;
        bool overtime;

        Transform cart, bed, fireNode;
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<Transform> legs = new List<Transform>();
        readonly List<Renderer> cpLamps = new List<Renderer>();
        LineRenderer cartRing;
        Color stateCol = new Color(0.85f, 0.82f, 0.76f);

        public void Setup(Match match)
        {
            m = match;
            path = Maps.GetMap().Path;
            length = Maps.PathLength(path);
            BuildRouteAndGates();
            cart = BuildCart();
            PlaceCart();
        }

        public float TimeLeft() => Mathf.Max(0f, deadline - m.Time);

        public void Update(float dt)
        {
            escorts = 0; blockers = 0;
            Maps.PathPoint(path, dist, out Vector2 at, out _);
            foreach (var u in m.Units)
            {
                if (!u.Alive || u.HasStatus("hidden") || u.HasStatus("swallowed")) continue;
                if (Vector2.Distance(u.Pos2, at) < Near)
                {
                    if (u.Team == Attack) { escorts++; m.Heal(null, u, HealRate * dt); }
                    else blockers++;
                }
            }

            if (escorts > 0 && blockers == 0)
                dist = Mathf.Min(length, dist + dt * Speeds[Mathf.Min(escorts, 3)]);
            if (escorts > 0) idle = 0f;
            else
            {
                idle += dt;
                if (idle > RollbackDelay) dist = Mathf.Max(floorD, dist - dt * Rollback);
            }

            AnimateCart(dt);

            if (nextCp < Checkpoints.Length && dist >= length * Checkpoints[nextCp])
            {
                floorD = length * Checkpoints[nextCp];
                deadline = Mathf.Max(deadline, m.Time) + CheckpointTime;
                if (nextCp < cpLamps.Count && cpLamps[nextCp] != null)
                    cpLamps[nextCp].sharedMaterial = Prim.Lit(HeroDb.TeamColor[Attack]);
                nextCp++;
                overtime = false;
                m.OnFeed?.Invoke(Loc.Tf("feed_checkpoint", nextCp), Attack);
                m.OnSound?.Invoke("gong");
                m.Fx.RingAt(at, 0.5f, 5.0f, 0.9f, HeroDb.TeamColor[Attack], 0.2f);
                if (m.Player != null)
                    m.OnBanner?.Invoke(Loc.Tf("checkpoint", nextCp), Loc.Tf("checkpoint_sub", (int)CheckpointTime));
            }

            m.Score[Attack] = 100f * dist / Mathf.Max(1f, length);
            m.Score[1 - Attack] = 100f * TimeLeft() / StartTime;

            if (dist >= length) { m.EndMatch(Attack); return; }
            if (m.Time >= deadline)
            {
                if (escorts > 0)
                {
                    if (!overtime) { overtime = true; m.OnSound?.Invoke("horn"); }
                    otLeft = OvertimeGrace;
                }
                else if (overtime)
                {
                    otLeft -= dt;
                    if (otLeft <= 0f) m.EndMatch(1 - Attack);
                }
                else m.EndMatch(1 - Attack);
            }
        }

        void AnimateCart(float dt)
        {
            float moved = dist - shownD;
            shownD = dist;
            PlaceCart();
            foreach (var w in wheels) w.Rotate(Vector3.up, (-moved / 0.62f) * Mathf.Rad2Deg, Space.Self);
            if (fireNode != null)
                fireNode.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(m.Time * 17f));

            bool going = Mathf.Abs(moved) > 0.0001f;
            walk += moved * 2.6f;
            float k = 1f - Mathf.Exp(-dt * 8f);
            for (int i = 0; i < legs.Count; i++)
            {
                float ph = walk + (i % 2 == 1 ? Mathf.PI : 0f) + (i >= 4 ? Mathf.PI * 0.5f : 0f);
                float want = going ? Mathf.Sin(ph) * 24f : 0f;
                legs[i].localRotation = Quaternion.Lerp(legs[i].localRotation, Quaternion.Euler(0f, 0f, want), k);
            }
            if (bed != null)
            {
                float rock = going ? Mathf.Sin(dist * 5.3f) * 2.2f : 0f;
                bed.localRotation = Quaternion.Lerp(bed.localRotation, Quaternion.Euler(rock, 0f, 0f), k);
            }

            stateCol = new Color(0.85f, 0.82f, 0.76f);
            if (escorts > 0 && blockers > 0) stateCol = Ui.Gold;
            else if (escorts > 0) stateCol = HeroDb.TeamColor[Attack];
            else if (idle > RollbackDelay && dist > floorD) stateCol = HeroDb.TeamColor[1 - Attack];
            if (cartRing != null) cartRing.startColor = cartRing.endColor = stateCol;
        }

        void PlaceCart()
        {
            if (cart == null) return;
            Maps.PathPoint(path, dist, out Vector2 p, out _);
            Maps.PathPoint(path, Mathf.Min(length, dist + 1.2f), out Vector2 ahead, out _);
            Maps.PathPoint(path, Mathf.Max(0f, dist - 1.2f), out Vector2 behind, out _);
            Vector2 d = (ahead - behind).normalized;
            cart.position = new Vector3(p.x, m.World.HeightAt(p.x, p.y), p.y);
            cart.rotation = Quaternion.Euler(0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0f);
        }

        public float SpeedMul(Unit u) => 1f;

        public Vector2 GoalFor(Unit u, Vector2 off)
        {
            Maps.PathPoint(path, dist, out Vector2 at, out _);
            if (u.Team == Attack) return at + off * 0.45f;
            Maps.PathPoint(path, Mathf.Min(length, dist + 3.5f), out Vector2 ahead, out _);
            return ahead + off * 0.6f;
        }

        public ModeHudInfo Hud(int viewer)
        {
            bool attacking = viewer == Attack;
            string st;
            Color col = new Color(0.62f, 0.60f, 0.56f);
            if (overtime) { st = Loc.T("overtime"); col = new Color(1f, 0.45f, 0.35f); }
            else if (escorts > 0 && blockers > 0) { st = Loc.T("cart_contested"); col = Ui.Gold; }
            else if (escorts > 0) { st = Loc.T("cart_moving") + " " + new string('›', Mathf.Min(escorts, 3)); col = HeroDb.TeamColor[Attack]; }
            else if (idle > RollbackDelay && dist > floorD) { st = Loc.T("cart_back"); col = HeroDb.TeamColor[1 - Attack]; }
            else st = attacking ? Loc.T("cart_attack") : Loc.T("cart_defend");

            float frac = dist / Mathf.Max(1f, length);
            return new ModeHudInfo
            {
                Big0 = Loc.Pct(Mathf.RoundToInt(100f * frac)),
                Big1 = Loc.Tf("cp_n", nextCp, Checkpoints.Length),
                Frac0 = frac, Frac1 = nextCp / (float)Checkpoints.Length,
                Status = st, StatusCol = col, TimeLeft = TimeLeft(),
                HasRoute = true, RouteFrac = frac, RouteCheckpoints = Checkpoints,
                RouteContested = escorts > 0 && blockers > 0, RouteMoving = escorts > 0 && blockers == 0,
            };
        }

        public void CollectMarks(List<WorldMark> outMarks)
        {
            if (cart == null) return;
            string lbl = Loc.T("cart");
            if (escorts > 0 && blockers == 0) lbl += " " + new string('›', Mathf.Min(escorts, 3));
            outMarks.Add(new WorldMark { Pos = cart.position + new Vector3(0f, 3.0f, 0f), Label = lbl, Col = stateCol });
        }

        void BuildRouteAndGates()
        {
            var rLine = Prim.Line(m.Root, new Color(HeroDb.TeamColor[Attack].r, HeroDb.TeamColor[Attack].g, HeroDb.TeamColor[Attack].b, 0.55f), 0.35f, false, true);
            int steps = Mathf.Max(2, Mathf.CeilToInt(length / 0.8f));
            rLine.positionCount = steps + 1;
            for (int i = 0; i <= steps; i++)
            {
                float d = Mathf.Min(length, i * 0.8f);
                Maps.PathPoint(path, d, out Vector2 p, out _);
                rLine.SetPosition(i, new Vector3(p.x, m.World.HeightAt(p.x, p.y) + 0.12f, p.y));
            }

            BuildGate(0f, Ui.Gold, true);
            foreach (float cp in Checkpoints) cpLamps.Add(BuildGate(length * cp, new Color(0.85f, 0.82f, 0.76f), false));
            BuildGate(length, new Color(1.0f, 0.45f, 0.15f), true);
        }

        Renderer BuildGate(float d, Color lampCol, bool arch)
        {
            Maps.PathPoint(path, d, out Vector2 p, out Vector2 dir);
            Vector2 side = new Vector2(-dir.y, dir.x);
            var n = new GameObject("Gate").transform;
            n.SetParent(m.Root, false);
            Color stone = new Color(0.50f, 0.48f, 0.45f);
            Renderer lamp = null;
            foreach (float sgn in new[] { -1f, 1f })
            {
                Vector2 q = p + side * 1.9f * sgn;
                Vector3 b = new Vector3(q.x, m.World.HeightAt(q.x, q.y), q.y);
                float h = arch ? 3.2f : 2.2f;
                Prim.Make(PrimitiveType.Cube, n, b + new Vector3(0f, h * 0.5f, 0f), new Vector3(0.45f, h, 0.45f), stone);
                lamp = Prim.Make(PrimitiveType.Sphere, n, b + new Vector3(0f, h + 0.36f, 0f), Vector3.one * 0.36f, lampCol, shadows: false).GetComponent<Renderer>();
            }
            if (arch)
            {
                Vector3 mid = new Vector3(p.x, m.World.HeightAt(p.x, p.y) + 3.45f, p.y);
                Prim.Make(PrimitiveType.Cube, n, mid, new Vector3(0.5f, 0.35f, 4.4f), new Color(0.40f, 0.28f, 0.16f), new Vector3(0f, -Mathf.Atan2(d > 0 ? dir.y : dir.y, dir.x) * Mathf.Rad2Deg, 0f));
            }
            return lamp;
        }

        Transform BuildCart()
        {
            var n = new GameObject("Kagni").transform;
            n.SetParent(m.Root, false);
            var col = n.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(-0.1f, 1.0f, 0f);
            col.size = new Vector3(3.0f, 1.9f, 1.9f);

            Color wood = new Color(0.45f, 0.31f, 0.18f), dark = new Color(0.28f, 0.19f, 0.11f), felt = new Color(0.86f, 0.80f, 0.68f);
            bed = new GameObject("Bed").transform;
            bed.SetParent(n, false);
            Prim.Make(PrimitiveType.Cube, bed, new Vector3(-0.1f, 1.0f, 0f), new Vector3(2.6f, 0.16f, 1.4f), wood);
            Prim.Make(PrimitiveType.Cube, bed, new Vector3(-0.6f, 1.85f, 0f), new Vector3(1.35f, 0.8f, 1.42f), felt);
            Prim.Make(PrimitiveType.Cube, bed, new Vector3(-0.6f, 2.28f, 0f), new Vector3(1.38f, 0.08f, 0.16f), HeroDb.TeamColor[Attack]);

            foreach (float z in new[] { -0.82f, 0.82f })
            {
                var w = new GameObject("Wheel").transform;
                w.SetParent(n, false);
                w.localPosition = new Vector3(-0.1f, 0.62f, z);
                w.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prim.Make(PrimitiveType.Cylinder, w, Vector3.zero, new Vector3(1.24f, 0.07f, 1.24f), dark);
                wheels.Add(w);
            }

            // Two oxen pulling the cart
            Color[] hides = { new Color(0.36f, 0.26f, 0.18f), new Color(0.55f, 0.50f, 0.45f) };
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -0.48f : 0.48f;
                var ox = new GameObject("Ox" + i).transform;
                ox.SetParent(n, false);
                ox.localPosition = new Vector3(3.1f, 0f, z);
                Prim.Make(PrimitiveType.Capsule, ox, new Vector3(0f, 1.05f, 0f), new Vector3(0.76f, 0.85f, 0.76f), hides[i], new Vector3(0f, 0f, 90f));
                Prim.Make(PrimitiveType.Cube, ox, new Vector3(0.85f, 1.15f, 0f), new Vector3(0.45f, 0.35f, 0.32f), hides[i]);
                foreach (float lx in new[] { -0.45f, 0.45f })
                    foreach (float lz in new[] { -0.16f, 0.16f })
                    {
                        var hip = new GameObject("Leg").transform;
                        hip.SetParent(ox, false);
                        hip.localPosition = new Vector3(lx, 0.8f, lz);
                        Prim.Make(PrimitiveType.Cylinder, hip, new Vector3(0f, -0.4f, 0f), new Vector3(0.14f, 0.4f, 0.14f), dark);
                        legs.Add(hip);
                    }
            }

            // Smith's fire pot
            Prim.Make(PrimitiveType.Cylinder, bed, new Vector3(0.25f, 1.3f, 0f), new Vector3(0.6f, 0.25f, 0.6f), new Color(0.60f, 0.36f, 0.22f));
            fireNode = new GameObject("SmithFire").transform;
            fireNode.SetParent(bed, false);
            fireNode.localPosition = new Vector3(0.25f, 1.65f, 0f);
            Prim.Make(PrimitiveType.Sphere, fireNode, Vector3.zero, new Vector3(0.44f, 0.55f, 0.44f), new Color(1.0f, 0.55f, 0.15f), shadows: false);

            cartRing = Prim.Line(n, stateCol, 0.09f, true, false);
            Prim.Circle(cartRing, Vector3.zero, Near, 0.05f, 48);
            return n;
        }
    }

    /// <summary>Ölüm Maçı (Team Deathmatch, first side to 30 takedowns), ported from scripts/mode_deathmatch.gd.</summary>
    public sealed class ModeDeathmatch : IModeRules
    {
        public const float MatchTime = 480f;
        public const int KillsToWin = 30;
        Match m;

        public void Setup(Match match) => m = match;
        public float TimeLeft() => Mathf.Max(0f, MatchTime - m.Time);

        int[] TeamKills()
        {
            var k = new int[2];
            foreach (var u in m.Units) if (u.Team >= 0 && u.Team < 2) k[u.Team] += u.Kills;
            return k;
        }

        public void Update(float dt)
        {
            var k = TeamKills();
            m.Score[0] = 100f * k[0] / KillsToWin;
            m.Score[1] = 100f * k[1] / KillsToWin;
            for (int t = 0; t < 2; t++) if (k[t] >= KillsToWin) { m.EndMatch(t); return; }
            if (TimeLeft() <= 0f) m.EndMatch(k[0] == k[1] ? -1 : (k[0] > k[1] ? 0 : 1));
        }

        public float SpeedMul(Unit u) => 1f;

        public Vector2 GoalFor(Unit u, Vector2 off)
        {
            Vector2 foe = Steppe.Spawn[1 - Mathf.Clamp(u.Team, 0, 1)];
            return foe * 0.35f + off * 1.6f;
        }

        public ModeHudInfo Hud(int viewer)
        {
            var k = TeamKills();
            return new ModeHudInfo
            {
                Big0 = k[0].ToString(), Big1 = k[1].ToString(),
                Frac0 = k[0] / (float)KillsToWin, Frac1 = k[1] / (float)KillsToWin,
                Status = Loc.Tf("dm_status", KillsToWin), StatusCol = new Color(0.62f, 0.60f, 0.56f),
                TimeLeft = TimeLeft(),
            };
        }

        public void CollectMarks(List<WorldMark> outMarks) { }
    }

    /// <summary>Herkes Herkese (Free-for-all, 8 solo heroes, first to 20 takedowns), ported from scripts/mode_ffa.gd.</summary>
    public sealed class ModeFfa : IModeRules
    {
        public const float MatchTime = 420f;
        public const int KillsToWin = 20;
        public const int Size = 8;
        Match m;

        public void Setup(Match match) => m = match;
        public float TimeLeft() => Mathf.Max(0f, MatchTime - m.Time);

        Vector2Int Leader()
        {
            int best = -1, who = -1;
            foreach (var u in m.Units)
            {
                if (u.Kills > best) { best = u.Kills; who = u.Team; }
                else if (u.Kills == best) who = -1;
            }
            return new Vector2Int(who, best);
        }

        public void Update(float dt)
        {
            var l = Leader();
            if (l.y >= KillsToWin && l.x >= 0) m.EndMatch(l.x);
            else if (TimeLeft() <= 0f) m.EndMatch(l.x);
        }

        public float SpeedMul(Unit u) => 1f;

        public Vector2 GoalFor(Unit u, Vector2 off)
        {
            Vector2 best = Vector2.zero;
            float bd = float.PositiveInfinity;
            foreach (var e in m.Units)
            {
                if (e.Alive && e != u)
                {
                    float d = (u.Pos2 - e.Pos2).sqrMagnitude;
                    if (d < bd) { bd = d; best = e.Pos2; }
                }
            }
            return bd < float.PositiveInfinity ? best + off * 0.5f : off * 1.6f;
        }

        int RankOf(int team)
        {
            int mine = 0;
            foreach (var u in m.Units) if (u.Team == team) mine = u.Kills;
            int r = 1;
            foreach (var u in m.Units) if (u.Kills > mine) r++;
            return r;
        }

        public ModeHudInfo Hud(int viewer)
        {
            int mine = 0, top = 0;
            foreach (var u in m.Units)
            {
                if (u.Team == viewer) mine = u.Kills;
                else top = Mathf.Max(top, u.Kills);
            }
            return new ModeHudInfo
            {
                Big0 = mine.ToString(), Big1 = top.ToString(),
                Frac0 = mine / (float)KillsToWin, Frac1 = top / (float)KillsToWin,
                Status = Loc.Tf("ffa_status", KillsToWin, RankOf(viewer), m.Units.Count),
                StatusCol = new Color(0.62f, 0.60f, 0.56f),
                TimeLeft = TimeLeft(),
            };
        }

        public void CollectMarks(List<WorldMark> outMarks) { }
    }

    /// <summary>Healing spots (small kımız skins and big Hunnic broth cauldrons), ported from scripts/health_kits.gd.</summary>
    public sealed class HealthKits
    {
        const float SmallHeal = 75f, BigHeal = 250f, SmallBack = 12f, BigBack = 25f, Touch = 1.2f;
        static readonly Color HealCol = new Color(0.62f, 1.0f, 0.62f);

        sealed class KitSpot
        {
            public Vector2 Pos;
            public bool Big;
            public float Timer;
            public Transform Item;
            public LineRenderer Ring;
            public float ItemY;
        }

        readonly Match m;
        readonly List<KitSpot> spots = new List<KitSpot>();

        public HealthKits(Match match)
        {
            m = match;
            var root = new GameObject("HealthKits").transform;
            root.SetParent(m.Root, false);
            foreach (var k in Steppe.Kits)
                spots.Add(BuildSpot(root, new Vector2(k.x, k.y), k.z > 0.5f));
        }

        public void Update(float dt)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                var k = spots[i];
                if (k.Timer > 0f) { k.Timer = Mathf.Max(0f, k.Timer - dt); continue; }
                for (int u = 0; u < m.Units.Count; u++)
                {
                    var unit = m.Units[u];
                    if (!unit.Alive || Vector2.Distance(unit.Pos2, k.Pos) > Touch || unit.Total >= unit.TotalMax - 1f)
                        continue;
                    m.Heal(null, unit, k.Big ? BigHeal : SmallHeal);
                    k.Timer = k.Big ? BigBack : SmallBack;
                    m.Fx.Burst(k.Pos, HealCol, k.Big ? 14 : 8, 3.5f);
                    m.Fx.RingAt(k.Pos, 0.3f, k.Big ? 2.2f : 1.3f, 0.45f, HealCol, 0.1f);
                    if (unit == m.Player) m.OnSound?.Invoke("sparkle");
                    break;
                }
            }
        }

        public void TickVisuals(float dt, float time)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                var k = spots[i];
                bool ready = k.Timer <= 0f;
                if (k.Item != null)
                {
                    k.Item.gameObject.SetActive(ready);
                    if (ready && !k.Big)
                    {
                        k.Item.localPosition = new Vector3(0f, k.ItemY + Mathf.Sin(time * 2f + k.Pos.x) * 0.04f, 0f);
                        k.Item.Rotate(Vector3.up, dt * 35f, Space.Self);
                    }
                }
                if (k.Ring != null)
                {
                    float back = k.Big ? BigBack : SmallBack;
                    float frac = ready ? 1f : 1f - k.Timer / back;
                    float rad = (k.Big ? 0.9f : 0.55f) * Mathf.Lerp(0.35f, 1f, frac);
                    Prim.Circle(k.Ring, Vector3.zero, rad, 0.06f, 32);
                    float a = ready ? (0.55f + 0.2f * Mathf.Sin(time * 3f)) : 0.20f;
                    k.Ring.startColor = k.Ring.endColor = new Color(HealCol.r, HealCol.g, HealCol.b, a);
                }
            }
        }

        public Vector2 Nearest(Vector2 p)
        {
            Vector2 best = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            float bd = float.PositiveInfinity;
            for (int i = 0; i < spots.Count; i++)
            {
                var k = spots[i];
                if (k.Timer > 0f) continue;
                float d = Vector2.Distance(p, k.Pos);
                if (d < bd) { bd = d; best = k.Pos; }
            }
            return best;
        }

        KitSpot BuildSpot(Transform parent, Vector2 p, bool big)
        {
            var root = new GameObject(big ? "Cauldron" : "Kimiz").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(p.x, Steppe.BaseHeight(p.x, p.y), p.y);

            var ring = Prim.Line(root, HealCol, 0.07f, true, false);
            Prim.Circle(ring, Vector3.zero, big ? 0.9f : 0.55f, 0.06f, 32);

            var item = new GameObject("Item").transform;
            item.SetParent(root, false);
            Color stone = new Color(0.55f, 0.53f, 0.49f);
            float iy;
            if (big)
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = Util.Tau * i / 3f + 0.4f;
                    Prim.Make(PrimitiveType.Sphere, root, new Vector3(Mathf.Cos(a) * 0.52f, 0.1f, Mathf.Sin(a) * 0.52f), new Vector3(0.42f, 0.3f, 0.38f), stone);
                }
                Color bronze = new Color(0.70f, 0.47f, 0.22f);
                Prim.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.50f, 0f), new Vector3(0.84f, 0.28f, 0.84f), bronze);
                Prim.Make(PrimitiveType.Cylinder, item, Vector3.zero, new Vector3(0.80f, 0.02f, 0.80f), HealCol, shadows: false);
                iy = 0.75f;
            }
            else
            {
                Prim.Make(PrimitiveType.Cylinder, root, new Vector3(0f, 0.09f, 0f), new Vector3(0.84f, 0.09f, 0.84f), stone);
                Prim.Make(PrimitiveType.Sphere, item, Vector3.zero, new Vector3(0.36f, 0.42f, 0.30f), new Color(0.50f, 0.31f, 0.16f));
                iy = 0.40f;
            }
            item.localPosition = new Vector3(0f, iy, 0f);
            return new KitSpot { Pos = p, Big = big, Item = item, Ring = ring, ItemY = iy };
        }
    }
}
