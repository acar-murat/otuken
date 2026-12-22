// The ground of one map (docs/SPEC.md 6.3, 3.12): base_height in the exact Godot step order, a 0.5 m height grid
// that craters edit, bilinear sampling, polyline helpers and the bush concealment rule. Rule space metres.
// Port of Godot scripts/steppe.gd and world.gd:131-140. Terrain mesh, collision, nav, props and the cart read this.
#pragma once

#include "CoreMinimal.h"
#include "MapCatalog.h"
#include "MapNoise.h"

namespace Otuken
{
	/** A crater as replicated: where and how wide at the surface (the dig is deterministic from this). */
	struct FCraterEvent
	{
		float X = 0.f, Z = 0.f, RadiusFlat = 0.f;
	};

	/** Grid cells (inclusive) a dig touched. Empty when X1 < X0. */
	struct FCellSpan
	{
		int32 X0 = 0, Z0 = 0, X1 = -1, Z1 = -1;
		bool IsEmpty() const { return X1 < X0 || Z1 < Z0; }
	};

	class OTUKENCORE_API FHeightField
	{
	public:
		static constexpr float Spacing = 0.5f;
		static constexpr float X0 = -64.f;
		static constexpr float Z0 = -44.f;
		static constexpr int32 W = 257;
		static constexpr int32 H = 177;
		static constexpr float SpawnR = 3.3f;
		static constexpr float SpawnX = 50.f;
		static constexpr float PointR = 3.4f;
		static constexpr float MaxCraterDepth = 1.2f;
		static constexpr float CraterSphereFactor = 0.6f; // sphere r = radius_flat / 0.6

		explicit FHeightField(const FMapDef& Map);

		/** The field of the map being played (set by the world builder), for movement guards. Null when none. */
		static const FHeightField* Active;

		/** Untouched ground (spec 6.3.1 steps 1-6 in order). */
		float BaseHeight(float X, float Z) const;
		/** Ground with craters: bilinear over the grid, BaseHeight outside it. */
		float Height(float X, float Z) const;
		/** Upward surface normal (rule space, y up) from central differences of Height. */
		FVector3f Normal(float X, float Z) const;
		float Sample(int32 Ix, int32 Iz) const { return Grid[Iz * W + Ix]; }
		static float GridX(int32 Ix) { return X0 + Ix * Spacing; }
		static float GridZ(int32 Iz) { return Z0 + Iz * Spacing; }

		/** Forget every crater and rebuild the grid from the untouched ground (between matches). */
		void ResetCraters();
		/**
		 * Blast a bowl RadiusFlat metres across at the surface (spec 3.12.1): sphere r = RadiusFlat / 0.6, centre
		 * max(height + 0.8 r, base - 1.2 + r). Never deeper than 1.2 m below the untouched ground. Returns the cells changed.
		 */
		FCellSpan Dig(float X, float Z, float RadiusFlat);
		FCellSpan Dig(const FCraterEvent& E) { return Dig(E.X, E.Z, E.RadiusFlat); }
		const TArray<FCraterEvent>& Craters() const { return CraterLog; }
		/** Bumped on every dig or reset. */
		int32 Revision() const { return Rev; }

		static float Smoothstep(float E0, float E1, float X);
		static float PathDistance(const TArray<FVector2f>& Path, float X, float Z);
		static float PathLength(const TArray<FVector2f>& Path);
		/** Point at distance D along a polyline; OutDir is the unit direction there. */
		static FVector2f PathPoint(const TArray<FVector2f>& Path, float D, FVector2f& OutDir);

	private:
		FMapNoise Noise;
		TArray<FKurgan> Kurgans;
		TArray<FVector2f> Flat;
		TArray<FVector2f> Path;
		TArray<float> Grid;
		TArray<FCraterEvent> CraterLog;
		int32 Rev = 0;
	};

	/** Bushes (spec 19.4.13, decided: implement): a unit inside one is hidden from enemies more than 4 m away. */
	namespace Concealment
	{
		inline constexpr float BushRadius = 1.2f;   // a caragana clump fills most of its 2 m cell
		inline constexpr float RevealRange = 4.f;

		OTUKENCORE_API bool InBush(const TArray<FVector2f>& Bushes, float X, float Z);
		/** Target at (Tx, Tz) hidden from a viewer at (Vx, Vz), ignoring teams. */
		OTUKENCORE_API bool Concealed(const TArray<FVector2f>& Bushes, float Vx, float Vz, float Tx, float Tz);
		/** Team-aware: never hides allies from each other. In free-for-all give every unit its own team id. */
		OTUKENCORE_API bool ConcealedFrom(const TArray<FVector2f>& Bushes, float Vx, float Vz, int32 ViewerTeam, float Tx, float Tz, int32 TargetTeam);
	}
}
