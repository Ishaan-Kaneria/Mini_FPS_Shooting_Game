# Asset optimisation (core requirement)

Set by Ishaan 2026-12-06: the game targets 4 GB Android phones and PCs with integrated graphics, so **every** asset
(buildings, interiors, roads, terrain, vegetation, characters, vehicles, furniture, props, first-person assets,
animation, audio, effects, materials, shaders, lighting data, textures, imported packs, generated content) is held to
budgets. Milestone **M1.25** (`ROADMAP.md`) comes before production world generation.

Roles: Codex sets the visual direction and makes new optimised textures; Claude Code owns import policies, integration,
optimisation tooling and verification.

## Hard rules

- **Every existing and future asset category must comply with measured budgets** (his rule, 2026-12-06): imported packs,
  generated assets, AI-generated models, buildings, vehicles, characters, environment objects, furniture, visual effects,
  materials, lighting. "Eventually" for what exists today (brought in by measured pilots, category by category);
  **immediately** for anything new: nothing new enters a build until it passes the audit against the budgets below.
- AI-generated models (any tool) go through the same pipeline as everything else: reduce to the triangle budget,
  re-UV onto the shared library (`optimisation/MATERIAL_LIBRARY.md`), LODs, collision from primitives or a reduced
  hull, pass `AuditAssetCost`; every source and its licence in `LICENSES.md`. No new AI tools or paid services are
  added without his say.

- Never resize or recompress an original source file destructively. Reductions are import settings (per platform) or
  derived assets beside the source.
- Never mass-delete assets. Never bulk-change import settings before the pilot has measured the change.
- Every policy change is reversible (a recorded list of what changed and how to put it back) and measured before/after
  (visuals and performance) on the same hardware, power state, quality tier and resolution.
- Existing user changes are preserved.

## Measuring

`FPSKitBatch.AuditAssetCost` (FPSKit > Optimisation > Audit Asset Cost): read-only; writes `Build/AssetCost/summary.md`
and CSVs (textures, duplicates, materials, shaders, meshes, prefabs, audio, animation, lighting, scenes). It keeps four
sizes apart: **source** (disk), **build estimate** (per platform from import settings, assets a build includes),
**runtime per scene** (what one scene pulls in), **editor measured** (Profiler, inflated by editor copies). The older
`FPSKitAssetAudit` (Tools > MiniFPS > Assets > Audit Unused) splits shipped / generator-only / unused files.

## Texture budgets (low-end Android starting targets; benchmarks, not yet policy)

| Kind | Largest side |
|---|---|
| Small props | 128-256 |
| Furniture | 256 |
| Vegetation | 256-512 |
| Ordinary NPCs | 512 |
| Vehicles | 512-1024 |
| Buildings | 512-1024, shared texture sets |
| Roads, terrain surfaces | 512 |
| Important characters, first-person assets | 1024 |
| Distant buildings | 128-256 |

To evaluate in the pilot: shared texture libraries and material reuse, atlases and trim sheets, texture arrays,
channel packing (metal/AO/smoothness in one map), ASTC on Android with block size by kind, mip streaming, duplicate
removal, colour variation through material properties instead of new textures, dropping maps that add nothing at phone
resolution, Read/Write off unless code reads pixels. Normal maps, masks, alpha, UI and text atlases, lightmaps and HDR
each keep their own settings; nothing gets one blanket setting.

## Geometry and scenes (what the generation pipeline must produce)

Shared meshes; simplified meshes with LODs; GPU instancing for repeated props and vegetation; static meshes merged by
material **and** by spatial region (never one giant mesh that defeats culling); modular building parts; simple
collision (boxes and convex hulls before mesh colliders); distance visibility; interiors streamed separately; gradual
activation of a loaded tile across frames; pooling; few active physics bodies; light navmesh data. Interactive objects
(doors, glass, pickups, anything with a persistent id) are never merged away.

## Findings

First audit 2026-12-06 (`Build/AssetCost/summary.md`, 113 s, nothing changed). Estimates from import settings; a
scene's texture figure is its whole dependency closure, so it can include assets referenced but never drawn: the pilot
confirms the big ones in a player build.

- **Shared base of about 160 MB of Android textures in every scene.** Even The Auger House (126 renderers) and the menu
  pull in 160-173 MB. Whatever every scene references (player body, arms and gun, enemy soldier, blood, UI, previews,
  catalogues) is the first thing to break down: it is paid on every phone in every place.
- **Desert Outpost is far past any phone:** 55,972 GameObjects, 29,633 renderers, **1,516 real-time lights**, about
  630 MB of Android textures, 317 MB of meshes built inside the scene plus 223 MB of mesh assets, 175 M triangles placed
  (every LOD level counted). Each of its six room scenes adds 150-370 real-time lights and 8-21 M placed triangles.
