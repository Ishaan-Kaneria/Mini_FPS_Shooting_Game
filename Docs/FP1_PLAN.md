# FP1 plan: the first playable (2026-12-15)

**Status: plan only, waiting for Ishaan. Nothing in it is built.** FP1 itself was approved on 2026-12-14, with the plan
first. The questions that need his answer are at the end.

## What FP1 is

You start at the family home in Kesar and walk through the generated neighbourhood (768 x 768 m, 3 x 3 tiles) to the Old
Stepwell, the bazaar with Patel Kirana, and the Crime-Data Station. You can go into shop-houses, people walk the
streets, and the game remembers where you were and which doors you left open.

**FP1 is done only when it has run on a real 4 GB phone** (his spare phone or Firebase Test Lab) and he has played it. A
PC build alone does not finish it. This replaces the old split in `G1_PLAN.md` (FP1 on PC, FP2 on Android).

## Scope

Only the PROTOTYPE-004 list, in its order.

| # | On the list | Already there | FP1 adds |
|---|---|---|---|
| 1 | Walkable terrain | G2 terrain, chosen version B | a safe edge all round and at the river bank |
| 2 | First-person movement | `PlayerMotor`, touch controls | starting at the family home; a reduced screen (move, look, sprint, interact, pause) |
| 3 | Streets and roads | G3a, 36/36 checks | nothing new |
| 4 | Residential buildings | 825 buildings in place, full models only | stand-ins, and the switch to detail when near |
| 5 | Accessible interiors | D interiors, one variant optimised | the other D variants; the family home |
| 6 | Basic NPC movement | `Civilian` from the desert town | walkers on Kesar's walking graph (PROTOTYPE-001/002) |
| 7 | Navigation and collision | G4, 10/10 checks | the navmesh loading with its tile, in a real player |
| 8 | Streaming | `WorldStreamer`, proven on a 2 x 2 desert patch | the nine Kesar tiles |
| 9 | Saving and loading | Save v2, 17/17 checks | position and doors in Kesar |
| 10 | Stable performance | CPU estimates only | measurements on a real phone |

**Not in FP1:** money, buying, jobs, combat and weapons, police, traffic and driving, co-op, households, day and night,
weather changes, missions. Time is a fixed dusty afternoon. The stepwell, ghats and shrine have no approved design yet,
so they stay "coming soon" plots (WORLD-004): you can walk to them, and there is nothing to see there yet.

`GAME_VISION.md` "First playable" describes more than this: a payment, a purchase, public transport, co-op. The approved
rule ranks higher, so FP1 follows the rule and the rest comes after it (question 1).

## Buildings: which version is used where

825 buildings stand in the neighbourhood. An unoptimised house costs 403-709 draw calls. The whole Low-phone frame has
150, so the other seven types cannot be drawn in full on a phone, not even one at a time.

| Type | Copies | Phone (Low) | Medium | High / PC | Can you go in? |
|---|---|---|---|---|---|
| **D Shop-House** | 239 | optimised: the nearest 1 in full | optimised: nearest 3 | optimised: nearest 6 | yes, except the 25 "closed shop" copies |
| **F Pol Khadki, the family home** | 1 | as it is, only when you are at it or in it | same | same | yes |
| F Pol Khadki, the others | 33 | stand-in | stand-in | nearest 1 as it is | no, doors shut |
| B Two-Bed House | 392 | stand-in | stand-in | nearest 1 as it is | no |
| C Row Houses | 55 | stand-in | stand-in | nearest 1 as it is | no |
| E Arcade Block | 47 | stand-in | stand-in | nearest 1 as it is | no |
| G Mill Chawl | 29 | stand-in | stand-in | nearest 1 as it is | no |
| Kesar Bungalow | 28 | stand-in | stand-in | nearest 1 as it is | no |
| Crime-Data Station | 1 | stand-in | stand-in | nearest 1 as it is | no |

- "Nearest 1 as it is" on PC means one unoptimised building at a time in total, not one per type.
- **A stand-in** is a plain shape with the right size, colours, windows, doors and roof tanks: at most 350 triangles near
  and 160 far. One is made per type, by the generator that made the D's distance versions. The approved models are not
  changed, simplified or merged, so this is not the optimisation that waits for the phone test.
