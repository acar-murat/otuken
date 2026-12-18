using System;
using System.Collections.Generic;
using UnityEngine;

namespace Otuken.Core
{
    /// <summary>A visual effect request. Ids are constants in <see cref="FxIds"/>; Vfx maps them to effects.</summary>
    public struct FxCue
    {
        public string Id;
        public Vector3 Position;
        public Vector3 Target;      // beams, travel effects
        public Color Color;
        public float Size;          // radius or scale
        public float Duration;
        public int UnitIndex;       // attached to a unit, -1 none

        public FxCue(string id, Vector3 position, Color color, float size = 1f, float duration = 0.5f)
        {
            Id = id; Position = position; Target = position; Color = color; Size = size; Duration = duration; UnitIndex = -1;
        }
    }

    /// <summary>A sound request. Ids are constants in <see cref="SoundIds"/>; Audio maps them to clips.</summary>
    public struct SoundCue
    {
        public string Id;
        public Vector3 Position;
        public bool Spatial;        // false = 2D (UI, own hits)
        public int OnlyForUnit;     // play only on the device of this unit (-1 = everyone)
        public float Volume;

        public SoundCue(string id, Vector3 position, bool spatial = true, int onlyForUnit = -1, float volume = 1f)
        {
            Id = id; Position = position; Spatial = spatial; OnlyForUnit = onlyForUnit; Volume = volume;
        }
    }

    public static class FxIds
    {
        public const string Beam = "beam", Shockwave = "shockwave", Sparks = "sparks", Pillar = "pillar", Smoke = "smoke";
        public const string Ring = "ring", Zone = "zone", Crater = "crater", Trail = "trail", Hit = "hit", Death = "death";
        public const string Spawn = "spawn", Capture = "capture", Comet = "comet", Swing = "swing", Muzzle = "muzzle";
    }

    public static class SoundIds
    {
        public const string Fire = "fire", Strike = "strike", Boom = "boom", Shield = "shield", Hit = "hit", Headshot = "headshot";
        public const string Hurt = "hurt", Kill = "kill", Death = "death", Gong = "gong", Click = "click", Ult = "ult", Heal = "heal";
    }

    public struct DamageReport
    {
        public int SourceIndex;     // -1 environment
        public int TargetIndex;
        public DamageResult Result;
        public Vector3 Point;
        public DamageFlags Flags;
    }

    public struct HealReport
    {
        public int SourceIndex;     // -1 spawn area, cart, kit
        public int TargetIndex;
        public float Amount;
    }

    public struct KillReport
    {
        public KillResult Result;
        public string KillerHero, VictimHero;
        public int KillerTeam, VictimTeam;
        public Vector3 Position;
    }

    public struct AbilityReport
    {
        public int UnitIndex;
        public AbilitySlot Slot;
    }

    public struct StatusReport
    {
        public int UnitIndex;
        public StatusId Status;
        public float Time;
        public bool Ended;
    }

    /// <summary>Objective text and bars for the HUD; built by the mode rules.</summary>
    public struct ObjectiveHud
    {
        public float ScoreA, ScoreB;        // percent or kills or rounds
        public float BarMax;                // 100, 30, 20, rounds to win
        public string StatusKey;            // loc key ("contested", "claiming" ...)
        public float StatusValue;           // e.g. claiming %
        public int StatusTeam;              // colour: -1 gold/neutral
        public float TimeLeft;
        public bool Overtime;
    }

    /// <summary>
    /// Match-wide notifications. Gameplay raises them (on the authority, and on clients from replicated data);
    /// UI, Audio, Vfx, Net, Online and App listen. Listeners must not change rules state from a handler.
    /// </summary>
    public interface IMatchEvents
    {
        event Action<IMatchView> MatchStarted;
        event Action<IMatchView, int> MatchEnded;           // winner team, -1 draw
        event Action<IUnit> UnitSpawned;
        event Action<DamageReport> Damaged;
        /// <summary>Confirmed-hit feedback (markers, hit/crit/kill sounds, hit flash, local hitstop).</summary>
        event Action<HitEvent> Hit;
        event Action<HealReport> Healed;
        event Action<KillReport> Killed;
        event Action<AbilityReport> AbilityUsed;
        event Action<StatusReport> StatusChanged;
        event Action<int, int> ObjectiveCaptured;           // objective id, team
        event Action<string, int> Announcement;             // loc key, team colour (-1 gold)
        event Action<FxCue> FxRequested;
        event Action<SoundCue> SoundRequested;
        event Action<CraterInfo> CraterDug;
    }

