// UI logic: formats, TR/EN text, kill feed, scoreboard order, settings save/load, match URL.
#include "OtukenTestKit.h"
#include "OtukenUIModel.h"
#include "OtukenUserSettings.h"
#include "OtukenMenuWidget.h"
#include "HAL/FileManager.h"
#include "Misc/Paths.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;
namespace OUI = Otuken::UI;

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUIFormatTest, "Otuken.UI.Format", Flags)
bool FUIFormatTest::RunTest(const FString&)
{
	TestEqual(TEXT("timer"), OUI::FormatTimer(125.2f), FString(TEXT("2:06")));
	TestEqual(TEXT("timer never negative"), OUI::FormatTimer(-3.f), FString(TEXT("0:00")));
	TestEqual(TEXT("cooldown whole"), OUI::FormatCooldown(3.2f), FString(TEXT("4")));
	TestEqual(TEXT("cooldown tenths"), OUI::FormatCooldown(0.42f), FString(TEXT("0.5")));
	TestEqual(TEXT("cooldown ready"), OUI::FormatCooldown(0.f), FString());
	TestEqual(TEXT("ammo"), OUI::FormatAmmo(7, 12), FString(TEXT("7 / 12")));
	TestEqual(TEXT("no magazine"), OUI::FormatAmmo(0, 0), FString());
	OUI::SetLanguage(TEXT("tr"));
	TestEqual(TEXT("percent tr"), OUI::FormatPercent(0.429f), FString(TEXT("%42")));
	OUI::SetLanguage(TEXT("en"));
	TestEqual(TEXT("percent en"), OUI::FormatPercent(0.999f), FString(TEXT("99%")));
	TestEqual(TEXT("percent full"), OUI::FormatPercent(1.f), FString(TEXT("100%")));
	OUI::SetLanguage(TEXT("tr"));
	TestTrue(TEXT("low health"), OUI::IsLowHealth(29.f, 100.f));
	TestFalse(TEXT("not low"), OUI::IsLowHealth(30.f, 100.f));
	TestEqual(TEXT("key label"), OUI::KeyLabel(TEXT("LeftMouseButton")), FString(TEXT("LMB")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUITextTest, "Otuken.UI.Text", Flags)
bool FUITextTest::RunTest(const FString&)
{
	OUI::SetLanguage(TEXT("en"));
	TestEqual(TEXT("en"), OUI::Tr(TEXT("play")), FString(TEXT("PLAY")));
	OUI::SetLanguage(TEXT("tr"));
	TestEqual(TEXT("tr"), OUI::Tr(TEXT("play")), FString(TEXT("OYNA")));
	TestEqual(TEXT("unknown key falls back"), OUI::Tr(TEXT("nope")), FString(TEXT("nope")));
	TestEqual(TEXT("difficulty"), OUI::DifficultyName(2), FString(TEXT("Zor")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUIKillFeedTest, "Otuken.UI.KillFeed", Flags)
bool FUIKillFeedTest::RunTest(const FString&)
{
	OUI::FKillFeed F;
	for (int32 I = 0; I < 7; ++I) { OUI::FKillRow R; R.Killer = FString::FromInt(I); F.Push(R); F.Tick(1.f); }
	TestEqual(TEXT("at most 5"), F.Rows.Num(), 5);
	TestEqual(TEXT("newest first"), F.Rows[0].Killer, FString(TEXT("6")));
	F.Tick(1.5f);
	TestEqual(TEXT("rows expire after 6 s"), F.Rows.Num(), 4);
	F.Tick(10.f);
	TestEqual(TEXT("all gone"), F.Rows.Num(), 0);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUIScoreboardTest, "Otuken.UI.Scoreboard", Flags)
bool FUIScoreboardTest::RunTest(const FString&)
{
	TArray<OUI::FScoreRow> Rows;
	auto Add = [&Rows](const TCHAR* N, int32 T, int32 K, int32 D) { OUI::FScoreRow R; R.Name = N; R.Team = T; R.Kills = K; R.Deaths = D; Rows.Add(R); };
	Add(TEXT("c"), 1, 9, 0); Add(TEXT("a"), 0, 2, 3); Add(TEXT("b"), 0, 5, 1); Add(TEXT("d"), 0, 2, 1);
	OUI::SortScoreboard(Rows);
	TestEqual(TEXT("team 0 first, most kills"), Rows[0].Name, FString(TEXT("b")));
	TestEqual(TEXT("ties: fewer deaths"), Rows[1].Name, FString(TEXT("d")));
	TestEqual(TEXT("then team 1"), Rows[3].Name, FString(TEXT("c")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUISettingsTest, "Otuken.UI.Settings", Flags)
bool FUISettingsTest::RunTest(const FString&)
{
	FUserSettings Def;
	TestEqual(TEXT("opens on Bozkurt"), Def.Hero, FString(TEXT("bozkurt")));
	TestEqual(TEXT("Turkish by default"), Def.Language, FString(TEXT("tr")));

	FUserSettings S;
	S.MouseSensitivity = 1.6f; S.Fov = 85.f; S.bThirdPerson = true; S.Quality = 1; S.Volume = 0.3f;
	S.Language = TEXT("en"); S.Hero = TEXT("umay"); S.Mode = 2; S.Difficulty = 2; S.bInvertY = true;
	const FString Path = FPaths::Combine(FPaths::ProjectSavedDir(), TEXT("Automation"), TEXT("SettingsTest.json"));
	TestTrue(TEXT("saved"), S.Save(Path));
	const FUserSettings L = FUserSettings::Load(Path);
	OTK_NEAR(TEXT("sensitivity"), L.MouseSensitivity, 1.6f, 1e-4f);
	OTK_NEAR(TEXT("fov"), L.Fov, 85.f, 1e-4f);
	OTK_NEAR(TEXT("volume"), L.Volume, 0.3f, 1e-4f);
	TestTrue(TEXT("third person"), L.bThirdPerson);
	TestTrue(TEXT("invert"), L.bInvertY);
	TestEqual(TEXT("quality"), L.Quality, 1);
	TestEqual(TEXT("language"), L.Language, FString(TEXT("en")));
	TestEqual(TEXT("hero"), L.Hero, FString(TEXT("umay")));
	TestEqual(TEXT("mode"), L.Mode, 2);
	TestEqual(TEXT("difficulty"), L.Difficulty, 2);
	IFileManager::Get().Delete(*Path);

	FUserSettings Bad;
	TestTrue(TEXT("partial json"), FUserSettings::FromJson(TEXT("{\"mouseSensitivity\": 9, \"fov\": 10, \"language\": \"de\"}"), Bad));
	OTK_NEAR(TEXT("sensitivity clamped"), Bad.MouseSensitivity, FUserSettings::MaxSensitivity, 1e-4f);
	OTK_NEAR(TEXT("fov clamped"), Bad.Fov, FUserSettings::MinFov, 1e-4f);
	TestEqual(TEXT("unknown language -> tr"), Bad.Language, FString(TEXT("tr")));
	TestEqual(TEXT("missing field keeps default"), Bad.Hero, FString(TEXT("bozkurt")));
	FUserSettings Junk;
	TestFalse(TEXT("not json"), FUserSettings::FromJson(TEXT("nonsense"), Junk));
	const FUserSettings Missing = FUserSettings::Load(TEXT("Z:/does/not/exist.json"));
	TestEqual(TEXT("missing file -> defaults"), Missing.Hero, FString(TEXT("bozkurt")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUIMatchUrlTest, "Otuken.UI.MatchUrl", Flags)
bool FUIMatchUrlTest::RunTest(const FString&)
{
	const FString U = UOtukenMenuWidget::MatchUrlOptions(1, TEXT("bozkurt"), 2);
	TestTrue(TEXT("bot match game mode"), U.Contains(TEXT("game=/Script/OtukenApp.OtukenBotMatchGameMode")));
	TestTrue(TEXT("ctf"), U.Contains(TEXT("?mode=ctf")));
	TestTrue(TEXT("map"), U.Contains(TEXT("?map=orhun")));
	TestTrue(TEXT("hero"), U.Contains(TEXT("?hero=bozkurt")));
	TestTrue(TEXT("hard"), U.Contains(TEXT("?difficulty=hard")));
	TestTrue(TEXT("unknown hero -> bozkurt"), UOtukenMenuWidget::MatchUrlOptions(0, TEXT("x"), 0).Contains(TEXT("?hero=bozkurt")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FUITouchIconsTest, "Otuken.UI.TouchIcons", Flags)
bool FUITouchIconsTest::RunTest(const FString&)
{
	const int32 N = static_cast<int32>(OUI::ETouchAction::Count);
	TSet<FString> Ids;
	for (int32 I = 0; I < N; ++I)
	{
		const OUI::ETouchAction A = static_cast<OUI::ETouchAction>(I);
		const TArray<TArray<FVector2D>> Icon = OUI::TouchIcon(A);
		TestTrue(FString::Printf(TEXT("action %d has an icon"), I), Icon.Num() > 0);
		for (const TArray<FVector2D>& L : Icon)
		{
			TestTrue(TEXT("each stroke has 2+ points"), L.Num() >= 2);
			for (const FVector2D& P : L) TestTrue(TEXT("icon inside its unit box"), FMath::Abs(P.X) <= 1.f && FMath::Abs(P.Y) <= 1.f);
		}
		const FString Id = OUI::TouchId(A);
		TestTrue(TEXT("id"), Id.StartsWith(TEXT("touch:")));
		Ids.Add(Id);
		bool bOnScreen = false;
		for (const OUI::FTouchButton& B : OUI::TouchLayout()) bOnScreen |= B.Action == A;
		TestTrue(FString::Printf(TEXT("action %s is in the phone layout"), *Id), bOnScreen);
	}
	TestEqual(TEXT("ids unique"), Ids.Num(), N);
	TestEqual(TEXT("one button per action"), OUI::TouchLayout().Num(), N);
	return true;
}

#endif
