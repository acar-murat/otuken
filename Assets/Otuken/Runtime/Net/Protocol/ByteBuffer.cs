using System;
using System.Text;

namespace Otuken.Net
{
    /// <summary>Thrown by <see cref="ByteReader"/> on a short or malformed packet; the packet is dropped.</summary>
    public sealed class NetFormatException : Exception
    {
        public NetFormatException(string message) : base(message) { }
    }

    /// <summary>Little-endian packet writer over a reusable, growing buffer (no allocation once warmed up).</summary>
    public sealed class ByteWriter
    {
        byte[] _buf;
        public int Length { get; private set; }
        public byte[] Buffer => _buf;

        public ByteWriter(int capacity = 256) { _buf = new byte[Math.Max(16, capacity)]; }

        public void Reset() => Length = 0;

        public byte[] ToArray()
        {
            var a = new byte[Length];
            System.Buffer.BlockCopy(_buf, 0, a, 0, Length);
            return a;
        }

        void Ensure(int more)
        {
            if (Length + more <= _buf.Length) return;
            int n = _buf.Length * 2;
            while (n < Length + more) n *= 2;
            Array.Resize(ref _buf, n);
        }

        public void U8(byte v) { Ensure(1); _buf[Length++] = v; }
        public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);
        public void I8(sbyte v) => U8((byte)v);

        public void U16(ushort v) { Ensure(2); _buf[Length++] = (byte)v; _buf[Length++] = (byte)(v >> 8); }
        public void I16(short v) => U16((ushort)v);

        public void U32(uint v)
        {
            Ensure(4);
            _buf[Length++] = (byte)v; _buf[Length++] = (byte)(v >> 8);
            _buf[Length++] = (byte)(v >> 16); _buf[Length++] = (byte)(v >> 24);
        }

        public void I32(int v) => U32((uint)v);
        public void U64(ulong v) { U32((uint)v); U32((uint)(v >> 32)); }

        public void F32(float v) => U32((uint)BitConverter.SingleToInt32Bits(v));

        /// <summary>7-bit variable-length unsigned integer.</summary>
        public void VarU(uint v)
        {
            while (v >= 0x80) { U8((byte)(v | 0x80)); v >>= 7; }
            U8((byte)v);
        }

        /// <summary>Zig-zag signed variable-length integer.</summary>
        public void VarI(int v) => VarU((uint)((v << 1) ^ (v >> 31)));

        public void Bytes(byte[] src, int offset, int count)
        {
            Ensure(count);
            System.Buffer.BlockCopy(src, offset, _buf, Length, count);
            Length += count;
        }

        /// <summary>Length-prefixed byte block (null is written as empty).</summary>
        public void Block(byte[] src)
        {
            int n = src?.Length ?? 0;
            VarU((uint)n);
            if (n > 0) Bytes(src, 0, n);
        }

        /// <summary>UTF-8 string with a byte-length prefix, cut to <paramref name="maxBytes"/>.</summary>
        public void Str(string s, int maxBytes = 1024)
        {
            if (string.IsNullOrEmpty(s)) { VarU(0); return; }
            int n = Encoding.UTF8.GetByteCount(s);
            if (n > maxBytes)
            {
                var all = Encoding.UTF8.GetBytes(s);
                n = maxBytes;
                while (n > 0 && (all[n] & 0xC0) == 0x80) n--;   // never split a UTF-8 sequence
                VarU((uint)n);
                Bytes(all, 0, n);
                return;
            }
            VarU((uint)n);
            Ensure(n);
            Encoding.UTF8.GetBytes(s, 0, s.Length, _buf, Length);
            Length += n;
        }
    }

    /// <summary>Bounds-checked little-endian reader. Throws <see cref="NetFormatException"/> on short data.</summary>
    public struct ByteReader
    {
        readonly byte[] _buf;
        readonly int _end;
        int _pos;

        public ByteReader(byte[] buffer, int offset, int count)
        {
            _buf = buffer ?? Array.Empty<byte>();
            _pos = offset;
            _end = Math.Min(_buf.Length, offset + count);
        }

        public ByteReader(byte[] buffer) : this(buffer, 0, buffer?.Length ?? 0) { }

        public int Remaining => _end - _pos;
        public int Position => _pos;

        void Need(int n)
        {
            if (_pos + n > _end) throw new NetFormatException("packet too short");
        }

        public byte U8() { Need(1); return _buf[_pos++]; }
        public bool Bool() => U8() != 0;
        public sbyte I8() => (sbyte)U8();

        public ushort U16()
        {
            Need(2);
            int v = _buf[_pos] | (_buf[_pos + 1] << 8);
            _pos += 2;
            return (ushort)v;
        }

        public short I16() => (short)U16();

        public uint U32()
        {
            Need(4);
            uint v = (uint)(_buf[_pos] | (_buf[_pos + 1] << 8) | (_buf[_pos + 2] << 16) | (_buf[_pos + 3] << 24));
            _pos += 4;
            return v;
        }

        public int I32() => (int)U32();
        public ulong U64() { ulong lo = U32(); ulong hi = U32(); return lo | (hi << 32); }
        public float F32() => BitConverter.Int32BitsToSingle((int)U32());

        public uint VarU()
        {
            uint v = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = U8();
                v |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return v;
            }
            throw new NetFormatException("varint too long");
        }

        public int VarI() { uint u = VarU(); return (int)(u >> 1) ^ -(int)(u & 1); }

        public byte[] Block(int max = 65536)
        {
            int n = (int)VarU();
            if (n > max) throw new NetFormatException("block too long");
            Need(n);
            var a = new byte[n];
            System.Buffer.BlockCopy(_buf, _pos, a, 0, n);
            _pos += n;
            return a;
        }

        /// <summary>Copies the next <paramref name="count"/> bytes into dst.</summary>
        public void Bytes(byte[] dst, int offset, int count)
        {
            Need(count);
            System.Buffer.BlockCopy(_buf, _pos, dst, offset, count);
            _pos += count;
        }

        public string Str(int maxBytes = 1024)
        {
            int n = (int)VarU();
            if (n > maxBytes) throw new NetFormatException("string too long");
            Need(n);
            var s = Encoding.UTF8.GetString(_buf, _pos, n);
            _pos += n;
            return s;
        }
    }
}
