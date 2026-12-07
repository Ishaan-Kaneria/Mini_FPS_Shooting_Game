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

**Shared world time and sleeping.** One clock on the host. Time only accelerates when **every** connected player agrees
(all in a bed, or a vote). Sleeping alone in co-op restores energy over a short real-time rest without skipping the
world's time. Offline, sleep skips directly. Background simulation advances by elapsed time, so a skip costs the same
as no skip (`WORLD_ARCHITECTURE.md` "Simulation").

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

## M1.5, the first slice (after approval)

Two separate processes (a small Linux test build: host + client, `-batchmode`, separate profile folders) on the
loopback, over a small test scene plus the desert stream patch. Passes when:
1. Both connect; each has its own PlayerId and CharacterId (no fixed record number), from separate profile files.
2. Each moves independently; positions match on both ends in true coordinates, including after an origin shift on
   one client only.
3. Shared state: a door or light changed by one is seen by the other; one shared NPC has the same CharacterId on both.
4. Finances: each has its own account; a purchase by one changes only theirs; two simultaneous purchases of one item:
   exactly one succeeds; a resent request charges nothing.
5. The client is killed and restarted: it rejoins as the same character, same place, same balance.
6. A client tries to change shared state directly: refused.
7. Offline single player still passes `VerifyWorldFlow` and the CONTINUE test.

## Decisions for Ishaan

1. ~~Portable characters~~: decided 2026-12-06, progress stays with its world for now; portability reviewed later.
2. Sleep in co-op: time skips only when everyone sleeps. Agree?
3. Reconnect grace: 3 minutes, body frozen and safe. Agree?
4. Relay needs his Unity Cloud project linked (Multiplayer Services package added then). M1.5 does not need it.
