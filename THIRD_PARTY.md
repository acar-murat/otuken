# Third-party licence register

Everything in this repository is our own work unless listed here. Rules (docs/SPEC.md 1.5, 16.5, 17.6):

- No Unreal Engine source code or engine files are committed. The engine is installed separately and used
  under the Unreal Engine EULA (5% royalty above USD 1M lifetime gross per product; read the current EULA
  before a release).
- No Fab, Megascans, Quixel, Mixamo or other non-redistributable raw assets. They live in a private
  repository checked out into the git-ignored `Content/Private/`; cooked builds may contain them.
- Only CC0, CC BY and OFL assets may be committed, each with a row below (asset, author, licence, source, files).

| Asset | Author | Licence | Source | Files |
|---|---|---|---|---|
| (none yet) | | | | |

## Project artwork

The Ötüken logo (rounded-square wolf, crescent and star) is the project's own artwork, not a third-party
asset. Its origin (who made it and how) is still to be documented, an open item in docs/SPEC.md. Files made
from it: `Resources/Branding/`, `Build/Windows/Application.ico`, `Content/Splash/`, `Build/Android/res/`,
`Build/IOS/Resources/Graphics/` (regenerate with `tools/make-branding.py`).

## Engine plugins used (part of the engine install, not in this repo)

| Plugin | Licence |
|---|---|
| Enhanced Input | Unreal Engine EULA |
