using System;

// Engine-free data passed between modules.
namespace Otuken.Core
{
    /// <summary>
    /// One tick of control input. Humans (UI input), bots (AI) and remote players (Net) all produce these and
    /// Gameplay consumes them the same way. Held = state this tick; Pressed = rising edges since the last
    /// command (one-shot presses must not be lost: Net resends edges until acknowledged by sequence).
    /// </summary>
    [Serializable]
    public struct PlayerCommand
    {
        public uint Sequence;
        public float MoveX;      // strafe right, view-relative, length <= 1
        public float MoveY;      // forward
        public float Yaw;        // radians, Unity convention
        public float Pitch;      // radians, +up, clamped to +-WorldConst.PitchLimit
        public CommandButtons Held;
        public CommandButtons Pressed;

        public bool IsHeld(CommandButtons b) => (Held & b) != 0;
        public bool WasPressed(CommandButtons b) => (Pressed & b) != 0;
    }

    /// <summary>What the player asked for on the play page (or what a test switch requests).</summary>
    [Serializable]
    public sealed class MatchRequest
    {
        public string MapKey = "otuken";
        public GameMode Mode = GameMode.Control;
        public string HeroKey = "alp";
        public Difficulty Difficulty = Difficulty.Normal;
        public bool Online;
        public bool Practice;    // bots get no input, the match never ends
        public bool Tutorial;
        public bool MenuDemo;    // 2v2 Normal bots behind the home screen
        public int AllyBots = MatchRules.TeamSize - 1;
        public int FoeBots = MatchRules.TeamSize;
        public int Seed;
    }

    /// <summary>One seat of a match roster (humans and bots).</summary>
    [Serializable]
    public struct SeatInfo
    {
        public int Seat;
        public int Team;
        public string HeroKey;
        public string Name;
        public bool IsHuman;
        public ulong ClientId;   // network client id; 0 for bots and offline
        public Difficulty BotDifficulty;
    }

    /// <summary>
    /// Replicated state of one unit (host to clients, 15 Hz). Mirrors the original 18-float layout.
    /// </summary>
    [Serializable]
    public struct UnitSnapshot
    {
        public float X, Y, Z;
        public float Yaw, Pitch;
        public float Health;
        public bool Alive;
        public float VelX, VelZ;
        public float FeltShield;     // seconds left
        public float Stun;
        public float Invuln;
        public ushort AttackCounter; // clients play the attack animation when it goes up
        public float RespawnTimer;
        public byte GhostCode;       // 0 none, 1 hidden, 2 under, 3 swallowed, 4 riding
        public byte DisguiseHero;    // catalog index + 1, 0 = none
        public float Armour, Shield, Overhealth;
    }

    /// <summary>A live projectile in a snapshot (SPEC 11.5: id, source, kind, pos, vel).</summary>
    [Serializable]
    public struct ProjectileSnapshot
    {
        public int Id;               // host id, unique while alive (sent as 16 bits)
        public int Source;           // owner seat, -1 none
        public ProjectileKind Kind;
        public float X, Y, Z;
        public float VelX, VelY, VelZ;
    }

    /// <summary>A live spirit wolf or shade in a snapshot (SPEC 11.5: id, x, z, angle, shade code, owner).</summary>
    [Serializable]
    public struct SummonSnapshot
    {
        public int Id;               // host id, unique while alive (sent as 16 bits)
        public int Owner;            // owner seat
        public SummonKind Kind;
        public float X, Z;
        public float Yaw;            // radians, Unity convention
    }

    /// <summary>Per-unit stats sent reliably about twice a second and at match end.</summary>
    [Serializable]
    public struct UnitStatsSnapshot
    {
        public float Ult;
        public int Kills, Deaths, Assists;
        public float Dealt, Healed;
        public float AltCooldown, Skill1Cooldown, Skill2Cooldown, FireCooldown;
    }

