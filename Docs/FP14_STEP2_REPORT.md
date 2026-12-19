# FP1.4 step 2: four Kesar citizens in Unity (2026-12-19)

Stopped for Ishaan's yes before step 3 (walking in Kesar).

## What is built

- Four citizens, Male A, Male B, Female A and Female B, copied from `CharacterApproval/KesarCitizens_v1` (FBX and 512 maps only; that
  folder is untouched). `LICENSES.md` has the MakeHuman CC0 line.
- Each one is Humanoid with 64 bones, and has a prefab in `Assets/Resources/KesarPeople/` and the walk, idle, run and flee motions
  (`KesarCitizen.controller`).
- Shirt and trouser colours come from a seed through a wear map. The citizen shader recolours the clothes per person, so every citizen
  shares one material and one draw per part. Nothing is saved and nobody has a permanent id.
- No harm (PROTOTYPE-001/002): the 16 wound links exist on every body and are off. A hit gives only the impact effect.
- Face shapes animate only at full detail.
- NPC-007: each citizen has empty slots only (memory, line of sight, find within a radius). Recycling a citizen clears them.
- Citizens check `VerifyKesarPeople` (Studio, 2026-12-19 04:14 UTC): **PASS**.

| | height | full detail | level 1 | level 2 | level 3 |
|---|---:|---:|---:|---:|---:|
| Male A | 1.688 m | 17,332 tris, 8 draws | 7,223, 3 | 2,635, 3 | 735, 3 |
| Male B | 1.718 m | 17,333, 8 | 7,225, 3 | 2,636, 3 | 738, 3 |
| Female A | 1.666 m | 17,319, 8 | 7,226, 3 | 2,636, 3 | 737, 3 |
| Female B | 1.681 m | 16,518, 8 | 7,225, 3 | 2,635, 3 | 737, 3 |

## Which version shows at each distance (measured in the player, Male A)

| distance | Low | Medium | High |
|---|---|---|---|
| up to 8 m | level 2 (2,635) | full (17,332) | full (17,332) |
| 10 m | level 2 | level 1 (7,223) | level 1 |
| 12 to 15 m | level 3 (735) | level 2 (2,635) | level 1 |
| 20 to 30 m | level 3 | level 3 | level 2 |
| 50 to 100 m | level 3 | level 3 | level 3 |
| 180 m | removed | level 3 | level 3 |

Low never shows full detail. At most 1 citizen at full detail on Medium and 2 on High; step 3's walker manager enforces that cap.

**Frame cost of one citizen** (in the long street, with and without the body; the frame counter includes the shadow passes, so a body
counts two to three times):

| | High | Medium |
|---|---:|---:|
| full detail | +52.0k tris, +24 draws | +34.7k tris, +16 draws |
| level 1 | +21.7k, +9 | +14.4k, +6 |
| level 2 | +7.9k, +9 | +5.3k, +6 |
| level 3 | +2.2k, +9 | +1.5k, +6 |

The real bazaar total with 16 citizens on Medium is measured in step 3. If it goes over 600k I'll tell you before going on. The likely
saving if needed: level 2 and 3 citizens stop casting shadows (about half their extra draws on Medium, two thirds on High).

## The bug found and fixed

Unity's model importer sees parts named `_LOD0` to `_LOD3` and quietly adds its own distance switch (a LOD group). It overruled the
citizen's own switch and hid levels 1 to 3 whenever a citizen was near. The editor measurement skips that switch, so it looked fine there.
The prefab builder now removes it, and the citizens check fails if one ever comes back (commit `a929adef`).

## Pictures and clips

On the laptop (not in git), High in `people-2b` and Medium in `people-1b` under `Build/Kesar/people/`. All the pictures were taken with
the fix (2026-12-19), 33 per tier, 0 errors:

- `<Body>_full_front/side/back.png`: eye height, full detail.
- `<Body>_level1/2/3_front.png`: each cheaper version, at the same spot.
- `<Body>_25m.png`: the street at 25 m as a player sees it. `<Body>_25m_lens.png`: the same body through a long lens.
- `lineup_seeded.png`: 8 citizens, colours from 8 seeds.
- Contact sheets: `Build/Kesar/people/sheet_people-2b_level1_front.jpg`, `sheet_people-2b_25m.jpg` (and `-1b` for Medium).
- Walk and run clips, one each per citizen: `Build/Kesar/people/gifs/<Body>_walk.gif`, `<Body>_run.gif` (640x360, 24 fps, filmed on the
  Studio, 2026-12-18; the motions and full detail are unchanged by the fix).

## Known issues

- **Level 3 shoulder patch.** On the cheapest version, skin shows through the shirt at the shoulder (and a sliver at the neck), on all
  four citizens. It is clear in the long-lens pictures (`people-1b/*_25m_lens.png`). In a normal view at 20 m (Medium) or 50 m (High),
  the body is about 80 or 30 pixels tall and the patch about 4 or 2 pixels. The fix: remove the body skin hidden under the clothes before
  the level 3 reduction (in `FPSKitKesarPeople.cs`; one Studio rebuild, about 1.5 hours with pictures). I can do that at the start of
  step 3.
- **Moustache:** it exists only in the approval `.blend` (Groom collection). It is not in the FBX, so no citizen has one in the game yet.
  Adding one is a Codex or Blender job for later.
- **Female B** wears a crop top. That is the approved Codex model, kept as it is; traditional clothes come later (below).

## Not in FP1.4: clothes to ask Codex for later

Kurta with pyjama or churidar, salwar kameez with dupatta, saree with blouse and petticoat, lungi or dhoti with vest, sherwani for
weddings, school uniforms, shopkeeper's half-sleeve shirt, chappals, and a cap or turban.

## Checks

- `VerifyKesarPeople`: PASS. `BuildKesarPeople`, `BuildKesarLinux` and `AuditAssetCost` pass (job `20261219-040454-check`).
- High and Medium people tours: 0 errors (only the Studio's missing sound device is logged).
- `check-game-rules.py`: 99 rules validated; game data matches the catalogue.
