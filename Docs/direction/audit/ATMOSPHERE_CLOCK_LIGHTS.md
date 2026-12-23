# Audit: atmosphere, sky, haze, post effects, world clock, streetlights and the night city

Written 2026-12-23 by an audit-only session on branch `claude/gifted-lamport-ho6dv7` (HEAD dc685df2). Nothing was built,
run or changed. Only this file was written. It answers play-test items 18-21 (`Docs/direction/PLAYTEST_2026-12-23.md`).

Marks used: **[measured]** = a number from a report, with its source. **[estimate]** = reasoned here, not measured.
No GPU frame time for Kesar exists anywhere: the Studio has no GPU (`Docs/WORLD009_PROTOTYPE.md:126`), and no laptop
night or haze bench has been run.

## 1. What exists today

| Feature | Label | Runs in the Kesar scene today? | Evidence |
|---|---|---|---|
| Radial haze pass (WORLD-009 prototype) | Existing but requires adaptation | Yes. The builder adds it to the main scene | `FPSKitKesarMain.cs:143`; `AtmosphericVisibility.cs:172-187`; `RadialAtmosphere.shader` |
| Height haze (buildings fade from 20 m above their base) | Existing but requires adaptation | Yes, but almost nothing in Kesar is that tall | `RadialAtmosphere.shader:62-66`; `WorldSettings.json` `height_haze.start_m: 20` |
| Ground dust (extra haze low down) | Existing but requires adaptation | Yes, but too weak to see (see section 2) | `RadialAtmosphere.shader:59` |
| Near dust motes | Partially implemented | Yes, but practically invisible | `AtmosphericVisibility.cs:149-164` |
| Six weather presets (clear morning ... dust storm) | Existing but requires adaptation | Only preset 1 is used. Nothing switches them | `AtmosphericVisibility.cs:89-97`; `FPSKitKesarMain.cs:143` (`preset = 1`) |
| Landmark and mountain silhouettes on a 900 m shell | Existing and verified (seen in tour pictures) | Yes | `KesarLandmarks.cs`; `Build/Kesar/tour-2/long_street.png` |
| Dusty sky (gradient skybox) | Existing but requires adaptation | Yes. It is fixed and blue overhead | `DustySky.shader:31`; `FPSKitKesarMain.cs:130` |
| Sun | Existing but requires adaptation | One fixed afternoon sun (37 deg high) | `FPSKitKesarMain.cs:128` |
| Ambient light with an indoor lift | Existing and verified (in code; the look was not judged) | Yes. Fixed colours | `KesarWorld.cs:19, 52, 100, 113` |
| Picture tone (Neutral tonemap, contrast +6, saturation +4) | Partially implemented | In the scene, yes. In the built player: **unknown** (section 3) | `FPSKitKesarMain.cs:167`; `STATUS.md:139-142` |
| Bloom, depth of field | Missing on purpose in Kesar. They are stripped from the Linux build | No | `DefaultVolumeProfile.asset` (Bloom intensity 0; DoF mode 0 = off); `Docs/demo/qa/DASHBOARD.md:48` |
| Game clock (game days from play time) | Partially implemented | No. Only the Save v2 migration and its test use it. Kesar never writes `meta.gameDay` | `SaveV2.cs:39-46, 428-433`; `SaveV2Migration.cs:48,108`; `KesarSave.cs:107` |
| Day and night cycle | Missing | No | No time-of-day code under `Assets/Scripts/Runtime` |
| Streetlights | Missing | No. The Kesar scene has no point or spot light at all | No `Light` in any `FPSKitKesar*.cs` or `Kesar*.cs` |
| Lamp budget code (`LampSet`: nearest 24 within 35 m) | Existing but requires adaptation | No (desert only) | `LampSet.cs:43-89` |
| Light budget code (`LightBudget`: nearest 16 within 60 m) | Existing but requires adaptation | No (M1.25 pilot only) | `LightBudget.cs:105-194`; `FPSKitOptPilot.cs:874-877` |
| Lamp posts a car can knock down (`FPSKitPoles`) | Existing but requires adaptation | No (desert only) | `FPSKitPoles.cs` |
| Street classes, widths, footways, stable segment ids | Existing and verified (G3a) | Data yes. No street furniture | `RoadGraph.cs:49-68`; `G3A_REPORT.md:45, 88, 316` |
| Kesar shaders take extra lights | Partially implemented | Buildings and people: yes. **Streets and land: no** | `KesarBuilding.shader:60-62`, `KesarCitizen.shader:66-68` have `_ADDITIONAL_LIGHTS` and `_CLUSTER_LIGHT_LOOP`; `KesarRoad.shader:37-39` and `KesarGround.shader:35-37` do not |
| Emissive surfaces (lit windows, signs) | Missing | No. The building shader has no emission | `KesarBuilding.shader:93-108` (`SurfaceData` emission stays 0) |
| Time and haze rules | TIME-001/002/003 approved (milestone M3, `implementation: none`). WORLD-009 r3 **proposed** | - | `Docs/rules/catalog/time.json`, `world.json` |

