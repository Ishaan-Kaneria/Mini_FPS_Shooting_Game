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
