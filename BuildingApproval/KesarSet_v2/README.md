# KesarSet_v2: the other 21 Kesar designs brought to Building 1's standard (2026-12-16)

Copies only: the approved sources (`src` in `buildings.py`) are opened, never saved. Standard and rules: `.claude/skills/kesar-building-standard/SKILL.md`.

| File | What it does |
|---|---|
| `buildings.py` | one line per building: source, plan, its own wall, floor-band, roof, cloth, tank, tile and room colours |
| `common.py` | how a surface is named (`C_` colour, `T_` tiling picture x colour, `A_` picture sheet, `Set_Glass`, `Decal_`), the 44 surfaces |
| `surfaces.py`, `library.py` | make `Surfaces/` (from Codex's pictures) and `Library/Objects.blend` (Building 1's objects and doors) |
| `enhance.py -- <id>` | the upgrade: goods, better objects, doors, surfaces by room, stairs, faults (doors into walls, floating things), rust, cracks and damp |
| `pack.py -- <id>` | hidden faces out, flat faces merged, joined per storey, two distance versions, FBX and facts for Unity |
| `preview.py`, `look.sh`, `sheet.py` | pictures without a graphics card |
| `run.sh enhance\|pack <id>...` | one building at a time, waits while the laptop is hot; logs in `Out/<id>/` |

Then `Tools/Cloud` runs `FPSKit.EditorTools.StreetSetScene.BuildAndCheck` (models copied to `Assets/FPSKit_Generated/StreetSet/Source` first).
Play: Unity menu **Tools > Patel > Play the street of 22 buildings**. N / B: next / previous building.
Numbers per building: `Out/<id>/<id>.json` (`report`) and `Build/StreetSet/buildings.txt`.

**Result 2026-12-16** (Studio job 20261216-131409-check): Building 1 23/23, street of 22 buildings 233/233. Extra rules added after the first full run: showers fixed to a wall, clothes lines out of walkways, bathroom doors out of passages (`enhance.py`). `to_unity.sh` copies models in, `studio.sh new|all` keeps generated files the same on laptop and Studio.
