# Multiplayer architecture

Status: **direction approved 2026-12-06**; M1.5 (`ROADMAP.md`) builds the first slice. Nothing here is built beyond the
solo host (`NetSession`) yet.

## Goals and scope

- Offline single player and private online co-op (2-8 players, measured) are both core; the same code runs both.
- Built so a dedicated server (and later bigger persistent servers) needs a new host process, not a new game.
- Stack stays as installed: Netcode for GameObjects 2.14 (client-server, host mode), Unity Transport 2.7. Private co-op
  over Unity Relay (needs his Unity Cloud project linked; decision below). M1.5 runs on the loopback, no cloud.
- Single player is a host with no clients (already true). Anything that decides an outcome asks `NetSession.IsAuthority`.

## Five identities, never mixed

| Identity | What | Lifetime | Where stored |
|---|---|---|---|
| **PlayerId** | the person (one per device profile; later linked to a sign-in) | permanent | the player's profile file |
| **ConnectionId** | NGO client id | one connection | memory only |
| **WorldId** | one world (a host's save, later a server's) | permanent | the world save |
| **CharacterId** | a body in the world: every player character and persistent NPC | permanent within its world | the world save (and the player's portable copy) |
| **EntityId** | buildings, properties, vehicles, items, accounts, events | permanent within its world | the world save |

- All are 128-bit GUIDs in saves (`ch_...`, `pl_...`). Generated content gets **deterministic** ids from its source
  (`bld:T045_061:0007` = building 7 of tile 45,61), so regenerating a tile keeps every id. Runtime-created things get
  random GUIDs. No id is ever an index, and **no character is "record #1"**: the player is found through
  `PlayerId -> CharacterId` in the world's roster.
- The host keeps a session table `ConnectionId -> PlayerId -> CharacterId`. Messages from a client name only its
  connection; the host looks up who that is. A client can never claim another CharacterId.

## Who owns what

| Data | Owner | Notes |
|---|---|---|
| World clock, weather, events | host | replicated as (start tick, rate); clients interpolate |
| NPCs (all tiers), their money, memories, relationships | host | clients see what is near them |
| Buildings, properties, ownership, rent, contracts | host | |
| Every money transaction (player or NPC) | host's ledger | requests from clients, idempotent by request id |
| Crime, wanted level, police | host | per character, per country |
| A player's own movement, camera, aim | that client (owner-predicted) | host validates (speed, teleports, line of sight for hits) |
| Driving a vehicle | the driver's client (NGO ownership) | host validates; returns to host if the driver leaves |
| UI, settings, streaming, rendering, floating origin | each client | never sent |

**Player data vs world data (his decision 2026-12-06).** For now **money, property, employment and world progress
belong to the world** they were earned in: a character's accounts, homes, jobs, relationships, criminal history and
story progress in a friend's world stay in that world, and the player finds them there again next time. Portable
progression (taking skills or money between worlds) is reviewed separately later; until then nothing crosses worlds
except the player's identity (PlayerId) and appearance. Nothing may be duplicated by a reconnect or a world transfer:
money, property, inventory and NPCs all live in exactly one world save, and every change to them is a host transaction
with an id. A dedicated-server world holds its characters on the server.

## Coordinates and the floating origin

- Everything on the wire and in saves uses **true world coordinates** (basin centre = 0, so +-12.5 km). Sent as
  `WorldPos { short tileX, tileZ; Vector3 offset }` (exact, 6 bytes + 12), never as a client's local position.
- Each client shifts **its own** origin for its own player (`WorldStreamer`). A shift is local: it moves that client's
  loaded scenes and nothing else, sends nothing, and changes no one's true position.
- World entities therefore do **not** use NGO's `NetworkTransform` (it sends local positions). A small
  `WorldTransformSync` converts true <-> local at each end. Unity's own `NetworkTransform` stays only for things that
  never leave one client's frame (none planned).
- The host simulates in its own local frame. The basin's worst distance (35 km diagonal) still gives about 4 mm float
  precision, enough for colliders and navigation it does not render, so one physics scene is the first design. If
  measurement shows trouble, remote regions move to their own `PhysicsScene` with their own origin (fallback, not built).

## The hard cases

**Players 20 km apart.** Each client streams only round its own player. The host additionally loads a **server form**
of the tiles round every remote player (colliders, navmesh, NPC simulation; no renderers, textures or audio) so NPCs
and physics there are real. Players within about 1 km share one *region* (one NPC budget, one set of tiles). The host's
cost grows with the number of regions, so it is measured (M1.5 reports host CPU and memory with 1, 2 and 4 regions).
NGO's `CheckObjectVisibility` hides from each client what is outside its rings, so far regions cost no bandwidth.
A 4 GB phone probably cannot host distant regions: the measured answer may be "phones host up to N players or one region".

**Shared vehicles.** A vehicle is an entity with a legal owner (CharacterId or none), a key list, and seats. Who
*simulates* it (network ownership) is separate from who *owns* it: the driver's client drives, the host validates;
passengers are attached to seats. Driver disconnects: ownership returns to the host, the car brakes and parks.
Taking a car you have no key to is theft (crime system), as now.

**Shared properties.** A property record has owners with shares, plus permissions (co-owner, tenant, guest) and
contracts (rent, split). Doors, storage and beds check permissions on the host. It persists when its owners are offline.

**Simultaneous purchases.** A client never changes money or ownership itself. It sends
`Request { requestId (client GUID), action, item, expectedPrice }`. The host handles requests one at a time, in order:
first valid request wins, the second gets "sold" or "price changed". The request id makes a retry after a lost packet a
no-op. Ledger transactions carry the request id, so nothing is applied twice even across a host restart.

**Two players and one NPC.** The NPC lives on the host. Conversation is a short lock (with timeout) on the NPC; a second
player sees "busy" or joins a group conversation where the NPC supports it. Memories and relationships are stored **per
pair** (NPC, CharacterId): helping her mother is remembered for the one who helped. Gifts and payments are host requests.

**Host disconnection.** NGO host mode has no host migration, so the session ends for everyone. Guests return to their
menu; their progress in that world is whatever the host saved at its last autosave, which they find again on their next
visit. The host's
world is saved on the host. Dedicated servers remove this case.

**Joining an existing world.** Join by Relay join code (private). Connection approval carries PlayerId, game version,
and the portable character. The host checks version and its allow list, finds this PlayerId's CharacterId in its
roster (or makes one), and places them at their last position there or "near the host" (setting). The joiner is held
(as `WorldStreamer` already holds) until its own tiles round the spawn are loaded.

**Reconnecting after a network failure.** The host keeps a dropped character **dormant** for a grace period (proposed
3 minutes): frozen, unhurtable, invisible to NPC hearing. Reconnecting with the same PlayerId rebinds the same
CharacterId, position and state. After the grace period it is saved and removed; the next join loads it from the save.
Pending requests are idempotent, so a purchase resent after reconnecting never charges twice.

**Offline vs online progression.** One character model. Offline, the player's own machine is the host of their own
world, so the same rules apply. For now each world keeps its own progress (above); a portable layer, if he approves one
later, would carry a revision counter so the newer copy wins and nothing is counted twice.

**Shared world time and sleeping.** One clock on the host. **Time never accelerates, skips, stops or runs backwards**,
offline or in co-op (his decision 2026-12-12, TIME-002/003): sleep takes real time (6 game hours = 30 real minutes), or
the player sleeps and closes the game (HEALTH-004). Background simulation advances by elapsed time (`WORLD_ARCHITECTURE.md` "Simulation").

**Independent player saves.** Each device keeps: its profile (PlayerId, settings), the worlds it hosts (full world
saves), and its portable characters. A guest never writes the host's world; the host never writes a guest's files
(it sends portable snapshots that the guest saves itself).

**Dedicated servers.** The simulation core is plain C# behind `IsAuthority`, with no rendering dependency, so a Unity
Dedicated Server build of the same project runs it headless (server-form tiles only). First target: an EC2 instance in
ap-south-1 started only for sessions (his AWS credit), then a managed host if it grows. Beyond about 8-16 players the
open questions are interest management, per-region physics scenes and tier-4 NPC statistics; they are measured before
anything bigger is promised.

## NPC budget with players far apart

Each region gets its own tier-3 crowd budget; the host's total budget is capped by its device tier and split between
regions (two regions = two smaller crowds, not two full ones). Tier 1-2 NPCs run on scheduled events everywhere at
almost no cost. Reported for every co-op test: host simulation ms per frame, host memory, and each client's frame time.

## Network and privacy (decided 2026-12-07)

The Android app requests INTERNET (his option A): single player is a host on the loopback, Android needs the permission
for any socket, and co-op needs it anyway. In exchange, these hold permanently:

1. **Single player works with no Wi-Fi, no mobile data and no connection at all**, from the first launch. If the
   loopback host cannot start, the game plays on with no network (`NetSession.StartSolo` already falls back).
2. **Offline needs no sign-in, no external server, no cloud service**: no Unity Authentication, Relay, Lobby, Cloud
   Save or Remote Config on the offline path, ever.
3. **Offline stays on the device**: the solo host binds and listens on `127.0.0.1` only and approves no connection but
   its own (another app on the same phone included). `VerifyWorldFlow` checks all three.
4. **Online starts only when the player picks multiplayer** (host or join), through its own entry point. Nothing on
   the offline path opens a non-loopback socket or a web request.
5. **Saves stay per world**: economy, inventory, property and progression belong to their world (decision 2026-12-06);
   going online never rewrites the offline world's save.
6. **No analytics, telemetry, advertising or attribution SDKs**, and no other outside requests. All Unity Cloud
   services are off in `UnityConnectSettings` (analytics, crash and performance reporting, ads, purchasing, Insights),
   checked 2026-12-07; the only web-request code is in editor tools, which never ship.
7. **Google Play Data Safety is answered from measured traffic, never assumed.** The audit:
   - a player build run with the network removed (Linux: `unshare -n`; Android: airplane mode), playing the menu, the
     world, a save and a reload: it must work exactly as with a network;
   - the same run with the network present, every outgoing connection and DNS lookup recorded (Linux: `strace -f -e
     trace=network` and `tcpdump`; Android: the device's own network log, or a capture through a PC hotspot);
   - expected result offline: only `127.0.0.1:47777`. Anything else is found, explained and removed before declaring;
   - repeated for every release that adds a package or a network feature, and for the first online build (Relay, the
     friend code) once multiplayer exists.

`verify-apk.sh` allows INTERNET and ACCESS_NETWORK_STATE (Unity's own network-state check) and the app's internal
`DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`; any other permission fails the check until it is reviewed and added there.

## M1.5, the first slice (built 2026-12-07)

The criteria approved for M1.5 (unchanged): two separate processes on the loopback; each its own PlayerId and
CharacterId from its own profile file; independent movement agreeing in true coordinates, including across an origin
shift on one machine only; shared state (a door, a light, one shared NPC with one CharacterId); separate accounts, one
winner for one item, a resent request charging nothing; a killed client rejoining as the same character, same place,
same balance; direct changes refused; offline single player still passing `VerifyWorldFlow` and CONTINUE.

### What is built

| Piece | File | What it does |
| --- | --- | --- |
| Identities, true positions | `NetIds.cs` | `pl_`/`ch_`/`wd_`/`rq_` + 32 hex ids; PlayerId in `player.json` of the profile folder (atomic write, a bad file kept as `.bad`); `WorldPos` = 256 m tile (two shorts) + offset, `INetworkSerializable` |
| The host's world | `CoopWorld.cs` | one JSON file per world (`coop_world.json`, atomic): roster PlayerId -> CharacterId, positions, accounts, XP, NPCs, shared state, stock, one-time rewards, and the ledger of decided requests. Plain C#: no rendering, no Netcode |
| The session | `CoopSession.cs` | Netcode for GameObjects with named messages only (no NetworkObjects, no NetworkTransform, no scene management); connection approval; proxies; host validation; save |
| Host streams for remote players | `WorldStreamer.ExtraAnchors` | tiles load and stay round every anchor as round the player; empty in single player (no change there); the origin still follows only this machine's player |
| Two-process test | `NetProbe.cs`, `FPSKitNetTest.cs`, `Tools/net-test.sh`, `Tools/net-proxy.py` | the test player, its generated scenes, the runner, the lossy relay |

**Connecting.** A client puts `PlayerId|version` in its connection request. The host refuses, before any connection or
character exists: no or malformed identity, an invalid PlayerId, another game version, the host's own PlayerId, a full
world (8). Approved, the connection is bound to the CharacterId the world holds for that PlayerId (made on first join).
Both ends set `ConnectionApproval` (it is part of Netcode's config hash: a mismatch is refused as "different config").
A newer connection of a PlayerId already connected (a killed game back before its old connection timed out) replaces
the old one: one character per person, never two. Nothing a client sends names its own character; the host takes it
from the connection.

**Moving.** Each machine sends its own player's `WorldPos` and facing 20 times a second (unreliable sequenced); the host
sends everyone's (the NPCs too) back the same way, stamped with its own time. The host refuses a move faster than
`MaxSpeed` (60 m/s, the car flat out with margin) plus 2 m, and anything outside the basin, unless it granted that
teleport (a `tpreq`, granted for 5 s within 2 m); a refused move leaves the character where it was and puts the client
back (`correct`, at most twice a second). Proxies (a capsule, no collider) are interpolated 0.1 s behind and placed
from true coordinates every frame with `WorldStreamer.ToLocal`, so an origin shift on either machine never moves them.

**State, money, rewards.** Clients ask; only the host changes anything. Shared keys are `door:*` and `light:*` only.
Purchases and reward claims carry a request id (`rq_` + 32 hex) and are decided once by `CoopWorld` (refuse, charge,
grant), even across a host restart; the same id again gets the first answer prefixed `repeat:` and changes nothing; an
id that belongs to another character is refused. A one-time reward goes to its first claimer, ever. Each character's
account and XP live in the host's world file, never in the client's wallet or PlayerPrefs.

**Leaving.** A client that leaves (or drops) stays in the world, dormant, where it stood. The host closing the world
sends `bye`, disconnects each client with the reason, marks everyone dormant and saves; a client hearing it (or losing
the host) cleans up by itself (`HostLost`, `LostReason`). **To change (rule HEALTH-008, 2026-12-12):** a deliberate leave keeps the body
in the host's world but *vulnerable*, not dormant; the frozen, unhurtable grace stays for accidental drops only (his decision 2026-12-12). Reliable messages go as `ReliableFragmentedSequenced` (same
ordered pipeline as `ReliableSequenced` in Unity Transport, without Netcode's 1.3 KB limit).

**Offline.** Untouched: single player still starts `NetSession.StartSolo` (loopback host that approves only itself);
`CoopSession` starts only when asked for, and in M1.5 listens on 127.0.0.1 only.

**Limits the host enforces (review of 2026-12-08).** A teleport is granted only to one of the world's places
(`CoopWorld.places`, within 5 m; the slice seeds the start and one test station), so it cannot be used to get round
the speed check. Item, reward and state names longer than 64 characters are refused and never recorded. A request id
answers only the action it was decided for. Requests (buy, claim, state, teleport) are rate-limited per character (a
burst of 20, then 10 a second; over it they are dropped unrecorded, and the client hears so once a second), so a client
cannot grow the world file or the host's memory by looping; the host's refusal and report lists are capped. A facing
that is not a number is refused like a bad position. Limited stock is property: a sale of the last one records its
owner (`CoopWorld.property`) in the same save as the charge. Every answer, refusals included, carries the request id
as sent and the character's real balance.

**Trust.** The PlayerId is a bearer secret: whoever presents it is that player. It never leaves its own machine except
in its own connection request (the host sends only CharacterIds), which is enough among friends on the loopback or a
LAN, not for Relay: an account or a per-world key is needed before online play (deferred with Relay).

### Feature status

| Feature | Status |
| --- | --- |
| Two-player (up to 8) host and client, approval, version check, full world | **implemented**, tested |
| PlayerId / CharacterId / WorldId, ownership by connection | **implemented**, tested |
| Proxies spawned and removed, movement and facing, interpolation | **implemented**, tested (capsules, no bodies or animation) |
| True coordinates across origin shifts, each machine its own streaming; host streams round remote players | **implemented**, tested on the flat test patch (not yet in a district) |
| Shared state (doors, lights), one shared host-owned NPC | **implemented**, tested (one test NPC walking a square; no NPC simulation) |
| Accounts, purchases, one-time rewards, XP, property, ledger, retries, rate limits | **implemented**, tested (test items and prices, not the game's store) |
| Disconnect, SIGKILL and rejoin, stale connection replaced, host close and restart, clean leave | **implemented**, tested |
| Speed and teleport validation with corrections | **implemented**, tested (no anti-cheat beyond that) |
| Offline single player untouched (solo loopback host) | **kept**, `VerifyWorldFlow`, CONTINUE |
| Co-op in a real district (Industrial Warehouse), the menu's co-op choice, handover from the solo host | **deferred** (next slice) |
| Player bodies, weapons, combat, damage, enemies and the wanted level in co-op | **deferred** |
| The game's own wallet/store in co-op (the slice uses the world's accounts) | **partial**: accounts live in `CoopWorld`; the store and `Wallet` are not wired to it |
| Reconnect grace (body frozen and safe), sleep in co-op | **deferred**, his decisions 2 and 3 |
| LAN, Relay, friend code, authentication | **deferred**, decision 4 |
| Network traffic audit, Data Safety answers | **deferred** (before any store release) |
| Message size limits beyond the transport's own | **partial**: names and reports capped; one huge message is bounded only by the transport |

### Tests

`FPSKitBatch.BuildNetTest` builds a small headless Linux player (`Build/NetTest/FPSKitNetTest.x86_64`) from generated,
git-ignored scenes (`Assets/FPSKit_Generated/NetTest/`: an empty start scene and a 2 x 2 patch of flat 256 m tiles),
passed to the build directly, never in the tracked Build Settings. Flat tiles rather than the desert patch: the checks
are about streaming and the origin, not the desert, and the patch costs 160 MB and minutes per process.
`Tools/net-test.sh [--lossy]` runs it as six processes, each with its own HOME and profile folder (no real save or
wallet is ever touched), all on 127.0.0.1:

1. host 1 + client A: identities and ownership (1a, 1b), proxies spawned, simultaneous movement and turning compared
   sample by sample both ways (2a-2d), streaming and a client-only origin shift (2e, 2f), door/light/NPC (3a-3d),
   money (4a-4c), rewards and progression (5a-5c), refused requests (6);
2. client A killed with SIGKILL; a client of another version refused at the door (8, 8c); client B (same profile)
   rejoins as the same character (7a, 7b); host 1 closes the world, client B cleans up (10a, 10c, 10d); host 1 opens
   and closes the world twice more in the same process (10b);
3. host 2 (a new process on the same world file) + client C: the reload (9a), the rejoin (9b), a request decided before
   the restart sent again (9c), a deliberate leave (9d);
4. the purchase race: race host 3 and two race clients (each its own profile) buy four one-of-a-kind cars, one round
   each (R1-R4): A decided as the requests arrive (both clients told "go" in the same host frame); B held until both
   arrived and decided in one host frame in arrival order; C the same in **reverse** arrival order (the later arrival
   must win); D the host's own purchase first and both clients' in the same frame. Each round: one sale, one owner,
   exactly one charge of the price across all buyers, the stock at 0, each client told "bought" or "sold" with the
   host's balance. Then both clients reconnect and resend all four requests (R5: all repeats, nothing charged), the
   world file is read back in the same process (R6), and race host 4, a new process, reloads it (R7) while both clients
   reconnect by themselves and resend everything again (R8: repeats, owners and balances unchanged) and leave (R9).
   The host decides on one thread, so "simultaneous" means at most "decided in the same host frame": B to D make that
   happen on purpose with a test-only hold on the host (`CoopSession.HoldItem`, settable by host code only).

The runner adds its own checks (every process ended as expected, nothing left running or listening, the host listened
on the loopback only), samples each process's memory every second, and records round-trip times. `--lossy` puts
`Tools/net-proxy.py` between clients and host: 80 +- 20 ms each way and 5% loss each way, seeded.

On the Studio: `fpskit-job.sh start nettest FPSKitBatch.BuildNetTest "sh:Tools/net-test.sh" "sh:Tools/net-test.sh --lossy" -- -buildTarget Linux64`
(shell steps, Docs/CLOUD_DEVELOPMENT.md). Reports: `Build/NetTest/runs/<time>[-lossy]/summary.txt` in the Studio's
project copy. If a run is cut off, the next run first ends the processes of the cut-off run (its pid file, matched by
the player's executable) and refuses if anything else holds ports 47790/47791.

**Results.** Clean runs: 57/57 in every run (2026-12-08). Condition matrix, 2026-12-08 (two seeds each, relay
`Tools/net-proxy.py`): direct, relay at zero, delay 80 ms, loss 5%, jitter 80 +- 20 without reordering, reordering
alone, jitter with reordering: all pass. **Only delay and loss together fail.**

Two causes found under delay + loss:
1. **A client drew itself as a stranger (M1.5 bug, fixed b5afa871).** Poses are unreliable, the welcome reliable; a
   lost welcome's resend arrived a round trip after poses listing the client. Fixed: no poses before the welcome. After
   the fix: correct player count in all six combined seeds (701, 702, 711, 721, 722, 723, 2026-12-10).
2. **A client stranded after a lost connection accept (Unity Transport defect).** Relay traces (seeds 701, 702, 723):
   the host's ConnectionAccept is dropped, and about 0.6 s later the *client* sends a Disconnect with its own token.
   In Unity Transport (bundled with Unity 6.6, package 6.6.0) a host packet arriving before the client's 1 s retry
   completes the connection through a fallback that reads `IsLocal`, which only the accept sets, so the client's own
   connection is filed as incoming; a client driver is not listening and disconnects incoming connections at once
   (`SimpleConnectionLayer` ~line 509, `NetworkDriver` ~line 703). The client then gets no event at all and never
   retries. Which host packet triggers it is inferred (the heartbeat; the trace omits data and heartbeats).
   Workaround (bf61e7b5): `CoopSession.ConnectStallSeconds` (a fresh attempt after 6 s without a connection, 4
   attempts, then "could not reach the host"); events from an abandoned attempt's manager are ignored. Verified
   2026-12-11: 13 combined runs (701, 702, 723, 801-810), 117/117 joins welcomed, 5 recovered by a second attempt
   (traced), none needed a third; unreachable host stops at 4 attempts, a cancelled join never redials.
3. **A refused client of another version was not told why (check 8c, 4 of 13 combined runs).** Netcode's approval
   refusal sends its reason and closes the connection on the next frame, so a lost reason is never resent. Fixed
   (7bf3df0a): the host sends the reason as its own reliable message and holds the connection open until the client
   acknowledges it, at most 5 s; the client never redials and says "version mismatch" only on the host's word.
   Verified 2026-12-11: 701, 702, 801-810 all 63/63; with the relay dropping the first refusal (`--drop-first`, check
   8e): seeds 901 (clean), 902, 903 (combined) 64/64.

Test harness note: a long `--tag` (22 characters) hung test players at engine start-up, 3 runs of 3; tags are now
capped at 12 characters.

## Decisions for Ishaan

1. ~~Portable characters~~: decided 2026-12-06, progress stays with its world for now; portability reviewed later.
2. Sleep in co-op: **decided 2026-12-12**: time never skips (TIME-003).
3. Reconnect grace: 3 minutes, body frozen and safe. Agree?
4. Relay needs his Unity Cloud project linked (Multiplayer Services package added then). M1.5 does not need it.
