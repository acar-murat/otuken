# Hero voice lines (Azure Neural TTS)

Synthetic hero voices in a "classic Turkish adventure film" dubbing style, made from original lines with stock
Azure voices. No real actor, dubbing artist or film is sampled, cloned or imitated (see `docs/licences/audio.csv`).

| File | What |
|---|---|
| `lines.csv` | Every line: `id` (= clip name `<hero>_<category>_<take>`), hero, category, take, Turkish, English, direction, Azure style. Take 1 of the seven in-match events is the caption already in `strings.csv`. |
| `voices.json` | Azure voice per hero and language, SSML rate/pitch per hero, extra rate/pitch per category. |
| `generate.py` | Calls the Azure Speech REST API and writes `out/raw/<lang>/<id>.wav` (48 kHz mono). Standard library only. |
| `process.py` | ffmpeg mastering: clean (-16 LUFS) to `Assets/Otuken/Resources/Audio/Voice/<lang>/<id>.ogg`, vintage (-18 LUFS, band-limited, hiss) to `.../Voice/<lang>/vintage/<id>.ogg`. |

`out/` (raw renders and the monthly character ledger) is git-ignored. Archive the raw WAVs and a snapshot of the
Azure terms on the day you render: if a voice is ever withdrawn, the files and the terms version are your proof.

## 1. Set the key yourself

Create a Speech resource in the Azure portal (free F0 tier: 0.5 million characters a month) and copy a key and
the region. Put them in environment variables in your own shell; never commit them or paste them into a file here.

PowerShell (this session only):

```powershell
$env:AZURE_SPEECH_KEY = "<your key>"
$env:AZURE_SPEECH_REGION = "westeurope"
```

Git Bash: `export AZURE_SPEECH_KEY=...` and `export AZURE_SPEECH_REGION=westeurope`.

## 2. Dry run

```
python tools/voice/generate.py --dry-run
python tools/voice/generate.py --hero alp --lang tr --dry-run
```

Prints the line count and characters per language, this month's ledger and the first SSML document, and sends
nothing. All 744 lines (both languages) are about 18,100 characters of spoken text. Azure bills the spoken text;
the markup count is printed as an upper bound.

## 3. Generate

```
python tools/voice/generate.py --hero alp --lang tr          # shows the cost, sends nothing
python tools/voice/generate.py --hero alp --lang tr --yes    # sends
python tools/voice/generate.py --yes                         # everything not rendered yet
```

Existing files are skipped, so delete a WAV to re-take it. Requests are spaced 3.2 s apart (F0 allows 20 a
minute), and a run that would take the month past `--budget` (default 450,000) is refused.

## 4. Master

```
python tools/voice/process.py                 # both masters for every new raw file
python tools/voice/process.py --hero alp --force --dry   # re-master Alp, vintage without the 18 ms slap
```

Needs `ffmpeg` on PATH. The game picks a random take of the event in the current language from
`Resources/Audio/Voice/<lang>/` (the vintage master when `AudioService.VintageVoice` is on) and shows the matching
caption; with no file it keeps the caption and the effect sounds. The categories `select`, `multikill`,
`lowhealth`, `objective` and `thanks` are scripted and rendered but not yet triggered in game.

## Disclosure (required)

- **Steam**: in the Content Survey, declare pre-generated AI content: "Hero voice lines are synthetic voices
  generated with Microsoft Azure text-to-speech from original scripts written for this game."
- **EU AI Act art. 50** (from 2 August 2026): tell players the voices are synthetic in an appropriate way at first
  exposure, not only in the end credits, for example on the first-run or audio settings screen and in the credits.
- Microsoft's text-to-speech code of conduct also expects synthetic voices to be disclosed.
- The `ai_used` / `ai_disclosure_text` columns of `docs/licences/audio.csv` are the source for all three.
