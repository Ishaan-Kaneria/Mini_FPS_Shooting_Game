# FP1 plan: the first playable (2026-12-15)

**Status: APPROVED, changed by Ishaan later on 2026-12-15 (his change of plan; it outranks anything older below).**
FP1.0 and FP1.1 are done and Stop A is approved. **FP1.2 and FP1.3 are now one step: the permanent Kesar scene, played on
PC.** Work stops after it so he can play (Stop B). No APKs are built.

## His change of plan (2026-12-15)

- **Approved at Stop A:** the 14 D variants, the family home and starting there, 700 triangles for near stand-ins.
- **APK testing is dropped:** Stop A2, FP1.7, Stop C and the phone-run condition are removed. Android stays a target, so the
  Low budgets stay as *estimates* and are never reported as phone results.
- **FP1 is done when he has played it on PC and approved it.** The other building types stay stand-ins until he decides
  after playing.
- **The Kesar scene is permanent:** one main scene plus nine streamed tile scenes, generated from the frozen M4 data.
  Everything later is built on it. His later changes are data by placement ID and survive every rebuild.
- **PC's "one unoptimised building" is off**, as a setting in `WorldSettings.json`.
- FP1.4 (people) does not start until he has played.

## What FP1 is

You start at the family home in Kesar and walk through the generated neighbourhood (768 x 768 m, 3 x 3 tiles) to the Old
Stepwell, the bazaar with Patel Kirana, and the Crime-Data Station. You can go into shop-houses, people walk the
streets, and the game remembers where you were and which doors you left open.

**FP1 is done when he has played it on PC and approved it** (2026-12-15; before that a run on a real 4 GB phone was needed).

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
| 10 | Stable performance | CPU estimates only | measurements on his laptop when he plays; Low stays an estimate |

**Not in FP1:** money, buying, jobs, combat and weapons, police, traffic and driving, co-op, households, day and night,
weather changes, missions. Time is a fixed dusty afternoon. The stepwell, ghats and shrine have no approved design yet,
so they stay "coming soon" plots (WORLD-004): you can walk to them, and there is nothing to see there yet.

`GAME_VISION.md` "First playable" describes more than this: a payment, a purchase, public transport, co-op. The approved
rule ranks higher, so FP1 follows the rule and the rest comes after it (confirmed 2026-12-15).

## Buildings: which version is used where

825 buildings stand in the neighbourhood. An unoptimised house costs 403-709 draw calls. The whole Low-phone frame has
150, so the other seven types cannot be drawn in full on a phone, not even one at a time.

| Type | Copies | Phone (Low) | Medium | High | Can you go in? |
|---|---|---|---|---|---|
| **D Shop-House** | 239 | optimised: the nearest 1 in full | optimised: nearest 3 | optimised: nearest 6 | yes, except the 25 "closed shop" copies |
| **F Pol Khadki, the family home** | 1 | optimised copy (his exception), when you are at it or in it | same | same | yes |
| F Pol Khadki, the others | 33 | stand-in | stand-in | stand-in | no, doors shut |
| B Two-Bed House | 392 | stand-in | stand-in | stand-in | no |
| C Row Houses | 55 | stand-in | stand-in | stand-in | no |
| E Arcade Block | 47 | stand-in | stand-in | stand-in | no |
| G Mill Chawl | 29 | stand-in | stand-in | stand-in | no |
| Kesar Bungalow | 28 | stand-in | stand-in | stand-in | no |
| Crime-Data Station | 1 | stand-in | stand-in | stand-in | no |

- "The nearest one unoptimised, on PC" exists as a setting and is **off** (his, 2026-12-15).
- **A stand-in** is a plain shape with the right size, colours, windows, doors and roof tanks: at most 700 triangles near
  and 160 far (the first draft said 350 near; the real ones are 376-436, because trees, canopies and garden walls keep their shape). One is made per type, by the generator that made the D's distance versions. The approved models are not
  changed, simplified or merged, so this is not the optimisation that waits for his decision after playing.
- **The same doors open on every device.** A house that opens on PC and not on the phone would be a different game.
- **The family home is the one exception** (his, 2026-12-15): this F design is optimised with the D method in FP1.1, on a
  copy; the approved model is not touched, and look, doors, storage and ids stay. Draw calls before and after are reported
  at Stop A. If it still misses the Low budget, the player starts outside the gate. The other six types stay stand-ins.

