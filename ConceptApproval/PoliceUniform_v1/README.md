# Kesar police uniform v1

**Concept only, NOT approved, not integrated.** Nothing here is in `Assets/`, Unity, Blender or the rule catalogue. Ishaan
approves the look first (the population audit, `Docs/direction/audit/POPULATION_HOUSEHOLDS.md` section 7.3, item 1: "a mood
board of the proposed uniform"). Garment modelling (P8) and prefabs (P9) wait for that.

Open [review.html](review.html) to see every sheet on one page.

| Sheet | What it shows |
|---|---|
| [police_male_turnaround.svg](police_male_turnaround.svg) | MaleA, patrol kit, Constable: front, side, back with numbered parts |
| [police_female_turnaround.svg](police_female_turnaround.svg) | FemaleB, patrol kit, Sub-Inspector: front, side, back |
| [police_variants.svg](police_variants.svg) | Four kits on the four approved bodies (patrol, traffic, response, station duty) |
| [police_ranks_insignia.svg](police_ranks_insignia.svg) | The original emblem, five rank slides, five cap bands, name plate, data badge |
| [police_colours.svg](police_colours.svg) | 12 colours as sRGB hex, with where each one is used |
| `draw_police.py`, `figure.py` | Generate the SVGs (plain Python, no dependencies; writes only in this folder) |

## Design in one paragraph

A deep indigo service uniform for the Vara Basin, year ~2300. The palette matches the approved Kesar Crime-Data Station
(`Tools/blender/crime_station_textures.py`: indigo for the institution, saffron for wayfinding, teal for records, warm
white). Saffron is the **identifier**, not a garment colour: the cap band, the shoulder-slide marks, the emblem ring, one
underline on the back and the vest band, at most about 6 % of the visible area. Teal is the **tech** layer: a light strip
in the stand collar, the chest data badge, the radio light and officer piping. The cut is original: a stand collar, an
asymmetric wrap placket, two chest pockets and short sleeves for the desert heat. It doesn't use a real service shirt's
lapel collar. There's no visible gun until combat is approved (the audit's rule); the duty belt carries a baton, pouches
and a radio handset.

## Insignia (original)

