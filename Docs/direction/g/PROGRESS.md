# Lane G (combat and health foundations): progress

Worktree `.claude/worktrees/lane-g-combat`, branch `lane/g-combat` (never pushed). Brief: Ishaan 2026-12-24. Split with lane A:
`OVERLAP_WITH_A.md` (agreed by A through the keeper, 2026-12-24; contact ruling C3 in its section 5).

## Done (2026-12-24)

New files only, all in G's names. NPC-009 only; ordinary contact (NPC-008) is lane B's.

| File | What |
|---|---|
| `Assets/Scripts/Runtime/KesarHit.cs` | `KesarHitKind` (Bullet, Punch, Kick, MeleeWeapon, Thrown, Vehicle, Blast, Fall), `KesarBodyRole`, `KesarHitEvent` (shared by G, E1, F, A), `KesarHitResult`, router `KesarHits.Raise`, listeners `KesarHits.Raised` |
| `Assets/Scripts/Runtime/KesarCombatRules.cs` | data reader and `Decide` (NPC-009: combat; thrown above a threshold; vehicles by speed squared; hard landings) |
| `Assets/Resources/KesarCombat.json` | every number: pools, damage, thresholds, reaction times, fear radius, respawn delay, **defeat cost 0**, the reaction clips |
| `Assets/Scripts/Runtime/KesarHitReaction.cs` | direction (front/back/left/right), severity, the timeline (flinch; stagger > recover; fall > down > get up > recover; defeated), clip per phase and side |
| `Assets/Scripts/Runtime/KesarHitTarget.cs` | the body: binds desert `Health`; `IWorldHit` (the unchanged `MeleeStrike` punches/kicks citizens through it); gun/blast damage via `Health.Damaged` made into the same event once; `CanMove`/`Phase`/`Clip`; `PlayContactReaction` for B's contact |
| `Assets/Scripts/Runtime/KesarCombatAdapters.cs` | `Melee` (eye cast), `Vehicle`, `Thrown`, `Landed` |
| `Assets/Scripts/Runtime/KesarCombatFear.cs` | who a harmful blow frightens (radius from data); FEAR-003: civilians only |
| `Assets/Scripts/Runtime/KesarDefeat.cs` | player defeat and respawn: delay, lane A's place, cost from data via A's delegate only (never `Wallet`, ECON-004), full health, standing |
| `Assets/Scripts/Editor/FPSKitKesarCombat.cs` | headless `Verify()`, 25 cases KC-01..KC-25, report `Build/Kesar/kesar-combat.txt` |

Local checks: `Tools/quick-compile.sh --editor` 0 errors; `python3 Tools/check-game-rules.py` passes. Nothing existing edited.
No Unity, Blender, game or benchmark run.

Keeper ruling C3 applied the same day: no Bump kind, no second stagger classifier; the shared timeline is
`KesarHitTarget.PlayContactReaction` for B to call (OVERLAP section 5).

## Next (no overlap)

- Ragdoll hand-off interface for a defeated citizen (the rig set-up for the four bodies is art work, not started).
- A police-role target for the police owner (role exists; no police behaviour in G).

## Ready for Studio

