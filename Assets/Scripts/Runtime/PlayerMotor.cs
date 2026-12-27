using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// First-person movement and mouse look on a CharacterController.
/// All keys come from a ControlSettings asset, so nothing here is hard-coded.
///
/// Look uses the same maths as Valorant/CS: degrees turned equals mouse counts
/// times sensitivity times 0.022, read raw with no smoothing or acceleration.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    /// <summary>The Valorant/CS constant: degrees of turn per mouse count at sensitivity 1.</summary>
    public const float DegreesPerCount = 0.022f;

    [Header("Wiring")]
    public Transform cameraHolder;

    [Tooltip("Every key binding. Leave empty to use the built-in defaults: " +
             "arrows move, Space fires, double-tap Space sprints, left click jumps.")]
    public ControlSettings controls;

    [Header("Look")]
    [Tooltip("Same scale as Valorant and CS2, but most players coming from CoD or " +
             "casual shooters want 3-6 here. Raise it until a comfortable swipe " +
             "turns you a full 180.")]
    public float sensitivity = 4f;

    [Tooltip("Look sensitivity while aiming. 1 = unchanged. CoD sits around 0.75.")]
    [Range(0.1f, 1f)] public float adsSensitivityMultiplier = 0.8f;

    [Tooltip("Read the mouse straight from the Input System. The legacy Mouse X/Y axes are " +
             "smoothed and scaled by the Input Manager, which is what makes look feel sluggish. " +
             "Only turn this off if the Input System package is removed.")]
    public bool rawMouseInput = true;

    [Tooltip("Only used when rawMouseInput is off. Converts the legacy axis back into mouse counts.")]
    public float legacyAxisScale = 10f;

    [Tooltip("Degrees of turn per pixel of thumb drag on a touch screen. " +
             "0.2 is a comfortable default; mobile shooters run 0.15 to 0.3.")]
    public float touchSensitivity = 0.2f;

    [Tooltip("Optional. Helps a thumb hold a target on touch devices, and does nothing " +
             "at all for a player on a mouse. Leave empty to turn it off outright.")]
    public TouchAimAssist aimAssist;

    public float pitchClamp = 89f;
    public bool invertY;
    public bool lockCursor = true;

    [Tooltip("Look, walk, run, crouch and jump only: no gun, wounds, noise or whole body are added on waking (the Kesar scene until weapons come).")]
    public bool walkOnly;

    /// <summary>Keeps walking forward with no key held (tap-to-latch, for a touchpad: a held key stops the pointer).</summary>
    [System.NonSerialized] public bool AutoForward;
    /// <summary>Sprint as if the key were held (Kesar's visual checks of the player's body, PT-1b; never set in play).</summary>
    [System.NonSerialized] public bool AutoSprint;

    [Header("Gamepad Look")]
    [Tooltip("Degrees per second the right stick turns you at full push, before the " +
             "player's sensitivity. About half a turn a second is where console shooters " +
             "sit: fast enough to turn round, slow enough to hold a target.")]
    public float padYawSpeed = 200f;
    public float padPitchSpeed = 130f;

    [Tooltip("Stick look while aiming down sights, as a fraction of the hip-fire speed.")]
    [Range(0.1f, 1f)] public float padAdsMultiplier = 0.55f;

    [Header("Gyro")]
    [Tooltip("Degrees of view per degree the device turns, at the player's sensitivity of 1.")]
    public float gyroScale = 1f;

    [Header("Keyboard Look")]
    [Tooltip("Degrees per second the look keys turn you. Bind them in Control Settings; " +
             "by default the arrows move instead of looking, so this is unused.")]
    public float keyboardYawSpeed = 260f;
    public float keyboardPitchSpeed = 180f;

    [Header("Speeds")]
    /// <summary>
    /// Multiplier on whatever speed the player would otherwise be moving at. Set by
    /// ConsumableBelt while an energy drink is running and put back to 1 when it ends.
    ///
    /// A plain float rather than a stack of modifiers: one thing boosts speed, and a
    /// modifier system for one caller is a system with nothing to be right about. It is
    /// also why ConsumableBelt assigns rather than multiplies -- two drinks reset the
    /// clock instead of compounding into a player nothing can catch.
    /// </summary>
    [System.NonSerialized] public float SpeedMultiplier = 1f;

    /// <summary>
    /// The body's own slowing: set by <see cref="PlayerCondition"/> as the player is badly
    /// hurt. Separate from <see cref="SpeedMultiplier"/>, which a drink assigns outright.
    /// </summary>
    [System.NonSerialized] public float ConditionMultiplier = 1f;

    /// <summary>A hurt foot's limp (<see cref="PlayerLimbs"/>): swollen 0.92, broken 0.75.</summary>
    [System.NonSerialized] public float InjuryMultiplier = 1f;

    /// <summary>No sprinting on a broken foot (<see cref="PlayerLimbs"/>).</summary>
    [System.NonSerialized] public bool SprintBlocked;

    /// <summary>The speeds actually in use (MovementSettings), not the ones the scene was built with.</summary>
    public float JogSpeedNow => MovementSettings.Active.jogSpeed;
    public float SprintSpeedNow => MovementSettings.Active.sprintSpeed;

    /// <summary>Breath for sprinting, 0 (blown) to 1 (full). See <see cref="MovementSettings"/>.</summary>
    public float Stamina01 { get; private set; } = 1f;

    /// <summary>
    /// Firing or aiming with the sprint held: a fast jog with the gun up instead of a sprint.
    /// <see cref="IsSprinting"/> is false meanwhile, so the gun is never fired from the carry.
    /// </summary>
    public bool IsCombatJogging { get; private set; }

    public float walkSpeed = 5.6f;
    public float sprintSpeed = 8.2f;
    public float crouchSpeed = 2.8f;

    [Tooltip("Not read: MovementSettings.acceleration and sprintAcceleration are what the motor uses. Kept so saved scenes still load.")]
    public float groundAcceleration = 55f;

    [Tooltip("Air control. Well below ground acceleration on purpose: being able to " +
             "change direction freely mid-jump is what makes a shooter feel floaty.")]
    public float airAcceleration = 16f;

    [Tooltip("Not read: MovementSettings.stopping is the braking the motor uses. Kept so saved scenes still load.")]
    public float friction = 50f;

    [Header("Jump and Gravity")]
    [Tooltip("Apex height in metres. Real shooters sit near 0.9; this is deliberately " +
             "higher so you can clear crates and cover.")]
    public float jumpHeight = 1.5f;

    [Tooltip("Stronger than real gravity (-9.81) on purpose -- it makes the arc snappy " +
             "instead of floaty. Raising jumpHeight without this feels like the moon.")]
    public float gravity = -24f;

    [Tooltip("2 gives a double jump, which is how you reach the raised platforms without ramps.")]
    [Min(1)] public int maxJumps = 2;

    public float coyoteTime = 0.12f;
    public float jumpBuffer = 0.12f;

    [Tooltip("Metres the player is pulled back down to the ground when they were standing on it a " +
             "frame ago and have just lifted off without jumping. Going downhill, the ground falls " +
             "away faster than gravity's small bias can follow, so each frame left the floor and " +
             "landed again -- a jerk, a flickering head bob and phantom landings. 0 turns it off.")]
    [Min(0f)] public float groundSnapDistance = 0.6f;

    [Header("Crouch")]
    public float standHeight = 1.8f;
    public float crouchHeight = 1.15f;
    public float crouchLerpSpeed = 11f;
    public float eyeOffsetFromTop = 0.15f;

    [Tooltip("Impact speed below which a touchdown is ignored. isGrounded flickers off " +
             "for a frame on slopes and floor seams, and without a floor here every seam " +
             "would fire a landing thump and reset the footstep rhythm.")]
    public float landImpactThreshold = 4.5f;

    [Header("Camera Shake")]
    [Tooltip("Degrees of shake at full strength. Weapon fire and damage both feed this.")]
    public float shakeMagnitude = 1.6f;

    [Tooltip("How fast a shake impulse dies away. Higher is snappier.")]
    public float shakeDecay = 4.5f;

    public float shakeFrequency = 22f;

    [Header("Fall Damage")]
    [Tooltip("Off by default. The arena has double jumps and low platforms, so falls are " +
             "normally the player's own business -- turn this on for a level with real drops.")]
    public bool fallDamage;

    [Tooltip("Impact speed you can take for free, in metres per second.")]
    public float safeFallSpeed = 16f;

    [Tooltip("Damage per metre-per-second above the safe speed.")]
    public float fallDamagePerSpeed = 4f;

    [Header("Footsteps (optional)")]
    public AudioSource footstepSource;
    public AudioClip[] footstepClips;
    public AudioClip landClip;
    [Tooltip("Not read: steps are counted off the legs' clips (PlayerBody.StrideCycles) or MovementSettings.stepLength.")]
    public float stepDistance = 2.4f;
    [Range(0f, 1f)] public float footstepVolume = 0.5f;

    /// <summary>
    /// Global input gate. The GameDirector switches this off on pause and game over
    /// and back on when a scene loads, so movement and firing both stop at once.
    /// </summary>
    public static bool InputEnabled = true;

    /// <summary>
    /// This project runs with Enter Play Mode Options on and domain reload disabled,
    /// so a static keeps whatever the last play session left in it. Any run that ended
    /// paused or on the game over screen leaves this gate false, and without this hook
    /// the next run starts with a player who cannot move, look or shoot -- the game
    /// looks broken while every build check still passes.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState() => InputEnabled = true;

    // ---- state read by the weapon, sway and HUD --------------------------
    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsGrounded { get; private set; }

    /// <summary>World-space velocity, vertical included. For the body's legs.</summary>
    public Vector3 Velocity => _velocity;

    /// <summary>0 when still, 1 at full sprint speed. Drives weapon spread and bob.</summary>
    public float PlanarSpeed01 { get; private set; }

    /// <summary>Steps taken, counted by distance walked: the whole part is the step, the fraction how far into it (a footfall at each whole number).</summary>
    public float StepPhase => _stepPhase;

    /// <summary>Multiplier on look sensitivity. Weapon drives this down while aiming.</summary>
    public float LookSensitivityMultiplier { get; set; } = 1f;

    /// <summary>
    /// While true the look is still measured and published through
    /// <see cref="LookDeltaDegrees"/>, but it is not applied to the view.
    ///
    /// This is how the mouse gets lent to something else without that thing having to
    /// read the mouse itself. <see cref="BombThrower"/> takes it while a bomb is being
    /// aimed so the same mouse motion drives a screen cursor instead of the head, and
    /// hands it back on release. Measuring and publishing regardless is the point: the
    /// borrower gets the motion in the same degrees the view would have turned, so the
    /// cursor moves exactly as far as the aim would have, and one sensitivity setting
    /// still governs both.
    ///
    /// Recoil, shake and the pitch clamp are untouched, so a player shot while placing
    /// a bomb still gets kicked.
    /// </summary>
    public bool LookCaptured { get; set; }

    /// <summary>Degrees the view turned this frame (x = yaw, y = pitch). Drives weapon sway.</summary>
    public Vector2 LookDeltaDegrees { get; private set; }

    /// <summary>Impact speed in metres per second. Useful for landing audio and effects.</summary>
    public event Action<float> Landed;

    CharacterController _cc;
    Health _health;
    Vector3 _velocity;                    // world space, includes vertical
    float _yaw, _pitch;
    float _recoilPitch, _recoilYaw;
    float _recoilRecovery = 9f;
    float _shake, _shakeSeed;
    float _lastGroundedTime, _lastJumpPressedTime;
    int _jumpsUsed;
    float _lastSprintTapTime = -99f;
    bool _sprintLatched;
    bool _padSprint;
    bool _padCrouch;
    float _nextCursorAttempt;
    float _stepPhase, _lastCycles;
    PlayerBody _body;
    bool _blown;
    Weapon _weapon;
    bool _wasGrounded = true;
    int _ceilingMask;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _health = GetComponent<Health>();

        // The controller's own height is the source of truth; the inspector value is
        // only a fallback for a rig assembled without one.
        // Sized by the settings, so no arena needs rebuilding for it.
        if (PlayerBodySettings.Active != null && PlayerBodySettings.Active.playerHeight > 0f)
        {
            _cc.height = PlayerBodySettings.Active.playerHeight;
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
        }
        standHeight = _cc.height;
        _yaw = transform.eulerAngles.y;

        // Never let the stand-up check hit the player's own capsule.
        _ceilingMask = ~(1 << gameObject.layer);
        _shakeSeed = UnityEngine.Random.Range(0f, 100f);

        if (cameraHolder == null && Camera.main != null)
            cameraHolder = Camera.main.transform.parent;

        if (footstepSource == null) footstepSource = GetComponent<AudioSource>();
        _weapon = GetComponentInChildren<Weapon>();

        // The player's state told without a health bar, and their own noise for the
        // enemies to hear. Added here so every arena already built has them.
        if (GetComponent<EyeCamera>() == null) gameObject.AddComponent<EyeCamera>();
        if (!walkOnly)
        {
            if (GetComponent<PlayerCondition>() == null) gameObject.AddComponent<PlayerCondition>();
            if (GetComponent<GunPickup>() == null) gameObject.AddComponent<GunPickup>();
            if (GetComponent<PlayerNoise>() == null) gameObject.AddComponent<PlayerNoise>();
            // The player as a whole body under the camera, when the settings name one.
            if (PlayerBody.Wanted && GetComponent<PlayerBody>() == null) gameObject.AddComponent<PlayerBody>();
        }
        if (controls == null) controls = ControlSettings.CreateDefault();
        // The player's own keys first, so the actions are bound to them and not to the asset's.
        KeyBindings.Apply(controls);
        GameInput.Bind(controls);
    }

    void Start()
    {
        // One NaN or infinite pixel out of a shader (the lava graph can produce them) is spread by Bloom into a
        // cream blob over half the screen, with a black streak where the NaN landed. Scrubbed at the camera,
        // for every arena and every already-built scene.
        var camera = GetComponentInChildren<Camera>();
        if (camera != null)
        {
            var cameraData = camera.GetUniversalAdditionalCameraData();
            if (cameraData != null) cameraData.stopNaN = true;
        }

        if (lockCursor) SetCursorLocked(true);
    }

    void Update()
    {
        if (!InputEnabled)
        {
            IsSprinting = false;
            PlanarSpeed01 = 0f;
            return;
        }

        HandleCursor();
        HandleLook();
        HandleCrouch();
        HandleMove();
        if (_slideOff != Vector3.zero && _cc.enabled) { var slide = _slideOff; _slideOff = Vector3.zero; _cc.Move(slide); }
        HandleBobAndFootsteps();
    }

    int _enemyLayer = -2;
    float _enemyContactUntil = -1f;
    float _stepOffset = -1f;

    /// <summary>
    /// Never standing on a standing enemy: the controller climbs anything under its step height,
    /// and an enemy's leg and arm hitboxes are under it, so walking into one put the player on its
    /// shoulders (and a punch then met nothing). Two parts. While the player is touching one the
    /// controller takes no steps at all (<see cref="HandleMove"/>), so walking into a body reeling
    /// from a blow is blocked by it rather than carried up it (measured: 0.42 m of climb walking
    /// into a punched enemy, then a push off it). And on top of one anyway (one thrown onto the
    /// player) the player slides off along the contact's own slope -- away from the part touched,
    /// not from the body's middle, which after a shove can be behind the player and slid it forward.
    /// A body on the ground, alive or dead, is stepped over like anything else that low: corpses
    /// stay where they fell and must never turn into walls.
    /// </summary>
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (_enemyLayer == -2) _enemyLayer = LayerMask.NameToLayer("Enemy");
        if (_enemyLayer < 0 || hit.collider == null || hit.collider.gameObject.layer != _enemyLayer) return;
        if (!StandingEnemy(hit.collider)) return;
        _enemyContactUntil = Time.time + 0.25f;
        if (hit.normal.y < 0.5f) return;   // against its side, not on top of it

        Vector3 off = new Vector3(hit.normal.x, 0f, hit.normal.z);
        if (off.sqrMagnitude < 0.01f)
        {
            // Square on top: off the side away from its middle.
            var body = hit.collider.attachedRigidbody != null ? hit.collider.transform.root : hit.collider.transform;
            off = transform.position - body.position;
            off.y = 0f;
        }
        if (off.sqrMagnitude < 1e-4f) off = -transform.forward;
        // Applied after this frame's move (a Move from inside the controller's own callback recurses).
        _slideOff = off.normalized * (3f * Time.deltaTime) + Vector3.down * (2f * Time.deltaTime);
    }

    Vector3 _slideOff;

    /// <summary>A living enemy on its feet, as opposed to a corpse or a body on the ground.</summary>
    static bool StandingEnemy(Collider c)
    {
        var health = c.GetComponentInParent<Health>();
        if (health == null || health.IsDead) return false;
        var body = c.GetComponentInParent<EnemyBody>();
        return body == null || !body.IsDown;
    }

    // ======================================================================
    /// <summary>
    /// Puts the pointer lock back when it has been lost, because without it
    /// <see cref="HandleLook"/> reads no mouse at all.
    ///
    /// The lock gets dropped constantly and mostly not by the game: Escape releases it
    /// in every browser, the editor drops it the moment the Game view loses focus, and
    /// alt-tabbing drops it anywhere. What the player sees is that the keyboard still
    /// works and the mouse has died -- they can walk, they can hold the bomb key and
    /// watch the ring sit there, and turning does nothing. Nothing is logged, because
    /// nothing went wrong.
    ///
    /// This used to re-lock on a left click and nothing else, which is a poor recovery
    /// for two reasons. It is undiscoverable -- there is no reason a player would guess
    /// that clicking fixes the mouse -- and while a bomb is being aimed the left button
    /// is the one input suppressed by <see cref="Weapon"/>, so a player who did try it
    /// got no shot, no feedback, and no idea the click had done anything at all.
    ///
    /// Any key that means "I am playing" now does it, held rather than pressed, so it
    /// is back before the player has finished noticing. Escape is deliberately not on
    /// the list and neither is "any key": Escape is the pause key, and re-locking the
    /// pointer on the frame the pause menu opens would take the cursor away from the
    /// menu it just opened. That is also why this runs below the InputEnabled gate in
    /// Update -- a paused game does not reach here at all.
    /// </summary>
    void HandleCursor()
    {
        if (!lockCursor || MobileInput.Active) return;
        if (Cursor.lockState == CursorLockMode.Locked) return;
        if (!WantsToPlay()) return;

        // Rate limited because WebGL only grants a pointer lock off a real user
        // gesture: a refused request retried every frame is a console full of warnings
        // for a lock the browser was never going to give us this frame anyway.
        if (Time.unscaledTime < _nextCursorAttempt) return;

        _nextCursorAttempt = Time.unscaledTime + 0.25f;
        SetCursorLocked(true);
    }

    /// <summary>
    /// True while the player is touching anything the game is played with. Held, not
    /// pressed, so a key already down when the lock was lost still counts.
    /// </summary>
    bool WantsToPlay()
    {
        if (GameInput.KeyPressed(KeyCode.Mouse0) || GameInput.KeyPressed(KeyCode.Mouse1)) return true;
        if (controls == null) return false;

        return controls.MoveForwardHeld || controls.MoveBackHeld ||
               controls.MoveLeftHeld || controls.MoveRightHeld || controls.CrouchHeld ||
               ControlSettings.Held(controls.fire) ||
               ControlSettings.Held(controls.aim) ||
               ControlSettings.Held(controls.jump) ||
               ControlSettings.Held(controls.reload) ||
               ControlSettings.Held(controls.sprintKey) ||
               ControlSettings.Held(controls.bomb) ||
               ControlSettings.Held(controls.useItem) ||
               ControlSettings.Held(controls.interact);
    }

    /// <summary>The inspector's invert and the player's setting, either of which flips it.</summary>
    bool InvertY => invertY ^ GameSettings.InvertY;

    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // ======================================================================
    void HandleLook()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 counts = ReadMouseCounts();
            float scale = sensitivity * GameSettings.MouseSensitivity * DegreesPerCount * LookSensitivityMultiplier;

            LookDeltaDegrees = counts * scale;

            if (!LookCaptured)
            {
                _yaw += LookDeltaDegrees.x;
                _pitch -= LookDeltaDegrees.y * (InvertY ? -1f : 1f);
                _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);
            }
        }
        else
        {
            LookDeltaDegrees = Vector2.zero;
        }

        // Thumb drag from the on-screen look area, in the same degree units.
        if (MobileInput.Active)
        {
            Vector2 touch = MobileInput.ConsumeLook() * touchSensitivity * GameSettings.TouchSensitivity * LookSensitivityMultiplier;
            touch += ReadGyroDegrees();

            // Aim assist adjusts the thumb's degrees before they are applied, so there
            // is still exactly one thing in the project that turns the view. It is
            // skipped while the bomb has the look: those degrees are moving a reticle
            // across the screen, not the head, and pulling them toward an enemy would
            // drag the landing point somewhere the player did not put it.
            if (aimAssist != null && !LookCaptured && GameSettings.AimAssist && GameInput.Scheme != InputScheme.Gamepad)
                touch = aimAssist.Adjust(touch, MobileInput.Fire, Time.deltaTime, GameSettings.AimAssistStrength);

            if (touch.sqrMagnitude > 0f)
            {
                if (!LookCaptured)
                {
                    _yaw += touch.x;
                    _pitch -= touch.y * (InvertY ? -1f : 1f);
                    _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);
                }

                LookDeltaDegrees += touch;
            }
        }

        // Right stick. Degrees per second rather than per count, because a stick held
        // still at half push is a request to keep turning, not a single movement.
        Vector2 stick = GameInput.PadLook;
        bool padLive = GameInput.Scheme == InputScheme.Gamepad;
        if (stick.sqrMagnitude > 0f || (padLive && GameInput.PadHeld(GameAction.Fire)))
        {
            float ads = GameInput.PadHeld(GameAction.Aim) ? padAdsMultiplier : 1f;
            Vector2 pad = new Vector2(stick.x * padYawSpeed, stick.y * padPitchSpeed)
                          * GameSettings.GamepadSensitivity * ads * LookSensitivityMultiplier * Time.deltaTime;

            // Same assist the thumb gets, and for the same reason: a stick resolves a
            // target about as coarsely as a thumb does. Slowdown near a target, and a weak
            // pull only while the player is already turning or firing.
            if (aimAssist != null && !LookCaptured && GameSettings.AimAssist)
                pad = aimAssist.Adjust(pad, GameInput.PadHeld(GameAction.Fire), Time.deltaTime, GameSettings.AimAssistStrength);

            if (pad.sqrMagnitude > 0f)
            {
                if (!LookCaptured)
                {
                    _yaw += pad.x;
                    _pitch -= pad.y * (InvertY ? -1f : 1f);
                    _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);
                }
                LookDeltaDegrees += pad;
            }
        }

        // Optional keyboard look. Unbound by default, since the arrows move.
        float keyYaw = 0f;
        float keyPitch = 0f;

        if (ControlSettings.Held(controls.lookLeft)) keyYaw -= 1f;
        if (ControlSettings.Held(controls.lookRight)) keyYaw += 1f;
        if (ControlSettings.Held(controls.lookUp)) keyPitch -= 1f;
        if (ControlSettings.Held(controls.lookDown)) keyPitch += 1f;

        if (keyYaw != 0f || keyPitch != 0f)
        {
            Vector2 keyDelta = new Vector2(keyYaw * keyboardYawSpeed,
                                           -keyPitch * keyboardPitchSpeed) * Time.deltaTime;

            _yaw += keyDelta.x;
            _pitch -= keyDelta.y;
            _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);

            LookDeltaDegrees += keyDelta;
        }

        // Recoil decays toward zero so the view settles between bursts.
        float decay = 1f - Mathf.Exp(-_recoilRecovery * Time.deltaTime);   // the same settling at any frame rate
        _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, decay);
        _recoilYaw = Mathf.Lerp(_recoilYaw, 0f, decay);

        _shake = Mathf.MoveTowards(_shake, 0f, shakeDecay * Time.deltaTime);

        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

        if (cameraHolder == null) return;

        Vector3 shake = CurrentShake();
        cameraHolder.localRotation = Quaternion.Euler(
            _pitch - _recoilPitch + shake.x,
            _recoilYaw + shake.y,
            shake.z);
    }

    /// <summary>
    /// In a car's seat (DrivableCar): the look is read the same way as on foot, so the same sensitivity and the same three ways of turning, and the car turns the head by it. Also the
    /// recoil and shake: (pitch, yaw, roll) degrees on top. What this writes to the body and the holder is left to be overwritten when he gets out: the camera is not under them.
    /// </summary>
    public Vector2 SeatLook(out Vector3 kick)
    {
        HandleCursor();
        HandleLook();
        Vector3 shake = CurrentShake();
        kick = new Vector3(-_recoilPitch + shake.x, _recoilYaw + shake.y, shake.z);
        return LookDeltaDegrees;
    }

    /// <summary>Whether looking up and down is reversed (the seat turns the head itself).</summary>
    public bool InvertLook => InvertY;

    /// <summary>
    /// Puts the player somewhere else at once, facing <paramref name="yaw"/>, with no speed carried over: the open
    /// world's respawn and its saved position. The controller is switched off for the move, or it sweeps the body
    /// along the line between and stops it at the first wall.
    /// </summary>
    public void Teleport(Vector3 position, float yaw)
    {
        if (_cc == null) _cc = GetComponent<CharacterController>();
        if (_cc != null) _cc.enabled = false;
        transform.position = position;
        _velocity = Vector3.zero;
        FaceAfterSeat(yaw);
        if (_cc != null) _cc.enabled = true;
    }

    /// <summary>A jump as if the key were pressed now (the visual checks of the player's body, PT-1b; never in play).</summary>
    public void QueueJump() { _lastJumpPressedTime = Time.time; }

    /// <summary>The view's pitch in degrees, down positive (the visual checks of the player's body, PT-1b).</summary>
    public void SetPitch(float degrees) { _pitch = Mathf.Clamp(degrees, -pitchClamp, pitchClamp); }

    /// <summary>Out of a car: the view faces the way the car does.</summary>
    public void FaceAfterSeat(float yaw)
    {
        _yaw = yaw;
        _pitch = 0f;
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        if (cameraHolder != null) cameraHolder.localRotation = Quaternion.identity;
    }

    /// <summary>
    /// Perlin rather than Random: consecutive frames stay correlated, so the view
    /// swims instead of buzzing. White-noise shake reads as a broken camera.
    /// </summary>
    Vector3 CurrentShake()
    {
        if (_shake <= 0.0001f) return Vector3.zero;

        float t = Time.time * shakeFrequency + _shakeSeed;
        float amount = _shake * _shake * shakeMagnitude;   // squared: dies away fast

        return new Vector3(
            (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * amount,
            (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * amount,
            (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * amount * 0.6f);
    }

    /// <summary>
    /// Raw mouse counts since the last frame -- no smoothing, no acceleration, no
    /// Input Manager scaling. This 1:1 response is what separates a shooter that
    /// feels tight from one that feels like dragging the view through syrup.
    ///
    /// The Input System's delta is preferred and the legacy axis is the fallback, but
    /// the fallback is reached on an *empty reading* rather than only on a missing
    /// package. That is not belt and braces, it is the fix for a real and completely
    /// silent failure: on some platforms -- Linux/X11 most reliably --
    /// <c>Mouse.current.delta</c> reports zero for every frame the cursor is locked,
    /// while <c>Mouse.current</c> itself is present and every other control on it
    /// works. Written as an unconditional return, that is a game whose mouse look
    /// simply does not exist, with a live mouse device, a locked cursor, a running
    /// game at sixty frames a second and nothing logged anywhere. It was measured
    /// here: 296 consecutive frames of <see cref="LookDeltaDegrees"/> at exactly zero
    /// with the cursor locked and the window focused.
    ///
    /// Consulting the legacy axis when the delta is empty cannot double-count. The two
    /// are read in the same frame and report the same motion, and the preferred one
    /// wins whenever it has anything at all to say -- the fallback is only reached on
    /// a frame the Input System says the mouse did not move. It is
    /// <c>GetAxisRaw</c> rather than <c>GetAxis</c> for the same reason: the smoothed
    /// axis keeps reporting movement after the mouse has stopped, which would turn the
    /// view on frames that really were still.
    /// </summary>
    Vector2 ReadMouseCounts()
    {
#if ENABLE_INPUT_SYSTEM
        if (rawMouseInput && Mouse.current != null)
        {
            Vector2 raw = Mouse.current.delta.ReadValue();
            if (raw.sqrMagnitude > 0f) return raw;
        }
#endif
        return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * legacyAxisScale;
    }

    /// <summary>
    /// Degrees the device itself turned this frame, when the player has gyro aiming on.
    ///
    /// Additive to the thumb, not instead of it: gyro is fine correction and the thumb is
    /// the big turn, which is how every shooter that offers it uses it. The gyroscope is
    /// enabled on first use and switched off again when the setting is, since a running
    /// sensor costs battery for nothing. Landscape only -- the game locks to it -- and the
    /// axes swap sign between the two landscape orientations.
    /// </summary>
    Vector2 ReadGyroDegrees()
    {
        var gyro = UnityEngine.InputSystem.Gyroscope.current;
        if (gyro == null) return Vector2.zero;
        if (!GameSettings.Gyro)
        {
            if (gyro.enabled) InputSystem.DisableDevice(gyro);
            return Vector2.zero;
        }
        if (!gyro.enabled)
        {
            InputSystem.EnableDevice(gyro);
            return Vector2.zero;
        }
        Vector3 w = gyro.angularVelocity.ReadValue() * Mathf.Rad2Deg * Time.deltaTime;
        float flip = Screen.orientation == ScreenOrientation.LandscapeRight ? -1f : 1f;
        return new Vector2(-w.x, w.y) * flip * gyroScale * GameSettings.GyroSensitivity;
    }

    /// <summary>
    /// Turns the view by an explicit amount, in the same degrees the look uses.
    ///
    /// For a borrower that has taken the look through <see cref="LookCaptured"/> and
    /// needs to give some of it back -- the bomb cursor pushing at the edge of the
    /// screen, which has to turn the head or the player could only ever place a bomb
    /// inside the frustum they started the throw in. Applied through the same clamp as
    /// the mouse, so the pitch cannot be pushed past vertical.
    /// </summary>
    public void TurnBy(Vector2 degrees)
    {
        _yaw += degrees.x;
        _pitch -= degrees.y * (InvertY ? -1f : 1f);
        _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);
    }

    /// <summary>
    /// Turns the view a share of the way onto a point: a strike's pull onto its target.
    /// Straight onto the angles, so it is the same whichever way the look is inverted.
    /// </summary>
    public void TurnTowards(Vector3 worldPoint, float share)
    {
        Vector3 from = cameraHolder != null ? cameraHolder.position : transform.position + Vector3.up * 1.6f;
        Vector3 to = worldPoint - from;
        if (to.sqrMagnitude < 0.0001f || share <= 0f) return;

        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        share = Mathf.Clamp01(share);
        _yaw += Mathf.DeltaAngle(_yaw, yaw) * share;
        _pitch += Mathf.DeltaAngle(_pitch, pitch) * share;
        _pitch = Mathf.Clamp(_pitch, -pitchClamp, pitchClamp);
    }

    /// <summary>Called by Weapon on every shot. Vertical is degrees up, horizontal is plus/minus yaw.</summary>
    public void AddRecoil(float vertical, float horizontal, float recovery = 9f)
    {
        _recoilPitch += vertical;
        _recoilYaw += UnityEngine.Random.Range(-horizontal, horizontal);
        _recoilRecovery = Mathf.Max(0.1f, recovery);
    }

    /// <summary>
    /// Adds a camera shake impulse, 0 to 1. Impulses take the strongest rather than
    /// summing, so a burst of fire cannot stack into an unplayable screen.
    /// </summary>
    Vector3 _shove;

    /// <summary>
    /// Thrown by something that hit him (a car on the road): carried along the ground at <paramref name="velocity"/>, which dies away
    /// in about a second, and lifted by its upward part. His own keys still work underneath it. A car going through him as if he
    /// were not there was the bug this answers (VehicleStrike).
    /// </summary>
    public void Shove(Vector3 velocity)
    {
        _shove = new Vector3(velocity.x, 0f, velocity.z);
        if (velocity.y > 0f) _velocity.y = Mathf.Max(_velocity.y, velocity.y);
        AddShake(Mathf.Clamp01(velocity.magnitude / 10f));
    }

    public void AddShake(float amount) => _shake = Mathf.Clamp01(Mathf.Max(_shake, amount * GameSettings.CameraShake));

    /// <summary>
    /// Whether the sprint key itself is down *and* is allowed to carry the player
    /// forward on its own.
    ///
    /// A player who presses sprint with no direction key down means "run", not "stand
    /// here at the ready": a key that changes a speed you do not currently have is a
    /// key that does nothing, and the only thing they can tell from the outside is that
    /// sprint works with the movement keys and not without them. So the key supplies
    /// the direction when nothing else does.
    ///
    /// It asks for the key to be *held* rather than for <see cref="IsSprinting"/>,
    /// which is why a double-tap-latched sprint (the ArrowsAndSpace preset, where the
    /// sprint key is also the fire key) does not turn into a permanent auto-run the
    /// player never asked for and cannot see how to stop.
    /// </summary>
    bool SprintDrivesForward =>
        controls != null && controls.sprintDrivesForward &&
        (MobileInput.Sprint || ControlSettings.Held(controls.sprintKey));

    /// <summary>
    /// Whether the player is sprinting this frame.
    ///
    /// Two things this deliberately does *not* require, both of which it used to:
    ///
    /// - **Moving forward.** The test was `moveInput.y > 0.1f`, so the sprint key did
    ///   nothing at all while strafing or backing up. Nothing about running is
    ///   forward-only, and a key that works on one of the four movement directions
    ///   reads as a key that intermittently fails.
    /// - **Moving at all**, unless <see cref="ControlSettings.sprintNeedsMovement"/>
    ///   asks for it. Holding the key while standing still now counts, so the first
    ///   step out of cover is already at full speed. Standing still at a sprint costs
    ///   nothing -- there is no speed to apply and <see cref="PlanarSpeed01"/> stays at
    ///   zero, so weapon spread and bob are untouched -- and it is the difference
    ///   between a control that answers when you press it and one that seems dead
    ///   until you happen to also be moving.
    ///
    /// And one thing it now supplies rather than requires: with
    /// <see cref="ControlSettings.sprintDrivesForward"/> on, the key held with no
    /// direction key down *is* the direction -- see <see cref="SprintDrivesForward"/>.
    /// So "moving" here is true whenever that key is down, because the key is about to
    /// produce the movement itself; without that the double-tap scheme drops its latch
    /// on the same frame it takes it.
    ///
    /// The double-tap scheme exists so the sprint key can double as the fire key; the
    /// first tap still fires, which is unavoidable when one key carries both jobs.
    /// </summary>
    bool EvaluateSprint(Vector2 moveInput)
    {
        bool moving = moveInput.sqrMagnitude > 0.01f || SprintDrivesForward;
        bool allowed = moving || !controls.sprintNeedsMovement;

        if (MobileInput.Sprint || AutoSprint) return allowed;

        // Left stick click latches a sprint until the stick comes back to centre, which
        // is what every pad shooter does. Holding a stick down while steering with it is
        // not a thing thumbs can do for long.
        if (GameInput.PadPressed(GameAction.Sprint)) _padSprint = !_padSprint;
        if (_padSprint && (moveInput.sqrMagnitude < 0.04f || IsCrouching)) _padSprint = false;
        if (_padSprint) return allowed;

        if (!controls.sprintByDoubleTap)
            return ControlSettings.Held(controls.sprintKey) && allowed;

        if (ControlSettings.Pressed(controls.sprintKey))
        {
            if (Time.time - _lastSprintTapTime <= controls.doubleTapWindow) _sprintLatched = true;
            _lastSprintTapTime = Time.time;
        }

        // A latched sprint does have to end on its own, or it silently survives until
        // the next double tap. Movement in any direction keeps it, so a sprint does not
        // drop the moment the player sidesteps something.
        if (controls.sprintEndsWhenNotAdvancing && !moving) _sprintLatched = false;
        if (IsCrouching) _sprintLatched = false;

        return _sprintLatched;
    }

    /// <summary>
    /// Movement reads its keys from ControlSettings rather than the Horizontal/Vertical axes,
    /// because Unity binds the arrow keys to those axes too -- and the arrows are
    /// needed for keyboard look.
    /// </summary>
    public Vector2 ReadMoveInput()
    {
        float x = 0f;
        float y = 0f;

        if (controls.MoveLeftHeld) x -= 1f;
        if (controls.MoveRightHeld) x += 1f;
        if (controls.MoveBackHeld) y -= 1f;
        if (controls.MoveForwardHeld) y += 1f;
        if (AutoForward && y == 0f) y = 1f;

        Vector2 keyboard = new Vector2(x, y);

        // The stick, where it is pushed further than the keys are -- which is always,
        // unless the keys are down, so neither can fight the other.
        Vector2 pad = GameInput.PadMove;
        if (pad.sqrMagnitude > keyboard.sqrMagnitude) keyboard = pad;

        if (!MobileInput.Active) return keyboard;

        // Joystick wins when it is being pushed, so the two never fight.
        return MobileInput.Move.sqrMagnitude > 0.001f ? MobileInput.Move : keyboard;
    }

    // ======================================================================
    void HandleCrouch()
    {
        // B toggles on a pad: holding a face button pins the thumb that should be aiming.
        if (GameInput.PadPressed(GameAction.Crouch)) _padCrouch = !_padCrouch;
        if (_padCrouch && IsSprinting) _padCrouch = false;
        bool wantsCrouch = controls.CrouchHeld || MobileInput.Crouch || _padCrouch;

        // Never stand up into a ceiling.
        if (!wantsCrouch && IsCrouching && BlockedAbove()) wantsCrouch = true;

        IsCrouching = wantsCrouch;
        float targetHeight = IsCrouching ? crouchHeight : standHeight;

        float h = Mathf.Lerp(_cc.height, targetHeight, crouchLerpSpeed * Time.deltaTime);
        if (Mathf.Abs(h - _cc.height) > 0.0005f)
        {
            _cc.height = h;
            _cc.center = new Vector3(0f, h * 0.5f, 0f);
        }
    }

    bool BlockedAbove()
    {
        Vector3 origin = transform.position + Vector3.up * (_cc.height - _cc.radius);
        float distance = Mathf.Max(0.05f, standHeight - _cc.height + 0.05f);

        return Physics.SphereCast(origin, _cc.radius * 0.95f, Vector3.up, out _, distance,
                                  _ceilingMask, QueryTriggerInteraction.Ignore);
    }

    // ======================================================================
    void HandleMove()
    {
        IsGrounded = _cc.isGrounded;
        if (IsGrounded)
        {
            _lastGroundedTime = Time.time;
            _jumpsUsed = 0;
        }

        if (ControlSettings.Pressed(controls.jump) || MobileInput.ConsumeJump() || GameInput.PadPressed(GameAction.Jump))
            _lastJumpPressedTime = Time.time;

        Vector2 input = ReadMoveInput();
        if (input.sqrMagnitude > 1f) input.Normalize();

        var move = MovementSettings.Active;
        bool wantsSprint = EvaluateSprint(input) && IsGrounded && !IsCrouching && !SprintBlocked;

        // Blown: the sprint is gone until enough breath is back to be worth having.
        if (Stamina01 <= 0.001f) _blown = true;
        if (_blown && Stamina01 >= move.sprintAgainAt) _blown = false;
        if (_blown) wantsSprint = false;

        // Run and gun: fire or aim held with the sprint, and the sprint becomes a jog with the
        // gun up. Not the fire key when it is also the sprint key (the double-tap scheme),
        // where holding it is how the sprint is held.
        bool fireIsSprint = controls.sprintKey == controls.fire;
        bool shooting = (!fireIsSprint && ControlSettings.Held(controls.fire)) || ControlSettings.Held(controls.aim)
                        || MobileInput.Fire || MobileInput.Aim
                        || GameInput.PadHeld(GameAction.Fire) || GameInput.PadHeld(GameAction.Aim);
        IsCombatJogging = wantsSprint && shooting;
        IsSprinting = wantsSprint && !shooting;

        // The sprint key on its own is a run. A direction key always wins -- this only
        // ever fills in for no direction at all -- so nothing a player steers with is
        // overridden, and the substitution happens after the sprint is decided so that
        // it cannot talk itself into a sprint the controls did not grant.
        if (IsSprinting && input.sqrMagnitude < 0.01f && SprintDrivesForward)
            input = new Vector2(0f, 1f);

        // Speeds from the movement asset, not the scene: the feel is tuned in one place.
        float targetSpeed = IsCrouching ? move.crouchSpeed
                          : IsSprinting ? move.sprintSpeed
                          : IsCombatJogging ? move.combatJogSpeed
                          : move.jogSpeed;

        // Forward is full speed; a sidestep and a backpedal are slower, the way a body
        // moves; and aiming down the sights is a careful walk.
        if (input.sqrMagnitude > 0.0001f && !IsSprinting)
        {
            Vector2 d = input.normalized;
            float side = Mathf.Abs(d.x);
            float facing = d.y >= 0f ? Mathf.Lerp(1f, move.strafe, side) : Mathf.Lerp(move.backpedal, move.strafe, side);
            targetSpeed *= facing;
        }
        if (_weapon != null && _weapon.IsAiming) targetSpeed *= move.aiming;

        targetSpeed *= Mathf.Max(0.05f, SpeedMultiplier) * Mathf.Max(0.05f, ConditionMultiplier) * Mathf.Max(0.05f, InjuryMultiplier);
        targetSpeed *= WadingZone.SpeedFactorAt(transform.position, true, IsSprinting);   // floodwater slows the player
        Vector3 wish = (transform.right * input.x + transform.forward * input.y) * targetSpeed;

        Vector3 planar = new Vector3(_velocity.x, 0f, _velocity.z);

        // Weight. A jog is reached in a fifth of a second, a sprint builds over strides,
        // and letting go slides to a stop rather than snapping. Acceleration is metres
        // per second squared, full stop.
        float accel = !IsGrounded ? airAcceleration
                    : planar.magnitude > move.jogSpeed + 0.1f || IsSprinting ? move.sprintAcceleration
                    : move.acceleration;

        if (input.sqrMagnitude > 0.001f)
        {
            // At a sprint the direction carries: a turn is carved, not snapped.
            if (IsSprinting && IsGrounded && planar.sqrMagnitude > 4f && wish.sqrMagnitude > 0.01f)
            {
                Vector3 dir = Vector3.RotateTowards(planar.normalized, wish.normalized,
                                                    move.sprintTurnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
                float speed = Mathf.MoveTowards(planar.magnitude, wish.magnitude, accel * Time.deltaTime);
                planar = dir * speed;
            }
            else
            {
                planar = Vector3.MoveTowards(planar, wish, accel * Time.deltaTime);
            }
        }
        else if (IsGrounded)
        {
            planar = Vector3.MoveTowards(planar, Vector3.zero, move.stopping * Time.deltaTime);
        }

        // Breath: spent sprinting, back over a few seconds of anything else.
        if (IsSprinting && planar.sqrMagnitude > 1f && !move.infiniteSprint)
            Stamina01 = Mathf.Max(0f, Stamina01 - Time.deltaTime / Mathf.Max(0.5f, move.sprintSeconds));
        else
            Stamina01 = Mathf.Min(1f, Stamina01 + Time.deltaTime / Mathf.Max(0.5f, move.recoverSeconds));

        _velocity.x = planar.x;
        _velocity.z = planar.z;

        // Small downward bias keeps isGrounded stable on slopes and seams.
        if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;

        bool withinCoyote = Time.time - _lastGroundedTime <= coyoteTime;

        // Walking off a ledge has to spend the ground jump. Without this the first
        // jump is gone (no ground, coyote expired) and the air jump is not available
        // either (it needs _jumpsUsed > 0) -- you fall off a crate with maxJumps = 2
        // and cannot jump at all.
        if (!IsGrounded && !withinCoyote && _jumpsUsed == 0) _jumpsUsed = 1;

        bool jumpQueued = Time.time - _lastJumpPressedTime <= jumpBuffer;
        bool canGroundJump = _jumpsUsed == 0 && withinCoyote;
        bool canAirJump = _jumpsUsed > 0 && _jumpsUsed < maxJumps;

        bool jumped = false;
        if (jumpQueued && !IsCrouching && (canGroundJump || canAirJump))
        {
            jumped = true;
            // v = sqrt(2 * g * h) -- the launch speed that peaks at exactly jumpHeight.
            _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _jumpsUsed++;
            _lastJumpPressedTime = -9999f;
            _lastGroundedTime = -9999f;
        }

        _velocity.y += gravity * Time.deltaTime;

        float impactSpeed = -_velocity.y;
        // No stepping up while touching an enemy: its limbs are under the step height (see
        // OnControllerColliderHit). Everything else steps as it always did.
        if (_stepOffset < 0f) _stepOffset = _cc.stepOffset;
        float stepOffset = Time.time < _enemyContactUntil ? 0f : _stepOffset;
        if (_cc.stepOffset != stepOffset) _cc.stepOffset = stepOffset;

        // Only the player's own movement moves the player: nothing is added here for a strike
        // or a shot (the melee lunge that was is gone; VerifyMeleeMotion holds the rule).
        CollisionFlags flags = _cc.Move((_velocity + _shove) * Time.deltaTime);
        _shove = Vector3.MoveTowards(_shove, Vector3.zero, 14f * Time.deltaTime);

        // Clipping the head on an overhang has to kill the upward velocity, or you
        // hang under the ceiling for the rest of the arc still travelling up.
        if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f) _velocity.y = 0f;

        IsGrounded = _cc.isGrounded;

        // Stay on the ground going downhill. Only when we were grounded a frame ago, are not rising and
        // did not just jump, so jumps, ledges and falls behave exactly as before.
        if (!IsGrounded && _wasGrounded && !jumped && _velocity.y <= 0f && groundSnapDistance > 0f)
        {
            float planarStep = new Vector2(_velocity.x, _velocity.z).magnitude * Time.deltaTime;
            float reach = groundSnapDistance + planarStep * 0.6f;
            Vector3 origin = transform.position + Vector3.up * (_cc.radius + 0.05f);

            if (Physics.SphereCast(origin, _cc.radius * 0.9f, Vector3.down, out RaycastHit under,
                                   reach + _cc.radius, ~0, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(under.normal, Vector3.up) <= _cc.slopeLimit + 1f)
            {
                float drop = Mathf.Max(0f, under.distance - 0.05f);
                if (drop > 0.001f) _cc.Move(Vector3.down * drop);

                IsGrounded = _cc.isGrounded || drop <= reach;
                _velocity.y = -2f;
            }
        }

        if (IsGrounded && !_wasGrounded) OnLanded(impactSpeed);
        _wasGrounded = IsGrounded;

        PlanarSpeed01 = Mathf.Clamp01(new Vector2(_velocity.x, _velocity.z).magnitude / Mathf.Max(1f, move.sprintSpeed));
    }

    void OnLanded(float impactSpeed)
    {
        if (impactSpeed < landImpactThreshold) return;


        if (landClip != null && footstepSource != null)
            footstepSource.PlayOneShot(landClip, footstepVolume);
        else
            PlayFootstep();

        if (fallDamage && _health != null && impactSpeed > safeFallSpeed)
            _health.ApplyDamage((impactSpeed - safeFallSpeed) * fallDamagePerSpeed, gameObject);

        Landed?.Invoke(impactSpeed);
    }

    // ======================================================================
    /// <summary>
    /// The eye at its height (standing or crouched) and the footsteps, counted by distance walked. The
    /// head's own motion on top -- the bob and sway on these same steps, the lean, the landing, the breath --
    /// is <see cref="EyeCamera"/>'s, on the camera under the holder, so the footsteps you hear and the bob
    /// you see stay one event.
    /// </summary>
    void HandleBobAndFootsteps()
    {
        if (cameraHolder == null) return;
        var move = MovementSettings.Active;

        float eyeHeight = _cc.height - eyeOffsetFromTop;
        Vector3 planar = new Vector3(_velocity.x, 0f, _velocity.z);
        float speed = IsGrounded ? planar.magnitude : 0f;

        // Counted off the legs' own clips when there is a body (two steps a cycle), so the footsteps and the
        // bob are the feet that are seen; otherwise by distance, the step lengthening with speed.
        float before = _stepPhase;
        if (_body == null) _body = GetComponent<PlayerBody>();
        float cycles = _body != null ? _body.StrideCycles : 0f;
        if (_body != null && _body.Built && _body.Striding)
        {
            if (IsGrounded && speed > 0.2f) _stepPhase += 2f * Mathf.Max(0f, cycles - _lastCycles);
        }
        else
        {
            float stepLength = move.stepLength + Mathf.Max(0f, speed - 1.5f) * move.strideGrowth;
            _stepPhase += speed * Time.deltaTime / Mathf.Max(0.2f, stepLength);
        }
        _lastCycles = cycles;
        if (IsGrounded && Mathf.Floor(_stepPhase) > Mathf.Floor(before)) PlayFootstep();

        cameraHolder.localPosition = new Vector3(0f, eyeHeight, 0f);
    }

    void PlayFootstep()
    {
        if (footstepSource == null || footstepClips == null || footstepClips.Length == 0) return;

        var clip = footstepClips[UnityEngine.Random.Range(0, footstepClips.Length)];
        if (clip == null) return;

        footstepSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
        footstepSource.PlayOneShot(clip, footstepVolume * (IsCrouching ? 0.4f : 1f));
    }
}
