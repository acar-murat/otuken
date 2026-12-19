using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// Client side of input traffic (SPEC 11.5, [FIX]): every packet carries the newest stick, aim and held buttons
    /// plus every button press not yet acknowledged by the host, each with the sequence of the command it was
    /// pressed in. A lost packet therefore never loses a press; the host drops repeats by sequence.
    /// </summary>
    public sealed class CommandOutbox
    {
        public const int MaxEdges = 24;

        struct Edge { public uint Seq; public byte Buttons; }

        readonly List<Edge> _edges = new List<Edge>(MaxEdges);
        PlayerCommand _newest;
        uint _seq;

        public uint NewestSequence => _seq;
        public int PendingEdges => _edges.Count;

        /// <summary>Queues the command for this tick; returns its sequence.</summary>
        public uint Push(PlayerCommand cmd)
        {
            cmd.Sequence = ++_seq;
            _newest = cmd;
            if (cmd.Pressed != CommandButtons.None)
            {
                if (_edges.Count >= MaxEdges) _edges.RemoveAt(0);   // a host this far behind has lost the client anyway
                _edges.Add(new Edge { Seq = cmd.Sequence, Buttons = (byte)cmd.Pressed });
            }
            return cmd.Sequence;
        }

        /// <summary>The host has every command up to <paramref name="seq"/>: stop resending those edges.</summary>
        public void Acknowledge(uint seq)
        {
            int n = 0;
            while (n < _edges.Count && _edges[n].Seq <= seq) n++;
            if (n > 0) _edges.RemoveRange(0, n);
        }

        public void Write(ByteWriter w, uint snapshotAck)
        {
            w.U8((byte)MsgType.Command);
            w.VarU(snapshotAck);
            w.VarU(_newest.Sequence);
            w.I8(Quant.Axis8(_newest.MoveX));
            w.I8(Quant.Axis8(_newest.MoveY));
            w.U16(Quant.Angle16(_newest.Yaw));
            w.U16(Quant.Range16(_newest.Pitch, -Quant.PitchMax, Quant.PitchMax));
            w.U8((byte)_newest.Held);
            w.U8((byte)_edges.Count);
            foreach (var e in _edges) { w.VarU(e.Seq); w.U8(e.Buttons); }
        }

        public void Reset() { _edges.Clear(); _seq = 0; _newest = default; }
    }

    /// <summary>
    /// Host side of one remote seat's input: keeps the newest command and merges button edges it has not seen
    /// yet, so <see cref="TryTake"/> returns every press exactly once.
    /// </summary>
    public sealed class CommandInbox
    {
        PlayerCommand _newest;
        CommandButtons _pending;
        uint _lastEdgeSeq;
        bool _has;

        /// <summary>Newest command sequence received (sent back in snapshots as the ack).</summary>
        public uint AckSequence { get; private set; }
        public uint SnapshotAck { get; private set; }

        /// <summary>Reads a command message (type byte already consumed).</summary>
        public void Read(ref ByteReader r)
        {
            uint snapAck = r.VarU();
            uint seq = r.VarU();
            float mx = Quant.FromAxis8(r.I8());
            float my = Quant.FromAxis8(r.I8());
            float yaw = Quant.FromAngle16(r.U16());
            float pitch = Quant.FromRange16(r.U16(), -Quant.PitchMax, Quant.PitchMax);
            var held = (CommandButtons)r.U8();
            int edges = r.U8();
            if (edges > CommandOutbox.MaxEdges) throw new NetFormatException("too many edges");
            uint maxEdge = _lastEdgeSeq;
            for (int i = 0; i < edges; i++)
            {
                uint es = r.VarU();
                var b = (CommandButtons)r.U8();
                if (es > _lastEdgeSeq) { _pending |= b; if (es > maxEdge) maxEdge = es; }
            }
            _lastEdgeSeq = maxEdge;
            if (snapAck > SnapshotAck) SnapshotAck = snapAck;
            if (seq <= AckSequence && _has) return;           // an older packet arriving late: edges were enough
            AckSequence = seq;
            _newest = new PlayerCommand { Sequence = seq, MoveX = mx, MoveY = my, Yaw = yaw, Pitch = pitch, Held = held };
            _has = true;
        }

        /// <summary>Newest state with all edges since the last take merged into Pressed.</summary>
        public bool TryTake(out PlayerCommand cmd)
        {
            cmd = _newest;
            if (!_has) return false;
            cmd.Pressed = _pending;
            _pending = CommandButtons.None;
            return true;
        }

        public void Reset() { _newest = default; _pending = CommandButtons.None; _lastEdgeSeq = 0; _has = false; AckSequence = 0; SnapshotAck = 0; }
    }
}
