using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// One quantised snapshot: match time, every unit as <see cref="SnapshotCodec.Fields"/> integers, the mode's
    /// objective bytes and the live projectiles and summons. Frames are pooled by <see cref="SnapshotHistory"/>.
    /// </summary>
    public sealed class SnapshotFrame
    {
        public uint Seq;
        public float Time;
        public int UnitCount;
        public int[] Units = new int[NetConst.MaxPlayers * 2 * SnapshotCodec.Fields];
        public byte[] Objective;
        public bool HasEntities;
        public readonly List<ProjectileSnapshot> Projectiles = new List<ProjectileSnapshot>(32);
        public readonly List<SummonSnapshot> Summons = new List<SummonSnapshot>(8);

        public void EnsureUnits(int count)
        {
            int need = count * SnapshotCodec.Fields;
            if (Units.Length < need) Array.Resize(ref Units, need);
            UnitCount = count;
        }

        public void CopyFrom(SnapshotFrame o)
        {
            Seq = o.Seq; Time = o.Time;
            EnsureUnits(o.UnitCount);
            Array.Copy(o.Units, Units, o.UnitCount * SnapshotCodec.Fields);
            Objective = o.Objective;
            HasEntities = o.HasEntities;
            Projectiles.Clear(); Projectiles.AddRange(o.Projectiles);
            Summons.Clear(); Summons.AddRange(o.Summons);
        }
    }

    /// <summary>Ring of recent frames keyed by sequence (host: what was sent; client: what was received).</summary>
    public sealed class SnapshotHistory
    {
        readonly SnapshotFrame[] _ring;
        /// <summary>Decode target, so a delta can be read before its slot (maybe the baseline's) is reused.</summary>
        internal readonly SnapshotFrame Scratch = new SnapshotFrame();

        public SnapshotHistory(int size = NetConst.SnapshotHistory)
        {
            _ring = new SnapshotFrame[size];
            for (int i = 0; i < size; i++) _ring[i] = new SnapshotFrame();
        }

        /// <summary>The slot a new frame with this sequence will occupy (overwrites the oldest).</summary>
        public SnapshotFrame Slot(uint seq)
        {
            var f = _ring[seq % (uint)_ring.Length];
            f.Seq = seq;
            return f;
        }

        public SnapshotFrame Find(uint seq)
        {
            if (seq == 0) return null;
            var f = _ring[seq % (uint)_ring.Length];
            return f.Seq == seq ? f : null;
        }

        public void Clear()
        {
            foreach (var f in _ring) f.Seq = 0;
        }
    }

    /// <summary>
    /// Snapshot quantisation and delta packing (SPEC 11.5). Each unit's 17 fields are quantised; a unit is sent as a
    /// change mask against the client's last acknowledged frame plus only the changed fields, so a still unit costs
    /// one byte. Projectiles and summons are short-lived and always sent whole.
    /// </summary>
    public static class SnapshotCodec
    {
        public const int Fields = 17;
        // field indices
        public const int FX = 0, FY = 1, FZ = 2, FYaw = 3, FPitch = 4, FHealth = 5, FState = 6, FVelX = 7, FVelZ = 8;
        public const int FFelt = 9, FStun = 10, FInvuln = 11, FAttack = 12, FRespawn = 13, FArmour = 14, FShield = 15, FOver = 16;

        const byte FlagObjective = 1, FlagEntities = 2;

        // FState packs alive (1 bit), ghost code (3 bits) and disguise hero (8 bits): always fits 16 bits.
        static bool IsByteField(int f) => f == FPitch;

        public static void Quantize(in UnitSnapshot s, int[] dst, int o)
        {
            dst[o + FX] = Quant.Range16(s.X, Quant.PosMinXZ, Quant.PosMaxXZ);
            dst[o + FY] = Quant.Range16(s.Y, Quant.PosMinY, Quant.PosMaxY);
            dst[o + FZ] = Quant.Range16(s.Z, Quant.PosMinXZ, Quant.PosMaxXZ);
            dst[o + FYaw] = Quant.Angle16(s.Yaw);
            dst[o + FPitch] = Quant.Range8(s.Pitch, -Quant.PitchMax, Quant.PitchMax);
            dst[o + FHealth] = Quant.Unsigned16(s.Health, Quant.PoolStep);
            dst[o + FState] = (s.Alive ? 1 : 0) | ((s.GhostCode & 7) << 1) | (s.DisguiseHero << 4);
            dst[o + FVelX] = (ushort)Quant.Signed16(s.VelX, Quant.VelStep);
            dst[o + FVelZ] = (ushort)Quant.Signed16(s.VelZ, Quant.VelStep);
            dst[o + FFelt] = Quant.Unsigned16(s.FeltShield, Quant.TimerStep);
            dst[o + FStun] = Quant.Unsigned16(s.Stun, Quant.TimerStep);
            dst[o + FInvuln] = Quant.Unsigned16(s.Invuln, Quant.TimerStep);
            dst[o + FAttack] = s.AttackCounter;
            dst[o + FRespawn] = Quant.Unsigned16(s.RespawnTimer, Quant.TimerStep);
            dst[o + FArmour] = Quant.Unsigned16(s.Armour, Quant.PoolStep);
            dst[o + FShield] = Quant.Unsigned16(s.Shield, Quant.PoolStep);
            dst[o + FOver] = Quant.Unsigned16(s.Overhealth, Quant.PoolStep);
        }

        public static UnitSnapshot Dequantize(int[] src, int o)
        {
            int state = src[o + FState];
            return new UnitSnapshot
            {
                X = Quant.FromRange16(src[o + FX], Quant.PosMinXZ, Quant.PosMaxXZ),
                Y = Quant.FromRange16(src[o + FY], Quant.PosMinY, Quant.PosMaxY),
                Z = Quant.FromRange16(src[o + FZ], Quant.PosMinXZ, Quant.PosMaxXZ),
                Yaw = Quant.FromAngle16(src[o + FYaw]),
                Pitch = Quant.FromRange8(src[o + FPitch], -Quant.PitchMax, Quant.PitchMax),
                Health = Quant.FromUnsigned16(src[o + FHealth], Quant.PoolStep),
                Alive = (state & 1) != 0,
                GhostCode = (byte)((state >> 1) & 7),
                DisguiseHero = (byte)((state >> 4) & 0xFF),
                VelX = Quant.FromSigned16(src[o + FVelX], Quant.VelStep),
                VelZ = Quant.FromSigned16(src[o + FVelZ], Quant.VelStep),
                FeltShield = Quant.FromUnsigned16(src[o + FFelt], Quant.TimerStep),
                Stun = Quant.FromUnsigned16(src[o + FStun], Quant.TimerStep),
                Invuln = Quant.FromUnsigned16(src[o + FInvuln], Quant.TimerStep),
                AttackCounter = (ushort)src[o + FAttack],
                RespawnTimer = Quant.FromUnsigned16(src[o + FRespawn], Quant.TimerStep),
                Armour = Quant.FromUnsigned16(src[o + FArmour], Quant.PoolStep),
                Shield = Quant.FromUnsigned16(src[o + FShield], Quant.PoolStep),
                Overhealth = Quant.FromUnsigned16(src[o + FOver], Quant.PoolStep),
            };
        }

        /// <summary>
        /// Writes a snapshot message. <paramref name="baseline"/> is the newest frame the client acknowledged (null
        /// sends everything); <paramref name="commandAck"/> is the newest command sequence the host has from this
        /// client, so it can stop resending button edges.
        /// </summary>
        public static void Write(ByteWriter w, SnapshotFrame f, SnapshotFrame baseline, uint commandAck)
        {
            if (baseline != null && baseline.UnitCount != f.UnitCount) baseline = null;
            w.U8((byte)MsgType.Snapshot);
            w.VarU(f.Seq);
            w.VarU(baseline?.Seq ?? 0);
            w.VarU(commandAck);
            w.F32(f.Time);
            w.U8((byte)f.UnitCount);
            for (int u = 0; u < f.UnitCount; u++)
            {
                int o = u * Fields;
                uint mask = 0;
                for (int i = 0; i < Fields; i++)
                    if (baseline == null || baseline.Units[o + i] != f.Units[o + i]) mask |= 1u << i;
                w.VarU(mask);
                for (int i = 0; i < Fields; i++)
                {
                    if ((mask & (1u << i)) == 0) continue;
                    if (IsByteField(i)) w.U8((byte)f.Units[o + i]); else w.U16((ushort)f.Units[o + i]);
                }
            }
            bool objective = f.Objective != null && (baseline == null || !SameBytes(baseline.Objective, f.Objective));
            byte flags = (byte)((objective ? FlagObjective : 0) | (f.HasEntities ? FlagEntities : 0));
            w.U8(flags);
            if (objective) w.Block(f.Objective);
            if (f.HasEntities)
            {
                w.VarU((uint)f.Projectiles.Count);
                foreach (var p in f.Projectiles)
                {
                    w.U16((ushort)p.Id);
                    w.U8((byte)(p.Source + 1));
                    w.U8((byte)p.Kind);
                    w.U16(Quant.Range16(p.X, Quant.PosMinXZ, Quant.PosMaxXZ));
                    w.U16(Quant.Range16(p.Y, Quant.PosMinY, Quant.PosMaxY));
                    w.U16(Quant.Range16(p.Z, Quant.PosMinXZ, Quant.PosMaxXZ));
                    w.I16(Quant.Signed16(p.VelX, Quant.VelStep));
                    w.I16(Quant.Signed16(p.VelY, Quant.VelStep));
                    w.I16(Quant.Signed16(p.VelZ, Quant.VelStep));
                }
                w.VarU((uint)f.Summons.Count);
                foreach (var s in f.Summons)
                {
                    w.U16((ushort)s.Id);
                    w.U8((byte)s.Owner);
                    w.U8((byte)s.Kind);
                    w.U16(Quant.Range16(s.X, Quant.PosMinXZ, Quant.PosMaxXZ));
                    w.U16(Quant.Range16(s.Z, Quant.PosMinXZ, Quant.PosMaxXZ));
                    w.U16(Quant.Angle16(s.Yaw));
                }
            }
        }

        public enum ReadResult { Ok, Stale, MissingBaseline }

        /// <summary>
        /// Reads a snapshot message (type byte already consumed) into a frame of <paramref name="history"/>.
        /// Frames older than <paramref name="newestSeq"/> are stale; a delta whose baseline is no longer in the
        /// history is dropped (the host falls back to a full frame once acks stop advancing).
        /// </summary>
        public static ReadResult Read(ref ByteReader r, SnapshotHistory history, uint newestSeq, out SnapshotFrame frame, out uint commandAck)
        {
            frame = null;
            uint seq = r.VarU();
            uint baseSeq = r.VarU();
            commandAck = r.VarU();
            if (seq <= newestSeq) return ReadResult.Stale;
            SnapshotFrame baseline = null;
            if (baseSeq != 0)
            {
                baseline = history.Find(baseSeq);
                if (baseline == null) return ReadResult.MissingBaseline;
            }
            float time = r.F32();
            int count = r.U8();
            if (baseline != null && baseline.UnitCount != count) return ReadResult.MissingBaseline;

            // Decode into a scratch frame first: the slot for seq may be the baseline's slot.
            var f = history.Scratch;
            f.Seq = seq; f.Time = time;
            f.EnsureUnits(count);
            for (int u = 0; u < count; u++)
            {
                int o = u * Fields;
                uint mask = r.VarU();
                for (int i = 0; i < Fields; i++)
                {
                    if ((mask & (1u << i)) != 0) f.Units[o + i] = IsByteField(i) ? r.U8() : r.U16();
                    else f.Units[o + i] = baseline != null ? baseline.Units[o + i] : 0;
                }
            }
            byte flags = r.U8();
            f.Objective = (flags & FlagObjective) != 0 ? r.Block() : baseline?.Objective;
            f.HasEntities = (flags & FlagEntities) != 0;
            f.Projectiles.Clear(); f.Summons.Clear();
            if (f.HasEntities)
            {
                int np = (int)r.VarU();
                if (np > 1024) throw new NetFormatException("too many projectiles");
                for (int i = 0; i < np; i++)
                {
                    f.Projectiles.Add(new ProjectileSnapshot
                    {
                        Id = r.U16(),
                        Source = r.U8() - 1,
                        Kind = (ProjectileKind)r.U8(),
                        X = Quant.FromRange16(r.U16(), Quant.PosMinXZ, Quant.PosMaxXZ),
                        Y = Quant.FromRange16(r.U16(), Quant.PosMinY, Quant.PosMaxY),
                        Z = Quant.FromRange16(r.U16(), Quant.PosMinXZ, Quant.PosMaxXZ),
                        VelX = Quant.FromSigned16(r.I16(), Quant.VelStep),
                        VelY = Quant.FromSigned16(r.I16(), Quant.VelStep),
                        VelZ = Quant.FromSigned16(r.I16(), Quant.VelStep),
                    });
                }
                int ns = (int)r.VarU();
                if (ns > 256) throw new NetFormatException("too many summons");
                for (int i = 0; i < ns; i++)
                {
                    f.Summons.Add(new SummonSnapshot
                    {
                        Id = r.U16(),
                        Owner = r.U8(),
                        Kind = (SummonKind)r.U8(),
                        X = Quant.FromRange16(r.U16(), Quant.PosMinXZ, Quant.PosMaxXZ),
                        Z = Quant.FromRange16(r.U16(), Quant.PosMinXZ, Quant.PosMaxXZ),
                        Yaw = Quant.FromAngle16(r.U16()),
                    });
                }
            }
            frame = history.Slot(seq);
            frame.CopyFrom(f);
            return ReadResult.Ok;
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
