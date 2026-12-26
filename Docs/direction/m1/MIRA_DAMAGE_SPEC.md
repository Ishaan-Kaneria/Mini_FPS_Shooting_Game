# Mira as the first advanced-deformation reference (specification only)

2026-12-26, Kesar car session, PT-1a damage step. Ishaan: "Prepare a specification for Mira as the first advanced deformation
reference model. Use derived copies only. Do not modify approved originals." **Nothing in Blender has been started.** Blender
work waits for his approved local working conditions. The Saloon (with the Horizon exterior) stays the regression car.

## What exists (read, not changed)

`VehicleApproval/KesarVehicles_v1/Damage_v3/` (Mira.blend, Mira_Study.blend, Mira.txt, README.md):
- **Separate panels:** bumpers, bonnet, four fenders, boot, doors, door cards, lamps and housings, mirrors, glass, hubs,
  suspension and Structure.
- **Shape keys:** Crush_FL/FR/RL/RR on every mesh at a corner, Fold_Bonnet, Fold_Boot, Dent_FL/FR/RL/RR on doors and cards,
  and Flat, RimStrike and Bent on wheels.
- **Mount_ empties** for attachments. The front steering pivots keep the hub when a wheel separates.
- **Cost:** LOD0 37,944 triangles, 6,080 over the plain exterior; LOD1 11,332; LOD2 3,268; LOD3 1,143.

## How it fits the damage authority (`VehicleDamage.cs`)

Each `VehicleDamage.Part` has a Mira mesh or shape key:

- **Bumpers:**
  - BumperFront: Bumper_F, with Crush_FL/FR weighted by the side of the blow.
  - BumperRear: Bumper_R, with Crush_RL/RR.
- **Bonnet and boot:** Bonnet with Fold_Bonnet; Boot with Fold_Boot. A misaligned bonnet is a small hinge rotation at the
  Mount, which needs one hinge pivot per lid.
- **Fenders:** FenderFL/FR/RL/RR map to Fender_* with Crush_* on that corner.
- **Doors:** DoorFL/FR/RL/RR map to Door_* and Card_* with Dent_*. Door cards move with their door. Intrusion is limited by
  the cabin rule below.
- **Lamps:** headlights, taillights, indicators and reverse lamps are separate meshes, so a broken lamp is hidden, or its
  housing kept and its lens removed.
- **Mirrors:** Mirror_L/R are separate; a broken mirror is hidden or dropped as a pooled loose part.
- **Wheels:**
  - Wheel_* with RimStrike and Bent.
  - Tyre: Flat (static; a rolling flat needs a rule first, see REQUESTS.md).
  - Suspension_* and Hub_* stay attached.
- **Hidden parts:** Roof, Cabin, Radiator, Engine and Steering have no visible deformation except Structure. They drive smoke
  and, once the rules allow, mechanics.

This replaces vertex pushing on Mira: the damage record (0 to 1 a part, small and saved with ITEM-006) sets shape-key
weights. That is cheaper than copying meshes, the same on every load, and the same at every frame rate. Free vertex dents
(CarDents) stay for the Saloon and for small local dents on top.

## What the derived copy needs (to be made as a copy, e.g. `Damage_v4/Mira_Game.blend`)

1. **Same part names on every LOD:** LOD1 needs its own simplified Bumper_F/Bonnet/Fender/Door/Lamp/Mirror objects. LOD2
   and LOD3 can stay single meshes, but need a damaged variant or keys for the four corners only.
2. **One pivot per lid and door, at the real hinge:** the doors have them; the bonnet and boot need them for misalignment.
3. **A rigid passenger cell:** the Structure, roof and pillars carry no Crush keys inside the A-B-C pillars. Door Dent keys
   are capped at 6 cm of inward travel at the B-pillar.
4. **Glass split by pane,** with crack masks in the atlas (CarGlass already breaks panes).
5. **A damage material slot:** bare metal and primer on fold lines, so paint is kept everywhere else and the scratch layer
   (Horizon's skin) has its own UV island per panel.
6. **Wheel attachment:** a Mount_ empty per hub, matching the WheelCollider centres.
7. **Budget:** at most +3,000 LOD0 triangles over Damage_v3 (target about 41,000 LOD0), with no new materials and the 1024²
   atlas unchanged.

## Order when he allows Blender work

1. Make the derived copy.
2. Run the checks (names on every LOD, pivots at hinges, the cell has no Crush keys, the triangle budget).
3. Import it into a scratch scene.
4. Map parts to keys in data (a per-design table on `VehicleDesign`).
5. Run the KS-IMPACT set on it beside the Saloon.

His review comes before it replaces anything.
