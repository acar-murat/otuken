#include "HeightField.h"

namespace Otuken
{
	const FHeightField* FHeightField::Active = nullptr;

	FHeightField::FHeightField(const FMapDef& Map)
		: Noise(Map.NoiseSeed, 0.05f, 3)
		, Kurgans(Map.Kurgans)
		, Path(Map.Path)
	{
		if (Map.bKutTree)
		{
			Flat.Add(FVector2f(0.f, 0.f));
		}
		Flat.Append(Map.Flags);
		ResetCraters();
	}

	float FHeightField::Smoothstep(float E0, float E1, float X)
	{
		const float T = FMath::Clamp((X - E0) / (E1 - E0), 0.f, 1.f);
		return T * T * (3.f - 2.f * T);
	}

	float FHeightField::BaseHeight(float X, float Z) const
	{
		float Hh = Noise.Get(X, Z) * 0.35f;
		for (const FKurgan& K : Kurgans)
		{
			const float D = FMath::Sqrt((X - K.X) * (X - K.X) + (Z - K.Z) * (Z - K.Z));
			if (D < K.R)
			{
				Hh += K.H * (0.5f + 0.5f * FMath::Cos(UE_PI * D / K.R));
			}
		}
		for (int32 S = -1; S <= 1; S += 2)
		{
			const float Sx = S * SpawnX;
			const float Ds = FMath::Sqrt((X - Sx) * (X - Sx) + Z * Z);
			if (Ds < SpawnR + 1.5f)
			{
				Hh = FMath::Lerp(0.f, Hh, Smoothstep(SpawnR, SpawnR + 1.5f, Ds));
			}
		}
		for (const FVector2f& F : Flat)
		{
			const float Dp = FMath::Sqrt((X - F.X) * (X - F.X) + (Z - F.Y) * (Z - F.Y));
			if (Dp < PointR + 1.f)
			{
				Hh = FMath::Lerp(0.f, Hh, Smoothstep(PointR, PointR + 1.f, Dp));
			}
		}
		if (Path.Num() > 1)
		{
			const float Dr = PathDistance(Path, X, Z);
			if (Dr < 3.2f)
			{
				Hh = FMath::Lerp(Hh * 0.12f, Hh, Smoothstep(1.6f, 3.2f, Dr));
			}
		}
		const float E = FMath::Max(FMath::Abs(X) - MapCatalog::FieldHalfX, FMath::Abs(Z) - MapCatalog::FieldHalfZ);
		if (E > -1.f)
		{
			Hh += Smoothstep(-1.f, 3.5f, E) * 7.f;
		}
		return Hh;
	}

	float FHeightField::Height(float X, float Z) const
	{
		const float Fx = (X - X0) / Spacing;
		const float Fz = (Z - Z0) / Spacing;
		if (Fx < 0.f || Fz < 0.f || Fx >= W - 1 || Fz >= H - 1 || Grid.Num() != W * H)
		{
			return BaseHeight(X, Z);
		}
		const int32 Ix = static_cast<int32>(Fx);
		const int32 Iz = static_cast<int32>(Fz);
		const float Tx = Fx - Ix;
		const float Tz = Fz - Iz;
		const int32 I = Iz * W + Ix;
		return FMath::Lerp(FMath::Lerp(Grid[I], Grid[I + 1], Tx), FMath::Lerp(Grid[I + W], Grid[I + W + 1], Tx), Tz);
	}

	FVector3f FHeightField::Normal(float X, float Z) const
	{
		const float E = Spacing;
		const float Dx = Height(X + E, Z) - Height(X - E, Z);
		const float Dz = Height(X, Z + E) - Height(X, Z - E);
		return FVector3f(-Dx, 2.f * E, -Dz).GetSafeNormal();
	}

	void FHeightField::ResetCraters()
	{
		CraterLog.Reset();
		Grid.SetNumUninitialized(W * H);
		for (int32 Iz = 0; Iz < H; ++Iz)
		{
			for (int32 Ix = 0; Ix < W; ++Ix)
			{
				Grid[Iz * W + Ix] = BaseHeight(GridX(Ix), GridZ(Iz));
			}
		}
		++Rev;
	}

