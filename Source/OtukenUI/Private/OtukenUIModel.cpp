#include "OtukenUIModel.h"

namespace Otuken::UI
{
	namespace
	{
		bool GTurkish = true;

		struct FPair { const TCHAR* Key; const TCHAR* En; const TCHAR* Tr; };
		// Turkish letters as \u escapes so the source stays ASCII.
		const FPair Texts[] = {
			{ TEXT("play"), TEXT("PLAY"), TEXT("OYNA") },
			{ TEXT("heroes"), TEXT("HEROES"), TEXT("KAHRAMANLAR") },
			{ TEXT("settings"), TEXT("SETTINGS"), TEXT("AYARLAR") },
			{ TEXT("quit"), TEXT("QUIT GAME"), TEXT("OYUNDAN ÇIK") },
			{ TEXT("back"), TEXT("< BACK"), TEXT("< GERİ") },
			{ TEXT("home"), TEXT("HOME"), TEXT("ANA SAYFA") },
			{ TEXT("choose_hero"), TEXT("CHOOSE YOUR HERO"), TEXT("KAHRAMANINI SEÇ") },
			{ TEXT("how_play"), TEXT("HOW DO YOU WANT TO PLAY?"), TEXT("NASIL OYNAMAK İSTİYORSUN?") },
			{ TEXT("game_mode"), TEXT("GAME MODE"), TEXT("OYUN MODU") },
			{ TEXT("rival"), TEXT("RIVAL STRENGTH"), TEXT("RAKİP GÜCÜ") },
			{ TEXT("your_hero"), TEXT("YOUR HERO"), TEXT("KAHRAMANIN") },
			{ TEXT("start"), TEXT("START MATCH"), TEXT("MAÇI BAŞLAT") },
			{ TEXT("easy"), TEXT("Easy"), TEXT("Kolay") },
			{ TEXT("normal"), TEXT("Normal"), TEXT("Normal") },
			{ TEXT("hard"), TEXT("Hard"), TEXT("Zor") },
			{ TEXT("tank"), TEXT("TANK"), TEXT("TANK") },
			{ TEXT("damage"), TEXT("DAMAGE"), TEXT("HASAR") },
			{ TEXT("support"), TEXT("SUPPORT"), TEXT("DESTEK") },
			{ TEXT("health"), TEXT("HEALTH"), TEXT("CAN") },
			{ TEXT("difficulty"), TEXT("Difficulty"), TEXT("Zorluk") },
			{ TEXT("strong"), TEXT("STRONG AGAINST"), TEXT("GÜÇLÜ OLDUĞU") },
			{ TEXT("weak"), TEXT("WATCH OUT FOR"), TEXT("DİKKAT ET") },
			{ TEXT("select"), TEXT("SELECT"), TEXT("SEÇ") },
			{ TEXT("sensitivity"), TEXT("Mouse sensitivity"), TEXT("Fare hassasiyeti") },
			{ TEXT("invert"), TEXT("Invert mouse Y"), TEXT("Fare Y eksenini ters çevir") },
			{ TEXT("fov"), TEXT("Field of view"), TEXT("Görüş alanı") },
			{ TEXT("view"), TEXT("Default view"), TEXT("Varsayılan görünüm") },
			{ TEXT("first"), TEXT("First person"), TEXT("Birinci şahıs") },
			{ TEXT("third"), TEXT("Third person"), TEXT("Üçüncü şahıs") },
			{ TEXT("quality"), TEXT("Graphics quality"), TEXT("Grafik kalitesi") },
			{ TEXT("q0"), TEXT("Low"), TEXT("Düşük") },
			{ TEXT("q1"), TEXT("Medium"), TEXT("Orta") },
			{ TEXT("q2"), TEXT("High"), TEXT("Yüksek") },
			{ TEXT("q3"), TEXT("Epic"), TEXT("Destans\u0131") },
			{ TEXT("volume"), TEXT("Volume"), TEXT("Ses") },
			{ TEXT("language"), TEXT("Language"), TEXT("Dil") },
			{ TEXT("keys"), TEXT("CONTROLS"), TEXT("KONTROLLER") },
			{ TEXT("save"), TEXT("SAVE"), TEXT("KAYDET") },
			{ TEXT("saved"), TEXT("Settings saved."), TEXT("Ayarlar kaydedildi.") },
			{ TEXT("k_move"), TEXT("Move"), TEXT("Hareket") },
			{ TEXT("k_Fire"), TEXT("Primary fire"), TEXT("Ana saldırı") },
			{ TEXT("k_Alt"), TEXT("Secondary"), TEXT("İkincil") },
			{ TEXT("k_Skill1"), TEXT("Skill 1"), TEXT("Yetenek 1") },
			{ TEXT("k_Skill2"), TEXT("Skill 2"), TEXT("Yetenek 2") },
			{ TEXT("k_Ult"), TEXT("Ultimate"), TEXT("Nihai güç") },
			{ TEXT("k_Jump"), TEXT("Jump"), TEXT("Zıpla") },
			{ TEXT("k_Reload"), TEXT("Reload"), TEXT("Yeniden doldur") },
			{ TEXT("k_Camera"), TEXT("First / third person"), TEXT("Birinci / üçüncü şahıs") },
			{ TEXT("k_Shoulder"), TEXT("Swap shoulder"), TEXT("Omuz değiştir") },
			{ TEXT("k_Score"), TEXT("Scoreboard"), TEXT("Skor tablosu") },
			{ TEXT("k_Pause"), TEXT("Pause"), TEXT("Duraklat") },
			{ TEXT("paused"), TEXT("PAUSED"), TEXT("DURAKLATILDI") },
			{ TEXT("resume"), TEXT("RESUME"), TEXT("DEVAM ET") },
			{ TEXT("leave"), TEXT("LEAVE MATCH"), TEXT("MAÇTAN AYRIL") },
			{ TEXT("reloading"), TEXT("RELOADING"), TEXT("DOLDURULUYOR") },
			{ TEXT("press_reload"), TEXT("Press R to reload"), TEXT("Doldurmak için R") },
			{ TEXT("fallen"), TEXT("FALLEN"), TEXT("DÜŞTÜN") },
			{ TEXT("respawn"), TEXT("Back at camp in %s"), TEXT("%s sonra obada") },
			{ TEXT("victory"), TEXT("VICTORY"), TEXT("ZAFER") },
			{ TEXT("defeat"), TEXT("DEFEAT"), TEXT("YENİLGİ") },
			{ TEXT("draw"), TEXT("DRAW"), TEXT("BERABERE") },
			{ TEXT("team0"), TEXT("TENGRI'S HOST"), TEXT("TENGRİ'NİN ORDUSU") },
			{ TEXT("team1"), TEXT("ERLIK'S HORDE"), TEXT("ERLİK'İN SÜRÜSÜ") },
			{ TEXT("you"), TEXT("(you)"), TEXT("(sen)") },
			{ TEXT("contested"), TEXT("CONTESTED"), TEXT("ÇEKİŞİLİYOR") },
			{ TEXT("round"), TEXT("ROUND %s"), TEXT("TUR %s") },
			{ TEXT("overtime"), TEXT("OVERTIME"), TEXT("UZATMA") },
			{ TEXT("sb_hero"), TEXT("HERO"), TEXT("KAHRAMAN") },
			{ TEXT("ult_ready"), TEXT("READY"), TEXT("HAZIR") },
		};
	}

