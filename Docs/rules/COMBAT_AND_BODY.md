# Rules: bodies, wounds, melee and the player's view

Read before changing Enemy*/Hitbox/Melee*/ViewModelRig/PlayerBody/EyeCamera/Weapon reload/captured animation.
Moved verbatim from CLAUDE.md on 2026-12-06 (CLAUDE.md keeps a pointer and the core rule). The history
behind each rule is in `Docs/DESIGN_NOTES.md` under the section named in the rule.

- Wounds (`EnemyWounds`) only slow or loosen an enemy; thresholds stretch by archetype
  `woundResistance`; bosses never crawl, disarm or die to one headshot. Lethal headshots are
  raised damage in `Hitbox.Receive`, never a side-channel kill. **A limb hit never kills**:
  `Hitbox.Receive` caps its core share (`DamageInfo.coreCapped`, floor
  `BodyDamageProfile.limbCoreFloor`); only head/neck/torso, blasts and melee finish a body.
  Limb states (Healthy, Wounded, Crippled, Severed) never improve: one crippled leg limps for
  life, two (or a severed one) crawl for life, and nothing stands a crawler up. Tuning is one
  `BodyDamageProfile` per type (`EnemyArchetype.bodyProfile`, `FPSKitBodyProfiles`). A hurt
  body moves by its clip's root motion with the agent following (`EnemyMotor`; every gait since
  Stage 2). Never reparent anything into the enemy's Animator hierarchy in play (it rebinds and
  freezes values): weapons are root children laid on sockets each frame. Write Defaults stays off.
  Standing still is its own state: no long idle at a movement blend tree's centre. Enemy body changes:
  FPSKit > Enemy > Build Rigged Soldier, then FPSKit > Enemy AI > Run Limb Test (open editor).
  Blood on surfaces is `FPSKit/BloodSurface` (probe-lit, reflection normalised to the light where it lies, F0 0.02); its quads use BlendProbes, never Off (sky light indoors came out white). Particles are Simple Lit. Blood obeys `GameSettings.Blood`.
  A limb comes off a living body only to a heavy blow (`WeaponData.damageClass` Heavy within
  `heavyRange`, or a blast) on a limb already crippled, with Blood on, never a boss (`EnemyBrutality`);
  pieces are capped (`SeveredPiece`). A melee blow's reaction starts on its contact frame: never slow
  `Time.timeScale` for hit-stop (VerifyCombat measures it). Stage 3 check: `FPSKitStage3Test.Batch`.
- Neck wound (`EnemyNeckWound`, added by `EnemyGore`): a light round through the neck is held short of a kill in `Hitbox.Receive`; he drops the rifle, both hands
  on the throat (`EnemyBody.ClutchHand`, axes from his shoulders, never the root), `EnemyAI.ThroatOpen` stops the fight and the flight, the artery pumps in beats
  (`BloodFX.Jet`) and the bleeding kills him as damage flagged `DamageInfo.bleed`, credited to the shooter. Never a boss; heavy rounds, blasts and a second round still finish him.
  A big splash is many fine drops (`BloodLibrary.splash`), not big ones. Check: `FPSKitNeckWoundTest.Batch` (`UNITY_GRAPHICS=1`; frames in Build/NeckWound).
