using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hitscan weapon. Lives on the weapon model so it can drive its own ADS
/// position and kickback. All tuning comes from the WeaponData asset.
///
/// Fire, aim and reload keys all come from the shared ControlSettings asset.
/// </summary>
[DisallowMultipleComponent]
public class Weapon : MonoBehaviour
{
    [Header("Wiring")]
    public WeaponData data;
    public Camera fpsCamera;
    public Transform muzzlePoint;
    public Light muzzleLight;
    [Tooltip("The flash's light (on the muzzle point): fired once per shot. Without one, muzzleLight is simply switched on for the data's flash duration.")]
    public FPSMuzzleFlashLight muzzleFlashLight;
    [Tooltip("Draws the crossed-blade flash prefab at the player's own muzzle. Off: it showed as a white plus sign beside the rifle.")]
    public bool drawMuzzleFlash = false;
    public AudioSource audioSource;

    [Header("Reload Animation")]
    [Tooltip("The magazine: dropped out and a fresh one pushed back in during a reload. " +
             "Left empty, the gun still tilts and the sounds still play.")]
    public Transform magazine;

    [Tooltip("The left hand: goes down for the old magazine and brings the new one up.")]
    public Transform supportHandRig;

    [Tooltip("Layers the bullet can hit. Exclude the Player layer.")]
    public LayerMask hitMask = ~0;

    [Header("Feedback")]
    [Tooltip("Pop the damage dealt over whatever you hit. Reading the numbers is how a " +
             "player works out that headshots are worth aiming for.")]
    public bool showDamageNumbers = true;

    public Color damageNumberColor = new Color(1f, 0.92f, 0.75f);
    public Color headshotNumberColor = new Color(1f, 0.82f, 0.2f);
    public Color killNumberColor = new Color(1f, 0.45f, 0.35f);

    // ---- state read by the HUD and sway ----------------------------------
    public WeaponData Data => data;
    public int CurrentAmmo { get; private set; }
    public int ReserveAmmo { get; private set; }
    public bool IsReloading { get; private set; }

    /// <summary>
    /// The reload running now began on an empty gun: the long one, with the bolt run at the
    /// end. A tactical reload (rounds still in the gun) skips the bolt and is quicker.
    /// </summary>
    public bool ReloadIsEmpty { get; private set; }

    /// <summary>When the last round left the barrel, for the bolt cycling on the model.</summary>
    public float LastShotTime { get; private set; } = -99f;

    /// <summary>Share of the way through the reload, 0 to 1, or -1 when not reloading.</summary>
    public float ReloadProgress => IsReloading && _reloadLength > 0f
        ? Mathf.Clamp01((Time.time - _reloadStart) / _reloadLength) : -1f;
    public bool IsAiming { get; private set; }

    /// <summary>0 at the hip, 1 fully aimed. Sway scales itself down by this.</summary>
    public float AimProgress { get; private set; }

    /// <summary>Current cone half-angle in degrees, including movement penalties.</summary>
    public float CurrentSpread { get; private set; }

    // ---- upgrades ---------------------------------------------------------
    //
    // These live on the component and never on the WeaponData asset. That is not a
    // style preference: WeaponData is a ScriptableObject, and a ScriptableObject is a
    // single shared instance. Writing a bought upgrade into it would edit the asset on
    // disk in the editor -- so a maxed rifle would still be maxed after quitting,
    // restarting and clearing the profile -- and in a build it would compound across
    // every restart for the life of the process. Every upgrade is therefore a
    // multiplier applied on the way out, and the asset stays the baseline.
    //
    // Two things set them, and PlayerProgression composes both: the permanent upgrades
    // bought in the store, and the per-level curve. A third, the energy drink, is
    // deliberately kept separate below -- it is temporary, and folding a rush into the
    // same numbers would mean the thing that puts them back has to know what they were.

    /// <summary>Rounds added to the magazine by upgrades.</summary>
    public int MagazineBonus { get; private set; }

    /// <summary>Multiplier on the asset's damage. 1 is the unupgraded gun.</summary>
    public float DamageMultiplier { get; private set; } = 1f;

    /// <summary>Multiplier on the asset's reload time. Below 1 is a faster reload.</summary>
    public float ReloadTimeMultiplier { get; private set; } = 1f;

    /// <summary>
    /// Multiplier on rounds per minute -- the bullets per second an upgrade actually
    /// buys. Above 1 is faster, and it shortens the gap between shots rather than
    /// lengthening it, which is why SecondsBetweenShots divides by it.
    /// </summary>
    public float FireRateMultiplier { get; private set; } = 1f;

    // ---- the rush ---------------------------------------------------------
    //
    // Set by ConsumableBelt while an energy drink is running and put straight back to 1
    // when it ends. Separate fields rather than folded into the upgrades above, because
    // whatever puts them back must not have to remember what the upgrades were.

    /// <summary>Temporary fire rate multiplier from a consumable. 1 when none is running.</summary>
    /// <summary>
    /// Stops this gun reloading at all, for a level that says so.
    ///
    /// <b>Not serialized</b>, so it cannot be saved into a prefab or a scene by accident
    /// and comes back false after a mid-play recompile -- which is the safe direction:
    /// the failure mode of forgetting the lock is an ordinary level, and the failure
    /// mode of a lock that persisted is a gun that never reloads again with nothing on
    /// screen to say why.
    /// </summary>
    [System.NonSerialized] public bool reloadLocked;

    /// <summary>
    /// The level has put a limit on the reserve, whatever the gun's data says. Held here and
    /// never written into <see cref="WeaponData"/>: that is one shared asset, and a limit
    /// stored there would follow the gun into every other level and survive a restart.
    /// </summary>
    [System.NonSerialized] public bool reserveLimited;

    /// <summary>The reserve never runs out: the gun's data says so and no level has limited it.</summary>
    public bool InfiniteReserve => data != null && data.infiniteReserve && !reserveLimited;

    /// <summary>
    /// Sets the reserve for a level: limited from now on, to this many rounds, capped at what
    /// the gun can carry.
    /// </summary>
    public void SetReserve(int rounds)
    {
        reserveLimited = true;
        int cap = data != null && data.maxReserveAmmo > 0 ? data.maxReserveAmmo : int.MaxValue;
        ReserveAmmo = Mathf.Clamp(rounds, 0, cap);
        AmmoChanged?.Invoke(this);
    }

    [System.NonSerialized] public float BoostFireRateMultiplier = 1f;

    /// <summary>Temporary reload multiplier from a consumable. Below 1 is faster.</summary>
    [System.NonSerialized] public float BoostReloadTimeMultiplier = 1f;

    /// <summary>A hurt hand's slower reload (<see cref="PlayerLimbs"/>): swollen 1.25, broken 1.6 (one-handed).</summary>
    [System.NonSerialized] public float InjuryReloadMultiplier = 1f;

    /// <summary>The magazine the gun actually holds right now.</summary>
    public int MagazineSize => data == null ? 0 : Mathf.Max(1, data.magazineSize + MagazineBonus);

    /// <summary>The reload the gun actually takes right now, in seconds.</summary>
    public float ReloadTime => data == null
        ? 0f
        : Mathf.Max(0.15f, data.reloadTime * ReloadTimeMultiplier * Mathf.Max(0.05f, BoostReloadTimeMultiplier) * Mathf.Max(1f, InjuryReloadMultiplier)
                           * MovementSettings.Active.reloadTimeScale);

