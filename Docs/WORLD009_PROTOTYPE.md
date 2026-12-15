# WORLD-009 atmospheric visibility: prototype (2026-12-14)

His brief of 2026-12-14, items 9-16. **WORLD-009 stays proposed.** Every value below is the prototype's own setting
(`AtmosphericVisibility` fields and presets). None is typed into gameplay code, and no game system reads them yet. The
recommendations at the end are for his approval through the rules keeper.

The prototype was built after the D pilot's baseline (configurations A and B measured without fog), in the pilot's test
environment.

## What was built

- `Assets/Scripts/Runtime/AtmosphericVisibility.cs`: the settings, six presets, culling caps, silhouette tint, near dust
  and a shared sight limit.
- `Assets/Shaders/Atmosphere/RadialAtmosphere.shader`: one full-screen pass after the opaque geometry.
- The pilot scene (`FPSKitDPilot.AtmosphereSetup`): a far ring of D copies to 330 m, silhouettes, and the comparison
  configurations.

### A circle round the player, not a plane

URP's built-in fog uses each pixel's depth along the view direction. An object at the radius near the side of the
screen (90 degree horizontal view) has only 71 % of that depth. With culling by true distance, it would vanish while
still 30 % visible. That is the "square boundary and popping" his item 9 rules out. The prototype therefore computes the
haze from each pixel's true distance to the eye, reconstructed from the depth buffer, in one full-screen pass: no blur and
no volumetric marching. The camera's depth texture is requested only while the pass runs.

### Bands (scale with the radius)

| At 156 m | At radius r | Haze (normal dusty afternoon) |
|---|---|---|
| 0-12 m | 0-0.077 r | none; highest detail (LOD0) |
| 12-40 m | to 0.256 r | none; simplified (LOD1 starts at 12 m) |
| 40-80 m | to 0.513 r | light dust, 0 -> 0.18 |
| 80-120 m | to 0.769 r | increasing haze, 0.18 -> 0.55 |
| 120-156 m | to r | heavy dust and silhouettes, 0.55 -> 1.0 (complete) |
| beyond 156 m | beyond r | ordinary buildings and trees culled, never seen to go |

Transitions are continuous: piecewise linear, with a curve on the last band, so there is no hard edge. Low-lying dust
adds a little haze near the ground. The sky takes the haze toward the horizon.

### Silhouettes (item 10)

Kesar Qila, Vara Spire and the mountain horizon (the terrain's highest elevation angle every 2 degrees from 1.5 to 25 km)
are lightweight meshes: 12 triangles per landmark and 360 for the horizon band. They sit at their true bearings from the
neighbourhood's centre, drawn at 900 m with their true angular size. They are drawn after the haze with a preset tint (how
much shows through: 0.8 in a clear morning, 0.05 in a dust storm) and are depth-tested, so nearer buildings hide them.
They are never drawn through walls.

### Presets (item 11, experimental; no weather simulation)

| Preset | Radius scale | Haze at 80 / 120 m (of 156) | Silhouettes | Near dust |
|---|---|---|---|---|
| clear morning | 1.25 | 0.08 / 0.35 | 0.8 | 2/s |
| normal dusty afternoon | 1.0 | 0.18 / 0.55 | 0.55 | 6/s |
| dusty evening | 0.9 | 0.22 / 0.62 | 0.5 | 8/s |
| thick dust storm | 0.45 | 0.40 / 0.85 | 0.05 | 40/s |
| clear after rain | 1.4 | 0.04 / 0.25 | 0.9 | none |
| industrial haze | 0.8 | 0.25 / 0.65 | 0.35 | 4/s |

Near dust is at most 120 particles within 8 m of the camera.

### Independent settings (item 14)

Each of these is its own field:
- Atmospheric radius: `radiusM` and the preset's scale.
- Geometry render distance: `geometryRenderM`; by default the radius.
- LOD distances: `BuildingLodDistances`, perf.json bands 12/60/150 m.
- Detailed NPC simulation distance: `detailedSimulationM`, 60 m.
- Background simulation distance: `backgroundSimulationM`, 512 m.
- Streaming/prefetch distance: `prefetchM`, 384 m.

The last three are recorded only; no system reads them yet. Distant NPCs, buildings, inventories and saved state are never
removed: only drawing stops beyond the radius. The world grid stays 128 m cells, 256 m tiles and 1,024 m regions;
prefetching at 384 m prepares the next tile before arrival.

## Gameplay fairness (item 12): proposal

