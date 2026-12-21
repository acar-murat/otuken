#include "MapNoise.h"

#include <cmath>

namespace Otuken
{
	namespace
	{
		// Integer maths wraps in uint32 like the library's (C# unchecked / C++ two's complement) without signed overflow.
		constexpr uint32 PrimeX = 501125321u;
		constexpr uint32 PrimeY = 1136930381u;

		struct FGradients
		{
			float G[256];
			FGradients()
			{
				// 24 directions 15 degrees apart starting at 82.5 degrees, five times over, then eight diagonals:
				// exactly FastNoiseLite's Gradients2D table.
				const double Pi = 3.14159265358979323846;
				for (int32 K = 0; K < 120; ++K)
				{
					const double A = (82.5 - 15.0 * (K % 24)) * Pi / 180.0;
					G[2 * K] = static_cast<float>(std::cos(A));
					G[2 * K + 1] = static_cast<float>(std::sin(A));
				}
				const double Tail[8] = { 67.5, 22.5, -22.5, -67.5, -112.5, -157.5, 157.5, 112.5 };
				for (int32 K = 0; K < 8; ++K)
				{
					const double A = Tail[K] * Pi / 180.0;
					G[240 + 2 * K] = static_cast<float>(std::cos(A));
					G[241 + 2 * K] = static_cast<float>(std::sin(A));
				}
			}
		};

		const FGradients& Gradients()
		{
			static const FGradients Table;
			return Table;
		}

		FORCEINLINE int32 FastFloor(float F) { return F >= 0.f ? static_cast<int32>(F) : static_cast<int32>(F) - 1; }

		FORCEINLINE float Grad(int32 Seed, uint32 XPrimed, uint32 YPrimed, float Xd, float Yd)
		{
			uint32 Hash = static_cast<uint32>(Seed) ^ XPrimed ^ YPrimed;
			Hash *= 0x27d4eb2du;
			Hash ^= Hash >> 15; // logical vs arithmetic shift only differs in bits the mask drops
			Hash &= 127u << 1;
			const float* G = Gradients().G;
			return Xd * G[Hash] + Yd * G[Hash | 1u];
		}

		FORCEINLINE float Corner(int32 Seed, uint32 Ip, uint32 Jp, float X, float Y)
		{
			const float A = (2.f / 3.f) - X * X - Y * Y;
			return A > 0.f ? A * A * (A * A) * Grad(Seed, Ip, Jp, X, Y) : 0.f;
		}
	}

	FMapNoise::FMapNoise(int32 InSeed, float InFrequency, int32 InOctaves, EFractal InFractal)
		: Seed(InSeed), Frequency(InFrequency), Octaves(InOctaves), Fractal(InFractal)
	{
		const float G = FMath::Abs(Gain);
		float Amp = G;
		float AmpFractal = 1.f;
		for (int32 I = 1; I < Octaves; ++I)
		{
			AmpFractal += Amp;
			Amp *= G;
		}
		Bounding = 1.f / AmpFractal;
	}

	float FMapNoise::Get(float X, float Y) const
	{
		X *= Frequency;
		Y *= Frequency;
		constexpr float SQRT3 = 1.7320508075688772f;
		constexpr float F2 = 0.5f * (SQRT3 - 1.f);
		const float T = (X + Y) * F2;
		X += T;
		Y += T;
		int32 S = Seed;
		if (Fractal == EFractal::None)
		{
			return Single(S, X, Y);
		}
		float Sum = 0.f;
		float Ampl = Bounding;
		for (int32 I = 0; I < Octaves; ++I)
		{
			const float N = Single(S++, X, Y);
			Sum += Fractal == EFractal::Ridged ? (FMath::Abs(N) * -2.f + 1.f) * Ampl : N * Ampl;
			X *= Lacunarity;
			Y *= Lacunarity;
			Ampl *= Gain;
		}
		return Sum;
	}

	float FMapNoise::Single(int32 InSeed, float X, float Y)
	{
		constexpr float SQRT3 = 1.7320508075688772f;
		constexpr float G2 = (3.f - SQRT3) / 6.f;

		const int32 Fi = FastFloor(X);
		const int32 Fj = FastFloor(Y);
		const float Xi = X - static_cast<float>(Fi);
		const float Yi = Y - static_cast<float>(Fj);
		const uint32 I = static_cast<uint32>(Fi) * PrimeX;
		const uint32 J = static_cast<uint32>(Fj) * PrimeY;
		const uint32 I1 = I + PrimeX;
		const uint32 J1 = J + PrimeY;

		const float T = (Xi + Yi) * G2;
		const float X0 = Xi - T;
		const float Y0 = Yi - T;
		const float A0 = (2.f / 3.f) - X0 * X0 - Y0 * Y0;
		float Value = A0 * A0 * (A0 * A0) * Grad(InSeed, I, J, X0, Y0);

		const float A1 = (2.f * (1.f - 2.f * G2) * (1.f / G2 - 2.f)) * T + ((-2.f * (1.f - 2.f * G2) * (1.f - 2.f * G2)) + A0);
		const float X1 = X0 - (1.f - 2.f * G2);
		const float Y1 = Y0 - (1.f - 2.f * G2);
		Value += A1 * A1 * (A1 * A1) * Grad(InSeed, I1, J1, X1, Y1);

		const float Xmyi = Xi - Yi;
		if (T > G2)
		{
			if (Xi + Xmyi > 1.f) Value += Corner(InSeed, I + (PrimeX << 1), J + PrimeY, X0 + (3.f * G2 - 2.f), Y0 + (3.f * G2 - 1.f));
			else Value += Corner(InSeed, I, J + PrimeY, X0 + G2, Y0 + (G2 - 1.f));
			if (Yi - Xmyi > 1.f) Value += Corner(InSeed, I + PrimeX, J + (PrimeY << 1), X0 + (3.f * G2 - 1.f), Y0 + (3.f * G2 - 2.f));
			else Value += Corner(InSeed, I + PrimeX, J, X0 + (G2 - 1.f), Y0 + G2);
		}
		else
		{
			if (Xi + Xmyi < 0.f) Value += Corner(InSeed, I - PrimeX, J, X0 + (1.f - G2), Y0 - G2);
			else Value += Corner(InSeed, I + PrimeX, J, X0 + (G2 - 1.f), Y0 + G2);
			if (Yi < Xmyi) Value += Corner(InSeed, I, J - PrimeY, X0 - G2, Y0 - (G2 - 1.f));
			else Value += Corner(InSeed, I, J + PrimeY, X0 + G2, Y0 + (G2 - 1.f));
		}
		return Value * 18.24196194486065f;
	}
}