    /// <summary>
    /// Seconds between shots, with both fire rate multipliers folded in. This is the
    /// single place the gun's cadence is decided -- the data asset's own
    /// SecondsBetweenShots is the baseline and is never read directly by the firing code.
    /// </summary>
    public float SecondsBetweenShots
    {
        get
        {
            if (data == null) return 0.1f;

            float rate = Mathf.Max(0.05f, FireRateMultiplier) * Mathf.Max(0.05f, BoostFireRateMultiplier);

            // Floored, not just clamped by the multipliers: a gun that can be upgraded
            // and then boosted into firing every other frame is a gun that empties its
            // magazine before the sound of the first round has finished.
            return Mathf.Max(0.02f, data.SecondsBetweenShots / rate);
        }
    }

    /// <summary>Damage at a given range, with the upgrades folded in.</summary>
    public float DamageAtDistance(float distance)
        => data == null ? 0f : data.DamageAtDistance(distance) * DamageMultiplier;

    /// <summary>
    /// Applies a set of upgrades. Absolute rather than incremental on purpose -- the
    /// caller owns the curve, and re-applying the same values twice has to be harmless,
    /// because PlayerLoadout and PlayerProgression both call it and neither knows which
    /// of them ran first.
    /// </summary>
    public void ApplyUpgrades(int magazineBonus, float damageMultiplier,
                              float reloadTimeMultiplier, float fireRateMultiplier = 1f,
                              bool topUpMagazine = true)
    {
        MagazineBonus = Mathf.Max(0, magazineBonus);
        DamageMultiplier = Mathf.Max(0.01f, damageMultiplier);
        ReloadTimeMultiplier = Mathf.Clamp(reloadTimeMultiplier, 0.05f, 4f);
        FireRateMultiplier = Mathf.Clamp(fireRateMultiplier, 0.05f, 6f);

        // A bigger magazine that arrives empty is not a reward. Topping up here also
        // covers the case the bonus shrank -- CurrentAmmo has to come back inside it.
        if (topUpMagazine) CurrentAmmo = MagazineSize;
        else CurrentAmmo = Mathf.Min(CurrentAmmo, MagazineSize);

        // The HUD polls the ammo counter against its own last-drawn values, so this is
        // all it takes for a widened magazine to show up there.
        AmmoChanged?.Invoke(this);
    }

    /// <summary>
    /// Puts a different gun in the player's hands.
    ///
    /// Called by PlayerLoadout once the store selection is known, which is after Awake
    /// has already initialised the ammo from whatever the builder wired -- so the
    /// magazine and reserve have to be re-read here rather than left at the old gun's.
    /// Upgrades are cleared rather than carried across: they are the *other* gun's, and
    /// PlayerProgression re-applies this one's immediately afterwards.
    /// </summary>
    public void Equip(WeaponData weapon)
    {
        if (weapon == null || weapon == data) return;

        data = weapon;

        MagazineBonus = 0;
        DamageMultiplier = 1f;
        ReloadTimeMultiplier = 1f;
        FireRateMultiplier = 1f;

        ClearRoutineState();

        CurrentAmmo = MagazineSize;
        ReserveAmmo = weapon.reserveAmmo;
        _spreadBonus = 0f;

        Draw();
        Equipped?.Invoke(this);
        AmmoChanged?.Invoke(this);
    }

    /// <summary>Raised when a different gun is put in the player's hands.</summary>
    public event Action<Weapon> Equipped;

    /// <summary>
    /// Brings the gun up from below the frame, as at the start of a level or when the gun
    /// in the hands changes. Nothing fires until it is up.
    /// </summary>
    public void Draw()
    {
        _drawStart = Time.time;
        _nextFireTime = Mathf.Max(_nextFireTime, Time.time + DrawSeconds * 0.8f);
    }

    const float DrawSeconds = 0.45f;
    float _drawStart = -99f;

    /// <summary>0 as the gun starts coming up from below the frame, 1 once it is up.</summary>
    public float DrawProgress => Mathf.Clamp01((Time.time - _drawStart) / DrawSeconds);

    /// <summary>How far the gun is into the sprint's carry, eased (0 at the ready); quick to leave when firing out of a sprint.</summary>
    public float SprintPose => UITheme.EaseOut(_sprintPose) * (1f - AimProgress);

    /// <summary>
    /// The first-person clips (<see cref="FirstPersonClips"/>, played by <see cref="ViewModelRig"/>) move this gun:
    /// the procedural reload, sprint carry and draw stand down, and the reload's sounds land on the clip's beats.
    /// </summary>
    public bool UsesClips => HasArms && FirstPersonClips.Active != null;

    FirstPersonClips.Track ReloadTrack => !UsesClips ? null : ReloadIsEmpty ? FirstPersonClips.Active.reloadEmpty : FirstPersonClips.Active.reload;

    /// <summary>Where in the reload the magazine leaves, is seated and the bolt is run, as shares of it: the clip's when it has them.</summary>
    public float MagOutBeat => ReloadTrack != null && ReloadTrack.magOut > 0f ? ReloadTrack.magOut : MagOutAt;
    public float MagInBeat => ReloadTrack != null && ReloadTrack.magIn > MagOutBeat ? ReloadTrack.magIn : MagInAt;
    public float BoltBeat => ReloadTrack != null && ReloadTrack.bolt > MagInBeat ? ReloadTrack.bolt : ReloadTrack != null ? Mathf.Lerp(MagInBeat, 1f, 0.45f) : BoltAt;
    float _sprintPose;
    bool _raiseFast;

    public event Action<Weapon> Fired;
    public event Action<Weapon> AmmoChanged;
    public event Action<Weapon, DamageInfo> DealtDamage;   // fires the hitmarker
    public event Action<Weapon> ReloadStarted;
    public event Action<Weapon> ReloadFinished;

    /// <summary>
    /// Added to the model's pose every frame, on top of the hip/sights blend and the
    /// kick. <see cref="MeleeStrike"/> dips the gun out of the fist's way with it.
    /// </summary>
    [NonSerialized] public Vector3 HandsOffset;

    /// <summary>
    /// Turned on top of the model's pose, in degrees. <see cref="MeleeStrike"/> swings the
    /// rifle round to drive the stock forward with it.
    /// </summary>
    [NonSerialized] public Vector3 HandsRotation;

    /// <summary>
    /// Rigged arms are holding this gun (<see cref="ViewModelRig"/>), so the hands can let
    /// go of it to throw a punch. Without them, <see cref="MeleeStrike"/> strikes with the
    /// rifle butt, since a scene-built gun has no fist to throw.
    /// </summary>
    [NonSerialized] public bool HasArms;

    /// <summary>
    /// Where the rigged gun really rests, in the holder's space, and how it is turned, and
    /// how far behind its pivot the butt plate is. Set by the rig. A strike that aims the
    /// gun at an absolute place (the rifle butt) measures from these rather than from the
    /// scene-built gun's pose, which sits somewhere else entirely.
    /// </summary>
    [NonSerialized] public Vector3 ViewHipPosition;
    [NonSerialized] public Quaternion ViewHipRotation = Quaternion.identity;
    [NonSerialized] public float ViewButtLength;

