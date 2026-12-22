> **Superseded 2026-12-22** (his words: the free PC demo on itch.io by 31 December "replaces the release roadmap I asked for after FP1.5"). Kept for history; not a plan.

# Road to the first public release (proposal, 2026-12-21; nothing here is approved or started)

**There is not enough game yet.** Kesar today is a place: 22 kinds of buildings, stairs and roofs, streets, up to 24 people who give way, and (FP1.5) a
save. You can walk, open things and look around. That is perhaps 10-15 minutes, with nothing to do, no reason to come back and no sound. Of the 100 game
rules, 4 are partly built in code. The parts that make it a game exist only as separate prototypes: the shop with till and basket, and home storage.

## The first hour, if every must-have below is done

| Minutes | What the player does |
|---|---|
| 0-5 | Wakes in the family home and learns to move, open doors and look in the fridge: nothing for the evening |
| 5-15 | Walks to the bazaar, buys at the kirana, pays at the till, carries it home |
| 15-35 | A neighbour with a name asks for help; it pays, and leads to two or three small jobs across the quarter: a delivery to a roof, a repair, a parcel for the chawl |
| 35-50 | Spends the money on something for the home that stays there; the neighbour treats them differently now |
| 50-60 | First hint of the main story, and an evening that ends at home: saved, with a reason for tomorrow |

Only walking, doors, roofs and the save exist in Kesar today. Jobs, story and names are for you to decide.

## 1. Must have (PC)

My time is writing, running and reading results. Studio time is for one job at a time. Both are rough: they come from FP1.4, where a quick check took 4-30 minutes and
the full set 73. Your play-tests and decisions between the steps will take longer than either.

| # | Must have | What depends on it | Main risk | My time | Studio |
|---|---|---|---|---|---|
| 1 | **FP1.5 save** (now) | everything that is earned or owned | a rebuild that renames things | in hand | in hand |
| 2 | **FP1.6**: what your play-test asks for, the narrow-lane block, the walk stops | trust in the streets | two rounds of fixes did not cure the lane | 2-4 h | 4-8 h |
| 3 | **Money, bag, shop and home storage in Kesar**, moved from the prototypes and saved | jobs, buying | two versions of the shop code; nothing may be paid twice | 4-8 h | 6-10 h |
| 4 | **Named people and jobs**: a few persistent neighbours, 4-6 small jobs, a day that passes | the first hour | whether it is fun; only playing shows that | 8-15 h | 10-20 h |
| 5 | **Sound**: steps, doors, street, shop, voices without words. Kesar has none at all, in a world that lives by hearing | the mood, the story | needs recordings or sounds you like | 3-5 h | 2-3 h |
| 6 | **Front end**: title, continue, settings (sound, keys, graphics), credits; review keys off; a release build | the store page | small | 2-4 h | 2-3 h |
| 7 | **A Windows build**, saves and power-loss order tested there too | most PC buyers | only Linux has ever been built and run here; needs a Windows PC | 2-3 h | 3-5 h |
| 8 | **Speed on real PCs**: steady 30 fps on integrated graphics; High's bazaar within budget | requirements on the store page | the Studio has no graphics card: your laptop and 2-3 other PCs must run it | 3-6 h | 3-6 h |
| 9 | **Release checklist** closed (`RELEASE_CHECKLIST.md`), then a small closed test with strangers | release | they find what we no longer see | 3-6 h | 4-8 h |
| 10 | **Store and legal** (below) | release | a pack whose licence does not allow it | 2-3 h | - |

Order: 1, 2, 3, 4, then 5 to 8 in any order, then 9 and 10. The licence check in 10 should come early, before more is built on a doubtful pack.
Total: about 30-55 hours of my work and 35-65 of the Studio. Item 4 decides most of it, and is the least certain.

**Store and legal needs**
- **Accounts and fees** are yours to make and pay: Steam or itch.io for PC, Google Play later. I have not checked today's fees or rules.
- **Licences:** three car packs are not cleared (two have no licence file). Not needed if the release holds Kesar only. The Codex-made art needs a line about how it
  was made, and stores may ask about AI-made content.
- **Name:** the product is still "Mini_FPS_Shooting_Game" by "DefaultCompany", and changing that orphans old saves. A release needs a real name, best given to a
  product of its own. Then a check that nobody else owns that name.
- **Also:** an age rating, a privacy statement (offline: nothing is collected, proven by a traffic check), credits, a support address, pictures and a trailer.

## 2. Can come in an update

- Natural walking and turning, stumbles and falls, reactions by direction, personality, fear and anger (deferred by you).
- Private online co-op in Kesar: the foundation is tested on one machine only, never between two homes.
- Twelve tiles with the bridge; vehicles in Kesar; public transport; more jobs, homes and shops; weather.
- The seven arenas as districts. A first release with Kesar alone is smaller, clearer and free of the old packs.

## 3. Not planned yet

Other cities and countries, courts and visas, marriage and politics, the rest of the main story, abilities, consoles, public servers, Mars.

## Android: a stage of its own, after PC

You stopped phone testing, so nothing in Kesar has ever run on a phone. No date can be promised until it has. The stage needs:

- **A real 4 GB phone**, and better also one mid-range phone. Tests: 30 fps for 30 minutes, heat, memory with all nine tiles, longest pause while a tile loads, a call or the
  system closing the game during a save, touch controls in narrow lanes and at doors, text size.
- **Work:** touch controls and menus for Kesar, one-file size (the PC build is 632 MB; stores limit the first download), probably fewer triangles on Low.
- **Main risk:** memory. If 4 GB fails, the streaming needs rework. A first half-hour test on a phone would show this long before the stage starts, for about 1 hour of my time and
  2 of the Studio.
- Rough size once a phone is there: 8-15 hours of mine, 10-20 of the Studio, plus the store's own testing period.

## What I need from you, when you are ready

1. Kesar alone as the first release, or with the arenas? I suggest Kesar alone.
2. Which jobs and neighbours should the first hour have?
3. A name, and the store.
