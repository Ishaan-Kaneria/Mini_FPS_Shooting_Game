# Police car · concept v1

**Concept only, NOT approved; Ishaan chooses.** Nothing here selects a car, changes a rule, the game, `Assets/`,
`VehicleApproval/` or `Docs/`. It answers his decision 8 (ROADMAP_V2 section 16): compare every approved and proposed car,
including the Chevrolet-inspired (Mira) and BMW-inspired (Rivan) review models, and show him before a final choice.

## Files

- `COMPARISON.md`: the table of all eleven candidates (approval, licence, triangles per LOD, materials and pieces,
  interior, doors, seats, drive side, markers, light-bar roof, code fit), the gameplay fit, the ranked recommendation,
  what choosing it still needs, and the risks.
- `Livery_A_IndigoBand.svg`, `Livery_B_SoundWave.svg`, `Livery_C_SteppedArch.svg`: three livery concepts, side and top
  view each, on a generic saloon outline at the reviewed cars' size (not a trace of any model).
- `make_liveries.py`: draws the three SVGs (`python3 make_liveries.py`); colours are the Crime-Data Station's.

## The pictures of the cars themselves

Not copied here. See the review's own sheets: `VehicleApproval/KesarVehicles_v1/Coachwork_v4/Review.jpg` (Mira and Rivan,
body, bonnet, driver and rear views), `../Damage_v3/Review.jpg`, `../Review.jpg`, `../Distance.jpg`.

## How it was made

From existing documents and review measurements, plus two read-only headless Blender imports (through
`Tools/blender-batch.sh`, heat guard on) to count triangles and parts in the six project cars and the three store-pack
cars, which had no per-LOD counts on record. Nothing was saved, rendered or imported into Unity; no Studio, game or
benchmark run; no git change. Draw calls are not measured anywhere: the sheet gives mesh/material pieces as an upper bound.

## Recommendation in one line

Mira as the patrol-car base, Rivan kept for a later interceptor, the project Saloon as the stopgap until Mira is
integrated; livery A first, B as the alternative. Reasons and risks in `COMPARISON.md`.