    /// <summary>The resting pose a strike should measure from: the rig's when it has one.</summary>
    public Vector3 PoseHipPosition => HasArms ? ViewHipPosition : _hipPosition;
    public Quaternion PoseHipRotation => HasArms ? ViewHipRotation : _hipRotation;

    /// <summary>True while the gun is lowered for something else the hands are doing.</summary>
    public bool IsLowered => Time.time < _loweredUntil;

    float _loweredUntil;

    PlayerMotor _motor;
    BombThrower _bombs;
    ControlSettings _fallbackControls;
    Vector3 _hipPosition;
    Quaternion _hipRotation;

    /// <summary>The model's resting pose in the holder, which the hands' offsets are added to.</summary>
    public Vector3 HipPosition => _hipPosition;
    public Quaternion HipRotation => _hipRotation;
    float _reloadStart = -99f;
    float _reloadLength = 1f;
    Vector3 _magazineRest, _handRest;
    Quaternion _magazineRestRotation;

    /// <summary>The forearms (and their cuffs), which stay pointing back at the shoulders while the gun turns.</summary>
    Transform[] _forearms;
    Quaternion[] _forearmRest;
    float _nextFireTime;
    float _spreadBonus;
    float _kickback;
    float _muzzleLightOffTime;
    bool _burstInProgress;
    bool _mobileFireWasDown;

    /// <summary>The one muzzle flash, replayed per shot. See PlayMuzzleFlash.</summary>
    GameObject _muzzleFlash;

    // Held so the flags above can be checked against the routines they describe. See
    // ClearRoutineState, and the domain reload section of CLAUDE.md.
    Coroutine _reloadRoutine;
    Coroutine _burstRoutine;

    // ======================================================================
    void Awake()
    {
        if (fpsCamera == null) fpsCamera = Camera.main;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        _motor = GetComponentInParent<PlayerMotor>();
        _bombs = GetComponentInParent<BombThrower>();
        _hipPosition = transform.localPosition;
        _hipRotation = transform.localRotation;

        if (magazine != null)
        {
            _magazineRest = magazine.localPosition;
            _magazineRestRotation = magazine.localRotation;
        }

        if (supportHandRig != null) _handRest = supportHandRig.localPosition;

        var arms = new System.Collections.Generic.List<Transform>();
        foreach (var part in GetComponentsInChildren<Transform>(true))
            if (part.name == "Forearm" || part.name == "Cuff") arms.Add(part);

        _forearms = arms.ToArray();
        _forearmRest = new Quaternion[_forearms.Length];
        for (int i = 0; i < _forearms.Length; i++) _forearmRest[i] = _forearms[i].localRotation;

        if (muzzleLight != null) muzzleLight.enabled = false;

        if (data != null)
        {
            CurrentAmmo = MagazineSize;
            ReserveAmmo = data.reserveAmmo;
        }

        // The rigged arms and the gun's own model, when its data has one. Added here
        // rather than by the scene builder so every arena already built gets them.
        if (GetComponent<ViewModelRig>() == null) gameObject.AddComponent<ViewModelRig>();
    }

    void Start()
    {
        Draw();
        AmmoChanged?.Invoke(this);
    }

    /// <summary>Forgets that a reload or a burst was ever in progress.</summary>
    void ClearRoutineState()
    {
        IsReloading = false;
        _burstInProgress = false;
        _reloadRoutine = null;
        _burstRoutine = null;
    }

    /// <summary>Bindings come from the player so both stay in sync automatically.</summary>
    ControlSettings Controls
    {
        get
        {
            if (_motor != null && _motor.controls != null) return _motor.controls;
            if (_fallbackControls == null) _fallbackControls = ControlSettings.CreateDefault();
            return _fallbackControls;
        }
    }

    void Update()
    {
        if (data == null || fpsCamera == null) return;

        // Out of ammo, the gun went to the ground and the fists came up: nothing here answers the trigger,
        // the sights or the reload until a gun is picked up (GunPickup).
        if (_dropAt > 0f && Time.time >= _dropAt) { _dropAt = -1f; if (OutOfAmmo) DropForFists(); }
        if (Disarmed)
        {
            IsAiming = false;
            _mobileFireWasDown = MobileInput.Fire;
            UpdateAimAndKick();
            return;
        }

        // A bomb being aimed takes the hands. Without this the aim key would pull the
        // sights up at the same time as it locked the throw range, and the fire button
        // would empty a magazine into the floor the player is placing a ring on.
        bool aimingBomb = _bombs != null && _bombs.IsAiming;

        // In a car's seat input is off, except that the gun is up (DrivableCar).
        bool inputAllowed = (PlayerMotor.InputEnabled || DrivableCar.GunUp) && !aimingBomb && !IsLowered;

        var controls = Controls;

        IsAiming = inputAllowed && !IsReloading &&
                   (ControlSettings.Held(controls.aim) || MobileInput.Aim || GameInput.PadHeld(GameAction.Aim));

        if (inputAllowed) HandleFireInput(controls);
        if (_reloadWhenFree && !IsLowered && !IsReloading) { _reloadWhenFree = false; TryReload(); }

        if (inputAllowed && (ControlSettings.Pressed(controls.reload) || MobileInput.ConsumeReload() || GameInput.PadPressed(GameAction.Reload)))
            TryReload();

        // Reloading on the run is allowed and is never cancelled by the sprint: changing a
        // magazine while running is something a soldier does.

        UpdateSpread();
        UpdateAimAndKick();
        UpdateMuzzleLight();

        RecoverLostRoutines();
    }

    /// <summary>
    /// Clears a flag whose coroutine is gone.
    ///
    /// IsReloading and _burstInProgress each describe a running routine, and each gates
    /// the gun: stuck on, the weapon can never fire, aim or reload again for the rest of
    /// the session. Every ordinary way a routine ends clears its own flag, and OnDisable
    /// covers the weapon being switched off -- so the one case left is a routine that
    /// vanished without either happening.
    ///
    /// In the editor that means a script was recompiled during play, which reloads the
    /// domain and kills every coroutine without running OnDisable or re-running Awake.
    /// The flags survive it, because a bool is serializable; the Coroutine handles cannot
    /// be, and come back null. That mismatch is unreachable in normal play, since each
    /// handle is assigned by the same statement that starts its routine -- so no frame
    /// can observe the gap between the two.
    /// </summary>
    void RecoverLostRoutines()
    {
        bool stranded = (IsReloading && _reloadRoutine == null)
                     || (_burstInProgress && _burstRoutine == null);

        if (stranded) ClearRoutineState();
    }

