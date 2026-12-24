# Kesar basketball court v1: site and measured plan (first checkpoint, provisional)

Not approved. Nothing in the game reads this folder. No registry, map, road or slot data was changed. Every number
below comes from `SCRIPTS/make_plan.py` (plain Python, reads `WorldPlan/export/m4_map.json` and `g3a_streets.json`),
which writes `PLANS/court_spec.json`, `PLANS/court_plan.svg`, `PLANS/hoop_elevation.svg` and `PLANS/checks.txt`
(40/40 pass).

## 1. The slot, measured

| Item | Value |
|---|---|
| Slot | `SLT-001624`, key `inf:@358,607`, kind `playground`, no design, `secured: true`, `fixed: false`, `heightLimit: 0.0` |
| Footprint | a true rectangle, **18.000 x 12.000 m** (216 m²). The audit's "about 18 x 12 m" is exact |
| Orientation | long axis rotated 10.79 degrees from world east; Unity placement yaw **+10.787 degrees** about Y |
| Corners (world x, z) | SE -4242.708, 1367.519; NE -4240.462, 1379.307; NW -4258.144, 1382.675; SW -4260.390, 1370.887 |
| Centre | -4250.426, 1375.097 (cell C_064_108, tile T_032_054, region R_08_13); ground datum 140.0 m |
| Entrance (M4, fixed) | one, at -4241.969, 1371.399: on the **east short edge, 3.95 m from the SE corner** (local 9.00, -2.05) |
| Street access | the block's main gali (3 m, gate GTE-000012 on Vav Road to gate GTE-000011 on Kansara Pol lane) runs 2.0 m east of the slot; the entrance is 3.7 m from its centreline. Not on a named street: "Desai ni Pol" in the audit is the block's west street |

Neighbours (gap from the slot edge; none is touched):

| Side | What | Gap |
|---|---|---|
| South | `SLT-001623` courtyard (free) | 1.41 m |
| West | `SLT-000003` family home (F pol-house, its back wall) | 4.61 m |
| North | side lane (3 m), then `SLT-001625` house (B, it-couple) | lane edge 3.06 m; house 6.14 m |
| East | main gali (3 m), then `SLT-001631` vacant | gali edge 2.01 m; plot 5.51 m |
| Further | `SLT-001652` courtyard 6.23 m; `SLT-001630` vacant 6.94 m; `SLT-000300` pol-house 6.98 m | |

### Distance from home: correction

The audit's **25 m is centroid to centroid**. The home's only door is on its **west** side (-4285, 1376.05), onto Desai
ni Pol, and the court is in the block interior to its **east**. The straight line door to gate is 43.3 m, and the walk
is about **229 m**: north on Desai ni Pol 86.5 m, east on Vav Road 49.6 m, in at pol gate GTE-000012 16.3 m, south on
the main gali 72.6 m, 3.7 m to the gate (centreline estimate; the export does not draw the gate-to-pavement link). The
southern way round is about 307 m. The side lane north of the court stops 2.5 m short of the home's back wall, so
there is no short cut; one would need a rear door in the home design or a new passage, which is not proposed.

## 2. The plan (design-local frame)

Origin at the slot centre on the court surface; +X towards the gate (east), +Z towards the hoop (north), +Y up.

**Why the hoop is on the north long edge.** A 15 m-wide FIBA 3x3 court with its 6.75 m arc fits the 18 m axis only with
1.4 m side strips (no room for benches outside the safety strip), and hoop-on-the-short-edge gives only 10 m of width,
too narrow for any arc. With the hoop on the north long edge: the gate is at the far end from the hoop, so people
walk in behind the shooters; the shooter faces north, so the sun is behind them; overshoots go into the 4.5 m fence and
the 3 m gap to the side lane, not into the home.

