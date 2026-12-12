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
- 2026-12-07 M1.5 co-op transport: Netcode for GameObjects named messages only (no NetworkObjects/NetworkTransform/scene management), positions as `WorldPos` true coordinates, connection approval with `PlayerId|version`, the host's world kept in its own JSON file (`CoopWorld`) with a ledger of decided requests; the single-player save, wallet and `SaveMigration` are untouched. `MULTIPLAYER.md` "M1.5"
- 2026-12-07 The M1.5 two-process test uses a generated 2 x 2 patch of flat 256 m tiles in a small Linux test player, not the desert patch or a district: the checks are streaming, origin and sync, not the art. Industrial Warehouse integration is the next slice. `MULTIPLAYER.md` "Tests"
- 2026-12-08 Buildings: no invisible barriers (colliders are the visible walls, fences, parapets and gates at real height; jumping allowed where a body could, exceptions documented per barrier); parapets and rails 1.15 m; a Resident NavMesh agent type (r 0.3) is prototyped only, the Humanoid type (0.5) stays and no project setting changes without approval; the Kesar Bungalow main door is 0.9 + 0.3 m. `BuildingApproval/CONVENTIONS.md`
- 2026-12-09 Kirana v3 approved by Ishaan as the reference for future Kesar shops. Shared interaction code (ShopLedger, ReachInteractor, ShopTarget, the shop UI) with per-shop data; E picks up, R and the basket's Put back one call one return operation (this visit only, still inside); self-checkout sign and screen; display doors block pickup until opened. PC controls verified; mobile touch pending device testing. `.claude/skills/kesar-shop-interactions/SKILL.md`
- 2026-12-09 Kesar Building Set: Ishaan approved D Shop-House and B Two-Bed House (checkpoint 2 models) and gave the go-ahead for C Row Houses, E Arcade Block, F Pol Khadki and G Mill Chawl to be modelled to the same checkpoint. `BuildingApproval/KesarBuildingSet_v1/REPORTS/CHECKPOINT2.md`
- 2026-12-10 Crime and law: sound can alert the police (the station's listening wall gives a location to investigate, never an identity); identifying an offender needs evidence (witness, report, camera, item, observation); quiet crimes can stay unnoticed; unpaid shop exits are still recorded by the shop, and paying later settles only the matching amount, never unrelated debts or thefts. Kesar Crime-Data Station: Station Road near the bazaar, public front open, staff areas real interiors behind restricted doors. `BuildingApproval/KesarCrimeDataStation_v1/REPORTS/PHASE1_PROPOSAL.md`
- 2026-12-10 Kesar Crime-Data Station finish pass approved (visual) for the Kesar walkthrough; frozen in `BuildingApproval/KesarCrimeDataStation_v1/MODEL/APPROVED_2026-12-10/` (finished and pre-finish blends).
- 2026-12-11 Kesar UI style approved game-wide: pixel-and-glitch (ink-blue panels, pixel borders, ivory text, mint selection, amber outstanding amounts with a label, brief heading scramble). The reference image is an inventory view; the full dashboard has a broader purpose. `Docs/rules/UI.md` "Kesar UI style"
- 2026-12-12 Rule foundation: game rules live only in `Docs/rules/catalog/` (86 records from his rulebook v1.0, three note pages and the 2026-12-10 crime decision; his = approved, suggestions = proposed), validated by `Tools/check-game-rules.py`; CLAUDE.md "Foundation and authority" binds every session; the morning draft (15 records, uncited) renumbered to the rulebook's IDs. World laws as designs/contracts/slots/placements. `Docs/rules/CATALOG.md`, `WORLD_ARCHITECTURE.md`