## 2. Why the haze looks ineffective

The haze pass runs, but it starts too far away for Kesar's streets. Six causes, in order of weight:

1. **The bands scale with the radius, so a better tier pushes the haze further away.** The band ends are set for a
   156 m radius and multiplied by `radius / 156` (`AtmosphericVisibility.cs:44, 176-178`). The radius per tier comes
   from `WorldSettings.json` `visibility` (Low 156, Medium 200, High 250). The first start of the player is forced to
   Medium (`KesarWorld.cs:67`). Haze amounts for the "normal dusty afternoon" preset (`AtmosphericVisibility.cs:92`),
   worked out from the shader (`RadialAtmosphere.shader:53-57`):

   | Tier (radius) | Haze starts | At 30 m | At 50 m | At 80 m | At 100 m | Complete |
   |---|---|---|---|---|---|---|
   | Low (156 m) | 40 m | 0 % | 4.5 % | 18 % | 37 % | 156 m |
   | Medium (200 m) | 51 m | 0 % | 0 % | 10 % | 17 % | 200 m |
   | High (250 m) | 64 m | 0 % | 0 % | 4.5 % | 10 % | 250 m |

   Ishaan asked for dust from about 30 m. Kesar's streets are narrow and most views end at a facade 20-80 m away.
   On Medium almost every visible wall gets 0-10 % haze. The tour picture `Build/Kesar/tour-2/long_street.png`
   (High, 250 m, 2026-12-17) shows it: crisp buildings to about 100 m, haze only on the far hills.
2. **The sky above about 15 degrees gets no haze, and the skybox is blue up there.** The pass adds sky haze as
   `skyHaze * (1 - saturate(dir.y * 4))`, so it is zero from elevation 14.5 degrees up (`RadialAtmosphere.shader:48-49`).
   The skybox zenith is (0.56, 0.70, 0.86), a clear blue, reached quickly (`_Curve` 0.85; `FPSKitKesarMain.cs:130`,
   `DustySky.shader:31`). In a narrow street you mostly see high sky, so the sky reads blue (item 20).
3. **The haze colour matches sunlit plaster.** (0.80, 0.71, 0.57) is close to the walls' own colour and brightness.
   10 % of it changes almost nothing. Real dust also brightens toward the sun and greys away from it. The shader has
   one flat colour and no sun term.
4. **The dust motes are too small to see.** 6 to 16 mm specks, 6 a second, 6 s life, in an 8 m sphere
   (`AtmosphericVisibility.cs:156-163`): about 36 specks at 35 % alpha, 2-3 pixels each at 3 m.
5. **Ground dust and height haze rarely trigger.** Ground dust is 0.15 at most and is also scaled by the band position
   (`RadialAtmosphere.shader:59`), so it is about zero inside 60 m. Height haze starts 20 m above a building's base
   (`WorldSettings.json` `height_haze`), and Kesar's buildings are mostly lower than that.
6. **Saturation +4 and contrast +6** (`FPSKitKesarMain.cs:167`) push colour the other way, if the tone volume runs in
   the build (section 3).

Small details to fix at the same time:
- Transparent things are drawn after the haze (`AtmosphericVisibility.cs:194`, `AfterRenderingSkybox`). That is meant
  for the silhouettes, but far glass and particles get no haze either.
- The radius is read once in `OnEnable` (`AtmosphericVisibility.cs:102`). A tier change in the pause menu does not
  update it until the scene reloads.

