using System;

namespace Otuken.Core
{
    /// <summary>Rules shared by every mode, plus one nested class of constants per mode.</summary>
    public static class MatchRules
    {
        public const int TeamSize = 5;
        public const int MaxPlayers = 10;
        public const float RespawnHuman = 5f;
        public const float RespawnBot = 6f;
        public const float SpawnProtection = 1.5f;
        public const float SpawnHealPerSecond = 70f;   // within SpawnRadius of your own spawn, not in FFA
        public const float SpawnRadius = 3.3f;
        public const float SpawnRingRadius = 1.48f;    // 0.8 M, slots on a half ring facing the field
        public const float HeroChangeRadius = 10f;     // alive within 10 m of home: instant change
        public const float NavWaitTimeout = 20f;
        public const float LoadWaitTimeout = 25f;      // host waits for slow phones

        public static readonly float[] SpawnX = { -50f, 50f };
        public const float SpawnZ = 0f;

        /// <summary>Team 0 faces +X, team 1 faces -X (Unity yaw).</summary>
        public static float SpawnYaw(int team) => team == 0 ? CombatMath.Pi * 0.5f : -CombatMath.Pi * 0.5f;

        /// <summary>Slot position on the half ring: angle = slot/5*pi - pi/2 + pi/10, mirrored for team 1.</summary>
        public static void SpawnSlot(int team, int slot, out float x, out float z)
        {
            float a = slot / 5f * CombatMath.Pi - CombatMath.Pi * 0.5f + CombatMath.Pi / 10f;
            float side = team == 0 ? 1f : -1f;
            x = SpawnX[team == 0 ? 0 : 1] + MathF.Cos(a) * SpawnRingRadius * side;
            z = SpawnZ + MathF.Sin(a) * SpawnRingRadius;
        }

        public static float MatchTime(GameMode m)
        {
            switch (m)
            {
                case GameMode.Control: return Control.MatchTime;
                case GameMode.Ctf: return Ctf.RoundTime;
                case GameMode.Escort: return Escort.StartTime;
                case GameMode.Deathmatch: return Deathmatch.MatchTime;
                case GameMode.Ffa: return Ffa.MatchTime;
                default: return 360f;
            }
        }

        public static bool HasSpawnHealing(GameMode m) => m != GameMode.Ffa;

        public static class Control
        {
            public const float MatchTime = 360f;
            public const float PointX = 0f, PointZ = 0f, PointRadius = 3.4f;
            public const float CaptureBase = 16f;      // + PerUnit x units, per second
            public const float CapturePerUnit = 6f;
            public const float DecayRate = 12f;        // empty point drifts back to owner (or 0)
            public const float ScorePerSecond = 1.4f;  // about 71 s from 0 to 100
            public const float WinScore = 100f;
            public const float ContestedCap = 99f;     // cannot win while an enemy stands on the point
        }

        public static class Ctf
        {
            public const float RoundTime = 180f;
            public const int RoundsToWin = 2;
            public const int MaxRounds = 5;            // drawn rounds count
            public const float RoundBreak = 4f;
            public static readonly float[] HomeX = { -43f, 43f };
            public const float HomeZ = 0f;
            public const float TouchRadius = 1.5f;
            public const float ScoreRadius = 2.1f;     // from own home, only while own flag is home
            public const float CarrierSpeedMul = 0.85f;
            public const float AutoReturn = 12f;
        }

        public static class Escort
        {
            public const int AttackTeam = 0;
            public const float StartTime = 240f;
            public static readonly float[] Checkpoints = { 0.3f, 0.62f }; // fraction of road length
            public const float CheckpointBonus = 90f;  // deadline = max(deadline, now) + 90
            public const float Radius = 4f;
            public static readonly float[] SpeedByEscorts = { 0f, 0.95f, 1.1f, 1.25f }; // 0, 1, 2, 3+
            public const float HealPerSecond = 12f;
            public const float RollbackAfter = 10f;
            public const float RollbackSpeed = 0.4f;
            public const float OvertimeGrace = 3f;

            public static float CartSpeed(int attackers, int defenders)
            {
                if (defenders > 0 || attackers <= 0) return 0f;
                return SpeedByEscorts[attackers >= 3 ? 3 : attackers];
            }
        }

        public static class Deathmatch
        {
            public const float MatchTime = 480f;
            public const int KillsToWin = 30;
        }

        public static class Ffa
        {
            public const int Size = 8;
            public const float MatchTime = 420f;
            public const int KillsToWin = 20;
        }

        public static class HealthKits
        {
            public const float TouchRadius = 1.2f;
            public const float SmallHeal = 75f, SmallRespawn = 12f;
            public const float BigHeal = 250f, BigRespawn = 25f;
            /// <summary>Takes a kit only when total (incl. overhealth) is below total max - 1.</summary>
            public static bool Wants(Combatant c) => c.Alive && c.Total < c.TotalMax - 1f;
        }
    }

