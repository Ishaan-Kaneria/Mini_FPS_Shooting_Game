# G4 report: world collision, navigation and basic vegetation (2026-12-14)

Authorised by his 2026-12-14 brief, item 8. Built by `FPSKitWorldGenG4` (`FPSKitBatch.VerifyWorldGenG4`) on the Studio, on top of
the G3b scene (the 3 x 3 tiles of the Kesar neighbourhood, 768 m). Nothing was launched as a graphical player.

**Result: 10 passed, 0 failed, 2 pending (graphics)**, job 20261214-145548-check, against the real G3b buildings (825
copies with live prefabs; the G4-PRE guard refuses the run otherwise).

## Correction: earlier "passes" were invalid

From job 20261214-091353 to 103202, G4 baked against a G3b scene whose 1,042 building copies had missing prefabs. The D
pilot re-prepared every world building asset by deleting the folder, which gave each prefab a new GUID. The navmesh
then covered whole tiles (11 sources a tile), and the 9/9 of job 103202 meant nothing. Fixed in 70e04e49:

- prefabs are now overwritten in place, so they keep their GUIDs;
- the pilot reuses G3b's prepared asset;
- G4-PRE refuses missing prefabs or copies without colliders;
- G4-02 requires real sources (100 or more a tile; the real tiles have 391 to 4,539).

## Collision

- 44,768 colliders over 9 tiles: 26,692 boxes, 18,076 non-convex static mesh colliders, none without a mesh.
- Every tile has its ground, street and plinth colliders.
- Collision prebake is on (`bakeCollisionMeshes`). The D pilot measured it as neutral in build time and size, with
  7 MB less memory. CPU mesh copies are kept.

## Navigation

- **One navmesh per streaming tile**, baked from the physics colliders inside the tile's bounds. Decorative layers are
  left out, and so are 23,210 door, gate and shutter leaves (a closed door must not carve the floor). The runtime
  holder is `WorldTileNavMesh`.
- **Bakes:** 3 to 7 s a tile, 6,554 to 67,290 triangles, 6.5 to 7.0 ha each.
- **Agent radius 0.3 m (approved 2026-12-14; NPC bodies and spacing use the same number, `WorldSettings.json`).** Agent type 0 (Humanoid) is 0.5 m, which cannot pass the narrow
  galis and gates. Height 2 m, step 0.75 m, slope 45 degrees.
- **Seams:**
  - 3,019 seam links (1 m runs, 2,875 m of seam joined at ground level);
  - plus 68 route links, one for each walking-graph link that crosses a seam.
  - Links are narrow on purpose: Unity's path finder crosses a wide link from one end of its width to the other, a
    3 m zigzag that showed up as two false detours.
- **G4-03:** all 68 seam-crossing walking-graph links have a complete path within 2.2 x their length.
- **G4-04:**
  - 1,197 of 1,197 entrances are reached from 0.8 m outside to 1 m inside, under 8 m.
  - Finding (data, not navigation): 5 "entrances" are nominal, the E2 of each Mill Chawl (G.chawl-three) copy.
  - Why they exist: the frozen M4 rule makes an entrance where each layout route first reaches the front line. The
    chawl's east-gallery route starts inside the building, so the rule placed an entrance at x = 4.75 m, where the
    front is a column line too narrow to walk through.
  - They are reached through the gate within 20 m. The check lists them and does not fail them; the flag comes from
    the contract data.
  - **His decision 2026-12-14:** they stay, with their ids. They are now marked "reached through the gate" in
    `WorldPlan/contracts/g3b_contracts.json` (`nominal_entrances`), and G4-04 reads that mark. The rerun is FP1.0.
- **G4-05:**
  - All 3,365 walking-graph nodes in the tiles lie on the navmesh, and all 3,480 links are walkable within 2.2 x their
    length.
  - The navmesh joins all 3,360 nodes that the graph joins inside the tiles. The other 5 join only through the rest of
    Kesar, which is not built yet.
  - Connectivity is tested link by link, because one long path across 768 m hits the path search's node limit.
- **G4-08:** at all 3,305 street surface pieces the street, not the terrain, is the top surface. 3,302 of them are on the
  navmesh within 0.6 m; the check allows 2 %. The 3 off are:
  - road `RD-000048:S01`;
  - two gali passage ends near (-4146, 1012) and (-4192, 1045).

  They are small and are recorded for FP1.

## Vegetation

- 483 trees on a 7 m grid. Their ids are the grid cell (`VEG-gi_gj`), stable while the layout is, and the plan
  regenerates identically (hash 0e8d3397a923deb2).
- They keep clear of:
  - roads and footways (1.5 m);
  - plots (canopy 2.2 m);
  - entrances (4 m);
  - walking routes (half width + 0.8 m);
  - water and ghats.

  Every tree stands on the ground.
- Drawing: one shared 54-triangle mesh with two instanced URP Lit materials, drawn by `VegetationField`
  (`RenderMeshInstanced`) and culled by distance. Trunks use one merged collider a tile.

## Stable ids

G4-09: all 1,042 building copies and signs keep their placement ids; no slot was added, moved or renamed.

## Pending (graphics) and risks

- Two checks need a GPU: the look of vegetation and the navmesh overlay. Neither runs on his laptop or phone without his
  approval.
- The 0.3 m pedestrian radius is approved. Anything bigger than that, and vehicles, need their own agent types later.
- Runtime streaming of the per-tile navmeshes (adding and removing `NavMeshData` with the tiles) is written
  (`WorldTileNavMesh`) but has not been exercised in a streamed player. That belongs to FP1.

## Stop

Next is FP1, which needs his approval. The complete playable neighbourhood is not launched.