## 3. Post effects: used and stripped

| Effect | Where | State |
|---|---|---|
| Tonemapping (Neutral), Color Adjustments | Kesar "Picture tone" volume (`FPSKitKesarMain.cs:167`) | In the scene. In the player, the post passes may not run (below) |
| Bloom | URP default volume, `intensity 0` (`Assets/Settings/DefaultVolumeProfile.asset`, the `Bloom` block) | Off. Its shader is stripped from the Linux build: 17 log lines |
| Depth of field | URP default volume, `mode 0` (off) | Off. `GaussianDepthOfField` stripped: 2 log lines |
| SSAO | High renderer only (`PC_Renderer.asset`, feature `ScreenSpaceAmbientOcclusion`) | High only |
| Radial haze | A custom render pass, not post-processing | Not affected by the stripping |

The QA dashboard marks the stripped shaders as a release FAIL (`Docs/demo/qa/DASHBOARD.md:48`, row 16).
`STATUS.md:139-142` says "post-processing passes then do not run", and suspects URP's "strip unused post-processing
variants" (`UniversalRenderPipelineGlobalSettings.asset`: `m_StripUnusedPostProcessingVariantsAndResources: 1`).

**Important unknown:** if the post passes really do not run in the player, then the Neutral tonemap also does not run.
Medium and High render in HDR (`Medium_RPAsset`, `PC_RPAsset`: `m_SupportsHDR: 1`). Without a tonemap the sun-lit picture
clips harder and looks harsher than in the editor. Nobody has compared the two. Check it before tuning any look.

Two ways to fix the log lines:
- (a) Bloom on purpose for the night (signs and lamp heads glow) on Medium and High. A built volume then uses it, so
  it is kept. DoF stays off; remove it from the default profile.
- (b) No bloom: turn off "strip unused post-processing variants" in the global settings, or remove Bloom and DoF from
  the default profile. Then use glow cards for lamps (section 8), which also work on Low, where HDR is off.

Recommendation: (b) for the first demo (cheaper and safer), plus glow cards. Bloom on High can come later.

## 4. Fog is separate from culling. How culling works now

The haze only changes pixel colours. It hides nothing and saves nothing. Culling is a different set of systems, which
today read the same radius as a number:

| What | Rule now | Evidence |
|---|---|---|
| Ordinary buildings | Not drawn beyond `CullCapM` = the haze radius. Inside it, full / street / near / beyond / joined block by distance | `AtmosphericVisibility.cs:120-121`; `KesarBuildings.cs:154`; `WorldSettings.json` `kesar_new` (beyond to 64 / 135 / 180 m, then joined blocks) |
| Trees | Drawn to 260 m, capped at the radius | `FPSKitKesar.cs:177`; `VegetationField.cs:69` |
| People | Removed 10 m inside the haze edge | `KesarPeople.cs:314`; `WorldSettings.json` `gone_before_haze_m: 10` |
| Tiles (streaming) | Load at radius + 24 m, unload at radius + 56 m | `KesarWorld.cs:97` |
| Land and streets | Always drawn (all 9 tiles, one layer) | `FPSKitKesarMain.cs` "Land and streets" (`KesarGroundLayer`) |
| Silhouettes | Always drawn, after the haze | `AtmosphericVisibility.cs:124-133` |
| Camera far plane | 1,300 m | `FPSKitKesarMain.cs:137` |
| Sight (gameplay) | `SightLimitM` = radius. Nothing reads it yet | `AtmosphericVisibility.cs:69-79, 123` |

Measured savings from culling at the radius (CPU estimate, geometry only, D pilot bench, job 20261214-142257-check,
`WORLD009_PROTOTYPE.md:114-124`): 156 m: -45 % triangles, -71 % draws; 200 m: -35 % / -56 %; 250 m: -22 % / -35 %,
against no haze and buildings culled at 400 m.

**Consequence for the proposal:** the haze can start much nearer (20-30 m) without changing culling at all. Only the
point where the haze is complete must stay at or before the cull distance, so nothing pops.

## 5. Proposal: a layered atmosphere (Proposed)

Keep one full-screen pass. Change what it computes, and add two cheap layers.