**All 14 D variants are optimised (FP1.1, 2026-12-15).** Each now costs 37-39 draw calls, from 426-1,885 before. The
plan's earlier figure for the pilot's D was wrong: it counted 148 objects, but their merged meshes still held one part per
material. FP1.1 puts all materials into one shared one. Shopping is not in FP1, so shelf stock is merged into the interior there as
scenery. The approved shops, with stock you can pick up, are kept untouched for later.

## How a frame fits the phone (estimate with the real numbers, Stop A)

Buildings only, from 2,105 points on the streets in 12 directions (`python3 Tools/worldmap/wm_fp1_frame.py`). Nothing is
counted as hidden behind another building. These are calculations, not measurements.

| Tier, haze radius | Full-detail buildings | Draws: middle / 95 % / worst | Views over budget | With far buildings joined: worst | Triangles, worst |
|---|---|---|---|---|---|
| **Low, 156 m** | 1 | 55 / 93 / 149 | **284 of 25,260 (1.1 %)**, at 39 places | **78, none over 110** | 41k of 70k |
| Medium, 200 m | 3 | 80 / 137 / 254 | none (400) | 156 | 91k of 300k |
| High, 250 m | 6 | 115 / 191 / 379 | none (1,000) | 231 | 139k of 600k |

- **The fix, in FP1.2:** stand-ins more than 60 m away are joined into 64 m blocks, one draw each. Built 2026-12-16 (numbers below).
- The unoptimised building on PC is off. With it, High would reach 1,088 draws at worst without the fix and 940 with it.
- The limit of one full building on Low stays: five shops can be within 12 m in the bazaar.

### The real scene (2026-12-16, whole frame, job 20261216-054646)

