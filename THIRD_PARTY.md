# Third-party code and asset licences

One row per third-party item in the game. Add a row **before** an asset is imported, keep a dated copy
of its licence terms, and check the caps every release. Items marked "planned" are not in the game yet.

| Item | Where | Licence (SPDX) | Version / date checked | Credit needed | Caps and catches |
|---|---|---|---|---|---|
| URP Volumetric Fog (Cristian Qiu) | `Packages/manifest.json` (git package) | MIT | commit 354ebc5, 2026-12-17 | Licence notice in builds | None. No published phone timings, so it runs on the High preset only. |
| unity-mesh-fracture (Sinan Ata / Leap of Legends) | `Assets/Otuken/ThirdParty/MeshFracture/` | MIT | commit dd04f3d, 2026-12-17 | Licence notice (LICENSE.txt kept) | None. Ötüken change: `FloorY` field. |
| UnityURP-MobileDrawMeshInstancedIndirectExample (ColinLeung-NiloCat) | `Assets/Otuken/Resources/DenseGrass/`, `Scripts/DenseGrass.cs` | MIT | master, 2026-12-17 | Licence notice | Grass-bending pass not ported (it predates Render Graph). Needs compute shaders; the old grass stays as fallback. |
| Universal Render Pipeline (Unity) | `Packages/manifest.json` | Unity Companion License | 17.3.0 | No | Unity engine terms. |
| Megascans via Fab (planned) | — | Fab Standard Licence | free since Nov 2026 | No | No standalone redistribution of the raw files. |
| Poly Haven / ambientCG (planned) | — | CC0-1.0 | — | No | None. |
| MetaHuman (planned) | — | Epic MetaHuman licence | check the 10 Dec 2026 EULA by hand | Check | Ship as baked meshes/blendshapes only, no RigLogic. Revenue terms per Epic. |
| Mixamo animations (planned) | — | Adobe Mixamo terms | — | No | Must be compiled into the game, never shipped as loose FBX/GLB files. |
| Meshy free plan output (planned) | — | CC-BY-4.0 | terms of 2026-12-04 | **Yes: credit Meshy** | Record the plan per asset; regenerate on a paid plan if exclusivity matters. |
| TRELLIS / TRELLIS.2 output (planned) | — | MIT (model) | — | No | Needs a 24 GB GPU to run locally. |
| Hunyuan3D (avoid) | — | Tencent Hunyuan Community | — | — | Licence excludes the EU, UK and South Korea; 1M monthly-user cap. Use TRELLIS instead. |

Full research behind these choices: `maister/reports/Free realistic asset tool alternatives.md` and
`maister/reports/Free realism catch fixes.md` (outside this repo).