- **One sight limit for everyone:** players, NPCs, enemies and police. `AtmosphericVisibility.SightLimitM` with
  `WithinSight(viewer, target)`. Physical line of sight is still checked inside it, and hearing stays separate.
- **Co-op:** the host decides the radius and conditions (weather, time of day, preset). It sends one value and a preset
  index (a few bytes, on change), and every client uses the host's `SightLimitM` for gameplay.
- **Graphics settings never change gameplay sight.** A device may draw less, with a shorter geometry distance and stronger
  haze, but never more than the shared limit: drawing is capped at the shared radius on every device. A High-tier PC
  therefore gains nothing an Android phone lacks.
- **Android and PC compatibility:** the gameplay limit is a number, so it is identical everywhere. Only how the haze looks
  differs.

Nothing in `MULTIPLAYER.md` or the approved rules is changed by this prototype.

## Driving (item 13): analysis, not a rule

At 100 km/h (27.78 m/s): 100 m gives 3.6 s, 156 m 5.6 s, 200 m 7.2 s, 250 m 9.0 s, 300 m 10.8 s of warning.

A driver needs about 1.5 s to react plus the braking distance. At 100 km/h on dry asphalt that is 42 m plus 55-60 m,
so about 100 m to stop. On foot (1.4 m/s) 156 m is almost two minutes of walking.

| Option | For | Against |
|---|---|---|
| Fixed radius | simplest; identical for all | 100-156 m is a short look-ahead at highway speeds (3.6-5.6 s) |
| Longer on major roads | expressways and arterials read further, as real ones do | the radius changes as you turn into a street |
| Weather-dependent | storms feel dangerous; clear days open up | needs care so a storm does not make driving unfair |
| Longer while driving (enter/exit the vehicle) | more warning at speed | the view jumps when you get in or out unless faded |
| Prefetch by speed | streaming keeps up | memory peaks at speed |

**Suggested for evaluation:**
- Keep the gameplay sight limit fixed per condition.
- While driving, raise only the drawn radius, by 50 m above 60 km/h, faded over 2 s, never beyond the High-tier
  maximum.
- Prefetch streaming by speed: 384 m on foot, 384 m + 6 s of travel when driving.

His decision.

## Measurements

Measured in job 20261214-142257-check (CPU only, on the Studio; no GPU, so these are geometry estimates, not frame times).
Fast routes over the bazaar plus a far ring of 2,260 optimised D copies out to 330 m:

| Configuration | Triangles | Renderers / draws | vs B' |
|---|---|---|---|
| B' (no haze, buildings culled at 400 m) | 22.1k | 351 | baseline |
| 100 m radius | 7.8k | 47 | -65 % tris, -87 % draws |
| 156 m radius | 12.2k | 102 | -45 % tris, -71 % draws |
| 200 m radius | 14.3k | 155 | -35 % tris, -56 % draws |
| 250 m radius (High/PC candidate) | 17.2k | 227 | -22 % tris, -35 % draws |
| 300 m radius (High/PC candidate) | 20.1k | 300 | -9 % tris, -15 % draws |

The haze itself draws no geometry: its cost is one full-screen pass, which only a GPU can measure (his phone, with
approval). Silhouettes from the neighbourhood's centre: Qila 3.9 km away, top 3.07 deg above the eye; Spire 1.3 km,
10.29 deg; mountains up to 3.37 deg.

Still to measure:
- **On his phone (only with his approval):** the pilot APK runs every configuration on identical routes at 30 fps:
  - A (original) and B (optimised), without haze (the baseline);
  - B' (with the far ring);
  - for each radius: haze with culling, culling only, and haze only. This separates the haze pass's GPU cost from the
    culling saving.
  - the High/PC candidates, then a 10-second look at each preset.

  It records frame-time percentiles, draw calls, batches, SetPass, triangles and memory.

## Recommendations (to complete with the measurements)

1. Radius per tier (he set these as provisional on 2026-12-14; data in `Assets/Resources/WorldSettings.json`): Low 156 m (draws -71 % on the CPU estimate, and the brief's
   own default), Medium 200 m, High/PC 250 m. Beyond about 250 m the saving falls off fast (300 m saves 15 % of draws),
   so the High radius is chosen for look, not cost.
2. Weather and time: the six presets as a starting set, with radius scales 0.45-1.4.
3. Major roads and driving: the drawn radius grows while driving; the gameplay limit does not.
4. Multiplayer: the host-authoritative shared limit above.

WORLD-009 stays proposed until he approves it through the rules keeper.
