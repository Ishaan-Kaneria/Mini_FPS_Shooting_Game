# Kesar civilian clothing v1

**Concept only, NOT approved, not integrated.** Nothing here is in `Assets/`, Unity, Blender or the rule catalogue, and
no approved model is changed. These are the first drawings toward NPC-002 ("two NPCs who share a base model look
different through clothing, hairstyles, accessories, uniforms and colours"; approved, milestone M7, not implemented).
Under the scope guard (PROTOTYPE-004/005) this is recorded design, not built work.

Open [review.html](review.html) to see every sheet on one page.

| Sheet | What it shows |
|---|---|
| [clothing_traditional.svg](clothing_traditional.svg) | Kurta + pajama; elder in dhoti, kurta and shawl; lungi + half-sleeve shirt; saree (nivi drape); salwar kameez + dupatta; elder in a cotton saree and shawl |
| [clothing_work_and_future.svg](clothing_work_and_future.svg) | Two shopkeepers (kirana and counter), two students, a fitter/mechanic, a courier |
| [clothing_colours.svg](clothing_colours.svg) | The NPC-002 palettes as they are in `WorldSettings.json`, nine proposed additions, and the police-colour conflict |
| `draw_clothing.py`, `figure.py` | Generate the SVGs (plain Python; writes only in this folder) |

## Direction

The cuts are Indian and everyday; the year ~2300 shows in the **cloth and the small tech**, not in costume:

- cool-weave shell jackets with vent panels for the basin heat;
- teal piping and a small light on a few pieces;
- a "ledger tag" (data pocket) on a shopkeeper;
- a scanner pocket on an apron.

Teal stays an accent, as on the station and the police. No civilian piece uses the police combination: indigo over
indigo, saffron flashes and a cap band.

## Outfits mapped to the approved bodies

Bodies: MaleA (1.67 m, average), MaleB (1.70 m, athletic), FemaleA (1.65 m, long hair) and FemaleB (1.67 m, ponytail,
athletic), from `CharacterApproval/KesarCitizens_v1`. Each outfit is drawn on the body it fits best, but all of them can
be refit to the other body of the same sex (Fit surface, weight transfer, hidden-skin removal, fresh LODs, as in
`Rig_and_clothing.md` "Wardrobe").

| Outfit | Drawn on | Also fits | Layers (replaces citizen Top / Trousers / Shoes) | Default colours (NPC-002 hex, or a proposed addition) |
|---|---|---|---|---|
| Kurta + pajama | MaleA | MaleB | knee kurta with side slits (Top), pajama (Trousers), chappals (Shoes) | off-white `#F2EFE6`, cream `#E9DFC8`, zari trim `#B8913A`* |
| Elder: dhoti + kurta + shawl | MaleA | MaleB | short kurta (Top), dhoti (Trousers, mid-calf, front pleats), shawl (rigid on Spine2), chappals, stick prop | unbleached `#D9CBB0`*, off-white, stone grey `#8C8C88`, maroon edge `#7A2E36` |
| Lungi + half-sleeve shirt | MaleB | MaleA | shirt (Top), lungi tube (Trousers slot, ankle length), gamchha (rigid on the shoulder), chappals | terracotta `#B5654A`, indigo-dye checks `#3E6FA6`* |
| Saree (nivi drape) | FemaleA | FemaleB | blouse (Top), pleated skirt (Trousers slot), pallu (rigid on Spine2 / left shoulder), chappals | peacock green `#1F6E5A`*, sindoor red `#A23B2C`*, zari `#B8913A`* |
| Salwar kameez + dupatta | FemaleB | FemaleA | kameez (Top), salwar (Trousers), dupatta (rigid on Spine2), chappals | plum `#5D4A7A`, cream `#E9DFC8`, turmeric `#E3B23C`* |
| Elder: cotton saree + shawl | FemaleA | FemaleB | as the saree, plus a shawl | off-white, maroon border, sage `#C4C9A0`, olive edge `#6B7343` |
| Shopkeeper (kirana) | MaleA | MaleB | short kurta (Top), bandi waistcoat (merged into Top), trousers, chappals, ledger tag (texture) | cream, olive `#6B7343`, mustard trim `#C99A2E`, khaki `#9C8A67` |
| Shopkeeper (counter) | FemaleA | FemaleB | block-print kurti (Top), pants, apron (merged into Top), chappals | block print (cream, terracotta, teal green), taupe `#6E6A5E`, teal green `#4E7F78` |
| Student | FemaleB | FemaleA | kurti + cropped shell jacket (Top), leggings, sneakers, bag straps | sky `#8FB3D9`, black `#1F1F22`, cool-weave `#C8D2CF`*, teal piping |
| Student / young worker | MaleB | MaleA | tee + Vara shell jacket (Top), cargo trousers, sneakers, bag straps | off-white, teal green `#4E7F78`, denim `#3D5A80` |
| Work wear (fitter, mechanic) | MaleB | MaleA | coverall top + trousers (Top + Trousers, one colour), tool belt, boots | slate `#5A5C60`, mustard seams, reflective band |
| Courier / delivery | FemaleB | FemaleA | tee + jacket (Top), cargo, sneakers, bag straps | charcoal `#2B2B2E`, mustard `#C99A2E`, dark olive `#33402E` |

\* proposed addition, not in the rule data.

## Colours

The NPC-002 palettes in use (`Assets/Resources/WorldSettings.json`, read only):

- **Shirts (14):** `#F2EFE6` `#E9DFC8` `#8FB3D9` `#2F3F66` `#7A2E36` `#6B7343` `#C99A2E` `#8C8C88` `#2B2B2E` `#B5654A`
  `#4E7F78` `#D8B4B8` `#5D4A7A` `#C4C9A0`.
- **Trousers (8):** `#2A3550` `#1F1F22` `#5A5C60` `#9C8A67` `#3D5A80` `#4B3A2C` `#6E6A5E` `#33402E`.

Proposed additions for traditional cloth, his choice:

| Hex | Name | Use |
|---|---|---|
| `#A23B2C` | sindoor red | |
| `#1F6E5A` | peacock green | |
| `#E3B23C` | turmeric | |
| `#6A2C5A` | jamun | |
| `#D9CBB0` | unbleached cotton | |
| `#B8913A` | zari gold | trim only |
| `#3E6FA6` | indigo-dye blue | |
| `#C8D2CF` | cool-weave grey | |
| `#2E8084` | Kesar teal | accent only |

**Police conflict.** Civilian shirt `#2F3F66` is almost the police concept's shirt `#2E3B66`, and civilian trousers
`#2A3550` are near the police trousers. The options are written up in `../PoliceUniform_v1/README.md`. Changing the people
palette is his decision through the rule data, not something to change here.

How colour reaches a garment: the same per-renderer seed system as today (`KesarCitizen.Dress`, palette indices sent to
the shader). Garment maps stay mostly grayscale with the colour on the material (the project's texture rule). Borders and
prints are mask areas with a second palette index. Fixed details such as zari or block print are small areas in the
body's wear atlas.

## Budget notes (estimates, not measurements)

| Item | Proposal |
|---|---|
| Triangles | each outfit within ±10 % of the citizen per level (LOD0 17.3k, LOD1 7.2k, LOD2 2.6k, LOD3 0.74k). Garments replace the citizen pieces, and the skin under them is deleted, so long garments (saree, lungi, long kurta) often come out **cheaper** |
| Drapes (pallu, dupatta, shawl, gamchha) | rigid-skinned to Spine2 or a shoulder, about 150-400 triangles at LOD0, merged into the Top mesh. **No cloth simulation** (phones, 30 fps) |
| Materials | the same 3 per body (skin, wear, trim) |
| Textures | an outfit's map is a 512² wear map (`ASSET_OPTIMIZATION.md`: ordinary NPCs 512). Several outfits for one body could share one 1024² atlas if he prefers fewer files; to measure |
| Elders | grey hair by a hair-tint value on the existing hair (a proposed shader bit), not a new hair mesh; the stick sits on the existing Grip marker |
| Renderers at LOD0 | at most 8, as now; LOD1-3 stay one merged mesh |

## Risks (for the later Blender step)

- **Skirts in motion.** The approved FemaleB's skirt "failed a high kick" (`KesarCitizens_v1/README.md`). The saree, the
  lungi and long kurta hems need a walk, run, flee, stumble and floor-sit test (NPC-009 reactions). The fix is
  hips-and-legs weight blending on the skirt, with no new bones. Civilians in saree or lungi don't kick.
- **The pallu and dupatta are rigid.** They won't swing, which is fine at a distance and stiff close up. A one-bone
  sway, driven in code as the head already is, is a possible later step.
- **Sandals** show the feet: the feet come back from the Fit surface (Wardrobe step 2).

## Approval images still needed (later, only when he allows the runs)

1. Per outfit, on its body: front, side and back, as `MaleA_Views.jpg`, in Blender with the citizen review renderer, on a copy.
2. LOD sheets per outfit, with the hem and drape edges shown.
3. Motion frames for the skirts and drapes (walk, run, flee, sit on the floor), as `MaleA_Action.jpg`.
4. A line-up: twelve outfits plus two police concepts at eye height and at 25 m, so the outfits read as different people
   and nobody reads as an officer.
5. Street context: a few outfits in the Kesar bazaar at day and dusk (Unity `CaptureViews`, much later, after integration).

Graphics work stays on the laptop at a time he picks.

## Open questions for Ishaan

1. Which outfits are in the first wardrobe (the demo needs only a few)?
2. Accept the proposed traditional colours, or stay with the 14 + 8 in the rule data?
3. How futuristic should it be: only cloth and small tech as drawn, or bolder 2300 silhouettes?
4. Should elders get grey hair through a tint (needs a shader bit)?
5. The navy overlap with the police uniform (see above).

## Sources and originality

All drawings were written by hand as SVG in this session. They show common traditional garment shapes (kurta, saree,
salwar kameez, dhoti, lungi, bandi, dupatta, gamchha), which aren't anyone's design. No brand, pattern or costume design
was copied.