    // ======================================================================
    void HandleFireInput(ControlSettings controls)
    {
        // MobileInput.Fire is a held flag. Feeding it straight into the semi-auto and
        // burst cases made a touch screen fire every one of them like a full-auto, so
        // the press edge is derived here instead.
        bool touchHeld = MobileInput.Fire;
        bool touchPressed = touchHeld && !_mobileFireWasDown;
        _mobileFireWasDown = touchHeld;

        if (Time.time < _nextFireTime || IsReloading || _burstInProgress) return;

        // Out of a sprint, the rifle comes up before it fires: the first rounds used to leave
        // a gun still carried across the chest, and their tracers started from wherever the
        // muzzle was pointing -- out of the scenery, not the barrel. A snap of a few
        // hundredths of a second, then the shot.
        bool wantsFire = ControlSettings.Held(controls.fire) || touchHeld || GameInput.PadHeld(GameAction.Fire);
        if (wantsFire && _sprintPose > 0.05f)
        {
            _raiseFast = true;
            return;
        }

        switch (data.fireMode)
        {
            case FireMode.Auto:
                if (ControlSettings.Held(controls.fire) || touchHeld || GameInput.PadHeld(GameAction.Fire)) FireOnce();
                break;

            case FireMode.Single:
                if (ControlSettings.Pressed(controls.fire) || touchPressed || GameInput.PadPressed(GameAction.Fire)) FireOnce();
                break;

            case FireMode.Burst:
                if (ControlSettings.Pressed(controls.fire) || touchPressed || GameInput.PadPressed(GameAction.Fire))
                    _burstRoutine = StartCoroutine(BurstRoutine());
                break;
        }
    }

    IEnumerator BurstRoutine()
    {
        _burstInProgress = true;

        for (int i = 0; i < Mathf.Max(1, data.burstCount); i++)
        {
            if (CurrentAmmo <= 0 || IsReloading) break;
            FireOnce();
            yield return new WaitForSeconds(data.burstInterval);
        }

        _burstInProgress = false;
        _burstRoutine = null;
        _nextFireTime = Time.time + SecondsBetweenShots;
    }

    /// <summary>
    /// When the next round may go. A held trigger only fires on a frame, so counting from now lost the wait to that frame on every shot:
    /// a 900 round gun fired 708 at 30 fps. A shot this frame was due keeps the lost time; any later one (a fresh press) counts from now,
    /// or tapping could beat the gun's rate.
    /// </summary>
    public static float NextShotTime(float now, float due, float interval, float frame)
    {
        float late = now - due;
        return late >= 0f && late <= frame ? due + interval : now + interval;
    }

    // ======================================================================
    void FireOnce()
    {
        if (IsReloading) return;

        if (!data.infiniteAmmo && CurrentAmmo <= 0)
        {
            // Nothing left at all: one dry click, and the gun goes (once, however long the trigger is held).
            if (OutOfAmmo) { if (_dropAt < 0f) { PlayClip(data.emptyClip, 0.5f); _dropAt = Time.time + DropDelay; } _nextFireTime = Time.time + 0.25f; return; }
            PlayClip(data.emptyClip, 0.5f);
            _nextFireTime = Time.time + 0.25f;
            if (data.autoReloadWhenEmpty) TryReload();
            return;
        }

        if (!data.infiniteAmmo) CurrentAmmo--;
        _nextFireTime = NextShotTime(Time.time, _nextFireTime, SecondsBetweenShots, Time.deltaTime);
        LastShotTime = Time.time;

        for (int i = 0; i < Mathf.Max(1, data.pelletsPerShot); i++)
            FireRay();

        // Recoil, spread growth and the visual punch.
        float recoilScale = Mathf.Lerp(1f, data.adsRecoilMultiplier, AimProgress);
        if (_motor != null)
        {
            _motor.AddRecoil(data.recoilVertical * recoilScale,
                             data.recoilHorizontal * recoilScale,
                             data.recoilRecovery);

            _motor.AddShake(data.cameraShake * recoilScale);
        }

        float maxBonus = Mathf.Max(0f, data.maxSpread - data.baseSpread);
        _spreadBonus = Mathf.Min(maxBonus, _spreadBonus + data.spreadPerShot);
        _kickback = data.visualKickback;

        PlayFireEffects();

        AmmoChanged?.Invoke(this);
        Fired?.Invoke(this);

        if (!data.infiniteAmmo && CurrentAmmo == 0 && data.autoReloadWhenEmpty) TryReload();
        // That was the last round there is: the gun goes a moment after it, so the shot is seen.
        if (OutOfAmmo && _dropAt < 0f) _dropAt = Time.time + DropDelay;
    }

    void FireRay()
    {
        Transform cam = fpsCamera.transform;
        Vector3 direction = ApplySpread(cam.forward, cam);
        Vector3 origin = cam.position;

        // Fired from a car's seat it starts inside the car, and goes out through it.
        RaycastHit hit;
        bool struck = DrivableCar.Driving != null
            ? DrivableCar.Cast(origin, direction, data.maxRange, hitMask, out hit)
            : Physics.Raycast(origin, direction, out hit, data.maxRange, hitMask, QueryTriggerInteraction.Ignore);
        // Glass on the way breaks and the round goes on: no pane stops a shot (GlassField, CarGlass).
        GlassBreak.Ray(origin, direction, struck ? hit.distance : data.maxRange,
                       data.damageClass == WeaponData.DamageClass.Heavy ? GlassField.Blow.Heavy : GlassField.Blow.Round, gameObject);
        if (struck)
        {
            float amount = DamageAtDistance(hit.distance);
            var info = new DamageInfo(amount, hit.point, hit.normal, direction, gameObject)
            {
                heavy = data.damageClass == WeaponData.DamageClass.Heavy && (data.heavyRange <= 0f || hit.distance <= data.heavyRange),
                attack = DamageAttacks.Next(),     // one per pellet: each pellet of a shot is its own hit (a body gate never merges them)
            };

            var hitbox = hit.collider.GetComponent<Hitbox>();
            if (hitbox != null)
            {
                var resolved = hitbox.Receive(info);
                if (resolved.amount > 0f)
                {
                    DealtDamage?.Invoke(this, resolved);
                    ShowDamage(resolved, hitbox.owner);
                }
            }
            else
            {
                var health = hit.collider.GetComponentInParent<Health>();
                if (health != null)
                {
                    info.amount = health.ApplyDamage(info);
                    if (info.amount > 0f)
                    {
                        DealtDamage?.Invoke(this, info);
                        ShowDamage(info, health);
                    }
                }
            }

            if (hit.rigidbody != null)
                hit.rigidbody.AddForceAtPosition(direction * data.impactForce, hit.point, ForceMode.Impulse);

            // What the round does to what it struck (FPSImpactManager: the mark, dust or sparks), and its sound; a body
            // keeps the library's own spark.
            var surface = hitbox != null ? ImpactSurface.Flesh : FPSImpactManager.SurfaceOf(hit);
            if (surface != ImpactSurface.Flesh) FPSImpactManager.Instance.HandleImpact(hit, surface, gameObject);
            if (data.impacts != null)
                data.impacts.Spawn(FPSImpactManager.LibraryTag(surface, hit.collider.tag), hit.point, hit.normal, effect: surface == ImpactSurface.Flesh);

            SpawnTracer(hit.point);
            EnemySquad.BulletPassed(origin, hit.point, hit.collider.gameObject);
        }
        else
        {
            SpawnTracer(origin + direction * data.maxRange);
            EnemySquad.BulletPassed(origin, origin + direction * data.maxRange, null);
        }
    }

    Vector3 ApplySpread(Vector3 forward, Transform cam)
    {
        if (CurrentSpread <= 0.001f) return forward;

        Vector2 offset = UnityEngine.Random.insideUnitCircle * CurrentSpread;
        return Quaternion.AngleAxis(offset.x, cam.up) *
               Quaternion.AngleAxis(offset.y, cam.right) * forward;
    }

