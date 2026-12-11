> **Superseded 2026-12-06** by `GAME_VISION.md`, `WORLD_ARCHITECTURE.md`, `MULTIPLAYER.md` and `STORY.md`. Kept for history (code comments cite it).

# Vision 2200: brief for Claude Code

Paste this into a Claude Code session (or point it at this file) to start the rework.
Read `CLAUDE.md` and the relevant sections of `Docs/DESIGN_NOTES.md` first. Where this brief
changes a rule in `CLAUDE.md`, update `CLAUDE.md` in the same commit.

---

## 1. The game in one paragraph

The year is 2200 or later. Earth and the colonised planets (Mars first, more later) are harsh,
dark places, and each one stands for a real-world idea: Earth's cities for control and
surveillance, Mars for greed and extraction, and so on. Generations of staring at screens have
killed people's eyes. Most humans are blind now and live by sound. They move and speak like
machines: stiff, repeated, a little dead, half robot and half zombie. The player is one of the
few who still see. We play through their bodycam. A gang working for the **Supreme Leader**
(name to be chosen) killed the player's parents. The Leader rules every world and is too strong
to face head-on. The player roams free, GTA-style, across cities, countries and planets
(travelling by spacecraft), earns money and skills, buys the gear that beats each kind of
bodyguard, and takes the Leader's power apart one world at a time. The last fight is against
the Leader. It is revenge, and it is how the world gets saved.

Mood reference: a far-future epic like the film *Kalki 2898 AD* (a ruined world, one
all-powerful ruler, a sealed seat of power). **Tone only.** Names, characters, places, art and
plot must be our own.

## 2. Pillars (every feature must serve at least one)

1. **Sound is sight.** Blind people hunt by noise. Gunshots, sprinting, car engines, breaking
   glass, explosions and speech all carry, and enemies go to where a sound came from. Quiet
   play (walking, suppressors, melee, thrown decoys) is a real choice.
2. **Machine people.** Civilians and enemies move and talk like machines: snapped turns,
   repeated phrases, flat synthetic voices, held poses. This is the game's look. It also
   means animation doesn't have to be realistic.
3. **Free roam with a purpose.** No level select and no stars. You go wherever you like, and
   everything you do earns money, skills or information toward the Leader.
4. **Earn the kill.** The Leader's bodyguards are built as counters: each kind is beaten by a
   skill or a bought item. Taking the Leader down means preparing for him, never grinding.
5. **Revenge with stakes.** Short, sparse story beats (the existing one-card beat system)
   about the parents, the gang and the Leader.

## 3. Structure: one streamed world, no levels

**Levels are deleted.** Level select, stars, the strict clock that ends play, `LevelSet` as the
campaign, and `LevelProgress`/`Campaign.ArenaUnlocked` as gates all go. The six `LevelObjective`
types, the rosters and the boss logic are reused inside the mission systems in section 3b.

**One world per planet, streamed around the player** (GTA-style, never loaded whole):
- Each planet (Earth, Mars, then more) is one world laid out on a grid of **cells**
  (for example 256 m). Each cell is its own additive scene or Addressable bundle, loaded and
  unloaded as the player moves.
- Detail rings around the player (to be tuned per quality tier):
  - **0-400 m: full detail.** Real meshes, colliders, navmesh, AI, people, traffic.
  - **400-1500 m: simplified.** Merged LOD meshes, no colliders or AI, lights baked to emissive.
  - **1500-7500 m: silhouettes only.** Terrain heightmap at low resolution, building
    impostors/HLOD clusters, skyline and fog. This is how a 7.5 km view radius fits in memory:
    far away, only shapes are drawn.
  - Phones/WebGL: the same rings, shorter (roughly 200 / 800 / 3000 m).
- The existing arenas become **districts** placed on Earth's grid (desert town, night city,
  snow pass, industrial plant, fairground). The Unknown Planet becomes Mars's starting
  district, and The Auger House becomes the Leader's seat.
- Between districts: real roads and terrain built for streaming. Between planets: the
  **spacecraft** (launch pad, a short flight, arrival).
- Memory budget per tier: measured with `FPSKitTownTest.Memory` and a walk across cell
  borders. Loading a cell must never stall a frame (load async, a few cells ahead in the
  direction of travel, faster when driving).
- One open-world save: position, money, skills, gear, district control, story flags.
  `SaveMigration` carries money and owned items over.

## 3b. Missions: the world plays you back

No mission list to tick off. Four systems that grow out of the sound world:

