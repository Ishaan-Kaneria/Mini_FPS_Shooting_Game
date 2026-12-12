# Copilot instructions for Mini FPS Shooting Game

## Project context

- Unity project targeting Unity 6000.6.0f1 with URP 17.6.0.
- This is a generated-content FPS game. Most runtime scene content is created by editor tooling and saved under `Assets/FPSKit_Generated/`, `Build/`, and `Build/WebGL/`.
- The project is intentionally data-driven: arenas, enemies, levels, store entries, and UI are built from generator code and ScriptableObjects rather than authored scenes.
- Read the relevant section in `Docs/DESIGN_NOTES.md` before changing a subsystem it covers; the project has a lot of game-specific rules that are not obvious from a single script.

## Setup and verification commands

### Initial setup

```bash
git lfs pull
```

This repo stores audio and other large assets in Git LFS. Without `git lfs pull`, imported audio is replaced by pointer text instead of real media.

### Unity batch checks

The canonical validation path is `Tools/unity-batch.sh`. It runs Unity in batch mode and refuses to start if another editor holds the project lock.

```bash
# Default compile / smoke check
Tools/unity-batch.sh

# Single focused validation
Tools/unity-batch.sh FPSKitBatch.VerifyBuild
Tools/unity-batch.sh FPSKitBatch.VerifyLevels
Tools/unity-batch.sh FPSKitBatch.VerifyStore
Tools/unity-batch.sh FPSKitBatch.VerifyFlow
Tools/unity-batch.sh FPSKitBatch.VerifyCombat
Tools/unity-batch.sh FPSKitBatch.VerifyReplay
Tools/unity-batch.sh FPSKitBatch.VerifyStatics
Tools/unity-batch.sh FPSKitBatch.VerifyControls
Tools/unity-batch.sh FPSKitBatch.VerifyRosters
Tools/unity-batch.sh FPSKitBatch.VerifyTouch
Tools/unity-batch.sh FPSKitBatch.VerifyTerrain
Tools/unity-batch.sh FPSKitBatch.VerifyObjectives
Tools/unity-batch.sh FPSKitBatch.VerifyZone
Tools/unity-batch.sh FPSKitBatch.VerifyDevices
Tools/unity-batch.sh FPSKitBatch.VerifyBomb
Tools/unity-batch.sh FPSKitBatch.VerifyWounds
Tools/unity-batch.sh FPSKitBatch.VerifyReach
Tools/unity-batch.sh FPSKitBatch.VerifyHudLayout
```

For render-sensitive checks, run with a real graphics device:

```bash
UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.BuildDashboard
```

There is no separate npm/yarn/lint workflow in this repo; the Unity batch validation commands are the project’s standard gate.

## High-level architecture

- `Assets/Scripts/Runtime/` contains gameplay logic in a flat, global namespace.
- `Assets/Scripts/Editor/` contains editor tooling under `namespace FPSKit.EditorTools`, wrapped in `#if UNITY_EDITOR`; there are no `.asmdef` files, so the folder name is the build gate.
- The game is built from generators and data assets rather than hand-authored scenes. `FPSKitSceneBuilder`, `FPSKitMenuBuilder`, and related editor tools rebuild arenas, levels, themes, enemies, store entries, and UI.
- Core systems split by concern rather than folder:
  - input and controls: `GameInput`, `ControlSettings`
  - player and combat: `PlayerMotor`, `Weapon`, `BombThrower`, `EnemyAI`
  - progression and economy: `Wallet`, `Loadout`, `Campaign`, `LevelProgress`
  - level orchestration: `LevelManager`, `LevelSet`, `GameSession`, `GameDirector`
  - UI and theming: `HUDController`, `HudView`, `UITheme`, `UIKit`
- Generated content intentionally lives under `Assets/FPSKit_Generated/`; fix the generator or the asset definition rather than patching generated `.unity` or build output files.
- WebGL deployment uses `Build/WebGL/` and `Assets/WebGLTemplates/FPSKit/` as the template source.

## Key conventions

