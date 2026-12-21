#include "MapLayout.h"

namespace Otuken
{
	namespace
	{
		constexpr float Cell = MapCatalog::Cell;

		TCHAR At(const TCHAR* const* Grid, int32 Rows, int32 C, int32 R)
		{
			if (R < 0 || R >= Rows || C < 0 || C >= MapCatalog::GridCols)
			{
				return TEXT('.');
			}
			return Grid[R][C];
		}

		void AddCellWall(FMapLayout& Out, float X, float Z, float Len, float Dir, float H, float Thick, EWallKind Kind)
		{
			FMapWall W;
			W.X = X; W.Z = Z; W.Length = Len; W.DirDeg = Dir; W.Height = H; W.Thick = Thick; W.Kind = Kind;
			Out.Walls.Add(W);
		}
	}

	FVector2f FMapLayout::CellCentre(float Col, float Row)
	{
		const float X0 = -MapCatalog::GridCols * Cell * 0.5f;
		const float Z0 = -MapCatalog::GridRows * Cell * 0.5f;
		return FVector2f(X0 + (Col + 0.5f) * Cell, Z0 + (Row + 0.5f) * Cell);
	}

	FObstacleShape FMapLayout::Shape(EObstacleKind Kind)
	{
		switch (Kind)
		{
		case EObstacleKind::Rock: return { 0.95f, 3.0f, 0.4f };
		case EObstacleKind::Balbal: return { 0.6f, 2.4f, 0.6f };
		case EObstacleKind::Larch:
		case EObstacleKind::Birch: return { 0.42f, 6.0f, 2.0f };
		case EObstacleKind::RuinedYurt: return { 2.2f, 3.0f, 0.5f };
		case EObstacleKind::Yurt: return { 2.3f, 4.0f, 0.8f };
		case EObstacleKind::KutTree: return { 0.55f, 3.0f, 1.0f };
		}
		return { 0.5f, 2.f, 1.f };
	}

	TArray<FIntRect> MergeWallCells(const TCHAR* const* Grid, int32 Rows, TCHAR Ch)
	{
		const int32 W = MapCatalog::GridCols;
		TArray<FIntRect> Rects;
		TSet<FIntPoint> Used;
		TMap<FIntPoint, int32> Open; // (c0, c1) -> index of the rect that ended on the row above
		for (int32 R = 0; R < Rows; ++R)
		{
			TMap<FIntPoint, int32> NextOpen;
			int32 C = 0;
			while (C < W)
			{
				if (Grid[R][C] != Ch)
				{
					++C;
					continue;
				}
				int32 C1 = C;
				while (C1 + 1 < W && Grid[R][C1 + 1] == Ch)
				{
					++C1;
				}
				if (C1 > C)
				{
					const FIntPoint Key(C, C1);
					if (const int32* I = Open.Find(Key))
					{
						Rects[*I].Max.Y = R;
						NextOpen.Add(Key, *I);
					}
					else
					{
						NextOpen.Add(Key, Rects.Add(FIntRect(C, R, C1, R)));
					}
					for (int32 X = C; X <= C1; ++X)
					{
						Used.Add(FIntPoint(X, R));
					}
				}
				C = C1 + 1;
			}
			Open = MoveTemp(NextOpen);
		}
		for (int32 C = 0; C < W; ++C)
		{
			int32 R = 0;
			while (R < Rows)
			{
				if (Grid[R][C] != Ch || Used.Contains(FIntPoint(C, R)))
				{
					++R;
					continue;
				}
				int32 R1 = R;
				while (R1 + 1 < Rows && Grid[R1 + 1][C] == Ch && !Used.Contains(FIntPoint(C, R1 + 1)))
				{
					++R1;
				}
				Rects.Add(FIntRect(C, R, C, R1));
				R = R1 + 1;
			}
		}
		return Rects;
	}

