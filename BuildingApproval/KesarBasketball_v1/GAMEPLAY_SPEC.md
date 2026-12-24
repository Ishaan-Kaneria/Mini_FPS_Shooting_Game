# Kesar basketball court v1: gameplay preparation spec (provisional)

Specification only. No Unity gameplay is implemented. All positions are design-local (origin slot centre at the court
surface, +X to the gate, +Z to the hoop, +Y up); world values are in `PLANS/court_spec.json`. Placement: Unity
`Euler(0, 10.787, 0)` at the slot centre.

## Ball and hoop (compatible dimensions)

| Item | Value | Source |
|---|---|---|
| Ball | size 7, **diameter 0.24 m** (radius 0.12), **mass 0.62 kg** | FIBA 749-780 mm circumference, 567-650 g |
| Ball bounce | dropped from 1.8 m, rebounds 1.2-1.4 m (restitution about 0.82-0.88) | FIBA |
| Rim | top at **3.05 m**, **inner diameter 0.45 m**, rod 20 mm, inner edge 0.15 m from the board | FIBA |
| Hoop centre | `Anchor_HoopCentre` (0, 3.05, 2.875); world -4249.888, 1377.921 | |
| Clean window | (0.45 - 0.24) / 2 = **0.105 m**: the ball centre must pass within 0.105 m of the rim axis to miss the rod | |
| Backboard | **1.80 x 1.05 m**, 30 mm, bottom edge 2.90 m, face at Z 3.25 (1.20 m in from the baseline); inner rectangle 0.59 x 0.45 m, its lower line's top edge level with the rim | FIBA |
| Net | 0.42 m, 12 loops; visual only, **no collider** | |
| Pole | 0.20 m square steel, centre Z 5.40; padding 0.05 m to 2.0 m | |

## Scoring detection anchor

Two triggers on the hoop, both centred on the rim axis (see `PLANS/hoop_elevation.svg`):

| Trigger | Shape | Y range | Role |
|---|---|---|---|
| `Trigger_ScoreTop` | cylinder (or capsule) radius 0.215 m | 3.06-3.25 m | armed when the **ball centre enters it from above** (vy < 0) |
| `Trigger_ScoreBottom` | cylinder radius 0.16 m | 2.69-2.83 m | **a basket** when the armed ball's centre enters it moving down, within 1.0 s of arming |

Rules for the future owner system: a ball that leaves the top trigger upwards disarms; a ball entering the bottom
trigger from below never counts (an underhand throw from under the rim); one basket per arming (no double count). A
ball resting on the rim is outside both radii. The net and the scoring triggers never collide with anything.

## Collision specification

| Part | Collider | Physics material (start values) | Proposed layer |
|---|---|---|---|
| Ball | sphere r 0.12, Rigidbody 0.62 kg, **Continuous Dynamic** (the 20 mm rod is thinner than one physics step at 8-9 m/s) | bounciness 0.82, friction 0.6, combine max/average | `Ball` (new) |
| Rim | ring of **16 capsules**, collider radius 0.015 (visual 0.010, thickened for CCD), on the 0.235 m tube circle, plus one box for the bracket | bounciness 0.5 | `HoopRim` (new) |
| Backboard | one box 1.80 x 1.05 x 0.03 | bounciness 0.65 | `HoopBoard` (new) |
| Basket | `Trigger_ScoreTop`, `Trigger_ScoreBottom` (isTrigger) | none | `BasketTrigger` (new): collides with `Ball` only |
| Pole, arm, padding | boxes | padding: bounciness 0.2 | `Environment` |
| Fence, gate, posts | boxes at real height (3.2 m, 4.5 m north); gate leaf is physical on its `HINGE_Gate` empty | bounciness 0.3 | `Environment` |
| Court | one box (top at Y 0) | bounciness 0.8, friction 0.7 | `Environment` |
| Benches, rack | boxes | | `Environment` |

Layer matrix proposal: `Ball` collides with `HoopRim`, `HoopBoard`, `BasketTrigger`, `Environment`, `Default`; **not**
with `Player` or `Civilian` (the ball must not push people; it passes through, as `PeopleDoNotCollide` does for cars).
If the Unity session prefers no new layers, the minimum is one new `Ball` layer, with rim, board and basket told apart
by collider name (`COL_Rim_*`, `COL_Backboard`, `TRG_Score*`) and component. Either way the layers are provisioned in
`EnsureProjectTagsAndLayers()` only.

## Anchors (exported as named empties)

| Name | Local position | Facing | Purpose |
|---|---|---|---|
| `Anchor_HoopCentre` | 0, 3.05, 2.875 | | aim target for the assisted shot (`BombProjectile.SolveVelocity`) |
| `Anchor_PlayerStart` | 0, 0, -1.65 | +Z (towards the hoop) | the activity starts here (free-throw spot) |
| `Interact_BallRack` | 8.45, 0.9, -3.60 | | the E prompt target (`GameAction.Interact`) |
| `Interact_StandPoint` | 7.75, 0, -3.60 | +X (towards the rack) | where the player stands to press E |
| `Anchor_BallReturn` | 8.45, 0.95, -3.60 | | where the ball reappears: after a basket or miss in the activity it returns to the player after 3 s (audit section 5); a ball over the fence, stuck, or still for 8 s outside the activity goes back to the rack |
| `Anchor_GateOutside` / `Anchor_GateInside` | 9.50, 0, -2.05 / 8.10, 0, -2.05 | | route and NavMesh entry points through the gate |
| `Spot_*` (15) | `PLANS/court_spec.json` `spots_local_xz` | towards the hoop | challenge positions |

Challenge positions: `Spot_AroundWorld_1..7` (4.6 m, -90 to +90 degrees), `Spot_FreeThrow` (4.53 m), `Spot_Bank_Left/Right`
(3.0 m, 45 degrees), `Spot_Long_Left/Top/Right` (6.6 m), `Spot_Corner_Left/Right` (6.51 m). Long and corner spots are
beyond the 6.25 m line; all keep a 0.3 m body on the court.

## Notes for the Unity session

- The existing `PropInteractor` throw is 7 m/s (audit section 5). A 6.6 m shot from a 2.2 m release needs about 8-9
  m/s; the assisted shot solves its own velocity, so this matters only for free throws without assistance.
- The player capsule (r 0.3, height 1.63) and the double jump (about 3.0 m apex) cannot reach the rim; dunking is not
  planned.
- Reach and navigation: the gate (1.2 m) passes Resident (0.3) and Humanoid (0.5) radii; benches and the rack are
  NavMesh obstacles; the court has no raised surface a player can stand on except the benches (0.45 m).
- No real-time shadow-casting light: the two placeholder posts are emissive with at most one shared non-shadow light,
  decided by the atmosphere and streetlight sessions.
