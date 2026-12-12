# Kesar Building Set v1: Phase 1 proposal

Status: **awaiting approval (checkpoint 1)**. Nothing is modelled; no Blender file, no Unity file, no Studio job. This
set sits beside the Kesar Bungalow (family home), which another session is taking through Phase 2 and 3; nothing here
changes it. Confidence marks: **C** confirmed (published drawing or text, or the CGDCR regulation), **S** scaled (measured
from a published drawing with a scale bar), **E** estimated or design choice.

## 1. Purpose

Kesar's map (`Build/Views/earth-concept/claude-references/03-kesar.png`) names its districts: the Family Home
neighbourhood, Row houses by the Solar Yard, Mill tenements, the Spice Arcade and Scrap shops bazaar, the Night Market and
the Old Stepwell core. The bungalow covers one family home. This set proposes **six more types** so those districts can be
built from real, enterable buildings rather than one house repeated: different wealth, density, age and street
relationship, all on the same modules. Every type is meant to be walked into through its real entrances (no player-facing
teleports), and each has its life-sim use (home, shop, work, neighbours) and its action use (two exits, stairs, roofs,
sight lines).

## 2. What the references teach

| Reference | Lesson used |
|---|---|
| **Linear House**, Mandvi, Kutch (The Company of Design) | Gujarat's own **live-work shop-house**: shop at the street front, raised on steps; the home runs behind and above; a court at the back; a terracotta jali to the street. Inner width scales at about 4.0 m (S; published 3 m: conflict), shop about 5.9 m deep (S). |
| **Compact House**, Belagavi (Rahul Pudale Design) | The key rule for a shop below a home: **separate street doors**, the home's own stair; shop and home never share a room (C, from the plans). |
| **300 Square Feet House**, Tiruchirappalli (HnP) | Shops below homes on a 3.66 x 6.71 m plot (C): raised entry platform, a common stair beside the plot, folding shutters, a roof terrace for drying and kites. |
| **A Modest House in a Pol**, Ahmedabad (inpractice) | A pol house today: 9.1 x 4.6 m (S), entry plinth (otla), one straight stair on the back wall, skylight, terraces; lanes 2.7-5 m (S) opening onto a small square with a chabutro. |
| **Yamane, pols of Ahmedabad** (paper) | The **hierarchy**: lane - gated khadki cluster round a shared court - house: **otla - entry - chowk - parsal - ordo**, more private inward (C). |
| **MANDVI House**, Kutch (SPASM) | Courtyard house with a **front entrance and a rear (service) entrance**, staff room and toilet, puja room, kitchen at the back (C, from the legends). |
| **HS House**, Ahmedabad (Studio Saransh) | Row house between two party walls: about 6.2 m wide (S); **parking forecourt 4.8 m deep** (S) behind the gate; entrance, vestibule, a **light well** mid-plan, back garden; stair flight about 1.0 m (S). |
| **Keshav Lakshmi House**, Ahmedabad | Two floors added on an old ground floor: the believable way Kesar's buildings grew over generations. |
| **Cotton Chawl**, Ahmedabad, 1935 (Morwal paper) | Mill workers' chawl: **three storeys; one room 3.6 x 4.5 m + kitchenette 3.6 x 3.0 m per home; homes face each other across a court; a shared veranda about 0.9 m wide that is the real living space** (C). |
| **Bungalow references** (Shoonya House, Verandah House, Seven Courts, Mehul Patel) | Compound wall + vehicle gate + wicket gate, front garden, car bay, otla verandah, open court, roof terrace with canopy (see `KesarBungalow_v1`). |
| **Gujarat CGDCR 2017** (regulations) | The numbers in section 4, confirmed from the official text. |

Patterns that run through all of them and shape the set:

- **Entrances.** Detached houses: a vehicle gate plus a separate pedestrian wicket, a path, steps up the 0.45 m plinth to
  an otla verandah, then the main door. Attached houses and pols: the otla sits right on the lane or khadki court and is
  the family's outdoor room. Shop-houses: **two doors on the street**, the wide shutter of the shop and the narrow door of
  the home stair.
- **Service access.** Every type has a second way in for goods, water, waste and staff: a side passage (detached), a back
  door to the rear yard (row house), a back lane with a goods door (shop-house, arcade block), a sweeper's door behind the
  shared toilets (chawl).
