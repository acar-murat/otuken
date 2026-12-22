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
| Boulder 01 (prop key `Rock`) | Rico Cilliers | CC0 1.0 | https://polyhaven.com/a/boulder_01 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/boulder_01/` |
| Rock 09 (prop key `Balbal`) | Jenelle van Heerden | CC0 1.0 | https://polyhaven.com/a/rock_09 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/rock_09/` |
| Stone 01 (prop key `Stele`) | Dario Barresi, Rico Cilliers | CC0 1.0 | https://polyhaven.com/a/stone_01 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/stone_01/` |
| Island Tree 02 (prop key `Birch`) | Rob Tuytel, Rico Cilliers | CC0 1.0 | https://polyhaven.com/a/island_tree_02 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/island_tree_02/` |
| Searsia Lucida (prop key `Larch`) | James Ray Cock, Jenelle van Heerden | CC0 1.0 | https://polyhaven.com/a/searsia_lucida (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/searsia_lucida/` |
| Shrub 02 (prop key `Bush`) | Rico Cilliers | CC0 1.0 | https://polyhaven.com/a/shrub_02 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/shrub_02/` |
| Grass Medium 01 (prop key `Grass`) | Rob Tuytel, Rico Cilliers | CC0 1.0 | https://polyhaven.com/a/grass_medium_01 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/grass_medium_01/` |
| Wooden Crate 02 (prop key `Crates`) | James Ray Cock, Jurita Burger | CC0 1.0 | https://polyhaven.com/a/wooden_crate_02 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/wooden_crate_02/` |
| Stone Fire Pit (prop key `Forge`) | Sebastian Platen | CC0 1.0 | https://polyhaven.com/a/stone_fire_pit (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/stone_fire_pit/` |
| Dead Tree Trunk (prop key `Stump`) | Rob Tuytel | CC0 1.0 | https://polyhaven.com/a/dead_tree_trunk (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/dead_tree_trunk/` |
| Wooden Lantern 01 (prop key `Torch`) | James Ray Cock | CC0 1.0 | https://polyhaven.com/a/wooden_lantern_01 (downloaded 2026-12-21) | `SourceAssets/Props/polyhaven/wooden_lantern_01/` |
| Rock030 (WallTall material) | ambientCG | CC0 1.0 | https://ambientcg.com/view?id=Rock030 (downloaded 2026-12-21) | `SourceAssets/Props/ambientcg/Rock030/` |
| Bricks097 (WallLow material) | ambientCG | CC0 1.0 | https://ambientcg.com/view?id=Bricks097 (downloaded 2026-12-21) | `SourceAssets/Props/ambientcg/Bricks097/` |

## Project artwork

The phone touch-button icons (fire, alt fire, jump, crouch, reload, skills, ultimate, scoreboard, pause,
camera) and the notched-corner / felt-stitch button trim are our own vector drawings, made in code
(`Source/OtukenUI/Private/OtukenUIModel.cpp` `TouchIcon`, `OtukenScreen.cpp`), released as CC0 1.0.

The Ötüken logo (rounded-square wolf, crescent and star) is the project's own artwork, not a third-party
asset. Its origin (who made it and how) is still to be documented, an open item in docs/SPEC.md. Files made
from it: `Resources/Branding/`, `Build/Windows/Application.ico`, `Content/Splash/`, `Build/Android/res/`,
`Build/IOS/Resources/Graphics/` (regenerate with `tools/make-branding.py`).

## Engine plugins used (part of the engine install, not in this repo)

| Plugin | Licence |
|---|---|
| Enhanced Input | Unreal Engine EULA |
