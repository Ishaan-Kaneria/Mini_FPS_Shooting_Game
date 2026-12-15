# FP1 Stop A (2026-12-15)

FP1.0 and FP1.1 are done. **Everything here was checked on the Studio's CPU: no GPU, no frame rate, no phone.**

## Results

- **FP1.0 passed** (job 20261215-060829): G3b 23/23, G4 10/10, 1,197 of 1,197 entrances. Graphics checks stay pending
  (3 in G3b, 2 in G4).
- **FP1.1 passed** (job 20261215-071648): 98 checks, 0 failed. The pharmacy met its budget first.
- **The family home fits:** 403 -> 38 draws, so the player can start at home.
- **Low phone:** 284 of 25,260 street views (1.1 %) are over the 110 draws for buildings; the worst is 149. Joining far
  stand-ins brings the worst to 78. That fix is estimated and belongs to FP1.2.

## Optimised buildings

Budgets: 55 draws (provisional, mine: 110 less a typical street view), outside 4,000 triangles (family home 5,000), inside
15,000. Opening parts (doors, shutters, lids) are extra. "Draws after" is the worst single view. The last column is the
share of pixels that differ between before and after pictures, average / worst view; the limit is 3 % on average.

| Design | Draws | Triangles outside | Triangles inside | Opening parts | Pixels that differ, % |
|---|---|---|---|---|---|
| D.pharmacy-a | 1,885 -> **38** | 7,678 -> 3,998 | 43,708 -> 14,999 | 3,136 | 0.26 / 1.16 |
| F.pol-house2 | 403 -> **38** | 6,890 -> 5,000 | 12,466 -> 11,204 | 3,048 | 0.00 / 0.01 |
| D.chai-a | 596 -> **37** | 9,040 -> 4,000 | 18,576 -> 14,999 | 3,048 | 0.02 / 0.11 |
| D.chai-b | 670 -> **38** | 7,912 -> 4,000 | 21,560 -> 15,000 | 3,136 | 0.03 / 0.09 |
| D.closed-a | 426 -> **37** | 9,400 -> 3,999 | 14,736 -> 11,939 | 3,048 | 0.01 / 0.05 |
| D.cloth-a | 807 -> **37** | 8,130 -> 4,000 | 18,244 -> 14,557 | 3,048 | 0.01 / 0.03 |
| D.cloth-ambika | 869 -> **37** | 8,690 -> 4,000 | 20,090 -> 15,000 | 3,048 | 0.01 / 0.06 |
| D.electronics-a | 1,667 -> **37** | 7,646 -> 3,997 | 29,246 -> 14,801 | 3,048 | 0.09 / 0.65 |
| D.electronics-vani | 1,706 -> **37** | 7,886 -> 3,991 | 30,428 -> 14,768 | 3,048 | 0.10 / 0.65 |
| D.hardware-a | 1,635 -> **37** | 8,258 -> 3,991 | 30,436 -> 14,863 | 3,048 | 0.22 / 1.38 |
| D.kirana-b | 1,787 -> **39** | 9,070 -> 3,987 | 42,882 -> 15,000 | 3,200 | 0.47 / 1.74 |
| D.kirana-patel | 1,494 -> **37** | 8,564 -> 3,987 | 38,088 -> 15,000 | 3,048 | 0.54 / 2.34 |
| D.stationery-a | 1,127 -> **37** | 7,750 -> 3,997 | 22,666 -> 14,907 | 3,048 | 0.07 / 0.43 |
| D.sweets-a | 1,084 -> **38** | 8,082 -> 3,991 | 26,152 -> 14,810 | 3,136 | 0.05 / 0.29 |
| D.tailor-a | 672 -> **37** | 9,026 -> 4,000 | 16,752 -> 13,427 | 3,048 | 0.01 / 0.07 |

Doors, storage ids and colliders are unchanged, no surface moved more than 13 mm, and the approved models are untouched.
In the heavily stocked shops, a row of identical boxes became one deeper box, and rear bottles were left out.

## Stand-ins (the types that stay shut)

| Design | Draws | Triangles near / far |
|---|---|---|
| B.it-couple | 435 -> 1 | 400 / 160 |
| B.teacher | 468 -> 1 | 400 / 160 |
| C.rowhouse-pair | 709 -> 1 | 376 / 136 |
| E.arcade-flats | 673 -> 1 | 390 / 160 |
| G.chawl-three | 653 -> 1 | 436 / 136 |
| bungalow.finish | 543 -> 1 | 420 / 154 |
| station.crime-data | 512 -> 1 | 390 / 140 |

Right size, height, colours, trees, canopies and garden walls. Windows are partly missing and balconies are flat; close up
they look plain. The station's yard walls are missing, its sign post is grey, and terrace canopies are grey instead of navy. They cover 585 of 825 buildings. Pictures (left original, right new): `Build/FP1/stand.png`, `Build/FP1/shops.png`.

## Places over budget on Low (the worst 12 of 39)

World x, z: views over, worst draws -> with the fix.

```
-4272,  1344:   5 views, 149 -> 64 (F.pol-house2)
-4272,  1392:   7 views, 142 -> 66 (F.pol-house2)
-4176,  1248:  23 views, 140 -> 66 (D.pharmacy-a)
-4176,  1296:   7 views, 138 -> 68 (D.cloth-ambika)
-4080,  1104:   5 views, 137 -> 62 (D.pharmacy-a)
-4176,  1104:  12 views, 136 -> 68 (D.pharmacy-a)
-4176,  1440:  10 views, 135 -> 76 (D.kirana-b)
-4176,  1152:  17 views, 135 -> 71 (D.electronics-vani)
-4272,  1104:   9 views, 134 -> 62 (D.hardware-a)
-4224,  1104:  10 views, 134 -> 76 (D.pharmacy-a)
-4176,  1200:  41 views, 133 -> 70 (D.cloth-ambika)
-4176,  1344:  14 views, 133 -> 72 (D.pharmacy-a)
```

The two worst are at the family home, the starting point.

## Found on the way

- **The pilot APKs (`DPilot.apk`, `DPilot-testlab.apk`) have inside-out distance models.** The generator is fixed, the APKs
  are not rebuilt. They were never run, and the phone test has moved to FP1's first APK.
- The plan's old draw figure for the D was too low; the plan is corrected.
- On PC, the one unoptimised building allowed in view could pass the High budget (1,088 of 1,000) until the fix is in.

Data: `Docs/optimisation/fp1_buildings.json`. Rerun: `FPSKitBatch.VerifyFp1Buildings` on the Studio, then `wm_fp1_frame.py --collect`
and again without it.
