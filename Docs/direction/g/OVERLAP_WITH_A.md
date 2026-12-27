# Lane G and lane A: what exists, and who builds what (2026-12-24)

Written by lane G (combat and health foundations) before any code, as Docs/direction/PARALLEL_LANES.md asks. Lane A
answered through the keeper on 2026-12-24 (section 4). Ishaan is the only one who approves rules; nothing here changes one.

## 1. What exists today

### Desert (arena game), reused, never edited by G

| System | File | What it gives Kesar |
|---|---|---|
| Health and damage | `Health.cs` (`DamageInfo`, `BodyPart`, `Damaged`/`Died`/`CorpseHit`, `Kill`, `ResetHealth`, `SetMaxHealth`) | the one pool and damage event for every body; `destroyOnDeath` must be off for pooled walkers |
| Hitboxes | `Hitbox.cs`, `BodyDamageProfile.cs` | per-part multipliers; **a limb hit never kills** (core cap, `limbCoreShare`/`limbCoreFloor` without `EnemyWounds`) |
| Gun | `Weapon.cs:620-645` | hit collider -> `Hitbox.Receive` or `Health.ApplyDamage`; then `FPSImpactManager.HandleImpact` (no WorldHit for flesh) |
| Melee | `MeleeStrike.cs` | target search accepts only `EnemyAI` (`:666`); with no man in reach, the blow goes to `WorldHit.Send` as Punch/Kick (`:861-880`) |
| Grab, clinch, kick | `MeleeGrapple.cs`, `EnemyAI.Grapple` | enemies only; never a civilian (`Civilian.cs` header) |
| Props | `WorldHit.cs` (`IWorldHit`, `WorldHitInfo`, Bullet/Kick/Punch/Body/Blast) | doors, glass, bins, `PhysicsProp`, `LooseProp`, `CarWreck` |
| Vehicles on people | `VehicleStrike.cs` | damage by speed squared (`damageAt10` 220, `minSpeed` 2.5, player share 0.4), only for the desert Civilian/Enemy/Player layers and types |
| Blasts | `Explosion.cs`, `BlastSpec` | `Health` in radius, `fromBlast` |
| Wounds, neck wound, gore, ragdoll | `EnemyWounds`, `EnemyNeckWound`, `EnemyGore`, `RagdollController.cs` | enemy rig only; no ragdoll on the Kesar citizens |
| Noise | `NoiseSystem.cs` (Movement, Gunfire, Violence, Blast, Shout) | what listeners hear; Kesar walkers listen to Gunfire only |
| Death and respawn | `WorldDirector.OnPlayerDied`/`Respawn` (`:162-175`) | way-in respawn, but banks `Wallet` coins: breaks ECON-004 in Kesar |
| Police and stars | `PoliceDirector`, `WantedLevel`, `TrafficDirector`, `LevelManager.SpawnOutsider` | desert only |

### Existing animation clips (reused; no new clip)