	FCellSpan FHeightField::Dig(float X, float Z, float RadiusFlat)
	{
		FCellSpan Span;
		if (RadiusFlat <= 0.f)
		{
			return Span;
		}
		const float R = RadiusFlat / CraterSphereFactor;
		const float Cy = FMath::Max(Height(X, Z) + 0.8f * R, BaseHeight(X, Z) - MaxCraterDepth + R);
		Span.X0 = FMath::Max(0, FMath::FloorToInt((X - R - X0) / Spacing));
		Span.X1 = FMath::Min(W - 1, FMath::CeilToInt((X + R - X0) / Spacing));
		Span.Z0 = FMath::Max(0, FMath::FloorToInt((Z - R - Z0) / Spacing));
		Span.Z1 = FMath::Min(H - 1, FMath::CeilToInt((Z + R - Z0) / Spacing));
		for (int32 Iz = Span.Z0; Iz <= Span.Z1; ++Iz)
		{
			for (int32 Ix = Span.X0; Ix <= Span.X1; ++Ix)
			{
				const float Gx = GridX(Ix) - X;
				const float Gz = GridZ(Iz) - Z;
				const float D2 = Gx * Gx + Gz * Gz;
				if (D2 >= R * R)
				{
					continue;
				}
				float& Cell = Grid[Iz * W + Ix];
				Cell = FMath::Min(Cell, Cy - FMath::Sqrt(R * R - D2));
			}
		}
		CraterLog.Add({ X, Z, RadiusFlat });
		++Rev;
		return Span;
	}

	float FHeightField::PathDistance(const TArray<FVector2f>& InPath, float X, float Z)
	{
		float Best = TNumericLimits<float>::Max();
		for (int32 I = 1; I < InPath.Num(); ++I)
		{
			const FVector2f A = InPath[I - 1];
			const FVector2f B = InPath[I];
			const float Abx = B.X - A.X;
			const float Abz = B.Y - A.Y;
			const float T = FMath::Clamp(((X - A.X) * Abx + (Z - A.Y) * Abz) / FMath::Max(Abx * Abx + Abz * Abz, 0.0001f), 0.f, 1.f);
			const float Dx = X - (A.X + Abx * T);
			const float Dz = Z - (A.Y + Abz * T);
			Best = FMath::Min(Best, FMath::Sqrt(Dx * Dx + Dz * Dz));
		}
		return Best;
	}

	float FHeightField::PathLength(const TArray<FVector2f>& InPath)
	{
		float L = 0.f;
		for (int32 I = 1; I < InPath.Num(); ++I)
		{
			L += FVector2f::Distance(InPath[I - 1], InPath[I]);
		}
		return L;
	}

	FVector2f FHeightField::PathPoint(const TArray<FVector2f>& InPath, float D, FVector2f& OutDir)
	{
		for (int32 I = 1; I < InPath.Num(); ++I)
		{
			const FVector2f A = InPath[I - 1];
			const FVector2f B = InPath[I];
			const float L = FVector2f::Distance(A, B);
			if (D <= L || I == InPath.Num() - 1)
			{
				OutDir = (B - A) / FMath::Max(L, 0.001f);
				return A + OutDir * FMath::Clamp(D, 0.f, L);
			}
			D -= L;
		}
		OutDir = FVector2f(1.f, 0.f);
		return InPath.Num() > 0 ? InPath[0] : FVector2f::ZeroVector;
	}

	namespace Concealment
	{
		bool InBush(const TArray<FVector2f>& Bushes, float X, float Z)
		{
			for (const FVector2f& B : Bushes)
			{
				if ((B.X - X) * (B.X - X) + (B.Y - Z) * (B.Y - Z) < BushRadius * BushRadius)
				{
					return true;
				}
			}
			return false;
		}

		bool Concealed(const TArray<FVector2f>& Bushes, float Vx, float Vz, float Tx, float Tz)
		{
			return (Vx - Tx) * (Vx - Tx) + (Vz - Tz) * (Vz - Tz) > RevealRange * RevealRange && InBush(Bushes, Tx, Tz);
		}

		bool ConcealedFrom(const TArray<FVector2f>& Bushes, float Vx, float Vz, int32 ViewerTeam, float Tx, float Tz, int32 TargetTeam)
		{
			return ViewerTeam != TargetTeam && Concealed(Bushes, Vx, Vz, Tx, Tz);
		}
	}
}