1. **Distance haze with fixed near bands in metres.** Start at a fixed distance on every tier (for example 15-25 m),
   and use a smooth exponential curve, for example about 10 % at 30 m, 25-30 % at 60 m, 45-55 % at 100 m. Only the
   far end (complete haze, at the radius) changes with the tier. All numbers come from `WorldSettings.json`. Which bands
   to use is the WORLD-009 decision (r3 bands or the 0-30 / 30-80 / 80-156 bands; `RULE_CONFLICTS.md:34-35`).
2. **Sun in-scatter.** Brighter, warmer dust toward the sun and cooler, greyer dust away from it. One `dot(view, sun)`
   in the same pass. This is what makes dust read as dust and not as a beige wash.
3. **Real height density.** Denser near the ground, thinning upward (exponential in height above the ground under the
   pixel, using the ground height map the pass already samples). Keep the 20 m building height haze as a separate term.
4. **Sky from the same palette.** Remove the blue zenith: a dusty ochre-grey zenith by day. Let the sky haze reach
   higher (to about 40-50 degrees). Horizon colour = haze colour at every time of day, so there is never a visible edge.
5. **No circular boundary.** The curve approaches 1 smoothly and reaches about 98 % just before the cull distance.
   The horizon sky equals the haze colour. Seen from a roof, the height term hides the disc edge.
6. **Local dust (particles).** Replace the 1 cm specks with a pooled set of large, soft, lit dust puffs (0.3-1.5 m)
   near the ground on streets around the player, blown by one wind direction. Add a few slow dust sheets across open
   streets. 100-200 particles, one material, no shadows. Low: half.
7. **Indoor suppression.** `KesarWorld.Indoor` already exists (0 outdoors, 1 under a roof; `KesarWorld.cs:100`).
   Indoors: near haze density and the street puffs fade out over its 0.8 s; the far haze seen through a door stays,
   because it is distance based. Later, dust in sun shafts by windows (`DESERT_LIGHTING.md` part 2) is a separate
   step.
8. **Palette by time and weather.** One small table of keyframes (haze colour, sky zenith and horizon, sun colour and
   intensity, ambient trio, density). The clock (section 6) and the six presets pick from it.

**Cost against now [estimate].** The pass already samples depth and one texture, and does about 30 ALU operations per
pixel. Items 1-5 add about 10-20 ALU operations and no texture reads. The pass costs the same order as now; it has never
been measured on a GPU (`WORLD009_PROTOTYPE.md:126`). Guess: 0.3-0.8 ms at 1600x900 on his integrated GPU for the pass,
with or without the change. The particles are the real new cost: soft overdraw, guess 0.2-0.5 ms near the player.
Measure both on the laptop at a time he picks.

**Alternative (later, phones):** compute the haze inside each Kesar shader instead of a full-screen pass. That avoids a
full-screen copy and fogs glass and particles correctly. But it touches five shaders, URP Lit materials and the
silhouettes. Not for the first demo.

## 6. World clock design (Proposed)

Owner: one `WorldClock` system, owner "time" as in the catalogue. Others react to its events or read a shader global.