	void SetLanguage(const FString& Lang) { GTurkish = !Lang.Equals(TEXT("en"), ESearchCase::IgnoreCase); }
	bool IsTurkish() { return GTurkish; }

	FString Tr(const FString& Key)
	{
		for (const FPair& P : Texts) if (Key == P.Key) return GTurkish ? P.Tr : P.En;
		return Key;
	}

	FString FormatTimer(float Seconds)
	{
		const int32 S = FMath::Max(0, FMath::CeilToInt(Seconds));
		return FString::Printf(TEXT("%d:%02d"), S / 60, S % 60);
	}

	FString FormatCooldown(float Seconds)
	{
		if (Seconds <= 0.f) return FString();
		if (Seconds < 1.f) return FString::Printf(TEXT("%.1f"), FMath::Max(0.1f, FMath::CeilToFloat(Seconds * 10.f) / 10.f));
		return FString::FromInt(FMath::CeilToInt(Seconds));
	}

	FString FormatPercent(float Fraction01)
	{
		const int32 P = FMath::Clamp(FMath::FloorToInt(Fraction01 * 100.f + 1e-3f), 0, 100);
		return GTurkish ? FString::Printf(TEXT("%%%d"), P) : FString::Printf(TEXT("%d%%"), P);
	}

	FString FormatAmmo(int32 Ammo, int32 MaxAmmo)
	{
		return MaxAmmo > 0 ? FString::Printf(TEXT("%d / %d"), FMath::Max(0, Ammo), MaxAmmo) : FString();
	}

