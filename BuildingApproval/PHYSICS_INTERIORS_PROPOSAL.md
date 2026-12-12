# Proposal: physical, damageable interiors (all buildings)

Status: **proposal only. Nothing is implemented.** Ishaan's brief, 2026-12-08: every appropriate object responds to
gravity, punches, kicks, collisions, pushing and falls; damage builds up, progresses visibly and persists; the system
is data-driven, shared by all buildings, host-authoritative in co-op, kept through save and streaming, and within
mobile budgets.

Written by the lead building session. The building-set and M1.5 multiplayer sessions were not running when this was
written; section 9 lists what each must review before implementation.

## 1. What already exists (build on it, don't replace it)

| Existing | What it gives | Use here |
|---|---|---|
| `LooseProp` | Kinematic until hit and kinematic again at rest. At most 60 awake (the longest-awake is put to sleep). Landing sounds by Stuff (Metal, Wood, Plastic). Anchored mode (`breakSpeed`) | The sleep and wake core and the awake cap: generalise it, keep its rules |
| `IWorldHit.OnWorldHit(WorldHitInfo)` | One entry point for bullets, melee (punch, kick, grab), blasts and car rams | Every damageable prop implements it |
| `GlassFracture`, `CarGlass`, `GlassFX`, `GlassField` | Glass that cracks as geometry on its own surface, and shatters | Mirrors, TV and laptop screens, glass-fronted cupboards, windows |
| `FPSImpactManager`, `ImpactLibrary`, `ImpactSettings` | Pooled impact marks and particles; surface from the struck material or a `Surface_*` physics material | Scratch and dent marks, chips, dust; material-specific hit effects |
| `Door` | A hinged leaf: bolted, kick to burst, spring swing, a NavMeshObstacle while shut | Cupboard and almirah doors (lighter spring), house doors |
| `ExplosiveProp` | Damage answered independently of motion | Gas cylinders |
| `Docs/MULTIPLAYER.md` | Host owns world state; named messages; requests with ids | Prop motion and damage authority |
| `WORLD_ARCHITECTURE.md` "Save v2" | An `entities` section of deltas by EntityId (damage, doors, removed objects) | Where prop displacement and damage live |
| Project physics | 50 Hz fixed step, 6 solver iterations, sleep threshold 0.005 | Kept; the mobile tier may run props at 30 Hz (section 6) |

## 2. Architecture (data-driven, one system for every building)

### 2.1 Data (ScriptableObjects, generated from the Blender library, never hand-typed per scene)

- **`PropMaterial`** (one per construction material): sheesham, mango and painted wood; steel; aluminium; ceramic and
  terracotta; glass; fabric and foam; paper; plastic; electronics.
  - density (kg/m³);
  - static and dynamic friction, bounciness;
  - toughness (damage per unit of impulse above a threshold);
  - impact threshold (impulse under which nothing is damaged);
  - scratch, dent and crack behaviour flags;
  - hit, slide and roll sound sets (light, heavy);
  - debris kind (splinters, shards, fluff, sparks);
  - `ImpactLibrary` surface.