`Assets/Animations/Mixamo/`: Hits (Hit_Stomach, Hit_Side_Big, Hit_Shoulder_Fall, Hit_Rifle...), Injured (Fall_Backwards,
Stumble_Trip, Stumble_Jog, Injured_Stumble_Idle, Limp_*), GetUp (GetUp_Back, GetUp_Stomach, GetUp_KnockedDown), Deaths
(Death_Front, Death_Back, Death_Right, Death_FallForward...), Life (Life_Cower, already in the citizens' animator).

### Kesar, built so far (none of it combat)

- `KesarPlayer` / `PlayerMotor.walkOnly`: no `Weapon`, no `Health`, no melee, no respawn (lane A).
- `KesarCitizen`: capsule for shots (impact only), 16 wound links made and **switched off** (FP1.4, 2026-12-18); animator
  with idle, walk, run, cower (lane B builder `FPSKitKesarPeople`).
- `KesarPeople`: `Struck(body, from)` / `Frighten` (flee along the walk graph; FEAR-003 gunfire seen), lane B.
- `KesarPeopleContact`: bumps (Bump/Shoulder/Stagger, harmless, nobody falls) and NPC-011 car avoidance, lane B.
- `KesarCarBrain` car-person clearance and `DrivableCar.Knocks` (test counter, no damage), lane A.
- Lane B's checks assert citizens carry no `Health` (`FPSKitKesarPeople.cs:604`, `FPSKitKesarWalkersTest.cs:344`): those
  assertions belong to the FP1.4 decision that NPC-009 (approved 2026-12-23) has since superseded; lane B updates them when
  it wires G's target onto citizens.

### What lane A built for M1 combat

Nothing (confirmed by A through the keeper, 2026-12-24; `git log` of Runtime has no combat commit; no `Kesar*Health`,
`Kesar*Combat`, `Kesar*Punch` or `Kesar*Hit` file).

## 2. The shared damage/impact event (for G, E1, F and A)

One struct, one call, used by every lane that hurts or shoves a body: `KesarHitEvent` raised with `KesarHits.Raise(ref e)`.

```
KesarHitEvent { kind: Bullet | Punch | Kick | MeleeWeapon | Thrown | Vehicle | Blast | Fall;
                instigator (GameObject, may be null), collider (what was struck), point, direction (travel of the blow),
                impulse N s, speed m/s (vehicles, falls, thrown), mass kg (thrown), damage (filled by the rules), part, heavy,
                deliberate (filled by the rules) }
```

Stages, each with one owner (CLAUDE.md foundation 3):

1. **Rules** (G, `KesarCombatRules`, data `Resources/KesarCombat.json`): NPC-009 decides damage. Ordinary contact (NPC-008) has
   no kind here: it is lane B's (section 5). Thrown: damage only above an impulse threshold. Vehicle: below a speed it is contact; above, damage
   by speed squared (the desert curve, as data). Punch/Kick/MeleeWeapon/Bullet/Blast: damage.
2. **Physics**: a struck collider without a Kesar body goes to `WorldHit.Send` (props, doors, glass: unchanged desert owner).
3. **Health** (desert `Health`/`Hitbox`, unchanged): through the hitbox when the collider has one (limb cap), else `Health`.
4. **Reaction** (G, `KesarHitTarget` + `KesarHitReaction`): direction (front, back, left, right) and severity (flinch,
   stagger, fall, defeated), then down, get up, recover, with the existing clip for each, as data.
5. **Listeners** (`KesarHits.Raised`): fear (G, `KesarCombatFear`, FEAR-003: civilians only, never police or players);
   the crime owner (police lane, later: LAW-001 radius from the instigator's position carried in the event); persistence of
   an injured NPC (NPC-006, lane B); sound (`NoiseSystem` Violence for a deliberate harmful blow).

Gunfire and blasts already reach `Health` through the desert code (`Weapon`, `Explosion`). The Kesar target listens to
`Health.Damaged` and turns any damage that did not come through the router into the same event (kind Bullet or Blast), so
every path ends in one reaction and one `Raised`, never two. A punch or kick from the unchanged `MeleeStrike` (its "no
enemy in reach" path) reaches the target through `IWorldHit`, so the existing melee works on citizens without editing it.

Host only: `KesarHits.Raise` does nothing unless `NetSession.IsAuthority`.

**E1 (thrown objects)**: on a body contact above the object's own rest, raise `kind = Thrown`, `impulse` = mass x relative
speed, `mass`, `instigator` = who threw it. **F (traffic)**: on a car's body overlap with a person, raise `kind = Vehicle`,
`speed` = closing speed, `instigator` = the driver or the car. Neither decides damage itself.

## 3. Proposed split

**G builds (new files only, in G's names):**

- `KesarHit.cs`: the event, kinds, result, the router, `Raised`.
- `KesarCombatRules.cs` + `Resources/KesarCombat.json`: every number (health pools, punch/kick damage, thrown and vehicle
  thresholds, reaction thresholds and timings, fear radius, respawn delay, defeat cost 0, clip names).
- `KesarHitReaction.cs`: direction, severity and the recovery state machine (pure, testable with explicit time).
- `KesarHitTarget.cs`: the body component (player, civilian, police): binds `Health`, implements `IWorldHit`, holds the
  reaction state, tells the body's owner what to play and whether it may move.
- `KesarCombatMelee.cs`: a melee impact adapter for callers that do not use `MeleeStrike` (a cast from the eye that raises
  Punch/Kick/MeleeWeapon), plus the weapon adapter (bullets via `Health.Damaged`).
- `KesarCombatFear.cs`: who is frightened by a harmful blow nearby (radius as data), civilians only.
- `KesarDefeat.cs`: player defeat and respawn: delay, respawn point from a provider A gives, cost as data (0 now), charged only
  through a delegate to the credits owner (never `Wallet`, ECON-004), health and reaction reset.
- `FPSKitKesarCombat.cs` (editor): `Verify()` headless check, report `Build/Kesar/kesar-combat.txt`.

**A keeps (and wires G's parts in):** `KesarPlayer`, `PlayerMotor` use, `DrivableCar` (gun cruise Q, exiting armed),
`KesarWorld`, `GameInput`, `ControlSettings`, `FPSKitKesarMain` (the player rig, `Weapon`, `MeleeStrike`, view model),
`FPSKitBatch` lines, scene rebuilds, the Studio queue, builds. The respawn place (clinic or way in) is A's provider.

**B keeps:** `KesarPeople*`, `KesarCitizen`, bumps (`KesarPeopleContact`, NPC-008 contact itself), flee movement, the
citizens' animator states (G names the clips; B's builder adds them), recycling (calls `KesarHitTarget.ResetForReuse`),
persistence of the injured.

**Not G's now:** police, witnesses and stars (LAW-001..009, POLICE-008: crime owner, from `Raised`); FEAR-001/002/004-006
(reputation-weighted fear: milestone `later`); ragdolls for citizens (needs an art rig set-up); wounds on citizens' 16 links.

## 4. Lane A's answer (keeper relay, 2026-12-24)

Agreed: nothing combat-related exists for Kesar. G builds the systems in new files (health/damage events, shared impact,
melee and weapon impact adapters, directional reactions, fear, stumble, fall, recovery, defeat, respawn). A wires them into
the Kesar player, scene and car; DrivableCar, KesarPlayer, KesarWorld, GameInput, ControlSettings and FPSKitKesarMain stay
A's, including the car's gun and exiting while armed. G gives A exact wiring patches. Priority is PT-1b (health, melee and
one gun, reactions, respawn, basic police). Defeat penalties are undecided by Ishaan: respawn at no cost, the cost as data.

## 5. Keeper ruling on contact (QA finding C3, 2026-12-24) and the shared reaction

Ordinary body contact, bumps, shoulder contact and the NPC-008 stagger or fall from a sprint belong to lane B
(`KesarPeopleContact`). G's reactions cover NPC-009 only (combat, thrown objects, vehicles, blasts, hard landings). Done in G:
the Bump kind is removed from `KesarHitKind`, `KesarCombatRules`, `KesarHitReaction` and the adapters; the walk/sprint bump
numbers are gone from `KesarCombat.json`; a world body blow (`WorldHitKind.Body`) reaching a citizen is ignored by the target.

**Proposal: the shared stagger/fall is G's function, called by B's contact code.**
`KesarHitTarget.PlayContactReaction(KesarHitSeverity severity, Vector3 travel)`: B decides *whether* and *how hard* (its own
classifier, NPC-008); G's function only plays it on the one timeline (stagger, or fall > down > get up > recover) with the same
clips as combat. It takes no health, raises no `KesarHits.Raised` event, frightens nobody, makes no noise and no crime, and a
Defeated request is lowered to a fall (a contact never defeats). Why G's rather than B's: a body hit by a punch while
staggering from a bump, or bumped while getting up from a car, must have one state, so the timeline has to live on the body's
one `KesarHitTarget`; B keeps every contact rule and number. B's call line (in `KesarPeopleContact`, where it now starts a
Stagger): `if (w.body.TryGetComponent<KesarHitTarget>(out var t)) t.PlayContactReaction(KesarHitSeverity.Stagger, pushDirection);`
and it reads `t.CanMove` instead of its own `staggerUntil` once adopted. Until B adopts it, B's own stagger stays as it is.
Checked by KC-02 (no contact kind; no damage, event, noise or fright; never a defeat).
