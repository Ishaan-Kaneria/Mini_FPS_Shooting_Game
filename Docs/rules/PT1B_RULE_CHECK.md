# PT-1b pedestrian reactions against the rulebook (keeper, 2026-12-25)

His PT-1b brief: danger reads of approaching cars, flinch and panic, falls and injury from strikes, witnesses.

## Already allowed by approved first-playable rules (no rule change needed)
- **Injury from vehicle strikes, thrown objects and combat**: NPC-009 (approved, first-playable): through the health system, damage
  scaled by impact speed; contact, attacks and vehicle impacts kept apart. Kesar citizens having no `Health` today is an
  implementation choice (KesarPeople.cs comment "nothing can hurt them"), not a rule. Lane G adds it at PT-1b, with B's checks updated.
- **Danger reads of approaching cars**: NPC-011 (approved, first-playable): notice cars from direction and speed, step to safety,
  react to horns, natural reaction times.
- **Stagger and fall from contact**: NPC-008 (a sprint collision may make the NPC stagger or fall and get up).
- **Witnesses**: LAW-001..009 (approved, first-playable).

## The gap: fear reactions are scheduled "later"
FEAR-002 (fear calculation) and FEAR-003 (fear-based reactions: cautious, stop, avoid, move away, run, seek safety) are approved but
milestone **later**, and the code's "run only from gunfire" is the M1 stand-in. Flinch and panic at PT-1b need FEAR-003's reactions
now. Proposal for his approval (PROTOTYPE-004/005 scope):
1. FEAR-003 milestone later -> first-playable, unchanged in meaning.
2. A first-playable subset of FEAR-002: fear rises from four sources only (gunfire seen or heard, a car approaching dangerously
   (NPC-011's danger read), a strike or injury seen, a defeated body seen); weights and decay as data (FEAR-002 `weights`, now TBD,
   get provisional numbers). Reputation (FEAR-001/004/006) stays later.
3. NPC-006 (persistence after injury, G3): an injured citizen keeps its identity at least until the PT-1b session ends; full
   persistence stays at G3.

Owners: the people files are lane B's (population); the hit and health parts are lane G's; lane A wires them.