	FMapLayout FMapLayout::Parse(const TCHAR* const* Grid, int32 Rows, bool bKutTree)
	{
		FMapLayout Out;
		if (Grid != nullptr && Rows > 0)
		{
			const int32 W = MapCatalog::GridCols;
			for (int32 R = 0; R < Rows; ++R)
			{
				for (int32 C = 0; C < W; ++C)
				{
					const FVector2f P = CellCentre(static_cast<float>(C), static_cast<float>(R));
					const TCHAR Ch = Grid[R][C];
					switch (Ch)
					{
					case TEXT('R'): Out.Obstacles.Add({ P.X, P.Y, 0.95f, EObstacleKind::Rock, C * 73 + R * 151 }); break;
					case TEXT('B'): Out.Obstacles.Add({ P.X, P.Y, 0.6f, EObstacleKind::Balbal, C * 73 + R * 151 }); break;
					case TEXT('T'):
					{
						// Larch mostly, now and then a birch; nudged off the grid so groves look grown.
						const int32 HH = (C * 73 + R * 151) % 97;
						const float Jx = static_cast<float>(HH % 7 - 3) * 0.12f;
						const float Jz = static_cast<float>(HH % 5 - 2) * 0.15f;
						Out.Obstacles.Add({ P.X + Jx, P.Y + Jz, 0.42f, HH % 3 == 0 ? EObstacleKind::Birch : EObstacleKind::Larch, HH });
						break;
					}
					case TEXT('Y'): Out.Obstacles.Add({ P.X, P.Y, 2.2f, EObstacleKind::RuinedYurt, C * 73 + R * 151 }); break;
					case TEXT('U'): Out.Obstacles.Add({ P.X, P.Y, 2.3f, EObstacleKind::Yurt, C * 73 + R * 151 }); break;
					case TEXT('C'):
					case TEXT('W'):
					{
						const bool bCart = Ch == TEXT('C');
						const TCHAR Mate = bCart ? TEXT('-') : TEXT('+');
						const float Dx = At(Grid, Rows, C + 1, R) == Mate ? 1.f : -1.f;
						AddCellWall(Out, P.X + Cell * 0.5f * Dx, P.Y, bCart ? 3.4f : 4.2f, 0.f, bCart ? 1.25f : 2.3f, bCart ? 1.6f : 2.0f,
							bCart ? EWallKind::Cart : EWallKind::Wagon);
						break;
					}
					case TEXT('c'):
					case TEXT('w'):
					{
						const bool bCart = Ch == TEXT('c');
						const TCHAR Mate = bCart ? TEXT('-') : TEXT('+');
						const float Dz = At(Grid, Rows, C, R + 1) == Mate ? 1.f : -1.f;
						AddCellWall(Out, P.X, P.Y + Cell * 0.5f * Dz, bCart ? 3.4f : 4.2f, 90.f, bCart ? 1.25f : 2.3f, bCart ? 1.6f : 2.0f,
							bCart ? EWallKind::Cart : EWallKind::Wagon);
						break;
					}
					case TEXT('H'):
					{
						const float Hx = At(Grid, Rows, C + 1, R) == TEXT('_') ? 1.f : -1.f;
						const float Hz = At(Grid, Rows, C, R + 1) == TEXT('_') ? 1.f : -1.f;
						AddCellWall(Out, P.X + Cell * 0.5f * Hx, P.Y + Cell * 0.5f * Hz, 4.2f, 0.f, 2.5f, 3.6f, EWallKind::Hut);
						break;
					}
					case TEXT('*'): Out.Bushes.Add(P); break;
					case TEXT('A'): Out.Herd.Add({ P.X, P.Y, false }); break;
					case TEXT('O'): Out.Herd.Add({ P.X, P.Y, true }); break;
					case TEXT('X'):
						AddCellWall(Out, P.X, P.Y, 1.7f, static_cast<float>((C * 37 + R * 11) % 60) - 30.f, 1.05f, 1.3f, EWallKind::Crates);
						break;
					case TEXT('k'): Out.Kits.Add({ P.X, P.Y, false }); break;
					case TEXT('K'): Out.Kits.Add({ P.X, P.Y, true }); break;
					default: break;
					}
				}
			}

			// Wattle fences: runs of fence cells, one fence each.
			for (const FIntRect& Rc : MergeWallCells(Grid, Rows, TEXT(':')))
			{
				const FVector2f M = CellCentre((Rc.Min.X + Rc.Max.X) * 0.5f, (Rc.Min.Y + Rc.Max.Y) * 0.5f);
				const float Fw = (Rc.Max.X - Rc.Min.X + 1) * Cell;
				const float Fd = (Rc.Max.Y - Rc.Min.Y + 1) * Cell;
				AddCellWall(Out, M.X, M.Y, Fw >= Fd ? Fw : Fd, Fw >= Fd ? 0.f : 90.f, 1.0f, 0.3f, EWallKind::Fence);
			}

			// Dry-stone walls: tall blocks, then low lines 0.8 m thick.
			for (const TCHAR Ch : { TEXT('#'), TEXT('=') })
			{
				const bool bTall = Ch == TEXT('#');
				for (const FIntRect& Rc : MergeWallCells(Grid, Rows, Ch))
				{
					const FVector2f M = CellCentre((Rc.Min.X + Rc.Max.X) * 0.5f, (Rc.Min.Y + Rc.Max.Y) * 0.5f);
					const float Cw = (Rc.Max.X - Rc.Min.X + 1) * Cell;
					const float Ch2 = (Rc.Max.Y - Rc.Min.Y + 1) * Cell;
					const float H = bTall ? MapCatalog::Tall : MapCatalog::Low;
					const EWallKind Kind = bTall ? EWallKind::Tall : EWallKind::Low;
					if (Cw >= Ch2)
					{
						AddCellWall(Out, M.X, M.Y, Cw, 0.f, H, bTall ? Ch2 : 0.8f, Kind);
					}
					else
					{
						AddCellWall(Out, M.X, M.Y, Ch2, 90.f, H, bTall ? Cw : 0.8f, Kind);
					}
				}
			}
		}
		if (bKutTree)
		{
			Out.Obstacles.Add({ 0.f, 0.f, 0.55f, EObstacleKind::KutTree, 0 });
		}
		return Out;
	}

	int32 FMapLayout::CountWalls(EWallKind Kind) const
	{
		int32 N = 0;
		for (const FMapWall& W : Walls) { N += W.Kind == Kind ? 1 : 0; }
		return N;
	}

	int32 FMapLayout::CountObstacles(EObstacleKind Kind) const
	{
		int32 N = 0;
		for (const FMapObstacle& O : Obstacles) { N += O.Kind == Kind ? 1 : 0; }
		return N;
	}
}