    /// <summary>End-of-match result for one unit, written to stats.</summary>
    [Serializable]
    public struct MatchSummary
    {
        public string MapKey;
        public GameMode Mode;
        public string HeroKey;
        public int Team;
        public int Winner;           // -1 draw
        public int Kills, Deaths, Assists, BestStreak;
        public float Dealt, Healed;
        public float Seconds;
    }

    /// <summary>Map record shared by World (builds it) and Gameplay/AI (use it). Positions are X/Z on the ground.</summary>
    [Serializable]
    public sealed class MapInfo
    {
        public string Key = "otuken";
        public GameMode Mode = GameMode.Control;
        public int Seed;
        public float SunR = 1f, SunG = 0.95f, SunB = 0.85f;
        public float[] FlagHomeX = { -43f, 43f };
        public float[] EscortPathX = new float[0];   // polyline, same length as EscortPathZ
        public float[] EscortPathZ = new float[0];
        public float[] KitX = new float[0];
        public float[] KitZ = new float[0];
        public bool[] KitBig = new bool[0];
    }

    /// <summary>
    /// Every player setting with its default. Settings owns persistence (JSON under persistentDataPath, key names
    /// kept from the original). Other modules only read Current and listen to Changed.
    /// </summary>
    [Serializable]
    public sealed class GameSettings
    {
        public int Version = 1;
        // account
        public string PlayerName = "";
        public int Avatar;                       // 0..47
        public string PlayerId = "";             // random 8-byte hex, local
        // game
        public bool ThirdPerson = true;
        public bool DamageNumbers = true;
        public int Perf;                         // 0 off, 1 FPS, 2 full
        public string Language = "tr";           // "tr" or "en"
        public bool TutorialDone;
        public string Map = "otuken";
        public string Hero = "bozkurt";
        public Difficulty Difficulty = Difficulty.Normal;
        // graphics
        public int Quality = -1;                 // -1 = platform default (High on PC, Medium on phones); 0 low, 1 medium, 2 high, 3 custom
        public float RenderScale = 1f;           // 0.5..1, steps of 0.05; never more than 1080 rows
        public int FpsCap = -1;                  // -1 platform default (none on PC, 30 on phones); 0 none
        public int Shadows = 2;                  // 0 off, 1 low (35 m, 1024), 2 high (60 m, 2 cascades, 2048)
        public int Grass = 2;                    // 0 off, 1 sparse (0.5), 2 full
        public int WindowMode = 1;               // PC: 0 window, 1 borderless, 2 fullscreen
        public string Resolution = "";
        public bool VSync = true;
        // sound
        public float Volume = 0.8f;
        public float MusicVolume = 0.6f;
        public float SfxVolume = 1f;
        public float LinesVolume = 1f;
        public float AmbienceVolume = 0.6f;
        public bool BackgroundMute = true;
        public bool Subtitles;
        // voice
        public int VoiceMode = 1;                // 0 off, 1 push to talk, 2 open mic
        public float VoiceVolume = 1f;           // 0..1.5
        public int NoiseSuppression = 1;         // 0 off, 1 normal, 2 strong
        public float MicSensitivity = 1f;        // 0.5..2.5
        // controls
        public float Sensitivity = 1f;           // 0.4..2.0
        public bool InvertY;
        public float HudScale = 1f;              // 0.7..1.4
        public float ButtonOpacity = 0.8f;       // 0.3..1
        public bool Gyro;
        public float GyroSensitivity = 1f;       // 0.25..3
        public bool Vibration = true;
        public string KeyBindingsJson = "";      // Input System override JSON
        public string TouchLayoutJson = "";

        /// <summary>Quality presets: render scale, shadows, grass.</summary>
        public static readonly float[] PresetRenderScale = { 0.67f, 0.85f, 1f };
        public static readonly int[] PresetShadows = { 0, 1, 2 };
        public static readonly int[] PresetGrass = { 1, 1, 2 };

        public GameSettings Clone() => (GameSettings)MemberwiseClone();
    }
}
