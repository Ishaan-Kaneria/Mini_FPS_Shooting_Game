# Proposal: isolated PC walkthrough neighbourhood (Kesar buildings)

Status: **proposal only. Nothing below is built.** Implementing it needs Ishaan's approval, and so does every
project-wide change it mentions. Written 2026-12-08 by the lead building session, coordinated with the building-set session.

## 1. Purpose

A temporary PC build in which Ishaan walks through the approved Kesar buildings at full scale before any of them enters
the game. It is the real proof of what the plan checks can only predict:

- Collision is physically sealed: walls, fences, parapets, closed doors and gates, and no gaps at joins.
- Doorways, stairs, landings and the indoor-to-outdoor transitions work for the player (capsule 0.3 m, step 0.35 m).
- The **Resident** NavMesh agent (prototype, radius 0.3) reaches every space through real openings. The project's
  Humanoid agent (0.5 m) stays as it is, for comparison.
- Barriers behave as reported: what a single or a double jump can clear, and what can be climbed.
- Several people share entrances, stairs and gathering spots (co-op and residents at once).
- The buildings read at eye level: proportions, sightlines, how rooms connect.

It is not a production integration. Nothing goes into the desert, Kesar or any shipped scene. No textures, no AI
enhancement, no optimisation pass: the buildings stay the flat-colour low-poly review models.

## 2. Isolation: what it touches and what it never touches

| Touches (all new, all removable) | Never touches |
|---|---|
| `Assets/Scripts/Editor/FPSKitWalkthrough.cs`: the editor builder, in `#if UNITY_EDITOR` like every editor tool | Existing scenes, prefabs, materials, generated arenas, `Menu.unity` |
| `Assets/FPSKit_Generated/Walkthrough/`: git-ignored output (scenes, imported FBX, materials, NavMesh data), regenerable, like `NetTest/` | The tracked Build Settings (`FPSKitSceneRegistry` rule: the scenes are passed to the build directly) |
| `Tools/blender/export_unity.py`: Blender-to-FBX export plus collider, anchor and route JSON, written into the git-ignored folder | `ProjectSettings/NavMeshAreas.asset` and every other project setting (section 5) |
| `Build/Walkthrough/`: the player build | `companyName`, `productName`, quality tiers, saves, the wallet, `SaveMigration` |
| Possibly one small runtime script for doors (section 6, decision C) | The M1.5 multiplayer work, its net test scenes and its Studio jobs |

To remove the whole walkthrough: delete the builder file, `Assets/FPSKit_Generated/Walkthrough/`, the export script and
`Build/Walkthrough/`. Nothing else changes.

## 3. The neighbourhood

The neighbourhood is a flat 128 x 96 m site with one east-west street:

- A 6 m carriageway between 1.5 m footpaths (9 m in all), with 0.15 m kerbs.
- Plots on both sides, each placed from its layout's `plot` rect and `frontage`.
- Party-wall types (D Shop-House) placed side by side in a row.

```
 north   +---------+-------+------------------+-----------+
         |  A      |  B    |  F Pol Khadki    |  G Mill   |   plots open to the street; gates open inward
         | Bungalow| 2-bed |  16 x 20         |  Chawl    |
         | 15 x 24 |12 x 18|                  | 26 x 32.5 |
         +---------+-------+------------------+-----------+
  ====== footpath 1.5 ===================================================
  ====== street 6.0 (walkthrough start: the player spawns here) ==========
  ====== footpath 1.5 ===================================================
         +--+--+--+--------------+--------------------+
         |D |D |D | E Arcade     |  C Row Houses      |   D: a row of three shop-houses on party walls
         |6 |6 |6 | 20 x 16      |  24 x 18.5         |
 south   +--+--+--+--------------+--------------------+
```

- **Phase W1:** the bungalow (A) alone on its plot, with empty plots marked on the ground.
- Later types join only after their own checkpoint 2 and Ishaan's approval for each one. Next in line are D then B
  (building-set session).
- Each plot is its own root object with its own colliders and anchors, so a building can be swapped for its next
  version without touching the others.

## 4. Pipeline (one source per building)

