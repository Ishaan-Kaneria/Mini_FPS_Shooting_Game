# Game vision

Approved by Ishaan 2026-12-06 (his "Project master vision" brief, with his corrections). Replaces `VISION_2200.md`
(kept for history). Story specifics are provisional: see `STORY.md`.

## What it is

An original first-person bodycam open world where the player is **an individual living inside a functioning
civilization**: a job, money in several currencies, relationships, property, a legal record, a body that tires and heals.
Behind it runs a revenge story that leads to the Supreme Leader. Every major decision has consequences.

- **Balance:** about 65% life simulation, exploration, relationships, work, travel and economy; 35% action, conflict and
  story challenges. Guidelines, adjustable.
- **Play:** offline single player and private online co-op (2-8 players, measured) are both core. Larger persistent
  servers are a possible future (`MULTIPLAYER.md`).
- **Platforms:** Android (a 4 GB phone is the low-end target, 30 fps) and low-end/integrated-graphics PCs are both
  primary; 60 fps where hardware allows. Consoles later. Budgets in `WORLD_ARCHITECTURE.md` are provisional until measured.
- **Roles:** Codex makes the visual direction and textures; Claude Code does architecture, gameplay, simulation,
  procedural generation, integration, optimisation and verification.

## Setting

Around **2300 AD**. Technologically advanced, socially and environmentally broken: dark, smoky, polluted, mechanically
advanced, unsettling, occasionally beautiful and peaceful. Mood: Indian mythological science fiction and the dystopia of
*Kalki 2898 AD* (mood only; everything original). Generations of civilization coexist: present-day ruins (temples,
bridges, roads, factories), abandoned neighbourhoods, megastructures. A building shows the history of its place.

**People** have been half-blinded by generations of screens and live by **hearing**. They move and speak with
machine-like rhythm, slightly zombie-like, each with their own degree of impairment, augmentation and personality. This
shapes animation, dialogue, navigation, civilian behaviour, sound-driven gameplay and public infrastructure (audible
crossings, tactile paving). Blood stays red (half human, half machine), with sparks at implants.

## The world: the Vara Basin (Earth)

25 x 25 km (about 535-537 km2 land, 88-90 km2 water: the Gulf of Mira, reservoirs, lakes and rivers; changed from
500 and 125 to the measured M4 map, his Option B, 2026-12-13). Geography first, then settlements, infrastructure and borders. Each
country spans several biomes; the Frostline Range and the river Vara cross borders. Reference maps:
`Build/Views/earth-concept/claude-references/01-world.png` (countries), `02-transit.png` (rail, bus, ferry, airports),
`03-kesar.png` (the start); `04`-`07` later (villages, road services, high water, local character).

| Country | Identity | Cities | Villages |
|---|---|---|---|
| **Sura** (home) | South Asian futurism, struggling | Vardhana (capital, riverfront, finance, elevated rail), **Kesar** (start: dusty, tenements, solar yard, stepwell, childhood home), Himra (snow, cable cars, hydro, research) | Pine Bend, Harit, Dune End |
| **Veyra** | the global power | Aroha (capital, elevated city of the Supreme Leader, poverty beneath), Elara (medicine, universities, augmentation), Tovan (robot industry, freight, the spaceport) | Fir Vale, East Pass, Mosswick |
| **Namar** | maritime, commercial | Mira Port (capital, canals, floating markets), Luma (beaches, resorts, islands, underwater ruins), Saren (salt, desalination) | Canal Gate, Reed Bank, Red Hills |

Also: Crown Dam, Low Bridge, Salt desert, Gulf of Mira, Black Reef, an island ferry, Vara International and Mira airports,
restricted North Relay, Ash Ridge Military base and Old Quarry. Settlement ladder: capital, major city, secondary city,
town, village, hamlet, isolated property. Every settlement has an economic and geographic reason. Buildings are scenery,
simple service, or fully explorable, chosen by gameplay value and cost.

The existing arenas map into it: Desert Outpost -> Kesar, Industrial Warehouse -> Tovan, Snowbound -> Himra, Rooftop ->
Aroha, Fairground -> Luma, Auger House -> a story location, Mars -> the future planet. They stay as regression grounds.

Later: other regions and planets by spacecraft (Tovan's orbital terminal); interplanetary travel is a late achievement.

## Systems (each has its own doc when built)

- **Characters** (`CHARACTERS.md`): the player and persistent NPCs share one modular data model; NPCs live schedules in
  four simulation tiers; Humanity, reputation, criminal history, wealth, relationships and political influence are
  independent; relationships and marriage need mutual willingness; staff can be hired and can quit.
- **Economy** (`ECONOMY.md`): digital money (chips, terminals, transfers), a currency per country, exchange, salaries,
  rent, loans, bills; integer money; every transaction applied once.
- **Travel:** walking to spacecraft; money, fuel/charge, licences, passports, visas, schedules and weather matter; a
  cheap way home always exists.
- **Crime and law:** temporary wanted status, criminal history, fines, courts, standing per country, reputation; NPCs
  know only what they could know.
- **Health and growth:** fitness from exercise, skills from use, injuries that matter. Futuristic abilities (camouflage,
  short teleport, enhanced hearing...) are modular and data-driven, and concepts until approved.
- **Time:** a shared world clock (120 real minutes per game day, configurable; keeps running while the game is closed, TIME-001/002), schedules, shifts, markets, salaries,
  rent, weather, and events (a flood closes a border bridge; buses re-route; shops run short). The world moves on while
  the player is elsewhere.

## First playable

A true-scale piece of Kesar round the family home and the Old Stepwell that proves the whole loop: wake at home, walk
the neighbourhood, meet a persistent NPC, help a citizen, get a digital payment, buy at a terminal, ride public
transport, return, save and reload with money, relationships, ownership, position and world changes intact. In co-op
too. Expand only after the architecture is verified (`ROADMAP.md`).
