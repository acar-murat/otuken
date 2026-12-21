using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.App
{
    /// <summary>
    /// The bot match behind the menus (SPEC 7.1.3, 8.2.1): 2 v 2 Normal bots, lighter than a real match. When it
    /// runs, which map it plays and how cheap it is are decided here; MenuDemo does the scene work.
    /// </summary>
    public static class MenuDemoConfig
    {
        /// <summary>Team maps in rotation (FFA is skipped: it needs eight bodies).</summary>
        public static readonly string[] Maps = { "otuken", "orhun", "ergenekon", "olum" };

        /// <summary>The demo sim steps every 2nd fixed update (30 Hz), so its bots think at 10 Hz, not 20.</summary>
        public const int TickDivider = 2;
        /// <summary>Wait after reaching an eligible page before building, so quick page hops do not rebuild worlds.</summary>
        public const float StartDelay = 0.6f;
        /// <summary>A demo round is replaced by the next map after this long, or when its match ends.</summary>
        public const float RoundSeconds = 150f;

        public static MatchRequest Request(int round, int seed, Func<string, GameMode> modeOfMap)
        {
            string map = Maps[((round % Maps.Length) + Maps.Length) % Maps.Length];
            return new MatchRequest
            {
                MapKey = map,
                Mode = modeOfMap(map),
                HeroKey = "",
                Difficulty = Difficulty.Normal,
                MenuDemo = true,                 // Gameplay builds 2 v 2 Normal bots, no human, no camera rig
                AllyBots = 2,
                FoeBots = 2,
                Seed = seed | 1,
            };
        }

        /// <summary>
        /// The demo lives on the menu pages only. It is torn down for real matches and loading, and for the HEROES
        /// page, whose hero preview owns the stage.
        /// </summary>
        public static bool ShouldRun(ScreenId page, bool inMatch) =>
            !inMatch && (page == ScreenId.Home || page == ScreenId.Play || page == ScreenId.Stats);
    }

    /// <summary>A body the demo camera may look at.</summary>
    public struct DemoSubject
    {
        public Vector3 Position;
        public float Yaw;
        public bool Alive;
    }

    public enum DemoShot { Orbit = 0, Follow = 1 }

    /// <summary>
    /// The slow cinematic camera of the menu demo: alternating shots of a wide orbit around the field centre and a
    /// chase shot behind a random living bot, eased so cuts never jump (except the very first frame). Engine-free.
    /// </summary>
    public sealed class DemoCamera
    {
        public const float ShotSeconds = 12f;
        public const float OrbitRadius = 46f, OrbitHeight = 16f, OrbitSpeed = 0.05f;   // rad/s: a lap in two minutes
        public const float FollowBack = 7.5f, FollowUp = 3.4f, LookAhead = 4f;
        public const float Ease = 1.6f;                                                 // 1/s, exponential
        public const float GroundClearance = 2f;

        readonly System.Random _rng;
        float _shotT, _angle;
        bool _placed;

        public DemoShot Shot { get; private set; } = DemoShot.Orbit;
        public int Target { get; private set; } = -1;
        public Vector3 Position { get; private set; }
        public Vector3 LookAt { get; private set; }

        public DemoCamera(int seed) { _rng = new System.Random(seed); _angle = (float)(_rng.NextDouble() * Math.PI * 2.0); }

        /// <param name="ground">Ground height at (x, z) to keep the camera above the hills; null = flat 0.</param>
        public void Step(float dt, IReadOnlyList<DemoSubject> subjects, Func<float, float, float> ground = null)
        {
            _shotT += dt;
            if (_shotT >= ShotSeconds)
            {
                _shotT = 0f;
                Shot = Shot == DemoShot.Orbit ? DemoShot.Follow : DemoShot.Orbit;
                Target = Shot == DemoShot.Follow ? PickTarget(subjects) : -1;
                if (Shot == DemoShot.Follow && Target < 0) Shot = DemoShot.Orbit;
            }
            if (Shot == DemoShot.Follow && (subjects == null || Target >= subjects.Count || !subjects[Target].Alive))
            {
                // The followed bot died: pick another living one, or go wide.
                Target = PickTarget(subjects);
                if (Target < 0) Shot = DemoShot.Orbit;
            }

            _angle += OrbitSpeed * dt;
            Vector3 pos, look;
            if (Shot == DemoShot.Follow)
            {
                var s = subjects[Target];
                var fwd = new Vector3(Mathf.Sin(s.Yaw), 0f, Mathf.Cos(s.Yaw));
                pos = s.Position - fwd * FollowBack + Vector3.up * FollowUp;
                look = s.Position + Vector3.up * 1.2f + fwd * LookAhead;
            }
            else
            {
                pos = new Vector3(Mathf.Cos(_angle) * OrbitRadius, OrbitHeight, Mathf.Sin(_angle) * OrbitRadius);
                look = new Vector3(0f, 1f, 0f);
            }
            float floor = (ground != null ? ground(pos.x, pos.z) : 0f) + GroundClearance;
            if (pos.y < floor) pos.y = floor;

            if (!_placed) { Position = pos; LookAt = look; _placed = true; return; }
            float a = 1f - Mathf.Exp(-Ease * Mathf.Max(0f, dt));
            Position = Vector3.Lerp(Position, pos, a);
            LookAt = Vector3.Lerp(LookAt, look, a);
        }

        int PickTarget(IReadOnlyList<DemoSubject> subjects)
        {
            if (subjects == null) return -1;
            int alive = 0;
            foreach (var s in subjects) if (s.Alive) alive++;
            if (alive == 0) return -1;
            int pick = _rng.Next(alive);
            for (int i = 0; i < subjects.Count; i++)
                if (subjects[i].Alive && pick-- == 0) return i;
            return -1;
        }
    }
}
