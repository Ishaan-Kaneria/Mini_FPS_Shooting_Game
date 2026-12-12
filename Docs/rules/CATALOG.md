# Kesar game rules

Read the [people](catalog/people.json), [law](catalog/law.json) and [encounter](catalog/encounters.json) records. Design status and delivery status are independent. The initial records capture Ishaan’s 12 December 2026 brief. Existing gameplay implementation has not been audited against these examples.

## First playable milestone

Build one walkable Kesar neighbourhood with the player and residents following simple routes. Revisit the law and household simulation after playtesting the first one or two prototype versions. For now, record new ideas here as design decisions.

## Maintaining the catalogue

Append a record to its domain with the next unused ID, revision 1, one trigger, behaviour and a concrete example. New suggestions start as proposed. Edit a rule under its original ID and increment its revision. Retire a rule by changing its status and incrementing its revision. Keep retired IDs reserved so old saves, tests and discussions remain understandable. Git records the change history. Run python3 Tools/check-game-rules.py from the project root. When implementing a record, reference its ID in the owning system and test, and link the evidence in the record before marking it tested. Keep the explicit numeric setting in parameters. Keep illustrative schedules in examples until approved as tuning values.

## Proposed Unity implementation

Start with typed domain systems for schedules, perception, police, reputation and wardrobe. Import confirmed numerical settings into validated Unity data assets at build time. Give each behaviour one owner. The catalogue prose is for designers. New behaviour families need code and tests; adjusting an existing radius, cooldown or severity table should only require editing data and rebuilding. Have automated tests verify that the runtime configuration matches the catalogue.

For a killing, the authoritative simulation assigns one incident ID and snapshots eligible reporters within 10 m of the attacker. Model their wireless uploads in the same simulation tick. Sample one distinct reporter uniformly, save the winner once and apply one offence. Replays and duplicate deliveries reuse the same result. The police record contains the selected witness, killer and victim. Use the location for dispatch and the incident ID internally for deduplication. Keep the witness field out of profile data sent to the offender. Offline play simulates the wireless devices locally. Identity attribution for sound through an opaque wall awaits a design decision.

Give each resident a stable person ID, household, home, role, work location if applicable, inventory, appearance, timetable and visit history. Store these independently of the visible model. Choose an errand only during a suitable time slot, persist its destination and next eligible time, and resume schedules after interruptions. Simulate distant residents by clock events; instantiate nearby residents for navigation, perception and interactions. A threat can interrupt an errand while the phone reports immediately. Resolve conflicting rules explicitly within their owning system.

## Questions pending design decisions

- A witness behind a wall immediately reports a heard killing. Can the tracker identify the attacker through the wall, or does the station initially receive only the location?
- Crime weights, custody duration, patrol response times and errand probabilities need tuning. A mission villain’s legal status and bodyguards’ treatment as witnesses remain open.