| Concern | Design |
|---|---|
| Data | `meta.gameDay` (double, already in Save v2, `SaveV2.cs:44`) = day number + fraction of a day. Add `meta.lastSeenUtc` (ISO string). Adding a JSON field is backward compatible. **Never raise `SaveMigration.Version`.** |
| Existing saves | Every Kesar save has `gameDay = 0` (Kesar never writes it). 0 means midnight. On first load with no `lastSeenUtc`, start at a chosen hour (a `WorldSettings.json` value, for example 16:00) and write both fields |
| Rate | `RuleParams` TIME-001 `real_minutes_per_game_day` (120 now). `GameClock.RealMinutesPerGameDay` already reads it (`SaveV2.cs:431`). A host setting |
| Ticking | Real time (`Time.realtimeSinceStartupAsDouble`), not scaled time. Kesar's pause sets `Time.timeScale = 0` (`KesarPlayer.cs:100`), so scaled time would stop the clock |
| Pause | TIME-003 says game time "never stops". So the clock keeps running in pause. If he wants pause to stop it, that is a revision of TIME-003 or a recorded demo exception |
| Closed game (TIME-002) | On load: `elapsed = now - lastSeenUtc`. If negative, 0 (TIME-003). Add elapsed / day length to `gameDay`. For the demo only the sky and lamps depend on time, so catch-up is just moving the clock. Jobs are not affected: nothing expires (LIFE-008) |
| Save | `KesarSave` already writes on a timer, on pause and on quit, host only (`KesarSave.cs:152`). Add the two fields to its snapshot. No new write path |
| Streaming | The clock is one number. Tiles that load read the current state in `OnEnable` (shader global `_KesarDaylight`, a static "lamps on" flag). Nothing per tile is ticked (ARCH-012) |
| Floating origin | No effect: the sun is a direction, the clock is a scalar. Lamps live in tiles and move with them |
| Host authority | The host owns `gameDay`. A client gets it at join and every 10 s, and runs it forward locally in between. Kesar is solo today (`NetSession.IsAuthority` is true with no network) |
| Sun and moon | One directional light. Its direction comes from the hour (a fixed sun path for the basin). Change the direction in small steps (for example every 2-5 s) so shadows do not shimmer. At night a dim bluish moon with no shadows or low-resolution shadows |
| Ambient, reflection | `KesarWorld.sky/horizon/ground` become keyframed. The indoor lift stays a multiplier (`KesarWorld.cs:113`). Scale `reflectionIntensity` (0.7 now, `FPSKitKesarMain.cs:131`) with daylight, or the sky reflection glows at night |
| Events | `HourChanged`, `LampsOn/Off` (with a per-lamp random delay of a few seconds so they do not all switch at once), later `DayChanged` for population and shops |
| Debug | A review key to jump the hour (review tools exist: `KesarReviewTools`); compiled out of release |

Conflict to record: TIME-001/002/003 are milestone M3 and `implementation: none`. Building the clock in the demo moves
them into it (a milestone change through the rules keeper; `RULE_CONFLICTS.md:18-26`).

## 7. Day length: 30, 45, 60 or 120 real minutes

Assumption: lamps are on from 18:30 to 06:00 (11.5 game hours, 48 % of the day). A demo session is 30-45 minutes.

| Day length | 1 game hour | Night (lamps on) | Sun moves per real minute | Days in a 40 min session | Notes |
|---|---|---|---|---|---|
| 30 min | 1.25 min | 14.4 min | 12 deg | 1.3 | Every session sees day, dusk and night. Shadows crawl visibly. Shops and schedules feel rushed |
| 45 min | 1.9 min | 21.6 min | 8 deg | 0.9 | Most sessions see one dusk. A middle option |
| 60 min | 2.5 min | 28.8 min | 6 deg | 0.67 | Calmer. Half of sessions never see night unless they start near dusk |
| 120 min (TIME-001, approved) | 5 min | 57.5 min | 3 deg | 0.33 | Realistic pace for a life sim. Many sessions see only day or only night |

With TIME-002 the player comes back at whatever hour the real gap gives. With 120 minutes, a player who always plays
after a 2-hour gap starts at the same hour every time. A way to skip time (sleep at home, wait) matters more with long
days. That belongs to the life-sim area, not here.

Recommendation: keep 120 as the rule. For the play-test build, offer a host setting with 30 / 45 / 60 / 120 and a
review key to jump the hour, so he can judge them in play. Changing the default needs a TIME-001 revision.

## 8. Streetlights (Proposed)

**Where the data is.** G3a road segments carry the class (arterial, collector, street, lane), width, carriageway,
footway, shared surface and pedestrian priority, and stable ids like `RD-000042:S03` (`RoadGraph.cs:49-68`,
`G3A_REPORT.md:88`). Street furniture was deferred (`G3A_REPORT.md:316`). Kesar's tiles hold 5,052 m of street
centreline: arterial 768 m (20 m wide), collector 768 m (14 m), street 1,976 m (10-12 m), lane 1,540 m (6-9 m), plus
104 galis, 30 chowks and 17 pol gates (`G3A_REPORT.md:45, 51`).

**Placement by the generator.**
- A new pass after the streets (`FPSKitWorldGenStreets` output), before tiles are written. Lamps go at the outer edge
  of the footway on kerbed streets, and on brackets at the slot boundary on shared lanes. They are never on a slot's
  land (WORLD-004), never in a doorway's clear zone (`door_clear_m`), a crossing or a kerb ramp. A check refuses a
  clash before any rebuild.
