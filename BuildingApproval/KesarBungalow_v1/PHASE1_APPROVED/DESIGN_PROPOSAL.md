# Kesar Bungalow v1: Phase 1 proposal

Status: **awaiting approval (checkpoint 1)**. Nothing has been modelled. No Unity file was touched.

## 1. Purpose

A detached, walled, single-family bungalow for **Kesar** (Sura's dusty start city): a fully explorable interior, the kind
of house the player's family could own (the first playable wakes at home), and a reusable archetype for a street of
similar plots. Life-sim use: sleep, cook, wash, store, park, receive visitors, sleep on the terrace in summer. Action use:
two exits (front and kitchen back door), a service passage round the house, a stair to an open roof, sight lines through
the court.

## 2. What the references teach

| Reference | Takeaway used |
|---|---|
| **Shoonya House**, Deesa (BandukSmith Studio, photos Vinay Panjwani) | Modest G+1 on a small plot at a dusty town edge. Car bay behind a solid gate, entrance verandah, one open living-dining-kitchen band, kitchen store and utility, ground-floor bedrooms, a stair to an upper bedroom, lounge and **open roof terrace with a steel canopy and swing**. Lime-plastered terracotta, a brick jali. |
| **Verandah House** (Studio PPBA, photos Hemant Patil) | The **walled compound with a parking forecourt**, a verandah ring round a **central open court**, small planted side courts, store, powder room and utility by the kitchen, a roof terrace. **0.23 m brick walls.** |
| **House of Seven Courts**, Mehsana (PVDRS, photos Vinay Panjwani) | **Published room sizes** (the confirmed proportions below), a 2.1 m circulation spine, the entrance porch and approach wall, solid east and west walls for a hot dry climate. |
| **Mehul Patel Residence**, Ahmedabad (Groundwork Architecture, photos Murtaza Gandhi) | Terracotta jali screens, exposed brick and concrete, a court tied to the living room. |
| Bundeena v1 (the existing Codex study) | The method: a plan-based reconstruction with a gate, setback, path, landing, a hideable roof and furniture for scale. Its timber, coastal Australian typology is not Kesar's. |

The common Indian bungalow pattern across them: **compound wall + vehicle gate + wicket gate -> front garden and car
porch -> raised plinth with a covered verandah (otla) -> living (front, public) -> dining at the centre -> kitchen at the
back with store and an outdoor wash/utility -> bedrooms with attached baths on the quieter side -> a stair to an upper
floor and a usable roof terrace with the water tank.** An internal open court for light and air in a dusty, hot climate.

## 3. Proposed design

Drawings: `PLANS/01_site_plan.png`, `02_ground_floor.png`, `03_first_floor.png`, `04_roof.png`, `05_section.png`.
Numbers: `PLANS/layout.json` (the single source; the Phase 3 Blender script will read it). Checks:
`REPORTS/plan_checks.md`.

**Plot 15.0 x 24.0 m (360 m²)**, close to the common Indian 50 x 80 ft bungalow plot. Street to the south of the
drawings (-Y). G+1 with an accessible roof. Ground floor enclosed 132 m², first floor 76 m², total about 208 m² (FAR
0.58), house footprint 43% of the plot.

- **Site:** 1.5 m front wall (0.9 m solid + 0.6 m grille, so the street sees the house) and 1.8 m side and rear walls;
  a 3.6 m sliding vehicle gate and a 1.0 m wicket gate; a 1.2 m path, 5.1 m long, to three steps onto the verandah;
  a 4.0 x 6.0 m car porch with a canopy (2.7 m soffit); a front garden with a neem; 2.0 m side strips (west garden,
  east service passage that loops to the rear yard); rear yard with a covered utility/wash, drying yard and a tree.
- **Ground floor (+0.45 plinth):** entrance verandah (otla) 6.5 x 2.0 with a swing -> 1.2 m double main door -> foyer
  / dust lobby -> living 4.5 x 4.5 (front), hall -> **open court 3.0 x 3.0** with a gallery round it -> dining 4.0 x 3.5
  -> kitchen 4.0 x 4.0 with a store and the back door to the utility. Bedroom 1 (elders) 4.5 x 4.5 with bath 2.5 x 2.0 at
  the front; bedroom 2 4.0 x 3.0 and a common bath at the back. Dog-leg stair 2.5 x 3.5 off the gallery.
- **First floor (+3.45):** family lounge 4.5 x 4.5 with a balcony over the verandah, a study nook, master bedroom
  4.5 x 4.5 with bath, a gallery with a railing round the court void, two open terraces (about 62 m²) over the kitchen
  wing and bedroom 2 (the summer sleeping terrace).
- **Roof (+6.45):** roof terrace behind a 1.1 m parapet, the stair cabin (mumty) with the water tank above it.

### Dimensions and confidence

| Item | Value | Basis |
|---|---|---|
| External wall | 0.23 m | **Scaled** (Verandah House) and the Indian 9-inch brick standard |
| Internal partition | 0.115 m | Estimated (half brick); may become 0.15 m for game collision |
| Plinth | 0.45 m, 3 risers of 0.15 | Estimated, common practice (dust and flood) |
| Floor to floor / slab / clear | 3.0 / 0.15 / 2.85 m | Design choice: the material library's 3.0 m storey; above the 2.75 m reported minimum. Shoonya scales at 3.7 / 3.2 |
| Lintel (door and window head) | 2.1 m | Estimated, common practice |
| Window sill | 0.9 m | Estimated |
| Main door | 1.2 m double leaf | Design choice |
| Room doors / wet-room doors | 1.0 / 0.9 m | Design choice for the NPC agent (needs more than 0.9 m) |
| Vehicle / wicket gate | 3.6 / 1.0 m | Estimated |
| Gate to main door | about 8 m walked (5.1 m path + steps + 2.0 m verandah) | Design; Shoonya's car bay scales at 6.3 m deep |
| Passage, gallery | 2.0, 1.5 m | **Confirmed** proportion: Seven Courts' passage 2.1 m |
| Living 4.5 x 4.5, dining 4.0 x 3.5, kitchen 4.0 x 4.0 | | Design, between Shoonya (scaled) and Seven Courts (confirmed 5.7 x 5.4, 4.2 x 5.4, 5.4 x 4.5) |
| Bedrooms 4.5 x 4.5, 4.0 x 3.0 | | Design; Seven Courts bedrooms 4.2 x 5.4 (confirmed) |
| Baths 2.5 x 2.0, common 1.5 x 3.0 | | Design; Seven Courts baths 2.0 x 3.4 (confirmed) |
| Court | 3.0 x 3.0 m | Design; Seven Courts' small courts 2.1 x 2.1 to 2.1 x 5.4 (confirmed) |
| Stair | 18 risers of 0.167, treads 0.27, flights 1.2 m wide, 1.1 m landing | Design; within the reported NBC limits (riser at most 0.19, tread at least 0.25) |
| Parapet | 1.1 m | Estimated |
| Compound walls | 1.5 front, 1.8 sides and rear | Estimated |
| Plot 15 x 24 m, setbacks 6.0 front, 4.0 rear, 2.0 sides | | Estimated typology (local bye-laws not read) |

### Checks already run on the layout (`REPORTS/plan_checks.md`)

Using the real controller sizes: player capsule radius 0.3 m, height 1.63 m, step 0.35 m; NPC NavMesh agent radius
0.4 m, height 2.0 m. **All 41 spaces are reachable from the street** (stairs included); **every opening passes for the
player and the NPC agent** (narrowest 0.9 m against 0.9 m needed for the agent: wet-room doors are tight but legal);
every habitable room meets the reported 9.5 m² / 2.4 m minimum; the stair fits its 3.5 m box; plinth risers are under
the step offset. These are plan checks, not Unity tests: nothing has been tried in the game.

## 4. Kesar, about 2300: design direction (after layout approval)

The game's own rule is that a building shows the history of its place. So the bones are a believable present-day Gujarati
bungalow that has **survived and been retrofitted for generations**; the future is added, not designed in:

- **Dust:** the foyer becomes a two-door dust lobby; fine mesh or a retractable screen over the court (as in Ahmedabad's
  Ishtika House); steel shutters outside the windows; jali screens on the west.
- **Energy and water:** a solar canopy on steel posts over the roof terrace (echoing Kesar's solar yard and Shoonya's
  roof canopy); an atmospheric-water unit beside the tank; a charge post in the car porch; bolted-on cable trays.
- **A society that lives by hearing:** tactile strip from the wicket gate to the door; a gate chime and a door voice-box;
  the swing and courtyard as sound spaces.
- **Look:** lime-plastered terracotta and ochre with exposed brick (Shoonya, Verandah House), concrete slab edges, dust
  staining low on every wall; the shared material library (brick, plaster, concrete, metal) and tints, not unique textures.

## 5. Budget plan (provisional targets, to be measured)

Target: **furnished bungalow 5,000-12,000 triangles**. First estimate for the Phase 3 blockout: structure about 3,800
(walls with real openings, slabs, parapets, stairs, about 18 windows, 16 doors, compound wall, gates, porch), furniture
about 3,600 (about 45 simple pieces), vegetation about 1,000, utilities about 500: **about 8,900**. About 10 flat
materials. Repeated parts (windows, doors, chairs, beds, railings, balusters) as shared meshes; doors and gates stay
separate objects on hinge pivots (never merged).

## 6. Open questions for you

1. **Which house is this:** the player's family home (story-specific, built once) or a reusable Kesar archetype for a
   street of plots? It changes how much is customised versus modular.
2. **Size:** 15 x 24 m (360 m², 3 bedrooms, G+1) as proposed, or a tighter 12 x 18 m (about Shoonya's size, 2
   bedrooms) that packs denser streets and costs less per house?
3. **The open court:** keep it (light, air, identity, sight lines; more walls) or replace it with a covered double-height
   hall (cheaper)?
4. **Year:** your brief says about 2200; `GAME_VISION.md` and `STORY.md` say about 2300. Which is right?
5. **Compound wall:** see-through grille above 0.9 m (proposed) or fully solid (more private, Shoonya-like)?

## 7. Known limits of this phase

- Code figures come from secondary summaries, not the BIS text; bye-law setbacks were not read.
- Verandah House's scaled size disagrees with its published plot area; its numbers are indicative only.
- No street, neighbour or orientation is fixed yet (sun direction, Vaastu entrance direction: open).
- The plans are schematic (wall centre lines, no furniture, no windows drawn); Phase 2 resolves walls, windows and
  furniture clearances before any Blender geometry.
