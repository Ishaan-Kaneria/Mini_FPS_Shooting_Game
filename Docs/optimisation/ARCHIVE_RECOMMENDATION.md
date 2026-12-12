# Unused asset packs: archive recommendation (M1.25)

Status: **recommendation only; nothing moved or deleted** (his rule, 2026-12-06: leave the 2.3 GB in place for now).
Sources: `FPSKitAssetAudit` (Logs/AssetAudit: shipped / generator-only / unused per file), `FPSKitBatch.AuditAssetCost`,
a search of `Assets/Scripts` and `Tools` for each pack's folder name, `LICENSES.md`, `.gitignore`.

None of these packs is tracked in this git repository (Asset Store packs are git-ignored here; the web build pulls packs
from the private `Mini_FPS_Packs` repository). So "archive" means moving the folder out of `Assets/`, not a git change.

## Per pack

| Pack | Unused MB | In a build | Generator / tool references | Licence | Recommendation |
|---|---|---|---|---|---|
| Rowlan (terrain stamps) | 1,314 | no | `Tools/town/make_backdrop.py` reads `Rowlan/Terrain/Stamps/Examples/Heightmaps` (the town's horizon mountains) | Asset Store EULA; not in LICENSES.md | **Archive, keep the 2-5 heightmaps the backdrop script reads** (copy them to `Tools/town/stamps/` first, re-point the script). |
| AllSkyFree (skies) | 318 | no | none | Asset Store EULA; not listed | **Archive.** |
| Adventure_Character | 192 of 761 | yes (568 MB shipped: the civilians) | `FPSKitTownAssets.cs` lines 634-644 (civilian prefabs, its texture folder) | Asset Store EULA; not listed | **Keep the folder**; archive only its 10 unused files (192 MB: demo scenes, unused textures). Add to LICENSES.md. |
| SportCar | 112 of 192 | 8 MB | `FPSKitTownAssets.cs` line 627 (`Car_Sport`), 70 MB generator-only | readme: royalty free for games (LICENSES.md line 12) | Keep; archive its demo scene and unused files. |
| EmbersStorm Mediterranean Ruins kit | 90 | no | `FPSKitTownAssets.cs` line 973 (a kit path; the generator falls back if missing) | Asset Store EULA; not listed | **Archive** after confirming the town builder's fallback leaves the town unchanged (one town build, diffed by `AuditRealism`). |
| Screenshots | 55 | no | `FPSKitRealismAudit.cs` mentions the folder in a comment only | own | **Archive** (or move to `Build/`). |
| EEJANAI_Team (fighter animations) | 57 of 79 | 1 MB | `FPSKitRiggedSoldier.cs` line 876 loads clips by path at build time (20 MB generator-only) | Asset Store EULA; not listed | Keep the `FreeFighterAnimations/Animations` clips it loads; archive the rest. Its 3 error-shader materials go with it. |
| AnimationStaging | 16 | no | `FPSKitFirstPersonClips.cs` samples the pack's arms rig from `AnimationStaging/LowPolyShooterPack` | Low Poly Shooter Pack licence; check | **Keep** (the first-person clip baker needs it), or archive only after the clips are baked and the baker is retired. |
| LowPolySoldiers_demo | 6 | no | none | Asset Store EULA | **Archive.** |
| Survivalist (unused part) | 6 | 184 MB shipped | soldier rig builders | Asset Store EULA | Keep; its 30 error-shader materials are among the unused files (archive those 30 only). |

Archiving the rows marked "Archive" frees about **1.8 GB** of `Assets/` (import time, disk, Library size) and changes
nothing a player gets: none of them is in a build.

## Safe procedure (when he says so)

1. **Before:** run `FPSKitBatch.AuditAssetCost` and keep `Build/AssetCost/` as the "before" record; note
   `git status` (none of these folders is tracked, so git shows nothing either way).
2. **Move, never delete:** with Unity closed, move each folder **with its `.meta` file** to
   `~/Mini_FPS_Archive/<date>/Assets/<Pack>` (outside the project). Keeping the `.meta` keeps every GUID, so a restore
   reconnects every reference exactly.
3. **After:** open Unity (reimport), then run the checks that touch generators reading those folders:
   `VerifyLevels`, `VerifyRosters`, a town build of the desert in a scratch copy plus `AuditRealism`, the first-person clip
   check; and `AuditAssetCost` again: the build estimate must be unchanged (same textures, meshes, sizes).
4. **Restore:** with Unity closed, move the folder and its `.meta` back into `Assets/`, open Unity. GUIDs are unchanged,
   so nothing needs relinking. A restore list is written beside the archive (`RESTORE.txt`: pack, original path, date,
   file count, total bytes, and a hash of the file list to confirm the restore is complete).
5. Record the move in `Docs/DECISIONS.md`; packs still needed later are re-downloaded from the Asset Store or restored
   from the archive.

## Licences to add to LICENSES.md now (whatever is decided)

Adventure_Character, Rowlan, AllSkyFree, EmbersStorm, EEJANAI_Team, LowPolySoldiers_demo and the Low Poly Shooter Pack
are not listed in `LICENSES.md`. The ones that ship (Adventure_Character) must be listed before any release.
