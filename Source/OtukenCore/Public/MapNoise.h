// The 2D part of FastNoiseLite (MIT licence, Jordan Peck, github.com/Auburn/FastNoiseLite) the ground needs:
// OpenSimplex2S ("Simplex Smooth" in Godot) with FBm or ridged fractals, kept bit-for-bit with the library so
// heights match the Godot build, which wraps the same code (docs/SPEC.md 6.3.2). Same maths as the Unity port.
#pragma once

#include "CoreMinimal.h"

namespace Otuken
{
	class OTUKENCORE_API FMapNoise
	{
	public:
		enum class EFractal : uint8 { None, FBm, Ridged };

		FMapNoise(int32 InSeed, float InFrequency, int32 InOctaves, EFractal InFractal = EFractal::FBm);

		/** Noise in about [-1, 1], like Godot's get_noise_2d (lacunarity 2, gain 0.5, weighted strength 0). */
		float Get(float X, float Y) const;

		int32 GetSeed() const { return Seed; }

	private:
		int32 Seed;
		float Frequency;
		int32 Octaves;
		EFractal Fractal;
		float Lacunarity = 2.f;
		float Gain = 0.5f;
		float Bounding = 1.f;

		static float Single(int32 InSeed, float X, float Y);
	};
}