1. `layout.json` remains the only source. `house_layout.py` (or the set's `building_layout.py`) derives the colliders
   from it, the same boxes the plan checks probe (`colliders()`: 398 boxes and 4 stair ramps for the bungalow v2).
2. **Export** (Blender, under the shared lock, Workbench-free, seconds):
   - One FBX per building, in metres, Y-up, transforms applied.
   - Static geometry merged per material.
   - Door and gate leaves kept as separate objects with their hinge empties as pivots.
   - Alongside the FBX: a `colliders.json`, plus `anchors.json` and `routes.json` (from `PLANS/routes.json`).
   - No mesh colliders: collision is the plan's own box list, so what was checked is what ships.
3. **Builder** (`FPSKitWalkthrough.Build`, editor):
   - Makes the ground, street, kerbs and plots.
   - Places each building root and adds `BoxCollider`s from the JSON.
   - Sets the doors (section 6).
   - Puts route ribbons and anchor markers on a toggleable debug layer.
   - Adds the player (section 7) and the resident agents.
   - Bakes navigation (section 5) and saves the scene into the git-ignored folder.
4. **Build:** a Linux x86-64 player (`Build/Walkthrough/KesarWalkthrough.x86_64`) made the way `FPSKitNetTest.Build`
   does it, with the scenes passed directly. A Windows player is optional (decision F).

## 5. The Resident agent without changing project settings

Unity can register an extra agent type at run time with `NavMesh.CreateSettings()` and bake for it with
`NavMeshBuilder.BuildNavMeshData`. Nothing is written to `NavMeshAreas.asset`. The walkthrough player does this at
start-up, which takes seconds for a site this size:

| Setting | Resident (prototype) | Humanoid (unchanged) |
|---|---|---|
| Radius | 0.3 | 0.5 |
| Height | 2.0 | 2.0 |
| Max slope | 45 degrees | 45 degrees |
| Step height | 0.35 (the player's step: residents go where a player walks, never onto beds or benches) | 0.75 |
| Voxel size | 0.05 (radius / 6, enough to resolve 0.9 m doors) | default |

Both meshes are baked from the same box colliders. The walkthrough report gives the Humanoid result next to the
Resident one, and the plan model predicts it:

| Agent | Spaces reached | Openings passed |
|---|---|---|
| Resident | 42 of 42 | 52 of 52 |
| Humanoid | 11 of 42 | 13 of 52 |

Adopting Resident project-wide is a separate decision, made after these results. It means adding the type to
`NavMeshAreas.asset` and moving civilians and residents onto it. Enemies stay on Humanoid, so as things stand
**enemies could not path into houses with 1 m doors**. That consequence is part of the decision. A first check in W1
confirms that agents created at run time behave like agent types from the settings; if they do not, the result goes to
Ishaan before anything else is tried.

## 6. Doors in the walkthrough

- Leaves open in daily use stand at their `open_deg` with a thin collider (the leaf), exactly as the plan checks assume.
- A `normally_shut` leaf (the main door's 0.3 m) is shut with a collider and a `NavMeshObstacle`.
- Gates are shut, except the wicket gate.
- **Decision C** is whether doors stay fixed (open or bolted) or open and shut on Interact (E / D-pad up). Opening and
  shutting would need a small new runtime component (a hinge with a carving `NavMeshObstacle` while shut, the pattern
  `Door.cs` already uses for bolted doors). Fixed doors need no runtime code.

## 7. Player and people

- **Player:** the game's own controller and body, built the way the arenas build it. `FPSKitSceneBuilder.BuildPlayer` is
  private today. Using it needs a one-word access change in a shared builder (decision B). The alternative is a plain
  capsule with `PlayerMotor` only, set up from the same numbers.
- **Residents:** four agents on the Resident type walk the anchor schedule: elder, younger sibling, cooking, washing, the
  court and the gatherings. They use the existing civilian body with no shooting reactions.
- **Co-op load (optional, W3):** up to 8 scripted capsules pass through the wicket gate, main door and stair together,
  and the test records any jam over 2 s. It is single-process, with no networking and nothing of M1.5's.

## 8. Automatic checks (each fails if its rule is broken)

1. **Seal:** player-capsule sweeps along every edge probe the plan check uses, below each barrier's real top. Nothing
   may pass. Closed doors and gates are included.
2. **Routes:** the player capsule is driven along `routes.json` (street to roof, porch to back door), and the agents
   path the same routes. Both must arrive, with no stall over 1 s.
3. **Reach:** `CalculatePath` gives `PathComplete` from the street to every space centre and to every anchor, for
   Resident. Humanoid is reported but not gated.
4. **Doorways and transitions:** agents cross each of the 52 openings both ways, including the plinth steps, the back
   steps, the court and the terraces.
5. **Stairs:** both flights and the roof, both ways, for the player and for agents. Headroom is the plan's 2.57 m minimum.
6. **Jumps:** a scripted single and double jump at each barrier in the jump table. Each result must match the table:
   clears or does not, and standable top or not.
7. **Budget:** triangles, draw calls, colliders and frame time on the laptop (Low tier, graphics run, mains power), as
   a record only.

## 9. Where it runs, and what it costs

- **Laptop:** Blender export, under the lock, seconds. Graphics runs, screenshots and Ishaan's walk.
- **Heavy headless Unity work** (compile, import, bake, the checks, the player build) belongs on the Lightning Studio
  by the project rules. That needs approval for cloud jobs, which have not been approved yet. It is queued after any
  M1.5 job and never alongside one.
- Build and run times are not measured yet. The first round reports them.

## 10. Phases

| Phase | Content | Approval |
|---|---|---|
| W1 | Export script and builder; the bungalow alone; run-time Resident agent; fixed doors; checks 1-5 and 7; Linux player | Needed: Unity walkthrough implementation, plus Studio use |
| W2 | Jump checks; door interaction if chosen; residents walking the schedule | Needed |
| W3 | D and B join (then other types), co-op load test | Needed for each building |
| After | Adopting the Resident type project-wide; production integration of any building | Separate decisions |

## 11. Decisions for Ishaan

- **A. Resident agent.** Prototype it at run time (`NavMesh.CreateSettings`, no settings file touched). Recommended.
  The alternative is adding it to `NavMeshAreas.asset` now.
- **B. Player.** Use the game's player by making `BuildPlayer` internal (a one-word change in a shared builder).
  Recommended. The alternative is a plain capsule with `PlayerMotor`.
- **C. Doors.** Fixed in W1, interaction in W2. Recommended.
- **D. Buildings.** The bungalow v2 now; D and B when approved.
- **E. Compute.** Run the heavy steps on the Studio once cloud jobs are approved, never during an M1.5 job.
- **F. Platform.** Linux player only (Ishaan's laptop). Recommended. A Windows player can be added.
