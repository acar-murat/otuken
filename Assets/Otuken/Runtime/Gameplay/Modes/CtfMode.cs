using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Tuğ Kapma / Seize the Tuğ (SPEC 7.3). Rules in <see cref="CtfRules"/>; this adds events and bot goals.</summary>
    public sealed class CtfMode : ModeBase
    {
        public CtfRules Rules { get; private set; }

        public override GameMode Mode => GameMode.Ctf;
        public override float TimeLeft => Rules != null ? Rules.RoundLeft : 0f;

        public override void Setup(IMatchView match)
        {
            base.Setup(match);
            var map = match.World?.Map;
            Rules = new CtfRules(map != null ? map.FlagHomeX : null);
        }

        public override void Step(float dt)
        {
            if (IsOver) return;
            Rules.Step(dt, Combatants);
            var ev = Rules.Events;
            for (int i = 0; i + 2 < ev.Count; i += 3)
            {
                var e = (CtfEvent)ev[i];
                int team = ev[i + 1];
                switch (e)
                {
                    case CtfEvent.Picked: Announce("ann_flag_taken", 1 - team); break;
                    case CtfEvent.Returned: case CtfEvent.AutoReturned: Announce("ann_flag_returned", team); break;
                    case CtfEvent.Dropped: Announce("ann_flag_dropped", team); break;
                    case CtfEvent.Scored:
                        Sim?.Events.RaiseObjectiveCaptured(1, team);
                        Announce("ann_round_won", team);
                        Sim?.Events.RaiseSound(new SoundCue(SoundIds.Gong, Vector3.zero, false));
                        break;
                    case CtfEvent.RoundDrawn: Announce("ann_round_draw", -1); break;
                    case CtfEvent.RoundStart: RequestRespawnAll(); Announce("ann_round_start", -1); break;
                }
            }
            if (Rules.Winner != -2) WinnerTeam = Rules.Winner;
        }

        public override float SpeedMultiplier(IUnit unit) => Rules != null && Rules.CarriedBy(unit.Index) >= 0 ? MatchRules.Ctf.CarrierSpeedMul : 1f;

        public override ObjectiveHud Hud(int team)
        {
            string key = Rules.InBreak ? "round_break" : Rules.Carrier[team] >= 0 ? "flag_taken" : Rules.Dropped[team] ? "flag_dropped" : "";
            return new ObjectiveHud
            {
                ScoreA = Rules.RoundWins[0], ScoreB = Rules.RoundWins[1], BarMax = MatchRules.Ctf.RoundsToWin,
                StatusKey = key, StatusValue = Rules.Round, StatusTeam = -1, TimeLeft = TimeLeft,
            };
        }

        /// <summary>Bot goals (SPEC 7.3.8). Raiders: personal offset y &gt; 0 or a Wolf-kit hero [FIX 19.5.2].</summary>
        public override Vector3 GoalFor(IUnit unit, Vector2 offset)
        {
            int own = Mathf.Clamp(unit.State.Team, 0, 1), enemy = 1 - own;
            var home = new Vector3(Rules.HomeX[own], 0f, Rules.HomeZ[own]);
            if (Rules.CarriedBy(unit.Index) >= 0) return OnGround(home);
            if (Rules.Carrier[own] >= 0) return OnGround(new Vector3(Rules.FlagX[own], 0f, Rules.FlagZ[own]));
            if (Rules.Dropped[own]) return OnGround(new Vector3(Rules.FlagX[own], 0f, Rules.FlagZ[own]));
            if (Rules.Carrier[enemy] >= 0)
                return OnGround(new Vector3(Rules.FlagX[enemy], 0f, Rules.FlagZ[enemy]) + new Vector3(offset.x, 0f, offset.y) * 0.5f);
            bool raider = offset.y > 0f || (unit.Hero != null && unit.Hero.Stats.Kit == Otuken.Core.Kit.Wolf);
            if (raider) return OnGround(new Vector3(Rules.FlagX[enemy], 0f, Rules.FlagZ[enemy]));
            float toward = own == 0 ? 1f : -1f;
            return OnGround(home + new Vector3(2.5f * toward + offset.x * 0.3f, 0f, offset.y * 0.3f));
        }

        internal override void Write(BinaryWriter w) { base.Write(w); Rules.Write(w); }
        internal override void Read(BinaryReader r) { base.Read(r); Rules.Read(r); }
    }
}