- **Courts and light.** An open court or light well in almost every plan, from the 3 x 3 m bungalow court to a 0.8 m
  slot in a row house; in the pol it is the chowk at the heart of the house; in the chawl it is the street of the block.
- **Stairs and roofs.** Stairs stack to an accessible roof with a stair cabin (mumty) and the water tank; roofs are used
  (sleeping in summer, drying, kites in January). The pol keeps tiled pitched roofs over the front and an open agashi at
  the back.
- **Interiors.** Public to private from the street inward: otla, living or parsal, then kitchen and bedrooms; wet rooms
  stacked; kitchens at the back by the service door.

## 3. The proposed set

Plans, sections and checks per type: `<Type>/PLANS/*.png`, `<Type>/REPORTS/plan_checks.md`. All six pass the plan checks
(every space reachable from the street; every opening passes the player; stairs fit their boxes within CGDCR Table 13.2;
rooms meet the reported NBC minimums); the one standing warning is the NavMesh bake radius (open question 4).

| | Type | District | Plot | Storeys | Homes / shops | Enterable |
|---|---|---|---|---|---|---|
| A | Kesar Bungalow (other session) | Family Home | 15 x 24 m | G+1 + roof | 1 (3 bed) | all |
| **B** | **Two-Bed House** | Family Home streets | 12 x 18 m (216 m²) | G+1 + roof | 1 (2 bed) | all |
| **C** | **Row Houses** (terrace of 4) | Row houses | 4 x 6.0 x 18.5 m | G+1 + roof | 4 (2 bed) | yards, roofs; 2 interiors (Q3) |
| **D** | **Shop-House** | Spice Arcade, Scrap shops | 6 x 16 m (96 m²) | G+2 + roof | 1 shop + 1 home (2 bed) | all |
| **E** | **Arcade Block** | Spice Arcade (main bazaar) | 20 x 16 m (320 m²) | G+2 + roof | 4 shops + 4 flats (2 bed) | arcade, shops, core, roof; 1 flat per floor (Q3) |
| **F** | **Pol Khadki** (3 houses + gate + court) | Old Stepwell core | 16 x 20 m (320 m²) | G+1 + agashi | 3 (1-2 rooms + parsal) | gate, court, otlas; middle house (Q3) |
| **G** | **Mill Chawl** | Mill tenements | 26 x 32.5 m (845 m²) | G+2 + roof | 36 one-room homes | court, galleries, stairs, wash block, roof; 3 homes (Q3) |

### B. Two-Bed House (the smaller layout kept apart from the bungalow, as asked)

Shoonya-sized (its plot is 203 m², C). 1.5 m front wall with a 3.0 m sliding car gate and a 1.0 m wicket; 1.2 m path;
4.5 x 5.0 m car bay under a pergola; a 1.5 m **service passage** down the east side from the car bay to the rear yard
(wash, tank, line). Plinth 0.45 with three risers to a 7.5 x 1.8 m otla; main double door to an open living-dining room
(7.5 x 4.2); bedroom 1 (elder, 3.0 x 4.5) with its own bath on the ground floor; kitchen (4.0 x 3.5) with a door to the
rear yard; a back lobby with the common bath, utility and the back door. Dog-leg stair (1.05 m flights) to bedroom 2
(master, 4.0 x 5.0), bath 2, and a 7.5 x 4.5 m front terrace under a steel canopy (the Shoonya roof); roof terrace above
with the mumty and tank. Footprint 46% of the plot, about 127 m² enclosed.

### C. Row Houses (four attached units, the Row houses district)

Each unit sits on a **6.0 x 18.5 m sub-plot** (111 m², C rule: at least 40 m² and 3 m wide) with a **5.0 m front yard**
(gate 2.6 + wicket 1.0, room for one car; C rule: front margin at least 2.0), a 6.0 x 11.0 m house (**59.5% coverage**, C
rule: at most 60%) and a **2.5 m rear yard** (C rule: at least 2.5). G+1 + roof (C rule: at most G+2 and 10 m). Ground:
otla, living (6.0 x 3.5), a full-width hall at the stair foot, dog-leg stair, WC + bath, a 1.0 m passage past a 0.8 m light
slot to the kitchen-dining (3.8 x 2.9) and the back door. First: balcony, bedroom 1 (6.0 x 3.5), landing, bath, bedroom 2
(3.8 x 2.9). Units mirror in pairs (light slots pair into one 1.6 m court; stairs meet back to back), so one unit design
and its mirror build the whole terrace. A row of 10 would need a 5 m open gap (C rule, for when streets are laid out).

