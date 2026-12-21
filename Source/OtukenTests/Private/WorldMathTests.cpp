// Map maths (docs/SPEC.md 3.12, 6): grids, layout counts, height function, craters, concealment, axis mapping.
// Noise reference values were printed by Godot 4.7.2's FastNoiseLite with the game's settings.
#include "OtukenTestKit.h"

#include "HeightField.h"
#include "MapCatalog.h"
#include "MapLayout.h"
#include "MapNoise.h"
#include "MapSpace.h"
#include "MatchRules.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;

namespace
{
	constexpr float WEps = 1e-3f;

	FMapLayout LayoutOf(const TCHAR* Key) { return FMapLayout::Parse(MapCatalog::Get(Key)); }

	int32 Trees(const FMapLayout& L) { return L.CountObstacles(EObstacleKind::Larch) + L.CountObstacles(EObstacleKind::Birch); }

	bool HasWall(const FMapLayout& L, EWallKind Kind, float X, float Z, float Len, float Dir, float Thick = -1.f)
	{
		for (const FMapWall& W : L.Walls)
		{
			if (W.Kind == Kind && FMath::IsNearlyEqual(W.X, X) && FMath::IsNearlyEqual(W.Z, Z) && FMath::IsNearlyEqual(W.Length, Len)
				&& FMath::IsNearlyEqual(W.DirDeg, Dir) && (Thick < 0.f || FMath::IsNearlyEqual(W.Thick, Thick)))
			{
				return true;
			}
		}
		return false;
	}