1. **The Choir (the Leader's ears).** Since nobody sees, power is hearing. Every district has
   listening towers wired to the regime. While a tower stands, loud noise there brings
   enforcers faster (the wanted level, now driven by sound). Silencing a tower (by stealth,
   hacking or demolition) frees the district: patrols thin out, shops open, rebels appear.
   This is region control, and it is how the player "conquers" a country or planet.
2. **Voice theft.** The bodycam records sound. Record an enemy commander's spoken order,
   then play it back through a thrown speaker-decoy, and blind guards obey it: "fall back",
   "go to the gate", "hold fire". This uses the noise system, has no counterpart in other
   shooters, and is a skill tree of its own (longer clips, more voices, synthesised orders).
3. **The gang hunt (a nemesis system).** The gang that killed the parents lives in the world.
   Each member has a district, a schedule, a bodyguard type and a weakness to discover. Members
   who survive an encounter remember you: scarred, upgraded, angrier. Each member killed hands
   over a fragment of **the parents' bodycam footage**. The story is told through footage you
   recover, played in the player's own bodycam view.
4. **Broadcasts.** Footage of the regime's crimes, recorded by the player's bodycam, can be
   uploaded at a freed tower. Each broadcast turns more citizens (more allies, cheaper gear,
   fewer informers). This is how the world gets saved, and it opens the road to the Leader.

The old objectives become the actions inside these systems: hold (defend a tower while it
uploads), rescue, extraction, assassination, sabotage, timed jobs. A timer appears only when
the job itself needs one.

## 4. Sound-based AI (the core new system)

- A `NoiseEvent` bus: position, loudness (in metres it carries), kind, and who made it.
  Every gun, footstep gait, vehicle, impact, glass break, blast and the player's voice/kit
  sends events. The bomb's "audible reach is `maxRange`" rule already fits this model.
- Blind enemies (most of them): no sight casts. They hear, turn their heads, go to the last
  noise and search. They lose you when you go quiet. Civilians freeze or flee from loud noise.
- Sighted enemies (rare, valuable): the Leader's elite carry eye implants or sensors. These
  are the hard counters, and the reason to buy gear.
- The existing `EnemyBrain`/`EnemyAI` perception switches from sight to hearing per archetype
  (a new `EnemyArchetype.senses` field, never renaming old fields).
- HUD: a noise ring or meter showing how loud the player is, plus sound-direction markers.
- Keep CLAUDE.md's AI rules: sight casts rationed at 0.1 s, nothing outruns a sprint, spawn
  only with a complete navmesh path.

## 5. Machine people (look and voice)

- Animation: a robotic layer of quantised turns, short holds and twitches on the existing
  rigged soldier/civilian bodies (`EnemyMotor`, Animator; Write Defaults off; never reparent
  into the Animator hierarchy in play).
- Visuals: dead white or clouded eyes, implant and cable details, metal patches on skin
  (texture work can come from Codex; materials and placement are ours).
- Voice: flat, filtered, repeated lines. Generated or CC0 sources only, all listed in
  `LICENSES.md`.
- **Blood: decided.** They are half human, half machine, so they bleed red. Add sparks and a dark
  fluid at implant wounds and severed machine parts. `GameSettings.Blood` still governs it all.

## 6. Money, skills and the Leader

- Money: keep `Wallet` (only it moves coins). Earned from jobs, bounties on gang members,
  looting, region takeovers.
- Skills: a skill tree (quiet movement, hearing (the player sees sound), hacking implants,
  melee/grapple, driving, piloting), unlocked with XP from play. Upgrades stay multipliers on
  components, never written into shared `WeaponData`/`BombData`/`EnemyArchetype`.
- Store: keep `StoreCatalog` (new permanent ids): suppressors, noise decoys, EMP against
  implants, armour, spacecraft upgrades, vehicles.
- **Bodyguard counters**, each one needing a specific answer:
  - *Listener*: super-hearing, so beat it with silence, decoys or melee.
  - *Seer*: implant eyes, so beat it with EMP or smoke.
  - *Wall*: heavy armour, so use explosives or armour-piercing rounds.
  - *Swarm*: many weak machine-zombies, so beat them with area weapons or by avoiding them.
  - Each world's ruler (a lieutenant boss) guards one piece of the Leader's protection.
- **The Leader**: a multi-phase fight in his seat. He is beatable only after enough
  lieutenants fall, with phases that test the skills and gear the player earned.

## 7. Story and names

- Opening: the player's parents killed by the gang (one-card beats with a portrait, as now).
- Middle: hunt the gang (section 3b), learn it answers to the Leader, free world after world.
- End: kill the Leader. Revenge and freedom.
- The old campaign cast (Tove, Marit, the Augers, THE LIST) is **replaced**. Reuse the beat
  and dossier systems, not the text.

**Names are our own**: modern American names that feel personal and familiar. Not from the film,
not from the Purana. Proposed, for Ishaan to confirm:
- **Conrad Vale, "the Sovereign"**: the Supreme Leader. He sits in **the Hush**, a sealed spire
  where no sound gets in.
- **The Choir**: his network of listening towers.
- **Red Static**: the gang that killed the parents, led by the twin brothers **Dex and Dale
  Mercer**. Each revives the other, so both must die within seconds of each other.
- **Daniel and Grace Carter**: the player's parents. The player is the last Carter.
- **Haven**: the home settlement and safe hub, one of the last places with lights.
- **Ruth Delaney ("Ma Ruth")**: an old fighter who can still see, and the player's trainer.
- **Rusty**: a small scout drone that carries messages.
- **Whitewake**: the player's white bike, and later their spacecraft.

## 7b. Multiplayer: friends who may help, or betray

The other players are your real friends and relatives, and any of them may help you win or
betray you. Trust is the multiplayer mechanic.

- **Join a friend's world** (2-4 players), the way Dark Souls-style invasions or co-op drop-in
  work. Friendly fire is always on. Each player has their own wallet, skills and revenge story.
  Loot dropped in the world belongs to whoever picks it up.
- **The Offer.** The Sovereign watches co-op players. Now and then he privately offers one of
  them a deal: "Bring me the Carter, and I'll make you rich." Only that player sees it.
  Accepting gives a secret objective (lead your friend into an ambush, steal their gear, sell
  their position to the Choir, or just shoot them). Refusing gives nothing except your
  friend's trust.
- **Betrayal has a cost and a payoff.** A traitor earns money and the Sovereign's favour (a
  red mark the others can learn to spot: Choir towers stay quiet around them, guards don't
  hear them). Kill a traitor and you get their bounty. Being betrayed never ends your
  game: you respawn in Haven with your progress.