- **The same doors open on every device.** A house that opens on PC and not on the phone would be a different game.
- The family home breaks the draw budget on a phone (about 400 draws). It is the one planned exception. If the phone
  cannot hold 30 fps there, you start outside its gate and it becomes a stand-in too.

**The D is not finished yet.** The pilot optimised one of its 14 variants, the chai shop, which is among the lightest (295
renderers). The stocked shops are far heavier: the pharmacy has 1,594, because every item on a shelf is its own object.
FP1.1 runs the same method on all 14. Shopping is not in FP1, so shelf stock is merged into the interior there as
scenery. The approved shops, with stock you can pick up, are kept untouched for later.

## How a frame fits the phone (estimate)

Buildings only, from 2,137 points on the streets in 12 directions (`python3 Tools/worldmap/wm_fp1_frame.py`). Nothing is
counted as hidden behind another building, so real numbers should be lower. These are calculations, not measurements.

| Tier, haze radius | Full-detail D allowed | Draws: middle / 95 % / worst | Triangles, worst |
|---|---|---|---|
| Low, 156 m | no limit (12 m rule alone) | 55 / 97 / **535** | 71k |
| **Low, 156 m** | **1** | **55 / 97 / 190** | **27k** |
| Medium, 200 m | 3 | 80 / 141 / 407 | 55k |
| High, 250 m | 6, plus 1 as-is building | 585 / 686 / 992 | 99k |

- The pilot's "full detail within 12 m" rule is not enough in the bazaar, where five shops can be that close. Hence the
  limit on how many are full at once.
- On Low, 3.7 % of views still pass the 110 draws given to buildings. Going inside a D adds about 60 more. Switching off
  inner doors seen from outside, and one shared material for stand-ins, are the first fixes to try.

## Budgets (all provisional, from the D pilot and `WORLD_ARCHITECTURE.md`, until the phone run)

| | Low phone (4 GB) | Medium | High / PC |
|---|---|---|---|
| Frame rate | 30 fps; 95 % of frames under 33.3 ms, 99 % under 50 ms | 60 fps | 60 fps |
| Draw calls, all / buildings | 150 / 110 | 500 / 400 | 1,500 / 1,000 |
| Triangles, all / buildings | 150k / 70k | 600k / 300k | 1.5M / 600k |
| Memory of the app | 1.2 GB | 2.5 GB | 4 GB |
| D in full: exterior / interior | 4,000 / 15,000 triangles | same | same |
| Haze radius (data, `WorldSettings.json`) | 156 m | 200 m | 250 m |
| People at once | 8 | 16 | 24 |
| Longest stall while a tile loads | 50 ms | 33 ms | 33 ms |
| Download size of the APK | 300 MB | - | - |

## Steps

Each step ends with its check passing on the Studio, a commit and a push.

| Step | Work | Its check proves |
|---|---|---|
| **FP1.0** | Rerun G3b and G4 with the 2026-12-14 decisions now held as data | G3b 23/23, G4 10/10, the five Mill Chawl doors read from the side data, the same placement ids |
| **FP1.1** | All 14 D variants optimised; stand-ins for the seven types | every variant within 4,000 / 15,000 triangles; doors and storage ids kept; stand-ins match each plot and height; draw count per variant listed |
| **Stop A** | He sees the per-variant numbers and any variant that misses its budget | |
| **FP1.2** | The neighbourhood as nine streamed tiles: ground, streets, collision, navmesh, trees, stand-ins. Full buildings load on their own when near | walk across every seam both ways: the ground is always there, paths join, nothing is doubled or left behind, memory returns after unloading |
| **FP1.3** | The player: start at home, doors, interact, reduced screen, edge of the area, haze by tier | the home-stepwell-bazaar-station walk can be done; every D that should open does; no way to fall out |
| **FP1.4** | Walkers: 0.3 m bodies and spacing, four base looks (NPC-001), recycled out of sight | they cross seams, never stand in walls or block doors, and stay within the count |
| **FP1.5** | Save and load: position, facing, doors | quit fully and continue; kill the game during a save and lose nothing; his existing save and coins byte-identical |
| **FP1.6** | Everything together, without graphics; then a PC build | the full walk on the Studio, 10 minutes, no errors; G1-G4, Save v2 and world-flow checks still pass |
| **Stop B** | He decides when the PC build runs on the laptop, plays it and judges the look | his play-test |
| **FP1.7** | Android APK with its own app id, a self-running route and the Test Lab start from the pilot | `verify-apk.sh`; installable; no new permissions |
| **Stop C** | **The phone run**, on his spare phone or Firebase Test Lab, by him | the Low budgets above, measured |
| **FP1.8** | Fix what the phone shows; write `FP1_REPORT.md` | FP1 done, or a list of what is not |