    /// <summary>The one implementation of <see cref="IMatchEvents"/>. Register a single instance in <see cref="Services"/>.</summary>
    public sealed class MatchEventHub : IMatchEvents
    {
        public event Action<IMatchView> MatchStarted;
        public event Action<IMatchView, int> MatchEnded;
        public event Action<IUnit> UnitSpawned;
        public event Action<DamageReport> Damaged;
        public event Action<HitEvent> Hit;
        public event Action<HealReport> Healed;
        public event Action<KillReport> Killed;
        public event Action<AbilityReport> AbilityUsed;
        public event Action<StatusReport> StatusChanged;
        public event Action<int, int> ObjectiveCaptured;
        public event Action<string, int> Announcement;
        public event Action<FxCue> FxRequested;
        public event Action<SoundCue> SoundRequested;
        public event Action<CraterInfo> CraterDug;

        public void RaiseMatchStarted(IMatchView m) => MatchStarted?.Invoke(m);
        public void RaiseMatchEnded(IMatchView m, int winner) => MatchEnded?.Invoke(m, winner);
        public void RaiseUnitSpawned(IUnit u) => UnitSpawned?.Invoke(u);
        public void RaiseDamaged(DamageReport r) => Damaged?.Invoke(r);
        public void RaiseHit(HitEvent e) => Hit?.Invoke(e);
        public void RaiseHealed(HealReport r) => Healed?.Invoke(r);
        public void RaiseKilled(KillReport r) => Killed?.Invoke(r);
        public void RaiseAbilityUsed(AbilityReport r) => AbilityUsed?.Invoke(r);
        public void RaiseStatusChanged(StatusReport r) => StatusChanged?.Invoke(r);
        public void RaiseObjectiveCaptured(int objective, int team) => ObjectiveCaptured?.Invoke(objective, team);
        public void RaiseAnnouncement(string key, int team) => Announcement?.Invoke(key, team);
        public void RaiseFx(FxCue cue) => FxRequested?.Invoke(cue);
        public void RaiseSound(SoundCue cue) => SoundRequested?.Invoke(cue);
        public void RaiseCraterDug(CraterInfo c) => CraterDug?.Invoke(c);
    }

    /// <summary>Read-only view of the running match for UI, AI, Net and Audio. Implemented by Gameplay.</summary>
    public interface IMatchView
    {
        MatchRequest Request { get; }
        GameMode Mode { get; }
        NetRole Role { get; }
        float Time { get; }
        float TimeLeft { get; }
        bool IsOver { get; }
        int Winner { get; }                         // -2 running, -1 draw, else team
        IUnitQuery Units { get; }
        IWorldQuery World { get; }
        ObjectiveHud Hud(int team);
        /// <summary>Where an idle bot should go (mode objective plus its personal offset).</summary>
        Vector3 GoalFor(IUnit unit, Vector2 offset);
        /// <summary>Ready health kits (position, big?) for bot retreat logic.</summary>
        void ReadyKits(List<Vector3> positions, List<bool> big);
    }

    /// <summary>One game mode's rules (Gameplay/Modes). Control, CTF, Escort, Deathmatch, FFA.</summary>
    public interface IModeRules
    {
        GameMode Mode { get; }
        void Setup(IMatchView match);
        void Step(float dt);
        float TimeLeft { get; }
        bool IsOver { get; }
        int Winner { get; }
        ObjectiveHud Hud(int team);
        Vector3 GoalFor(IUnit unit, Vector2 offset);
        float SpeedMultiplier(IUnit unit);          // CTF carrier 0.85, else 1
        void OnKilled(IUnit victim, IUnit killer);
    }
}
