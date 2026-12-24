# Gaming club: site comparison (checkpoint 1)

**Status 2026-12-24:** Ishaan provisionally approved **B, SLT-001631**. C (the Kesar Talkies, SLT-000011) is preserved
untouched for future development.

Agent 8, 2026-12-24. All facts are computed by `tools/site_facts.py` from the frozen M4 map
(`WorldPlan/export/m4_map.json`, tag `m4-approved`), `WorldPlan/export/g3a_streets.json` and
`Assets/Resources/KesarRoads.json`, all read-only. The numbers are in `sites.json`. Walking routes follow street centre
lines and the 3 m block lanes, so they are accurate to about 10 m. Nothing here moves a plot, road or id.

I started from the audit's survey (`Docs/direction/audit/UI_AUDIO_VENUES.md` section 3) and the club options in
`Docs/direction/ROADMAP_V2.md` (SLT-000011, SLT-000054, SLT-001629, SLT-001636). I then checked every vacant,
abandoned, development and ruin slot and every `design.D.closed-a` shop within 300 m of the home door.

## The three candidates

| | A: SLT-000054 | B: SLT-001631 (recommended) | C: SLT-000011 |
|---|---|---|---|
| Key | `lot:f.bazaar-w@240` | `inf:@381,602` | `slot.k.talkies-ruin` (fixed, named) |
| What it is now | the shared "Closed shop" design `design.D.closed-a` (a D Shop-House) | a WORLD-004 placeholder: vacant land, secured | a WORLD-004 placeholder: "Kesar Talkies (abandoned cinema)", secured |
| Plot | 16 x 6 m = 96 m2, 3 storeys, limit 12.5 m | 18 x 12 m = 216 m2 (turned about 12 degrees off the grid); M4 records no storeys or height limit | 50 x 45 m = 2,250 m2; no storeys or height limit recorded |
| Street access | its front is on **Manek Bazaar** (bazaar, 9 m), with 2 doors: the shop shutter and the home door. A rear yard opens to the back lane | the 12 m short side faces the block's **3 m pedestrian main lane**, 1.8 m from its centre. The lane is entered from **Vav Road** (residential, 12 m) at pol gate GTE-000012, or from Kansara Pol lane at GTE-000011. No vehicle reaches the door | 50 m of frontage directly on **Vav Road** (residential, 12 m); one entrance at the centre |
| From the home door (-4285, 1376) | about 347 m on foot (Desai ni Pol north, Vav Road east, Manek Bazaar south); 110 m straight | **about 243 m on foot** (Desai ni Pol north, Vav Road east for 50 m, the gate, then the lane south for 71 m); **58 m straight** | about 376 m on foot (Desai ni Pol north, Vav Road west); 303 m straight |
| Neighbours | party walls with SLT-000053 (tailor) and SLT-000055 (Ambika cloth shop and home); SLT-000052 sweets and SLT-000056 Vani electronics next to those; a garden (SLT-001642) behind | SLT-001640 courtyard 0.68 m behind; SLT-001630 vacant 0.92 m south; house SLT-001645 (B, IT couple) 1.8 m; SLT-001652 courtyard 3.3 m north; **playground SLT-001624 5.5 m across the lane** (the audit's recommended basketball court) | chawl SLT-000456 (G, three storeys) on its edge; courtyard SLT-001667 1.6 m; house SLT-001665 2.8 m |
| Floor plan | `svg/plan_A_SLT-000054.svg`: ground floor only | `svg/plan_B_SLT-001631.svg`: full measured plan | `svg/plan_C_SLT-000011.svg`: zoning only |
| What fits | 4 cabinets, a counter, a bench, the existing shop WC. No desks | **10 cabinets, 6 gaming desks, reception, refreshment counter, benches, 2 WCs (1 accessible), electrical room, store, emergency exit** | everything, with room for 12-24 cabinets and later use of the auditorium |
| Build cost | the smallest: a new D fit-out in an existing shell | medium: a new single-storey design (12 x 16.8 m shell) | the largest: a 50 x 45 m building, part ruin |

### A: closed shop on Manek Bazaar (SLT-000054)

**Advantages**
- It is on the busiest street, with a real shop front and room for a sign.
- The shell exists. Swapping one placement's design through `WorldPlan/kesar_changes.json` is a path the builder
  already supports: `FPSKitKesar.cs` checks a new design against the old contract with `Misfit`.
- A closed shop reopening as a game parlour is a believable bazaar story.

**Disadvantages**
- The arcade room is 3.6 x 6.8 m (24.5 m2). It holds 4 cabinets and no desks.
- Using the first floor would mean sharing the home stair. That breaks the D type's rule that the shop and the home
  never share a room.
- It is the second-longest walk from home.
- Its party walls adjoin homes above two other shops.

### B: vacant plot behind the family's pol (SLT-001631), recommended

**Advantages**
- It is the closest site: 58 m in a straight line and about 243 m on foot. There is an 8 m unassigned gap between
  SLT-000299 and the home (z 1360-1368), but it is not a lane in g3a. Behind it lies the fenced courtyard placeholder
  SLT-001623, so no shortcut is assumed.
- It takes the whole interior list from the brief on one floor.
- It stands across the lane from the playground that the audit proposed for basketball, so the club and the court make
  one recreation corner. They can share signs, lights and NPC visits.
- It displaces no design and no story.
- A single storey keeps the frame cost low.

**Disadvantages**
- It is hidden inside the block, so it needs a sign at the Vav Road gate. That sign would stand outside the slot,
  which needs approval. Otherwise the map has to show it.
- The builder refuses a design on an empty plot today ("an empty plot cannot take a building yet",
  `FPSKitKesar.cs` near line 125). Basketball on SLT-001624 needs the same new path, so the work is shared.
- M4 records storeys 0 and height limit 0 for interior plots. The design contract must declare a height (proposed
  6.0 m).
- The emergency exit opens onto the unassigned 3.3 m strip to the north. Nobody has yet checked that this strip is
  open and walkable in the built tile.

**Same-size alternates.** These plots are also 18 x 12 m with the entrance on a 12 m side, so the same plan fits with
the door moved to their entrance:
- SLT-001629: an abandoned structure, so the story would be a club that "reopened". It is listed in ROADMAP_V2 and is
  about 40 m further.
- SLT-001630: vacant, right next to B.
- SLT-001636: a development plot facing a 2 m passage, also listed in ROADMAP_V2.

### C: Kesar Talkies ruin (SLT-000011)

**Advantages**
- It has the strongest story: an old cinema reopened as a games hall.
- It has a street frontage on Vav Road, with vehicle access and a big sign.
- It has space for everything, and to grow later (events, a cinema).

**Disadvantages**
- It is the furthest site.
- It is a large building design, the largest single Blender job in Kesar, at roughly two to three times the work of B.
- It reuses a named, fixed landmark that has its own planned identity, and that is a story decision for Ishaan.
- A big interior costs more frame time.
- The part that stays a ruin still has to be modelled.

## Recommendation

**B, SLT-001631.** It is closest to home and the only site where the whole interior list fits on one floor. It also
pairs with the proposed court. Its two open problems are both limited and shared with basketball: the builder path for
a design on a placeholder slot, and a declared height in the contract. If a street front matters more than distance,
choose A. That gives a smaller "parlour" with 4 cabinets and no desks. C is best kept for a later, bigger venue.

## Game-rule approvals needed

| Rule | For | What is needed |
|---|---|---|
| PROTOTYPE-006 r3 ("entertainment activities"; "each feature is built only after the roadmap that schedules it is approved") | all | the club is **optional** in ROADMAP_V2 M8: Ishaan includes it, or not |
| WORLD-004 r2 + WORLD-002 | B, C | filling a reserved slot is a WORLD-002 swap: his approval of the use (a club on "vacant" land or on the Talkies ruin), and a design that fits the slot's footprint and entrance |
| WORLD-005 r3 (contract) | B, C | the contract declares height limit and storeys, which M4 leaves at 0. Proposed for B: 1 storey, structure 5.5 m, limit 6.0 m, plus the 2 m rooftop allowance over at most 25% of the plot for AC units and vents. The keeper should confirm that declaring a height in the design, not the registry, needs no registry change |
| WORLD-005 (entrances) | B | the emergency exit is a second door that is not in the slot's entrance list. Proposed: a `normally_shut` exit-only door, not a navigation entrance. If the keeper says the contract must list it, that is a request in `Docs/rules/REQUESTS.md` |
| WORLD-004 (secured land) | B | any sign at the Vav Road gate is outside the slot: approval, or no sign |
| WORLD-002 + WORLD-003 | A | a per-placement design swap of one of the 25 `closed-a` copies to a new D variant (`design.D.gaming-parlour`), through `kesar_changes.json` (owned by the world/Unity session, not this folder) |
| Story | C | repurposing the named "Kesar Talkies" ruin |
| ECON-004 (revision) + a new rule | later, gameplay | token or entry fee and any rewards, with caps (audit decision 7). The cabinets carry a payment terminal and a token slot either way |
| World pause during a mini-game (audit decision 6) | later, gameplay | not needed for the art |