- Grab and punch (`MeleeGrapple`, `Docs/DESIGN_NOTES.md` "The grab and punch", "Held is a fight"): face to face (head within
  `grabRange`, crosshair on it, facing) the press clinches him: bowed into the hand, chin up, eyes below the player's, the hand on
  the left side of his neck under the skull, arm in from the left (`MeleeSettings.grip`, by the head's own axes; Unity's cross is
  left-handed: the player's left is `Cross(up, toPlayer)` -- reversed, every grip sat on his right, forearm across his face); presses punch the face, straight/hook/uppercut (never finishing: `heldFloor`), then
  the overhand (kills a standard enemy, floors an elite); a hook at the belly doubles him over, the next press takes him bent.
  Never a boss. Held is a fight (`EnemyAI.UpdateStruggle`): he pulls back, winds up and punches the player unless a punch to his
  face stops it, and left alone (`releaseAfter`) or after `countersToBreak` he wrenches free and runs (`Bolting`). Pinned by
  `EnemyAI.Grapple` (back and forth only: a sideways sway orbited the view), holder collisions off, no `PlayAction` over the hold.
  While holding, the arms camera takes the world's FOV, eye and clip planes and keeps the world's depth (`SharedDepth`: the hand wraps
  behind his neck instead of lying in front of it). Measure a keyed bend in Blender before trusting a preview. Keyed clips on the Action layer
  (Blender: `Tools/blender/enemy_grabbed_clips.py`; set fps after Blender's FBX import, reset bone scale every frame, mute the IK
  to preview a bake). A melee kill is `Spun` (ragdoll along the blow), never the head-shot drop. Face damage: Blender shape keys
  (`Tools/blender/face_damage_keys.py`) baked onto the game's head by position (`FPSKitBatch.BakeFaceDamage`), driven by
  `FacialDamageHandler`. A staged test enemy has its `EnemyBrain` removed, not disabled. Judge it in motion:
  `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitPlayerShots.BatchGrappleVideo` + `Tools/shots/frames_to_video.py`
  (stood on open navmesh, or he is held short). Check: `FPSKitBatch.VerifyGrapple`.
- Punch (`MeleeStrike`): damage is a share of the target's pool by role (boss only chips);
  the touch button is always shown; the gun is lowered via `Weapon.Lower`, hits reported via
  `Weapon.ReportHit`. Drawn as a rifle-butt strike (`MeleeStrike.AnimateButt` via
  `Weapon.HandsRotation`/`HandsOffset`); no fist is built. Hands are lofted (`BuildGunHands`).
- The player's view is a hybrid (`Docs/DESIGN_NOTES.md` "The player is a body"): arms and gun are the
  first-person view model (`ViewModelRig`: FP_Arms, IK on the gun's grip points; the gun's motion from the
  Low Poly Shooter Pack's clips, baked as deltas into `FirstPersonClips` by `FPSKitBatch.BakeFirstPersonClips`
  from Assets/AnimationStaging, played about our own grip; no clip drives a bone of our arms) on
  the FirstPerson layer under a stacked arms camera (own FOV; post-processing on it, the stack's last camera, and off on the
  world's, so it runs once: `QualityTiers.ApplyPost`; set back `eyeBack`
  except when aiming; while holding a man, the world's FOV, eye and depth); `PlayerBody` is legs, kick and shadow only (upper body shadow-only). Sizes are judged in a fight, not the rest pose: his stance dips 16 cm, so the player's eye (`playerHeight` 1.63 = 1.48 over the feet) is level with a fighting Grunt's, VerifyCombat measures it, and no man-sized archetype is under scale 1 (his note 2026-11-04: "very tall", "teenage"). Looking down: drawn to the belly only (the chest from above is a black hole of vest panels, shoulders fill the view), stood `lookDownBack` behind the eye and `lookDownAside` left, square legs when still (`StandLegs` layer); judge at 80 degrees. `legPace` follows the body's scale: re-measure with VerifyEyeCam. Mixamo
  clips never drive the first-person arms. Values in `PlayerBodySettings`. The camera holds for a strike but
  the head goes with the body (`EyeCameraSettings.blowMotion`, his note 2026-11-04); a landed blow shakes it, through `AddShake` (Camera Shake setting). The arms camera renders its own shadows (gun
  self-shadowing); the world's shade reaches the gun only through `FirstPersonShade`. Muzzle light: `FPSMuzzleFlashLight` (player's casts
  shadows, High tier only). See it in a real
  arena: `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitPlayerShots.Batch` (Build/PlayerShots).
- Reload is animated by the `FirstPersonClips` reload track (`Weapon.ReloadPose` only without them) with
  three `WeaponData` clips on its beats (`Weapon.MagOutBeat`/`MagInBeat`/`BoltBeat`, from the pack's rifle rig); keep them in step.
- The view's own motion is `EyeCamera` (`EyeCameraSettings`): on the camera under the motor's holder, never the
  holder. Steps count off the legs' clips (`PlayerBody.StrideCycles`), so the footsteps, bob and arms are the feet seen.
  Check with `FPSKitBatch.VerifyEyeCam` (bob by gait, 30/60/144 fps, hands on the gun, foot slip).
- Captured animation (`Docs/DESIGN_NOTES.md` "Captured animation"): Ishaan's phone videos (~/MocapVideos, never in git)
  -> `Tools/mocap/mocap.sh process who_move_NN` (MediaPipe in Tools/mocap/.venv, heat-guarded) -> Humanoid clip, first-person
  track (`CapturedFirstPerson`) and settings asset in `Assets/Animations/Captured/<Who>/<Move>/`. Tune in the settings asset and
  re-run; never edit the .anim. A captured move goes into the game only after he approves its preview. Licences:
  `Docs/MOCAP_LICENSES.md` (no SMPL-based or non-commercial tools). Pipeline check: `Tools/mocap/mocap.sh test`.
