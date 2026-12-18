using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Göç / The Exodus (SPEC 7.4). Cart rules in <see cref="EscortCart"/>; this adds the road, healing and goals.</summary>
    public sealed class EscortMode : ModeBase
    {
        float[] _px, _pz;
        public EscortCart Cart { get; private set; }
        int _reached;

        public override GameMode Mode => GameMode.Escort;
        public override float TimeLeft => Cart != null ? Cart.TimeLeft(Match.Time) : 0f;

        /// <summary>Cart position on the ground and its heading.</summary>
        public Vector3 CartPosition(out float yaw) => OnGround(SimMath.AlongPath(_px, _pz, Cart.Distance, out yaw));

        public override void Setup(IMatchView match)
        {
            base.Setup(match);
            var map = match.World?.Map;
            if (map != null && map.EscortPathX != null && map.EscortPathX.Length >= 2) { _px = map.EscortPathX; _pz = map.EscortPathZ; }
            else { _px = new[] { -45f, 0f, 45f }; _pz = new[] { 0f, 0f, 0f }; }   // fallback road until World provides one
            Cart = new EscortCart(SimMath.PathLength(_px, _pz));
        }

        public override void Step(float dt)
        {
            if (IsOver) return;
            var p = CartPosition(out _);
            int att = CountNear(MatchRules.Escort.AttackTeam, p, MatchRules.Escort.Radius);
            int def = CountNear(1 - MatchRules.Escort.AttackTeam, p, MatchRules.Escort.Radius);
            Cart.Step(dt, Match.Time, att, def);
            if (Cart.Reached != _reached)
            {
                _reached = Cart.Reached;
                Sim?.Events.RaiseObjectiveCaptured(2 + _reached, MatchRules.Escort.AttackTeam);
                Announce("ann_checkpoint", MatchRules.Escort.AttackTeam);
            }
            // The cart heals attackers within 4 m by 12 HP/s, uncredited (SPEC 7.4.4).
            if (Sim != null)
                foreach (var u in Match.Units.Units)
                {
                    var c = u.State;
                    if (c.Alive && c.Team == MatchRules.Escort.AttackTeam && SimMath.Dist2D(u.Position, p) <= MatchRules.Escort.Radius)
                        HealRules.Apply(null, c, MatchRules.Escort.HealPerSecond * dt);
                }
            if (Cart.Winner != -2) WinnerTeam = Cart.Winner;
        }

        public override ObjectiveHud Hud(int team)
        {
            string key = Cart.Overtime ? "overtime" : Cart.Attackers > 0 && Cart.Defenders > 0 ? "contested" : Cart.Speed < 0f ? "rolling_back" : "";
            return new ObjectiveHud
            {
                ScoreA = Cart.AttackScore, ScoreB = Cart.DefenceScore(Match.Time), BarMax = 100f,
                StatusKey = key, StatusValue = Cart.Reached, StatusTeam = Cart.Speed > 0f ? 0 : Cart.Speed < 0f ? 1 : -1,
                TimeLeft = TimeLeft, Overtime = Cart.Overtime,
            };
        }

        /// <summary>Attackers: cart + offset x 0.45; defenders: the road 3.5 m ahead + offset x 0.6 (SPEC 7.4.12).</summary>
        public override Vector3 GoalFor(IUnit unit, Vector2 offset)
        {
            var off = new Vector3(offset.x, 0f, offset.y);
            if (unit.State.Team == MatchRules.Escort.AttackTeam) return CartPosition(out _) + off * 0.45f;
            return OnGround(SimMath.AlongPath(_px, _pz, Cart.Distance + 3.5f, out _) + off * 0.6f);
        }

        internal override void Write(BinaryWriter w) { base.Write(w); Cart.Write(w); }
        internal override void Read(BinaryReader r) { base.Read(r); Cart.Read(r); }
    }
}