    /// <summary>The Kut Tree point. Pure state machine, stepped by the Control mode in Gameplay.</summary>
    public sealed class ControlPoint
    {
        /// <summary>-100 (team 1) .. +100 (team 0).</summary>
        public float Progress;
        /// <summary>-1 none, else team.</summary>
        public int Owner = -1;
        public readonly float[] Score = new float[2];
        /// <summary>-2 running, -1 draw, else winning team.</summary>
        public int Winner = -2;

        public bool Contested { get; private set; }

        public void Step(float dt, int onPoint0, int onPoint1)
        {
            if (Winner != -2) return;
            Contested = onPoint0 > 0 && onPoint1 > 0;
            if (Contested)
            {
                // frozen
            }
            else if (onPoint0 > 0 || onPoint1 > 0)
            {
                int n = onPoint0 > 0 ? onPoint0 : onPoint1;
                float dir = onPoint0 > 0 ? 1f : -1f;
                Progress += dir * (MatchRules.Control.CaptureBase + MatchRules.Control.CapturePerUnit * n) * dt;
            }
            else
            {
                float goal = Owner == 0 ? 100f : (Owner == 1 ? -100f : 0f);
                float step = MatchRules.Control.DecayRate * dt;
                if (Progress < goal) Progress = Math.Min(goal, Progress + step);
                else if (Progress > goal) Progress = Math.Max(goal, Progress - step);
            }
            if (Progress >= 100f) { Progress = 100f; Owner = 0; }
            if (Progress <= -100f) { Progress = -100f; Owner = 1; }

            if (Owner >= 0)
            {
                int enemyOn = Owner == 0 ? onPoint1 : onPoint0;
                float cap = enemyOn > 0 ? MatchRules.Control.ContestedCap : MatchRules.Control.WinScore;
                Score[Owner] = Math.Min(Score[Owner] + MatchRules.Control.ScorePerSecond * dt, cap);
                if (Score[Owner] >= MatchRules.Control.WinScore) Winner = Owner;
            }
        }

        /// <summary>At timeout: higher score wins; equal: the owner wins; no owner: draw (-1).</summary>
        public int ResolveTimeout()
        {
            if (Winner != -2) return Winner;
            if (Score[0] > Score[1]) Winner = 0;
            else if (Score[1] > Score[0]) Winner = 1;
            else Winner = Owner >= 0 ? Owner : -1;
            return Winner;
        }
    }

    /// <summary>Bot difficulty profile: only these three numbers change between difficulties.</summary>
    public struct BotProfile
    {
        public float DamageMul;
        public float AimJitter;    // radians
        public float Reaction;     // seconds before a seen target is fired at

        public BotProfile(float dmg, float jitter, float react)
        {
            DamageMul = dmg;
            AimJitter = jitter;
            Reaction = react;
        }

        /// <summary>
        /// Profile for a difficulty. A Replacement bot (a human left) uses the room's difficulty profile
        /// [FIX 19.5.1]; without a room difficulty it falls back to Normal, never to damage x1 / jitter 0 / reaction 0.
        /// </summary>
        public static BotProfile For(Difficulty d) => For(d, Difficulty.Normal);

        /// <summary>Profile for a difficulty, resolving Replacement to <paramref name="room"/> (SPEC 5.1.2, 11.4.3, 19.5.1).</summary>
        public static BotProfile For(Difficulty d, Difficulty room)
        {
            if (d == Difficulty.Replacement) d = room == Difficulty.Replacement ? Difficulty.Normal : room;
            switch (d)
            {
                case Difficulty.Easy: return new BotProfile(0.55f, 0.26f, 0.7f);
                case Difficulty.Normal: return new BotProfile(0.80f, 0.14f, 0.4f);
                case Difficulty.Hard: return new BotProfile(1.00f, 0.06f, 0.2f);
                case Difficulty.Ally: return new BotProfile(0.80f, 0.13f, 0.35f);
                default: return new BotProfile(0.80f, 0.14f, 0.4f);
            }
        }
    }

    /// <summary>Bot names and player-name cleaning.</summary>
    public static class NameRules
    {
        public static readonly string[] BotNames =
        {
            "Bilge", "Kutlug", "Tonyukuk", "Kültigin", "Bumin", "Istemi", "Tardu", "Ilteriş",
            "Köl", "Bögü", "Tegin", "Ayaz", "Toygar", "Kaya", "Tonga", "Oguz", "Kıyan", "Bamsı", "Beyrek", "Kazan", "Uruz",
            "Selcan", "Banuçiçek", "Burla", "Ayhan", "Tomris", "Börte", "Alaca", "Sançar", "Yağmur", "Kunduz", "Çağrı",
            "Arslan", "Böri", "Turna", "Doğan", "Ulaş", "Atilla", "Tuğrul", "Kayra", "Umut",
        };

        /// <summary>41 names stepped by 7 from a per-match seed.</summary>
        public static string BotName(int seat, int seed) => BotNames[Math.Abs(seed + seat * 7) % BotNames.Length];

        public const int MaxNameLength = 16;
        public const int MinNameLength = 3;
    }
}
