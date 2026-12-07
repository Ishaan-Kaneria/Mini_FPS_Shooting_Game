# Decisions

One line each, newest last. Detail lives in the doc named.

- 2026-12-05 Levels give way to free roam; districts play as open world (phase 2a). `PHASE1_DESIGN.md`
- 2026-12-05 Single player runs as a Netcode for GameObjects host on the loopback. `MULTIPLAYER.md`
- 2026-12-06 Master vision approved: life sim 65% / action 35%, Vara Basin 25 x 25 km, three countries, Kesar start, year ~2300. `GAME_VISION.md`
- 2026-12-06 Android (4 GB phone, 30 fps) and low-end PC are both primary; budgets provisional until measured.
- 2026-12-06 Multiplayer is core: offline + private co-op 2-8; M1.5 before the economy. `MULTIPLAYER.md`
- 2026-12-06 Arenas kept as regression grounds and mapped: Desert->Kesar, Industrial->Tovan, Snowbound->Himra, Rooftop->Aroha, Fairground->Luma, Auger House->story, Mars->later planet.
- 2026-12-06 All story names provisional. `STORY.md`
- 2026-12-06 World clock 60 real minutes per game day, configurable, host-authoritative.
- 2026-12-06 Death: wake at nearest clinic, charge by treatment, free basic care; vehicle recovery only when justified. `ECONOMY.md`
- 2026-12-06 Kesar at true scale; first neighbourhood round the family home and Old Stepwell (3 x 3 tiles).
- 2026-12-06 The 144 pre-existing uncommitted changes are categorised, never bulk committed, discarded or stashed.
- 2026-12-06 Incremental, parallel, deterministic generation before Kesar is built (G1-G5). `WORLD_ARCHITECTURE.md`
- 2026-12-06 Full desert rebuild on hold until streaming is measured and the visual direction (Codex) is approved.
- 2026-12-06 Generation approved: 128 m cells, 256 m tiles, arbitrary bounds, deterministic, parallel, resumable, stable ids; 1,024 m storage regions to be confirmed by measured packaging overhead. `WORLD_ARCHITECTURE.md`
- 2026-12-06 M1.5 approved. Money, property, jobs and world progress stay with their world for now; portable progression reviewed later. `MULTIPLAYER.md`
- 2026-12-06 Asset optimisation is a core, project-wide requirement: milestone M1.25 before production generation (audit, reversible pilot, then policies). `ASSET_OPTIMIZATION.md`
- 2026-12-07 Android INTERNET permission accepted (option A): single player is a loopback host and co-op needs it. Offline play stays on the device: no connection needed, no sign-in or servers, loopback-only and self-only host, online only from an explicit multiplayer choice, no analytics/telemetry/ads SDKs; Data Safety answered from a measured traffic audit. `MULTIPLAYER.md`
- 2026-12-07 Generated scenes are never kept in the tracked Build Settings (`FPSKitSceneRegistry`); long term, tiles load through Addressables from generated manifests (proposal, no migration yet). `WORLD_ARCHITECTURE.md`
- 2026-12-07 Destructive git commands are blocked by a hook until the affected work is inspected and preserved. `CLAUDE.md` "Git safety"