- Bracket lamps attach to the slot edge from the design's contract (footprint), never to a design's insides
  (WORLD-001, WORLD-005).
- **Stable ids (WORLD-006).** An id made from segment + index would change when spacing changes. So keep a small
  ledger file (`LMP-000001` ...): on regeneration, each lamp is matched to the old one within 2 m and keeps its id; new
  lamps get new ids; removed ids are retired, never reused. State (broken, switched off) lives on the lamp id (WORLD-007).
- Whether lamps become a layer of the frozen M4 map or a generated layer with its own ledger is his decision (M4 is
  frozen).

**Spacing and height per street class [estimate, to be shown to him]:**

| Class | Fitting | Height | Spacing | Pool radius | Count in Kesar [estimate] |
|---|---|---|---|---|---|
| Arterial (Station Road, 20 m) | Pole, both sides, staggered | 9 m | 30 m a side | 14 m | about 51 |
| Collector (Ghat Road, 14 m) | Pole, one side, alternating | 8 m | 30 m | 12 m | about 26 |
| Street (10-12 m) | Pole, one side | 7 m | 35 m | 10 m | about 56 |
| Lane, bazaar (6-9 m, shared) | Wall bracket at the slot edge | 5 m | 25 m | 7 m | about 62 |
| Gali, chowk, pol gate | Wall lamp | 3.5 m | one per chowk or gate, galis every 40 m | 5 m | about 47 + galis |
| **Total** | | | | | **about 240 + galis** |

