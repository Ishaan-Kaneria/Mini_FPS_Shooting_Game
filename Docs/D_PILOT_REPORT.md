# D Shop-House optimisation pilot (2026-12-14)

His brief of 2026-12-14, items 3, 6 and 7. **Only the D Shop-House is optimised.** Building optimisation stops here
until he decides after playing FP1 on PC (2026-12-15; it was his phone test before). The other seven types are untouched.

Code: `Assets/Scripts/Editor/FPSKitDPilot.cs` (`FPSKitBatch.VerifyDPilot`, `BuildDPilotLinuxPrebakeOff/On`,
`BuildDPilotAndroid`). Runtime: `BuildingLodDistances`, `BuildingInteriorGate`, `DPilotBench`. Headless runner:
`Tools/dpilot-run.sh`. Output: `Assets/FPSKit_Generated/DPilot/` (generated, git-ignored) and `Build/DPilot/` on the Studio.

## What was made (variant chai-a, from its prepared world asset)

The original design, its Blender source and its export are unchanged. The optimised asset sits beside them.

| Representation | Triangles | Target (perf.json, his brief) | How |
|---|---|---|---|
| Original (all detail) | 30,664 | none | as approved |
| LOD0 Low-phone, exterior | 3,948 | 4,000 (`low_tier.lod0_exterior` D) | merged by material; 5 props drawn as boxes |
| LOD0 Low-phone, interior | 14,670 | 15,000 (`interior_max`) | merged by material, drawn only within 25 m of an entrance; 3 props as boxes |
| Interactive parts (kept as they are) | 7,512 | none | 32 doors, shutters and lids; storage; 24 shelf slots |
| LOD1 (shell, window and door cards, roof fixtures) | 294 | 1,500 | made once for the D type, shared by every copy |
| LOD2 (massing, street-side cards) | 86 | 350 | shared |
| Distant stand-in | 40 | about 60 | shared |

- LOD bands: full detail to 12 m, LOD1 to 60 m, LOD2 to 150 m, then the stand-in; culled past 400 m. These are perf.json's
  `bands_m`, set in metres by `BuildingLodDistances` and configurable per tier and at run time (cross-fade 10 %).
- One copy, original to optimised: renderers 295 -> 148 (-50 %), GameObjects 387 -> 241 (-38 %), materials 169 -> 151,
  meshes 184 -> 71, LOD0 triangles 30,664 -> 26,130 (-15 %; exterior, interior and interactive parts together; the interior
  is hidden beyond 25 m).
- Colliders unchanged: 55 (30 box, 25 mesh, 3,290 triangles). DP-03 checks that collision does not change.

### Visual compromises (Low tier only; the original is kept for higher tiers)

- Eight props are drawn as plain boxes to meet the Low budgets: the roof water tank (986 triangles), the roof AWG unit,
  the handcart and the bins in front, the outdoor AC unit, the sofa and two shower sets. Structure and openings (walls,
  stairs, floors, windows, doors, shutters, glass) are never boxed: a boxed wall would close the windows and the shop front.
- LOD1, LOD2 and the stand-in take their colours from the materials' base colours. Textured plaster is given an average
  plaster colour, because the Studio has no GPU to bake a facade texture. They will read flatter than the original.
- With LOD0 only to 12 m, shops across a 12 m street switch to LOD1 (boxes with window cards) once the camera is beyond
  12 m from their centre. The phone test will show whether 12 m is too short. The band is one number to change.

## Evaluated techniques

| Technique | Result |
|---|---|
| Mesh simplification | Not used: the D models are already low-poly; most triangles are in props, which are boxed on Low instead |
| Material consolidation | Merged by material: 169 -> 151 materials per copy; the LOD chain uses 1 shared material |
| Shared materials, instancing | The LOD1/LOD2/stand-in chain shares one vertex-colour material with GPU instancing for every D copy |
| Atlases | Not done in the pilot: it needs a GPU bake of the plaster textures (texture memory stays about 17 MB per design, editor sizes) |
| Static merging | Exterior and interior each merged by material into one mesh per copy |
| Interior visibility | `BuildingInteriorGate`: the interior is drawn only within 25 m of an entrance (perf.json `interior_load_radius_m`), with a 3 m hysteresis |
| Occlusion culling | Not baked: dense frontages would benefit, but a bake needs the real streamed scene. Measured later with G4 tiles |
| Unnecessary geometry | Empty GameObjects left by the merge are removed (153 per copy); NB_ test neighbours and context were already left out |
| Renderer and GameObject reduction | -50 % renderers, -38 % GameObjects per copy |
| Distant representation | The shared LOD2 (86 triangles) and stand-in (40 triangles) |

## The test environment (`DPilot.unity`)

