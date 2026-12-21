// A map's 56 x 36 cover grid turned into walls, obstacles, kits, herd and bushes (docs/SPEC.md 6.4).
// Port of Godot Maps.layout() and Maps._wall_rects() (scripts/maps.gd:268-384), same order and numbers.
#pragma once

#include "CoreMinimal.h"
#include "MapCatalog.h"

namespace Otuken
{
	enum class EWallKind : uint8 { Tall, Low, Fence, Cart, Wagon, Hut, Crates };
	enum class EObstacleKind : uint8 { Rock, Balbal, Larch, Birch, RuinedYurt, Yurt, KutTree };

	/** A box: centre (x, z), Length along DirDeg (0 = +x, 90 = +z), Height above its foot, Thick across. */
	struct FMapWall
	{
		float X = 0.f, Z = 0.f, Length = 0.f, DirDeg = 0.f, Height = 0.f, Thick = 0.f;
		EWallKind Kind = EWallKind::Tall;

		bool IsStone() const { return Kind == EWallKind::Tall || Kind == EWallKind::Low; }
		/** Only tall walls (and huts and wagons, which are over head height) hide what is behind them. */
		bool BlocksSight() const { return Height > 2.f; }
	};

	/** An upright cylinder collider at (x, z). */
	struct FMapObstacle
	{
		float X = 0.f, Z = 0.f, Radius = 0.f;
		EObstacleKind Kind = EObstacleKind::Rock;
		int32 Seed = 0; // per-prop look variation (grid hash)
	};

	struct FMapKit { float X = 0.f, Z = 0.f; bool bBig = false; };
	struct FMapAnimal { float X = 0.f, Z = 0.f; bool bCow = false; };

	/** Collider shape of an obstacle (spec 6.4.2 table): cylinder radius, height and centre above the ground. */
	struct FObstacleShape { float Radius, Height, CentreY; };

	struct OTUKENCORE_API FMapLayout
	{
		TArray<FMapWall> Walls;
		TArray<FMapObstacle> Obstacles;
		TArray<FMapKit> Kits;
		TArray<FMapAnimal> Herd;
		TArray<FVector2f> Bushes;

		/** Parses a 36-row grid. Adds the Kut Tree at (0, 0) when bKutTree (control mode). */
		static FMapLayout Parse(const TCHAR* const* Grid, int32 Rows, bool bKutTree);
		static FMapLayout Parse(const FMapDef& Map) { return Parse(Map.Grid, Map.GridRows(), Map.bKutTree); }

		/** Cell centre in rule metres: x = -56 + 2c + 1, z = -36 + 2r + 1. */
		static FVector2f CellCentre(float Col, float Row);
		static FObstacleShape Shape(EObstacleKind Kind);

		int32 CountWalls(EWallKind Kind) const;
		int32 CountObstacles(EObstacleKind Kind) const;
	};

	/** Wall cells of one character merged into rectangles (c0, r0, c1, r1), spec 6.4.3. */
	OTUKENCORE_API TArray<FIntRect> MergeWallCells(const TCHAR* const* Grid, int32 Rows, TCHAR Ch);
}
