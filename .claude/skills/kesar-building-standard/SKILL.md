---
name: kesar-building-standard
description: Build, upgrade, optimise or review a Kesar building to the approved Building 1 standard (Patel Kirana, approved 2026-12-16) - objects, surfaces, weathering, doors, storage, triangle and draw budgets, distance versions and checks. Use when improving one of the 22 Kesar designs, adding a new building, replacing weak low-poly objects, texturing walls, roofs or floor bands, placing rust, cracks or damp, packing a building for the game, or when a building shows leaking textures, doors in walls or floating objects.
---

# Kesar building standard (reference: Building 1, approved 2026-12-16)

Ishaan approved Building 1 after playing it: colours, textures, doors, mechanisms and goods. It is the reference for every
other Kesar building. Shop behaviour (pickup, basket, till) is the other skill: `kesar-shop-interactions`.

## Rules that do not bend

1. **Copies only.** The approved source blends (`BuildingApproval/KesarFinishPass_v1`, `KesarCrimeDataStation_v1`, the
   bungalow) are opened, never saved. The game world changes only after he has tested and approved.
2. **Each building stays itself**: its own layout, rooms, trade, name, goods and colours. No two neighbours alike.
3. **Weak objects take Building 1's version** of the same type; anything already better stays. Goods follow the trade
   (medicine in the pharmacy, cloth in the cloth shop). Nothing domestic goes into the police station.
4. **Texture ideas go to him first**; he sends them to Codex. Blood textures are for combat, never on a building.
5. Tools work per type or per surface rule, never per house by hand. A building's own facts live in its config entry.

## What the standard looks like

| Part | Standard |
|---|---|
| Doors | framed panel leaf on its hinge; the casing is a separate object fixed to the wall |
| Cupboards, fridges, drawers | open fully without entering a wall or another object; insides finished, never black |
| Toilets, basins, geysers | one smooth lofted shape; cistern and geyser separate, round, sharp edges only where real |
| Stairwell | one cream paint with one green dado (1.1 m) and one dark line following the flights |
| Bathrooms | 0.15 m tiles: coloured to 1.2 m, dark band to 1.35 m, cream above |
| Outside walls | seamless limewash, faint rain streaks, metre-scaled |
| Floor bands | a contrasting oxide colour per building on slab edges and balcony undersides, with rust and cracks |
| Roofs | terracotta or white limewash, mixed along a street |
| Plinth | split stone in 0.15 m courses |
| Metal | rust flakes and runs start at metal and travel down |

**Weathering:** runoff below bands, pipes and rails; flaking on metal; freckles near ground and on undersides; hairline
and stepped cracks on old plaster; rising damp at the foot of outside and bathroom walls; leaks under tanks and baths.
A decal needs 5 x 5 feelers: it may not cross an edge or lie over a part that stands proud.

## The pipeline

Building 1: `BuildingApproval/PatelKirana_01_Review/Refine/` - `refine.py`, `pack.py`, `export.py`, `tools/`
(`leaks.py` finds faces sharing a plane, `sweep.py` opens every door against everything, `shots.py` takes pictures).
Unity: `PatelShopScene.cs`, `PatelShopPack.cs`, `PatelShopCheck.cs`, `PackedParts.cs`. Play: Tools > Patel.

The set: `BuildingApproval/KesarSet_v2/`, see `README.md` there for the order, the config and the results.

Blender, from the project root, one at a time:
`flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 <blend> --python <script> -- <args>`.
Heavy Unity work goes to the Studio (`Docs/CLOUD_DEVELOPMENT.md`).

## Optimising, in this order

1. Remove faces nobody can see (flush against something); merge flat neighbours with the same surface.
2. Thin round and fussy things while the surface moves less than 4.5 mm and its picture does not slide.
3. Join what never moves, per storey, with what shows from the street apart. Doors, lids, goods keep their own objects.
4. Put surfaces in shared texture arrays, colour and shine in the mesh, so one building is a few draws.
5. Draw movable things joined while they rest; a thing in the hand is its own object again.
6. Interiors only near an entrance (28 m); two distance versions (32 m, 90 m).

Building 1 measured: 32,068 triangles / 22 draws near; 9,454 / 6 beyond 28 m; 2,850 / 2 beyond 32 m; 276 / 1 beyond 90 m.

## Traps already paid for

- Joining a cabinet loses its drawers' places: un-parent the hinge keeping its world matrix and clear its animation.
- A picture atlas bleeds at its edges: clamp the uv just inside, or give the surface a tiling picture.
- Two walls ending on the same plane flicker: end one inside the other.
- Smooth shading across a box makes dark gradients: mark edges sharp above 48 degrees.
- A check can pass on an all-white model: fail on any material without its picture, and look at pictures.

## Done means

Every door, lid and drawer opens clear; every good can be taken, put back and paid for; storage works; no shared planes; no
floating object; the routes walk; triangles and draws reported before and after; pictures looked at. Then Ishaan plays it.