Counted by the Linux player itself at nine places, with ground, streets, trees and shadows. The GPU Resident Drawer is off there (it crashes
the Studio's software driver), so draws are upper bounds; frame times there mean nothing and are not given.

| Place | Medium: draws / triangles | Low: draws / triangles |
|---|---|---|
| Family home | 143 / 205k | 83 / 127k |
| Bazaar | 195 / 293k | 79 / **189k** |
| Old stepwell plot | 34 / 83k | 33 / 80k |
| Police station | 92 / 193k | 64 / **177k** |
| Long street | 136 / 192k | 53 / 143k |
| Tile edge | 68 / 125k | 38 / 106k |
| Shop interior | 162 / 311k | 79 / **187k** |
| Shop stairs | 199 / 316k | 86 / **188k** |
| Home interior | 104 / 199k | 67 / **174k** |
| Budget, whole frame | 500 / 600k | 150 / 150k |

Medium is inside its budget everywhere. Low is inside on draws, but over on triangles at five of the nine (worst 26 %). Not reduced: fewer
triangles in the near stand-ins would cost street detail, which is his call after playing.

## Budgets (all provisional; Low is an estimate for phones, never a phone result)

| | Low phone (4 GB) | Medium | High / PC |
|---|---|---|---|
| Frame rate | 30 fps; 95 % of frames under 33.3 ms, 99 % under 50 ms | 60 fps | 60 fps |
| Draw calls, all / buildings | 150 / 110 | 500 / 400 | 1,500 / 1,000 |
| Triangles, all / buildings (buildings raised by him 2026-12-17) | 150k / 70k | 600k / 365k | 1.5M / 1,010k |
| Memory of the app | 1.2 GB | 2.5 GB | 4 GB |
| D in full: exterior / interior | 4,000 / 15,000 triangles | same | same |
| Haze radius (data, `WorldSettings.json`) | 156 m | 200 m | 250 m |
| People at once | 8 | 16 | 24 |
| Longest stall while a tile loads | 50 ms | 33 ms | 33 ms |

## Steps

Each step ends with its check passing on the Studio, a commit and a push.

| Step | Work | Its check proves |
|---|---|---|
| **FP1.0** | Rerun G3b and G4 with the 2026-12-14 decisions now held as data | G3b 23/23, G4 10/10, the five Mill Chawl doors read from the side data, the same placement ids |
| **FP1.1a** | The pharmacy alone (the heaviest D variant) | within 4,000 / 15,000 triangles and its draw budget. **If it misses, stop and show him before the other 12** |
| **FP1.1b** | The other 12 D variants, the family home's optimised copy, stand-ins for the types | every variant within budget; doors and storage ids kept; stand-ins match each plot and height; draws per variant, before and after |
| **Stop A** | `wm_fp1_frame.py` rerun with each variant's real numbers and the family home; the views still over budget and the fix for them; he reviews | |
| **FP1.2 + FP1.3** | **The permanent Kesar scene**: the main scene and nine streamed tiles in named groups, better stand-ins, far stand-ins joined into blocks, light and haze, his player at the family home, doors, safe edges, review tools, a save folder of its own; one command rebuilds it, one menu item opens it in the editor | his checks of 2026-12-15 section 6: home, stepwell, bazaar, station and back, every tile edge both ways; every door that should open does; a changed building survives a rebuild; two rebuilds give the same placements; frame estimate on the real scene; G3b, G4, Save v2 and world-flow still pass |
| **Stop B** | A Linux PC build and the editor steps. **He starts it himself and plays** | his play-test. Played 2026-12-16 in the editor: shops good, houses plain; his 22 finished buildings went in 2026-12-17, to play again |
| **FP1.4** | Walkers: 0.3 m bodies and spacing, four base looks (NPC-001), recycled out of sight. **Not started until he has played** | they cross seams, never stand in walls or block doors, and stay within the count |
| **FP1.5** | Save and load: position, facing, doors | quit fully and continue; kill the game during a save and lose nothing; his existing save and coins byte-identical |
| **FP1.6** | What his play-test asks for, then everything together | the full walk on the Studio, no errors; he approves FP1 on PC |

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
  opens his existing save. FP1 saves are test saves and need not carry over to later versions (2026-12-15).
- **Height haze (WORLD-009 r3, proposed; built in FP1.3):** a large building fades gradually into the dust from 20 m above
  the ground at its own base (`WorldSettings.json` `height_haze`, provisional), with no hard line.
  - It goes into the existing `RadialAtmosphere` pass, never a second full-screen pass. The pass looks up the base height
    under each pixel in one small ground-height map, so Kesar Qila's hill stays and only what stands on it fades.
  - Vara Spire and Kesar Qila keep a faint outline above it, with an on/off setting to compare.
  - Every Kesar building type is at most 12.5 m high, so in FP1 only the two landmarks show the effect.
  - **Future towers** are built in vertical sections, so a section fully hidden by the haze is not drawn. None are built now.
- **New code stays small:** tile builder, building switcher, Kesar walkers and the FP1 checks. Movement, doors, haze,
  streaming and save are reused.

## Risks

| Risk | What happens then |
|---|---|
| A stocked D variant cannot reach the budget | its copies use the nearest variant that does, listed at Stop A |
| Houses pop from stand-in to full on PC, or stand-ins look too plain | he judges at Stop B; plain stand-ins on 586 of 825 buildings are the biggest visual compromise in FP1 |
| Collision for all nine tiles (44,768 colliders) is too much memory | closed buildings get a simple outer shell for collision, and G4 is rerun |
| Interiors are dark without baked light | a small fixed ambient light inside; proper lighting comes later |
| The haze pass is too slow on integrated graphics | haze moves into the materials, or is replaced by ordinary fog |
| The Studio stops during long builds | jobs resume by themselves; he has to start the Studio |

## Rules this plan keeps

- The other types stay stand-ins until he decides after playing; the family home's design is his one exception.
- The M4 layout and placement ids do not change. WORLD-009 stays proposed.
- No Unity, Blender or benchmark runs on the laptop without his go-ahead. Nothing is installed or uploaded by a session.
- `SaveMigration.Version`, the company name and the product name are never touched.

## His first answers (2026-12-15; 4 and the phone parts are replaced by the change of plan above)

1. Scope, the pilot's method on the other 13 D variants, which doors open, and the separate save: yes to all four.
   The pharmacy goes first; if it misses its budget, work stops and he sees it before the other 12.
2. The family home's design is optimised as the one exception, on a copy (see "Buildings").
3. Stop A includes the frame estimate with real numbers, the views still over budget and the fix.
4. New Stop A2 after FP1.2: the self-flying APK on a real 4 GB phone.
5. FP1 saves are test saves.
6. Rooftop limit: settled as a share of the plot (WORLD-005 r3); the check reads both numbers from `RuleParameters.json`.
7. Height haze for large buildings joins the haze work in FP1.3 (second message of 2026-12-15).
