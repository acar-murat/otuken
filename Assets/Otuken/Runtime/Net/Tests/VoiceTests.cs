using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Otuken.Net.Tests
{
    public class VoiceTests
    {
        [Test]
        public void Routing_30MetreRange_GroupAndLobbyAreFlat()
        {
            Assert.AreEqual(VoiceRoute.Spatial, VoiceRouting.Route(true, false, 0, 0, 29.9f, 0));
            Assert.AreEqual(VoiceRoute.Spatial, VoiceRouting.Route(true, false, 0, 0, 18f, 24f), "exactly 30 m is heard");
            Assert.AreEqual(VoiceRoute.None, VoiceRouting.Route(true, false, 0, 0, 30.1f, 0));
            Assert.AreEqual(VoiceRoute.Flat, VoiceRouting.Route(true, true, 0, 0, 100f, 0), "group mates always hear");
            Assert.AreEqual(VoiceRoute.Flat, VoiceRouting.Route(false, false, 0, 0, 100f, 0), "lobby: everyone");
            Assert.AreEqual(NetConst.VoiceRange, 30f);
        }

        [Test]
        public void Gain_InverseDistance_Ref6_SilentPast30()
        {
            Assert.AreEqual(1f, VoiceRouting.Gain(3f));
            Assert.AreEqual(0.5f, VoiceRouting.Gain(12f), 1e-6f);
            Assert.AreEqual(0.2f, VoiceRouting.Gain(30f), 1e-6f);
            Assert.AreEqual(0f, VoiceRouting.Gain(30.01f));
        }

        static float[] Sine(int n, float freq, float amp)
        {
            var x = new float[n];
            for (int i = 0; i < n; i++) x[i] = amp * MathF.Sin(2f * MathF.PI * freq * i / NetConst.VoiceSampleRate);
            return x;
        }

        static double Snr(float[] a, float[] b, int n, int skip = 0)
        {
            double sig = 0, err = 0;
            for (int i = skip; i < n; i++) { sig += a[i] * a[i]; err += (a[i] - b[i]) * (a[i] - b[i]); }
            return 10 * Math.Log10(sig / Math.Max(err, 1e-12));
        }

        [Test]
        public void MuLaw_RoundTripsWithinCompandingError()
        {
            var codec = new MuLawCodec();
            var pcm = Sine(NetConst.VoiceFrameSamples, 440f, 0.5f);
            var enc = new byte[codec.MaxEncodedBytes(pcm.Length)];
            int n = codec.Encode(pcm, 0, pcm.Length, enc);
            Assert.AreEqual(320, n);
            var dec = new float[320];
            codec.Decode(enc, 0, n, dec);
            Assert.Greater(Snr(pcm, dec, 320), 30.0);
            Assert.AreEqual(0, MuLawCodec.DecodeSample(MuLawCodec.EncodeSample(0)), 8);
        }

        [Test]
        public void Adpcm_FrameIs163Bytes_AndKeepsSpeechBandQuality()
        {
            var codec = new AdpcmCodec();
            var pcm = Sine(NetConst.VoiceFrameSamples * 4, 300f, 0.4f);
            var enc = new byte[codec.MaxEncodedBytes(NetConst.VoiceFrameSamples)];
            var dec = new float[NetConst.VoiceFrameSamples];
            var all = new float[pcm.Length];
            var decoder = new AdpcmCodec();
            for (int f = 0; f < 4; f++)
            {
                int n = codec.Encode(pcm, f * 320, 320, enc);
                Assert.AreEqual(163, n, "3 header bytes + 160 nibble pairs");
                Assert.AreEqual(320, decoder.Decode(enc, 0, n, dec));
                Array.Copy(dec, 0, all, f * 320, 320);
            }
            Assert.Greater(Snr(pcm, all, pcm.Length, 40), 20.0);
        }

        [Test]
        public void Adpcm_LostFrameDoesNotBreakTheNext()
        {
            var codec = new AdpcmCodec();
            var pcm = Sine(960, 500f, 0.5f);
            var enc = new byte[163];
            var dec = new float[320];
            codec.Encode(pcm, 0, 320, enc);
            codec.Encode(pcm, 320, 320, enc);          // frame 2 lost on the way
            int n = codec.Encode(pcm, 640, 320, enc);
            new AdpcmCodec().Decode(enc, 0, n, dec);   // a fresh decoder still reads frame 3
            var want = new float[320];
            Array.Copy(pcm, 640, want, 0, 320);
            Assert.Greater(Snr(want, dec, 320), 20.0);
        }

        [Test]
        public void Codecs_AreFoundByWireId()
        {
            Assert.IsInstanceOf<MuLawCodec>(VoiceCodecs.Create(VoiceCodecs.MuLawId));
            Assert.IsInstanceOf<AdpcmCodec>(VoiceCodecs.Create(VoiceCodecs.AdpcmId));
            Assert.IsNull(VoiceCodecs.Create(3), "Opus is a TODO: unknown ids are skipped");
            Assert.AreEqual(VoiceCodecs.AdpcmId, VoiceCodecs.CreateDefault().Id);
        }

        [Test]
        public void JitterBuffer_ReordersBuffersAndSkipsLosses()
        {
            var j = new VoiceJitterBuffer<string> { Depth = 3 };
            j.Push(11, "b"); j.Push(10, "a");
            Assert.IsNull(j.Pop(), "still buffering");
            j.Push(13, "d");
            Assert.AreEqual("a", j.Pop());
            Assert.AreEqual("b", j.Pop());
            Assert.IsNull(j.Pop(), "12 was lost: silence");
            j.Push(11, "late");
            Assert.AreEqual("d", j.Pop());
            Assert.IsNull(j.Pop(), "talker stopped");
        }

        [Test]
        public void JitterBuffer_SurvivesSequenceWrap()
        {
            var j = new VoiceJitterBuffer<string> { Depth = 2 };
            j.Push(65535, "x"); j.Push(0, "y");
            Assert.AreEqual("x", j.Pop());
            j.Push(1, "z");
            Assert.AreEqual("y", j.Pop());
            Assert.AreEqual("z", j.Pop());
        }

        [Test]
        public void Gate_OpensOnSpeech_HoldsForTheHang_ThenCloses()
        {
            var g = new VoiceGate { Suppression = 1, Sensitivity = 1f };
            for (int i = 0; i < 50; i++) g.Step(0.004f, 0.02f);          // room noise
            Assert.IsFalse(g.Open);
            Assert.IsTrue(g.Step(0.3f, 0.02f), "speech opens the gate");
            for (int i = 0; i < 15; i++) g.Step(0.004f, 0.02f);          // 0.3 s < 0.35 s hang
            Assert.IsTrue(g.Open);
            for (int i = 0; i < 5; i++) g.Step(0.004f, 0.02f);
            Assert.IsFalse(g.Open);
            Assert.That(g.Floor, Is.InRange(0.002f, 0.2f));
            Assert.AreEqual(0.025f, new VoiceGate { Sensitivity = 1f }.Threshold, 1e-6f);
        }

        [Test]
        public void Resampler_48kStereo_To16kMono()
        {
            var rs = new VoiceResampler();
            var outp = new List<float>();
            var input = new float[480 * 2];
            for (int i = 0; i < 480; i++) { input[i * 2] = 0.5f; input[i * 2 + 1] = 0.5f; }
            for (int k = 0; k < 10; k++) rs.Process(input, 480, 2, 48000, outp);   // 100 ms
            Assert.AreEqual(1600, outp.Count, 2);
            Assert.AreEqual(0.5f, outp[outp.Count - 1], 1e-5f);
        }
    }
}