    /// <summary>
    /// Fills the magazine from nothing, without a reload and without touching the
    /// reserve. What a level hands the player at the start of it.
    /// </summary>
    public void Refill()
    {
        if (data == null) return;

        CurrentAmmo = MagazineSize;
    }

    // ======================================================================
    public void TryReload()
    {
        if (Disarmed || reloadLocked || IsReloading || data.infiniteAmmo) return;
        if (CurrentAmmo >= MagazineSize) return;
        if (OutOfAmmo) { if (_dropAt < 0f) _dropAt = Time.time + DropDelay; return; }
        if (ReserveAmmo <= 0 && !InfiniteReserve) return;

        _reloadRoutine = StartCoroutine(ReloadRoutine());
    }

    IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        IsAiming = false;
        ReloadIsEmpty = CurrentAmmo <= 0;
        ReloadStarted?.Invoke(this);

        // The tactical reload is the same beats without the bolt, so the whole thing is
        // shorter by the bolt's share; the sounds stay on their beats either way.
        float length = Mathf.Max(0.2f, ReloadTime) * (ReloadIsEmpty ? 1f : Mathf.Clamp(data.tacticalReloadShare, 0.3f, 1f));
        _reloadStart = Time.time;
        _reloadLength = length;

        bool staged = data.reloadOutClip != null || data.reloadInClip != null || data.reloadBoltClip != null;

        if (!staged)
        {
            PlayClip(data.reloadClip, 0.8f);
            yield return new WaitForSeconds(length);
        }
        else
        {
            // Each sound on its beat of the animation (see ReloadPose), so a longer or an
            // upgraded reload stretches both together and the click is always the moment
            // the magazine seats.
            float magOut = MagOutBeat, magIn = MagInBeat, bolt = BoltBeat;
            yield return new WaitForSeconds(length * magOut);
            PlayClip(data.reloadOutClip, 0.85f);
            yield return new WaitForSeconds(length * (magIn - magOut));
            PlayClip(data.reloadInClip, 0.95f);
            yield return new WaitForSeconds(length * (bolt - magIn));
            if (ReloadIsEmpty) PlayClip(data.reloadBoltClip, 1f);
            yield return new WaitForSeconds(length * (1f - bolt));
        }

        int needed = MagazineSize - CurrentAmmo;

        if (InfiniteReserve)
        {
            CurrentAmmo = MagazineSize;
        }
        else
        {
            int taken = Mathf.Min(needed, ReserveAmmo);
            CurrentAmmo += taken;
            ReserveAmmo -= taken;
        }

        _spreadBonus = 0f;