	bool HasKit(const FMapLayout& L, float X, float Z, bool bBig)
	{
		for (const FMapKit& K : L.Kits)
		{
			if (K.bBig == bBig && FMath::IsNearlyEqual(K.X, X) && FMath::IsNearlyEqual(K.Z, Z))
			{
				return true;
			}
		}
		return false;
	}
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Grids, "Otuken.World.Catalog.GridsAre56By36", Otuken::Tests::Flags)
bool FOtkWorld_Grids::RunTest(const FString&)
{
	TestEqual(TEXT("five maps"), MapCatalog::All().Num(), 5);
	for (const FMapDef& M : MapCatalog::All())
	{
		TestTrue(*M.Key, M.HasGrid());
		for (int32 R = 0; R < MapCatalog::GridRows; ++R)
		{
			TestEqual(*FString::Printf(TEXT("%s row %d"), *M.Key, R), FCString::Strlen(M.Grid[R]), MapCatalog::GridCols);
		}
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Catalog, "Otuken.World.Catalog.OlumAndHerkesShareOtukenGround", Otuken::Tests::Flags)
bool FOtkWorld_Catalog::RunTest(const FString&)
{
	TestEqual(TEXT("otuken seed"), MapCatalog::Get(TEXT("otuken")).NoiseSeed, 7);
	TestEqual(TEXT("orhun seed"), MapCatalog::Get(TEXT("orhun")).NoiseSeed, 38);
	TestEqual(TEXT("ergenekon seed"), MapCatalog::Get(TEXT("ergenekon")).NoiseSeed, 69);
	for (const TCHAR* Key : { TEXT("olum"), TEXT("herkes") })
	{
		const FMapDef& M = MapCatalog::Get(Key);
		TestEqual(Key, M.Key, FString(Key));
		TestEqual(TEXT("seed 7"), M.NoiseSeed, 7);
		TestFalse(TEXT("no Kut Tree"), M.bKutTree);
		TestEqual(TEXT("no Kut Tree obstacle"), LayoutOf(Key).CountObstacles(EObstacleKind::KutTree), 0);
		TestEqual(TEXT("Otuken's 14 kurgans"), M.Kurgans.Num(), 14);
	}
	TestTrue(TEXT("herkes is FFA"), MapCatalog::Get(TEXT("herkes")).Mode == EGameModeKind::Ffa);
	TestTrue(TEXT("olum is TDM"), MapCatalog::Get(TEXT("olum")).Mode == EGameModeKind::Deathmatch);
	TestEqual(TEXT("unknown falls back"), MapCatalog::Get(TEXT("nowhere")).Key, FString(TEXT("otuken")));
	TestEqual(TEXT("orhun kurgans"), MapCatalog::Get(TEXT("orhun")).Kurgans.Num(), 13);
	TestEqual(TEXT("ergenekon kurgans"), MapCatalog::Get(TEXT("ergenekon")).Kurgans.Num(), 10);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_OtukenContents, "Otuken.World.Layout.OtukenMatchesTheSpecTable", Otuken::Tests::Flags)
bool FOtkWorld_OtukenContents::RunTest(const FString&)
{
	const FMapLayout L = LayoutOf(TEXT("otuken"));
	TestEqual(TEXT("tall"), L.CountWalls(EWallKind::Tall), 24);
	TestEqual(TEXT("low"), L.CountWalls(EWallKind::Low), 8);
	TestEqual(TEXT("fence"), L.CountWalls(EWallKind::Fence), 16);
	TestEqual(TEXT("rocks"), L.CountObstacles(EObstacleKind::Rock), 16);
	TestEqual(TEXT("balbals"), L.CountObstacles(EObstacleKind::Balbal), 12);
	TestEqual(TEXT("trees"), Trees(L), 40);
	TestEqual(TEXT("ruined yurts"), L.CountObstacles(EObstacleKind::RuinedYurt), 8);
	TestEqual(TEXT("yurts"), L.CountObstacles(EObstacleKind::Yurt), 4);
	TestEqual(TEXT("huts"), L.CountWalls(EWallKind::Hut), 4);
	TestEqual(TEXT("carts"), L.CountWalls(EWallKind::Cart), 8);
	TestEqual(TEXT("wagons"), L.CountWalls(EWallKind::Wagon), 12);
	TestEqual(TEXT("crates"), L.CountWalls(EWallKind::Crates), 20);
	TestEqual(TEXT("bushes"), L.Bushes.Num(), 36);
	int32 Horses = 0, Cows = 0;
	for (const FMapAnimal& A : L.Herd) { (A.bCow ? Cows : Horses)++; }
	TestEqual(TEXT("horses"), Horses, 8);
	TestEqual(TEXT("cows"), Cows, 4);
	TestEqual(TEXT("Kut Tree"), L.CountObstacles(EObstacleKind::KutTree), 1);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_OtherContents, "Otuken.World.Layout.OrhunAndErgenekonCounts", Otuken::Tests::Flags)
bool FOtkWorld_OtherContents::RunTest(const FString&)
{
	const FMapLayout O = LayoutOf(TEXT("orhun"));
	TestEqual(TEXT("orhun tall"), O.CountWalls(EWallKind::Tall), 12);
	TestEqual(TEXT("orhun low"), O.CountWalls(EWallKind::Low), 8);
	TestEqual(TEXT("orhun fence"), O.CountWalls(EWallKind::Fence), 4);
	TestEqual(TEXT("orhun rocks"), O.CountObstacles(EObstacleKind::Rock), 12);
	TestEqual(TEXT("orhun balbals"), O.CountObstacles(EObstacleKind::Balbal), 20);
	TestEqual(TEXT("orhun trees"), Trees(O), 36);
	TestEqual(TEXT("orhun bushes"), O.Bushes.Num(), 24);
	TestEqual(TEXT("orhun no Kut Tree"), O.CountObstacles(EObstacleKind::KutTree), 0);
	const FMapLayout E = LayoutOf(TEXT("ergenekon"));
	TestEqual(TEXT("ergenekon tall"), E.CountWalls(EWallKind::Tall), 42);
	TestEqual(TEXT("ergenekon low"), E.CountWalls(EWallKind::Low), 1);
	TestEqual(TEXT("ergenekon fence"), E.CountWalls(EWallKind::Fence), 5);
	TestEqual(TEXT("ergenekon trees"), Trees(E), 79);
	TestEqual(TEXT("ergenekon bushes"), E.Bushes.Num(), 6);
	TestTrue(TEXT("ergenekon low wall at (-26, 1) L4"), HasWall(E, EWallKind::Low, -26.f, 1.f, 4.f, 0.f) || HasWall(E, EWallKind::Low, -26.f, 1.f, 4.f, 90.f));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Walls, "Otuken.World.Layout.MergedWallsSitWhereTheSpecSays", Otuken::Tests::Flags)
bool FOtkWorld_Walls::RunTest(const FString&)
{
	const FMapLayout L = LayoutOf(TEXT("otuken"));
	TestTrue(TEXT("low (-9, -11) L6 0deg"), HasWall(L, EWallKind::Low, -9.f, -11.f, 6.f, 0.f, 0.8f));
	TestTrue(TEXT("low (11, 8) L4 90deg"), HasWall(L, EWallKind::Low, 11.f, 8.f, 4.f, 90.f, 0.8f));
	TestTrue(TEXT("tall (-12, -31) L8 thick 2"), HasWall(L, EWallKind::Tall, -12.f, -31.f, 8.f, 0.f, 2.f));
	TestTrue(TEXT("tall (21, 23) L6"), HasWall(L, EWallKind::Tall, 21.f, 23.f, 6.f, 0.f, 2.f));
	for (const FMapWall& W : L.Walls)
	{
		if (W.Kind == EWallKind::Tall) { TestTrue(TEXT("tall blocks sight"), W.BlocksSight() && FMath::IsNearlyEqual(W.Height, 3.2f)); }
		if (W.Kind == EWallKind::Low) { TestTrue(TEXT("low can be seen over"), !W.BlocksSight() && W.Height < WorldConst::EyeHeight); }
	}
	const FMapLayout O = LayoutOf(TEXT("orhun"));
	TestTrue(TEXT("orhun fortress (-49, -17) L14"), HasWall(O, EWallKind::Tall, -49.f, -17.f, 14.f, 0.f));
	TestTrue(TEXT("orhun (-33, -11) L10 90deg"), HasWall(O, EWallKind::Tall, -33.f, -11.f, 10.f, 90.f));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Kits, "Otuken.World.Layout.KitsSitWhereTheSpecSays", Otuken::Tests::Flags)
bool FOtkWorld_Kits::RunTest(const FString&)
{
	const FMapLayout L = LayoutOf(TEXT("otuken"));
	TestTrue(TEXT("small (-35, -21)"), HasKit(L, -35.f, -21.f, false));
	TestTrue(TEXT("small (35, 21)"), HasKit(L, 35.f, 21.f, false));
	TestTrue(TEXT("big (3, 29)"), HasKit(L, 3.f, 29.f, true));
	const FMapLayout O = LayoutOf(TEXT("orhun"));
	TestTrue(TEXT("orhun small (-23, -15)"), HasKit(O, -23.f, -15.f, false));
	TestTrue(TEXT("orhun big (-3, -33)"), HasKit(O, -3.f, -33.f, true));
	const FMapLayout E = LayoutOf(TEXT("ergenekon"));
	TestTrue(TEXT("ergenekon big (-11, -11)"), HasKit(E, -11.f, -11.f, true));
	TestTrue(TEXT("ergenekon small (17, 17)"), HasKit(E, 17.f, 17.f, false));
	TestTrue(TEXT("ergenekon small (-47, -11)"), HasKit(E, -47.f, -11.f, false));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Noise, "Otuken.World.Height.NoiseMatchesGodot", Otuken::Tests::Flags)
bool FOtkWorld_Noise::RunTest(const FString&)
{
	// Godot 4.7.2: FastNoiseLite.new(), frequency 0.05, fractal_octaves 3, get_noise_2d.
	const float Px[6] = { 0.f, 3.3f, -20.25f, 40.f, 25.f, -61.5f };
	const float Pz[6] = { 0.f, 7.1f, 13.6f, -30.f, 30.f, -41.f };
	const int32 Seeds[3] = { 7, 38, 69 };
	const float Godot[3][6] = {
		{ 0.0000000f, 0.2736394f, -0.2374831f, -0.4074143f, 0.0343190f, -0.2328369f },
		{ 0.0000000f, 0.1357134f, 0.3795672f, -0.2789725f, 0.5189150f, -0.0326449f },
		{ 0.0000000f, 0.0191370f, 0.3216119f, -0.2972072f, 0.1756396f, -0.0437979f },
	};
	for (int32 S = 0; S < 3; ++S)
	{
		const FMapNoise N(Seeds[S], 0.05f, 3);
		for (int32 I = 0; I < 6; ++I)
		{
			OTK_NEAR(*FString::Printf(TEXT("seed %d point %d"), Seeds[S], I), N.Get(Px[I], Pz[I]), Godot[S][I], 1e-6f);
		}
	}
	// Ridged, as the backdrop's massif uses (seed 5, frequency 0.02, 4 octaves).
	const FMapNoise R(5, 0.02f, 4, FMapNoise::EFractal::Ridged);
	OTK_NEAR(TEXT("ridged a"), R.Get(-20.f, -175.f), 0.4010991f, 1e-6f);
	OTK_NEAR(TEXT("ridged b"), R.Get(100.f, -150.f), -0.1593142f, 1e-6f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Height, "Otuken.World.Height.FlatAtCampsAndPointBanksRise", Otuken::Tests::Flags)
bool FOtkWorld_Height::RunTest(const FString&)
{
	const FHeightField H(MapCatalog::Get(TEXT("otuken")));
	OTK_NEAR(TEXT("camp 0"), H.BaseHeight(-50.f, 0.f), 0.f, WEps);
	OTK_NEAR(TEXT("camp 1"), H.BaseHeight(50.f, 1.f), 0.f, WEps);
	OTK_NEAR(TEXT("control point"), H.BaseHeight(0.f, 0.f), 0.f, WEps);
	TestTrue(TEXT("bank beyond the edge"), H.BaseHeight(60.f, 10.f) > 6.5f);
	TestTrue(TEXT("kurgan top"), H.BaseHeight(-29.f, -16.f) > 2.8f - 0.36f);
	TestTrue(TEXT("open ground is noise only"), FMath::Abs(H.BaseHeight(25.f, 30.f)) < 0.36f);
	// Open ground away from every feature is exactly noise x 0.35 (Godot value 0.0343190 at (25, 30)).
	OTK_NEAR(TEXT("noise x 0.35"), H.BaseHeight(25.f, 30.f), 0.0343190f * 0.35f, 1e-5f);

	const FHeightField O(MapCatalog::Get(TEXT("orhun")));
	OTK_NEAR(TEXT("flag home flat"), O.BaseHeight(-43.f, 0.f), 0.f, WEps);
	for (const FVector2f P : { FVector2f(3.3f, 7.1f), FVector2f(-20.25f, 13.6f), FVector2f(40.f, -30.f) })
	{
		OTK_NEAR(TEXT("grid matches base before craters"), O.Height(P.X, P.Y), O.BaseHeight(P.X, P.Y), 0.02f);
	}
	const FHeightField E(MapCatalog::Get(TEXT("ergenekon")));
	TestTrue(TEXT("road flattened"), FMath::Abs(E.BaseHeight(-28.f, -12.f)) < 0.35f * 0.12f + 1e-4f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Road, "Otuken.World.Height.EscortRoadIs129Point5Metres", Otuken::Tests::Flags)
bool FOtkWorld_Road::RunTest(const FString&)
{
	const TArray<FVector2f>& Path = MapCatalog::Get(TEXT("ergenekon")).Path;
	OTK_NEAR(TEXT("length"), FHeightField::PathLength(Path), 129.5f, 0.05f);
	FVector2f Dir;
	const FVector2f P = FHeightField::PathPoint(Path, 16.97f + 8.f, Dir);
	OTK_NEAR(TEXT("second leg x"), P.X, -28.f, 0.02f);
	OTK_NEAR(TEXT("second leg z"), P.Y, -12.f, 0.02f);
	OTK_NEAR(TEXT("second leg runs +x"), Dir.X, 1.f, WEps);
	OTK_NEAR(TEXT("distance to road"), FHeightField::PathDistance(Path, -28.f, -9.f), 3.f, WEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Crater, "Otuken.World.Crater.OneThirdDeepAndCappedAt1Point2", Otuken::Tests::Flags)
bool FOtkWorld_Crater::RunTest(const FString&)
{
	FHeightField H(MapCatalog::Get(TEXT("otuken")));
	const float B = H.BaseHeight(0.f, 0.f);
	const FCellSpan Span = H.Dig(0.f, 0.f, 3.f);
	TestFalse(TEXT("cells touched"), Span.IsEmpty());
	OTK_NEAR(TEXT("Earthshaker depth 1.0"), H.Height(0.f, 0.f), B - 1.0f, 0.01f);
	OTK_NEAR(TEXT("bowl edge at radius_flat"), H.Height(3.f, 0.f), H.BaseHeight(3.f, 0.f), 0.05f);
	for (int32 I = 0; I < 9; ++I)
	{
		H.Dig(0.f, 0.f, 3.f);
	}
	OTK_NEAR(TEXT("ten blasts cap at 1.2"), H.Height(0.f, 0.f), B - FHeightField::MaxCraterDepth, 0.01f);
	OTK_NEAR(TEXT("base untouched"), H.BaseHeight(0.f, 0.f), B, WEps);
	TestEqual(TEXT("ten events"), H.Craters().Num(), 10);
	H.ResetCraters();
	OTK_NEAR(TEXT("reset"), H.Height(0.f, 0.f), B, WEps);
	TestEqual(TEXT("events cleared"), H.Craters().Num(), 0);

	const float C = H.Height(-50.f, 0.f);
	H.Dig(-50.f, 0.f, 1.1f);
	OTK_NEAR(TEXT("Arrow of Tengri trench 0.37"), H.Height(-50.f, 0.f), C - 1.1f / 3.f, 0.01f);
	// Replaying the same events gives the same ground (clients rebuild from replicated events).
	FHeightField Copy(MapCatalog::Get(TEXT("otuken")));
	for (const FCraterEvent& Ev : H.Craters())
	{
		Copy.Dig(Ev);
	}
	OTK_NEAR(TEXT("replay matches"), Copy.Height(-50.3f, 0.4f), H.Height(-50.3f, 0.4f), 1e-6f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Bush, "Otuken.World.Bush.HidesEnemiesBeyondFourMetresNeverAllies", Otuken::Tests::Flags)
bool FOtkWorld_Bush::RunTest(const FString&)
{
	const FMapLayout L = LayoutOf(TEXT("otuken"));
	const FVector2f B = L.Bushes[0];
	TestTrue(TEXT("in bush"), Concealment::InBush(L.Bushes, B.X + 0.5f, B.Y));
	TestFalse(TEXT("outside bush"), Concealment::InBush(L.Bushes, B.X + 1.5f, B.Y));
	TestTrue(TEXT("hidden at 6 m"), Concealment::Concealed(L.Bushes, B.X + 6.f, B.Y, B.X, B.Y));
	TestFalse(TEXT("seen at 3.5 m"), Concealment::Concealed(L.Bushes, B.X + 3.5f, B.Y, B.X, B.Y));
	TestFalse(TEXT("viewer in bush sees out"), Concealment::Concealed(L.Bushes, B.X, B.Y, B.X + 6.f, B.Y));
	TestTrue(TEXT("enemy hidden"), Concealment::ConcealedFrom(L.Bushes, B.X + 6.f, B.Y, 0, B.X, B.Y, 1));
	TestFalse(TEXT("ally always seen"), Concealment::ConcealedFrom(L.Bushes, B.X + 6.f, B.Y, 1, B.X, B.Y, 1));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkWorld_Space, "Otuken.World.Space.RuleToUnrealMatchesTheSim", Otuken::Tests::Flags)
bool FOtkWorld_Space::RunTest(const FString&)
{
	// Team 0 camp (-50, 0) lies along UE -Y, like OtukenSim's SpawnPoint (X = rule z, Y = rule x).
	const FVector Camp = MapSpace::ToUE(-50.f, 0.f, 1.f);
	OTK_NEAR(TEXT("X = z"), Camp.X, 0.f, WEps);
	OTK_NEAR(TEXT("Y = x"), Camp.Y, -5000.f, WEps);
	OTK_NEAR(TEXT("Z = y"), Camp.Z, 100.f, WEps);
	float X, Z, Y;
	MapSpace::FromUE(MapSpace::ToUE(12.5f, -7.25f, 3.f), X, Z, Y);
	OTK_NEAR(TEXT("round trip x"), X, 12.5f, WEps);
	OTK_NEAR(TEXT("round trip z"), Z, -7.25f, WEps);
	OTK_NEAR(TEXT("round trip y"), Y, 3.f, WEps);
	OTK_NEAR(TEXT("wall along +x faces UE +Y"), MapSpace::YawFromRuleDir(0.f), 90.f, WEps);
	OTK_NEAR(TEXT("wall along +z faces UE +X"), MapSpace::YawFromRuleDir(90.f), 0.f, WEps);
	float Sx, Sz;
	MatchRules::SpawnSlot(0, 2, Sx, Sz);
	TestTrue(TEXT("spawn slot is on flat camp ground"), FMath::Abs(FHeightField(MapCatalog::Get(TEXT("otuken"))).BaseHeight(Sx, Sz)) < WEps);
	return true;
}

#endif
