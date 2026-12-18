# FP1.4 step 1: building triangles (2026-12-18)

Stopped for Ishaan: no setting meets the Medium target without two visible trade-offs, so he chooses.

## What made the street versions grow

- The see-through fix gave every one-sided shelf an underside and cut it round every product standing on it (the products' bottoms lie in
  the shelf's plane): about 4,300 triangles per goods shop, in the street and full versions.
- Fixing faces in one plane cut walls along each trim triangle in turn; the pieces were slivers.
- The rest is real: balcony and gallery floors and ceilings that vanished from the street now stay (the chawl's galleries add 60 m2 each).

Fixed in `FPSKitKesarGeometry.cs` (commit 76a35652): an underside is cut only where the face's real other side lies (90 % cover, or a piece
of 5 dm2 and more); products are untouched and the underside 2 mm below hides them as a real shelf does. Cut faces are cut along whole
outlines and their pieces joined where two make one convex piece. No approved geometry removed.

| | before the fixes | v2 | now |
|---|---:|---:|---:|
| street versions, all 825 copies | 10,597,015 | 12,463,404 (+17.6 %) | 12,012,447 (+13.4 %) |
| full versions, all copies | 21,912,969 | 23,797,192 (+8.6 %) | 23,241,451 (+6.1 %) |
| electronics shop, street / full | 9,019 / 35,984 | 15,354 / 43,228 | 11,061 / 37,974 |
| kirana B, street / full | 9,853 / 48,024 | 16,674 / 55,372 | 12,145 / 50,464 |

Geometry gate against v2: passes, nothing worse (see-through 429 to 425 confirmed). VerifyKesarData passes.
Pictures from the same spots (`Build/Kesar/step1/compare-0/1/2`): the same; the differences are the camera settling a few mm differently.
Under a shelf (`compare-shelf`): before, the goods' bottoms showed through the shelf from below; now the shelf has its underside.

## Duplicate faces from the fixes (same three corners, same facing)

151 over all types; none removed. 141 are identical copies of their face (no visible effect, 0.01 % of triangles): in every shop
two over the shop front (x 0.8, 3.1 and 3.6 m up, 0.85 m2 and 0.07 m2), the B homes' at 6.36 m (17.9 m2), the police
house's at 0.3 and 6.7 m (3.6 to 5.5 m2), the station's at 10 m (4.6 m2), small trims at 10.6 to 11.5 m on the D shops' backs, the arcade's front at 5.3 to
5.8 m. 10 differ and could flicker, all in the row-house pair: 3 dm2 at (-6.0, 7.18, -4.9) and three 1 cm2 slivers at 2.64 and 5.64 m
(a pink and a cream band). Lists: `Build/Kesar/step1/growth-before/duplicates.csv`.

## Bazaar against the budgets (thousand triangles; Medium needs 540 or less, High 1,380 or less, to leave room for people)

| setting | Medium bazaar | High bazaar | Medium residential street | High residential street |
|---|---:|---:|---:|---:|
| v2 | 651 | 1,615 | 372 | 929 |
| now (fix only) | 614 | 1,526 | 363 | 885 |
| street versions from 26 m (Medium) / 36 m and 6 full (High) | 598 | 1,415 | 362 | 837 |
| 3 full, street 22 m, near 70 m (Medium) / 5 full, street 34 m, near 85 m (High) | 566 | **1,324** | 342 | 768 |
| / 5 full, street 30 m, near 80 m (High) | | **1,285** | | 753 |
| full buildings cast the near version's shadow (no distance change) | 568 | 1,411 | 314 | 740 |
| that shadow and street 26 m (Medium) / 6 full, street 36 m (High) | 552 | **1,325** | 314 | 716 |

Distances are Medium 4 full, street 30 m, near 75 m; High 7 full, street 42 m, near 92 m. Fewer buildings in full detail helps only when
they are in view (the bazaar's fourth one is behind the camera). The shadow trial (`-kesarFullShadowNear`, trial only) looked the same in
the family home and long street views (`compare-shadow-M/H`). Nothing is changed in the game's settings yet.
