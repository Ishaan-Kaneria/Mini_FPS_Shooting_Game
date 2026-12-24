# Kesar streetlights: the whole plan (models, placement, night behaviour), 2026-12-24

Written by the keeper session after art agent 3 stopped at the usage limit. This file joins the three parts that were written
separately: the models (this folder), the placement generator and night levels (lane C, atmosphere) and the runtime (lane C stage C3,
not written). Nothing here runs Blender or Unity. No rule in the catalogue covers streetlights yet; PROTOTYPE-006 r3 lists night
lighting in the demo, so the behaviour below goes to the catalogue as a `proposed` rule once he has answered the decisions.

## 1. What exists

| Part | Where | State |
|---|---|---|
| Seven concept designs | `ConceptApproval/Streetlights_v1/` | shown, not approved |
| Measured spec of types 1-4 (6 assets) | `SPEC.md`, `MOUNTING.md`, `asset_manifest.json`, `manifest.schema.json` | written |
| Blender build script | `build_streetlights.py` | outline only: geometry helpers and LOD1/LOD2 are stubs; refuses to run without `FPSKIT_BLENDER_APPROVED=1` |
| Night levels per tier, per street class | `Assets/Resources/KesarWeather.json` `night_lights` (lane C) | written, provisional; nothing reads it yet |
| Placement generator with an id ledger | `FPSKitKesarSky.PlanLamps` / `StreetLights` (lane C, committed) | compiled; never run, so no ledger file exists yet |
| Runtime (switching, glow, light pool) | lane C stage C3 | not written |

Studio-tested: none. Playable: none. Approved by Ishaan: none.

## 2. How the lights behave (proposed, from the atmosphere audit section 8 and `night_lights`)

- **Clock:** lamps follow the one world clock (TIME-001): on at 18:30, off at 06:00 (`on_h`, `off_h`); each lamp switches a fixed
  0-8 s later than the hour, from its id, so a street lights up in a ripple rather than all at once. No lamp keeps its own clock.
- **Looks on every tier:** an emissive lens whose brightness is one shader global from the clock (no work per lamp), and from 30 m a soft
  glow card per head, which gives the light-in-dusty-air look without bloom.
- **Real light:** a small pool of `Light` objects moved to the nearest lamps a few times a second (the existing `LampSet`/`LightBudget`
  rule, shared with room lamps): Low 0, Medium 12 within 45 m, High 24 within 70 m. Low draws a cheap additive pool quad on the ground
  instead (its Forward renderer takes only 4 lights per object, and a street is one mesh per tile).
- **Shadows:** none, unless a measurement on his PC allows the 2 nearest on High.
- **Required shader work:** `KesarRoad` and `KesarGround` must take additional lights, or a real lamp lights people and walls but not
  the street under it. This adds shader variants (longer Studio builds).
- **State on the id (WORLD-007):** broken or switched off lives on the lamp's `LMP-` id. Lamps a car knocks down: later.

## 3. Where they go (proposed)

- A **generated layer with its own id ledger**, not a change to the frozen M4 map (recommended; his decision 2). On regeneration each lamp
  keeps its id if one is within 2 m; new lamps get new ids; removed ids are retired, never reused (WORLD-006).
- Never on a plot's land (WORLD-004), in a door's clear zone (2 m), on a crossing (4 m), on a kerb ramp or in a parking bay; his
  ITEM-005 home bay on Vav Road is kept clear.
- Per street class (`night_lights.classes`): arterial 9 m poles both sides every 30 m; collector 8 m alternating; street 7 m one side;
  lane and bazaar 5 m brackets on walls every 25 m; gali 3.5 m wall lamps every 40 m; chowks and pol gates their own. About 240 lamps in
  the nine tiles, plus galis [estimate until the generator runs].
- Fixes the placer needs before models go in (`MOUNTING.md` section 5): a yaw per lamp (R1), the wall-face point for wall fittings
  (R2), skipping a bracket where no wall is tall enough (R3), a pair of lamps on the two gate piers instead of one in the passage (R7).

## 4. The models (types 1-4 first, as briefed)

Setu Arc (main road, 9 m and 8 m), Aangan (residential, 7 m), Toran bracket (bazaar, 5 m), Jharokha (old city wall lamp, 3.5 m, and
4.0 m for pol gates). Each: pivot at the ground or the wall, separate lens material, named emitter and direction nodes, a collision
proxy, LOD0 300-800 / LOD1 100-300 / LOD2 20-80 triangles, one shared atlas, no baked lightmaps, two draws per lamp before Unity
combines them per tile (2-4 draws a tile). Types 5-7 (bridge, square/park, industrial) and the street furniture proposal come after
these are approved.

