using System;

namespace Otuken.World
{
    /// <summary>
    /// The 2D part of FastNoiseLite (MIT licence, Jordan Peck, https://github.com/Auburn/FastNoiseLite) that the
    /// ground needs: OpenSimplex2S ("Simplex Smooth" in Godot) with FBm or ridged fractals. Kept bit-for-bit with
    /// the library so heights match the Godot build, which wraps the same code (SPEC 6.3.2). Engine-free.
    /// </summary>
    public sealed class FastNoise
    {
        public enum Fractal { None, FBm, Ridged }

        public int Seed;
        public float Frequency = 0.01f;
        public Fractal FractalType = Fractal.FBm;
        public float Lacunarity = 2f;
        public float Gain = 0.5f;
        int _octaves = 3;
        float _bounding = 1f / 1.75f;

        public FastNoise(int seed, float frequency, int octaves, Fractal fractal = Fractal.FBm)
        {
            Seed = seed; Frequency = frequency; FractalType = fractal; Octaves = octaves;
        }

        public int Octaves
        {
            get => _octaves;
            set
            {
                _octaves = value;
                float gain = MathF.Abs(Gain), amp = gain, ampFractal = 1f;
                for (int i = 1; i < _octaves; i++) { ampFractal += amp; amp *= gain; }
                _bounding = 1f / ampFractal;
            }
        }

        /// <summary>Noise in about [-1, 1], like Godot's get_noise_2d.</summary>
        public float Get(float x, float y)
        {
            x *= Frequency; y *= Frequency;
            const float F2 = 0.5f * (1.7320508075688772f - 1f);   // skew used by the OpenSimplex2 family
            float t = (x + y) * F2;
            x += t; y += t;
            int seed = Seed;
            if (FractalType == Fractal.None) return Single(seed, x, y);
            float sum = 0f, ampl = _bounding;
            for (int i = 0; i < _octaves; i++)
            {
                float n = Single(seed++, x, y);
                sum += FractalType == Fractal.Ridged ? (MathF.Abs(n) * -2f + 1f) * ampl : n * ampl;
                x *= Lacunarity; y *= Lacunarity; ampl *= Gain;
            }
            return sum;
        }

        const int PrimeX = 501125321, PrimeY = 1136930381;
        static readonly float[] Gradients = BuildGradients();

        // 24 directions 15 degrees apart starting at 82.5 degrees, five times over, then eight diagonals.
        static float[] BuildGradients()
        {
            var g = new float[256];
            for (int k = 0; k < 120; k++)
            {
                double a = (82.5 - 15.0 * (k % 24)) * Math.PI / 180.0;
                g[2 * k] = (float)Math.Cos(a); g[2 * k + 1] = (float)Math.Sin(a);
            }
            double[] tail = { 67.5, 22.5, -22.5, -67.5, -112.5, -157.5, 157.5, 112.5 };
            for (int k = 0; k < 8; k++)
            {
                double a = tail[k] * Math.PI / 180.0;
                g[240 + 2 * k] = (float)Math.Cos(a); g[241 + 2 * k] = (float)Math.Sin(a);
            }
            return g;
        }

        static int FastFloor(float f) => f >= 0 ? (int)f : (int)f - 1;

        static float Grad(int seed, int xPrimed, int yPrimed, float xd, float yd)
        {
            unchecked
            {
                int hash = seed ^ xPrimed ^ yPrimed;
                hash *= 0x27d4eb2d;
                hash ^= hash >> 15;
                hash &= 127 << 1;
                return xd * Gradients[hash] + yd * Gradients[hash | 1];
            }
        }

        static float Single(int seed, float x, float y)
        {
            unchecked
            {
                const float SQRT3 = 1.7320508075688772f;
                const float G2 = (3f - SQRT3) / 6f;
                int i = FastFloor(x), j = FastFloor(y);
                float xi = x - i, yi = y - j;
                i *= PrimeX; j *= PrimeY;
                int i1 = i + PrimeX, j1 = j + PrimeY;

                float t = (xi + yi) * G2;
                float x0 = xi - t, y0 = yi - t;
                float a0 = (2f / 3f) - x0 * x0 - y0 * y0;
                float value = a0 * a0 * (a0 * a0) * Grad(seed, i, j, x0, y0);

                float a1 = (2f * (1f - 2f * G2) * (1f / G2 - 2f)) * t + ((-2f * (1f - 2f * G2) * (1f - 2f * G2)) + a0);
                float x1 = x0 - (1f - 2f * G2), y1 = y0 - (1f - 2f * G2);
                value += a1 * a1 * (a1 * a1) * Grad(seed, i1, j1, x1, y1);

                float xmyi = xi - yi;
                if (t > G2)
                {
                    if (xi + xmyi > 1) value += Corner(seed, i + (PrimeX << 1), j + PrimeY, x0 + (3 * G2 - 2), y0 + (3 * G2 - 1));
                    else value += Corner(seed, i, j + PrimeY, x0 + G2, y0 + (G2 - 1));
                    if (yi - xmyi > 1) value += Corner(seed, i + PrimeX, j + (PrimeY << 1), x0 + (3 * G2 - 1), y0 + (3 * G2 - 2));
                    else value += Corner(seed, i + PrimeX, j, x0 + (G2 - 1), y0 + G2);
                }
                else
                {
                    if (xi + xmyi < 0) value += Corner(seed, i - PrimeX, j, x0 + (1 - G2), y0 - G2);
                    else value += Corner(seed, i + PrimeX, j, x0 + (G2 - 1), y0 + G2);
                    if (yi < xmyi) value += Corner(seed, i, j - PrimeY, x0 - G2, y0 - (G2 - 1));
                    else value += Corner(seed, i, j + PrimeY, x0 + G2, y0 + (G2 - 1));
                }
                return value * 18.24196194486065f;
            }
        }

        static float Corner(int seed, int ip, int jp, float x, float y)
        {
            float a = (2f / 3f) - x * x - y * y;
            return a > 0 ? a * a * (a * a) * Grad(seed, ip, jp, x, y) : 0f;
        }
    }
}