- **`PropSpec`** (one per library item id, for example `vase_clay_a`, `dining_chair`, `tv_wall`), written by the
  Blender export as JSON and imported to an asset:
  - physics class: **Static, Movable, Mounted, Anchored, Flexible or Breakable** (see 2.2);
  - mass: from collider volume × density, or authored where hollow (a cupboard is not solid wood);
  - centre of mass (a top-heavy almirah, a TV's weight at its back);
  - collision proxies: boxes, capsules and spheres from Blender `COL_` children, and at most one convex hull of 32
    vertices or fewer;
  - durability (hit points) and damage-stage thresholds (for example 70%, 35%, 0%);
  - state meshes: intact, worn and damaged (dented, cracked screen, split seat), broken;
  - a fracture set id (pre-cut chunks shared by every instance);
  - parts: separable components (laptop lid on a hinge, cupboard doors, chair legs, TV screen);
  - mount break force and torque;
  - contents (what spills from a cupboard);
  - function states (TV and laptop: on, distorted, dead; fan: spinning, wobbling, stopped; appliances: working,
    faulty, dead).

### 2.2 Physics classes

| Class | Behaviour | Examples |
|---|---|---|
| Static | Never moves; may scratch or dent visually | Kitchen platform, built-in wardrobes, WC, basin, walls |
| Movable | Kinematic at rest; wakes on hit or push; slides, tips, rolls; sleeps again | Chairs, books, laptop, vase, utensils, cushions, small tables, stools |
| Heavy movable | As movable, but high mass and friction: only a strong push, a kick or a car moves it | Sofa, bed, dining table, fridge, almirah (until it topples) |
| Mounted | Held by a breakable joint; detaches past its break force, then movable | TV, mirror, wall clock, photo frames, ceiling fan (sags, then drops), curtain rod |
| Anchored | Stands like a wall until its break speed (the `LooseProp` anchored rule) | Freestanding almirah bolted to the wall, a heavy shelving rack |
| Flexible | No rigid simulation; a cheap shader or bone sway with push displacement | Curtains, the hanging jhula (a pendulum joint), clothes on a line |
| Breakable (a flag on any class) | Durability reaches zero, then a fracture swap or a broken-state mesh | Vase, glass, mirror, TV screen, chairs, laptop |

### 2.3 Runtime components (thin, one responsibility each)

- **`InteractiveProp`** generalises `LooseProp`:
  - wake and sleep, the global awake cap, simulation radius;
  - push from the player capsule (CharacterController hits apply an impulse scaled by the player's speed and the
    prop's mass);
  - forwards `OnWorldHit` to durability.
- **`PropDurability`** turns each hit into damage:
  - damage = max(0, impulse − threshold) × toughness × hit-kind factor (bullet, blunt, fall, crush);
  - it accumulates;
  - it crosses stage thresholds: swap state mesh, set the damage mask parameter, emit an event.
  - Persistent: the state is a few bytes (section 4).
- **`PropDamageVisual`** shows damage in three layers:
  1. **Decals:** scratch, dent and crack marks from the pooled impact-marks mesh.
  2. **One material parameter per object** (a MaterialPropertyBlock `_Damage` 0–1) that blends in a shared grayscale
     wear, crack and dirt mask. This adds a channel to the existing masters, not a new texture per object.
  3. **State meshes** for the big steps (chair with a split seat, dented fridge door, cracked TV panel).
- **`PropMount`**: a FixedJoint with `breakForce` and `breakTorque`. When the joint breaks, the prop becomes movable.
  The fan's mount loosens in stages (wobble, then sag, then fall).
- **`PropFracture`** swaps the intact object for a pooled fracture set:
  - chunks pre-cut once in Blender (Cell Fracture: 6–12 pieces for a vase, 4–6 for a chair);
  - chunks get an outward impulse, then settle and become static debris after 8–10 s;
  - beyond the debris cap the oldest fade.
  - Glass keeps `GlassFracture`.
- **`PropFunction`** handles function state:
  - a TV screen material switches on, distorted (UV jitter and colour bands, no emissive bloom) and dead;
  - a laptop lid hinge with screen states;
  - a fan rotor spin with a wobble that grows with damage;
  - appliances stop working (fridge light off, washer stops).
- **`PropContainer`**: hinged doors (the `Door` swing code with a light spring) and a contents list. Contents are
  spawned from the pool only when the container is opened, toppled or broken; until then they are not simulated.
- **Sound:** one pooled audio source set. Each `PropMaterial` has light and heavy hit, slide and roll clips. Steel
  utensils get a ring that lasts by impact speed; a rolling loop plays while a round object rolls. Volume and
  audibility are scaled by impulse. Hearing range is shared with the AI's hearing, because the game's enemies hunt by
  sound.

### 2.4 Blender preparation (library generator, per item)

- **Pivot and parts:** pivot at the floor contact (the footprint centre, as the library already does). Separable parts
  are their own objects, each with its own pivot: lid hinge, door hinges, TV on its bracket, fan rotor.
- **Collision proxies** as `COL_` children: boxes and capsules, at most 3 per item; at most 6 for a chair (seat, back,
  4 legs merged into 2 boxes).
- **Damage meshes:** a few authored states per breakable item, built by the same generator with a `damage=` parameter.
- **Fracture sets:** cut once per item type with Cell Fracture, then pooled. Instances share them.
- **Metadata JSON** next to each FBX: class, material, mass hint, centre of mass, durability, stages, mount, parts,
  contents.

## 3. Multiplayer (host-authoritative, per `MULTIPLAYER.md`)

- **Identity:** each prop has a stable `EntityId` = building id + layout item index (+ part). Pooled debris has no
  identity and is never synced.
- **Interactions are requests.** A client sends "I punched or kicked or pushed prop X with impulse I at point P", with a
  request id. The host validates (distance, line of sight, rate), applies the impulse in its simulation and decides
  the damage.
- **Motion:** only the host simulates awake props.
  - It sends compact snapshots of awake props: 10 Hz, position quantised to 1 cm, rotation as a smallest-three
    quaternion. About 12 bytes per prop.
  - Clients interpolate them kinematically with about 100 ms delay.
  - With at most 30 awake synced props in an area, that is about 3.6 KB/s.
  - Sleeping props send nothing.
  - A prop the local player is pushing may be predicted locally and corrected; this is optional in the prototype.
- **Damage and state:** reliable events (prop id, stage, broken, detached, function state, contents spilled).
  Idempotent by event id, like the ledger.
- **Fracture and debris:** the host sends one "fractured at seed S" event; each client plays the same pooled fracture
  locally. The debris paths may differ slightly between clients; they are cosmetic and never decide anything.

## 4. Save and streaming

- **What is saved:** only meaningful deltas, in the save v2 `entities` section, keyed by EntityId:
  - moved more than 0.2 m or toppled: final position and rotation;
  - durability and stage;
  - broken, detached, opened or spilled;
  - function state.
  - That is about 24–40 bytes per changed prop. Untouched props cost nothing.
- **What is not saved:** debris and chunks, which are cleared. A broken object comes back in its broken state, for
  example a split chair or a cracked TV on the floor.
- **Streaming:** when a tile unloads, its props' deltas are written into the world state. When it loads, they are
  applied before the first frame, so nothing pops. Awake props are put to sleep at their current position before
  unloading.
- **Repair and replacement** (economy, later): a broken item can be repaired or replaced through the ledger. Hooks
  only for now.

## 5. Inventory: the bungalow v6 (with the same pattern for the building set's items)

| Item (count) | Class | Material | Mass (est.) | Behaviour | Parts | Proxies | Breaks into |
|---|---|---|---|---|---|---|---|
| Vase or pot, terracotta (planters ×8) | Movable, breakable | terracotta, soil | 4–12 kg | tips, rolls, cracks, shatters | pot, plant | capsule | pre-cut, 8 chunks plus a soil puff |
| Books (bookshelf rows, desk stack) | Movable (rows are static until hit) | paper | 0.3–1 kg each | slide, fall, scatter, pages fray (stage mesh) | a row splits into books when woken | box each | not broken; torn stage |
| Laptop | Movable, breakable, function | aluminium, glass, electronics | 1.8 kg | slides, falls, dents, screen cracks, malfunctions | base, lid on a hinge, screen | 2 boxes | screen via `GlassFracture`; dented stage |
| Television (×2) | Mounted, breakable, function | plastic, glass, electronics | 12 kg | scratches, cracks, distorts, dies, detaches from its bracket | panel, bracket | box | screen cracks; then broken |
| TV console (×2) | Heavy movable | sheesham | 35 kg | scratches, dents | drawers (open) | box | no |
| Dining chairs (×6) | Movable, breakable | sheesham, fabric | 6 kg | slide, rotate, topple, legs break | seat, back, legs | 2 boxes | broken-state mesh (a leg off, the back split) |
| Study chair | Movable | steel, plastic, fabric | 10 kg | rolls on castors, spins, topples | base, seat | 2 | no |
| Plastic chairs (×4) | Movable, breakable | plastic | 3 kg | slide, topple, crack | | 2 | crack stage, then legs splay |
| Dining table | Heavy movable | sheesham | 45 kg | moves by weight, scratches, the top splits at high damage | | box | damage stages |
| Coffee tables (×2) | Movable | sheesham | 15 kg | slide, tip, scratch | | box | stage |
| Sofas (×2), armchairs (×3) | Heavy movable | sheesham frame, foam, cotton | 55 kg / 20 kg | resist movement, cushions compress (a shader dent), upholstery tears | loose cushions are separate movable bodies | 2–3 boxes | torn-cushion stage |
| Cushions, gaddis, pillows | Movable, flexible | fabric, foam | 0.4–2 kg | knocked off, slide | | box | no |
| Beds (×3) | Static (too heavy to matter); bedding flexible | sheesham | 90 kg | scratches only | pillows and razai movable | box | no |
| Nightstands (×6) | Movable | sheesham | 12 kg | tip, drawer opens, the lamp falls | drawer, lamp | box | lamp shade dents, bulb breaks |
| Almirahs (×3) | Anchored (top-heavy) | steel | 60 kg plus contents | doors open; topples if unsecured; spills clothes and boxes | 2 doors | box | dents |
| Dressing table and mirror | Heavy movable; mirror mounted and breakable | sheesham, glass | 30 kg | mirror cracks and shatters | stool movable | box | mirror via `GlassFracture` |
| Bookshelf | Anchored | mango | 25 kg plus books | books spill if it topples | | box | stage |
| Mirrors and mirror cabinets (baths) | Mounted, breakable | glass | 4 kg | crack, shatter | cabinet door | box | `GlassFracture` |
| Steel utensils, dabbas, pressure cooker | Movable | steel | 0.3–3 kg | roll, bounce, dent, ring | lids | capsules | dent stages |
| Gas stove and cylinder | Movable; the cylinder is an `ExplosiveProp` | steel | 5 kg; 30 kg | slide; the cylinder may explode | | box, capsule | cylinder: existing explosive rules |
| Fridge, washing machine | Heavy movable, function | steel, enamel | 60 kg | dents, door opens, stops working | door | box | dent stages |
| Ceiling fans (×8) | Mounted, function | steel | 4 kg | rotate, wobble, blades bend, fall | rotor | capsule | bent-blade stage |
| Curtains (×11) | Flexible | cotton | n/a | sway on contact, part when walked through | | none (trigger) | tear stage (optional) |
| Jhula (×2) | Flexible pendulum | sheesham | 20 kg | swings when pushed or sat on | chains | box | no |
| Clocks, photo frames | Mounted, breakable | wood, glass | 0.5–1 kg | knocked off, glass cracks | | box | glass |
| Switch plates, doors, windows | Static (doors: existing `Door`) | | | | | | windows: `GlassFracture` |

## 6. Mobile budgets (targets to be measured in the prototype)

| Budget | Low phone (4 GB, 30 fps) | Mid phone | PC |
|---|---|---|---|
| Physics time per frame | ≤ 2.0 ms | ≤ 3 ms | ≤ 4 ms |
| Awake rigidbodies at once | 20 | 40 | 60 (today's `LooseProp` cap) |
| Fixed step for props | 30 Hz (interpolated) | 50 Hz | 50 Hz |
| Simulation radius (props wake only inside it) | 12 m | 20 m | 30 m |
| Fracture chunks alive | 48 | 96 | 160 |
| Debris lifetime before turning static or fading | 6 s | 10 s | 15 s |
| Colliders per prop | ≤ 3 primitives | ≤ 4 | ≤ 6 |
| Pooled audio voices for props | 8 | 12 | 16 |
| Fracture mesh memory (all types, shared) | ≤ 4 MB | ≤ 8 MB | |

Rules that keep it cheap:
- Everything sleeps by default: kinematic at rest, as `LooseProp`.
- Nothing far away simulates.
- Contents spawn only when revealed.
- No continuous collision detection except for fast small items (a thrown utensil).
- A layer matrix keeps props from testing against static detail they can't reach.
- Debris never collides with debris.

## 7. Unity prototype (for approval; Linux, isolated, like the W1 walkthrough)

- **Scene:** one room of the bungalow (living and dining from v6), in the git-ignored walkthrough folder, built on the
  Studio. No production scene, project setting or Build Settings change.
- **Six objects:**

  | Object | What it proves |
  |---|---|
  | Vase | tips, rolls, fracture swap, shards and a ceramic sound |
  | Book | slide, fall, scatter, paper sound |
  | Laptop | lid hinge, falls, screen crack via `GlassFracture`, malfunction state |
  | TV | mounted joint breaks, screen distortion, then dead |
  | Dining chair | push, topple, break stages, wood sound |
  | Cupboard (almirah) | doors open, topple when pushed past its tip angle, contents spill |

- **Interactions:**
  - push by walking into it;
  - punch, kick and grab via the existing melee `IWorldHit`;
  - bullets via `FPSImpactManager`;
  - a debug "drop" key.
- **Measurements:**
  - physics ms, awake count, GC allocations, memory;
  - on the laptop (graphics run), and on an Android phone when one is connected;
  - a stress test: 6 × 10 copies woken together.
- **Save round-trip:** move or break, then save, quit, load, and check everything is identical.
- **Co-op test (later step):** two processes on the Studio loopback, the existing net-test pattern. A client kicks the
  chair; the host decides; both see the same final state.

**Development complexity.** About 8 new runtime components, and a `PropMaterial` and `PropSpec` generator from the
Blender JSON, plus the fracture pre-cut and state meshes in the library generator.

| Part | Complexity |
|---|---|
| Single-player prototype | Medium |
| Save deltas | Medium |
| Host-authoritative sync | Medium-high (new message types, request validation) |
| Tuning (mass, friction, thresholds) | Ongoing per material |

Biggest risks:
1. Players pushing heavy objects through walls: needs player pushes capped by mass.
2. Physics cost spikes when many props wake at once: needs the awake cap and staggered waking.
3. Desync of debris: kept cosmetic.

**Estimated cost:** with the budgets above, a room's worth of interaction (fewer than 20 awake) is expected to stay
well under 2 ms of physics on a low phone. This is an estimate to be proven by the prototype's measurements, not a
promise.

## 8. Order of work (each step gated by approval)

1. Approve this proposal.
2. Blender: add physics metadata, `COL_` proxies, parts and fracture sets for the six prototype items.
3. The Unity prototype in single player (section 7), with measurements.
4. Save deltas.
5. Host-authoritative sync, with the M1.5 session.
6. Extend to every library item and every building.

## 9. Coordination

- **Building-set session:** its items carry the same metadata (class, material, mass, parts, proxies, fracture,
  contents). Shop stock (tins, packets, cloth) are prime contents and debris candidates. A note is in the library folder.
- **M1.5 multiplayer session:** review the message types in section 3 (an interaction request; a prop snapshot at 10 Hz;
  a damage or state event; a fracture seed) and the per-area cap. No change to M1.5 code until approved.
- **Decisions for Ishaan:**
  - (a) approve the architecture and the class list;
  - (b) approve the prototype scope and that it runs as an isolated Studio build;
  - (c) the low-phone budgets in section 6 as targets;
  - (d) whether broken items stay broken until repaired or replaced (economy), or reset after time.

## 10. Decisions of 2026-12-08 and the persistent-damage design

Ishaan approved:
- the architecture;
- the six-object prototype on the free Studio;
- the provisional phone budgets: 2 ms physics, 20 active objects, a 12 m radius, 48 debris pieces.

He also decided that **broken objects stay broken until repaired or replaced**. Below is how the architecture carries
that. Only the prototype and its persistence tests are built now.

### What is kept, and for how long

| Change | Kept | How |
|---|---|---|
| Displacement of a prop (moved over 0.2 m, toppled) | until moved again | `entities` delta: pose |
| Damage (hit points, stage, scuffs, cracks, a dead screen) | until repaired or replaced | `entities` delta: hp, stage, flags |
| Torn-off parts (chair leg, TV off its mount, cupboard door), spilled contents | until repaired or replaced, or tidied by a resident | the delta lists each part's pose |
| Shards of a shattered item | the broken pile stays as a single "broken" record. Minor shards may disappear after a period: the prototype allows it only past the 48-shard cap, with the oldest first | the item is marked broken; shard poses are kept while the cap allows |
| Pure debris (dust, splinters) | never saved | pooled |

These are written at the same safe points as everything else: autosave, leaving, streaming a tile out, and a host
snapshot for reconnecting clients.

### Who fixes what (future systems; hooks only)

- **Player-owned property:**
  - An "Repair or replace" action on a broken item.
  - The cost comes from a per-item price table: materials × damage share, or the replacement price from the shop
    catalogue.
  - It is paid through the ledger: one host transaction with a request id, refused if the money is short (`Wallet`
    rules).
  - Repair restores hit points and the intact mesh; replace removes the record and spawns a new item.
- **NPC households:**
  - A periodic "household upkeep" task: broken items join a list.
  - The household repairs or replaces them when its budget allows (its finances), at a time its schedule allows (a
    shopping trip or a carpenter's visit).
  - Poor households leave things broken longer, or tape them up (an intermediate "patched" state).
  - Cheap fixes are done first.
- **Shops:**
  - Damaged stock is written off to the shop's ledger.
  - Restocking happens on the shop's delivery schedule (the building-set session's fit-out kits list the stock).
  - Shelves and counters are repaired like household items, paid by the shop.
- **Public property** (street furniture, municipal buildings): a district maintenance schedule repairs a share of the
  damaged items each in-game day, worst and most-used first, paid from the district budget.
- **The interface all four share:** `RepairJob(entityId, kind: repair|replace, cost, dueTime, payer)`, queued on the host
  and applied as an `entities` delta when done. One mechanism, different payers and schedules.

### Multiplayer reconnection

A joining or reconnecting client gets the host's `entities` deltas for the tiles it streams in, the same records the
save uses. So damage and displacement look the same to everyone, whenever they arrive. The prototype is single-player;
its save, reload and restart tests prove the records are complete.

### Prototype rules that implement this now

- Nothing is ever put to sleep while airborne. Only resting props sleep: at the cap, outside the radius, or after
  1.5 s at rest. A falling prop always lands first, even over the cap (the overrun is logged).
- Leaving the radius keeps state: a resting prop sleeps exactly where it lies and is saved there.
- The streaming stand-in (`U`) saves, unloads the room and reloads it from the save. The restart test runs two
  processes: the first damages, settles and saves, then quits; the second loads and compares every prop and part.