### D. Shop-House (dukaan below, ghar above): the bazaar unit

A 6 m frontage (between the Linear House's 4 m, S, and the Compact House's 6 m, C). From the street: three steps to a
1.0 m otla under a chajja; a **3.4 m rolling shutter** into a 3.8 x 6.8 m shop with a WC and a 6.0 x 2.4 m godown
behind; **a separate 1.0 m home door** beside the shutter into the home's own entrance and dog-leg stair (shop storey
3.3 m, E). First floor: living-dining (3.8 x 6.8) over the shop with a balcony on the street, bath, kitchen at the back.
Second floor: two bedrooms off a 1.2 m passage, bath, prayer room and store, balcony. Roof terrace with the mumty and tank
(kites, drying). **Service**: a goods door from the godown to a rear yard (tank, meters, bins) and a 1.2 m back gate on a
3 m back lane. Attached on both sides (party walls) so a street of them is one asset repeated with different shop fit-outs.

### E. Arcade Block (shops below, flats above): the Spice Arcade

A G+2 block on the main bazaar behind a **2.4 m public arcade** (E; continuous covered frontage, steps and a 1:12 ramp
from the street). **Four shops** (4.35 x 6.6 m, shutters 3.4 m) each with a goods door to a **service yard** on a 4 m
service lane (meters, bins, battery room, deliveries). Between the shops a **residents' lobby** (1.2 m double door) and a
**common dog-leg stair** of 1.25 m flights (C: Dwelling-3 needs 1.2 m, tread 0.25, riser 0.18; ours 0.164-0.167) up to two
landings per floor, each serving **two two-bedroom flats** (living 5.1 x 3.6 with a balcony over the arcade, bedroom 1
3.6 x 3.6, bedroom 2 3.6 x 3.0, kitchen 2.3 x 3.0, bath 1.6 x 3.0, inner lobby). A **shared roof terrace with no
partitions**, reached by the common stair (C: CGDCR 13.1.12). Kesar's counterpart of the Desert arena's mixed-use block
(`DesertMixedUse`, Middle Eastern look): it can reuse that block's export and audit pipeline, not its look.

### F. Pol Khadki (three pol houses round a gated court): the Old Stepwell core

From a 3 m lane, a **1.8 m double gate** in a 2.0 m covered gateway opens into a 16 x 4.5 m **khadki court** with a
chabutro and a hand pump (C sequence; dimensions E). Three narrow, deep houses (5.3 x 13 m each, E; the inpractice house
is 4.6 m wide, S) face it, each **otla - delo (entry) - chowk (2.9 x 2.6 open court with a 1.2 m side gallery) - parsal
(5.3 x 3.0) - ordo (2.8 x 4.4) + rasodu (kitchen) + bath** at the back. A straight 1.1 m stair rises from the parsal to a
front room over the otla (a jharokha window on the court), a gallery round the chowk void, an upper room and the **agashi**
(open roof terrace) over the back rooms. Front roofs are **tiled and pitched** (ridge about +8.0, E), not walkable,
guarded. The neighbours behind the gate are blank walls (scenery).

### G. Mill Chawl: the Mill tenements

Two G+2 bars facing each other across an **8.0 x 21.6 m court** (C arrangement; court size E), entered by a 3.0 m
double gate from the street through a front yard (bicycles, tap). Each bar has six homes per floor of **one room 3.6 x 4.5
m + kitchenette 3.6 x 3.0 m** (C), each with a 1.0 m door and two windows on a **1.5 m gallery** (the historical veranda is
0.9 m, C: see open question 2). A landing and a dog-leg stair (1.25 m flights) at the far end of each gallery; a **shared
wash and toilet block** closing the court (the historical arrangement; per-home wet corners are the 2300 retrofit); a
sweeper's door behind it to a rear service strip. Common roofs for drying and summer sleeping. 36 homes: the poorest NPC
households, many neighbours visible at once.

## 4. Dimensions and confidence

