# Otuken.Loc

Turkish (default) and English text. Implements `ILocalizer` (`Localizer`).

- Table: `Assets/Otuken/Resources/Loc/strings.csv`, columns `key,en,tr` (RFC 4180 quoting), about 1010 keys.
  Lookup: current language, then English, then the key itself (SPEC 10.1). `T(key, args)` fills `{0}` / `{0:0.0}`
  without ever throwing; Turkish numbers use a decimal comma.
- Generated, not typed (SPEC 10.2): `python Tools~/extract_loc.py <otuken-godot> <old unity checkout> Tools~/extra.csv
  ../../Resources/Loc/strings.csv`. It reads `scripts/loc.gd`, `abilities_data.gd`, `hero_story.gd`, `voice_lines.gd`,
  `maps.gd` from Godot and `HeroDb.cs` + `Heroes/*.cs` (the four new heroes) from the old Unity branch, converts
  `%s/%d/%.1f` to `{n}` and splits `tk_multi` into `tk_multi_1..5`. Keys the rebuild added (net.*, ann_*, auth
  errors, role.*, voice lines of the four new heroes) live in `Tools~/extra.csv`; edit there, then regenerate.
- Key groups: Godot UI keys as-is (`play_big`, `respawn`, `st_*`, `net_*` ...), `hero.<key>.title|lore|story|tipN`,
  `ability.<key>.<slot>.name|desc`, `voice.<hero>.<event>`, `map.<key>[.desc]`, `mode.<mode>`, `role.<role>`,
  `side.tengri|erlik`, `net.refused.*` and the other Net keys.
- Wiring (App): `var loc = Localizer.FromResources(); loc.AttachSettings(settings); Services.Register<ILocalizer>(loc);`
  `LanguageChanged` fires once per real change (from `SetLanguage` or the settings' language).