	FString RoleName(ERole Role)
	{
		switch (Role)
		{
		case ERole::Tank: return Tr(TEXT("tank"));
		case ERole::Damage: return Tr(TEXT("damage"));
		default: return Tr(TEXT("support"));
		}
	}

	FString DifficultyName(int32 D)
	{
		return Tr(D <= 0 ? TEXT("easy") : D == 1 ? TEXT("normal") : TEXT("hard"));
	}

	FString KeyLabel(const FString& K)
	{
		if (K == TEXT("LeftMouseButton")) return TEXT("LMB");
		if (K == TEXT("RightMouseButton")) return TEXT("RMB");
		if (K == TEXT("MiddleMouseButton")) return TEXT("MMB");
		if (K == TEXT("LeftShift") || K == TEXT("RightShift")) return TEXT("Shift");
		if (K == TEXT("SpaceBar")) return TEXT("Space");
		if (K == TEXT("LeftControl")) return TEXT("Ctrl");
		if (K == TEXT("Escape")) return TEXT("Esc");
		return K;
	}

	void FKillFeed::Push(const FKillRow& Row)
	{
		Rows.Insert(Row, 0);
		Rows[0].Age = 0.f;
		if (Rows.Num() > MaxRows) Rows.SetNum(MaxRows);
	}

	void FKillFeed::Tick(float Dt)
	{
		for (FKillRow& R : Rows) R.Age += Dt;
		Rows.RemoveAll([](const FKillRow& R) { return R.Age >= Life; });
	}

	void SortScoreboard(TArray<FScoreRow>& Rows)
	{
		Rows.StableSort([](const FScoreRow& A, const FScoreRow& B)
		{
			if (A.Team != B.Team) return A.Team < B.Team;
			if (A.Kills != B.Kills) return A.Kills > B.Kills;
			if (A.Deaths != B.Deaths) return A.Deaths < B.Deaths;
			return A.Name < B.Name;
		});
	}

	bool IsLowHealth(float Health, float MaxHealth) { return MaxHealth > 0.f && Health * 10.f < MaxHealth * 3.f; }

	const TArray<FTouchButton>& TouchLayout()
	{
		static const TArray<FTouchButton> L = [] {
			TArray<FTouchButton> B;
			auto Add = [&B](ETouchAction A, float Ax, float Ay, float X, float Y, float R) { FTouchButton T; T.Action = A; T.Anchor = FVector2D(Ax, Ay); T.Offset = FVector2D(X, Y); T.Radius = R; B.Add(T); };
			Add(ETouchAction::Pause, 0, 0, 38, 36, 24);
			Add(ETouchAction::Scoreboard, 0, 0, 96, 36, 24);
			Add(ETouchAction::Camera, 0, 0, 154, 36, 24);
			Add(ETouchAction::Fire, 1, 1, -110, -120, 50);
			Add(ETouchAction::AltFire, 1, 1, -200, -60, 34);
			Add(ETouchAction::Jump, 1, 1, -60, -40, 34);
			Add(ETouchAction::Crouch, 1, 1, -60, -210, 28);
			Add(ETouchAction::Reload, 1, 1, -250, -150, 28);
			Add(ETouchAction::Skill1, 1, 1, -200, -220, 32);
			Add(ETouchAction::Skill2, 1, 1, -130, -260, 32);
			Add(ETouchAction::Ult, 1, 0.5f, -60, -40, 38);
			return B;
		}();
		return L;
	}

	FString TouchId(ETouchAction A)
	{
		static const TCHAR* Names[] = { TEXT("fire"), TEXT("alt"), TEXT("jump"), TEXT("crouch"), TEXT("reload"), TEXT("skill1"), TEXT("skill2"), TEXT("ult"), TEXT("score"), TEXT("pause"), TEXT("camera") };
		const int32 I = static_cast<int32>(A);
		return I < UE_ARRAY_COUNT(Names) ? FString(TEXT("touch:")) + Names[I] : FString();
	}

