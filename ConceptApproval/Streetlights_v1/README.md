# Streetlights_v1: Concept only, NOT approved, not integrated

One original streetlight family for Kesar, a design per street class (main road, residential, bazaar, old-city gali /
chowk / pol gate, bridge, public space and park, future industrial). Open `index.html`.

- `svg/01..07_*.svg`: elevations at 1 m = 40 px with a 1.75 m person, head height, reach, colour temperature, pool
  radius and spacing on each.
- `index.html`: the drawings, the spacing and count table per class (about 240 for the audit's classes, about 440 with
  galis, bridge and public space; estimates), mounting rules (footway furniture strip or wall brackets, never in a door
  clear zone, crossing, ramp or lane), colour temperature per area with sRGB hex, how a lamp is drawn (emissive head,
  glow card, pooled real lights, Low ground quads) and the Low / Medium / High table.
- Sources: `Docs/direction/audit/ATMOSPHERE_CLOCK_LIGHTS.md` sections 3, 8 and 9; `Docs/G3A_REPORT.md`;
  `Docs/direction/ROADMAP_V2.md` section 18.
- There is no generator, placement or runtime code. Nothing in the game reads this folder. The night pictures in
  `../Atmosphere_v1` use these heights, spacings and colours.