- **Snowbound carries 343 MB of meshes built inside its scene**; Mars 154 MB.
- **Textures:** 1,553 (5.7 GB of sources); 1,020 in a build, about 805 MB on Android / 1,253 MB on PC as imported.
  **No Android overrides at all**, no mip streaming, 126 uncompressed on Android (e.g. the blood splash atlas, 8 MB as
  RGBA32), 162 still 2048+ on Android, skies at 4096 (SnowSky 10.7 MB as ASTC 4x4). 52 byte-identical duplicates (68 MB of
  source). By source, Poly Haven scans are the largest share (467 textures, 359 MB on Android), then Survivalist
  (127 MB) and Fairground (91 MB).
- **Materials:** 1,608 (966 in a build), **123 exact duplicates** in 41 groups; 47 shaders, 40 not URP's own; 33 materials
  on the error shader and 70 on built-in Standard (broken or wrong in URP); 107 transparent.
- **Meshes:** 837 in a build, 4.3 M triangles, about 240 MB of vertex data; 527 with Read/Write on (CPU copy kept). A
  416,000-triangle scanned plastic bottle (Art/DesertMixedUse, among his uncommitted work) and 60-110k-triangle Poly Haven
  boulders and barriers are in a build. 46 prefabs over 5k triangles have no LOD group (11 in a build).
- **Audio** is cheap (about 11 MB decompressed). **Animation** about 37 MB in the editor. **Lighting data** 252 MB on disk.
- **2.3 GB of source files are referenced by nothing** (Rowlan 1.3 GB, AllSkyFree 318 MB, Adventure_Character 192 MB,
  SportCar 112 MB, a Mediterranean ruins kit 90 MB, screenshots 55 MB): no cost to a player, but import time and disk.
  Not deleted (his rule); listed for his decision.

## Pilot

Proposed, not applied. Reversible: only per-platform import overrides and new derived assets; every change recorded
with its previous value in a pilot manifest, with one command to apply and one to revert.

1. **Break down the shared 160 MB base**: list per scene which textures are actually loaded in play (player build,
   memory profiler) against the dependency estimate, and find what every scene drags in.
2. **A representative set, one of each kind**, set to the budgets above with Android ASTC block sizes by kind:
   a vehicle (RMCar26: four 4096x2048 maps), a character (one Adventure_Character man: 4096 maps), a building set
   (a Poly Haven facade/prop group), a vegetation set, a sky (SnowSky), the uncompressed blood atlas, a first-person
   gun. Meshes: LODs and simplified collision for the boulders and barrier; Read/Write off where no code reads them.
3. **Before/after:** close-ups at phone resolution and in play from the realism audit's camera spots (Codex judges the
   look), plus the measurements below on the same machine, power and tier.
4. **Benchmark upgrade first**, then three runs under equal conditions: whole desert, streamed prototype, optimised
   streamed prototype; each isolated (population and autosave off) and integrated (both on). Recorded: average fps,
   1% low, median, 95th and 99th percentile and longest frame; tile load and activation time; process, Unity, texture
   and mesh memory; draw calls; visible triangles; GC per frame; CPU temperature.
5. **Two open faults:** the about-10 s ground wait after a reload (suspected: the whole 158 MB base scene reloads, not a
   tile) and the one-frame missing ground in the first run (suspected: a single centre ray at a ledge; the sphere test
   hid it, so it is re-run with the old ray and the colliders under the player logged).

## Buildings: approved Low-phone strategy (2026-12-13)

Approved by Ishaan with the M4 refinement (`DECISIONS.md` 2026-12-13). The targets are in `WorldPlan/layers/perf.json`;
the M4 frame model (`VALIDATION.md` V25) is a planning estimate, not a Unity measurement.

- **What each design type gets:**
  - a LOD chain (LOD1, LOD2);
  - occlusion culling;
  - a stand-in beyond 150 m;
  - a simplified Low-tier version: its LOD0 exterior and its interior capped by the per-type targets.
- **Full detail within 12 m** on Low (the first LOD band, `bands_m`[0]). This distance is configurable per tier.
- **Higher quality** options stay for capable phones and PCs (Medium and High use the full designs).
- **The original high-detail assets are never overwritten.** Low versions and LODs are separate assets beside them.
- **Pilot first: the D Shop-House.** The pilot shows:
  - the visuals at each distance;
  - the LOD transitions and any popping;
  - exterior and interior triangles;
  - memory;
  - rendering time;
  - measured performance on the target hardware.
- **Stop rule:** after the shop-house pilot, **no optimisation work on the other seven building types** until Ishaan
  has tested the pilot on his phone and approved the results. Mobile testing is deferred; this rule does not block
  geography planning or G1.

## Permanent policies

Written after the pilot has measured them.