**Step 1 (G's check; minutes; no scene, no graphics):**

    Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarCombat.Batch

PASS: exit 0; `Build/Kesar/kesar-combat.txt` line 1 says "25 passed, 0 failed"; every line PASS. Key lines: KC-01 data from
the file; KC-02 contact is B's (no kind, world body blow ignored, shared timeline harmless, never a defeat); KC-03..07 NPC-009;
KC-08 a limb hit never kills (desert Hitbox); KC-10..14 one event per blow on every path; KC-16 directions; KC-17 fall > down >
get up > recover > standing on the data's times; KC-20 FEAR-003; KC-21..23 respawn, cost via delegate, Wallet unchanged;
KC-24 every named clip exists; KC-25 no allocation per blow.

**Step 2 (guard, same round, only after step 1 passes):** `FPSKitBatch.VerifyCombat`, `FPSKitBatch.VerifyWounds`.
PASS: both exit 0 as before (G edits none of the desert files they cover).

FPSKitBatch line for lane A (A owns FPSKitBatch.cs), if A wants a short name:

    public static void VerifyKesarCombat() => Exit(FPSKitKesarCombat.Verify() ? 0 : 1);

## Wiring patches for lane A (A's files; A applies them)

1. **Player Health, defeat, respawn** (KesarPlayer, after the motor exists, or FPSKitKesarMain where the player is built):

```csharp
var defeat = KesarDefeat.Attach(gameObject);                 // adds Health (pool from data) + KesarHitTarget(Player)
defeat.FindRespawn = fell => NearestClinicOrWayIn(fell);     // A's: local position + yaw (DECISIONS 2026-12-06: nearest clinic)
defeat.Place = (pos, yaw) => { var cc = GetComponent<CharacterController>(); if (cc) cc.enabled = false;
                               transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); if (cc) cc.enabled = true; };
defeat.Charge = cost => KesarCredits.TrySpend($"defeat-{defeat.Defeats}", cost, "defeat");   // only when cost > 0 (0 now)
defeat.Target.Reacted += t => motor.AddShake(t.LastResult.severity >= KesarHitSeverity.Stagger ? 0.6f : 0.25f);
defeat.Defeated += d => { /* A: lower the gun, block input, fade */ };
defeat.Respawned += d => { /* A: input back */ };
```

2. **One gun and melee**: A's rig from `FPSKitSceneBuilder.BuildPlayer`. Nothing extra: rounds reach citizens through
   `Health.Damaged`; `MeleeStrike`'s no-enemy path reaches them through `IWorldHit`. Without `MeleeStrike`:
   `KesarCombatAdapters.Melee(gameObject, cam.position, cam.forward, KesarHitKind.Punch)`.
3. **The car hitting people** (DrivableCar/KesarCarBrain; lane F for traffic): on overlap with a person's collider,
   `KesarCombatAdapters.Vehicle(personCollider, driverOrCar, point, carVelocity.normalized, closingSpeed)`. Do not add the desert
   `VehicleStrike` to Kesar cars (it targets the desert Civilian layer and types).
4. The car's gun and exiting armed stay A's, unchanged.

## Wiring patches for lane B (B's files)

- Spawn (once per pooled body): `var t = KesarHitTarget.Attach(body.gameObject, KesarBodyRole.Civilian);` Recycle: `t.ResetForReuse();`
- Walker step: no own movement while `!t.CanMove`; play `t.Clip` (an existing clip path; B's builder adds those animator states).
- Fear: `KesarCombatFear.Frightened += (who, from, s) => KesarPeople.Instance.Struck(who.GetComponent<KesarCitizen>(), from);`
- Contact stays B's; to share the clips and timing: `t.PlayContactReaction(KesarHitSeverity.Stagger, pushDirection)` where B starts a stagger.
- Update the FP1.4 "no Health on citizens" assertions (`FPSKitKesarPeople.cs:604`, `FPSKitKesarWalkersTest.cs:344`): superseded
  by NPC-009 (approved 2026-12-23). Injured citizens persist (NPC-006): listen to `KesarHits.Raised`.

## For E1 and F

Raise the shared event, never decide damage: E1 `KesarCombatAdapters.Thrown(col, thrower, point, travel, massKg, relSpeed)`;
F `KesarCombatAdapters.Vehicle(...)`. Host only (the router refuses on a client).

## Requests for the keeper (G edits no catalogue)

1. NPC-009 questions: thrown threshold (`thrown_threshold_n_s` 12) and the vehicle mapping (`vehicle_min_speed_m_s` 2.5,
   `vehicle_damage_at_10_m_s` 220, from the desert) are placeholders in KesarCombat.json; move into NPC-009 `parameters` when decided.
2. Defeat cost: 0 in data until Ishaan decides (ROADMAP_V2 section 11).
3. After the Studio pass: NPC-009 implementation partial, testing written.

## Risks

- Edit-mode check only; no play-mode or animator test yet. The clips exist but are not in the citizens' animator (B's builder);
  the per-side clip choice is by file name and needs one look in motion.
- Citizens have no hitboxes (wound links off): every round is torso; the limb cap applies once hitboxes are enabled.
- Fear loops over every registered target per harmful blow (cheap; KC-25 checks no allocation, not time at 64+ bodies).
- Gun damage comes from the desert `WeaponData` against a 100 pool; tune at the PT-1b play-test.
