# Kesar streetlights v1: measured specification, first checkpoint (types 1-4)

Status: **specification only, nothing modelled** (2026-12-24, art agent 3). No Blender has been run. All numbers come
from the concept elevations (`ConceptApproval/Streetlights_v1/svg/01..04_*.svg`, 1 m = 40 px, ground at y = 540 px),
the concept page and the provisional placement data. Where a number had to change for a physical reason, it is marked
**changed** with the reason. The machine-readable copy is `asset_manifest.json` (schema `manifest.schema.json`).
Mounting rules shared by all four types are in `MOUNTING.md`.

## 0. Conventions used below

- Units: metres. Heights are above the **pivot**, which is the ground contact (the footway's top surface for poles,
  the ground at the foot of the wall, directly under the wall plate, for wall fittings).
- Unity axes (what the manifest uses): +Y up, **+Z forward = the direction the light is thrown out from the mount**
  (towards the carriageway for poles; away from the wall for wall fittings), +X to the right when looking along +Z.
- Blender axes (what the build script uses): +Z up, **-Y forward**, +X right. FBX export as every project tool does:
  `axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True`
  (`Tools/blender/export_walkthrough.py:83`), which maps Blender -Y to Unity +Z.
- "Across flats" for octagonal tubes. Triangle counts are after triangulation, per LOD, collision excluded.

## 1. Audit: what exists and what can be reused