## 5. Steps, in order

1. **His decisions** (section 6). Nothing below changes the frozen map, a save format or an approved rule.
2. **Studio (combined with the next batch round, one job):** run the placement generator once to write the ledger, with counts per class
   and every skipped place with its reason. No scene changes.
3. **Placer fixes R1, R2, R3, R7** in lane C's generator (keeper, inline), then the generator's own checks: keep-outs, stable ids after
   a spacing change, no lamp on a plot.
4. **Blender script finished as code** (the stubs filled in, keeper, inline; still not run).
5. **His supervised Blender window** (after his PT-1a test, through `Tools/blender-batch.sh`, 2 threads, heat limits): build types 1-4,
   measured triangles per LOD, day renders and a human-scale lineup; `Review.html`. **Stop for his review** (checkpoint 1).
6. **Runtime, lane C stage C3, behind a switch that is off by default:** clock switching, emissive global, glow cards, Low pool quads,
   the shared light budget, and the road and ground shader change.
7. **Studio checks:** placement, ids, on/off timing with the clock and pause, the light budget never exceeded per tier, draws per tile,
   CPU cost per frame. **His PC, at his time:** the night look and frame rate (graphics cannot be judged on the Studio).
8. Switch on for the demo only after he has seen the night on his PC.

## 6. Decisions for Ishaan (one place; the atmosphere audit's lamp questions and the model questions together)

1. **Colour:** sodium orange (about 2,000 K), white LED (about 4,000 K), or by street class (for example LED on main roads, sodium in
   the old city).
2. **Map layer:** a generated layer with its own `LMP-` ledger (recommended), or a new layer of the frozen M4 map.
3. **Real lights per tier:** 0 / 12 / 24 as proposed, and no shadowed lamps until measured on his PC?
4. **Bloom:** none in the first demo, glow cards instead (recommended), or bloom on Medium and High.
5. **Spacing:** the table in section 3 (residential 30 m in the night levels, 35 m on the concept sheet).
6. **Chowks:** a Jharokha on a chowk corner wall (no new model, recommended), the kalash post (type 6) at 6 m, or a residential pole.
7. **Pol gates:** a pair of lamps on the two gate piers (as the concept), not one in the passage.
8. **Atlas colours:** a coloured atlas with two draws per lamp (as the car atlas; needs an exception to "generated textures are
   grayscale" in CLAUDE.md, which only the keeper changes with his approval), or a grayscale atlas with five or six tinted materials
   (more draws).
9. **Night renders for review:** Workbench renders cannot show light on the ground; EEVEE renders in his Blender window (a little
   more heat), or night judged only in Unity on his PC.

## 7. Risks

- No GPU numbers: night with 12-24 real lights is the largest unknown cost; only his PC can measure it.
- Shader variants for extra lights lengthen Studio builds and add memory.
- Low tier nights look simpler (glow and quads only).
- Without room lamps, homes and shops look dark at night; lit windows are a separate proposal per building type.
- The script outline has never run: its first Blender window may need a fix round.

## 8. Progress after his nine decisions (2026-12-24, WORLD-011 approved provisionally)

- Rule: WORLD-011 Streetlights in the catalogue (colours by place in `colour_k`, light budgets, no shadows, ids, keep-outs). The coloured
  atlas exception for this family only is in CLAUDE.md.
- Placement generator, written and compiled (lane C branch `lane/c-streetlights`, `FPSKitKesarLights`, checks KL-01..KL-06): permanent
  ids by road, side, mount, type and position along; no duplicates; retired never reused; place colour and asset type per lamp; facing;
  wall fittings on a real building wall; gate pier pairs with the passage clear; squares on a corner wall, else a proposal; poles clear of
  kerb bays (lane F's data), turning paths, crossings, doorways and 1.2 m of footway; the Low ground pool clipped at walls in 16
  directions; coverage at junctions, crossings, main pedestrian routes and entrances; a cost report (counts, skips by reason, triangle
  budgets, materials, draws per tile, the cost of choosing the nearest lights). Not run: one Studio job, seconds, in the next batch.
  Needs lane F's `KesarParking.json` merged first, or KL-02 fails by design.
- Blender script `build_streetlights.py`: complete, compiles as Python, never run (refuses without approval). Six assets, three LODs,
  nodes, collision, measured checks against the manifest from the saved file, FBX export with the manifest's node names, daytime
  Workbench previews only (his decision 9); staged and published only on a full pass (the cabinet rule). Expect one fix round.
- Runtime (lane C stage C3): not written; behind its switch, off, until his visual approval.
