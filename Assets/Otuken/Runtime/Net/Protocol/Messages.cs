using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>First byte of every game packet.</summary>
    public enum MsgType : byte
    {
        Challenge = 1,   // H->C  protocol, salt, nonce
        Hello = 2,       // C->H  HelloData
        Refuse = 3,      // H->C  loc key, fatal
        Welcome = 4,     // H->C  your player id
        Lobby = 5,       // H->C  LobbyState, whole
        SetMe = 6,       // C->H  hero, team, ready
        Loaded = 7,      // C->H
        Start = 8,       // H->C  roster + request
        Command = 9,     // C->H  unreliable, CommandOutbox
        Snapshot = 10,   // H->C  unreliable, SnapshotCodec
        Stats = 11,      // H->C  reliable, every 8th snapshot
        Events = 12,     // H->C  reliable batch of EventKind items
        Voice = 13,      // C->H talker frame / H->C relayed frame
        MicState = 14,   // C->H
        Craters = 15,    // H->C  dig list for a player joining mid-match
    }

    public enum EventKind : byte { Fx = 1, Sound = 2, Crater = 3, Kill = 4, Hit = 5, MatchEnd = 6, Announcement = 7, Ability = 8 }

    /// <summary>Codecs for the reliable messages.</summary>
    public static class Messages
    {
        // ---- lobby --------------------------------------------------------------------------------------------

        public static void WriteRefuse(ByteWriter w, string locKey, bool fatal)
        {
            w.U8((byte)MsgType.Refuse); w.Str(locKey, 64); w.Bool(fatal);
        }

        public static void WriteWelcome(ByteWriter w, ulong id)
        {
            w.U8((byte)MsgType.Welcome); w.VarU((uint)id);
        }

        public static void WriteSetMe(ByteWriter w, string hero, int team, bool ready)
        {
            w.U8((byte)MsgType.SetMe); w.Str(hero, 32); w.U8((byte)team); w.Bool(ready);
        }

        public static void WriteMic(ByteWriter w, byte mic)
        {
            w.U8((byte)MsgType.MicState); w.U8(mic);
        }

        // ---- match start ----------------------------------------------------------------------------------------

        public static void WriteStart(ByteWriter w, MatchRequest req, IReadOnlyList<SeatInfo> roster, float matchTime)
        {
            w.U8((byte)MsgType.Start);
            w.Str(req.MapKey, 32);
            w.U8((byte)req.Mode);
            w.U8((byte)req.Difficulty);
            w.I32(req.Seed);
            w.F32(matchTime);                     // > 0 when joining a running match
            w.U8((byte)roster.Count);
            foreach (var s in roster)
            {
                w.U8((byte)s.Seat);
                w.U8((byte)s.Team);
                w.U8((byte)(HeroCatalog.IndexOf(s.HeroKey) + 1));   // heroes travel by catalog index (ARCH 6)
                w.Str(s.Name, 64);
                w.Bool(s.IsHuman);
                w.VarU((uint)s.ClientId);
                w.U8((byte)s.BotDifficulty);
            }
        }

        public static MatchRequest ReadStart(ref ByteReader r, List<SeatInfo> roster, out float matchTime)
        {
            var req = new MatchRequest
            {
                MapKey = r.Str(32), Mode = (GameMode)r.U8(), Difficulty = (Difficulty)r.U8(), Seed = r.I32(), Online = true,
            };
            matchTime = r.F32();
            int n = r.U8();
            if (n > 32) throw new NetFormatException("roster too long");
            roster.Clear();
            var all = HeroCatalog.All;
            for (int i = 0; i < n; i++)
            {
                var s = new SeatInfo { Seat = r.U8(), Team = r.U8() };
                int hero = r.U8() - 1;
                s.HeroKey = hero >= 0 && hero < all.Count ? all[hero].Stats.Key : all[0].Stats.Key;
                s.Name = r.Str(64);
                s.IsHuman = r.Bool();
                s.ClientId = r.VarU();
                s.BotDifficulty = (Difficulty)r.U8();
                roster.Add(s);
            }
            int humans = 0, allyBots = 0, foeBots = 0;
            foreach (var s in roster) if (s.IsHuman) humans++; else if (s.Team == 0) allyBots++; else foeBots++;
            req.AllyBots = allyBots; req.FoeBots = foeBots;
            return req;
        }

        // ---- stats --------------------------------------------------------------------------------------------

        public static void WriteStats(ByteWriter w, IReplicaSource src)
        {
            w.U8((byte)MsgType.Stats);
            int n = src.SeatCount;
            w.U8((byte)n);
            for (int i = 0; i < n; i++)
            {
                var s = src.CaptureStats(i);
                w.U8(Quant.Range8(s.Ult, 0f, 100f));
                w.VarU((uint)Mathf.Max(0, s.Kills)); w.VarU((uint)Mathf.Max(0, s.Deaths)); w.VarU((uint)Mathf.Max(0, s.Assists));
                w.VarU((uint)Mathf.Max(0f, s.Dealt)); w.VarU((uint)Mathf.Max(0f, s.Healed));
                w.U16(Quant.Unsigned16(s.AltCooldown, Quant.TimerStep));
                w.U16(Quant.Unsigned16(s.Skill1Cooldown, Quant.TimerStep));
                w.U16(Quant.Unsigned16(s.Skill2Cooldown, Quant.TimerStep));
                w.U16(Quant.Unsigned16(s.FireCooldown, Quant.TimerStep));
            }
        }

        public static void ReadStats(ref ByteReader r, IReplicaTarget target)
        {
            int n = r.U8();
            for (int i = 0; i < n; i++)
            {
                var s = new UnitStatsSnapshot
                {
                    Ult = Quant.FromRange8(r.U8(), 0f, 100f),
                    Kills = (int)r.VarU(), Deaths = (int)r.VarU(), Assists = (int)r.VarU(),
                    Dealt = r.VarU(), Healed = r.VarU(),
                    AltCooldown = Quant.FromUnsigned16(r.U16(), Quant.TimerStep),
                    Skill1Cooldown = Quant.FromUnsigned16(r.U16(), Quant.TimerStep),
                    Skill2Cooldown = Quant.FromUnsigned16(r.U16(), Quant.TimerStep),
                    FireCooldown = Quant.FromUnsigned16(r.U16(), Quant.TimerStep),
                };
                target?.ApplyStats(i, s);
            }
        }

        // ---- events (one reliable batch per snapshot) -----------------------------------------------------------

        static void V3(ByteWriter w, Vector3 v) { w.F32(v.x); w.F32(v.y); w.F32(v.z); }
        static Vector3 V3(ref ByteReader r) => new Vector3(r.F32(), r.F32(), r.F32());

        public static void WriteFx(ByteWriter w, in FxCue c)
        {
            w.U8((byte)EventKind.Fx);
            w.Str(c.Id, 32); V3(w, c.Position); V3(w, c.Target);
            Color32 col = c.Color;
            w.U8(col.r); w.U8(col.g); w.U8(col.b); w.U8(col.a);
            w.F32(c.Size); w.F32(c.Duration); w.VarI(c.UnitIndex);
        }

        static FxCue ReadFx(ref ByteReader r)
        {
            var c = new FxCue { Id = r.Str(32), Position = V3(ref r), Target = V3(ref r) };
            c.Color = new Color32(r.U8(), r.U8(), r.U8(), r.U8());
            c.Size = r.F32(); c.Duration = r.F32(); c.UnitIndex = r.VarI();
            return c;
        }

        public static void WriteSound(ByteWriter w, in SoundCue c)
        {
            w.U8((byte)EventKind.Sound);
            w.Str(c.Id, 32); V3(w, c.Position); w.Bool(c.Spatial); w.VarI(c.OnlyForUnit); w.F32(c.Volume);
        }

        static SoundCue ReadSound(ref ByteReader r) => new SoundCue
        {
            Id = r.Str(32), Position = V3(ref r), Spatial = r.Bool(), OnlyForUnit = r.VarI(), Volume = r.F32(),
        };

        public static void WriteCrater(ByteWriter w, in CraterInfo c)
        {
            w.U8((byte)EventKind.Crater); w.F32(c.X); w.F32(c.Z); w.F32(c.RadiusFlat);
        }

        public static void WriteKill(ByteWriter w, in KillReport k)
        {
            w.U8((byte)EventKind.Kill);
            var res = k.Result;
            w.VarI(res.KillerIndex); w.VarI(res.VictimIndex); w.Bool(res.LamentFallen);
            int ac = res.Assists == null ? 0 : Mathf.Min(res.AssistCount, res.Assists.Length);
            w.U8((byte)ac);
            for (int i = 0; i < ac; i++) w.VarI(res.Assists[i]);
            w.VarI(res.TributeCount); w.VarI(res.KillerStreak);
            w.Str(k.KillerHero, 32); w.Str(k.VictimHero, 32);
            w.VarI(k.KillerTeam); w.VarI(k.VictimTeam);
            V3(w, k.Position);
        }

        static KillReport ReadKill(ref ByteReader r)
        {
            var res = new KillResult { KillerIndex = r.VarI(), VictimIndex = r.VarI(), LamentFallen = r.Bool() };
            int ac = r.U8();
            res.AssistCount = ac;
            res.Assists = new int[ac];
            for (int i = 0; i < ac; i++) res.Assists[i] = r.VarI();
            res.TributeCount = r.VarI(); res.KillerStreak = r.VarI();
            return new KillReport
            {
                Result = res, KillerHero = r.Str(32), VictimHero = r.Str(32), KillerTeam = r.VarI(), VictimTeam = r.VarI(),
                Position = V3(ref r),
            };
        }

        public static void WriteHit(ByteWriter w, in HitEvent h)
        {
            w.U8((byte)EventKind.Hit);
            w.VarI(h.SourceIndex); w.VarI(h.TargetIndex); w.U8((byte)h.Kind); w.F32(h.Amount);
            w.U8((byte)((h.Melee ? 1 : 0) | (h.Ult ? 2 : 0) | (h.Killed ? 4 : 0)));
            w.F32(h.X); w.F32(h.Y); w.F32(h.Z); w.F32(h.Hitstop);
        }

        static HitEvent ReadHit(ref ByteReader r)
        {
            var h = new HitEvent { SourceIndex = r.VarI(), TargetIndex = r.VarI(), Kind = (HitKind)r.U8(), Amount = r.F32() };
            byte f = r.U8();
            h.Melee = (f & 1) != 0; h.Ult = (f & 2) != 0; h.Killed = (f & 4) != 0;
            h.X = r.F32(); h.Y = r.F32(); h.Z = r.F32(); h.Hitstop = r.F32();
            return h;
        }

        public static void WriteMatchEnd(ByteWriter w, int winner)
        {
            w.U8((byte)EventKind.MatchEnd); w.VarI(winner);
        }

        /// <summary>An ability use (unit index, slot): clients raise AbilityUsed so per-hero effects and sounds play.</summary>
        public static void WriteAbility(ByteWriter w, in AbilityReport a)
        {
            w.U8((byte)EventKind.Ability); w.VarI(a.UnitIndex); w.U8((byte)a.Slot);
        }

        public static void WriteAnnouncement(ByteWriter w, string key, int team)
        {
            w.U8((byte)EventKind.Announcement); w.Str(key, 64); w.VarI(team);
        }

        /// <summary>Receiver of a decoded event batch (client).</summary>
        public interface IEventSink
        {
            void Fx(FxCue c);
            void Sound(SoundCue c);
            void Crater(CraterInfo c);
            void Kill(KillReport k);
            void Hit(HitEvent h);
            void MatchEnd(int winner);
            void Announcement(string key, int team);
            void Ability(AbilityReport a);
        }

        /// <summary>Reads every item of an Events message (type byte already consumed).</summary>
        public static void ReadEvents(ref ByteReader r, IEventSink sink)
        {
            while (r.Remaining > 0)
            {
                var k = (EventKind)r.U8();
                switch (k)
                {
                    case EventKind.Fx: sink.Fx(ReadFx(ref r)); break;
                    case EventKind.Sound: sink.Sound(ReadSound(ref r)); break;
                    case EventKind.Crater: sink.Crater(new CraterInfo(r.F32(), r.F32(), r.F32())); break;
                    case EventKind.Kill: sink.Kill(ReadKill(ref r)); break;
                    case EventKind.Hit: sink.Hit(ReadHit(ref r)); break;
                    case EventKind.MatchEnd: sink.MatchEnd(r.VarI()); break;
                    case EventKind.Announcement: { var key = r.Str(64); sink.Announcement(key, r.VarI()); break; }
                    case EventKind.Ability:
                    {
                        int unit = r.VarI();
                        int slot = r.U8();
                        if (slot > (int)AbilitySlot.Passive) throw new NetFormatException("bad ability slot " + slot);
                        sink.Ability(new AbilityReport { UnitIndex = unit, Slot = (AbilitySlot)slot });
                        break;
                    }
                    default: throw new NetFormatException("unknown event " + (int)k);
                }
            }
        }

        // ---- craters for a late joiner ---------------------------------------------------------------------------

        public static void WriteCraters(ByteWriter w, IReadOnlyList<CraterInfo> craters, int start, int count)
        {
            w.U8((byte)MsgType.Craters);
            w.VarU((uint)count);
            for (int i = start; i < start + count; i++) { w.F32(craters[i].X); w.F32(craters[i].Z); w.F32(craters[i].RadiusFlat); }
        }

        public static void ReadCraters(ref ByteReader r, List<CraterInfo> into)
        {
            int n = (int)r.VarU();
            if (n > 4096) throw new NetFormatException("too many craters");
            for (int i = 0; i < n; i++) into.Add(new CraterInfo(r.F32(), r.F32(), r.F32()));
        }

        // ---- voice ----------------------------------------------------------------------------------------------

        /// <summary>
        /// Voice frame. Upstream (client to host) the talker field is ignored; downstream the host fills in the
        /// talker's player id and whether the listener hears it flat (lobby, same group) or positional.
        /// </summary>
        public static void WriteVoice(ByteWriter w, ulong talker, bool flat, ushort seq, byte codec, byte[] data, int offset, int count)
        {
            w.U8((byte)MsgType.Voice);
            w.VarU((uint)talker);
            w.Bool(flat);
            w.U16(seq);
            w.U8(codec);
            w.VarU((uint)count);
            w.Bytes(data, offset, count);
        }

        public struct VoiceFrame
        {
            public ulong Talker;
            public bool Flat;
            public ushort Seq;
            public byte Codec;
            public byte[] Data;
        }

        public static VoiceFrame ReadVoice(ref ByteReader r) => new VoiceFrame
        {
            Talker = r.VarU(), Flat = r.Bool(), Seq = r.U16(), Codec = r.U8(), Data = r.Block(2048),
        };
    }
}