| Element | Dimension |
|---|---|
| Fence | chain link on the slot edge inset 0.10 m (17.8 x 11.8 m inside); **3.2 m** on three sides (above the double-jump apex of about 3.0 m, so not jumpable; a real body cannot clear it either), **4.5 m** behind the hoop; 22 posts, 60 mm, at most 3.0 m apart |
| Gate | 1.20 m clear, centred on the M4 entrance; 2.1 m leaf with fixed mesh above; hinged on the north jamb, **opens inward** 90 degrees (CONVENTIONS: never onto the lane), self-closing, not `normally_shut`. Humanoid NavMesh (r 0.5) passes |
| Court | **14.0 x 9.3 m** (130.2 m²), X -7.0..7.0, Z -4.8..4.5; acrylic-coated concrete slab flush with the ground (0.15 m deep, hides terrain seams); modelled flat (a real 1% fall would roll the ball) |
| Markings (5 cm, inside the court dimensions) | baseline, sidelines, south edge; key 4.9 x 5.8 m and free-throw line 4.6 m from the board (FIBA); free-throw circle R 1.8 m (far half dashed); no-charge semicircle R 1.25 m; **Kesar two-point arc R 6.25 m** with corner straights at X ±6.10 (0.9 m from the sideline, the FIBA proportion), meeting the arc 2.94 m from the baseline |
| Why 6.25 m, not 6.75 m | the FIBA arc leaves only 0.93 m beyond the top of the arc at this depth and forces the 15 m width; 6.25 m (between the US high-school 6.02 m and FIBA) leaves 1.43 m at the top and 1.9 m side strips. FIBA 6.75 m is kept as option B (court 15 x 9.3 m, side strips 1.4 m, benches inside the 1 m safety strip) |
| Hoop | rim centre 1.575 m in from the baseline (Z 2.875), backboard face 1.20 m in (Z 3.25), pole centre Z 5.40: 2.15 m gooseneck overhang |
| Safety clearance | sides 1.9 m, south 1.1 m (plus 1.43 m of court beyond the arc), north 1.4 m to the fence. Pole padding (0.30 m square, to 2.0 m) starts 0.75 m behind the baseline. Below FIBA's 2 m run-off on the south and north; acceptable for a solo and casual neighbourhood court, and recorded here as a deliberate exception |
| Movement space | the whole 14 x 9.3 m court plus strips: 210 m² inside the fence; nothing stands on the court |
| Throwing positions | 7 around-the-world spots at 4.6 m (W1-W7), free throw (player start), 2 bank-shot spots at 3.0 m, 3 long spots at 6.6 m, 2 corner spots at 6.51 m; every spot keeps a 0.3 m body on the court |
| Spectator area | the east strip by the gate (bench 1.8 m, Z 0.0..1.8) and the west strip (bench, Z -2.9..-1.1): 6 seats, each bench 1.33 m from the sideline. Benches are labelled placeholders |
| Ball rack | east strip, south of the gate (0.4 x 0.8 x 0.9 m): the ball return and the interaction point |
| Light | two placeholder posts in the SW and NE corners (4.5 m, agent 3's "park Kalash post" type 6, not built by this agent) |
| Fence fixtures | optional scoreboard on the north fence (1.2 x 0.6 m, bottom 2.6 m, X -3.2), court-name sign outside the gate, a 0.15 m drain channel along the south fence (visual) |
| Surrounding pavement | inside the fence the strips are plain concrete; outside the fence everything is outside the slot (the gali, the side lane and the gaps belong to G3a and the neighbours) and is not changed |
| Kesar identity | warm sand court, terracotta key, ivory lines, a faded saffron lotus ring beyond the arc, teal gate and pole padding, dust in the corners and at the gate |

## 3. What using the slot needs (approvals and rules)

1. **Ishaan's approval of the design and of using this slot** (WORLD-002 swap into a WORLD-004 reserved slot). The
   brief says "do not permanently occupy the slot": nothing is placed; the design is provisional.
2. **A design contract (WORLD-005)**: kind `playground`, the 18 x 12 footprint, the one entrance at the M4 point, no
   stateful parts except the ball (and the gate, if it gets a state). The slot's `heightLimit` is **0.0**; the court
   needs one: 4.5 m (the north fence, the hoop top 4.1 m) or **5.0 m if the light posts are counted**. Ishaan sets it.
3. **The builder**: `FPSKitKesar.cs:125` refuses a design on an empty plot ("an empty plot cannot take a building yet",
   audit section 3). That is a Unity-side change for the Unity session, not this folder.
4. **Scope (PROTOTYPE-004/005, roadmap M8)**: basketball is milestone M8 and not on the first-playable list, and no
   catalogue rule covers it yet. These assets are preparation only; the activity itself needs rules recorded by the
   keeper (and the G/F key decision noted in the audit) before anything is built in Unity.
5. **Physics layers** (see `GAMEPLAY_SPEC.md`): new layers are provisioned only in `EnsureProjectTagsAndLayers()`, by
   the Unity session.