**Time.** My own working time is roughly 3 to 5 hours in all, mostly waiting for Studio runs. A G3b + G4 check takes about 5
minutes, an Android build took between 4 and 61 minutes, and I expect 15 to 25 runs. His reviews, play-tests and Studio
start-ups come on top. The estimate is weakest for FP1.1 (13 untested D variants) and FP1.2.

## How it is put together

- **Tiles:** one base scene plus nine tile scenes through the existing `WorldStreamer`, passed straight to the build. The
  move to Addressables stays in G4/G5 as planned; nine scenes do not need it.
- **What loads when:** tiles load at the haze radius plus 45 m, so an empty tile edge is never visible. In the middle of
  the neighbourhood that means all nine tiles on every device. FP1 therefore shows that tiles load and unload correctly,
  but it does not show that a larger city fits in memory.
- **Buildings** are split from their tiles: the tile holds collision and the stand-in, and the full model loads only when
  it is wanted. This is also how the seven other types get their optimised versions later, with no change to the world.
- **One fix is needed first:** when the world re-centres itself round the player, `WorldStreamer` moves the old kind of
  navmesh but not G4's per-tile one (`WorldTileNavMesh`). The neighbourhood is too small to trigger it, so G4 could not
  find it. FP1.2 fixes it and forces a shift to prove it.
- **Saving:** Save v2 is written today but the game still reads v1. FP1 uses v2 in a separate folder of its own and never
  opens his existing save (question 4).
- **New code stays small:** tile builder, building switcher, Kesar walkers and the FP1 checks. Movement, doors, haze,
  streaming and save are reused.

## Risks

| Risk | What happens then |
|---|---|
| A stocked D variant cannot reach the budget | its copies use the nearest variant that does, listed at Stop A |
| Houses pop from stand-in to full on PC, or stand-ins look too plain | he judges at Stop B; plain stand-ins on 586 of 825 buildings are the biggest visual compromise in FP1 |
| Collision for all nine tiles (44,768 colliders) is too much memory on the phone | closed buildings get a simple outer shell for collision, and G4 is rerun |
| Interiors are dark without baked light | a small fixed ambient light inside; proper lighting comes later |
| The haze pass is too slow on the phone | haze moves into the materials, or is replaced by ordinary fog |
| The Studio stops during long builds | jobs resume by themselves; he has to start the Studio |

## Rules this plan keeps

- The other seven types are not optimised until the D has passed on a phone.
- The M4 layout and placement ids do not change. WORLD-009 stays proposed.
- No Unity, Blender or benchmark runs on the laptop without his go-ahead. Nothing is installed or uploaded by a session.
- `SaveMigration.Version`, the company name and the product name are never touched.

## Questions for Ishaan

1. **Scope.** FP1 follows the approved list only; money, shopping, transport and co-op come afterwards. *Recommended: yes.*
2. **The other 13 D variants.** May I run the pilot's method on them? Without it, only 20 of the 239 shop-houses can use the
   optimised D. *Recommended: yes; it is the same building type.*
3. **Which doors open.** All D shop-houses except closed shops, plus the family home, the same on every device. *Recommended: yes.*
4. **Saving.** FP1 reads and writes its own separate Save v2 folder, leaving the current save alone. *Recommended: yes.*

Approving the plan with these answers starts FP1.0 and FP1.1, up to Stop A.
