# The Kesar scene

The permanent scene the game is built on: `Assets/FPSKit_Generated/Kesar/` holds the main scene (`Kesar`: player, sun, haze, managers,
edge of the area, horizon) and nine streamed tile scenes (`Kesar_T_xxx_yyy`, 256 m each). All of it is generated from the frozen map and
git-ignored. **Nothing is edited by hand in these scenes**; changes are data (below).

## Open it in the editor

1. `Tools/kesar-fetch.sh` (once after each rebuild): brings the scene from the Studio. Starts nothing.
2. Open the project in Unity. The first import of the new files takes a while.
3. Menu **FPSKit > Kesar > Open Kesar (all nine tiles)**.
4. Press Play. Kesar starts at the family home while it is the open scene; elsewhere Play starts the dashboard, as before.

## Play the Linux build

`Build/Kesar/Linux/Play_Kesar.sh`. It has its own HOME beside the build, so the real save, settings and coins are never touched.
Pictures go to `Build/Kesar/Linux/home/kesar/pictures`.

| Keys | Does |
|---|---|
| W A S D | walk (double tap W: keep walking; S stops it) |
| pointer, or arrow keys | look |
| Shift | sprint (by itself it runs forward) |
| E | open or close a door |
| Esc | pause: look speed, quit |
| 1 2 3 4 | jump to home, bazaar, stepwell plot, police station |
| H / V | haze on or off / 156, 200, 250 m |
| L | landmark outlines |
| F3 / F1 | frame rate and draw calls / help |
| P | picture, with position and the nearest placement ID beside it |

The last five rows are review tools: `kesar.review_tools` in `Assets/Resources/WorldSettings.json` switches them off.

## Change a building and keep the change

Select the building in the open scene, set type, colour or locked doors in the Inspector, press **Save this change**. It is written to
`WorldPlan/kesar_changes.json` under the placement's permanent ID and applied on every rebuild. Only types that fit the plot are offered.

## Rebuild

`Tools/kesar-rebuild.sh` (add `--build` for the player too): one command, on the Studio, then fetches the result. Terrain, streets,
placements and trees are only redone when their inputs changed.

## Code

Builder `FPSKitKesar.cs` (tiles), `FPSKitKesarMain.cs` (main scene, menu, inspector, build), `FPSKitKesarDesigns.cs` (one asset per building
type: swapping a stand-in for a finished building changes that asset, never a scene). Checks: `FPSKitBatch.VerifyKesarData`,
`VerifyKesarWalk`, `VerifyFp1StandIns`; pictures from the real player: `Tools/Cloud/remote/kesar-tour.sh`.

## The 22 finished buildings (2026-12-16 / 17)

All 825 buildings use his 22 approved designs (copies; the sources are read-only). Builder `FPSKitKesarNew.cs`, colours `KesarPaint.cs`, doors and
storage that move `KesarLeaves.cs`, shader `KesarBuilding.shader`, settings `kesar_new` in `Assets/Resources/WorldSettings.json`.

- **Versions by distance:** full (rooms, goods, working doors) > whole outside > near > simple > joined 64 m block of at most 160 triangles a
  building. Rooms and doors load only near the player, for every building type. Medium and High fade for 0.5 s; Low does not.
- **Openings:** when a room is put away its windows and shopfront keep a dim average of that room's colour, not black.
- **Colours:** wall, band and roof come from the permanent placement id. 822 painted copies, 744 sets, no two buildings within 16 m share a wall
  colour. Police station, Patel Kirana and the family home keep their approved colours.
- **Adjusted in collision only:** gateways at least 0.9 m wide, and walls leaning up to 0.2 m over the plot line are held to it.
- **Back to the old scene:** `Tools/kesar-restore.sh` (add `--studio`). Backup `Build/backups/kesar-before-22`, checksums verified 2026-12-17; the
  restore itself has not been run. Old builder: commit `f42a0f39`.

Checks on the real scene, Studio job 20261217-052649-check: data 11/11, walk 10/10 (800 open buildings walked into, 25 closed shops and 49 lock-up
leaves stay shut, 34,907 doors, placements identical, save untouched).

**Measured** (1600 x 900, Linux player on the Studio, software graphics: counts are upper bounds, frame times mean nothing). Draw calls / thousand
triangles / MB, before > after:

| View | Low | Medium | High |
|---|---|---|---|
| Family home street | 82/127/984 > 56/123/1222 | 141/205/1075 > 277/363/1348 | 260/402/1115 > 826/909/1413 |
| Bazaar | 79/189/1021 > 110/221/1276 | 195/293/1107 > 390/564/1397 | 461/671/1172 > 945/1412/1468 |
| Police station | 64/177/1037 > 84/210/1298 | 92/193/1122 > 237/361/1409 | 169/389/1187 > 505/798/1475 |
| Long street | 53/143/1038 > 64/152/1299 | 136/192/1127 > 218/327/1411 | 212/368/1190 > 474/815/1477 |
| Shop stairs | 86/188/1057 > 105/214/1307 | 199/316/1126 > 358/539/1418 | 353/679/1209 > 789/1302/1486 |
| Budget, whole frame | 150/150/1200 | 500/600/2500 | 1500/1500/4000 |

- Medium and High fit. The buildings' share in the bazaar is about 361k on Medium and 1,007k on High; he raised that share to **365k and
  1,010k** on 2026-12-17 (it was 300k and 600k). The whole-frame budgets are unchanged; the share now leaves almost no room.
- **Low is over** on triangles (221k of 150k) and memory (1.31 of 1.2 GB). It was over on triangles before (189k). Without any building the same
  views draw 140k to 194k, so ground, roads and props must be cut first. Low's gates also thin out to two bars at 14 m.

**His own readings**, Unity **editor**, High, old scene, 2026-12-16 (F3). Editor figures, not comparable with a build:

| Time | fps | worst frame | draws | triangles | memory |
|---|---|---|---|---|---|
| 12:04:33 | 71 | 27 ms | 171 | 355k | 2243 MB |
| 12:04:39 | 73 | 15 ms | 259 | 406k | 2243 MB |
| 12:05:40 | 67 | 16 ms | 453 | 531k | 2247 MB |
| 12:05:46 | 71 | 15 ms | 315 | 432k | 2249 MB |
| 12:08:57 | 77 | 22 ms | 90 | 198k | 2279 MB |

Picture sheets (not in git): `Build/Kesar22/`. Growing the area: `KESAR_EXPANSION.md` (proposal only).
