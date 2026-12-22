#include "OtukenUserSettings.h"
#include "Dom/JsonObject.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"
#include "Serialization/JsonWriter.h"

namespace Otuken
{
	void FUserSettings::Clamp()
	{
		MouseSensitivity = FMath::Clamp(MouseSensitivity, MinSensitivity, MaxSensitivity);
		Fov = FMath::Clamp(Fov, MinFov, MaxFov);
		Quality = FMath::Clamp(Quality, 0, MaxQuality);
		Volume = FMath::Clamp(Volume, 0.f, 1.f);
		Difficulty = FMath::Clamp(Difficulty, 0, 2);
		Mode = FMath::Clamp(Mode, 0, 4);
		Language = Language.ToLower() == TEXT("en") ? TEXT("en") : TEXT("tr");
		if (Hero.IsEmpty()) Hero = TEXT("bozkurt");
	}

	FString FUserSettings::ToJson() const
	{
		TSharedRef<FJsonObject> O = MakeShared<FJsonObject>();
		O->SetNumberField(TEXT("mouseSensitivity"), MouseSensitivity);
		O->SetBoolField(TEXT("invertY"), bInvertY);
		O->SetNumberField(TEXT("fov"), Fov);
		O->SetBoolField(TEXT("thirdPerson"), bThirdPerson);
		O->SetNumberField(TEXT("quality"), Quality);
		O->SetNumberField(TEXT("volume"), Volume);
		O->SetStringField(TEXT("language"), Language);
		O->SetStringField(TEXT("hero"), Hero);
		O->SetNumberField(TEXT("mode"), Mode);
		O->SetNumberField(TEXT("difficulty"), Difficulty);
		FString Out;
		TSharedRef<TJsonWriter<>> W = TJsonWriterFactory<>::Create(&Out);
		FJsonSerializer::Serialize(O, W);
		return Out;
	}

	bool FUserSettings::FromJson(const FString& Json, FUserSettings& Out)
	{
		TSharedPtr<FJsonObject> O;
		if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), O) || !O.IsValid()) return false;
		double D; bool B; FString S;
		if (O->TryGetNumberField(TEXT("mouseSensitivity"), D)) Out.MouseSensitivity = static_cast<float>(D);
		if (O->TryGetBoolField(TEXT("invertY"), B)) Out.bInvertY = B;
		if (O->TryGetNumberField(TEXT("fov"), D)) Out.Fov = static_cast<float>(D);
		if (O->TryGetBoolField(TEXT("thirdPerson"), B)) Out.bThirdPerson = B;
		if (O->TryGetNumberField(TEXT("quality"), D)) Out.Quality = static_cast<int32>(D);
		if (O->TryGetNumberField(TEXT("volume"), D)) Out.Volume = static_cast<float>(D);
		if (O->TryGetStringField(TEXT("language"), S)) Out.Language = S;
		if (O->TryGetStringField(TEXT("hero"), S)) Out.Hero = S;
		if (O->TryGetNumberField(TEXT("mode"), D)) Out.Mode = static_cast<int32>(D);
		if (O->TryGetNumberField(TEXT("difficulty"), D)) Out.Difficulty = static_cast<int32>(D);
		Out.Clamp();
		return true;
	}

	FString FUserSettings::DefaultPath()
	{
		return FPaths::Combine(FPaths::ProjectSavedDir(), TEXT("Otuken"), TEXT("Settings.json"));
	}

	bool FUserSettings::Save(const FString& Path) const
	{
		return FFileHelper::SaveStringToFile(ToJson(), *Path, FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM);
	}

	FUserSettings FUserSettings::Load(const FString& Path)
	{
		FUserSettings S;
		FString Text;
		if (FFileHelper::LoadFileToString(Text, *Path)) FromJson(Text, S);
		S.Clamp();
		return S;
	}

	FUserSettings& FUserSettings::Get()
	{
		static FUserSettings Live = Load();
		return Live;
	}
}
