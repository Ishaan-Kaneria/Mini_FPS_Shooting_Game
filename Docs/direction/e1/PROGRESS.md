# Lane E1: physical objects (grab, carry, drop, place, throw, put back) — progress

Branch `lane/e1-objects`. Written by the E1 helper (stopped at the usage limit, WIP 2ac55816); finished by the keeper session
2026-12-24: compiled as a whole (runtime and editor, 0 errors), metas added, reviewed, this file. Design: Docs/OBJECT_INTERACTION_AND_STORAGE.md.

## State (written / compiled / Studio-tested / playable / approved)
Written, compiled. Studio-tested: no. Playable: no (not on the Kesar player yet). Approved by Ishaan: no.

## What exists
- `KesarObjects.json`: hand tuning (reach, hold distance, throw speed and impulse, hold_break_m), impact thresholds, categories, storage
  kinds, 8 sample definitions (water bottle, milk pouch, biscuits, steel tiffin, spanner, folded kurta, small parcel, gas cylinder: too
  heavy to lift).
- `KesarObjectData` (definitions), `KesarObjectRegistry` (the one-location table: every instance id `I-<world>-<n>` is in exactly one
  place: ground in true coordinates and region, a storage slot, or a hand; moves by request id, host authority via NetSession.IsAuthority,
  repeated requests answered once, retired ids never reused, snapshot and restore with a duplicate repair), `KesarObjectLocation` and
  `KesarObjectSpace` (true coordinates through WorldStreamer, so origin shifts change nothing recorded), `KesarObjectBody` (the physical
  body follows the record; state separate from rendering; stops and records its pose before its tile unloads), `KesarObjectImpacts`
  (one event per body per repeat time, Thrown / Knocked, thrower, struck person or thing; the may-harm label follows NPC-009's data),
  `KesarContainer` / `KesarStorage` / `KesarStorageAccess` (open, locked, owner and household, categories accepted, slots).
- `KesarGrab`: G grabs, and with something held places where aimed or drops; F throws; R puts back where it was taken from; E stays
  KesarInteract. Taps only (his touchpad). Never through anything: the aim ray's first hit must be the object and a second line to it
  must be clear; storage records refuse a closed glass door with no collider; a held object snagged behind a wall is dropped there.
- `FPSKitKesarObjects` KO-00..KO-38: every action, the through-wall and closed, locked, not-yours and wrong-category refusals, too heavy
  and out of reach, host authority and repeated requests, one location per instance, retired ids, snapshot round trip, origin shift,
  region crossing, tile unload in flight, snag behind a wall. Its own primitive scene; never opens Kesar; never reads or writes a save.

The Patel prototypes, PropInteractor, PropWorld, PhysicsProp and LooseProp are untouched.

## Studio step (one job, seconds; can share a batch round)
`Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarObjects.Verify` (or the FPSKitBatch line below). PASS: exit 0 and line 1 of
Build/Kesar/kesar-objects.txt "N passed, 0 failed".

## Patches for lane A (after PT-1a; A owns KesarPlayer, KesarWorld and FPSKitBatch)
1. The keys already exist: GameAction.Grab/Throw/PutBack and Kesar's profile G/F/R (KesarPlayer.cs:41, KS-KEYS). Nothing to add there.
2. FPSKitBatch: `public static void VerifyKesarObjects() => FPSKitKesarObjects.Verify();`
3. On the Kesar player (KesarPlayer, after KesarInteract): `var grab = gameObject.AddComponent<KesarGrab>(); grab.eye = <the camera
   transform>; grab.controls = <the motor's ControlSettings copy>; grab.readInput = true;` and in KesarWorld
   `KesarObjectRegistry.Current ??= new KesarObjectRegistry(<world id>);` Behind a switch off by default until his play-test.
4. Shop goods stay on Kirana v3's own pickup (kesar-shop-interactions); KesarGrab ignores objects that are not KesarObjectBody, so the
   two do not compete. Joining them is a later step with his approval.

## Proposals for Ishaan (not built)
- **Save:** objects survive a quit only once the registry's Snapshot is written into the Kesar save. That is a save-schema change
  (a new `objects` block in Save v2: instances, retired ids, the counter, storage records). Proposal only; not integrated.
- **Prices (with lane E2):** item prices become data on the definition or the shelf as `KesarPrice` (currency + minor units) per
  E2's INTERFACE.md, paid through `KesarMoney` with a stable basket id; nothing calls it until M5. No change to KesarCredits or Wallet.
- **Theft:** taking from someone else's storage is refused for now (no rule yet); a LAW rule decides it later.

## Risks
- Never run: tuning (reach, throw speed, hold_break_m) is first values.
- The checks use primitives; the real Kesar fridges and almirahs need their storage parts tagged before the hand can open them.
- Thrown-object harm numbers are NPC-009's open placeholders (12 N s).

## Ishaan's validation list, 2026-12-24 (checks added, compiled, not run)
KO-39 grabbing from four sides and above; KO-40 throws in four directions from the ground and a 2 m platform, flat and raised; KO-41
fast objects (15/30/60 m/s) against a 5 cm wall; KO-42 carrying out of one building through its doorway and placing outside; KO-43 R
onto an occupied spot refused, then works once free; KO-44 no instance missing, doubled or sunk into a solid after everything. Already
covered: weight and reach (KO-23), closed and glass containers (KO-13..22), tile unloading and coordinate shifts (KO-33..36), snag
behind a wall (KO-37). NPC-009: every impact event carries kind (Thrown / Knocked), thrower, the struck person and an impulse, and the
may-harm label follows the data threshold; reactions, pain, injury and falls are lane G's at PT-1b, never this lane's. Ordinary body
contact (NPC-008) raises no impact event. If KO-41 fails at 60 m/s, the fix is ContinuousDynamic while thrown, not a lower speed.