- Use the project’s menu-driven build flow instead of hand-editing generated scenes: `FPSKit → Build Scene`, `FPSKit → Build Dashboard`, and `FPSKit → Build ALL Themes`.
- Generated output is not source. If a scene, level, enemy, or menu is broken, fix the generator or the ScriptableObject definition instead of editing the generated artifact.
- Match the project’s exact Unity version; a different 6000.x patch or Unity edition can rewrite `ProjectSettings` and generated scenes and create noisy diffs.
- Domain reload is disabled. Any static that holds state must be reset in a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` hook on its own class; otherwise behavior can work once and fail on the next Play session.
- Shared ScriptableObjects are treated as baselines, not mutable runtime state. Upgrades are applied as runtime multipliers on components rather than writing changes back into `WeaponData`, `BombData`, or `EnemyArchetype` assets.
- Store item IDs and serialized field names are intentionally stable. Use permanent IDs and avoid renaming serialized data that other systems expect to read.
- Input must go through the project’s control layer (`GameInput` / `ControlSettings`), not direct `KeyCode` reads or a separate input system implementation.
- Use the existing `Tools/unity-batch.sh` harness for validation instead of ad hoc scripts; this is the repo’s standard user-facing gate.
- Before opening a PR, prefer running the smallest relevant `FPSKitBatch.Verify*` check that covers the touched system; `VerifyReplay` and `VerifyStatics` are especially important in this project.
- Read the relevant `Docs/DESIGN_NOTES.md` section before changing gameplay behavior. This project has several rules that are only documented there.
- New content should be added as a new asset or data entry, not as a special branch in a builder. For example, new arenas are `LevelTheme` assets, new levels are `LevelSet` entries, and new enemies are `EnemyArchetype` objects.
- If a build fails with no sound, suspect a corrupted `Library/` folder before making code changes; close Unity and rebuild the project after deleting it.

## Project-specific guardrails

- `Assets/FPSKit_Generated/`, `Build/`, and `Build/WebGL/` are all regenerated output. Fix the generator, not the generated result.
- `PlayerPrefs` persists progression and catalog ownership; keep IDs stable and never write purchase state into shared asset data.
- `Tools/unity-batch.sh` will exit early if Unity is already open, to avoid lock conflicts and editor/library corruption.
- Use `git lfs pull` before working with imported media or audio because this repo stores some assets in Git LFS.

## Arena work handoff and cleanup boundary

This section records the user's request to remove the prior assistant's arena changes and
leave a detailed work list in this file only. At the start of that cleanup request,
`git status --short` did not show the earlier Industrial Warehouse or Desert Outpost
source changes as pending edits. Do not try to reconstruct or reverse them from memory,
and do not use `git checkout`, `git restore`, `git reset`, or deletion to remove other
work. The current worktree contains separate uncommitted changes and newly added assets;
they are not part of the arena cleanup and must be preserved. Keep this file as the only
file changed for the cleanup/handoff task.

### Previously completed arena work

- **Industrial Warehouse:** the perimeter gate selection was widened to include roads on
  the ring road; four central gates received rotating amber warning beacons; the large
  boundary mesh collider was replaced by four box colliders; and `VerifyBuild` gained
  checks for those perimeter colliders and beacons. Later additions put storm-drain
  grates along straight road gutters and safety bollards at production-hall truck doors.
- **Desert Outpost:** diagnosis identified that the outer village lots could cross the
  flat village-pad boundary while their buildings were placed at the site's common
  height. Town lot selection was tightened, hamlet pad/claim extents were increased to
  cover the intended rectangular footprint, and timber sunshades were added above
  doors and windows.
- **Safe Mode compile issue:** a malformed XML documentation comment in
  `FPSKitLevels.cs` caused `CS1519`. It was corrected, and a subsequent Unity compile
  check passed.
- **Historical validation:** the work session reported successful compile checks,
  Industrial Warehouse `VerifyBuild` and `VerifyReach`, Desert `VerifyTerrain`,
  `VerifyZone`, and `VerifyReach`, plus graphics-device view captures for both arenas.
  These results are historical, not proof that the current checked-out files contain
  those changes or that newly generated scenes are up to date.

### Status 2026-10-19 (combat audit Part C, commit a19b1fb)

- Checked: all the work listed above is in the checkout (committed inside 8858bf5). Desert Outpost was rebuilt from
  its generator; the town street, town overview, village lane, farm and both hamlets were rendered and inspected, and
  the wall footings measured (no wall, yard wall or mosque has its foot off the sand). Sunshades show at door and
  window scale. `VerifyBuild` builds and checks Industrial Warehouse only (theme hard-coded).
- The pale-blue L in the sky was the hold-ground objective marker (`LevelObjective`), fixed; the despawn warning
  (158 m vs 324 m) fixed with Desert spawn zones and a fitted leash (`FPSKitDesertSpawns.cs`, `VerifyDesertSpawns`).
- Open: `VerifyTerrain` fails on Abandoned Fairground ("no terrain chunks found"), not caused by this work.

### Remaining work, if the user asks to continue arena development

- Rebuild **Desert Outpost from its generator** before judging the village or hamlet
  fixes. The previous session's capture may have used an already-generated scene, so
  its screenshots did not conclusively show the new sunshades or prove that the
  builder changes reached the scene.
- Inspect the rebuilt town street, town overview, village lane, hamlet and farm views.
  Confirm that house walls and yards meet the ground, no house hangs over a dune, and
  the timber sunshades appear at a plausible scale.
- If the relevant generator edits are present and rebuilt, run the appropriate compile,
  terrain, zone and reachability checks through `Tools/unity-batch.sh`. Do not assume
  `VerifyBuild` targets Desert Outpost: inspect its entry point and arguments first;
  its documented/default behavior has been to build Industrial Warehouse.
- If investigating physics, inspect Unity's current editor/batch log for the exact
  warning or error and identify its scene object/collider. Passing build and reach
  checks does not prove that every gameplay collision is error-free.

### Do not do

- Do not delete or revert unrelated modifications, untracked files, imported assets,
  package changes, generated files or user work just because they were present during
  a prior session. Check the current diff and ownership before touching any file.
- Do not hand-edit generated scenes under `Assets/FPSKit_Generated/` or build output.
  Fix the appropriate generator or source asset, then rebuild through the project tools.
- Do not claim that the Desert Outpost visual fix is confirmed until its scene has been
  rebuilt from the current generator and the resulting views have been inspected.
- Do not claim that all physics errors are gone based solely on compile, build,
  terrain or reachability checks. Report exactly which log evidence and tests were
  checked.
- Do not recreate the old Safe Mode error or alter `FPSKitLevels.cs` merely to repeat
  the historical fix; first inspect the current compiler output.
- Unless the user explicitly requests implementation, provide a prioritized list of
  findings and recommended next steps rather than changing arena code. If the user asks
  for a cleanup constrained to this handoff file, modify this file only.

## Combat realism audit handoff (2026-10-15)

This section preserves the findings from the user's Play Mode animation/combat audit
and the follow-up source trace. It is evidence and investigation guidance, not approval
to change gameplay. The user asked for a detailed running list to guide future prompts.
When resuming combat work, verify the current source and reproduce the behavior before
implementing or describing an item as fixed. Keep observed behavior, code-level risks,
and requested features clearly distinguished.

### Status of the findings (updated 2026-10-19, Parts A, B and C done)

| # | Finding | Status |
|---|---|---|
| 1 | Player surges forward during melee | **Fixed** `0dc7f1a`: lunge removed; no step-up onto a standing enemy. `VerifyMeleeMotion` (48 trials) |
| 2 | Enemy guns float after death | **Fixed** `742edcb`: convex hulls per gun part (`GunColliders`), swept CCD. `VerifyGunDrop` |
| 3 | Fists when out of ammo (feature) | **Done** `7b090e2`: the gun drops once out of ammo (`GroundGun`), fists up, pick up any gun (`GunPickup`, E / D-pad up / RELOAD reads PICK UP), enemy rifles with their rounds, ammo boxes re-arm or are kept. `VerifyFists` (20 checks). One gun carried, so no switch |
| 4 | Get-up pose/root discontinuity | **Fixed** `7696725`: head/arm pops after the rise; root readings explained. `VerifyGetUp`. Still open: the limb test's 8 cm pelvis bar trips about 1 run in 5 (pre-existing, at 7-8.4 cm before and after); needs a decision |
| 5 | Melee hits through cover | **Fixed** `2ea5b8c`: line of sight and range + 0.25 m at impact. `VerifyMeleeRules` |
| 6 | Melee noise/events on a miss | **Fixed** `2ea5b8c`: `AttackStarted` / `Landed` / `Missed`; violence noise only on `Landed` |
| 7 | Queue across a pause; crowd buffer | **Fixed** `2ea5b8c`: queue cleared when strikes are not possible; buffer grows while full |
| 8 | Kick tuning and view | **Fixed** `2ea5b8c`: `kickKnockback` wired as the no-ragdoll fallback; kick leaned 8 deg and 8 deg right (0 frames hide over half the target, `VerifyKickView`). Limp left as is (root motion, walk/run blend); his play-test to judge |

Design notes: `Docs/DESIGN_NOTES.md`, "A strike never moves the player, and a blow is heard only when it lands", "Fists when out of ammo".

Also since Part A: `VerifyCombat`'s one-in-two "no damage" was the test (wall-clock windows, luck, noticing): fixed `4875411`, see "VerifyCombat's no damage coin flip".

### Project rules relevant to combat changes

- Read the relevant combat and animation sections of `Docs/DESIGN_NOTES.md` before
  changing behavior. In particular, see "The punch, and the hands that throw it,"
  the player-body/hybrid view-model rules, and "Enemies answer a blow on its frame,
  and lose limbs only to heavy weapons."
- Do not edit `Assets/FPSKit_Generated/` scenes/assets or `Build/` outputs as the
  source fix. Change the runtime code, generator, or source asset that owns the behavior.
- Player input goes through `GameInput`, `ControlSettings`, and the existing touch
  layer. Preserve the distinction between mouse aim (no melee aim assist) and pad/touch
  magnetism unless a deliberate design change is requested.
- A melee camera strike should not move the camera for impact. Enemy reaction starts
  on the contact frame; do not reintroduce world hit-stop that delays the enemy.
- Unity may already be open during visual testing. Do not launch
  `Tools/unity-batch.sh` while the Editor holds the project lock. Use the project's
  canonical focused checks after closing Unity.
- The worktree has contained many unrelated edits and untracked user assets. Check
  current status before editing and never broadly restore, reset, clean, or overwrite
  user changes.

### Prior Play Mode evidence and limits

- A representative live-Editor pass captured player idle, walk, run, sprint, run-fire,
  aim, reload, punch, kick and hand/weapon poses, plus enemy hit, kick, knockdown,
  get-up, rage and injury reactions. Captures are under `Build/AnimationAudit/`.
- The audit enumerated 144 imported animation clips; the enemy controller references
  85 distinct clips and the player-body controller 40. The audit did **not** manually
  play every imported clip or every state transition in isolation.
- The full `FPSKitLimbTest` report (`Build/LimbTest/report.txt`) passed its limb-health,
  one-leg limp, two-leg crawl, disarm, crawler-after-kick, rifle handling and several
  fall/get-up checks, but failed the frame-to-frame bone-turn check once: head rotation
  changed 32.8 degrees during/just after `GetUp_Stomach`, beyond the 25-degree threshold.
- A later falls-only run failed continuity measurements with a 12.7 m pelvis step and
  180-degree root rotation just after a get-up. The exact clip/measurement changed
  between runs. Treat this as a **confirmed test failure requiring investigation**,
  not yet proof of a visible gameplay teleport: root alignment, root-motion timing,
  test sampling, and clip transitions need to be checked at the exact failing frames.
  Investigate `EnemyBody.GetUp`, `AlignRise`, and `EnemyMotor` root-motion handoff.
- The audit completed with Play Mode stopped and `IndustrialWarehouse` active and not
  dirty. Test-generated changes to `PlayerBody.controller` and `AITest.unity` were
  reverted; the two serialized fields added by the Editor to
  `PlayerBodySettings.asset` were also removed. This cleanup was limited to known
  test side effects; do not repeat without checking current status.
- No gameplay source was changed by the audit. `VerifyCombat` was not run in this
  continuation because the Editor was open; earlier audit claims are not a substitute
  for reproducing behavior in the current checkout.

### Prioritized findings

#### 1. Player surges forward during nearby melee attacks

**User-observed behavior:** The player can be shifted forward when walking toward a
nearby enemy and then kicking or attacking; the user wants player movement to remain
steady regardless of whether an enemy is present and whether the player is walking,
running, or standing.

**Source trace confirms the likely cause for melee:** `MeleeStrike.Throw` calls
`Close(target, range)` when a target is selected. `Close` invokes
`PlayerMotor.Lunge(...)` whenever the target is within the configured lunge range and
the distance exceeds the stop distance. The checked-in `MeleeSettings` defaults are:

- `lungeRange = 3.6 m`
- `lungeStopDistance = 0.75 m`
- `lungeMaxStep = 2.2 m`
- `lungeSeconds = 0.11 s`

The condition is not restricted to targets just outside the displayed punch/kick
range: it also permits a lunge toward a target already in that range. The displacement
is added to ordinary movement in `PlayerMotor.HandleMove` via `LungeStep`, so walking
or running input can combine with it. `Close` runs for strikes with a selected target,
including kick. This is a strong source-supported explanation for the kick/melee
surge the user reported.

**Shooting distinction:** The inspected `Weapon.FireOnce` / `FireRay` path applies
recoil and camera shake but does not call `PlayerMotor.Lunge` or intentionally move
the player. A player shift during shooting without a recent melee attack was **not
reproduced or explained by that path**. Test kick, punch, fire, and fire immediately
after a melee action separately, measuring player root displacement with movement
input held and released.

**Future fix/test requirement:** Do not assume the user wants all melee lunging removed
unless the implementation request says so. The stated requirement is no involuntary
player displacement when attacking, whether moving or stationary, with or without a
nearby enemy. Decide whether the lunge should be disabled, limited to a deliberate
movement animation/input, or replaced with animation-only reach; preserve wall and
collision safety. Add a Play Mode regression that measures root displacement for
standing, walking, and running attacks, both with a nearby target and with no target.
Confirm shooting does not change root position independently of movement input.

#### 2. Enemy guns appear to float after death

**User-observed behavior:** Enemy guns are reported to float above the surface after
the enemy is killed.

**Source plausibility, not yet visually reproduced:** On death, `EnemyBody.OnDied`
calls `DropGun`. Rigged enemies delegate to `EnemyRifle.Drop`, which makes the gun a
free rigidbody and creates a box collider from mesh bounds. The non-rigged path in
`EnemyBody.DropGun` also uses a generic box if no collider exists. A collider that is
larger than or offset from the rendered gun can stop at the floor while leaving the
visible model suspended; impact angle and physics settling can contribute.

Earlier falls-test measurements found one dropped weapon resting about 2 cm above the
surface, but those were knockdown/fall cases, not a visual capture after an actual
enemy death. Do not report the death-drop defect as reproduced until checking a death
capture and measuring mesh-to-ground clearance after the rigidbody settles.

**Future test/fix guidance:** Reproduce on both rigged and non-rigged enemies, with
different weapon orientations and representative surfaces. Inspect collider bounds,
mesh pivot, rigidbody center of mass, and ground contact. Fix the source setup/helper
rather than patching generated scenes. Ensure the settled weapon is visibly supported
by the ground without tunnelling, hovering, or jittering.

#### 3. Requested feature: transition to fists/kicks when ammunition is exhausted

The user wants the player to drop the gun and prepare for punches/kicks when gun
bullets run out. This is a **requested feature**, not a defect already present.

Current behavior from source: `Weapon.FireOnce` plays the empty sound when the magazine
is empty and may auto-reload; a reload uses reserve ammunition when available.
`MeleeStrike` already exposes punch/kick independently. No automatic weapon-drop or
fists-ready transition on empty ammunition was found.

Before implementing, clarify/decide the trigger precisely:

- Empty magazine, or no ammunition remaining in either magazine or reserve?
- If the magazine empties but reserve exists, should normal reload still happen?
- Should the weapon be dropped as a physical object, holstered, or retained for later
  recovery? The user specifically described dropping it, so do not silently substitute
  holstering.
- How does the player recover/reload the weapon, if at all, and how do touch/pad
  controls communicate the new state?
- Make the transition idempotent: automatic-fire frames and empty-fire clicks must not
  spawn/drop the weapon repeatedly. Disable further fire while disarmed and preserve
  normal ammo accounting, HUD updates, weapon events, and save/load/loadout behavior.

Add targeted tests for magazine-empty-with-reserve, fully exhausted ammunition,
manual/automatic fire modes, touch/pad input, and recovery. Use existing weapon and
melee systems rather than a parallel input path.

#### 4. Get-up pose/root discontinuity

See the Play Mode evidence above. Inspect whether a measurement is comparing different
transforms or sampling before/after Animator evaluation, then capture the exact
failing frames. Keep a regression that fails if a genuine visible pop returns.
Do not relax the numeric threshold simply to make the test pass without establishing
the clip's actual frame-to-frame motion and player-visible behavior.

#### 5. Melee impact can ignore a newly appearing obstruction

`MeleeStrike.FindTarget` checks the obstruction when selecting a target. At impact,
`Animate` calls `Reaches`, which checks distance but does not repeat the line-of-sight
test before `Hit`. If the target moves behind cover during the wind-up, it may still be
hit. Verify with a target that crosses behind a wall during a swing; if confirmed,
recheck obstruction at impact with the correct enemy/player masks and collision
settings.

The impact reach currently permits `_pendingRange + 1.2f`, an extra margin after the
lunge attempt. Test whether this permits hits beyond the intended range, especially
when movement is blocked by a wall or the target moves during the swing.

#### 6. Melee event/noise occurs at throw rather than confirmed contact

`MeleeStrike.Throw` raises `Punched` / `Struck` when the attack is initiated; damage is
attempted later in `Animate` at the impact timestamp. `PlayerNoise.OnStruck` emits a
violence noise if the event has a target. Thus a targeted swing that misses can still
be represented as a blow/noise. Confirm intended hearing semantics; separate
attack-start, impact, and miss events if needed, and ensure enemy response corresponds
to the player's actual action.

#### 7. Queue timing and dense target selection

- A queued strike's 0.4-second lifetime is measured with scaled `Time.time`. If the
  game pauses via `timeScale = 0` while `MeleeStrike.Update` continues, the queue will
  not age during the pause. Verify pause behavior before calling this a player-visible
  defect; decide whether pause clears or freezes queued input.
- Target search uses a fixed `Collider[32]` with
  `Physics.OverlapSphereNonAlloc`. In a dense crowd, a full buffer can omit colliders
  without notifying the caller. Reproduce with many nearby colliders and ensure valid
  targets are not silently missed.

#### 8. Kick tuning and view obstruction concerns

- `MeleeSettings.kickKnockback` exists but the inspected kick path uses
  `kickLaunchSpeed` and `kickStagger`. Confirm whether `kickKnockback` is obsolete or
  intended for a non-ragdoll fallback before removing or wiring it.
- A first-person kick capture shows the boot/leg occupying much of the view. Review
  the full animation at impact to see whether it hides the target for too long; do not
  infer duration from a still image.
- The limb test measured a limp at 1.62 m/s, while its report estimated the clip's walk
  and run rates at ~1.24 and ~2.1 m/s. These estimates are approximate; compare the
  intended hurt movement against an actual in-game limp before changing speed.

### Recommended verification order for future combat prompts

1. Reproduce and measure the melee movement surge with no movement, walk, and run
   inputs; test kick and punch independently, with/without a target. Separately fire
   while stationary and moving to isolate recoil from displacement.
2. Capture a weapon immediately after an enemy is killed and after settling; inspect
   rendered-mesh clearance and collider contact.
3. If implementing empty-ammo fists, define magazine/reserve semantics first, then
   add an isolated player-state transition and regression tests.
4. Reproduce the get-up continuity failure with per-frame captures/logging around
   `AlignRise` and Animator/root-motion evaluation.
5. Test melee obstruction at impact, reach leniency, queue/pause behavior, and full
   overlap-buffer crowds.
6. Close Unity before running `Tools/unity-batch.sh FPSKitBatch.VerifyCombat` and the
   smallest additional focused check required by the changed files. Read the actual
   test report/log; a successful compile alone does not verify these runtime behaviors.
