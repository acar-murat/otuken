using System;

namespace Otuken.Net
{
    /// <summary>
    /// Voice frame codec seam. Frames are mono 16 kHz PCM, <see cref="NetConst.VoiceFrameSamples"/> samples
    /// (20 ms). TODO(opus): SPEC 12.5 asks for Opus at 16-24 kbit/s with FEC; add an OpusVoiceCodec (Concentus,
    /// managed, or a native binding) with Id 3 once the library is vendored, and make it the default.
    /// </summary>
    public interface IVoiceCodec
    {
        /// <summary>Wire id (one byte in every voice frame) so mixed builds can still decode or skip.</summary>
        byte Id { get; }
        int MaxEncodedBytes(int samples);
        /// <summary>Encodes samples in -1..1; returns the bytes written to dst.</summary>
        int Encode(float[] pcm, int offset, int count, byte[] dst);
        /// <summary>Decodes into pcm; returns the samples written.</summary>
        int Decode(byte[] src, int offset, int count, float[] pcm);
    }

    public static class VoiceCodecs
    {
        public const byte MuLawId = 1, AdpcmId = 2;

        /// <summary>Default codec: IMA ADPCM, 4 bits a sample = 64 kbit/s at 16 kHz.</summary>
        public static IVoiceCodec CreateDefault() => new AdpcmCodec();

        public static IVoiceCodec Create(byte id)
        {
            switch (id)
            {
                case MuLawId: return new MuLawCodec();
                case AdpcmId: return new AdpcmCodec();
                default: return null;
            }
        }

        internal static short ToPcm16(float v)
        {
            if (float.IsNaN(v)) return 0;
            int s = (int)MathF.Round(v * 32767f);
            return (short)(s > 32767 ? 32767 : s < -32768 ? -32768 : s);
        }
    }

    /// <summary>G.711 mu-law (mu = 255), one byte a sample: Godot's codec (SPEC 12.4), kept as a fallback.</summary>
    public sealed class MuLawCodec : IVoiceCodec
    {
        const int Bias = 0x84, Clip = 32635;

        public byte Id => VoiceCodecs.MuLawId;
        public int MaxEncodedBytes(int samples) => samples;

        public static byte EncodeSample(short pcm)
        {
            int s = pcm;
            int sign = (s >> 8) & 0x80;
            if (sign != 0) s = -s;
            if (s > Clip) s = Clip;
            s += Bias;
            int exponent = 7;
            for (int mask = 0x4000; (s & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
            int mantissa = (s >> (exponent + 3)) & 0x0F;
            return (byte)~(sign | (exponent << 4) | mantissa);
        }

        public static short DecodeSample(byte u)
        {
            u = (byte)~u;
            int sign = u & 0x80, exponent = (u >> 4) & 7, mantissa = u & 0x0F;
            int s = ((mantissa << 3) + Bias) << exponent;
            s -= Bias;
            return (short)(sign != 0 ? -s : s);
        }

        public int Encode(float[] pcm, int offset, int count, byte[] dst)
        {
            for (int i = 0; i < count; i++) dst[i] = EncodeSample(VoiceCodecs.ToPcm16(pcm[offset + i]));
            return count;
        }

        public int Decode(byte[] src, int offset, int count, float[] pcm)
        {
            int n = Math.Min(count, pcm.Length);
            for (int i = 0; i < n; i++) pcm[i] = DecodeSample(src[offset + i]) / 32768f;
            return n;
        }
    }

    /// <summary>
    /// IMA ADPCM, 4 bits a sample. Every frame starts with its own predictor (int16) and step index (byte), so a
    /// lost frame never corrupts the next one. 20 ms = 3 + 160 bytes.
    /// </summary>
    public sealed class AdpcmCodec : IVoiceCodec
    {
        static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };
        static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
            4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
            22385, 24623, 27086, 29794, 32767,
        };

        int _predictor, _index;   // encoder state carried between frames (decoder resets per frame)

        public byte Id => VoiceCodecs.AdpcmId;
        public int MaxEncodedBytes(int samples) => 3 + (samples + 1) / 2;

        public int Encode(float[] pcm, int offset, int count, byte[] dst)
        {
            dst[0] = (byte)_predictor; dst[1] = (byte)(_predictor >> 8); dst[2] = (byte)_index;
            int o = 3;
            for (int i = 0; i < count; i++)
            {
                int nib = EncodeNibble(VoiceCodecs.ToPcm16(pcm[offset + i]), ref _predictor, ref _index);
                if ((i & 1) == 0) dst[o] = (byte)nib;
                else dst[o++] |= (byte)(nib << 4);
            }
            if ((count & 1) != 0) o++;
            return o;
        }

        public int Decode(byte[] src, int offset, int count, float[] pcm)
        {
            if (count < 3) return 0;
            int predictor = (short)(src[offset] | (src[offset + 1] << 8));
            int index = Math.Min((int)src[offset + 2], StepTable.Length - 1);
            int n = 0;
            for (int i = 3; i < count && n < pcm.Length; i++)
            {
                byte b = src[offset + i];
                pcm[n++] = DecodeNibble(b & 0x0F, ref predictor, ref index) / 32768f;
                if (n < pcm.Length) pcm[n++] = DecodeNibble(b >> 4, ref predictor, ref index) / 32768f;
            }
            return n;
        }

        static int EncodeNibble(int sample, ref int predictor, ref int index)
        {
            int step = StepTable[index];
            int diff = sample - predictor;
            int nib = 0;
            if (diff < 0) { nib = 8; diff = -diff; }
            int delta = step >> 3;
            if (diff >= step) { nib |= 4; diff -= step; delta += step; }
            step >>= 1;
            if (diff >= step) { nib |= 2; diff -= step; delta += step; }
            step >>= 1;
            if (diff >= step) { nib |= 1; delta += step; }
            predictor += (nib & 8) != 0 ? -delta : delta;
            predictor = Clamp16(predictor);
            index = Math.Max(0, Math.Min(StepTable.Length - 1, index + IndexTable[nib]));
            return nib;
        }

        static int DecodeNibble(int nib, ref int predictor, ref int index)
        {
            int step = StepTable[index];
            int delta = step >> 3;
            if ((nib & 4) != 0) delta += step;
            if ((nib & 2) != 0) delta += step >> 1;
            if ((nib & 1) != 0) delta += step >> 2;
            predictor += (nib & 8) != 0 ? -delta : delta;
            predictor = Clamp16(predictor);
            index = Math.Max(0, Math.Min(StepTable.Length - 1, index + IndexTable[nib]));
            return predictor;
        }

        static int Clamp16(int v) => v > 32767 ? 32767 : v < -32768 ? -32768 : v;
    }
}
