// Landmarks built in code (docs/SPEC.md 6.5) and per-map light, sky and fog (6.6, moods decided per map).
#include "OtukenWorldBuilder.h"

#include "Components/DirectionalLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/PostProcessComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Components/SkyLightComponent.h"
#include "Engine/World.h"
#include "MapSpace.h"
#include "Math/RandomStream.h"

using namespace Otuken;

namespace
{
	const FLinearColor LStone(0.45f, 0.43f, 0.39f);
	const FLinearColor LDark(0.28f, 0.27f, 0.25f);
	const FLinearColor LWood(0.36f, 0.24f, 0.14f);
	const FLinearColor LIron(0.20f, 0.20f, 0.23f);
	const FLinearColor LFire(1.0f, 0.5f, 0.15f);
	const FLinearColor LMolten(1.0f, 0.42f, 0.12f);
	const FLinearColor LWater(0.3f, 0.5f, 0.62f);
	FLinearColor LTeam(int32 T) { return T == 0 ? FLinearColor(0.25f, 0.85f, 0.80f) : FLinearColor(1.0f, 0.36f, 0.28f); }
}

FOtukenMapMood AOtukenWorldBuilder::MoodFor(const FString& Key)
{
	FOtukenMapMood M;
	if (Key == TEXT("orhun"))
	{
		// Golden hour at the steles: a low warm sun rakes across the field, long shadows, amber haze.
		M.Name = TEXT("Golden hour");
		M.Sun = FLinearColor(1.0f, 0.70f, 0.40f);
		M.SunPitchDeg = -13.f; M.SunYawDeg = 70.f; M.SunLux = 9.f;
		M.SkyLight = 0.85f; M.SkyTint = FLinearColor(1.0f, 0.86f, 0.72f);
		M.Rayleigh = 1.0f; M.Mie = 1.6f;
		M.Fog = FLinearColor(0.95f, 0.68f, 0.42f); M.FogDensity = 0.014f; M.FogFalloff = 0.15f; M.FogMaxOpacity = 0.55f;
		M.bVolumetricFog = true; M.VolumetricExtinction = 0.25f;
		M.Saturation = 1.15f; M.WhiteTemp = 5300.f; M.ExposureBias = 0.3f; M.Bloom = 0.9f; M.Vignette = 0.45f;
	}
	else if (Key == TEXT("ergenekon"))
	{
		// Overcast morning in the iron valley: soft cold light, low mist pooling on the ground, forge glow reads warm.
		M.Name = TEXT("Overcast morning mist");
		M.Sun = FLinearColor(0.85f, 0.90f, 1.0f);
		M.SunPitchDeg = -32.f; M.SunYawDeg = -120.f; M.SunLux = 4.f; M.SunSourceAngle = 8.f;
		M.SkyLight = 1.6f; M.SkyTint = FLinearColor(0.86f, 0.92f, 1.0f);
		M.Rayleigh = 0.6f; M.Mie = 3.0f;
		M.Fog = FLinearColor(0.62f, 0.67f, 0.72f); M.FogDensity = 0.03f; M.FogFalloff = 0.25f; M.FogMaxOpacity = 0.55f; M.FogStartCm = 1000.f;
		M.bVolumetricFog = true; M.VolumetricExtinction = 0.8f;
		M.Saturation = 0.82f; M.WhiteTemp = 7200.f; M.ExposureBias = 0.5f; M.Bloom = 0.6f; M.Vignette = 0.35f;
	}
	else if (Key == TEXT("olum"))
	{
		// Blood-red dusk on the Otuken plain: sun on the horizon, crimson sky, a lifted sky light keeps units readable.
		M.Name = TEXT("Blood-red dusk");
		M.Sun = FLinearColor(1.0f, 0.42f, 0.22f);
		M.SunPitchDeg = -8.f; M.SunYawDeg = 160.f; M.SunLux = 6.f;
		M.SkyLight = 1.1f; M.SkyTint = FLinearColor(0.88f, 0.66f, 0.70f);
		M.Rayleigh = 1.4f; M.Mie = 2.2f;
		M.Fog = FLinearColor(0.55f, 0.32f, 0.30f); M.FogDensity = 0.016f; M.FogFalloff = 0.18f; M.FogMaxOpacity = 0.5f;
		M.bVolumetricFog = true; M.VolumetricExtinction = 0.35f;
		M.Saturation = 1.1f; M.WhiteTemp = 4600.f; M.ExposureBias = 0.6f; M.Bloom = 1.0f; M.Vignette = 0.6f;
	}
	else if (Key == TEXT("herkes"))
	{
		// Dust-wind afternoon: a pale sun through ochre haze, flat bleached colours, everyone for themselves.
		M.Name = TEXT("Dust-wind afternoon");
		M.Sun = FLinearColor(1.0f, 0.86f, 0.62f);
		M.SunPitchDeg = -38.f; M.SunYawDeg = 110.f; M.SunLux = 8.f; M.SunSourceAngle = 3.f;
		M.SkyLight = 1.25f; M.SkyTint = FLinearColor(1.0f, 0.90f, 0.75f);
		M.Rayleigh = 0.5f; M.Mie = 4.0f;
		M.Fog = FLinearColor(0.78f, 0.64f, 0.45f); M.FogDensity = 0.028f; M.FogFalloff = 0.3f; M.FogMaxOpacity = 0.55f; M.FogStartCm = 1200.f;
		M.bVolumetricFog = true; M.VolumetricExtinction = 0.6f;
		M.Saturation = 0.9f; M.WhiteTemp = 5700.f; M.ExposureBias = 0.2f; M.Bloom = 0.7f; M.Vignette = 0.4f;
	}
	else
	{
		// Otuken: clear high noon over the sacred plain, deep blue sky, crisp shadows (closest to Godot).
		M.Name = TEXT("Clear noon");
		M.Sun = FLinearColor(1.0f, 0.95f, 0.85f);
		M.SunPitchDeg = -58.f; M.SunYawDeg = -35.f; M.SunLux = 12.f;
		M.SkyLight = 1.0f;
		M.Rayleigh = 1.15f; M.Mie = 0.6f;
		M.Fog = FLinearColor(0.62f, 0.70f, 0.80f); M.FogDensity = 0.008f; M.FogFalloff = 0.1f; M.FogMaxOpacity = 0.45f;
		M.bVolumetricFog = false;
		M.Saturation = 1.08f; M.WhiteTemp = 6300.f; M.Bloom = 0.6f; M.Vignette = 0.3f;
	}
	return M;
}