        IsReloading = false;
        _reloadRoutine = null;
        _reloadStart = -99f;
        AmmoChanged?.Invoke(this);
        ReloadFinished?.Invoke(this);
    }

    /// <summary>
    /// Abandons a reload part-way: no rounds are moved, and the magazine and hand go back
    /// where they were. A sprint or a strike does this; the player reloads again after.
    /// </summary>
    public void CancelReload()
    {
        if (!IsReloading) return;

        if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
        IsReloading = false;
        _reloadRoutine = null;
        _reloadStart = -99f;
        ResetReloadParts();
        AmmoChanged?.Invoke(this);
    }

    /// <summary>
    /// Points the reload at the parts of a model built at runtime: the magazine that drops
    /// and the empty the left hand follows. Their resting places are taken from where they
    /// are now, which is what Awake does for the parts a scene was built with.
    /// </summary>
    public void BindReloadParts(Transform newMagazine, Transform newSupportHand)
    {
        ResetReloadParts();
        magazine = newMagazine;
        supportHandRig = newSupportHand;

        if (magazine != null)
        {
            _magazineRest = magazine.localPosition;
            _magazineRestRotation = magazine.localRotation;
        }

        if (supportHandRig != null) _handRest = supportHandRig.localPosition;
    }

    /// <summary>
    /// Tops up the reserve and returns how much actually fitted. A pickup checks that
    /// return value so it refuses to be consumed when the reserve is already full.
    /// </summary>
    public int AddReserveAmmo(int amount)
    {
        if (amount <= 0) return 0;

        // Infinite reserve means ammo pickups have nothing to give.
        if (data != null && (InfiniteReserve || data.infiniteAmmo)) return 0;

        int cap = data != null && data.maxReserveAmmo > 0 ? data.maxReserveAmmo : int.MaxValue;
        int before = ReserveAmmo;

        ReserveAmmo = Mathf.Clamp(ReserveAmmo + amount, 0, cap);

        int taken = ReserveAmmo - before;
        if (taken > 0) AmmoChanged?.Invoke(this);

        return taken;
    }

    /// <summary>
    /// Takes the gun out of the player's hands for a moment: no fire, no sights, no
    /// reload key. A reload already running carries on. Only ever extends.
    /// </summary>
    public void Lower(float seconds)
    {
        _loweredUntil = Mathf.Max(_loweredUntil, Time.time + seconds);
        _nextFireTime = Mathf.Max(_nextFireTime, _loweredUntil);
    }

    /// <summary>
    /// Reports damage the player dealt without a bullet, so it gets the same hitmarker a
    /// shot does. The HUD listens to this weapon, and a second source of hits it had to
    /// be taught about would be a hit it forgot to show.
    ///
    /// No floating number: a punch lands a metre from the lens, where a world-space
    /// number is drawn a third of the screen high and hides the fight it is reporting.
    /// </summary>
    public void ReportHit(DamageInfo info)
    {
        if (info.amount <= 0f) return;
        DealtDamage?.Invoke(this, info);
    }

    /// <summary>Floats the damage dealt over the target, brighter for a headshot or a kill.</summary>
    void ShowDamage(DamageInfo info, Health target)
    {
        if (!showDamageNumbers || info.amount <= 0f) return;

        bool killed = target != null && target.IsDead;

        Color color = killed ? killNumberColor
                    : info.isHeadshot ? headshotNumberColor
                    : damageNumberColor;

        DamageNumber.Show(info.point, info.amount, color,
                          killed ? 1.35f : info.isHeadshot ? 1.15f : 1f);
    }

    void OnDisable()
    {
        // Aiming halves look sensitivity. Leaving that behind on a disabled weapon
        // would quietly stick the player with slow mouse look and no way back.
        if (_motor != null) _motor.LookSensitivityMultiplier = 1f;

        // Same idea, one level down: Unity stops a behaviour's coroutines the moment it
        // is disabled, so the flags describing one must not outlive it. A weapon hidden
        // mid-reload otherwise comes back stuck on IsReloading, which gates firing,
        // aiming and reloading alike -- a dead gun, in a player build, with nothing
        // logged to say why.
        ClearRoutineState();
    }

    // ======================================================================
    void UpdateSpread()
    {
        _spreadBonus = Mathf.Max(0f, _spreadBonus - data.spreadRecovery * Time.deltaTime);

        float spread = data.baseSpread + _spreadBonus;
        spread *= Mathf.Lerp(1f, data.adsSpreadMultiplier, AimProgress);

        if (_motor != null)
        {
            spread *= Mathf.Lerp(1f, data.movementSpreadPenalty, _motor.PlanarSpeed01);
            if (!_motor.IsGrounded) spread *= data.airborneSpreadPenalty;
            if (_motor.IsCrouching) spread *= 0.75f;
        }

        CurrentSpread = spread;
    }

    void UpdateAimAndKick()
    {
        float target = IsAiming ? 1f : 0f;
        AimProgress = Mathf.MoveTowards(AimProgress, target, data.adsSpeed * Time.deltaTime);

        // Slow the look down as the sights come up, the way every modern shooter does.
        //
        // Skipped entirely while a bomb is being aimed. Both this and BombThrower write
        // the same field, and this one writes it every frame from an AimProgress that is
        // heading for zero -- so without the guard the bomb's slower aim was set once and
        // overwritten on the very next frame, for the whole life of the feature. The
        // thrower puts the multiplier back itself when the ring comes down.
        bool bombHasTheHands = _bombs != null && _bombs.IsAiming;

        if (_motor != null && !bombHasTheHands)
            _motor.LookSensitivityMultiplier =
                Mathf.Lerp(1f, _motor.adsSensitivityMultiplier, AimProgress);

        _kickback = Mathf.Lerp(_kickback, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));

        Vector3 basePosition = Vector3.Lerp(_hipPosition, data.adsPosition, AimProgress);
        ReloadPose(out Vector3 reloadOffset, out Vector3 reloadTurn);

        // Carried low and across the chest while running, the muzzle down and in; lowered
        // below the frame and swung up while being drawn. Both only ever add to the pose.
        bool runningPose = _motor != null && _motor.IsSprinting && _motor.PlanarSpeed01 > 0.1f
                           && !IsReloading && !IsLowered;
        if (_raiseFast) runningPose = false;
        _sprintPose = Mathf.MoveTowards(_sprintPose, runningPose ? 1f : 0f, Time.deltaTime * (_raiseFast ? 16f : 5f));
        if (_sprintPose <= 0f) _raiseFast = false;
        float sprint = UITheme.EaseOut(_sprintPose) * (1f - AimProgress);

        float drawn = Mathf.Clamp01((Time.time - _drawStart) / DrawSeconds);
        float down = 1f - UITheme.EaseOut(drawn);

        // With the first-person clips the rig plays the draw itself (the sprint's carry stays this one: the
        // pack's swings the rifle flat across the body, a game's pose, not a soldier's).
        if (UsesClips) down = 0f;
        Vector3 poseOffset = new Vector3(-0.07f, -0.05f, -0.04f) * sprint + new Vector3(0.02f, -0.28f, -0.08f) * down;
        Vector3 poseTurn = new Vector3(14f, -32f, 12f) * sprint + new Vector3(35f, -12f, 8f) * down;

        // Up against a wall the rifle is drawn back and its muzzle lifted, as a soldier does, instead of going into the
        // wall (the arms camera draws over the world, so a muzzle in a wall read as through it). Rounds still leave
        // from the eye.
        UpdateWallTuck();
        float tuck = UITheme.EaseOut(_wallTuck);
        poseOffset += new Vector3(0.01f, -0.025f, -_wallTuckDepth) * tuck;
        poseTurn += new Vector3(-28f, 10f, 4f) * tuck;

        transform.localPosition = basePosition + Vector3.back * _kickback + HandsOffset + reloadOffset + poseOffset;
        var turned = Quaternion.Euler(reloadTurn + HandsRotation + poseTurn);
        transform.localRotation = _hipRotation * turned;

        // The hands turn with the gun; the forearms behind them do not. They pivot at the
        // wrist, so undoing the gun's turn on them keeps each one running back to its
        // shoulder -- without this, turning the rifle stock-first swung both arms across
        // the screen like two poles. Most of the reload's turn is undone the same way.
        if (_forearms != null && _forearmRest != null)
        {
            var undo = Quaternion.Inverse(Quaternion.Euler(reloadTurn * 0.7f + HandsRotation));
            for (int i = 0; i < _forearms.Length; i++)
                if (_forearms[i] != null) _forearms[i].localRotation = undo * _forearmRest[i];
        }

        // Widened for the speed, not for the intent. IsSprinting is true the moment
        // the key goes down, standing still included, so keying the FOV off it alone
        // would pull the view out while the player has not moved a step.
        bool running = _motor != null && _motor.IsSprinting && _motor.PlanarSpeed01 > 0.1f;
        // The player's field of view, read live so the setting takes as it is dragged. The
        // sights still zoom to their own fixed value from it.
        // Both corrected for a screen wider than 16:9, so a phone sees what a monitor sees.
        float aspect = fpsCamera.aspect;
        float baseFov = GameSettings.VerticalFovFor(GameSettings.FieldOfView, aspect);
        // Sprinting widens the view a touch; firing on the move narrows it a touch -- the eye
        // fixing on what it is shooting at.
        bool focused = _motor != null && (_motor.IsCombatJogging || (Time.time - LastShotTime < 0.4f && _motor.PlanarSpeed01 > 0.3f));
        float sprintFov = running ? baseFov * 1.06f : focused ? baseFov * 0.95f : baseFov;
        float eased = AimProgress * AimProgress * (3f - 2f * AimProgress);   // the zoom eases in and out with the gun
        float targetFov = Mathf.Lerp(sprintFov, GameSettings.VerticalFovFor(data.adsFieldOfView, aspect), eased);

        // The pulse of a landed blow rides on top, taken off again before the next frame's blend so it never builds up.
        float fov = Mathf.Lerp(fpsCamera.fieldOfView - _fovPulseApplied, targetFov, Mathf.Clamp01(data.adsSpeed * Time.deltaTime));
        float pulseAge = Time.time - _fovPulseAt;
        _fovPulseApplied = pulseAge < FovPulseSeconds ? -_fovPulseSize * (1f - pulseAge / FovPulseSeconds) * (1f - pulseAge / FovPulseSeconds) : 0f;
        fpsCamera.fieldOfView = fov + _fovPulseApplied;
    }

    const float FovPulseSeconds = 0.16f;
    float _fovPulseAt = -99f, _fovPulseSize, _fovPulseApplied;

    /// <summary>
    /// A landed blow's pulse: the view narrows by <paramref name="degrees"/> in a frame and opens again over 0.16 s, scaled
    /// by the Camera Shake setting like the shake. The camera does not move; only the field of view pulses.
    /// </summary>
    float _wallTuck, _wallTuckDepth, _nextWallCheck;
    int _wallMask = -1;

    /// <summary>How far the gun is drawn back from a wall in front, 0 to 1.</summary>
    public float WallTuck => _wallTuck;

    void UpdateWallTuck()
    {
        if (fpsCamera == null) return;
        if (Time.time >= _nextWallCheck)
        {
            _nextWallCheck = Time.time + 0.05f;
            if (_wallMask == -1)
                _wallMask = ~LayerMask.GetMask("Player", "FirstPerson", "Enemy", "Civilian", "Ignore Raycast", "UI", "PlayerBounds");
            var cam = fpsCamera.transform;
            const float barrel = 0.85f;      // eye to muzzle, about, at the shoulder
            float want = 0f;
            if (Physics.SphereCast(cam.position, 0.06f, cam.forward, out var hit, barrel, _wallMask, QueryTriggerInteraction.Ignore))
            {
                want = Mathf.Clamp01((barrel - hit.distance) / 0.55f);
                _wallTuckDepth = Mathf.Clamp(barrel - hit.distance, 0f, 0.35f);
            }
            _wallTuckTarget = want;
        }
        _wallTuck = Mathf.MoveTowards(_wallTuck, _wallTuckTarget, Time.deltaTime * 6f);
    }

    float _wallTuckTarget;

    public void FovPulse(float degrees)
    {
        _fovPulseAt = Time.time;
        _fovPulseSize = Mathf.Max(0f, degrees) * GameSettings.CameraShake;
    }

    // ======================================================================
    void PlayFireEffects()
    {
        PlayClip(data.fireClip, 1f);

        if (muzzleFlashLight != null) muzzleFlashLight.Flash();
        else if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            _muzzleLightOffTime = Time.time + data.muzzleFlashDuration;
        }

        PlayMuzzleFlash();
    }

    /// <summary>
    /// Shows the muzzle flash, reusing the one instance rather than building another.
    ///
    /// A flash was instantiated per shot and destroyed a second later. At 600 rounds a
    /// minute that is ten objects created and destroyed every second the trigger is
    /// held, with up to ten of them hanging off the muzzle at once -- for an effect
    /// TransientFlash switches off after a twentieth of a second. Only one was ever
    /// visible anyway: they all sit at the same point, so each new one appeared inside
    /// the last. One instance, switched off and on again, is the same picture.
    ///
    /// Created on demand rather than in Awake because a scene reload destroys what this
    /// points at while the reference itself survives -- and because TransientFlash resets
    /// its age, scale and roll in OnEnable precisely so it can be replayed this way.
    /// </summary>
    void PlayMuzzleFlash()
    {
        // The player's own flash is not drawn (Ishaan, 2026-10-04: "that white rifle side flash still
        // appears, get rid of them"). Seen from behind the gun the crossed blades are a white plus sign
        // floating beside the barrel, and under bloom it reads as a glitch. The muzzle light, tracer and
        // sound still sell the shot. Enemies keep theirs: EnemyAI plays its own, seen from the front.
        if (!drawMuzzleFlash) return;
        if (data.muzzleFlashPrefab == null || muzzlePoint == null) return;

        // Only a prefab that switches itself off can be replayed. Anything else has to
        // be built and destroyed per shot, because nothing would ever hide it again --
        // reusing one would leave it lit from the first round onward. Same fallback
        // SpawnTracer keeps for a prefab that predates TracerProjectile.
        if (data.muzzleFlashPrefab.GetComponent<TransientFlash>() == null)
        {
            Destroy(Instantiate(data.muzzleFlashPrefab, muzzlePoint.position,
                                muzzlePoint.rotation, muzzlePoint), 1f);
            return;
        }

        if (_muzzleFlash == null)
        {
            // Instantiated active, so OnEnable has already run it from the start.
            _muzzleFlash = Instantiate(data.muzzleFlashPrefab, muzzlePoint.position,
                                       muzzlePoint.rotation, muzzlePoint);
            return;
        }

        // Off first: a flash still playing from the previous round has to be cycled,
        // because OnEnable is the only thing that rewinds it.
        _muzzleFlash.SetActive(false);
        _muzzleFlash.SetActive(true);
    }

    void UpdateMuzzleLight()
    {
        if (muzzleFlashLight != null) return;    // it puts itself out
        if (muzzleLight != null && muzzleLight.enabled && Time.time >= _muzzleLightOffTime)
            muzzleLight.enabled = false;
    }

    void SpawnTracer(Vector3 endPoint)
    {
        if (data.tracerPrefab == null || muzzlePoint == null) return;

        var tracer = Instantiate(data.tracerPrefab, muzzlePoint.position,
                                 Quaternion.LookRotation(endPoint - muzzlePoint.position));

        // The generated prefab flies itself, which keeps the tracer alive even if this
        // weapon is disabled mid-flight -- a coroutine here would not. The fallback is
        // for a hand-made tracerPrefab that predates TracerProjectile, so swapping in
        // your own prefab still works.
        var projectile = tracer.GetComponent<TracerProjectile>();
        if (projectile != null)
        {
            projectile.Launch(endPoint, data.tracerSpeed);
            return;
        }

        // The fallback walks the tracer from a coroutine on this weapon, and a coroutine
        // that dies -- the weapon disabled, the domain reloaded -- leaves the tracer
        // hanging in the air forever. The backstop is the only thing that would ever
        // clean it up, so it is not optional.
        StartCoroutine(MoveTracer(tracer.transform, endPoint));
        Destroy(tracer, 5f);
    }

    IEnumerator MoveTracer(Transform tracer, Vector3 endPoint)
    {
        float speed = Mathf.Max(1f, data.tracerSpeed);

        while (tracer != null && (tracer.position - endPoint).sqrMagnitude > 0.04f)
        {
            tracer.position = Vector3.MoveTowards(tracer.position, endPoint, speed * Time.deltaTime);
            yield return null;
        }

        if (tracer != null) Destroy(tracer.gameObject);
    }

    // ======================================================================
    // Out of ammo: the gun is dropped and the fists come up (Part B)
    // ======================================================================

    /// <summary>
    /// The gun has gone to the ground and the fists are up: no round left in it or carried. Nothing fires, aims
    /// or reloads; MeleeStrike holds the fists up; GunPickup takes a gun from the ground to end it.
    /// </summary>
    public bool Disarmed { get; private set; }

    /// <summary>Raised when the gun goes to the ground, and when one is taken up again.</summary>
    public event Action<Weapon> ArmedChanged;

    /// <summary>Not a round left: none in the magazine and none carried (a gun with an endless reserve never gets here).</summary>
    public bool OutOfAmmo => data != null && !data.infiniteAmmo && CurrentAmmo <= 0 && ReserveAmmo <= 0 && !InfiniteReserve;

    /// <summary>Seconds after the last round (or the dry trigger) that the gun goes: long enough for the shot to be seen.</summary>
    const float DropDelay = 0.3f;
    float _dropAt = -1f;
    bool _reloadWhenFree;

    /// <summary>The gun the player brought into the level (PlayerLoadout's): taken up again, its upgrades come back.</summary>
    WeaponData _ownData;

    /// <summary>Rounds picked up while disarmed with the player's own gun nowhere near: loaded into it, or one like it, when it is taken up.</summary>
    public int StoredRounds { get; private set; }
    WeaponData _storedFor;

    /// <summary>The gun the <see cref="StoredRounds"/> are kept for.</summary>
    public WeaponData StoredFor => _storedFor;

    /// <summary>
    /// Out of ammo with nothing else carried (the player has one gun): the gun goes to the ground as a real object,
    /// empty, and the hands are free for the fists. Once: the trigger held through it does nothing more.
    /// </summary>
    public void DropForFists()
    {
        if (Disarmed || data == null) return;
        if (_ownData == null) _ownData = data;
        CancelReload();
        IsAiming = false;

        Transform eye = fpsCamera != null ? fpsCamera.transform : transform;
        Vector3 at = eye.position + eye.forward * 0.45f - eye.up * 0.3f + eye.right * 0.12f;
        Vector3 carried = _motor != null ? _motor.Velocity : Vector3.zero;
        Vector3 toss = carried + Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized * 1.2f + Vector3.up * 0.6f;
        GroundGun.SpawnDropped(data, 0, 0, at, eye.rotation, toss, playersOwn: data == _ownData);

        Disarmed = true;
        _dropAt = -1f;
        AmmoChanged?.Invoke(this);
        ArmedChanged?.Invoke(this);
    }

    /// <summary>
    /// Takes a gun from the ground (GunPickup): this gun, with the rounds in it. Armed already, the gun in the hands
    /// goes down where that one lay, with what is left in it. Rounds stored while disarmed go into it when it is the
    /// player's own kind. False when it cannot be taken.
    /// </summary>
    public bool TakeUp(GroundGun ground)
    {
        if (ground == null || !ground.Available) return false;
        if (_ownData == null) _ownData = data;
        var taking = ground.data;
        int magazine = ground.magazine, reserve = ground.reserve;

        if (!Disarmed && data != null)
        {
            CancelReload();
            GroundGun.SpawnDropped(data, CurrentAmmo, ReserveAmmo, ground.Centre + Vector3.up * 0.15f,
                                   Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.up),
                                   Vector3.up * 0.3f, playersOwn: data == _ownData);
        }
        ground.Take();

        if (taking != data)
        {
            Equip(taking);
            // The player's own gun again: its upgrades back on (they were cleared for the other one).
            if (taking == _ownData)
            {
                var progression = GetComponentInParent<PlayerProgression>();
                if (progression != null) progression.Apply();
            }
        }
        else Draw();

        CurrentAmmo = Mathf.Clamp(magazine, 0, MagazineSize);
        ReserveAmmo = Mathf.Max(0, reserve);
        reserveLimited = true;
        if (StoredRounds > 0 && taking == _storedFor)
        {
            ReserveAmmo += StoredRounds;
            StoredRounds = 0;
            _storedFor = null;
        }
        Disarmed = false;
        _dropAt = -1f;
        _spreadBonus = 0f;
        AmmoChanged?.Invoke(this);
        ArmedChanged?.Invoke(this);
        // Empty, with rounds carried: loaded as soon as the hands are free (the fists going down cancel any reload
        // started before they are; one started here was lost, and the gun stayed empty with 60 rounds carried).
        _reloadWhenFree = CurrentAmmo <= 0 && ReserveAmmo > 0;
        if (OutOfAmmo) _dropAt = Time.time + DropDelay;
        return true;
    }

    /// <summary>
    /// An ammo pickup while disarmed (Pickup): the player's own gun lying within <paramref name="reach"/> metres is
    /// taken up with it; otherwise the rounds are kept for when it, or one like it, is. Returns true when they were used.
    /// </summary>
    public bool RearmWithAmmo(int rounds, Vector3 from, float reach)
    {
        if (!Disarmed || rounds <= 0) return false;
        GroundGun own = null;
        float best = reach;
        foreach (var g in GroundGun.All)
        {
            if (g == null || !g.playersOwn || !g.Available) continue;
            float d = Vector3.Distance(g.Centre, from);
            if (d <= best) { best = d; own = g; }
        }
        _storedFor = own != null ? own.data : (_storedFor != null ? _storedFor : (_ownData != null ? _ownData : data));
        StoredRounds += rounds;
        if (own != null) TakeUp(own);
        return true;
    }

    // ======================================================================
    // The reload, drawn
    // ======================================================================

    /// <summary>Where in the reload each sound lands, as a share of it, without the first-person clips.</summary>
    const float MagOutAt = 0.16f, MagInAt = 0.6f, BoltAt = 0.78f;

    /// <summary>
    /// The reload as the player sees it, driven from the time it started so a domain
    /// reload or a disabled frame cannot strand the gun mid-pose.
    ///
    /// Tilt the rifle over to look at the magazine well; drop the old magazine out with
    /// the left hand going after it; bring a fresh one up and seat it; the hand goes back
    /// to the handguard, the bolt is run (a jerk of the whole gun) and it comes back up
    /// into the shoulder. The three sounds in ReloadRoutine land on the same beats.
    /// </summary>
    void ReloadPose(out Vector3 offset, out Vector3 turn)
    {
        offset = Vector3.zero;
        turn = Vector3.zero;

        float p = IsReloading && _reloadLength > 0f ? (Time.time - _reloadStart) / _reloadLength : -1f;

        if (p < 0f || p > 1f)
        {
            ResetReloadParts();
            return;
        }

        // The rig plays the reload's clip and moves the magazine and the hand with it.
        if (UsesClips) return;

        // The tilt: in quickly, held, out at the end.
        float tilt = p < 0.14f ? UITheme.EaseOut(p / 0.14f)
                   : p < 0.84f ? 1f
                   : 1f - UITheme.EaseOut((p - 0.84f) / 0.16f);

        // Turned to show its right side and rolled onto it, raised and brought in toward
        // the middle of the screen: the magazine well is what the player is looking at.
        turn = new Vector3(-8f, -26f, 20f) * tilt;
        offset = new Vector3(-0.1f, 0.03f, -0.03f) * tilt;

        // The bolt: a sharp kick back and up, and a settle.
        float bolt = ReloadIsEmpty && p >= BoltAt && p < BoltAt + 0.1f ? Mathf.Sin((p - BoltAt) / 0.1f * Mathf.PI) : 0f;
        turn += new Vector3(-7f, 0f, -4f) * bolt;
        offset += new Vector3(0f, 0.012f, -0.035f) * bolt;

        // The magazine: out and away below the frame, then a fresh one up and seated.
        float drop;
        if (p < MagOutAt) drop = 0f;
        else if (p < MagOutAt + 0.14f) drop = UITheme.EaseOut((p - MagOutAt) / 0.14f);
        else if (p < MagInAt - 0.16f) drop = 1f;
        else if (p < MagInAt) drop = 1f - UITheme.EaseOut((p - (MagInAt - 0.16f)) / 0.16f);
        else drop = 0f;

        if (magazine != null)
        {
            magazine.localPosition = _magazineRest + new Vector3(0f, -0.2f, -0.03f) * drop;
            magazine.localRotation = _magazineRestRotation * Quaternion.Euler(-18f * drop, 0f, 12f * drop);
        }

        // The left hand leaves the handguard for the magazine, follows it down, brings
        // the new one up, and goes back.
        float reach = p < MagOutAt - 0.04f ? UITheme.EaseOut(Mathf.Clamp01(p / (MagOutAt - 0.04f)))
                    : p < MagInAt + 0.08f ? 1f
                    : 1f - UITheme.EaseOut(Mathf.Clamp01((p - (MagInAt + 0.08f)) / 0.14f));

        if (supportHandRig != null)
            supportHandRig.localPosition = _handRest
                + new Vector3(0.01f, -0.05f, -0.13f) * reach
                + new Vector3(0f, -0.19f, -0.02f) * drop;
    }

    void ResetReloadParts()
    {
        if (magazine != null && magazine.localPosition != _magazineRest)
        {
            magazine.localPosition = _magazineRest;
            magazine.localRotation = _magazineRestRotation;
        }

        if (supportHandRig != null && supportHandRig.localPosition != _handRest)
            supportHandRig.localPosition = _handRest;
    }

    void PlayClip(AudioClip clip, float volume)
    {
        if (clip == null || audioSource == null) return;

        audioSource.pitch = 1f + UnityEngine.Random.Range(-data.pitchVariance, data.pitchVariance);
        audioSource.PlayOneShot(clip, volume);
    }
}