| Existing thing | Where | Reuse |
|---|---|---|
| Seven concept elevations, spacing, colour plan, drawing notes | `ConceptApproval/Streetlights_v1/` | **The reference.** Dimensions taken from the SVG geometry (below). Not approved by Ishaan yet: the family look is still his decision 8. |
| Night paint-overs | `ConceptApproval/Atmosphere_v1/images/*_night.png` | Look target for the night renders (glow, pool size, haze). Paint-overs, not engine output. |
| Provisional placement generator and its classes | `FPSKitKesarSky.cs` `PlanLamps` (lines 288-350); `Assets/Resources/KesarWeather.json` `night_lights` | **The mounting contract** (`MOUNTING.md`). Read only. The ledger file `Docs/direction/b/streetlights_provisional.json` **does not exist yet** (the generator has not been run). |
| Footway widths, kerb height | `WorldPlan/export/g3a_streets.json` `sidewalks` (arterial 3.5, collector 3.0, street 2.5 m); `Docs/G3A_REPORT.md` (kerbed footways +19 cm over the road surface's +4 cm) | Footprint limits for poles (section 2.1 change). |
| Knock-down poles | `Assets/Scripts/Editor/FPSKitPoles.cs` (box per post, flat-footed; a box round arm/head; `LampBreak` 4 m/s) | **Collision proxy shape copied from it** (box per post + box round the head) so the same LooseProp path works later. The main-road "breakaway plinth" maps onto a separate `Mast` object over a static `Base`. |
| Light pool code | `LampSet.cs` (nearest 24 within 35 m), `LightBudget.cs` (16 within 60 m) | Needs only a transform per lamp: our `EMIT_Main` empty. No `Light` is stored in the asset. |
| Shared material library spec | `Docs/optimisation/MATERIAL_LIBRARY.md` (three maps; Mask = R metal, G AO, B detail, A smoothness; vertex colour R dirt, G edge wear; no MaterialPropertyBlocks) | **Followed** for the atlas maps and the dust/wear vertex colours. |
| One-atlas precedent | `Tools/blender/car_atlas.py` (8 x 8 cells of 256 px, PIL, no Blender; one material for every non-paint car part) | **Pattern reused** for `Lib_StreetFurniture` (generated in Python, no Blender). See section 6 for the grayscale-rule question. |
| Rust, decal, street textures | `Assets/Art/Library/Rust/`, `Decal/`, `Street/` (Codex, own work) | Rust runoff/freckles sampled into two atlas cells; footway/kerb textures used only on the render context ground. |
| Citizens for scale | `CharacterApproval/KesarCitizens_v1/MaleA.blend`, `FemaleA.blend` (about 1.68 m; LOD3 735 triangles) | **Linked read-only** into the scale renders, plus a 1.75 m dimension pole as the concept sheets use. |
| Kesar street of 22 buildings | `BuildingApproval/KesarSet_v2/Out/*/*.blend` (approved 2026-12-16) | Optional context for the bazaar render, linked read-only (shop-house fronts for the awning/sign zone). |
| Poly Haven `street_lamp_01/02`, `Lantern_01`, `brass_diya_lantern`, `modular_electricity_poles` | `Assets/ThirdParty/PolyHaven/Models/` (CC0, desert town) | **Not reused as meshes**: scanned-detail models (0.4-6 MB FBX, 2k texture sets each), European/colonial styling, far above the budget. `brass_diya_lantern` is a useful proportion reference for the bazaar lantern only. |
| Civic items `cctv_pole`, `sign_pylon` | `Tools/blender/civic_items.py` (bungalow session's file) | Not touched. Candidates to align with for the later signs proposal. |

## 2. The four types

### 2.1 Type 1, main road: Setu Arc. Asset `LMP-MAIN-01` (arterial, 9 m) and `LMP-MAIN-02` (collector, 8 m)

Concept: tapered pole, sandstone stepped breakaway plinth 0.9 m, one curved "paisley" arm 1.9 m over the kerb,
leaf-blade head with a flat diffuser, small chhatri cap, bronze jaali band at 3 m, id plate at 2.4 m. 4,000 K, pool 14 m.

| Part | Dimensions (m) | Height (m) | Notes |
|---|---|---|---|
| Plinth, three sandstone tiers | 0.90 sq x 0.30; 0.74 sq x 0.35; 0.58 sq x 0.25 | 0-0.30-0.65-0.90 | **Changed** from the drawing's 1.30 / 1.05 / 0.80 m: the generator puts the pole centre 0.5 m behind the kerb face (`wd/2 - fw + 0.5`), so a 1.30 m tier would overhang the kerb by 0.15 m. Same 0.9 m height and step ratio. Chamfered top edges. |
| Base flange + 4 anchor bolt caps | 0.40 octagon x 0.02; caps 0.05 | 0.90 | Mounting plate; the breakaway joint (`BRK_Pivot`) is here. |
| Pole, octagonal, tapered | 0.26 across flats at 0.90 to 0.14 at 9.00 | 0.90-9.00 | Graphite powder coat. 8.00 top on `LMP-MAIN-02` (the arm/head move down 1.0 m). |
| Maintenance door | 0.12 x 0.40, 3 mm proud frame, lock boss | centre 1.30 | On the footway side (-Z), so a crew works off the footway, not the road. Saffron service label cell. |
| Id plate | 0.40 x 0.25 | 2.35-2.60 | Footway side. Generic plate in the mesh; per-lamp `LMP-000123` text is a later decal question (section 7). |
| Jaali band | 0.32 across, 0.40 tall | 2.80-3.20 | Bronze, pattern in the atlas (normal map), **no alpha cut-outs** (no overdraw, no sorting). |
| Sign socket | - | 3.60 | `SOCK_Sign_01`, for the later street-name board (proposal). |
| Arm, curved tube | 0.10 dia, 6-sided, 6 segments | leaves pole at 8.30, ends at 8.75, 1.90 forward | Cable inside; a cast collar at the pole joint. |
| Head, leaf blade | 1.25 long x 0.36 wide x 0.12 deep | centre 8.75, 1.90 forward | Full cut-off: the diffuser faces straight down, no light above the horizontal (concept "every head is shielded"). |
| Lens (`SF_Lens_Main`) | 0.95 x 0.24 flat diffuser | 8.68 | Separate material. Recessed 10 mm in the blade. |
| Chhatri cap + finial | 0.40 dia base, 0.45 tall; finial 0.25 | 9.00-9.45-9.70 | Overall height 9.70 (8.70 on `-02`). |
| Emitter `EMIT_Main` | - | 8.66, 1.90 forward | 2 cm under the lens surface. Direction straight down. |
| Footprint, clear walk | 0.90 x 0.90 | - | Arterial 3.5 m footway: 3.5 - (0.5 + 0.45) = **2.55 m clear** behind; collector 3.0 m: 2.05 m. Concept rule: at least 1.5 m. |

Collision proxies: `COL_Base` box 0.90 x 0.90 x 0.90 (on `Base`); `COL_Post` box 0.26 x 0.26 from 0.90 to 9.00
(flat-footed, per FPSKitPoles); `COL_Head` box from 0.10 behind the pole to 2.55 forward, 0.40 wide, 8.25-9.00 high.
Mass category (later Unity config): mast heavy (about 200 kg steel), base fixed. Breakaway: `Mast` (pole + arm + head +
lens) is a separate object from `Base` and can become the LooseProp; `Base` stays.

Triangle budget (ordinary light, inside the brief's targets):

| LOD | Budget | Target | What it keeps |
|---|---:|---:|---|
| LOD0 | 760 | 650 | Plinth tiers with chamfers 70; flange and bolts 60; pole 8-sided in 2 segments 40; door, plate, jaali band 70; arm 6-sided x 6 + collar 90; blade head 110; lens 12; chhatri cap and finial 60; cable gland, sign socket stub 40; spare 60 |
| LOD1 | 260 | 220 | Plinth as 2 tiers, pole 6-sided, arm 4-sided x 3, blade 40, lens 2, cap 16 |
| LOD2 | 60 | 48 | Plinth box (10), pole 4-sided prism without caps (8), arm + head as one bent strip (14), lens quad (2), cap pyramid (4) |

The lens is kept, as its own material, in every LOD (the glowing head is what carries the lamp to the haze edge).

### 2.2 Type 2, residential: Aangan. Asset `LMP-RES-01` (7 m)

Concept: straight 7 m pole, three bronze rings at a passer-by's head height, 1.0 m arm, diya-profile shade with a warm
ring diffuser, ball finial. 3,000 K, pool 10 m.

| Part | Dimensions (m) | Height (m) | Notes |
|---|---|---|---|
| Foot plate | 0.80 sq x 0.12 | 0-0.12 | **Changed** from 0.90: 0.5 m kerb offset leaves 0.40 m half-width; the 2.5 m street footway keeps 2.5 - 0.90 = **1.60 m clear** (rule: 1.5 m). |
| Plinth, sandstone | 0.62 sq | 0.12-0.50 | **Changed** from 0.70 in proportion with the foot. |
| Pole, octagonal, straight | 0.175 across flats | 0.50-7.00 | Warm grey powder coat. |
| Maintenance door | 0.10 x 0.35 | centre 1.00 | Footway side. |
| Three bronze rings | 0.25 dia x 0.05 each | 2.38 / 2.53 / 2.68 | The "aangan" detail at eye level; also the id plate band (plate 0.20 x 0.12 at 2.15). |
| Sign socket | - | 3.20 | `SOCK_Sign_01`. |
| Arm + gusset | 0.08 dia tube, 1.00 long; diagonal gusset 0.35 | 6.95 | Gusset is the structural connection the drawing lacks. |
| Shade, diya profile | 0.85 dia, 12-sided lathe, 4 rings | rim 6.68, crown 7.05 | Crown hub takes the arm. |
| Lens (`SF_Lens_Residential`) | ring diffuser 0.65 dia (annulus 0.65 / 0.20) | 6.70 | Recessed 2 cm inside the rim; full cut-off. |
| Finial ball | 0.18 dia | 7.00-7.18 | Overall height 7.18. |
| Emitter `EMIT_Main` | - | 6.68, 1.00 forward | Straight down. |

Collision: `COL_Base` box 0.80 x 0.80 x 0.50; `COL_Post` 0.175 box 0.50-7.00; `COL_Head` box -0.05 to 1.45 forward,
0.90 wide, 6.65-7.10. Mass: mast medium-heavy (about 110 kg), base fixed; the same Base/Mast split as type 1.

| LOD | Budget | Target | What it keeps |
|---|---:|---:|---|
| LOD0 | 600 | 520 | Foot + plinth chamfered 40; pole 8-sided 32; door, plate 30; rings 3 x 8-sided 72; arm + gusset 50; shade 12 x 4 rings 110; lens annulus 48; crown hub 30; finial 40; spare 70 |
| LOD1 | 210 | 180 | 8-sided shade x 2 rings, rings as one band, 6-sided pole |
| LOD2 | 50 | 36 | Plinth box, 4-sided pole, arm strip, shade as a 6-sided cone, lens 6-gon |

### 2.3 Type 3, bazaar: Toran bracket. Asset `LMP-BAZ-01` (wall bracket, mount centre 5.0 m, lantern 4.75 m)

Concept: wall bracket on the slot edge (party-wall line), lantern at 4.75 m above the shutter, awning and sign zone (to
4.2 m), reach 0.9 m, hexagonal lantern with a small dome and three glowing slits, a hook for festival torans. 2,200 K,
pool 7 m.

| Part | Dimensions (m) | Height (m) | Notes |
|---|---|---|---|
| Wall plate | 0.25 w x 1.20 h x 0.03 | 4.40-5.60, centre **5.00** | Matches the ledger's `lane` `height_m` 5.0. Four chemical-anchor bolt heads (M16). Cable enters through the wall behind the plate. |
| Driver / junction box (maintenance access) | 0.18 w x 0.30 h x 0.12 deep, hinged cover | 4.85-5.15 | The drawing's 0.15 m deep plate is read as plate + this box. |
| Arm, square tube | 0.06 sq, 0.92 long | 5.30 | |
| Curved brace | 0.04 flat bar | from the plate at 4.55 to the arm at 0.70 forward | The drawing's curve; the structural connection. |
| Toran hooks | forged eye 0.06 dia | under the arm at 0.45 and 0.92 forward | **Changed**: the drawing puts the hook 1.6 m from the wall, beyond the 0.9 m arm, where nothing could hold it. `SOCK_Toran_01/02` for later festival strings. |
| Hanger + swivel | rod 0.02, 0.25 drop | 5.05-5.30 at 0.90 forward | |
| Dome cap + finial | 0.34 dia, 0.10 tall | 4.95-5.05 | Brass patina. |
| Hexagonal lantern body | 0.45 across corners at the top, 0.35 at the bottom | 4.50-4.95 | Six panels, each with three vertical slits 0.065 x 0.30. |
| Lens (`SF_Lens_Bazaar`) | 18 slit quads (inset 3 mm) + bottom hexagon diffuser 0.33 | slits 4.57-4.87; bottom 4.50 | Real light down through the bottom diffuser only; the slits are glow (emissive), not light. |
| Emitter `EMIT_Main` | - | 4.48, 0.90 forward | Straight down. `GLOW_Main` at the lantern centre, 4.72 (the drawing's "4.75 m to the lantern"). |
| Clearances | lantern bottom 4.50 | - | 0.30 m above the awning/sign zone (4.2 m); 4.50 m over the lane for vehicles. |

Collision: `COL_Fixture` one box, 0.45 wide, 0 to 1.00 forward, 4.45-5.60. The wall itself is the building's.
Mass: fixed to the wall (not breakable in v1).

| LOD | Budget | Target | What it keeps |
|---|---:|---:|---|
| LOD0 | 780 | 680 | Plate + 4 bolts 50; junction box + cover 30; arm + brace 60; 2 hooks 60; hanger + swivel 30; dome + finial 70; lantern frame 6 panels with slit recesses 260; lens slits + bottom 44; conduit 20; spare 56 |
| LOD1 | 240 | 200 | Lantern as a 6-sided frustum, slits as an emissive atlas strip on the lens material (6 quads), one hook |
| LOD2 | 56 | 40 | Plate box, arm strip, hexagonal frustum without caps, lens 6 quads |

### 2.4 Type 4, old city gali, chowk, pol gate: Jharokha. Asset `LMP-WALL-01` (3.5 m) and variant `LMP-WALL-02` (pol gate, 4.0 m)

Concept: compact wall lamp shaped as a cusped jharokha arch, 3.5 m up (above door heads at 2.4 m, out of reach),
0.3 m off the wall, amber. A pair on every pol gate, one or two per chowk. 2,000 K, pool 5 m.

| Part | Dimensions (m) | Height (m) | Notes |
|---|---|---|---|
| Wall plate | 0.36 w x 0.90 h x 0.03 | 3.05-3.95 | Four anchor bolts. |
| Housing, cusped arch front | 0.30 w x 0.80 h, 0.22 deep | 3.20-4.00 | Arch outline of 7 cusps a side (a real jharokha profile, kept shallow). Weathered brass/bronze, saffron enamel fillet. |
| Hood (chhajja) | 0.42 w x 0.30 deep, 8 degrees down-slope | 4.00-4.08 | Total projection from the wall **0.30 m** as drawn. Sheds dust and rain off the lens. |
| Sill / drip | 0.40 w x 0.24 deep x 0.03 | 3.15-3.18 | |
| Two corbels | 0.06 w x 0.12 h, stepped | 3.03-3.15 | The traditional bracket, as practical support for the sill. |
| Lens (`SF_Lens_OldCity`) | arch-shaped amber diffuser 0.15 w x 0.52 h, recessed 12 mm; plus a 0.20 x 0.14 diffuser in the housing's underside | 3.28-3.80; 3.20 | |
| Emitter `EMIT_Main` | - | 3.50, 0.17 forward | **Direction 20 degrees out from straight down** (towards the gali), so the opposite wall and the floor are lit; nothing above the horizontal. |
| Reach | bottom 3.03 | - | Above any door head (2.4 m) and out of hand reach; a double jump (about 3.0 m feet apex, `CONVENTIONS.md`) touches it: the collider stops the body, nothing clips. |

`LMP-WALL-02` (pol gate piers, ledger `gate` `height_m` 4.0): the **same mesh**, prefab child raised 0.50 m
(`fixture_offset_y_m`), so the pivot stays at the ground. The ledger's `chowk` class is a 6.0 m **pole**
(KesarWeather.json), which is none of these four types: see `MOUNTING.md` section 5.

Collision: `COL_Fixture` box 0.42 wide, 0 to 0.30 forward, 3.03-4.10. Mass: fixed.

| LOD | Budget | Target | What it keeps |
|---|---:|---:|---|
| LOD0 | 500 | 420 | Plate + bolts 40; cusped arch housing (7 cusps a side, extruded, with a back) 180; hood 30; sill + corbels 50; lens arch + bottom 40; spare 60 |
| LOD1 | 160 | 130 | Arch with 3 cusps a side, corbels gone, hood a slab |
| LOD2 | 30 | 24 | Plate box, housing box with a pointed top, lens quad |

## 3. Named nodes (every asset)

| Name | Kind | Meaning |
|---|---|---|
| `<ASSET-ID>` | root empty | The pivot: ground contact, rotation identity, +Z forward. |
| `<ASSET-ID>_Base_LOD0..2` | mesh | Poles only: the plinth (static). |
| `<ASSET-ID>_Mast_LOD0..2` / `<ASSET-ID>_LOD0..2` | mesh | Poles: pole + arm + head + lens; wall fittings: the whole fitting. Unity builds the LOD group from the `_LODn` suffix. |
| `EMIT_Main` | empty | Light-emitter attachment. Position = where a pooled real light goes. Its local +Z (Unity) = the light direction. |
| `DIR_Main` | empty, child of `EMIT_Main` | A point 1.0 m along the light direction: the **named light direction** as a point, for tools that read positions only. |
| `GLOW_Main` | empty | Centre of the glow card (Unity draws it). |
| `POOL_Main` | empty | The ground point under the light direction (pivot height), centre of Low's ground pool quad. Radius per class is placement data, not the asset. |
| `MOUNT_Base` / `MOUNT_Wall` | empty | Pole: top of the flange (bolt circle centre). Wall: centre of the wall plate's back face, on the wall plane. |
| `BRK_Pivot` | empty | Poles: the breakaway hinge line at the plinth top. |
| `ACCESS_Panel` | empty | Centre of the maintenance door or junction box cover, +Z outward. |
| `SOCK_Sign_01`, `SOCK_Toran_01/02` | empty | Later attachments (street-name board; festival torans). |
| `COL_*` | mesh (boxes) | Collision proxies; never rendered; one box each. |

## 4. LOD switch distances (proposal; Unity owns the LOD group)

LOD0 to 20 m (Low: to 12 m, its full-detail band in `ASSET_OPTIMIZATION.md`), LOD1 to 60 m, LOD2 to the tile's cull.
As Unity screen-relative heights for a 60 degree vertical field of view (recompute with the game's real lens):
9 m pole 0.39 / 0.13; 7 m pole 0.30 / 0.10; bazaar fitting (1.2 m) 0.05 / 0.017; wall lamp (1.1 m) 0.05 / 0.016.
The wall fittings' small size makes height-based switching early; distance-based switching from the placer is better.

## 5. Materials and atlas slots

| Slot | Used on | Kind |
|---|---|---|
| `SF_Body` | every non-glowing part | URP Lit on the shared `Lib_StreetFurniture` atlas (BaseColor, Normal, Mask). |
| `SF_Lens_Main` | `LMP-MAIN-01/02` lens | Emissive; colour and brightness come from data (night_lights colour choice, the clock global). Day look: opal diffuser with dust. |
| `SF_Lens_Residential` | `LMP-RES-01` | as above |
| `SF_Lens_Bazaar` | `LMP-BAZ-01` | as above |
| `SF_Lens_OldCity` | `LMP-WALL-01/02` | as above |

Lens materials are named by **role**, not by kelvin, so the colour plan (his decision: per-area colours, or one of the
two `colours` in KesarWeather.json) changes data only. Two draws per lamp (body + lens) before Unity combines or
instances per tile. Blender assigns names and UVs only; the Unity shader is not this lane's.

Atlas `Lib_StreetFurniture` (source 2048 x 2048, 8 x 8 cells of 256; PC 2048, Android 1024 as a trim sheet, the rest of
the street furniture later shares it): cells 0 graphite powder coat; 1 warm grey paint; 2 galvanised steel; 3 bronze
accent; 4 brass patina (old city); 5 saffron enamel; 6 teal enamel; 7 sandstone; 8 sandstone tier edge; 9 cast iron;
10 stainless bolt heads; 11 jaali band pattern; 12 maintenance door (seam, lock, saffron service label); 13 id plate
(blank); 14 vertical dust gradient; 15 rust runoff; 16 rust freckles; 17 housing interior (dark); 18 lens opal (day);
19 lens amber (day); 20 lens slit strip (LOD1 bazaar); 21 rubber gasket; 22 conduit grey; 23 teal status ring (the
2300 "smart node" detail: a thin teal band under the head); 24-63 reserved for benches, bins, signs and the rest.
Mask per `MATERIAL_LIBRARY.md`: R metallic, G AO, B dust mask, A smoothness. Dust and wear: vertex colour R = dirt
(more on up-facing faces and the lowest 0.6 m), G = edge wear (convex edges), baked by the build script.

## 6. Questions this specification raises (for the keeper)

1. **Grayscale rule.** CLAUDE.md: "Generated textures are grayscale; colour stays on the material." A one-material
   atlas with coloured cells (the car-atlas pattern) breaks it. Option A (recommended for draw count): coloured cells,
   2 draws per lamp, as `CarAtlas.png`. Option B (rule as written): grayscale atlas and tinted materials
   `SF_Body_Graphite`, `SF_Body_Stone`, `SF_Body_Bronze`, `SF_Body_Saffron`, `SF_Body_Teal`: 5-6 draws per lamp before
   combining. Needs a ruling before the atlas is made.
2. **Night renders.** `BuildingApproval/CONVENTIONS.md` says Workbench renders only. Workbench cannot show emission
   lighting the ground. See `BUILD_PLAN.md` section 4 for the options.
3. **Chowk class.** The ledger asks for a 6.0 m pole at each chowk; the concept puts a jharokha wall lamp there. Neither
   is among types 1-4 at 6 m (type 6, the 4.5 m kalash post, is the nearest). Lane B or Ishaan to choose.
4. **Per-lamp id plate.** A shared mesh cannot carry `LMP-000123` per lamp; a later decal or an instanced digit strip.