	TArray<TArray<FVector2D>> TouchIcon(ETouchAction A)
	{
		using P = TArray<FVector2D>;
		auto Ring = [](float R, float From, float To, FVector2D C = FVector2D::ZeroVector)
		{
			P Out;
			for (int32 I = 0; I <= 16; ++I) { const float T = FMath::Lerp(From, To, I / 16.f); Out.Add(C + FVector2D(FMath::Cos(T), FMath::Sin(T)) * R); }
			return Out;
		};
		switch (A)
		{
		case ETouchAction::Fire: // arrowhead with fletching
			return { P{ { -0.8f, 0.8f }, { 0.7f, -0.7f } }, P{ { 0.2f, -0.7f }, { 0.7f, -0.7f }, { 0.7f, -0.2f } }, P{ { -0.8f, 0.4f }, { -0.5f, 0.5f }, { -0.4f, 0.8f } } };
		case ETouchAction::AltFire: // two chevrons
			return { P{ { -0.7f, -0.6f }, { 0.f, 0.f }, { -0.7f, 0.6f } }, P{ { 0.f, -0.6f }, { 0.7f, 0.f }, { 0.f, 0.6f } } };
		case ETouchAction::Jump: // up arrow over a ground line
			return { P{ { 0.f, 0.5f }, { 0.f, -0.7f } }, P{ { -0.5f, -0.2f }, { 0.f, -0.7f }, { 0.5f, -0.2f } }, P{ { -0.7f, 0.8f }, { 0.7f, 0.8f } } };
		case ETouchAction::Crouch: // down arrow onto a ground line
			return { P{ { 0.f, -0.7f }, { 0.f, 0.4f } }, P{ { -0.5f, -0.1f }, { 0.f, 0.4f }, { 0.5f, -0.1f } }, P{ { -0.7f, 0.8f }, { 0.7f, 0.8f } } };
		case ETouchAction::Reload: // circular arrow
			return { Ring(0.65f, -2.6f, 2.0f), P{ { 0.05f, 0.25f }, { -0.27f, 0.6f }, { 0.15f, 0.85f } } };
		case ETouchAction::Skill1: // one rune stroke: Orkhon-like branch
			return { P{ { 0.f, -0.8f }, { 0.f, 0.8f } }, P{ { 0.f, -0.2f }, { -0.55f, -0.7f } } };
		case ETouchAction::Skill2: // two-branch rune
			return { P{ { 0.f, -0.8f }, { 0.f, 0.8f } }, P{ { 0.f, -0.2f }, { -0.55f, -0.7f } }, P{ { 0.f, 0.2f }, { 0.55f, -0.3f } } };
		case ETouchAction::Ult: // sun disc with rays
		{
			TArray<P> Out = { Ring(0.35f, 0.f, UE_TWO_PI) };
			for (int32 I = 0; I < 8; ++I) { const float T = I * UE_TWO_PI / 8.f; const FVector2D D(FMath::Cos(T), FMath::Sin(T)); Out.Add(P{ D * 0.55f, D * 0.85f }); }
			return Out;
		}
		case ETouchAction::Scoreboard: // three rows
			return { P{ { -0.7f, -0.5f }, { 0.7f, -0.5f } }, P{ { -0.7f, 0.f }, { 0.7f, 0.f } }, P{ { -0.7f, 0.5f }, { 0.7f, 0.5f } } };
		case ETouchAction::Pause: // two bars
			return { P{ { -0.3f, -0.6f }, { -0.3f, 0.6f } }, P{ { 0.3f, -0.6f }, { 0.3f, 0.6f } } };
		case ETouchAction::Camera: // eye
			return { Ring(0.8f, UE_PI * 1.2f, UE_PI * 1.8f, FVector2D(0, 0.45f)), Ring(0.8f, UE_PI * 0.2f, UE_PI * 0.8f, FVector2D(0, -0.45f)), Ring(0.2f, 0.f, UE_TWO_PI) };
		default:
			return {};
		}
	}
}
