# Studio queue (lane A owns the queue; one Unity job at a time)

Updated by lane A at each job start and finish. Times are UTC (IST = UTC + 5:30).

## Now
- **20261224-135525-check** (started 13:55, ETA ~16:05): full regression on 2f30925d (A through f3901de2, C3j, B2-B4).
  CompileCheck, VerifyStatics, VerifyKesarCars, Walkers, Arrival, Contact, BuildKesarLinux, KS-CAR, drive60/30/15.
  Per-job results: `Build/Kesar/per-job/2f30925d-*` on the Studio.

## Next
- After his PT-1a review (batch): lane D map check `FPSKitKesarMap.Batch` from branch lane/d-map a64eca76 (seconds; PASS = exit 0 and line 1 of Build/Kesar/kesar-map.txt "N passed, 0 failed"); then its two wiring patches (Docs/direction/d/PROGRESS.md).
1. If 135525 passes apart from the accepted bazaar overruns and KC-15: CompileCheck, BuildKesarLinux, kesar-save part `bazaar`
   on HEAD (reporting-only commits 90d248e8, f927733a) for the per-minute overrun record (~40 min). Then push, then PT-1a delivered. STOP.
2. After his PT-1a review: ITEM-006 vehicle persistence; PT-1b.

## Done today
- 040542, 075828, 100756 (PT-1a folded: VerifyKesarSky ALL PASS 49, RebuildKesar with LookPlaces and the ITEM-005 home bay), 121221 (auto-resume duplicate, stopped).