- A bazaar of 20 D copies: two rows of 10 facing a 12 m street. The original and the optimised copies stand in the same
  places, one root each, and only one is active while it is measured.
- Routes, flown identically for every configuration: a street walk, into one shop and back, and a 0-400 m pull-back down
  the street axis for the LOD transitions. The measurement is capped at 30 fps (his rule).
- Collision probes are down-rays onto the shop floor, the yard and the street.
- The bench (`DPilotBench`) records frame-time percentiles, the render counters a development build provides (draw calls,
  batches, SetPass, triangles, vertices) and memory, into one JSON file. On the phone it starts by itself and shows one line
  when it is done.

## Measurements

### CPU estimates on the Studio (theoretical, not GPU measurements)

From the camera frustum and each copy's LOD band by distance, averaged along the routes (bazaar of 20):

| Route | Visible triangles, original -> optimised | Draws before batching |
|---|---|---|
| Street walk | 144k -> 1k (-99 %) | 2,936 -> 7 |
| Into a shop | 107k -> 28k (-73 %) | 2,009 -> 241 |
| Distance 0-400 m | 306k -> under 1k (-100 %) | 5,960 -> 8 |

Bazaar totals: renderers 5,900 -> 2,960; GameObjects 7,741 -> 4,821; LOD0 triangles 613k -> 522k; mesh colliders 500 -> 500.

### Collision prebaking (his item 3): Linux players of the pilot scene, prebake off vs on

Built in both orders with warm caches; each player was run 3 times headless (`-batchmode -nographics`, CPU only, its own
HOME):

| | Prebake off | Prebake on |
|---|---|---|
| Build time | 25.3 s | 25.7 s |
| Player size | 219.12 MB | 219.20 MB (+81 KB) |
| Process start to the scene's first Start | 660 / 765 / 687 ms | 804 / 702 / 719 ms (within noise) |
| Peak resident memory | 190 / 191 / 190 MB | 183 / 183 / 184 MB (-7 MB) |
| Allocated (Unity) | 137-138 MB | 130 MB (-8 MB) |
| Collision probes | identical hits | identical hits |
| Generated meshes (streets, terrain, cut ground) | readable, cooked at load | readable, cooked at build |

Conclusion: prebaking is neutral in size and time, saves about 7 MB of memory for this scene, and does not change
collision. Keep it on (already on since the G3b corrections). Rollback: `Docs/optimisation/COLLISION_PREBAKE.md`.
CPU mesh copies are kept.

Every headless run logs one `ArgumentException` from URP's GPU Resident Drawer, which needs compute shaders and has no
graphics device under `-nographics`. It is a headless artefact, not a pilot problem, and the phone build will show
whether it appears with a real GPU.

### Android pilot APK

Built in job 20261214-142257-check (222 s; the first attempt in job 103202 failed in Gradle on a cache entry corrupted
by the earlier interrupted build, which was removed). Development build with its own app id
(`com.ishaankaneria.minifpsshootinggame.dpilot`, so it never replaces the game), IL2CPP, ARMv7 + ARM64, minSdk 26,
targetSdk 36, debug-signed, no native debug symbols, collision prebake on.