void AOtukenWorldBuilder::ApplyLighting()
{
	const bool bMobile = IsMobile();
	FOtukenMapMood M = MoodFor(MapDef ? MapDef->Key : FString(TEXT("otuken")));
	if (bMobile)
	{
		M = M.ForMobile();
	}

	// Godot rotation (x = pitch P, y = yaw Y) turns the light's -Z into (-cosP sinY, sinP, -cosP cosY) in rule
	// space; MapSpace maps that to UE (X = z, Y = x, Z = y).
	const float P = FMath::DegreesToRadians(M.SunPitchDeg);
	const float Yw = FMath::DegreesToRadians(M.SunYawDeg);
	const float Rx = -FMath::Cos(P) * FMath::Sin(Yw);
	const float Ry = FMath::Sin(P);
	const float Rz = -FMath::Cos(P) * FMath::Cos(Yw);
	Sun->SetWorldRotation(FVector(Rz, Rx, Ry).Rotation());
	Sun->SetLightColor(M.Sun);
	Sun->SetIntensity(M.SunLux);
	Sun->SetLightSourceAngle(M.SunSourceAngle);
	Sun->SetDynamicShadowCascades(bMobile ? 2 : 4);
	Sun->SetDynamicShadowDistanceMovableLight(bMobile ? 6000.f : 12000.f);
	Sun->SetAtmosphereSunLight(true);

	SkyAtmosphere->SetRayleighScatteringScale(0.0331f * M.Rayleigh); // engine default 0.0331
	SkyAtmosphere->SetMieScatteringScale(0.003996f * M.Mie);         // engine default 0.003996

	SkyLight->SetRealTimeCapture(true);
	SkyLight->SetIntensity(M.SkyLight);
	SkyLight->SetLightColor(M.SkyTint);
	SkyLight->RecaptureSky();

	Fog->SetFogInscatteringColor(M.Fog);
	Fog->SetFogDensity(M.FogDensity);
	Fog->SetFogHeightFalloff(M.FogFalloff);
	Fog->SetFogMaxOpacity(M.FogMaxOpacity);
	Fog->SetStartDistance(M.FogStartCm);
	Fog->SetVolumetricFog(M.bVolumetricFog && !bMobile);
	Fog->SetVolumetricFogExtinctionScale(M.VolumetricExtinction);
	Fog->SetVolumetricFogDistance(9000.f);

	FPostProcessSettings& S = PostProcess->Settings;
	S = FPostProcessSettings();
	S.bOverride_ColorSaturation = true;
	S.ColorSaturation = FVector4(M.Saturation, M.Saturation, M.Saturation, 1.f);
	S.bOverride_WhiteTemp = true;
	S.WhiteTemp = M.WhiteTemp;
	S.bOverride_AutoExposureBias = true;
	S.AutoExposureBias = M.ExposureBias;
	S.bOverride_BloomIntensity = true;
	S.BloomIntensity = M.Bloom;
	S.bOverride_VignetteIntensity = true;
	S.VignetteIntensity = M.Vignette;
	if (!bMobile)
	{
		// Desktop: Lumen GI and reflections (needs the project's Lumen settings; mobile uses the forward renderer).
		S.bOverride_DynamicGlobalIlluminationMethod = true;
		S.DynamicGlobalIlluminationMethod = EDynamicGlobalIlluminationMethod::Lumen;
		S.bOverride_ReflectionMethod = true;
		S.ReflectionMethod = EReflectionMethod::Lumen;
	}
	UE_LOG(LogTemp, Verbose, TEXT("Otuken mood: %s"), M.Name);
}

