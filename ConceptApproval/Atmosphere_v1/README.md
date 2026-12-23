# Atmosphere_v1: Concept only, NOT approved, not integrated

Four looks (morning, dusty afternoon, sunset, night) from three Kesar spots (long street, bazaar, old stepwell plot),
shown beside the original game capture. Open `index.html`.

- These are **paint-overs** of the 2026-12-17 tour captures (`Build/Kesar/tour-2/*.png`), made by `paint_over.py`
  (Python, Pillow + numpy). They are **not engine output**. Distance is a hand-fitted model of each shot (no depth buffer
  was saved); `images/*_depth.png` shows it.
- Proposal shown: clear 0-30 m on every look, warm haze from 30 m, stronger haze and desaturation to the visibility
  edge (220 / 156 / 150 / 120 m), sun in-scatter, ochre-grey zenith with a warm horizon equal to the haze colour, soft
  clouds, landmark silhouettes capped so they stay readable, and at night streetlights per `../Streetlights_v1`.
- Band numbers, colour hex values and the list of engine changes (from
  `Docs/direction/audit/ATMOSPHERE_CLOCK_LIGHTS.md`) are in `index.html`.
- Nothing in the game reads this folder. No Unity, Blender or game run was used.

Rerun (about 5 s a picture, 1 min in all):

    python3 -m pip install --target /tmp/pylib numpy      # only if numpy is missing
    PYTHONPATH=/tmp/pylib python3 ConceptApproval/Atmosphere_v1/paint_over.py
    PYTHONPATH=/tmp/pylib python3 ConceptApproval/Atmosphere_v1/paint_over.py --index-only   # page only

Files: `paint_over.py`, `index.html`, `images/` (18 PNGs, 1200 px wide for the pictures, 800 px for the distance maps).
