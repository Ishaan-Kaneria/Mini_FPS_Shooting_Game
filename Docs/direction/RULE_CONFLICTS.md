# Rule conflicts with the 2026-12-23 direction change

**Resolved 2026-12-23 by Ishaan (recorded in the catalogue):** 1 -> PROTOTYPE-006 r3; 2 -> PROTOTYPE-006 r3 names the
demo features; 3 -> NPC-008 r3 + NPC-009; 4 -> TIME-001 r3 (60 min default); 5 -> option A (LAW-001..009 unchanged,
POLICE-008); 6 -> TIME-004 demo exception. 7 -> ECON-004 r3 (credits retired at zero, no conversion) + ECON-005..008. **Still open:** 8 LIFE-008, police sight beyond 10 m
(POLICE-008 question), WORLD-009 bands.

Written by the rules keeper, 2026-12-23. Nothing in the catalogue has been changed: each row needs Ishaan's decision
before any session builds the feature. Rule text is quoted from `Docs/rules/catalog/` as of eff4ef68.

## Blocking (the new direction contradicts an approved rule)

1. **PROTOTYPE-006 r2 (approved), the first public demo.** "Nothing else outside that list is built for it: no combat,
   vehicles, police, new districts or animation polish." The new demo needs vehicles, combat, police and better animation.
   Decision needed: revise PROTOTYPE-006 to the new demo list (and keep "no new districts"), or retire it and write a new
   demo rule once the roadmap is approved.
2. **PROTOTYPE-004/005 (approved), the scope guard.** Only the first-playable list is built; other rules wait until the
   first one or two playable versions are evaluated. Ishaan has now evaluated them (FP1.4, FP1.5, the jobs build), so the
   condition is met, but which rules move from `later` to the new demo must be listed and approved one by one.
3. **NPC-008 r2 (approved).** Bumps, shoves and falls cause "no wound, loss of health or death, ... no witness report or
   criminal record, brings no police." Civilian damage and police reaction to it need a new revision. The prompt already
   says civilian damage waits for his approval.
4. **TIME-001 r2 (approved).** "One game day lasts 2 real hours" (`real_minutes_per_game_day: 120`, a host setting).
   The prompt asks to compare 30, 45 and 60 minutes. Comparing is fine; changing the default needs a revision.
5. **LAW-001 (approved, later), witness radius 10 m centred on the attacker; LAW-002/003 (approved, later):** witnesses'
   wireless devices report at once with name and location. An arcade wanted-star system (crime seen -> stars) does not
   follow these. Options for the prototype: (a) stars come only from LAW-001 witnesses and police who see it
   (POLICE-002), simplified; (b) a separate arcade rule for the demo, with LAW rules kept for later; (c) stars from
   any crime inside police sight or a witness radius, with records and the Crime-Data Station deferred.
6. **TIME-002 (approved, M3).** The world keeps running while the game is closed and catches up on reopening. A day/night
   clock in the demo must either do this or the demo must be recorded as an exception.
7. **ECON-004 r2 (approved).** Demo credits are whole numbers, live only in Kesar's save, never touch Wallet. A
   multi-currency service must take over credits without losing earned ones; the rule needs a revision naming the new owner.
8. **LIFE-008 (approved).** Delivery hand-over is "at that building's entrance". Handing to a real recipient inside
   changes the rule's meaning (revision needed). "Nothing expires and nothing fails" stays compatible.

## Needs a choice but does not block the audit

- **WORLD-009 r3 (proposed).** Bands 0-12 / 12-40 / 40-80 / 80-120 / 120-156 m and height haze from 20 m. The prompt's
  provisional bands are 0-30 / 30-80 / 80-156. Pick one after the visual proposals; then approve WORLD-009.
- **PROTOTYPE-002 r3 (approved).** Nobody appears or disappears in view. A denser crowd and traffic must keep this.
- **NPC-006 (approved).** A crime or injury involving an NPC makes it persistent. Combat will create many persistent
  NPCs; the save budget for them needs a rule or a demo limit.
- **FAMILY-001 (approved, later).** 3-7 residents per household: matches the prompt. Moving it to the demo is a
  milestone change only.
- **POLICE-001/003 (approved, later).** Patrols and response "grow out of the existing wanted stars and police
  (2026-11-11)": matches the prompt; milestone change only.
- **Grab and throw keys.** Not a rule, but a conflict: G and F are the main game's bomb and use-item keys
  (`ControlSettings.cs:49,53`). Kesar needs its own action map or other keys.

- **Found by the audits (2026-12-23), in the old desert code that would be reused:** police cars may appear in view
  between 60 m and the haze edge (`TrafficDirector.cs:199`), against PROTOTYPE-002 r3; wanted stars come from the crime
  itself with no witness, against LAW-001/LAW-008. Both must be fixed when the code is moved to Kesar, or recorded as
  demo exceptions.
- **WORLD-008 (approved): left-hand traffic.** The desert car and traffic code hard-codes right-hand traffic and a
  left-hand-drive seat in about eight places (`VEHICLES_COMBAT_POLICE.md`). No rule change: the code must follow the rule.
- **Kesar walkers cannot be hurt** (`KesarCitizen.cs:8`, his 2026-12-18 decision, matching NPC-008). Combat needs the
  NPC-008 revision above before they get health.

## New rules the direction will need (to be proposed after the roadmap)

World clock owner and day length; streetlight schedule; population density by place and hour; household occupancy for
the demo; vehicle ownership and theft; civilian injury and defeat; arcade wanted stars; respawn cost; currencies
(ids, precision, exchange bounds); recipient hand-over; arcade high scores and rewards; basketball.