- **The final fight.** Only one player can kill Conrad Vale. Revenge is personal. A friend
  who took the Offer often enough can choose to join the Hush as one of his **bodyguards,
  played by that friend**. The last boss fight may be against your own cousin.
- **Sound co-op:** one player makes noise to pull blind guards while another sneaks.
  **Proximity voice chat** is heard by the enemies (talk loudly near a blind guard and he
  turns), and by a friend who is nearby, so secret plans can be overheard.
- **Netcode:** Unity Netcode for GameObjects with a server-authoritative model, so a
  betrayer cannot cheat. Netcode is built into each system as it is written (noise, AI,
  cars, wanted level), never bolted on later. Glass shards, ragdoll detail and blood stay
  local to each player: only their results are sent over the network.
- **Streaming with several players:** the server loads the cells around every player. Every
  player must be on the same planet, so the spacecraft takes everyone at once (and leaving a
  friend behind on Mars is itself a betrayal).

**Hosting (Ishaan's AWS: $100 Free Plan credit, valid 183 days, no billing risk):**
1. **Build and test on Unity Relay + Lobby** (free tier). This needs no server and keeps
   working after the AWS credit ends.
2. **AWS dedicated server:** a Linux headless build on a small EC2 instance in **Mumbai
   (ap-south-1)**, close to the players. A t4g/t3 small runs around $12-15 a month if left on
   all the time, so start it only for play sessions (a start/stop script) and the $100 lasts
   the whole 183 days. Confirm that GameLift is available on the Free Plan before planning
   around it: plain EC2 is enough to begin with.
3. **When the credit or the 183 days end**, the Free Plan account closes unless it is
   upgraded to paid. Relay is the fallback, so the game never depends on the credit.
4. The Skill Builder subscription covers AWS's game-server and EC2 courses, which are worth
   doing before step 2.

## 8. Order of work (one phase per session, commit each)

1. **Design pass (no code):** a one-page design for the world map, save format, mission
   system and noise system, plus the list of CLAUDE.md rules that change. Ask Ishaan the open
   questions in one go.
2. **Streaming prototype on Earth:** the cell grid, async load/unload and the three detail
   rings, with the desert town as the first district. No clock and no level end. Measure
   memory and frame stalls on every tier. Death respawns at a safe point.
3. **Noise system + blind enemies** in the desert, and the HUD noise meter.
4. **Machine-people look and voice** pass on civilians and enemies.
5. **Second district joined by road** (desert to night city), the world map, then the
   spacecraft to Mars. The Choir towers and district control come next.
6. **Voice theft, skills, store items and bodyguard counters.** Then the gang hunt,
   Koka and Vikoka, and the footage fragments.
7. **Remaining regions** converted. Lieutenants per world.
7b. **Multiplayer:** a two-player prototype in one district over Relay (built on the
   netcode-ready systems from phase 2 on), then the Offer and betrayal, then voice chat as
   noise, then the AWS EC2 server.
8. **The Leader**, the ending, and the story beats.
9. Remove dead level code (level select, stars, `LevelSet` campaign data) only once
   nothing reads it. Run every `Verify*` check that still applies and retire the ones that
   tested levels.

## 9. Rules that still hold

- Edit generators, never generated output. Content is data (ScriptableObjects).
- Domain reload is off: statics are cleared in `SubsystemRegistration` hooks.
- Touchpad player: no hold-to-X without tap-to-latch.
- Phone/WebGL keep working (Low tier). Watch memory per region.
- The laptop overheats: one heavy Unity job at a time, ask before long bakes or test runs,
  and commit after each step.
- Don't recreate any existing film or game. Kalki 2898 AD is a mood reference only.
  All names are original (section 7). None come from the film or the Purana.
- AI-generated 3D models (Tripo, Meshy, Hunyuan3D, TRELLIS) pass through the budget pipeline
  before import: decimate/retopo, bake to a 1K atlas, LODs. Each one, with its licence, goes
  in `LICENSES.md`.
