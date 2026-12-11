# Characters: player and NPCs

Status: design (2026-12-06), nothing built. Identity rules are in `MULTIPLAYER.md` ("Five identities").

## One model for everyone

The player is a citizen like any other: player characters and persistent NPCs are the same kind of record, keyed by
**CharacterId** (never a fixed record number). A record is an id plus **separate component tables**, each versioned on
its own so a new field never resets a save:

| Component | Holds |
|---|---|
| Identity | name, birth date, nationality, citizenship, residence (EntityId), digital id, occupation, appearance, voice |
| Body | health, stamina, strength, fitness, hunger, thirst, energy, sleep, injuries, medical history, sight and hearing |
| Finance | account ids (money lives in the ledger, `ECONOMY.md`), salary, loans, recurring costs, owned entity ids |
| Legal | per country: id, licences, passport, visas, criminal history, fines, court cases, standing |
| Relationships | an edge list (CharacterId, kind, trust, affection, respect, history) |
| Personality | honesty, loyalty, greed, kindness, courage, ambition, intelligence, patience, preferences, goals, values |
| Skills | driving, swimming, running, negotiation, trading, engineering, medicine, technical, social, abilities |
| Social | Humanity, reputation per place and group, recognition, contribution, memories (significant events only) |
| Schedule | home, work, routine, next event time |

Fixed definitions (occupations, currencies, skills, abilities) are ScriptableObjects; changing state is plain data.

## Simulation tiers

| Tier | Who | How it runs |
|---|---|---|
| 1 | family, close friends, partners, employees, story characters | full record, memories, schedule; scheduled events |
| 2 | shopkeepers, neighbours, employers, doctors | full identity, simple schedule and economy; scheduled events |
| 3 | pedestrians and commuters near a player | drawn from settlement statistics with a fixed seed; promoted to tier 2 on a meaningful interaction (same id kept) |
| 4 | everyone else | numbers per settlement (population by occupation, money flows) |

Off-screen people are never ticked per frame: each has a "next thing at time T", and time away is caught up from
elapsed time. With several players far apart each region gets its own tier-3 budget out of the host's total
(`MULTIPLAYER.md`). Duplicates are prevented by ids: a tier-3 face that becomes tier 2 keeps its id and seed.

## Humanity and memory

Humanity measures contribution to others (helping across a road, a stranded traveller, a hospital run, food, returned
belongings, employment). It is independent of reputation, criminal history, wealth, relationships and political
influence. Anti-farming: diminishing returns per recipient and per kind of act, and no reward for an act the player
caused. Important acts become memories on the people involved (per CharacterId pair), which later opportunities read.

## Relationships, marriage and staff

Each NPC weighs the player by its own priorities (emotional connection, money, job, criminal history, health, Humanity,
reputation, loyalty, ambitions, family). NPCs may accept, refuse, delay or end. Irreversible hostile acts against
family, partner, friends, bodyguards or employees ask for confirmation first, naming the consequence. Staff weigh
offers by salary, employer reputation and record, conditions, trust and commitments, and may ask for raises or quit.
