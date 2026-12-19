using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Kut Ağacı / Kut Tree (SPEC 7.2). The point state machine is Core's <see cref="ControlPoint"/>.</summary>
    public sealed class ControlMode : ModeBase
    {
        public readonly ControlPoint Point = new ControlPoint();
        int _on0, _on1;
        int _shownOwner = -1;

        public override GameMode Mode => GameMode.Control;
        static Vector3 Center => new Vector3(MatchRules.Control.PointX, 0f, MatchRules.Control.PointZ);

        public override void Step(float dt)
        {
            if (IsOver) return;
            Clock -= dt;
            _on0 = CountNear(0, Center, MatchRules.Control.PointRadius);
            _on1 = CountNear(1, Center, MatchRules.Control.PointRadius);
            int owner = Point.Owner;
            Point.Step(dt, _on0, _on1);
            if (Point.Owner != owner && Point.Owner >= 0)
            {
                Sim?.Events.RaiseObjectiveCaptured(0, Point.Owner);
                Announce("ann_point_captured", Point.Owner);
                Sim?.Events.RaiseSound(new SoundCue(SoundIds.Gong, Center, false));
                Sim?.Events.RaiseFx(new FxCue(FxIds.Capture, OnGround(Center), MatchSim.TeamColor(Point.Owner), MatchRules.Control.PointRadius, 1.2f));
            }
            ShowOwner();
            if (Point.Winner != -2) WinnerTeam = Point.Winner;
            else if (Clock <= 0f) WinnerTeam = Point.ResolveTimeout();
        }

        public override ObjectiveHud Hud(int team)
        {
            bool contested = _on0 > 0 && _on1 > 0;
            string key = contested ? "contested" : (_on0 > 0 || _on1 > 0) && Mathf.Abs(Point.Progress) < 100f ? "claiming" : "";
            return new ObjectiveHud
            {
                ScoreA = Point.Score[0], ScoreB = Point.Score[1], BarMax = MatchRules.Control.WinScore,
                StatusKey = key, StatusValue = Mathf.Abs(Point.Progress), StatusTeam = contested ? -1 : (Point.Progress >= 0f ? 0 : 1),
                TimeLeft = TimeLeft,
            };
        }

        public override Vector3 GoalFor(IUnit unit, Vector2 offset) => OnGround(Center + new Vector3(offset.x, 0f, offset.y));

        internal override void Write(BinaryWriter w)
        {
            base.Write(w);
            w.Write(Point.Progress); w.Write((sbyte)Point.Owner); w.Write(Point.Score[0]); w.Write(Point.Score[1]);
            w.Write((byte)_on0); w.Write((byte)_on1);
        }

        internal override void Read(BinaryReader r)
        {
            base.Read(r);
            Point.Progress = r.ReadSingle(); Point.Owner = r.ReadSByte(); Point.Score[0] = r.ReadSingle(); Point.Score[1] = r.ReadSingle();
            _on0 = r.ReadByte(); _on1 = r.ReadByte();
            ShowOwner();
        }

        /// <summary>Kut Tree light follows the owner on host and replicas (SPEC 6.4.5); cosmetic only.</summary>
        void ShowOwner()
        {
            if (Point.Owner == _shownOwner) return;
            _shownOwner = Point.Owner;
            var fx = Sim?.WorldFx;
            if (fx == null) return;
            if (_shownOwner >= 0) fx.SetObjectiveColor(MatchSim.TeamColor(_shownOwner));
            else fx.ClearObjectiveColor();
        }
    }
}
