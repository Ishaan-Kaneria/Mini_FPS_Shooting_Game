# Lane C (atmosphere) progress

Lane C was called workstream/lane B until 2026-12-24 (`Docs/direction/PARALLEL_LANES.md`); this folder keeps its old name.
Files: KesarSky, KesarDust, KesarWeather, AtmosphericVisibility, Assets/Shaders/Atmosphere, DustySky.shader,
KesarWeather.json, FPSKitKesarSky, Tools/kesar-look-preview.sh, Docs/direction/b/. Everything is experimental:
WORLD-009 is proposed (tunables in KesarWeather.json, provisional); one clock (TIME-001/004/005). His Doha photograph is
a reference only, never a texture or asset.

## Done (passed VerifyKesarSky on the Studio, 49 checks, in the PT-1a candidate)
- B1 haze curve, sky by the hour, sun and moon on KesarClock, dust round the eye, weather presets.
- B2 approval looks (`-kesarLook`, cameras.json), LookPlaces, WORLD-009 weather checks, night on the clock.
- B3 `Tools/kesar-look-preview.sh` (8 previews, `--full` 40; his laptop only, when he schedules it).
- B4 haze follows a tier change at once; night lighting levels; provisional streetlight ledger generator
  (`FPSKitKesar.StreetLights`, `Docs/direction/b/streetlights_provisional.json`); `-kesarDayDemo`.

## C1 environmental transitions and ground-level dust: READY FOR STUDIO (branch lane/c-atmosphere-next)
- Weather calendar (`KesarWeather.json` "calendar"): each game day is one kind of day (normal 5, hazy 2, after rain 1,
  afternoon dust storm 1), fixed by the day number and a seed, so it is the same for every player and after every reload,
  with nothing saved. Day 1 is always normal. Each step blends in over its own game hours (a storm builds over 1.5 h,
  peaks 15:00-16:00, clears over 1.5 h). Every kind ends on night haze at 20:00, so midnight never jumps.
  `KesarWeather.AutoState(day, hour)`, `Evaluate(hour, day)`, `DayType(day)`; `KesarSky` passes `KesarClock.DayNumber`.
- Dawn and dusk blends: the sky keys are joined by a monotone cubic per channel (no pause at each key, no overshoot)
  instead of an eased step per segment.
- Ground-level dust behind the driven car: `KesarDust` raises puffs at the two rear wheels of `DrivableCar.Driving`
  (read only), from 3 m/s, ramping to 0.5 a metre by 8 m/s, times the weather's ground dust and the tier's share, none
  indoors; 40 alive at most (High). Numbers in `KesarWeather.json` "dust" (`car_*`).
- New checks in VerifyKesarSky: CALENDAR-DAYS, CALENDAR-SMOOTH, CALENDAR-STORM, SKY-C1 (dawn, dusk), CAR-DUST.
  Python mock-ups of the same maths: days 2-801 normal 430 / hazy 178 / storm 104 / after rain 88; largest visibility
  step 3.2 m per 36 game s; storm day 11:30 175 m, 13:45 109 m, 15:00 45 m; sky steps at most 0.0056 per 36 game s.

### Studio steps (A's queue; one job)
1. `CompileCheck`. PASS: no errors.
2. `FPSKitBatch.VerifyKesarSky`. PASS: `[KesarSky] ALL PASS`, exit 0, about 54 checks; the new ones CALENDAR-DAYS,
   CALENDAR-SMOOTH, CALENDAR-STORM, SKY-C1 (dawn, dusk), CAR-DUST all PASS, and the earlier 49 still pass (SKY-SMOOTH,
   NIGHT-CLOCK, LOOKS-HELD, WEATHER-API in particular, since the sky curve and the auto weather changed).
3. No scene rebuild is needed (no builder change); the car dust appears in the next player build that includes this.

## Next
- C2 skybox and sun/moon disc quality against the reference (DustySky.shader, KesarSky).
- C3 streetlight runtime behind a switch, off by default, from the provisional ledger; no lamp models (ConceptApproval only).