- **APK: 173.9 MB** (Unity's reported build total, 2.16 GB, counts intermediate output, not the APK).
- Largest packed content: textures 44.5 MB, meshes 26.8 MB, shaders 18.3 MB, renderers 2.7 MB, animation 2.3 MB.
- `verify-apk.sh`: signed (v2), 4-byte + 16 KB page alignment OK, "installable as a side-loaded test build; not tested
  on a device". It sits on the Studio at `Build/DPilot/DPilot.apk` (fetched with `cloud-fetch.sh 20261214-142257-check`).
  Not installed on any device.

### Waydroid on the laptop (his request, 2026-12-14)

**No x86_64 APK can be built.** Unity 6000.6 removed x86_64 as an Android target. Job 20261214-152043-check asked for
ARM64 + x86_64; Unity logged "Target architecture x86_64 is no longer supported and has been removed" and built ARM64
only. That mislabelled file was deleted from the Studio, and the variant was removed from the build script.

- **The phone APK's ABIs:** `lib/armeabi-v7a` and `lib/arm64-v8a`, 6 libraries each.
- **What Waydroid needs to run it:** ARM translation in the Waydroid image (libndk or libhoudini, as added by the
  community `waydroid_script`). That would be installed on his laptop, so it is his choice; nothing was installed.
  Translation adds CPU cost of its own.
- **What a Waydroid run shows:** Waydroid uses the laptop's CPU and graphics, so its numbers are not phone numbers, least
  of all through ARM translation. It can only show:
  - that the pilot runs;
  - that the routes and LOD switching work;
  - how the pilot looks.

  The phone test is still needed for performance.

**How the bench runs**

- **Start:** it starts by itself when the app opens. There is no button. The camera flies every configuration's routes
  in turn, capped at 30 fps.
- **Finish:** at the end it writes the results and shows one line, "Pilot measurement finished. Results saved." The app
  stays open; close it yourself.
- **Length:** 1,136 s, about 19 minutes, measured from the scene's own configurations and routes (job 20261214-152043):
  - A original and B optimised: 241 s each (street walk 115 s, into a shop 24 s, 0-400 m 100 s, plus a 2 s settle);
  - B' and each of the eleven radius configurations: 50 s each (fast street walk 20 s, 0-330 m 28 s, settle);
  - each of the six presets: 10 s (look down the street 8 s, settle).

  Frame pacing can stretch these a little: the clock is real time, but each route ends on its last frame.
- **Results file:** `Application.persistentDataPath` + `/d-pilot-bench.json`. On Android that is
  `/storage/emulated/0/Android/data/com.ishaankaneria.minifpsshootinggame.dpilot/files/d-pilot-bench.json`. Inside
  `waydroid shell` (root), the same file is
  `/data/media/0/Android/data/com.ishaankaneria.minifpsshootinggame.dpilot/files/d-pilot-bench.json`.

### Firebase Test Lab (game loop, his request 2026-12-14)

`Build/DPilot/DPilot-testlab.apk` on the Studio, built in job 20261214-153432-check (61 min, a full IL2CPP compile
because the bench's code changed). Nothing was uploaded to Firebase or Google.

- **The APK:** 174.0 MB; ARMv7 + ARM64; development build; same app id (`com.ishaankaneria.minifpsshootinggame.dpilot`).
  `verify-apk.sh`: signed (v2), 16 KB pages OK, installable as a side-loaded test build.
- **Start signal:** the pilot's build script adds the `com.google.intent.action.TEST_LOOP` intent filter (mime type
  `application/javascript`) to the launcher activity of the generated Gradle project only (`FPSKitDPilotTestLab`, on
  only during this build). The game's own manifest is never touched.
- **Check DP-06 passes:** the filter is in the Test Lab APK's manifest (read with `aapt2`), not in the phone pilot APK,
  and not in any manifest of the project. The hook does nothing unless the pilot build switches it on.
- **Scenarios,** read from the launching intent's `scenario` extra; lengths measured from the scene in the same job:
  - **Scenario 1 (full): 1,136 s, about 19 minutes.** The app runs this when opened by hand too.
  - **Scenario 2 (short): 680 s, about 11.3 minutes.** It runs A original, B optimised, B' (no haze) and haze + culling
    at 100, 156 and 200 m. The cull-only and haze-only setups that separate the haze's cost are left out to keep it
    near 10 minutes; adding them would make it about 16 minutes.

  Frame pacing can stretch either slightly. Test Lab's own time-out should be set above these lengths.
- **Results,** in three places:
  - `d-pilot-bench.json` in the app's files folder, as before;
  - the results file Test Lab passes in the intent's data URI;
  - logcat, under the tag `DPILOT_JSON`, as numbered chunks: `<run> <i>/<n> <text>`, where the run is the UTC finish
    time.

  `python3 Tools/dpilot-from-logcat.py <logcat file> -o d-pilot-bench.json` rebuilds the JSON. It takes the latest
  complete run and skips incomplete ones. DP-07 checks that the chunks rebuild the JSON exactly.
- **Finish:** started by Test Lab, the app closes itself one second after writing the results, so the loop ends and the
  test passes. Opened by hand, it stays open as before.
- **What its numbers are:** Test Lab's phones are real devices, so frame times there are phone numbers, for those
  models. His own spare phone, a 4 GB-class handset, is still the target device.

### Needs his phone (rendered)

Frame times, draw calls, batches, SetPass, GPU time, texture memory on a 4 GB phone, LOD transitions and popping, and the
look of the compromises. The APK runs the routes by itself (capped at 30 fps) and writes `d-pilot-bench.json` in the
app's data folder.

## Checks (`VerifyDPilot`): 5 passed, 0 failed

- DP-01: every contract part (26 doors, 6 storage, 24 shelf slots) survives by name, so Save v2 ids and the entrance
  contract are unchanged.
- DP-02: all 32 movers are present; every unlocked one changes pose between open and shut.
- DP-03: collision unchanged (55 -> 55).
- DP-04: within every budget (exterior 3,948/4,000, interior 14,670/15,000, LOD1 294/1,500, LOD2 86/350, stand-in 40/60).
- DP-05: Save v2 door and storage records resolve against the optimised copy.

## Stop

Building optimisation stops here: no other type is optimised until his phone test and approval. On 2026-12-14 he moved
that phone test to FP1's first APK (`FP1_PLAN.md`); the phone test and all APK testing were dropped on 2026-12-15, and the two pilot APKs deleted as faulty (distance models inside out).
