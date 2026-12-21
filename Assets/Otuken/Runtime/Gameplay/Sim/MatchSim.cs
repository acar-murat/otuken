using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// The match simulation (SPEC 18.3.3): a plain C# object stepped at 60 Hz by <see cref="MatchRunner"/>.
    /// Offline and host run every rule; clients apply replicated state (see MatchSim.Replica.cs).
    /// Rules live in Core (DamagePipeline, HealRules, KillRules, StatusSet ...); this class only wires them up.
    /// </summary>
    public sealed partial class MatchSim : IMatchView, IUnitQuery
    {
        public static readonly Color[] TeamColors =
        {
            new Color(0.30f, 0.62f, 1f), new Color(1f, 0.36f, 0.30f), new Color(0.45f, 0.9f, 0.4f), new Color(1f, 0.85f, 0.3f),
            new Color(0.75f, 0.45f, 1f), new Color(0.3f, 0.9f, 0.9f), new Color(1f, 0.55f, 0.85f), new Color(0.85f, 0.85f, 0.85f),
        };

        readonly List<Unit> _units = new List<Unit>(16);
        readonly List<IUnit> _unitViews = new List<IUnit>(16);
        readonly List<Combatant> _combatants = new List<Combatant>(16);
        readonly List<StatusId> _ended = new List<StatusId>(8);
        readonly RosterSaveLocator _saver;
        readonly System.Random _rng;
        readonly HeroRoster _roster;
        readonly IBotController _bots;
        readonly IInputSource _input;
        readonly INetBridge _net;
        readonly IModelLibrary _models;
        readonly ModeBase _mode;
        readonly KitField _kits;
        readonly List<int> _kitPicks = new List<int>(8);
        Transform _root;
        int _tick;
        bool _endRaised, _ghostDirty = true;
        int _forcedWinner = -2;

        public MatchEventHub Events { get; }
        public MatchRequest Request { get; }
        public GameMode Mode => Request.Mode;
        public NetRole Role { get; }
        public float Time { get; private set; }
        public IWorldQuery World { get; }
        /// <summary>Cosmetic world hooks (Kut Tree light, dusk); null without a world.</summary>
        public IWorldFx WorldFx { get; }
        public IUnitQuery Units => this;
        public IModeRules Rules => _mode;
        public bool IsAuthority => Role != NetRole.Client;
        public float TimeLeft => _mode.TimeLeft;
        public bool IsOver => _forcedWinner != -2 || (!Request.Practice && !Request.Tutorial && _mode.IsOver);
        public int Winner => _forcedWinner != -2 ? _forcedWinner : (IsOver ? _mode.Winner : -2);
        public IReadOnlyList<Unit> AllUnits => _units;

        /// <summary>Local-only feel hook: the local unit used a slot (press frame on clients, use on the host).</summary>
        public event Action<AbilitySlot> LocalAbility;

        /// <param name="privateEvents">
        /// Raise this match's events on this hub instead of the registered <see cref="IMatchEvents"/>: the menu demo
        /// uses it so its hits, kills and sounds never reach the HUD, audio, effects, stats or the network.
        /// </param>
        public MatchSim(MatchRequest request, IReadOnlyList<SeatInfo> roster, NetRole role, Transform root = null, MatchEventHub privateEvents = null)
        {
            Request = request ?? new MatchRequest();
            Role = role;
            _root = root;
            _rng = new System.Random(Request.Seed);
            _roster = HeroRoster.Load();
            Events = privateEvents ?? (Services.TryGet<IMatchEvents>(out var ev) && ev is MatchEventHub hub ? hub : new MatchEventHub());
            World = Services.TryGet<IWorldQuery>(out var w) ? w : null;
            WorldFx = Services.TryGet<IWorldFx>(out var fx) ? fx : null;
            WorldFx?.SetDusk(0f);              // matches are always in daylight (SPEC 6.6.4)
            WorldFx?.ClearObjectiveColor();
            Services.TryGet(out _bots);
            Services.TryGet(out _input);
            Services.TryGet(out _net);
            Services.TryGet(out _models);

            var seats = roster != null && roster.Count > 0 ? roster : BuildOfflineRoster();
            int localSeat = _net != null && role != NetRole.Offline ? _net.LocalSeat : FirstHumanSeat(seats);
            for (int i = 0; i < seats.Count; i++) SpawnUnit(i, seats[i], seats[i].Seat == localSeat && seats[i].IsHuman);
            _saver = new RosterSaveLocator(_combatants);

            var map = World != null ? World.Map : null;
            _kits = map != null ? new KitField(map.KitX, map.KitZ, map.KitBig) : new KitField(null, null, null);
            _mode = ModeBase.Create(Request.Mode);
            _mode.Setup(this);
            if (Request.Mode == GameMode.Ffa) foreach (var u in _units) PlaceAtSpawn(u, 0);
            if (_net != null) { _net.SeatLeft += OnSeatLeft; _net.SeatJoined += OnSeatJoined; }

            Events.RaiseMatchStarted(this);
            foreach (var u in _units) Events.RaiseUnitSpawned(u);
        }

        public void Dispose()
        {
            if (_net != null) { _net.SeatLeft -= OnSeatLeft; _net.SeatJoined -= OnSeatJoined; }
            ClearReplicaEntities();
            if (_bots != null) foreach (var u in _units) if (u.Bot) _bots.Detach(u);
            foreach (var u in _units) if (u != null) DestroyObject(u.gameObject);
            foreach (var s in _summons) if (s.Visual?.Root != null) DestroyObject(s.Visual.Root);
            _units.Clear();
        }

        static int FirstHumanSeat(IReadOnlyList<SeatInfo> seats)
        {
            foreach (var s in seats) if (s.IsHuman) return s.Seat;
            return -1;
        }

        // ---- roster -----------------------------------------------------------------------------------------

        List<SeatInfo> BuildOfflineRoster()
        {
            var list = new List<SeatInfo>();
            var req = Request;
            string playerName = Services.TryGet<ISettingsService>(out var st) && !string.IsNullOrEmpty(st.Current.PlayerName) ? st.Current.PlayerName : "Oyuncu";
            if (req.Mode == GameMode.Ffa)
            {
                var used = new List<string>();
                for (int i = 0; i < MatchRules.Ffa.Size; i++)
                {
                    bool human = i == 0 && !req.MenuDemo;
                    string hero = human ? req.HeroKey : DrawHero(used);
                    used.Add(hero);
                    list.Add(Seat(i, i, hero, human ? playerName : NameRules.BotName(i, req.Seed), human, req.Difficulty));
                }
                return list;
            }
            int allies = req.MenuDemo ? 2 : 1 + Mathf.Clamp(req.AllyBots, 0, MatchRules.TeamSize - 1);
            int foes = req.MenuDemo ? 2 : Mathf.Clamp(req.FoeBots, 0, MatchRules.TeamSize);
            var team0 = new List<string>();
            var team1 = new List<string>();
            for (int i = 0; i < allies; i++)
            {
                bool human = i == 0 && !req.MenuDemo;
                string hero = human ? req.HeroKey : DrawHero(team0);
                team0.Add(hero);
                list.Add(Seat(list.Count, 0, hero, human ? playerName : NameRules.BotName(list.Count, req.Seed), human,
                    req.MenuDemo ? Difficulty.Normal : Difficulty.Ally));
            }
            for (int i = 0; i < foes; i++)
            {
                string hero = DrawHero(team1);
                team1.Add(hero);
                list.Add(Seat(list.Count, 1, hero, NameRules.BotName(list.Count, req.Seed), false,
                    req.MenuDemo ? Difficulty.Normal : req.Difficulty));
            }
            return list;
        }

        static SeatInfo Seat(int seat, int team, string hero, string name, bool human, Difficulty d)
            => new SeatInfo { Seat = seat, Team = team, HeroKey = hero, Name = name, IsHuman = human, BotDifficulty = d };

        /// <summary>A random hero of all 12 not yet on this team (SPEC 7.1.2).</summary>
        string DrawHero(List<string> taken)
        {
            var all = HeroCatalog.All;
            int free = 0;
            foreach (var h in all) if (!taken.Contains(h.Stats.Key)) free++;
            if (free == 0) return all[_rng.Next(all.Count)].Stats.Key;
            int pick = _rng.Next(free);
            foreach (var h in all)
                if (!taken.Contains(h.Stats.Key) && pick-- == 0) return h.Stats.Key;
            return all[0].Stats.Key;
        }

        void SpawnUnit(int index, SeatInfo seat, bool local)
        {
            var go = new GameObject("Unit " + index + " " + seat.HeroKey);
            if (_root != null) go.transform.SetParent(_root, false);
            go.AddComponent<CharacterController>();
            var u = go.AddComponent<Unit>();
            u.Init(this);
            u.C.Index = index;
            u.C.Team = Request.Mode == GameMode.Ffa ? index : seat.Team;
            u.C.IsHuman = seat.IsHuman;
            u.Seat = seat.Seat;
            u.Name = seat.Name ?? "";
            u.Human = seat.IsHuman;
            u.Local = local;
            u.Bot = !seat.IsHuman;
            u.Ctx = new AbilityContext(this, u);
            SetHero(u, seat.HeroKey, true);
            u.Cd[(int)AbilitySlot.Alt] = CombatRules.InitialAltCooldown;
            u.Cd[(int)AbilitySlot.Skill1] = CombatRules.InitialSkill1Cooldown;
            u.Cd[(int)AbilitySlot.Skill2] = CombatRules.InitialSkill2Cooldown;
            _units.Add(u);
            _unitViews.Add(u);
            _combatants.Add(u.C);

            var slot = _units.FindAll(x => x.C.Team == u.C.Team).Count - 1;
            PlaceAtSpawn(u, slot);
            KillRules.Respawn(u.C);

            if (u.Bot && _bots != null && IsAuthority)
            {
                var prof = BotProfile.For(seat.BotDifficulty, Request.Difficulty);
                u.C.DamageMul = prof.DamageMul;
                _bots.Attach(u, prof);
            }
        }

        void SetHero(Unit u, string key, bool first)
        {
            var def = _roster.Find(key) ?? _roster.Heroes[0];
            u.HeroDef = def;
            var spec = def.ToSpec();
            if (first) u.C.ApplyHero(spec.Stats, spec.Passive);
            else KillRules.ChangeHero(u.C, spec.Stats, spec.Passive);
            u.Kit = HeroRegistry.Create(def.Key);
            u.SetRadius(def.Stats.CapsuleRadius);
            u.gameObject.name = "Unit " + u.C.Index + " " + def.Key;
            if (u.Visual?.Root != null) DestroyObject(u.Visual.Root);
            u.Visual = _models != null ? _models.SpawnHero(def, u.transform, TeamColor(u.C.Team)) : null;
        }

        public static Color TeamColor(int team) => TeamColors[((team % TeamColors.Length) + TeamColors.Length) % TeamColors.Length];

        void PlaceAtSpawn(Unit u, int slot)
        {
            Vector3 p;
            float yaw;
            if (!_mode_SpawnFor(u, out p, out yaw))
            {
                int team = Mathf.Clamp(u.C.Team, 0, 1);
                if (World != null) p = World.SpawnPoint(team, slot);
                else
                {
                    MatchRules.SpawnSlot(team, slot, out float x, out float z);
                    p = new Vector3(x, 0f, z);
                }
                yaw = MatchRules.SpawnYaw(team);
            }
            u.YawRad = yaw;
            u.PitchRad = 0f;
            u.Cmd = new PlayerCommand { Yaw = yaw };
            u.ResetMotion();
            u.Teleport(p);
            u.Grounded = true;
            u.SyncCombatant();
        }

        bool _mode_SpawnFor(Unit u, out Vector3 p, out float yaw)
        {
            p = default; yaw = 0f;
            return _mode != null && _mode.SpawnFor(u, out p, out yaw);
        }

        void OnSeatLeft(int seat)
        {
            foreach (var u in _units)
            {
                if (u.Seat != seat || !u.Human) continue;
                // The replacement bot uses the room difficulty, not the old "replacement" profile [FIX 19.5.1].
                u.Human = false; u.Bot = true; u.C.IsHuman = false;
                var prof = BotProfile.For(Difficulty.Replacement, Request.Difficulty);
                u.C.DamageMul = prof.DamageMul;
                _bots?.Attach(u, prof);
            }
        }

        /// <summary>
        /// Hero change (SPEC 7.1.5): unique within the team [FIX 19.5.6]; instant while alive within 10 m of home,
        /// otherwise applied at the next respawn. Ult resets to 0. Returns false when refused.
        /// </summary>
        public bool RequestHeroChange(int unitIndex, string key)
        {
            if (!IsAuthority || unitIndex < 0 || unitIndex >= _units.Count || _roster.Find(key) == null) return false;
            var u = _units[unitIndex];
            if (Request.Mode != GameMode.Ffa)
                foreach (var o in _units) if (o != u && o.C.Team == u.C.Team && o.C.HeroKey == key) return false;
            int team = Mathf.Clamp(u.C.Team, 0, 1);
            var home = World != null ? World.SpawnPoint(team, 2) : new Vector3(MatchRules.SpawnX[team], 0f, MatchRules.SpawnZ);
            if (u.C.Alive && SimMath.Dist2D(u.Position, home) <= MatchRules.HeroChangeRadius)
            {
                EndDash(u, false);
                SetHero(u, key, false);
                u.PendingHero = null;
                Events.RaiseUnitSpawned(u);
            }
            else u.PendingHero = key;
            return true;
        }

        /// <summary>End the match now (leave, admin). Winner -1 = draw.</summary>
        public void ForceEnd(int winner) { _forcedWinner = winner; }

        // ---- tick -------------------------------------------------------------------------------------------

        public void Step(float dt)
        {
            if (Role == NetRole.Client) { ClientStep(dt); return; }
            if (_endRaised) return;
            Time += dt;
            _tick++;

            bool botsActive = !Request.Practice && !Request.Tutorial;
            if (_bots != null && botsActive) _bots.Tick(_tick, dt, this);

            for (int i = 0; i < _units.Count; i++) ReadCommand(_units[i], botsActive);
            for (int i = 0; i < _units.Count; i++) StepStatuses(_units[i], dt);
            for (int i = 0; i < _units.Count; i++) StepAbilities(_units[i], dt);
            for (int i = 0; i < _units.Count; i++) StepBody(_units[i], dt);
            for (int i = 0; i < _units.Count; i++) _units[i].EndTick();
            StepDashes(dt);
            StepProjectiles(dt);
            StepZones(dt);
            StepSummons(dt);
            StepHealing(dt);
            _mode.Step(dt);
            if (_mode.ConsumeRespawnAll()) RespawnAll();
            StepRespawns(dt);
            SyncViews();

            if (IsOver && !_endRaised)
            {
                _endRaised = true;
                Events.RaiseMatchEnded(this, Winner);
            }
        }

        void ReadCommand(Unit u, bool botsActive)
        {
            var keep = new PlayerCommand { Yaw = u.YawRad, Pitch = u.PitchRad };
            PlayerCommand cmd = keep;
            if (u.Local && u.Human)
            {
                if (_input != null && _input.Enabled) cmd = _input.ReadCommand(u);
            }
            else if (u.Human)
            {
                if (_net == null || !_net.TryGetRemoteCommand(u.Seat, out cmd)) { cmd = u.Cmd; cmd.Pressed = CommandButtons.None; }
            }
            else if (_bots != null && botsActive)
            {
                if (!_bots.TryGetCommand(u, out cmd)) cmd = keep;
            }
            u.Cmd = cmd;
            u.Buffer.Record(cmd, Time);
        }

        void StepStatuses(Unit u, float dt)
        {
            var c = u.C;
            for (int i = 0; i < 5; i++) if (u.Cd[i] > 0f) u.Cd[i] -= dt;
            if (!c.Alive) return;
            PoolRules.Tick(c, dt);

            _ended.Clear();
            c.Status.Tick(dt, _ended);
            for (int i = 0; i < _ended.Count; i++) OnStatusEnded(u, _ended[i]);

            int pulses = u.Pulse.Step(dt);
            for (int i = 0; i < pulses && c.Alive; i++) UnitPulse(u);
            if (!c.Alive) return;
            StepLinks(u);
        }

        // ---- abilities ----------------------------------------------------------------------------------------

        void StepAbilities(Unit u, float dt)
        {
            if (!u.C.Alive || u.Kit == null) return;
            if (u.Cmd.IsHeld(CommandButtons.Fire)) TryUse(u, AbilitySlot.Fire);
            if (u.Buffer.Pending(Time, out var slot))
            {
                if (Ready(u, slot)) { u.Buffer.ConsumeSlot(); TryUse(u, slot); }
            }
            else if (u.Cmd.IsHeld(CommandButtons.Alt)) TryUse(u, AbilitySlot.Alt);
        }

        bool Ready(Unit u, AbilitySlot slot)
        {
            var s = u.C.Status;
            if (!u.C.Alive) return false;
            if (slot == AbilitySlot.Fire || slot == AbilitySlot.Alt ? !s.CanFire : !s.CanAct) return false;
            if (u.Cd[(int)slot] > 0f) return false;
            if (slot == AbilitySlot.Ult && u.C.Ult < CombatRules.UltMax) return false;
            if (u.Dashing && u.Data(slot).Shape == AbilityShape.Dash) return false;
            return true;
        }

        void TryUse(Unit u, AbilitySlot slot)
        {
            if (!Ready(u, slot)) return;
            bool ok = u.Kit.TryUse(slot, u.Ctx.Begin(slot)) || slot == AbilitySlot.Ult;
            if (!ok)
            {
                u.Cd[(int)slot] = CombatRules.AbilityRetryDelay;
                return;
            }
            u.Cd[(int)slot] = slot == AbilitySlot.Ult ? 0f : u.Data(slot).Cooldown;
            if (slot == AbilitySlot.Ult) u.C.Ult = 0f;
            if (slot != AbilitySlot.Skill2 && u.C.Status.Has(StatusId.Disguise)) RemoveStatus(u, StatusId.Disguise);
            u.AttackCounter++;
            u.Visual?.PlayAttack(slot);
            Events.RaiseAbilityUsed(new AbilityReport { UnitIndex = u.C.Index, Slot = slot });
            if (u.Local) LocalAbility?.Invoke(slot);
        }

        // ---- bodies -------------------------------------------------------------------------------------------

        void StepBody(Unit u, float dt)
        {
            var s = u.C.Status;
            if (!u.C.Alive) { u.Cc.enabled = false; return; }
            if (s.Has(StatusId.Swallowed) || s.Has(StatusId.Riding))
            {
                u.Cc.enabled = false;
                CarryPosition(u);
                u.YawRad = u.Cmd.Yaw;
                u.PitchRad = SimMath.ClampPitch(u.Cmd.Pitch);
                return;
            }
            if (!u.Cc.enabled) { u.Cc.enabled = true; }
            u.StepMove(dt, Time, _mode.SpeedMultiplier(u), World);
        }

        void SyncViews()
        {
            if (_ghostDirty || GhostChanged()) ApplyGhostCollisions();
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                var v = u.Visual;
                if (v == null) continue;
                var s = u.C.Status;
                v.SetLocomotion(new Vector2(u.Vel.x, u.Vel.z).magnitude, u.Grounded, u.YawRad, u.PitchRad);
                v.SetGhost(s.Has(StatusId.Swallowed) || s.Has(StatusId.Riding), s.IsSunk);
                int shape = s.Has(StatusId.Disguise) ? (int)s.Value(StatusId.Disguise) - 1 : -1;
                // The disguise value is the catalog index + 1 (the network id of heroes).
                var shapeDef = shape >= 0 && shape < HeroCatalog.All.Count ? _roster.Find(HeroCatalog.All[shape].Stats.Key) : null;
                var local = LocalUnit;
                // Disguised units look like an ally to the viewer's team (SPEC 3.8 table).
                var col = shapeDef != null && local != null && local.State.Team != u.C.Team ? TeamColor(local.State.Team) : TeamColor(u.C.Team);
                v.SetDisguise(shapeDef, col);
            }
        }

        bool GhostChanged()
        {
            foreach (var u in _units) if (u.GhostApplied != (u.C.Status.IsGhost || !u.C.Alive)) return true;
            return false;
        }

        /// <summary>Ghosts lose unit-unit collision but keep the world (SPEC 4.2.2).</summary>
        void ApplyGhostCollisions()
        {
            _ghostDirty = false;
            foreach (var u in _units) u.GhostApplied = u.C.Status.IsGhost || !u.C.Alive;
            // Disabled controllers (dead, carried) lose their pairs anyway and are redone when they come back.
            for (int i = 0; i < _units.Count; i++)
                for (int j = i + 1; j < _units.Count; j++)
                    if (_units[i].Cc.enabled && _units[j].Cc.enabled)
                        Physics.IgnoreCollision(_units[i].Cc, _units[j].Cc, _units[i].GhostApplied || _units[j].GhostApplied);
        }

        void StepRespawns(float dt)
        {
            foreach (var u in _units)
            {
                if (u.C.Alive) continue;
                u.C.RespawnTimer -= dt;
                if (u.C.RespawnTimer <= 0f) Respawn(u);
            }
        }

        void Respawn(Unit u)
        {
            if (!string.IsNullOrEmpty(u.PendingHero)) { SetHero(u, u.PendingHero, false); u.PendingHero = null; }
            KillRules.Respawn(u.C);
            ClearLinks(u);
            u.Cc.enabled = true;
            PlaceAtSpawn(u, _rng.Next(MatchRules.TeamSize));
            u.Visual?.Revive();
            _ghostDirty = true;
            Events.RaiseUnitSpawned(u);
            Events.RaiseFx(new FxCue(FxIds.Spawn, u.Position, TeamColor(u.C.Team), 1.2f, 0.8f) { UnitIndex = u.C.Index });
        }

        void RespawnAll()
        {
            ClearEntities();
            foreach (var u in _units)
            {
                if (u.C.Alive) { EndDash(u, false); u.C.Alive = false; }
                Respawn(u);
            }
        }

        public float Random01() => (float)_rng.NextDouble();

        // ---- IMatchView ---------------------------------------------------------------------------------------

        public ObjectiveHud Hud(int team) => _mode.Hud(team);
        public Vector3 GoalFor(IUnit unit, Vector2 offset) => _mode.GoalFor(unit, offset);

        public void ReadyKits(List<Vector3> positions, List<bool> big)
        {
            positions.Clear();
            big.Clear();
            for (int i = 0; i < _kits.Count; i++)
            {
                if (!_kits.Ready(i)) continue;
                positions.Add(new Vector3(_kits.X[i], GroundY(_kits.X[i], _kits.Z[i]), _kits.Z[i]));
                big.Add(_kits.Big[i]);
            }
        }

        internal float GroundY(float x, float z) => World != null ? World.GroundHeight(x, z) : 0f;
        internal KitField Kits => _kits;

        // ---- IUnitQuery ---------------------------------------------------------------------------------------

        IReadOnlyList<IUnit> IUnitQuery.Units => _unitViews;

        public IUnit LocalUnit
        {
            get
            {
                for (int i = 0; i < _units.Count; i++) if (_units[i].Local) return _units[i];
                return null;
            }
        }

        static bool Foes(IUnit a, IUnit b) => a.State.Team != b.State.Team;

        public void FoesIn(IUnit of, Vector3 center, float radius, List<IUnit> results)
        {
            results.Clear();
            foreach (var u in _units)
                if (u.C.Alive && Foes(of, u) && SimMath.Dist2D(u.Position, center) <= radius) results.Add(u);
        }

        public void AlliesIn(IUnit of, Vector3 center, float radius, List<IUnit> results)
        {
            results.Clear();
            foreach (var u in _units)
                if (u.C.Alive && !Foes(of, u) && SimMath.Dist2D(u.Position, center) <= radius) results.Add(u);
        }

        public IUnit Pick(IUnit caster, bool foes, float range, float halfAngle, bool needLineOfSight)
        {
            Unit best = null;
            float bestAng = float.MaxValue;
            var aim = caster.AimDirection;
            var eye = caster.Eye;
            foreach (var u in _units)
            {
                if (ReferenceEquals(u, caster) || !u.C.Alive || Foes(caster, u) != foes) continue;
                if (u.C.Status.Has(StatusId.Swallowed)) continue;
                var to = u.Chest - eye;
                float d = to.magnitude;
                if (d > range + u.Radius) continue;
                float ang = d > 1e-4f ? Vector3.Angle(aim, to) * Mathf.Deg2Rad : 0f;
                bool touching = SimMath.Dist2D(u.Position, caster.Position) <= caster.Radius + u.Radius + 0.1f;
                if (ang > halfAngle && !touching) continue;
                if (needLineOfSight && World != null && !World.CanSee(eye, caster.State.Team, u.Chest, u.C.Team)) continue;
                if (ang < bestAng) { bestAng = ang; best = u; }
            }
            return best;
        }

        public int CountNear(IUnit of, float radius, bool foes, float belowHealthFraction = 2f)
        {
            int n = 0;
            foreach (var u in _units)
            {
                if (ReferenceEquals(u, of) || !u.C.Alive || Foes(of, u) != foes) continue;
                if (SimMath.Dist2D(u.Position, of.Position) > radius) continue;
                if (u.C.TotalFraction >= belowHealthFraction) continue;
                n++;
            }
            return n;
        }
    }
}
