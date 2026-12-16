# Status, 2026-12-16

- Outside pass done (his play-test list): gate pillar leak, stretched yard wall / plinth / ground, meter rust and loose conduits, kitchen wall line,
  Codex terracotta on both roofs, red oxide floor bands and balcony undersides with rust and cracks (his picks). refine.py section 9c; `tools/leaks.py` finds leaks on any building.
- 48,251 triangles, about 700 draw pieces (not packed). In game the plain Patel is 22,035 / 37 near. It needs the FP1 packing before a street of these.
- Studio 20261216-090709-check: 18/18. Not photographed in Unity since; `Shots/` is older.

# Status, 2026-12-15 evening

- **Model: done** (`refine.py` -> `Patel_Refined.blend`, `export.py` -> `PatelRefined.fbx`). 563 meshes, 48,151 triangles. Door sweep: 31 clear; the two
  shoe-cabinet leaves touch their own body at the first step of the swing. All items of the list below are in the copy, plus a till.
- **Unity scene: built and passing** (18 of 18 play checks on the Studio and on the laptop). Pictures in `Shots/`, taken before the last model
  copy: the fridge and almirah door insides are corrected in the scene but not photographed since. Play: Tools > Patel > Play Building 1 (new shop).
- **Open:** kitchen wall has a line between two paint shades; backyard walls have a stretched texture; bookshelf not photographed.
- After any refine.py + export.py run, copy PatelRefined.fbx, Slots.tsv (.txt) and Goods.tsv (.txt) into Assets/FPSKit_Generated/PatelShop.
- **Waiting on Ishaan:** approval before any other design changes; which roof finish (terracotta or limewash).

The text below is the original plan, written before the work.

---

# Building 1 (Patel Kirana) fixes: findings and plan, 2026-12-15

Nothing in the model, Unity scene or scripts has been changed yet. Source to edit: `../Walk/Patel_Play.blend` (a copy, never in place).
Run Blender through `flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2`.

## His requests (2026-12-15)
Even paint on the staircase walls; ground-floor bathroom tiles; delete the first-floor swing; fridge doors must not enter walls;
the shop's red cooler must open; replace badly made objects; a Unity scene to roam, grab and take things as in the real game, with
the approved Kesar UI. He will supply 2-3 rust variations. After he approves Building 1, the look goes to all designs, then swaps in.

## Found (tools/sweep.py turns every hinge and tests it against everything)
| Thing | Fault | Planned fix |
|---|---|---|
| Stairwell walls | dado painted per wall in the atlas, so lines break at corners; bare slab edges show as tan strips | one tiling lime paint: cream above, green dado 1.1 m above the steps, cut in geometry per flight, slab edges painted too (tools/faces.txt) |
| GF_Tiles_wc_shop | 6 faces each stretch the panel differently; green only right of the door | tiling Glaze.png, 0.15 m tiles in metres, dado 1.2 m + band; same for FF and SF baths |
| FF_jhula_01 | swing in front of the balcony doors | delete |
| FF_fridge_single_14 | both leaves hinge at y 8.65 on the wall side, 110 deg | hinge on the open side (y 9.35), mirror the leaves |
| GF_visi_cooler_15 | no hinge; building_model.cab_kind skips the Patel shop on purpose | library visi_cooler(door=False, stock=False) + cabinet_kit glass leaf, real bottles |
| SF_almirah_steel_02 left leaf | hits the balcony door casing from 96 % | move 0.2 m north, trunk on top too |
| GF_shoe_cabinet_02 left leaf | hits wall and door casing from 79 % | move 0.1 m to the street side, open 90 deg |
| FF and SF bath doors | touch the shower set when fully open | move the shower set 0.17 m in x |
| bed1-balcony door | touches the parapet from 96 % | open 84 deg |
| mumty door, rear gate | contact from the first step: check if real or only the hinge side | check, then limit |
| WC, basins, gaddi mattress | mapped to the rusty stain | clean ceramic / white cotton |
| cooler door, shop counter, mirrors | glass shown as scratched metal | glass / mirror material |
| Jars, wash-sink tap, handcart | stretched label, floating tap, bent wheels (already so before the master step) | rebuild |

## Unity scene
Extend PatelWalkScene: KiranaProtoController + ReachInteractor + KiranaProtoGame + KiranaProtoUI (KesarUI, basket, till, Tab dashboard).
- Shelf goods and cooler bottles: ShopTarget ShelfSlot (E take, R put back). Self-checkout kiosk on the east shop wall, about y 4.2.
- Fridge, almirah, shoe cabinet: ShopTarget Storage with openWith = their InspectionDoor.
- G carry, F throw stay (PropInteractor.externalInput); replace PatelWalkPlayer's OnGUI prompts with KesarUI.
- A carried shelf item taken out of the shop must become an unpaid line. A taken item must also lose its solid collider.
- KiranaProtoGame.ItemFor/Define know only TV and tiffin as household items: use the target's itemId when set.
- F9 new profile loads by buildIndex, which is -1 in the editor for this scene.
- Cyan floor in Walk/Live.png: probably async shader compile; check.
Then rerun sweep.py (all clear) and look at shots of stairs, baths and every replaced object before he plays.
Other session is working in the same tree (Kesar world files): do not touch or commit its files.

**2026-12-16 optimised copy:** separate scene `PatelShopPacked.unity` (Tools > Patel > Play Building 1 (optimised)); the approved `PatelShop.unity` is untouched. Studio job 20261216-102235-check: 23/23 play checks. Measured mesh cost: near 32,068 triangles / 22 draws (48,251 / about 700 estimated before); beyond 28 m 9,454 / 6; 32 m 2,850 / 2; 90 m 276 / 1. Opened or moved things draw on their own again. Triangle target 22-25k was NOT met (shop goods are most of the rest). Not yet seen in Unity with graphics, FPS not measured. Source: Refine/pack.py, PatelShopPack.cs, PackedParts.cs. Waits for the play-test; nothing committed; no go yet for the other designs.

**2026-12-16 showers, on his yes:** the two shower sets (with geyser and drain) stood 0.76 m off the wall in the approved model; `tools/showers.py` fixes them to the tiled wall behind, nothing else changed. Order if rebuilt from scratch: `refine.py`, `tools/showers.py`, `pack.py`, `export.py` (on Packed). Files from before: `Build/backups/patel-before-showers-2026-12-16/`.