| Item | Value | Basis |
|---|---|---|
| Plinth | 0.45 m as 3 risers of 0.15 | **C** CGDCR Part III 13.1.5 (minimum 0.45) |
| Floor to floor, homes | 3.0 m | **C** minimum 2.9 (13.1.7); 3.0 is the material library's storey (E) |
| Floor to floor, shops | 3.3 (D), 3.6 (E) | **E**; at least 2.9 (C) |
| Clear height, verandah, bath, passage, store, stair cabin | at least 2.1 m | **C** 13.1.7 |
| Parapets and rails | 1.15 m, perforations at most 0.15 m | **C** 13.1.11 (the bungalow's Phase 1 used 1.1) |
| Guard collider above every barrier | to 2.0 m above its floor | **E** from the player's 1.5 m jump (`PlayerMotor.jumpHeight`) + 0.35 step; the bungalow session's convention |
| Compound walls | 1.5 m on the road (0.9 solid + grille), 1.8 m elsewhere | **C** maximums, Table 13.1 |
| Gates | open inward or slide; never outward onto the road | **C** 13.1.1 |
| Stairs, houses and row houses (DW1/DW2) | flight at least 1.0, tread at least 0.25, riser at most 0.20 | **C** Table 13.2; ours 1.05-1.1 / 0.25-0.27 / 0.165-0.167 |
| Stairs, flats (DW3) | flight 1.2, tread 0.25, riser 0.18 | **C** Table 13.2; ours 1.25 / 0.27 / 0.164-0.167 |
| Corridors (not DW1) | 1.2 m up to 15 m long, 1.5 m up to 24 m | **C** Table 13.3; chawl gallery 1.5 (21.6 m long) |
| WC | at least 0.9 m² | **C** 13.9.1 |
| Row house sub-plot, frontage, coverage, margins, height | at least 40 m², 3 m, at most 60%, front 2.0 / rear 2.5, G+2 at most 10 m, 5 m gap per 10 houses | **C** CGDCR Part II 6.13.1 |
| Chawl home | room 3.6 x 4.5, kitchenette 3.6 x 3.0 | **C** Cotton Chawl (Morwal) |
| Chawl veranda | historical 0.9 m; proposed 1.5 m | **C** / **E** (Q2) |
| Row house plot width, parking depth | 6.2 m, 4.8 m | **S** HS House |
| Shop depth on a narrow plot | about 5.9 m | **S** Linear House |
| Pol house footprint, lanes | 9.1 x 4.6 m; lanes 2.7-5 m | **S** inpractice |
| Habitable room, kitchen, bath + WC minimums | 9.5 m² / 2.4 m, 5.0 m² / 1.8 m, 2.8 m² | **reported** NBC 2016 (secondary sources, not the BIS text) |
| Doors | main 1.2 (double), rooms 1.0, wet 0.9, shutters 3.4, home door 1.0, goods 1.2 | **E** |
| Entrances of buildings other than Dwelling-1 & 2 (D, E) | at least 0.9 m clear, threshold step at most 12 mm; access ramps at most 1:12 | **C** 13.1.6 and the access-path rules of 13.1; the arcade's lobby and shop doors are level with the arcade, which the street reaches by steps and a 1:12 ramp |
| Plots B-G, shop and arcade depths, court sizes, pitched roof rise | as in section 3 | **E** |
| External / internal walls | 0.23 / 0.115 m | **S** Verandah House / **E** (the bungalow's values) |

## 5. Shared modules (one kit for the bungalow and all six)

Doors (1.2 double, 1.0, 0.9) on hinge pivots; rolling shutter 3.4 (new); gates (sliding car gate, wicket, double khadki
gate, chawl gate); window and vent modules; jali panels; railing and parapet bays at 1.15 m with their guard colliders;
the otla plinth and step kit (0.15 risers); dog-leg stair kit at 3.0 / 3.3 / 3.6 m rises, and a straight kit for the pol;
mumty + water tank; steel canopy; compound wall bays (0.9 solid + grille, 1.8 solid); chajja and arcade bay; tiled roof
bay. Shared furniture: the bungalow's beds, charpai, cupboards, kitchen counters, WC and basin, plus shop counters,
shelving and a shopfront sign board (new). Repeated units (row-house unit and mirror, chawl home, pol house, flat) are one
mesh set each, instanced.

## 6. Kesar, about 2300: direction (after layout approval)

Same rule as the bungalow: believable present-day Gujarati bones that have been lived in and retrofitted for generations.
Bazaar: e-paper signboards over painted ones, shutter motors, cable trays, a sound beacon at each shop door (a society
that lives by hearing); arcade with solar film on its roof. Row houses: solar canopies on every roof, atmospheric-water
units, a charge post in each yard. Chawl: per-home wet corners bolted into the kitchenettes, gallery screens, a patched
mesh of cables and pipes, the shared block kept as a laundry. Pol: carved timber kept and repaired, tactile strips on
the lane, a gate voice-box at the khadki. Look: lime plaster in ochre and terracotta, exposed brick, dust low on every wall;
the shared material library, not unique textures.

## 7. Budget plan (provisional targets, to be measured in Phase 4)

| Type | Structure | Furniture (enterable parts) | Other | Target triangles | Notes |
|---|---|---|---|---|---|
| B Two-Bed | 3,000 | 2,800 | 700 | **about 6,500** | small house band 2,000-6,000 plus furniture |
| C Row Houses (4) | 4 x 1,800 | 2 x 2,200 | 600 | **about 12,200** | one unit + mirror, instanced |
| D Shop-House | 2,800 | 3,000 (incl. shop stock) | 300 | **about 6,100** | repeated along a street |
| E Arcade Block | 6,000 | 7,000 (2 shops, 2 flats) | 1,000 | **about 14,000** | medium commercial band 8,000-20,000 |
| F Pol Khadki | 5,500 | 2,500 (1 house) | 2,100 (gate, court, carving) | **about 10,100** | |
| G Mill Chawl | 9,000 | 2,700 (3 homes) | 2,300 | **about 14,000** | large: modular budget, doors and windows instanced |

Draw calls about 8-12 per type after a merge by material. Closed units keep doors shut and windows shuttered or curtained,
so no sealed interior is ever visible.

## 8. Open questions for you

1. **Which types go to Phase 2 first?** Recommended order: **D Shop-House** and **B Two-Bed** first (most reuse, fastest
   to fill streets), then C, E, F, G.
2. **Chawl gallery:** the historical 0.9 m (authentic; two NPCs cannot pass and the NavMesh agent barely fits) or
   **1.5 m** (CGDCR corridor rule, playable, still crowded)? Recommended 1.5 m.
3. **Closed units:** in multi-home buildings, enter only some homes (proposed: 2 of 4 row houses, 1 flat per floor, the
   middle pol house, 3 chawl homes), with the rest behind closed doors that read as locked, or every home open (higher
   budget, more NPC homes to furnish)?
4. **NPC navigation through doors** (affects the bungalow too): the project bakes the NavMesh with one agent type of
   radius **0.5 m** (`ProjectSettings/NavMeshAreas.asset`), so every door of 1.1 m or less would cut the NavMesh, which is
   every room door in this set and the bungalow. Options at integration: (a) a second agent type ("Resident", radius 0.3,
   as the town civilians already use) baked for interiors; this is a project setting and needs your OK; (b) widen every
   NPC route to 1.2 m clear; (c) NavMesh links through doorways. Recommended (a). Nothing changes before integration.
5. **Row house roofs:** separate (parapet + guard between units: no roof-hopping) or connected (rooftop chases along the
   terrace, fits the 35% action)? Recommended separate on the street side, with the guards removable later per mission.
6. **Bazaar street edge:** shop-houses and the arcade block on the street line with no front margin (the old bazaar
   predates the code; the code's new-build margins would apply only to new Kesar streets)? Recommended yes.
7. **Pol roofs:** tiled pitched roofs over the front (identity, not walkable) or flat roofs throughout (cheaper, walkable)?
   Recommended pitched.

## 9. Known limits of this phase

- Plan checks only. Nothing has been tried in Unity; collision, NavMesh and the walkthrough checks come at integration.
- NBC room minimums are reported from secondary sources; CGDCR amendments after 2017 were not checked.
- The Linear House's scaled width disagrees with its published 3 m; the Cotton Chawl paper gives both 87 and 68 homes.
- The Ahmedabad heritage trust's measured pol sheets could not be read (the host refuses automated download).
- Plans are schematic: wall centre lines, no windows or furniture drawn; Phase 2 resolves those for each approved type.
- The walkthrough build in the brief waits for Unity integration approval of at least one building (the bungalow first).