**How they are drawn.**
- Poles and heads: one instanced or combined mesh per tile (as the desert's shared pole mesh), so 2-4 draws a tile.
- Emissive head: a separate small material. Its brightness follows the clock through a shader global (no per-lamp work).
- Glow card: one soft additive billboard per head, from about 30 m. Gives the "light in dusty air" look without bloom,
  and works on Low.
- Light pool: real light on Medium and High; a cheap additive ground quad on Low.
- Real lights: a pool of `Light` objects moved to the nearest lamps a few times a second (the `LampSet`/`LightBudget`
  rule, extended with priority so street and room lamps share one budget). No per-lamp `Light` component is stored.
- Shadows: none by default. High only: the 2 nearest as shadowed spots, if the measurement allows it.
- Required shader work: `KesarRoad.shader` and `KesarGround.shader` must take additional lights (`_ADDITIONAL_LIGHTS`,
  `_CLUSTER_LIGHT_LOOP`). Today a streetlight would light the people and the buildings but not the street under it.
- Low uses the Forward renderer with 4 lights per object (`Mobile_RPAsset`: `m_AdditionalLightsPerObjectLimit: 4`;
  `Mobile_Renderer.asset` `m_RenderingMode: 0`). Streets are one mesh per tile, so Low cannot light them with real
  lights correctly. Hence the quads on Low. Medium and High are Forward+ (`m_RenderingMode: 2`), lights chosen per pixel.
- Later: lamps a car knocks down, using `FPSKitPoles` (LooseProp); broken lamps go dark.

## 9. Night estimates per tier [estimate]

Assumptions: about 240 street lamps over about 0.59 km² (9 tiles of 256 m), about 4-5 within 60 m on average and
10-14 in the dense centre. 1600x900, 30 fps cap (`WorldSettings.json` `kesar.pc_fps`). His laptop's integrated GPU.
No night measurement exists.

| Tier | Real lights | Shadows | Glow | Sun/moon shadows at night | Extra GPU at night | Extra draws |
|---|---|---|---|---|---|---|
| Low (156 m) | 0 (emissive + ground quads) | none | glow cards | none (Low has no shadows) | +0.3-0.8 ms | +10-20 |
| Medium (200 m) | 12 nearest within 45 m | none | glow cards | moon: none, or low-res | +1-2.5 ms for lights | +15-30 |
| High (250 m) | 24 nearest within 70 m | 0-2 spots | glow cards (+ optional bloom) | moon low-res | +2-4 ms; +1-2 ms per shadowed spot | +20-40, +casters per shadowed spot |

One measured anchor from another scene: in the desert, sun shadows cost 6.5-7.5 ms of a 20 ms Medium frame
(`DESERT_BUGS_AND_PERFORMANCE.md:239-240`, release build, 1080p). If the night has no sun shadows, Medium at night may
cost **less** than Medium by day. This is a different scene, so it is a direction, not a number.

Interiors at night: today rooms are lit only by the raised ambient (`KesarWorld.cs:113`). At night that will look flat
or black. The 1-6 buildings in full detail (`kesar_new.full`) need a room lamp each, from the same light pool. Lit
windows on far buildings need an emission mask in the building shader. That touches approved designs' materials, so it
must be per type and shown to him first.

## 10. Visual proposals to show him, and how to render them

Four looks, side by side, before any code change goes in: **daylight (morning), dusty afternoon, sunset, night**.
Optionally a fifth, the dust storm preset. Each from the same three spots: the long street, the bazaar and a gali
(tour spots exist: `Build/Kesar/tour-2/*.png`, with their positions in the `.json` files).

How to render without a heavy laptop run:

| Way | What it shows | Load | Status |
|---|---|---|---|
| A. Blender mock (Eevee, 1280x720, one frame each) of the approved street scene (`BuildingApproval/KesarStreet_01`), with world fog, sun colour and point lights set to the proposed palette | The mood and colours. Not the game's shaders | Light: seconds to a minute a frame. Blender is used locally already | Proposed |
| B. Paint-over of existing tour pictures: apply the proposed haze curve offline with a small script using the tour picture plus a distance estimate | Haze only, by day. Cheap, but no real depth | Light | Proposed. No depth buffer was saved, so it is approximate |
| C. The game itself on the laptop: `UNITY_GRAPHICS=1` captures or the tour, after the code exists | The truth, with costs | One Unity run, about 10-20 min. **Only at a time he picks** (memory: ask before local runs) | Existing tool |
| D. The Studio with a software GPU (Xvfb + Mesa llvmpipe) | Real game pictures without the laptop | Free Studio time; slow frames are fine for stills | **Unverified.** CLAUDE.md says graphics stay on the laptop. A 30-minute test would settle it |

Recommendation: A now (no game code needed), then C once, after steps A1 and B2 below.

## 11. Steps, hours and dependencies

Hours: coding = writing and fixing code. Studio = compile, checks, Kesar rebuild (7.6 min each,
`FP14_STEP3_REPORT.md:172`), Linux build (2-13 min, same table line 178), plus reruns. Laptop runs are separate and
only at his time.

| Step | What | Coding h | Studio h | Depends on |
|---|---|---|---|---|
| A0 | Find out what the player really shows: post passes on or off, haze on or off (read his Player.log; one Studio build with the strip fix) | 1-2 | 0.5-1 | - |
| V | Visual proposals, way A (Blender mock), four looks | 3-5 (local Blender, light) | 0 | WORLD-009 band choice is made from these |
| A1 | Haze rework: fixed metre bands, sun in-scatter, height density, sky palette, no edge, indoor suppression, radius on tier change | 8-12 | 1-2 | V approved; WORLD-009 bands chosen |
| A2 | Local dust puffs and sheets, pooled, wind | 4-6 | 0.5 | A1 |
| A3 | Post effects: strip fix or bloom decision; DoF removed | 1-2 | 0.5 | A0 |
| B1 | World clock: owner, save fields, catch-up, pause rule, host sync stub, review key, tests (quit/reopen, clock backwards, save kill) | 8-12 | 1.5-2 | Rules keeper: TIME milestone, pause decision, day length |
| B2 | Sun, moon, ambient, reflection, sky and haze palette from the clock; stepped sun | 6-10 | 1 | B1, A1 |
| C1 | Streetlight generator: placement, clash checks, id ledger | 10-14 | 2-3 | G3a road data (exists); M4 decision; slot contracts |
| C2 | Streetlight runtime: emissive heads, glow cards, shared light pool, Low ground quads; road and ground shaders take extra lights | 8-12 | 1-2 | C1, B1 |
| C3 | Night extras: room lamps in full buildings; lit windows per type (after a proposal) | 8-14 | 1-2 | C2; building owner (approved designs) |
| M | Laptop measurement: day and night walk per tier (`Tools/walk-bench.sh`, on mains) | 1 | 0 (laptop 1-2 h, his time) | A1, C2 |
| **Total** | | **58-90** | **9-14** | |

Parallel work: A0/A3 and V can start at once. B1 does not need A. C1 does not need B (it only needs road data). One
Studio job at a time.

Dependencies on other areas:
- **Rules keeper:** WORLD-009 approval and bands; TIME-001/002/003 moved into the demo; a new streetlight schedule rule;
  a pause decision (TIME-003).
- **Population and life sim:** people by hour, shops opening and closing, sleeping (HEALTH-002) all read the clock.
  Fewer people at night must still keep PROTOTYPE-002 (nobody appears in view).
- **Vehicles:** headlights and tail lights at night; lamps a car knocks down; the driving radius question in WORLD-009.
- **Police and combat:** sight checks should use `SightLimitM`, and later a shorter limit at night.
- **Sound:** night ambience, lamp hum, a different city bed. Sound is missing altogether (play-test item 1).
- **HUD and map:** a clock on the HUD; the map shows lamps or not.
- **Buildings:** lit windows and room lamps touch approved designs; per type only (feedback: scalable means per type).
- **Release build:** the stripped-shader log line must be gone (QA R-07).

## Decisions for Ishaan

1. **Haze bands.** WORLD-009 r3 bands (0-12 / 12-40 / 40-80 / 80-120 / 120-156) or the 0-30 / 30-80 / 80-156 bands, and
   should the near bands stay the same on every tier (recommended), with only the far end changing?
2. **Sky colour.** A dusty ochre-grey sky by day (no clear blue overhead), shown in the four mock-ups first?
3. **Bloom.** No bloom in the first demo, with glow cards for lamps (recommended), or bloom on Medium and High?
4. **Day length** for the play-test: keep 120 minutes (TIME-001) and add a 30/45/60/120 host setting to try, or change
   the rule?
5. **TIME-002 in the demo.** Should the clock keep running while the game is closed (recommended: it is cheap here), or
   record the demo as an exception?
6. **Pause.** Does pause stop the clock? TIME-003 says time never stops.
7. **Start hour** for a new or older save (for example 16:00, so dusk comes in the first session).
8. **Streetlights in the map.** A new layer of the frozen M4 map (needs his approval), or a generated layer with its
   own id ledger (recommended)?
9. **Lamp style and colour.** Sodium orange (about 2,000 K), white LED (about 4,000 K), or a mix by street class; and
   the spacing table in section 8.
10. **Night light budget.** Real lights per tier (0 / 12 / 24 proposed), and shadowed lamps on High or none.
11. **Lit windows.** Allowed on approved designs (per type, after a proposal), or only room lamps in full buildings?
12. **Visual proposal method.** Blender mock-ups now (no laptop load), and one laptop capture run later at his time?

## Risks

- **The built player may not show what the editor shows.** If post passes do not run in the player, the Neutral tonemap
  and colour grade are missing there. Any look tuned in the editor could be wrong in his build. Settle step A0 first.
- **No GPU numbers.** Every frame cost here is an estimate. The Studio cannot measure GPU time; the laptop overheats
  (memory: 100 C) and needs mains for benchmarks. Night with 12-24 lights is the largest unknown.
- **Haze nearer means less visible town.** Starting at 20-30 m hides more of the bazaar. Too much and the streets look
  washed out. Show the mock-ups before tuning.
- **Shader variants.** Adding extra-light keywords to the road and ground shaders adds variants: longer Studio
  builds and more memory. Small, but it adds up with the other areas' shader work.
- **Low tier streets.** Forward with 4 lights per object cannot light tile-sized street meshes. Low depends on quads
  and emissive only. If he plays on Low, the night will look simpler than on Medium.
- **Shadow shimmer.** A moving sun makes shadows crawl. Shorter days make it worse. Stepped sun updates are needed.
- **Clock catch-up surprises.** With TIME-002, a player may return at night every time. A skip-time action is needed
  soon after.
- **Stable lamp ids.** A naive id from the segment and index breaks WORLD-006 the first time spacing changes. The ledger
  must exist from the first build.
- **Interiors at night.** Without room lamps, homes and shops go dark at night, which conflicts with "houses are empty
  and lifeless" (item 13) even more.
- **Rules.** TIME rules are M3 and not implemented; WORLD-009 is proposed. Building any of this in the demo needs the
  rules keeper first, or the work drifts from the catalogue.