**The Listening Arch**: a stepped arch (a chhatri / jharokha outline from Kesar's architecture) holding a ring with three
sound arcs and a dot. It grows out of the approved station emblem (a ring with sound arcs for "hearing-first policing",
`crime_station_textures.py` `emblem()`), so the station and its officers read as one institution. It deliberately has no
national emblem, lion capital, five-point star, wreath, shield-with-motto or real lettering from any police force. The
rank pip is a ring with a dot, not a star. At far distances the detail drops to a ring and a dot (shown on the sheet at
four sizes).

## Colours (sRGB)

| Name | Hex | Use |
|---|---|---|
| indigo | `#2E3B66` | shirt (one step lighter than the station's INDIGO `#28345C` so the shirt and trousers separate) |
| indigo_dk | `#1A213E` | trousers, cap crown, slides (station INDIGO_DK) |
| indigo_seam | `#11162B` | seams, flaps, pocket shade (baked into the wear map) |
| saffron | `#DE8C30` | identification only (station SAFFRON) |
| saffron_soft | `#F0C68C` | lettering on indigo |
| teal | `#2E8084` | tech accents, officer piping, records armband (station TEAL) |
| teal_glow | `#5FE0D6` | emissive teal: collar strip, badge, radio light |
| warm | `#F6F0E4` | name plate, back lettering, traffic cap cover, gloves (station WARM) |
| leather | `#1C1C1E` | belt, boots, holders |
| metal | `#8A9098` | buckle, clips (a grey in the atlas; no metallic map) |
| vest | `#2A3040` | response vest |
| reflect | `#C9CED4` | traffic sash core (retro-reflective look) |

**A conflict to decide (not settled here).** The NPC-002 civilian palette in `Assets/Resources/WorldSettings.json`
contains shirt `#2F3F66` (navy), which is almost the same as the police shirt `#2E3B66`, and trousers `#2A3550`, which are
close to the police trousers. A civilian in navy over navy would read as an officer at 25 m without the cap. The options
are:

- (a) Move the police shirt (for example to a bluer `#263A78`).
- (b) Drop or demote the civilian navy in the people palette.
- (c) Rely on the cap, the saffron flashes and the belt.

My suggestion is (c) together with (b), but the people palette is rule data, so it's his decision.

## Ranks and kits: no new bodies, no new meshes per rank

Five ranks are proposed, following the audit's list. **The names are provisional**; invented alternatives are on the
rank sheet.

| Shader rank | Name | Slide | Cap band |
|---:|---|---|---|
| 0 | Constable | plain, saffron tip | saffron |
| 1 | Head Constable | three saffron bars | saffron |
| 2 | Sub-Inspector | two listening pips | saffron |
| 3 | Inspector | three pips, teal piping | saffron + teal line |
| 4 | Station Officer | emblem + one pip, saffron border | saffron + two warm-white lines |

There are four equipment kits, each built from garment pieces:

| Kit | Pieces |
|---|---|
| Patrol | cap, short-sleeve shirt, trousers, duty belt, ankle boots, body radio |
| Traffic | Patrol, plus a warm-white cap cover (a colour on the same cap mesh), a reflective sash strip and warm-white gloves (a hand colour, not a mesh) |
| Response | helmet instead of the cap, a vest over a long-sleeve shirt |
| Station duty | long sleeves, no cap indoors, a teal records armband |

**Shader-driven rank (proposal for the implementing session).** `KesarCitizen.Dress` already packs a dressed flag and
the shirt and trouser colours into `SetShaderUserValue` (bits 0-10, `KesarCitizen.cs:68-75`). A uniform would use free
bits for the rank (3 bits, values 0-7) and the kit (2 bits). The shader moves the UV of the slide and cap-band areas to
the rank's tile in the trim atlas. Uniform colours are fixed, so the shirt and trouser colour bits are ignored on police
renderers. One mesh set per body then serves every rank.

## Modular pieces (on the approved bodies)

Bodies: **MaleA, MaleB, FemaleA, FemaleB from `CharacterApproval/KesarCitizens_v1`**: same skeleton (64 bones), head,
hands, hair and face. Garments follow that folder's `Rig_and_clothing.md` "Wardrobe" 1-4:

- start from the hidden Workshop "Fit" surface;
- transfer weights (at most four influences);
- delete the hidden skin under each garment on an export copy;
- make fresh LODs.

| Layer | Replaces | Bone / source | Notes |
|---|---|---|---|
| Shirt (stand collar, slides, sleeves) | citizen Top | Fit weights | pockets, placket and name plate are texture; collar and slides are geometry |
| Long-sleeve shirt | citizen Top | Fit weights | station duty and response |
| Trousers | citizen Trousers | Fit weights | plain; may merge with the boots to save a renderer |
| Ankle boots | citizen shoes | Foot, ToeBase | trim atlas lower left, as the shoes are now |
| Peaked cap | (new) | Head (rigid) | cap cover for traffic is a colour on the same mesh |
| Helmet + visor | cap | Head (rigid) | response only |
| Duty kit (belt, baton, pouches, handset, chest radio) | (new) | Hips, Spine2 | one merged "Kit" mesh |
| Vest | (new, over the shirt) | Spine1, Spine2 | delete the shirt faces under it |
| Traffic sash | (new) | Spine2 | thin strip, or painted into a kit tile |
| Hair (female officers) | citizen hair | Head | FemaleB's ponytail works as it is. FemaleA's long hair under a cap needs a tied-hair piece: **open question** |

## Parts and budget (estimates, not measurements)

Targets come from the audit: "within 10 % of a civilian's triangles per level; uniform layers replace, never stack on,
the civilian clothes". `Docs/ASSET_OPTIMIZATION.md` sets ordinary NPC textures at 512 and asks for colour through
material properties, shared atlases and trim sheets. The citizen baseline below is measured in `KesarCitizens_v1/README.md`.

| Level | Citizen (MaleA) | Ceiling (+10 %) | Patrol estimate | Response estimate |
|---|---:|---:|---:|---:|
| LOD0 | 17,332 | 19,065 | +900 to +1,400 (cap 350-500, kit 500-800, slides and collar 100) | +1,300 to +1,900: over the ceiling unless the shirt under the vest is removed |
| LOD1 | 7,223 | 7,945 | +300 to +450 | +450 to +650 |
| LOD2 | 2,635 | 2,898 | +80 to +150 (cap and belt as silhouette) | +120 to +220 |
| LOD3 | 735 | 808 | +12 to +30 (cap as a box; everything else texture) | +20 to +40 |

| Item | Citizen now | Police proposal |
|---|---|---|
| Materials | 3 unique (skin, wear, trim) | **the same 3**: a police wear map replaces the civilian one; the rank tiles, emblem and kit go into the trim atlas |
| Renderers at LOD0 | 8 skinned meshes | 8: the cap and kit merge into one "Kit" mesh, and the boots merge into the trousers |
| Renderers at LOD1-3 | 1 skinned mesh, 3 slots | unchanged |
| Textures | three 512² maps per body | +one 512² police wear map per body (four in all). ASTC 6x6 with mips is about 0.15 MiB each, or about 0.6 MiB for all four; BC7 on PC is about 0.33 MiB each |
| Emission | none | the collar strip, badge and radio light as a mask in an existing map. No real-time light, and not a new material if the shader takes the mask |
| Rank / kit | n/a | per-renderer value (above), no extra mesh or material |

Risks:

- the response kit is the one most likely to pass +10 %;
- at night the reflective sash needs a look test (`reflect` is a flat grey until a shader decides how it reads);
- a long dupatta-style sash or a cloth simulation is ruled out for phones.

## Approval images still needed (later, only when he allows the runs)

None of these are made yet. They need Blender garments (P8), and that waits for his approval of this concept.

| # | Image | How it would be rendered |
|---|---|---|
| 1 | Mood board (this folder) | done as SVG concepts; a painted or rendered board only if he asks |
| 2 | Per body: front, side and back at full detail | Blender, the same CPU raster review renderer as `MaleA_Views.jpg` (the scripts in `CharacterApproval/KesarCitizens_v1/Authoring.zip`), on a copy |
| 3 | Per body: four LODs side by side, with the shoulder and neck seams | as `MaleA_LOD.jpg` |
| 4 | Rank sheet: shoulder and cap close-ups for each rank | Blender close-up camera with the rank value switched, five frames |
| 5 | **Police beside citizens** at eye height (1.6 m) and at 25 m | as `Lineup.jpg`: two officers among four civilians, including one civilian in navy (the colour conflict above) |
| 6 | **Police beside the station**, day | append the frozen station from `BuildingApproval/KesarCrimeDataStation_v1/MODEL/APPROVED_2026-12-10` **read-only** into a new review `.blend` (never save `v1.blend`); EEVEE at the station's render sun, from the portico and the patrol bay |
| 7 | **Police beside the station**, night | same scene with the station lamps and the emissive collar strip; checks that the saffron, the reflective sash and the back lettering still read |
| 8 | Walk and stand-at-ease per body | GIF like the step 2 clips, after 1-7 are approved (needs the police stance clips, audit P7) |
| 9 | In-game check (much later) | Unity `CaptureViews` in Kesar after P9, on the laptop (graphics work stays local, `Docs/CLOUD_DEVELOPMENT.md`) |

Rendering is graphics work, so it runs on the laptop and not the Studio, and only at a time he picks (his "ask before
local runs" rule). A run takes `/run/user/1000/fpskit-blender.lock` and waits while the laptop is above 90 C.

## Open questions for Ishaan

1. Rank names: keep the Indian-style generic names or use invented Vara Basin titles (rank sheet footer)?
2. Peaked cap, or a beret / soft cap for patrol?
3. FemaleA's long hair: allow a tied-hair piece (a new groom mesh on the same head), or use only FemaleB for female officers at first?
4. Back lettering: English only, or bilingual (a Devanagari line under KESAR POLICE)?
5. The navy conflict with the civilian palette: (a), (b) or (c) above?
6. Summer short sleeves as the default patrol kit?

## Sources and originality

All drawings were written by hand as SVG in this session, from the project's own station palette and emblem. No
real-force insignia, badge artwork or copyrighted uniform design was copied. General references were only the common
parts of any service uniform (a cap, shoulder slides, a duty belt, a reflective traffic sash).
