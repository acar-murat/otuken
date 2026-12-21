using System;

namespace Otuken.Audio
{
    /// <summary>
    /// Procedural fallback sounds, engine-free (SPEC 14.2.1, 14.3.1): an exponential frequency sweep under a
    /// (1 − t)² envelope with a 100-sample attack, mono at 22,050 Hz; and the four-layer footstep.
    /// Used whenever a clip file is missing, so the game is never silent.
    /// </summary>
    public static class Synth
    {
        public const int Rate = SoundTable.SynthRate, Attack = 100;

        public static float[] Sweep(float f0, float f1, float seconds, Wave wave, int rate = Rate)
        {
            int n = Math.Max(1, (int)(seconds * rate));
            var s = new float[n];
            double phase = 0;
            double ratio = f1 / (double)f0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double f = f0 * Math.Pow(ratio, t);
                phase += f / rate;
                double p = phase - Math.Floor(phase);
                double v;
                switch (wave)
                {
                    case Wave.Square: v = p < 0.5 ? 1 : -1; break;
                    case Wave.Saw: v = 2 * p - 1; break;
                    case Wave.Triangle: v = 1 - 4 * Math.Abs(p - 0.5); break;
                    default: v = Math.Sin(2 * Math.PI * p); break;
                }
                double env = (1 - t) * (1 - t);
                if (i < Attack) env *= i / (double)Attack;
                s[i] = (float)(v * env * 0.8);
            }
            return s;
        }

        /// <summary>
        /// One footstep: a sine thump gliding down, low-passed noise with heel-then-toe envelopes, an optional
        /// armour jingle (three partials 2.7-4.7 kHz) and a 150 Hz weight layer for phone speakers.
        /// </summary>
        public static float[] Footstep(StepSpec s, int variant, int seed = FootstepRules.Seed, int rate = Rate)
        {
            var rng = new Random(seed + variant * 7919 + (int)(s.ThumpHz * 13));
            float len = s.Length * (0.92f + 0.16f * (float)rng.NextDouble());
            int n = Math.Max(1, (int)(len * rate));
            var outp = new float[n];
            double phase = 0, low = 0, wphase = 0;
            double toe = 0.35 + 0.15 * rng.NextDouble();       // toe lands this far into the step
            double lp = 0.08 + 0.5 * s.Bright;                  // one-pole low-pass amount: brighter = more open
            double j1 = 2700 + rng.NextDouble() * 400, j2 = 3600 + rng.NextDouble() * 400, j3 = 4300 + rng.NextDouble() * 400;
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double heel = Math.Exp(-t * 18);
                double toeEnv = t < toe ? 0 : Math.Exp(-(t - toe) * 22) * 0.7;
                double f = s.ThumpHz * (1.0 - 0.35 * t);
                phase += f / rate;
                double thump = Math.Sin(2 * Math.PI * phase) * Math.Exp(-t * 9) * s.Thump;
                double noise = rng.NextDouble() * 2 - 1;
                low += (noise - low) * lp;
                double grit = low * (heel + toeEnv) * s.Grit * 1.6;
                double jingle = 0;
                if (s.Jingle > 0)
                {
                    double ts = i / (double)rate;
                    jingle = (Math.Sin(2 * Math.PI * j1 * ts) + Math.Sin(2 * Math.PI * j2 * ts) * 0.7 + Math.Sin(2 * Math.PI * j3 * ts) * 0.5)
                             * Math.Exp(-t * 6) * s.Jingle;
                }
                wphase += 150.0 / rate;
                double weight = Math.Sin(2 * Math.PI * wphase) * Math.Exp(-t * 7) * s.LowWeight;
                double v = thump + grit + jingle + weight;
                if (i < Attack / 2) v *= i / (Attack * 0.5);
                outp[i] = (float)v;
                peak = Math.Max(peak, Math.Abs((float)v));
            }
            if (peak > 0.95f) { float k = 0.95f / peak; for (int i = 0; i < n; i++) outp[i] *= k; }
            return outp;
        }
    }
}