void AOtukenWorldBuilder::BuildLandmarks()
{
	const FString& Key = MapDef->Key;
	auto G = [this](float X, float Z, float Y) { return MapSpace::ToUE(X, Z, Field->BaseHeight(X, Z) + Y); };

	if (Key == TEXT("orhun"))
	{
		// Steles at the field's ends (box collider 1.6 x 4.2 x 1.4, centre y 2.0, yawed 90), team 0 west.
		for (int32 T = 0; T < 2; ++T)
		{
			const float Sx = T == 0 ? -54.5f : 54.5f;
			AddProp(TEXT("Stele"), G(Sx, 0.f, 0.f), MapSpace::YawFromRuleDir(90.f), [&]()
			{
				AddBox(TEXT("Stele"), LStone, G(Sx, 0.f, 2.0f), FVector(160.f, 140.f, 420.f), MapSpace::YawFromRuleDir(90.f), true);
				AddBox(TEXT("SteleTurtle"), LDark, G(Sx, 0.f, 0.2f), FVector(330.f, 130.f, 42.f), MapSpace::YawFromRuleDir(90.f), true);
				AddBox(T == 0 ? FName(TEXT("StelePlate0")) : FName(TEXT("StelePlate1")), LTeam(T), G(Sx + (T == 0 ? 0.72f : -0.72f), 0.f, 3.6f),
					FVector(60.f, 4.f, 50.f), MapSpace::YawFromRuleDir(90.f), false);
			});
			// Altar by each flag home, no collider.
			AddBox(TEXT("Altar"), LStone, G(T == 0 ? -39.f : 39.f, 0.f, 0.4f), FVector(120.f, 80.f, 80.f), 0.f, false);
			// Carved couples: pairs of small balbals.
			for (const float Cz : { -12.f, 12.f })
			{
				for (const float Dz : { -0.32f, 0.32f })
				{
					AddCylinder(TEXT("Couple"), LStone, G(T == 0 ? -46.f : 46.f, Cz + Dz, 0.9f), 32.f, 180.f, true);
				}
			}
		}
		// A ring of 12 stones round every kurgan at 0.75 R.
		for (const FKurgan& K : MapDef->Kurgans)
		{
			for (int32 I = 0; I < 12; ++I)
			{
				const float A = I * UE_TWO_PI / 12.f;
				const float X = K.X + FMath::Cos(A) * K.R * 0.75f;
				const float Z = K.Z + FMath::Sin(A) * K.R * 0.75f;
				Instances(TEXT("KurganStone"), SphereMesh, LDark, false)->AddInstance(
					FTransform(FRotator::ZeroRotator, G(X, Z, 0.1f), FVector(0.45f, 0.45f, 0.35f)), true);
			}
		}
		// The Orkhon river along the north bank, lined by rocks.
		AddBox(TEXT("River"), LWater, MapSpace::ToUE(0.f, -46.5f, 0.4f), FVector(13000.f, 500.f, 10.f), MapSpace::YawFromRuleDir(0.f), false);
		for (int32 I = 0; I < 14; ++I)
		{
			const float X = -60.f + 9.f * I;
			const float Z = -43.5f - (I % 3) * 0.7f;
			Instances(TEXT("RiverRock"), SphereMesh, LDark, false)->AddInstance(
				FTransform(FRotator(0.f, I * 40.f, 0.f), G(X, Z, 0.2f), FVector(1.4f, 1.1f, 0.8f)), true);
		}
	}
	else if (Key == TEXT("ergenekon"))
	{
		// Smith's forge at the start of the road.
		AddProp(TEXT("Forge"), G(-52.f, 9.f, 0.f), 0.f, [&]()
		{
			AddBox(TEXT("Forge"), LDark, G(-52.f, 9.f, 0.6f), FVector(200.f, 160.f, 120.f), 0.f, true);
			AddBox(TEXT("ForgeFire"), LFire, G(-52.f, 9.f, 1.3f), FVector(90.f, 70.f, 30.f), 0.f, false);
		});
		AddPointLight(G(-52.f, 9.f, 2.0f), LFire, 160.f, 600.f);

		// Iron mountain at the east end, split by the pass (|z| < 2.5).
		FRandomStream Rng(840);
		for (int32 I = 0; I < 20; ++I)
		{
			const float Z = -40.f + 4.2f * I;
			const float X = Rng.FRandRange(63.f, 68.f);
			const float H = Rng.FRandRange(12.f, 22.f);
			const float Sx = Rng.FRandRange(5.f, 8.f);
			const float Sz = Rng.FRandRange(4.f, 6.f);
			if (FMath::Abs(Z) < 2.5f)
			{
				continue;
			}
			// Rule box (x size Sx, z size Sz) -> UE box X = z, Y = x.
			AddBox(TEXT("IronMountain"), LIron, MapSpace::ToUE(X, Z, H * 0.5f - 1.f), FVector(Sz, Sx, H) * 100.f, 0.f, true);
		}
		AddBox(TEXT("MoltenCleft"), LMolten, MapSpace::ToUE(65.f, 0.f, 3.f), FVector(600.f, 600.f, 160.f), 0.f, false);
		AddPointLight(MapSpace::ToUE(61.f, 0.f, 3.f), LMolten, 220.f, 1200.f);

		// Valley cliffs, north and south rows (seed 552).
		FRandomStream Cliffs(552);
		for (float X = -66.f; X < 62.f; X += Cliffs.FRandRange(4.5f, 6.5f))
		{
			for (const float Row : { 54.5f, -43.75f })
			{
				const float Z = Row + Cliffs.FRandRange(-1.5f, 1.5f);
				const float H = Cliffs.FRandRange(9.f, 17.f);
				AddBox(TEXT("Cliff"), LDark, MapSpace::ToUE(X, Z, H * 0.5f - 2.f), FVector(500.f, 650.f, H * 100.f), Cliffs.FRandRange(-12.f, 12.f), true);
			}
		}

		// Torches along the cart road every 3.6 m from 3 m, alternating sides 2.7 m off it.
		const float Len = FHeightField::PathLength(MapDef->Path);
		int32 Side = 1;
		for (float D = 3.f; D < Len; D += 3.6f)
		{
			FVector2f Dir;
			const FVector2f P = FHeightField::PathPoint(MapDef->Path, D, Dir);
			const FVector2f Off(-Dir.Y * 2.7f * Side, Dir.X * 2.7f * Side);
			const FVector2f T = P + Off;
			AddCylinder(TEXT("TorchPole"), LWood, G(T.X, T.Y, 0.8f), 4.f, 160.f, false);
			Instances(TEXT("TorchFlame"), SphereMesh, LFire, false, false)->AddInstance(
				FTransform(FRotator::ZeroRotator, G(T.X, T.Y, 1.75f), FVector(0.22f, 0.22f, 0.35f)), true);
			Side = -Side;
		}
		// Wolf stone near the pass.
		AddCylinder(TEXT("WolfStone"), LStone, G(52.f, -10.f, 0.9f), 95.f, 180.f, true);
		AddBox(TEXT("Wolf"), LDark, G(52.f, -10.f, 2.2f), FVector(140.f, 40.f, 70.f), 30.f, false);
	}
}
