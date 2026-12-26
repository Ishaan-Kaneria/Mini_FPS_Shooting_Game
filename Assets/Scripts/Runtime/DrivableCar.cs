using UnityEngine;

/// <summary>
/// A car the player can get into and drive. Walk up and press interact (E, D-pad up, or RELOAD reading DRIVE on a phone): the door opens, the view goes to the driver's seat and the door shuts. From the
/// seat: move keys drive, Jump the handbrake, the look turns the head, C swaps the seat for a chase view, Q (or just firing) brings the gun up, and E gets out (the car brakes first).
///
/// <b>Physics.</b> WheelColliders on a Rigidbody. WheelCollider tyres on their own are ice or glue, and a key is all or nothing, so the steering lock is whatever the speed can hold (a turn asks for at
/// most <see cref="cornerGrip"/>), the yaw is led towards what the wheels ask for, and sideways slide is bled off, except under the handbrake. An engine with a torque curve and a gearbox, whose revs are the
/// sound, the needle and the shifts. The handbrake at speed is a drift: the rear lets go, the key turns the car, the assists stand back and a slide runs out by itself.
///
/// <b>The gun.</b> One man cannot aim with W held on a touchpad (a held key kills the pointer: disable-while-typing), and a car with nobody's foot down would stop dead in a fight. So bringing the gun up
/// sets a cruise at the speed it was doing: the car carries on by itself, W and S nudge the speed up and down, A and D steer. The view, the aim and the hands are the same first-person view as on foot.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DrivableCar : MonoBehaviour
{
    public enum Driven { Rear, Front, All }

    /// <summary>The design this car was given (<see cref="VehicleDesign"/>): shared, never written. The car's own fields are its copy.
    /// Not saved yet (a saved design id comes with the Unity build); found by <see cref="VehicleDesign.For"/> on Awake.</summary>
    [System.NonSerialized] public VehicleDesign design;

    [Header("Wheels (written by the builder)")]
    public WheelCollider frontLeft, frontRight, rearLeft, rearRight;
    public Transform[] wheelVisuals = new Transform[4];

    [Header("Engine and gears")]
    [Tooltip("The engine's best torque, newton-metres. With the gears and final drive this is what the car can pull.")]
    public float peakTorque = 215f;
    [Tooltip("Tick-over and the redline, revs a minute.")]
    public float idleRpm = 850f, redline = 6200f;
    [Tooltip("Up a gear at this many revs; down a gear below the other.")]
    public float shiftUp = 5500f, shiftDown = 2100f;
    public float[] gears = { 3.5f, 2.15f, 1.45f, 1.05f, 0.82f };
    public float finalDrive = 3.8f;
    public float reverseGear = 3.3f;
    [Tooltip("Seconds the drive is off through a change.")]
    public float shiftTime = 0.2f;
    public Driven driven = Driven.Rear;
    [Tooltip("Metres a second it will not go past (the engine's pull falls away into it).")]
    public float topSpeed = 40f;
    [Tooltip("Metres a second in reverse.")]
    public float reverseSpeed = 12f;
    public float mass = 1350f;

    [Header("Brakes")]
    [Tooltip("Brake torque at each wheel; the rear takes less, or it would swap ends.")]
    public float brakeTorque = 2600f;
    [Range(0.3f, 1f)] public float rearBrakeShare = 0.65f;
    [Tooltip("Share of the brake felt with the pedals up: the engine holding it back.")]
    [Range(0f, 0.3f)] public float engineBrake = 0.04f;

    [Header("Handling")]
    [Tooltip("Steering lock at a crawl, degrees.")]
    public float maxSteer = 36f;
    [Tooltip("The sideways acceleration a turn may ask for, metres a second squared. The lock narrows with speed to hold this, so full lock at 100 km/h is a firm bend, not a spin.")]
    public float cornerGrip = 8.5f;
    [Tooltip("Seconds from straight to full lock, and back. A key is all or nothing: this is what makes it a turn of the wheel.")]
    public float steerIn = 0.26f, steerBack = 0.17f;
    [Tooltip("How hard the car's turning is led to what the front wheels ask for.")]
    public float yawAssist = 7f;
    [Tooltip("How quickly a sideways slide is taken off, per second. Not under the handbrake.")]
    public float slideAssist = 2.4f;
    [Tooltip("Pull towards level when the car rolls, and a push down with speed.")]
    public float antiRoll = 5200f, downforce = 42f;
    [Tooltip("Wheel turn for one degree at the road: a real car's steering ratio.")]
    public float steerRatio = 14f;

    [Tooltip("With S held, the car's nose turns the way the key says, as it looks from the seat. A real car does the opposite (its tail goes that way): his note on Down and Left, 2026-11-06. Off gives the real thing.")]
    public bool reverseTurnsAsPressed = true;

    [Tooltip("Steering lock going backwards, degrees.")]
    public float reverseLock = 20f;

    [Header("Drift (the handbrake)")]
    [Tooltip("Slowest speed for a drift, metres a second. Under it the handbrake is only a handbrake.")]
    public float driftFrom = 6f;
    [Tooltip("Sideways grip of the rear and front tyres while drifting (normally 1.9 and 1.7). Low, so the slide below is what moves the car, not the tyres fighting it.")]
    public float driftRearGrip = 0.25f, driftFrontGrip = 0.5f;
    [Tooltip("Degrees the nose is held inside where the car is going, key held. The key says which side: pressing the other way flicks it across.")]
    public float driftAngle = 38f;
    [Tooltip("How hard the slide bends the car's path towards its nose, metres a second squared: the radius of the arc.")]
    public float driftBend = 8f;
    [Tooltip("Speed lost each second in a slide, metres a second: more with the foot off.")]
    public float driftLoss = 3.2f, driftLossOnThrottle = 1.3f;

    [Header("Staying on its wheels")]
    [Tooltip("Degrees of lean (the town's slopes stop at 26) past which the car is pulled back, and how hard.")]
    public float leanFrom = 30f, leanPull = 14f;
    [Tooltip("Seconds lying over before it is put back on its wheels.")]
    public float rightAfter = 1.2f;

    [Header("Seat and camera")]
    [Tooltip("Where the player stands after getting out, in the car's space (beside the driver's door).")]
    public Vector3 exitOffset = new Vector3(-1.9f, 0f, 0.3f);
    [Tooltip("The chase view (C): behind and above the car, looking at a point ahead of it.")]
    public Vector3 cameraOffset = new Vector3(0f, 2.6f, -6.8f);
    [Tooltip("Height of the point the chase camera turns about, metres over the car.")]
    public float cameraPivot = 1.4f;
    [Tooltip("Seconds the heading of the chase camera takes to follow the car's.")]
    public float cameraTurnTime = 0.25f;
    [Tooltip("Metres from the car within which it can be got into.")]
    public float reach = 3.2f;
    [Tooltip("Degrees below the horizon the seat's view rests: enough to see the top of the wheel and the bonnet.")]
    public float seatTilt = 6f;
    [Tooltip("How far the head can turn in the seat: yaw either way, up, down.")]
    public float lookYaw = 140f, lookUp = 40f, lookDown = 55f;
    [Tooltip("Seconds after the look was last moved that the head comes back to the road, gun down and moving.")]
    public float lookReturnAfter = 1.6f;

    [Header("The gun")]
    [Tooltip("Metres a second added to the cruise for each second W is held with the gun up, and taken off by S.")]
    public float cruiseUp = 6f, cruiseDown = 14f;
    [Tooltip("Seconds for the hands to go from wheel to gun.")]
    public float gunRaise = 0.3f;

    /// <summary>The car the player is in, or null.</summary>
    public static DrivableCar Driving { get; private set; }
    /// <summary>The car in reach that interact would get into, or null.</summary>
    public static DrivableCar Offered { get; private set; }
    /// <summary>Raised when <see cref="Offered"/> or <see cref="Driving"/> changes (the HUD redraws its prompt).</summary>
    public static event System.Action Changed;
    /// <summary>The gun is up in the seat and the trigger may be pulled: Weapon's one exception to input being off.</summary>
    public static bool GunUp => Driving != null && Driving._gunHold <= 0.001f && Driving._phase == Phase.Seated && Time.timeScale > 0f;
    /// <summary>The player is in a car but looking from the seat, not the chase view.</summary>
    public static bool InSeat => Driving != null && !Driving._chase;

    /// <summary>What the arms do in a car (<see cref="ViewModelRig"/> reads it each frame): where the wheel is and how much the hands are on it, 0 on the gun, 1 on the wheel.</summary>
    public struct HandsOnWheel
    {
        public float hold, turn;
        public Vector3 eye;
        public Quaternion car;
        public CarLook look;
    }
    public static HandsOnWheel Hands { get; private set; }

    static readonly System.Collections.Generic.List<DrivableCar> _all = new System.Collections.Generic.List<DrivableCar>();

    // ---- any car in the town can be taken ("steal any car", 2026-11-11) --------------------------------------------------
    // Only the builder's three cars could be driven. A traffic car, or a parked one of our own makes, is made a car to drive the
    // moment the player takes it: the same body on four wheel colliders put where its wheels are. The hand-made pack cars have
    // no seat or doors of their own and stay scenery.
    static readonly System.Collections.Generic.List<Transform> _parked = new System.Collections.Generic.List<Transform>();
    static TrafficCar _takeTraffic;
    static Transform _takeParked;
    static TrafficDirector _town;

    /// <summary>A car is in reach that interact would get into: one made to drive, one in traffic, or one parked.</summary>
    public static bool CanTake => Offered != null || _takeTraffic != null || _takeParked != null;

    /// <summary>A parked car the player may take (CarObstacles finds them when a scene loads).</summary>
    public static void RegisterParked(Transform holder)
    {
        if (holder != null && holder.name.StartsWith("Cars_") && holder.name != "Cars_Pack" && !_parked.Contains(holder)) _parked.Add(holder);
    }

    /// <summary>Burnt out (CarWreck): its engine is dead and nobody gets into it.</summary>
    public bool Wrecked { get; set; }

    /// <summary>The car's velocity when it is being driven or rolling, zero while parked.</summary>
    public Vector3 Velocity => _rb != null && !_rb.isKinematic ? _rb.linearVelocity : Vector3.zero;

    /// <summary>A traffic car into a car to drive: its driver out of his door and running, the town's traffic told to forget it.</summary>
    static DrivableCar Steal(TrafficCar t, Vector3 thief)
    {
        if (t == null || t.GetComponent<CarLook>() == null) return null;
        bool occupied = t.HasLiveDriver;
        t.Eject(thief);
        if (t.director != null) t.director.Forget(t);
        if (t.SkidBox != null) Destroy(t.SkidBox);
        float halfLength = t.halfLength, halfWidth = t.halfWidth;
        t.enabled = false;
        Destroy(t);
        var car = Make(t.gameObject, halfLength, halfWidth);
        if (car != null && occupied) WantedLevel.Report(WantedLevel.Crime.CarTheft, car.transform.position);
        return car;
    }

    /// <summary>A parked car (one merged mesh, no parts) swapped for the same make in the same paint with its doors, seat and wheels.</summary>
    static DrivableCar StealParked(Transform holder)
    {
        if (holder == null) return null;
        if (_town == null) _town = FindAnyObjectByType<TrafficDirector>();
        if (_town == null || _town.carPrefabs == null) return null;
        string want = "Traffic_" + holder.name.Substring("Cars_".Length);
        GameObject prefab = null;
        foreach (var candidate in _town.carPrefabs) if (candidate != null && candidate.name == want) { prefab = candidate; break; }
        if (prefab == null || prefab.GetComponent<CarLook>() == null) return null;
        var shown = holder.GetComponentInChildren<MeshRenderer>();
        var paint = shown != null && shown.sharedMaterials.Length > 0 ? shown.sharedMaterials[0] : null;
        var go = Instantiate(prefab, holder.position, holder.rotation);
        float halfLength = 2.2f, halfWidth = 0.9f;
        if (go.TryGetComponent<TrafficCar>(out var traffic))
        {
            halfLength = traffic.halfLength; halfWidth = traffic.halfWidth;
            traffic.enabled = false;       // never started: no driver is seated in it
            Destroy(traffic);
        }
        if (go.TryGetComponent<CarLook>(out var look)) look.SetPaint(paint);
        var car = Make(go, halfLength, halfWidth);
        if (car == null) { Destroy(go); return null; }
        _parked.Remove(holder);
        Destroy(holder.gameObject);
        return car;
    }

    /// <summary>What the builder does for a car to drive (FPSKitCars.MakeDrivable), done in play on a car already in the world.</summary>
    static DrivableCar Make(GameObject go, float halfLength, float halfWidth)
    {
        var look = go.GetComponent<CarLook>();
        if (look == null || look.wheels == null || look.wheels.Length < 4) return null;
        foreach (var w in look.wheels) if (w == null) return null;
        if (look.model != null) look.model.localRotation = Quaternion.identity;      // the lean traffic gave its body
        if (go.GetComponent<Rigidbody>() == null) go.AddComponent<Rigidbody>();
        var car = go.AddComponent<DrivableCar>();
        car.mass = Mathf.Clamp(1300f * (halfLength * halfWidth) / (2.2f * 0.9f), 1000f, 2100f);
        string[] names = { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
        var cols = new WheelCollider[4];
        for (int k = 0; k < 4; k++)
        {
            var holder = new GameObject("Wheel" + names[k]) { layer = go.layer };
            holder.transform.SetParent(go.transform, false);
            holder.transform.localPosition = go.transform.InverseTransformPoint(look.wheels[k].position) + Vector3.up * 0.09f;
            var wc = holder.AddComponent<WheelCollider>();
            wc.radius = Mathf.Max(0.2f, look.wheelRadius);
            wc.mass = car.mass * 0.015f;
            cols[k] = wc;
        }
        car.frontLeft = cols[0]; car.frontRight = cols[1]; car.rearLeft = cols[2]; car.rearRight = cols[3];
        car.wheelVisuals = (Transform[])look.wheels.Clone();
        car.exitOffset = new Vector3(-(halfWidth + 0.9f), 0f, 0.3f);
        if (!go.TryGetComponent<VehicleStrike>(out var strike)) strike = go.AddComponent<VehicleStrike>();
        strike.halfLength = halfLength; strike.halfWidth = halfWidth;
        car.Setup();
        return car;
    }

    /// <summary>After the wheels and the weight are given to a car made in play (Awake ran before it had any).</summary>
    void Setup()
    {
        _wheels = null;
        _rb.mass = mass;
        _rb.centerOfMass = new Vector3(0f, CarHeight * 0.26f, 0.05f);
        TuneWheels();
        if (frontLeft != null) frontLeft.ConfigureVehicleSubsteps(5f, 12, 15);
    }

    /// <summary>The traffic or parked car in reach to take, when no car made to drive is nearer than its own reach.</summary>
    static void FindToTake(Transform player)
    {
        TrafficCar traffic = null; Transform parked = null;
        if (player != null && Driving == null && Offered == null)
        {
            float best = 3.4f;
            foreach (var t in TrafficCar.All)
            {
                if (t == null || t.police || Mathf.Abs(t.Speed) > 5f) continue;
                if (t.TryGetComponent<CarWreck>(out var wreck) && wreck.Burnt) continue;
                float d = Vector3.Distance(t.transform.position, player.position);
                if (d < best) { best = d; traffic = t; }
            }
            for (int i = _parked.Count - 1; i >= 0; i--)
            {
                var holder = _parked[i];
                if (holder == null) { _parked.RemoveAt(i); continue; }
                float d = (holder.position - player.position).sqrMagnitude;
                if (d >= best * best) continue;
                if (holder.TryGetComponent<CarWreck>(out var wreck) && wreck.Burnt) continue;
                best = Mathf.Sqrt(d); parked = holder; traffic = null;
            }
        }
        if (traffic == _takeTraffic && parked == _takeParked) return;
        _takeTraffic = traffic; _takeParked = parked;
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Driving = null;
        Offered = null;
        Autopilot = null; ExternalInteract = false;
        Changed = null;
        Hands = default;
        _all.Clear();
        _parked.Clear();
        _takeTraffic = null; _takeParked = null; _town = null;
    }

    enum Phase { Out, GettingIn, Seated, GettingOut }

    Rigidbody _rb;
    CarLook _look;
    CarAudio _audio;
    Phase _phase = Phase.Out;
    float _phaseT;
    Vector3 _fromPos;
    Quaternion _fromRot;
    Vector3 _toPos;
    bool _engineRunning;
    Transform _player, _camera, _cameraParent;
    Vector3 _cameraLocalPos;
    Quaternion _cameraLocalRot;
    CharacterController _cc;
    PlayerMotor _motor;
    Weapon _gun;
    Vector2 _move;
    float _nextLook;
    float _steer, _camYaw, _camYawVel, _camDistance;
    float _speed;
    int _cameraMask;
    Camera _viewCamera;
    Camera[] _stacked;
    int[] _stackedMasks;
    WheelCollider[] _wheels;
    WheelCollider[] Wheels => _wheels ??= new[] { frontLeft, frontRight, rearLeft, rearRight };
    PlayerMotor _keysFrom;
    Quaternion[] _wheelRest;
    bool _chase, _gunWanted, _wantOut;
    float _gunHold = 1f, _cruise, _lookYawNow, _lookPitchNow, _lastLookAt;
    int _gear = 1;   // 0 reverse; 1.. forward gears
    float _rpm, _shiftUntil, _throttleNow, _brakeNow, _scrub;
    Vector3 _headLag, _headLagVel, _lastVelocity;
    ParticleSystem _smoke, _dust;
    float _driftSpeed, _frontGripNow = -1f;
    float _driftTarget;
    float _drift, _overTime, _rightingT = -1f, _displaySteer;
    Quaternion _rightFrom;
    Vector3 _rightAt;
    TrailRenderer _markL, _markR;
    float _rearGripNow = -1f;

    /// <summary>The speed shown on the HUD, km/h, and the gear (0 is reverse).</summary>
    public float Kmh => Mathf.Abs(_speed) * 3.6f;
    public int Gear => _gear;
    public bool Cruising => _gunWanted && _cruise > 0.2f;
    public bool ChaseView => _chase;
    public float Rpm => _rpm;
    public float Steer => _steer;
    /// <summary>0 gripping, 1 drifting.</summary>
    public float Drift => _drift;
    public float CruiseSpeed => _cruise;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _look = GetComponent<CarLook>();
        _rb.mass = mass;
        _rb.centerOfMass = new Vector3(0f, CarHeight * 0.26f, 0.05f);
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _rb.isKinematic = true;          // parked until someone drives it: it cannot be shoved about or roll away
        _rb.maxAngularVelocity = 6f;
        _rb.linearDamping = 0.02f;
        _rb.angularDamping = 0.25f;
        if (GetComponent<CarGlass>() == null) gameObject.AddComponent<CarGlass>();
        if (GetComponent<CarDents>() == null) gameObject.AddComponent<CarDents>();
        if (GetComponent<CarWreck>() == null) gameObject.AddComponent<CarWreck>();
        if (GetComponent<VehicleDamage>() == null) gameObject.AddComponent<VehicleDamage>();     // the one reader of collisions (2026-12-26)
        TuneWheels();
        PeopleDoNotCollide();
        // Finer wheel physics at a crawl: at the default the car shivers when stopped.
        if (frontLeft != null) frontLeft.ConfigureVehicleSubsteps(5f, 12, 15);
    }

    /// <summary>A real car's lean, metres of anti-roll force per unit of travel difference (the saved scene's value was 5200: 1.1 degrees in a
    /// lane change at 77 km/h, stiff and light; a saloon leans 2-4 degrees at that. Set here, not in the scene, so it holds without a patch).</summary>
    const float AntiRollStiffness = 2600f;
    /// <summary>The body's resistance to turning, against what its box colliders alone give: the weight of the engine, the people and the
    /// doors sits far out from the middle of a car, and with the box's own it swung into turns like an empty shell.</summary>
    const float YawInertia = 1.35f, RollInertia = 1.2f;

    /// <summary>The car's weight as it is felt (2026-11-09, "heavier, real feel, same as in GTA"): softer lean, more inertia.</summary>
    // More inertia (YawInertia, RollInertia) was tried in Weight() and taken out the same day: set in Awake, while the car is parked
    // kinematic, it left reversing dead (0 km/h, the nose not turning: the car test). Not used until that is understood. The anti-roll
    // stiffness it set (2600) is now the design's (VehicleDesign.antiRoll).

    /// <summary>Tyres and springs from the car's weight, so a minibus sits as a minibus does. About 1.5 bounces a second, damped by a third.</summary>
    void TuneWheels()
    {
        // The springs, dampers, tyres, weight and the rest come from the car's design (VehicleDesign, 2026-12-26). The numbers that were here
        // (1.55 bounces a second, half of critical damping, 30 cm of travel: 2026-11-09, his "flips, bounces, sticks") are the design's defaults.
        if (design == null) design = VehicleDesign.For(this);
        design.ApplyTo(this);
    }

    /// <summary>
    /// A car does not meet people as a solid: <see cref="VehicleStrike"/> deals with them by overlap and damage. A soldier walking up pushed his moved-by-hand capsule and hitboxes into the car, the physics engine threw the car
    /// out of them, and it went over on its roof with him standing beside it (his note, 2026-11-06). The wheels' own sweep ran over bodies the same way. Layer-wide, so it reaches every part of every man.
    /// </summary>
    void PeopleDoNotCollide()
    {
        int vehicle = LayerMask.NameToLayer("Vehicle");
        if (vehicle < 0) return;
        foreach (var layer in new[] { "Enemy", "Civilian" })
        {
            int l = LayerMask.NameToLayer(layer);
            if (l >= 0) Physics.IgnoreLayerCollision(vehicle, l, true);
        }
    }

    /// <summary>A blast near the car: a shove it can take, through its middle so it does not turn it over, and the view shakes.</summary>
    public void Blasted(Vector3 centre, float radius)
    {
        if (_rb == null || _rb.isKinematic) return;
        Vector3 away = _rb.worldCenterOfMass - centre;
        float near = Mathf.Clamp01(1f - away.magnitude / Mathf.Max(0.1f, radius));
        away.y = Mathf.Abs(away.y) * 0.25f + 0.2f;
        _rb.AddForce(away.normalized * 4f * near, ForceMode.VelocityChange);
        if (Driving == this && _motor != null) _motor.AddShake(near);
    }

    void OnEnable() => _all.Add(this);
    void OnDisable() { _all.Remove(this); if (Driving == this) FinishOut(force: true); }

    void Update()
    {
        // Only the first car runs the offer search, for all of them.
        if (_all.Count > 0 && _all[0] == this && Time.time >= _nextLook)
        {
            _nextLook = Time.time + 0.15f;
            var found = Driving != null ? null : Nearest();
            if (found != Offered) { Offered = found; Changed?.Invoke(); }
            var onFoot = GameObject.FindWithTag("Player");
            FindToTake(onFoot != null ? onFoot.transform : null);
        }
        if (_all.Count > 0 && _all[0] == this)
        {
            MobileInput.DriveLabel = Driving != null ? "GET OUT" : CanTake ? "DRIVE" : null;
            // Someone else's car: the press takes it, and it is a car to drive from then on.
            if (Driving == null && Offered == null && (_takeTraffic != null || _takeParked != null) && PlayerMotor.InputEnabled && InteractPressed())
            {
                var thief = GameObject.FindWithTag("Player");
                var got = _takeTraffic != null ? Steal(_takeTraffic, thief != null ? thief.transform.position : transform.position) : StealParked(_takeParked);
                _takeTraffic = null; _takeParked = null;
                if (got != null) got.GetIn();
                Changed?.Invoke();
                return;
            }
        }

        if (Offered != this && Driving != this) return;
        if (Driving == this)
        {
            // Held off while driving, whatever else turns it back on (closing the pause menu does). The gun's one exception is DrivableCar.GunUp.
            PlayerMotor.InputEnabled = false;
            _move = ReadMove();
            if (_phase == Phase.Seated) SeatKeys();
        }
        if (!InteractPressed()) return;
        if (Driving == this) { if (_phase == Phase.Seated) AskOut(); }
        else if (Offered == this && PlayerMotor.InputEnabled) GetIn();
    }

    void SeatKeys()
    {
        if (Time.timeScale == 0f || OverlayPanel.AnyOpenThisFrame) return;
        var keys = _motor != null ? _motor.controls : null;
        if (keys == null) return;
        // The gun: its own key, or simply trying to use it. Fists and no gun: nothing to bring up.
        bool toggle = ControlSettings.Pressed(keys.carGun) || GameInput.PadPressed(GameAction.Melee) || MobileInput.ConsumeMelee();
        bool use = ControlSettings.Pressed(keys.fire) || ControlSettings.Pressed(keys.aim) || GameInput.PadPressed(GameAction.Fire) || GameInput.PadPressed(GameAction.Aim) || MobileInput.Fire;
        bool armed = _gun != null && !_gun.Disarmed;
        if (toggle) SetGun(!_gunWanted && armed);
        else if (use && !_gunWanted && armed) SetGun(true);
        if (ControlSettings.Pressed(keys.carView) || GameInput.PadPressed(GameAction.Crouch)) { if (!_gunWanted) SetView(!_chase); }
        if (!armed && _gunWanted) SetGun(false);
    }

    void SetGun(bool up)
    {
        if (up == _gunWanted) return;
        _gunWanted = up;
        if (up)
        {
            if (_chase) SetView(false);       // a gun is aimed from the seat
            _cruise = _speed > 1.5f ? _speed : 0f;
        }
        Changed?.Invoke();
    }

    void SetView(bool chase)
    {
        if (chase == _chase) return;
        _chase = chase;
        if (chase)
        {
            _camYaw = transform.eulerAngles.y; _camYawVel = 0f; _camDistance = cameraOffset.magnitude;
        }
        Figure(chase);
        // The arms are in the seat's view only.
        if (_stacked != null)
            for (int i = 0; i < _stacked.Length; i++) if (_stacked[i] != null) _stacked[i].cullingMask = chase ? 0 : _stackedMasks[i];
        Changed?.Invoke();
    }

    VehicleDriver _figure;

    /// <summary>
    /// Someone at the wheel in the chase view. The player's own body is not drawn while he drives (it is legs and a shadow), so from
    /// behind the car drove itself. One of the town's people is seated as his stand-in, hands on the wheel, seen only from outside
    /// and touched by nothing (no colliders: rounds reach the player through DrivableCar.TakeRound as before).
    /// </summary>
    void Figure(bool shown)
    {
        if (shown && _figure == null && _look != null)
        {
            if (_town == null) _town = FindAnyObjectByType<TrafficDirector>();
            var people = _town != null ? _town.driverPrefabs : null;
            if (people != null && people.Length > 0 && people[0] != null)
            {
                _figure = VehicleDriver.Seat(transform, people[0], _look.seatEye - new Vector3(0f, 1.14f, 0.05f));
                if (_figure != null)
                    foreach (var c in _figure.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
        }
        if (_figure != null) _figure.gameObject.SetActive(shown);
    }

    /// <summary>Kesar (M1): its one interaction resolver owns E, so the car does not read the key itself; the resolver calls
    /// <see cref="Enter"/> and <see cref="Leave"/>.</summary>
    public static bool ExternalInteract;
    /// <summary>Tests only (the streaming proof): when set, the pedals and steering come from here instead of the keys.</summary>
    public static System.Func<Vector2> Autopilot;
    /// <summary>A driver of the world's own on this car while nobody sits in it (M1, Ishaan 2026-12-23, Option A): steer and pedals as
    /// <see cref="ReadMove"/> gives them, through the same physics as the player's car. Null: the car stands parked. See KesarCarBrain.</summary>
    [System.NonSerialized] public System.Func<Vector2> aiDriver;
    /// <summary>Every car in the scene that is enabled, driven or parked (read by KesarVehicles).</summary>
    public static System.Collections.Generic.IReadOnlyList<DrivableCar> All => _all;
    /// <summary>Its speed along its own nose, m/s (negative backing up).</summary>
    public float ForwardSpeed => _rb != null ? Vector3.Dot(_rb.linearVelocity, transform.forward) : 0f;
    public Rigidbody Body => _rb;
    /// <summary>Get in, as the interact key does next to the car.</summary>
    public void Enter() { if (Driving == null && PlayerMotor.InputEnabled) GetIn(); }
    /// <summary>Ask to get out (the car brakes first), as the interact key does in the seat.</summary>
    public void Leave() { if (Driving == this && _phase == Phase.Seated) AskOut(); }
    /// <summary>Sitting in the seat (not getting in or out).</summary>
    public bool Seated => Driving == this && _phase == Phase.Seated;

    bool InteractPressed()
    {
        if (ExternalInteract) return false;
        // Not behind a menu, and one press does one thing: with a gun to pick up in reach (disarmed), the press is the pickup's.
        if (Time.timeScale == 0f || OverlayPanel.AnyOpenThisFrame) return false;
        if (MobileInput.PickUpReady && Driving == null) return false;
        if (_keysFrom == null) _keysFrom = Object.FindAnyObjectByType<PlayerMotor>();
        var keys = _keysFrom != null ? _keysFrom.controls : null;
        bool press = (keys != null && ControlSettings.Pressed(keys.interact)) | GameInput.PadPressed(GameAction.Interact);
        press |= MobileInput.ConsumeInteract();
        return press;
    }

    static DrivableCar Nearest()
    {
        var p = GameObject.FindWithTag("Player");
        if (p == null) return null;
        DrivableCar best = null; float bestD = float.MaxValue;
        foreach (var c in _all)
        {
            if (c == null || c.Wrecked) continue;
            float d = Vector3.Distance(c.transform.position, p.transform.position);
            if (d < c.reach && d < bestD) { best = c; bestD = d; }
        }
        return best;
    }

    /// <summary>Whether <paramref name="c"/> belongs to the car the shooter is in: a round fired from inside goes out, it does not stop at its own door.</summary>
    public static bool IsOwn(Collider c) => Driving != null && c != null && c.attachedRigidbody == Driving._rb;

    static readonly RaycastHit[] _castHits = new RaycastHit[24];

    /// <summary>The first thing on a shot's line that is not the car being driven (the gun's and the camera's rays start inside it).</summary>
    public static bool Cast(Vector3 from, Vector3 dir, float range, int mask, out RaycastHit hit)
    {
        hit = default;
        int n = Physics.RaycastNonAlloc(from, dir, _castHits, range, mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (IsOwn(_castHits[i].collider) || _castHits[i].distance >= best) continue;
            if (Driving._player != null && _castHits[i].collider.transform.IsChildOf(Driving._player)) continue;
            best = _castHits[i].distance; hit = _castHits[i]; any = true;
        }
        return any;
    }

    void GetIn()
    {
        var p = GameObject.FindWithTag("Player");
        if (p == null) return;
        Settled = true; _settleFrom = -1f;        // driven, physics holds it on its wheels; it parks itself again when left
        _player = p.transform;
        _cc = p.GetComponent<CharacterController>();
        _motor = p.GetComponent<PlayerMotor>();
        _gun = p.GetComponentInChildren<Weapon>();
        var cam = Camera.main;
        if (cam == null) return;
        _camera = cam.transform;
        _cameraParent = _camera.parent;
        _cameraLocalPos = _camera.localPosition;
        _cameraLocalRot = _camera.localRotation;

        PlayerMotor.InputEnabled = false;
        if (_cc != null) _cc.enabled = false;
        // The body is not drawn while the car is: left out of the camera, touching no renderer (turning them all off and on again also turned on what had been off).
        // The arms stay: their camera draws the hands on the wheel, and post-processing runs on it.
        _viewCamera = cam;
        _cameraMask = cam.cullingMask;
        cam.cullingMask &= ~LayerMask.GetMask("Player", "FirstPerson");
        _stacked = System.Array.FindAll(cam.GetComponentsInChildren<Camera>(true), c => c != cam);
        _stackedMasks = new int[_stacked.Length];
        for (int i = 0; i < _stacked.Length; i++) _stackedMasks[i] = _stacked[i].cullingMask;
        _fromPos = _camera.position; _fromRot = _camera.rotation;
        _camera.SetParent(null, true);
        // What each wheel's mesh is to its collider's pose, so laying it on the pose keeps the way it was modelled.
        if (_wheelRest == null) _wheelRest = new Quaternion[4];
        for (int i = 0; i < 4; i++)
        {
            _wheelRest[i] = Quaternion.identity;
            if (Wheels[i] == null || wheelVisuals == null || i >= wheelVisuals.Length || wheelVisuals[i] == null) continue;
            Wheels[i].GetWorldPose(out _, out var pose);
            _wheelRest[i] = Quaternion.Inverse(pose) * wheelVisuals[i].rotation;
        }
        _chase = false; _gunWanted = false; _gunHold = 1f; _wantOut = false;
        _cruise = 0f; _gear = 1; _rpm = idleRpm; _lookYawNow = 0f; _lookPitchNow = 0f;
        _lastVelocity = Vector3.zero; _headLag = _headLagVel = Vector3.zero;
        Driving = this;
        _phase = Phase.GettingIn; _phaseT = 0f;
        if (TryGetComponent<VehicleStrike>(out var strike)) strike.Driver = p;      // who runs a man down is the man driving
        Offered = null;
        if (_audio == null) { _audio = GetComponent<CarAudio>(); if (_audio == null) _audio = gameObject.AddComponent<CarAudio>(); }
        _audio.Once("CarDoorOpen", 0.8f, true);
        _rb.isKinematic = false;
        if (_look != null) _look.Lamps(false, false, false);
        Changed?.Invoke();
    }

    /// <summary>The car's height, from its box (the builder makes the box 90 % of it, top to the roof).</summary>
    /// <summary>Height of the body, metres (the design puts the centre of gravity at a share of it).</summary>
    public float BodyHeight => CarHeight;

    float CarHeight
    {
        get
        {
            float top = 0f;
            foreach (var box in GetComponents<BoxCollider>()) if (!box.isTrigger) top = Mathf.Max(top, box.center.y + box.size.y * 0.5f);
            return top > 0f ? top : 1.4f;
        }
    }

    /// <summary>Where to shoot at this target if he is driving: the cabin. His own position plus a chest height went over the roof.</summary>
    public static bool SeatOf(Transform target, out Vector3 seat)
    {
        seat = default;
        if (Driving == null || target == null || Driving._player == null || target.root != Driving._player.root) return false;
        seat = Driving.transform.TransformPoint(Driving._look != null ? Driving._look.seatEye + Vector3.down * 0.25f : new Vector3(0f, Driving.CarHeight * 0.72f, 0f));
        return true;
    }

    /// <summary>
    /// A round that struck the car he is driving (the body stops rounds, windows do not). The collider stops at the waist and starts again at the roof: through the gap it reaches him;
    /// on the body and the roof it is stopped, and the caller marks the metal.
    /// </summary>
    public static bool TakeRound(RaycastHit hit, DamageInfo info)
    {
        if (Driving == null || Driving._player == null || !IsOwn(hit.collider)) return false;
        float y = Driving.transform.InverseTransformPoint(hit.point).y, height = Driving.CarHeight;
        if (y < height * 0.56f || y > height * 0.86f) return false;
        if (!Driving._player.TryGetComponent<Health>(out var health)) return false;
        health.ApplyDamage(info);
        return true;
    }

    /// <summary>Where the player would get out (the save puts a player who quit while driving there).</summary>
    public bool FindExit(out Vector3 at) => ExitPoint(out at);

    /// <summary>Where the player can stand beside the car, in order of preference; false if the car is hemmed in on every side.</summary>
    bool ExitPoint(out Vector3 at)
    {
        at = transform.position;
        float radius = _cc != null ? _cc.radius : 0.4f, height = _cc != null ? _cc.height : 1.7f;
        int ground = ~LayerMask.GetMask("Player", "PlayerBounds", "FirstPerson", "Vehicle", "Civilian", "Enemy");
        int solid = ~LayerMask.GetMask("Player", "PlayerBounds", "FirstPerson", "Ignore Raycast", "UI");
        float side = Mathf.Abs(exitOffset.x), along = 3.2f;
        var tries = new[]
        {
            exitOffset, new Vector3(side, 0f, exitOffset.z), new Vector3(0f, 0f, -along), new Vector3(0f, 0f, along),
            new Vector3(-side - 1f, 0f, exitOffset.z), new Vector3(side + 1f, 0f, exitOffset.z),
        };
        foreach (var offset in tries)
        {
            Vector3 p = transform.TransformPoint(offset);
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 8f, ground, QueryTriggerInteraction.Ignore)) continue;
            Vector3 feet = hit.point + Vector3.up * 0.05f;
            Vector3 low = feet + Vector3.up * (radius + 0.02f), high = feet + Vector3.up * Mathf.Max(radius + 0.02f, height - radius);
            if (Physics.CheckCapsule(low, high, radius, solid, QueryTriggerInteraction.Ignore)) continue;
            at = feet;
            return true;
        }
        return false;
    }

    /// <summary>Out: at a walk the door opens now; moving, the car brakes to a walk first.</summary>
    void AskOut()
    {
        if (!ExitPoint(out _)) return;       // hemmed in on every side: stay in the car rather than land in a wall or on the roof
        _wantOut = true;
        SetGun(false);
    }

    void BeginOut()
    {
        if (!ExitPoint(out var at)) { _wantOut = false; return; }
        _wantOut = false;
        _toPos = at;
        _phase = Phase.GettingOut; _phaseT = 0f;
        _fromPos = _camera != null ? _camera.position : transform.position;
        _fromRot = _camera != null ? _camera.rotation : transform.rotation;
        if (_audio != null) { _audio.Once("CarDoorOpen", 0.8f, true); }
    }

    /// <summary>
    /// Out at once, door animation skipped: for the open world's respawn, which moves the player somewhere else
    /// straight after. Does nothing when this car is not the one being driven.
    /// </summary>
    public void ForceOut() => FinishOut(force: true);

    void FinishOut(bool force = false)
    {
        if (Driving != this) return;
        Vector3 at = _phase == Phase.GettingOut ? _toPos : transform.TransformPoint(exitOffset);
        if (force && ExitPoint(out var found)) at = found;
        Driving = null;
        Hands = default;
        _phase = Phase.Out;
        Figure(false);
        if (TryGetComponent<VehicleStrike>(out var strike)) strike.Driver = null;
        SetTorque(0f, brakeTorque * 2f, 0f);
        if (_player != null)
        {
            _player.position = at;
            _player.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            if (_motor != null) _motor.FaceAfterSeat(transform.eulerAngles.y);
            if (_cc != null) _cc.enabled = true;
        }
        if (_viewCamera != null) _viewCamera.cullingMask = _cameraMask;
        if (_stacked != null)
            for (int i = 0; i < _stacked.Length; i++) if (_stacked[i] != null) _stacked[i].cullingMask = _stackedMasks[i];
        if (_camera != null)
        {
            _camera.SetParent(_cameraParent, false);
            _camera.localPosition = _cameraLocalPos;
            _camera.localRotation = _cameraLocalRot;
        }
        PlayerMotor.InputEnabled = true;
        if (_look != null) { _look.Door(0, 0f); _look.Lamps(false, false, false); }
        if (_audio != null && Application.isPlaying) { _audio.Switch(false); _audio.Once("CarDoorClose", 0.9f, false); }
        _engineRunning = false;
        Changed?.Invoke();
    }

    void FixedUpdate()
    {
        bool ai = Driving != this && aiDriver != null;
        if (ai && _rb.isKinematic) _rb.isKinematic = false;
        if (Driving != this && !ai)
        {
            if (SettleParked()) return;     // a parked car coming to rest on its own wheels (2026-12-26)
            // Left while it was being put back on its wheels, it hung half-turned in the air until someone got in again: nothing ran
            // here for a car with nobody in it. It is finished off, and a car left on its side is righted as a driven one is.
            if (_rightingT >= 0f || !_rb.isKinematic) StayOnWheels(Time.fixedDeltaTime);
            // Parked again only once it has stopped on its wheels: standing still for a moment in the air (dropped from the righting) is not parked.
            if (_rightingT < 0f && !_rb.isKinematic && Time.time > _wokenUntil && _rb.linearVelocity.sqrMagnitude < 0.05f && _phase == Phase.Out && OnItsWheels()) { _rb.isKinematic = true; Settled = true; }
            return;
        }
        float dt = Time.fixedDeltaTime;
        if (ai) _move = aiDriver();       // a driver of the world's own (KesarCarBrain): the same pedals and wheel, no player and no camera
        bool atWheel = ai || _phase == Phase.Seated;
        Vector2 move = atWheel && !_wantOut ? _move : Vector2.zero;      // read in Update, where the player's own movement reads it
        bool handbrake = !ai && ((_phase == Phase.Seated && (GameInput.Held(GameAction.Jump) || MobileInput.Handbrake)) || _phase != Phase.Seated);
        _speed = Vector3.Dot(_rb.linearVelocity, transform.forward);
        float planar = Mathf.Abs(_speed);
        StayOnWheels(dt);
        NoKick();
        WakeAhead();

        // A drift: the handbrake at speed. It starts quickly and lets go slowly, so a slide runs out rather than snapping straight.
        float pace = Vector3.ProjectOnPlane(_rb.linearVelocity, transform.up).magnitude;
        // It starts on the speed along the car, and goes on as long as the car is moving at all: sideways is most of a drift.
        bool wantDrift = handbrake && atWheel && (_drift > 0.2f ? pace > 3f : _speed > driftFrom);
        // a drift that goes on after the key (the design's driftSustain): while the tail is out and the throttle and steering ask for a slide
        if (!wantDrift && atWheel && design != null && design.driftSustain > 0.5f && _drift > 0.2f && pace > 4f)
        {
            float sideNow = Vector3.Dot(_rb.linearVelocity, transform.right), alongNow = Vector3.Dot(_rb.linearVelocity, transform.forward);
            float slipNow = Mathf.Abs(Mathf.Atan2(sideNow, Mathf.Max(0.1f, Mathf.Abs(alongNow))) * Mathf.Rad2Deg);
            wantDrift = slipNow > 8f || _driftTarget > 6f;
        }
        if (wantDrift && _drift <= 0.001f) _driftSpeed = pace;
        _drift = Mathf.MoveTowards(_drift, wantDrift ? 1f : 0f, dt / (wantDrift ? 0.12f : 0.65f));
        SetGrip(Mathf.Lerp(design != null ? design.rearGrip : 1.9f, driftRearGrip, _drift), Mathf.Lerp(design != null ? design.frontGrip : 1.7f, driftFrontGrip, _drift));

        // ---- pedals -----------------------------------------------------------
        float throttle = 0f, brake = 0f;
        if (_wantOut)
        {
            brake = 1f;
            if (planar < 3f) BeginOut();
        }
        else if (_gunWanted)
        {
            // Cruise: the car carries on by itself. W and S nudge it; let go, and it holds what it has.
            if (move.y > 0.05f) _cruise = Mathf.Min(topSpeed * 0.8f, _cruise + cruiseUp * move.y * dt);
            else if (move.y < -0.05f) _cruise = Mathf.Max(0f, _cruise - cruiseDown * -move.y * dt);
            float error = _cruise - _speed;
            throttle = Mathf.Clamp01(error * 0.7f);
            brake = error < -1.2f || _cruise < 0.2f ? Mathf.Clamp01(-error * 0.25f + (_cruise < 0.2f ? 0.5f : 0f)) : 0f;
            if (_speed < -0.5f) { brake = 1f; throttle = 0f; }
        }
        else if (move.y > 0.05f) { if (_speed < -0.5f) brake = move.y; else throttle = move.y; }
        else if (move.y < -0.05f) { if (_speed > 0.8f) brake = -move.y; else throttle = move.y; }
        if (Wrecked) { throttle = 0f; _cruise = 0f; }       // burnt out: it only rolls
        // A key is all or nothing: the foot takes a moment.
        _throttleNow = Mathf.MoveTowards(_throttleNow, throttle, dt * (Mathf.Abs(throttle) > Mathf.Abs(_throttleNow) ? 3.2f : 7f));
        _brakeNow = Mathf.MoveTowards(_brakeNow, brake, dt * 5f);

        // ---- engine and gears --------------------------------------------------
        bool reversing = _throttleNow < 0f || _speed < -0.5f;
        int wantGear = _gear;
        if (reversing) wantGear = 0;
        else if (_gear == 0) wantGear = 1;
        float wheelRpm = Mathf.Abs(_speed) / Mathf.Max(0.1f, frontLeft != null ? frontLeft.radius : 0.33f) * 60f / (2f * Mathf.PI);
        float ratio = _gear == 0 ? reverseGear : gears[Mathf.Clamp(_gear - 1, 0, gears.Length - 1)];
        float rpmFromWheels = wheelRpm * ratio * finalDrive;
        // The clutch slips away from a standstill, so the revs are the foot's until the wheels catch up.
        float slipRpm = idleRpm + Mathf.Abs(_throttleNow) * 2600f;
        float want = Mathf.Max(rpmFromWheels, _gear <= 1 ? slipRpm * Mathf.Clamp01(1f - rpmFromWheels / 3200f) + idleRpm * (rpmFromWheels / 3200f) : idleRpm);
        _rpm = Mathf.Clamp(Mathf.MoveTowards(_rpm, want, dt * 9000f), idleRpm, redline);
        if (!reversing && Time.time >= _shiftUntil && _gear >= 1)
        {
            if (rpmFromWheels > shiftUp && _gear < gears.Length) wantGear = _gear + 1;
            else if (rpmFromWheels < shiftDown && _gear > 1 && Mathf.Abs(_throttleNow) < 0.9f || (_gear > 1 && rpmFromWheels < shiftDown * 0.7f)) wantGear = _gear - 1;
        }
        if (wantGear != _gear)
        {
            _gear = wantGear;
            _shiftUntil = Time.time + shiftTime;
            if (_audio != null && _gear != 0 && _gear != 1) _audio.Once("CarShift", 0.32f, true);
        }
        bool shifting = Time.time < _shiftUntil;
        float curve = design != null ? design.TorqueShare(_rpm) : 0.72f + 0.28f * Mathf.Sin(Mathf.Clamp01((_rpm - 1000f) / 5000f) * Mathf.PI);
        float drive = shifting ? 0f : _throttleNow * peakTorque * curve * (_gear == 0 ? reverseGear : gears[Mathf.Clamp(_gear - 1, 0, gears.Length - 1)]) * finalDrive * 0.9f;
        float limit = reversing ? reverseSpeed : topSpeed;
        if (design != null && design.dragArea > 0f)
        {
            // air and the tyres hold it back (the design's drag area and rolling resistance); the engine is cut only near the top speed
            drive *= Mathf.Clamp01((limit - planar) / Mathf.Max(0.1f, limit * design.limiterBand));
            float resist = 0.5f * 1.225f * design.dragArea * planar * planar + design.rollingResistance * _rb.mass * 9.81f * (planar > 0.3f ? 1f : planar / 0.3f);
            if (planar > 0.05f) _rb.AddForce(-Vector3.ProjectOnPlane(_rb.linearVelocity, transform.up).normalized * resist);
        }
        else drive *= Mathf.Sqrt(Mathf.Clamp01(1f - planar / Mathf.Max(0.1f, limit)));

        // ---- steering ------------------------------------------------------------
        float speedSq = Mathf.Max(1f, planar * planar);
        float lockAngle = Mathf.Min(maxSteer, Mathf.Atan(Wheelbase * cornerGrip / speedSq) * Mathf.Rad2Deg);
        lockAngle = Mathf.Lerp(lockAngle, Mathf.Max(lockAngle, 20f), _drift);      // a slide wants the lock: the counter-steer is most of it
        // Going backwards, the front wheels turn the other way for the nose to go the way the key says.
        float steerSign = reverseTurnsAsPressed && (_speed < -0.4f || (_throttleNow < -0.05f && _speed < 0.8f)) ? -1f : 1f;
        // Backing up the lock is less: the same 36 degrees spun it round on the spot.
        if (steerSign < 0f || _speed < -0.4f) lockAngle = Mathf.Min(lockAngle, reverseLock);
        float wanted = move.x * lockAngle * steerSign;
        float time = Mathf.Abs(move.x) < 0.05f ? steerBack : steerIn;
        _steer = Mathf.MoveTowards(_steer, wanted, Mathf.Max(lockAngle, 10f) / Mathf.Max(0.02f, time) * dt);
        // The inside wheel turns more than the outer (Ackermann): it keeps the tyres from fighting at a crawl.
        float tangent = Mathf.Tan(_steer * Mathf.Deg2Rad);
        float inner = Mathf.Atan(Mathf.Abs(tangent) / (1f - Mathf.Abs(tangent) * 0.3f)) * Mathf.Rad2Deg;
        if (frontLeft != null && frontRight != null)
        {
            if (_steer >= 0f) { frontRight.steerAngle = inner; frontLeft.steerAngle = _steer; }
            else { frontLeft.steerAngle = -inner; frontRight.steerAngle = _steer; }
        }

        // ---- wheels ----------------------------------------------------------------
        float idleBrake = 0f;
        if (Mathf.Abs(_move.y) <= 0.05f && !_gunWanted)
            idleBrake = planar < 0.8f ? 1f : engineBrake;      // the engine holds it back; under walking pace, it is held still
        // In a drift the rear wheels are only dragged, or the car stops instead of sliding.
        float handbrakeTorque = !handbrake ? 0f : brakeTorque * Mathf.Lerp(1.6f, 0.02f, _drift);
        // A front-driven car still has its front wheels pulling, and all of them are free of the idle brake.
        SetTorque(drive, Mathf.Max(_brakeNow, _drift > 0.1f ? 0f : idleBrake) * brakeTorque, handbrakeTorque);

        // Held still: wheel friction alone lets a stopped car creep.
        bool holdStill = (idleBrake >= 1f || (_gunWanted && _cruise < 0.2f)) && planar < 0.35f;
        if (holdStill && atWheel) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; }

        AntiRoll(frontLeft, frontRight);
        AntiRoll(rearLeft, rearRight);
        _rb.AddForce(-transform.up * downforce * _rb.linearVelocity.magnitude);

        // ---- the car doing what the wheels ask -----------------------------------
        int grounded = 0; float scrub = 0f;
        foreach (var w in Wheels)
        {
            if (w == null || !w.GetGroundHit(out var hit)) continue;
            grounded++;
            scrub = Mathf.Max(scrub, Mathf.Abs(hit.sidewaysSlip) * 1.1f, Mathf.Abs(hit.forwardSlip) * 0.9f);
        }
        _scrub = Mathf.Clamp01((scrub - 0.3f) * 1.5f);
        if (grounded >= 3)
        {
            Vector3 velocity = _rb.linearVelocity;
            float sideways = Vector3.Dot(velocity, transform.right);
            float now = Vector3.Dot(_rb.angularVelocity, transform.up);
            // The turn the front wheels ask for; under the handbrake at a crawl nothing helps.
            float asked = _speed * tangent / Wheelbase;
            float most = cornerGrip / Mathf.Max(3f, planar);
            asked = Mathf.Clamp(asked, -most, most);
            float yawGain = yawAssist, slideGain = slideAssist;
            if (_drift > 0.01f)
            {
                // The slide itself. Tyres on their own either grip or spin, so it is flown: the nose held at an angle inside the path, the path bent towards the nose, the speed let down slowly.
                                float along = Vector3.Dot(velocity, transform.forward);
                float slip = pace > 1.5f ? Mathf.Atan2(sideways, Mathf.Max(0.1f, along)) * Mathf.Rad2Deg : 0f;
                float aim = -move.x * driftAngle;
                if (design != null && design.driftSustain > 0.5f)
                {
                    // The angle asked for: the handbrake swings the tail out; after it the throttle holds the slide, steering into it widens it and
                    // counter-steering (steering the way the tail went) narrows it, so a slide is held with throttle and counter-steer, and let go of
                    // it comes back to grip. Before, the steering key alone set the angle, so a counter-steer flipped the slide and spun the car.
                    float side = Mathf.Abs(slip) > 2f ? Mathf.Sign(slip) : (Mathf.Abs(move.x) > 0.05f ? -Mathf.Sign(move.x) : 0f);
                    float counter = Mathf.Clamp01(move.x * side), into = Mathf.Clamp01(-move.x * side), gas = Mathf.Clamp01(move.y);
                    _driftTarget = handbrake ? driftAngle * Mathf.Clamp(0.7f + design.driftInto * into - design.driftCounter * counter, 0.2f, 1.2f)
                                             : driftAngle * Mathf.Clamp01(design.driftThrottleAngle * gas + design.driftInto * into - design.driftCounter * counter);
                    aim = side * Mathf.Min(_driftTarget, 60f);
                }
                float bend = Mathf.Clamp(sideways * 1.8f, -driftBend, driftBend);
                _rb.AddForce(-transform.right * bend * _drift, ForceMode.Acceleration);
                float pathTurn = pace > 1f ? -bend / pace : 0f;
                float flown = pathTurn - (aim - slip) * Mathf.Deg2Rad * 3f;
                asked = Mathf.Lerp(asked, Mathf.Clamp(flown, -3f, 3f), _drift);
                // The speed: only down, slowly.
                _driftSpeed = Mathf.Max(0f, _driftSpeed - (move.y > 0.05f ? driftLossOnThrottle : driftLoss) * dt);
                if (pace > 0.5f) _rb.AddForce(velocity / pace * Mathf.Clamp((_driftSpeed - pace) * 5f, -8f, 13f) * _drift, ForceMode.Acceleration);
                yawGain = Mathf.Lerp(yawAssist, 9f, _drift);
                slideGain = slideAssist * (1f - _drift);
            }
            if (!(handbrake && _drift < 0.05f && _phase == Phase.Seated))
            {
                _rb.AddTorque(transform.up * (asked - now) * yawGain, ForceMode.Acceleration);
                // A slide bled off when gripping. With a design that asks for it, the force acts where the tyres meet the road, under the
                // centre of gravity, so the body leans into a corner as a car's does (at the centre of gravity it leaned 0.4 deg: KS-CARBASE).
                if (design != null && design.assistAtRoad)
                    _rb.AddForceAtPosition(-transform.right * sideways * slideGain * _rb.mass, _rb.worldCenterOfMass - transform.up * (BodyHeight * design.comHeight), ForceMode.Force);
                else _rb.AddForce(-transform.right * sideways * slideGain, ForceMode.Acceleration);
            }
            // What it loses to the tyres in a slide it does not also lose to the road going straight.
        }
        _displaySteer = steerSign * _steer;
        _scrub = Mathf.Max(_scrub, _drift * Mathf.Clamp01(planar / 12f));
    }

    // ---- coming to rest when parked (Ishaan's play-test 2026-12-25, the car floating over the road) ------------------------------------
    // A parked car is kinematic, so it never settled: the Kesar builder put the starter car at the terrain height + 0.4 m and it hung there,
    // every tyre 35-37 cm off the road (KS-CARBASE 2026-12-26), until someone drove it. Now a parked car that has not come to rest waits
    // until the road under all four wheels is loaded (so it can never drop through a tile that is not there yet), is put on it (the plane
    // through the four road points, each wheel at its spring's rest), and then lets physics settle it on its springs for a moment before
    // it is parked again. Nothing is lowered by hand: where it rests is where its own suspension holds it over the road.
    /// <summary>Whether the parked car has come to rest on its wheels (false until the road under it is loaded and it has settled).</summary>
    public bool Settled { get; private set; }
    /// <summary>How the last settle went, for the logs and checks.</summary>
    public string SettleReport { get; private set; } = "";
    float _settleFrom = -1f, _nextGroundLook;
    readonly RaycastHit[] _settleHits = new RaycastHit[12];

    /// <summary>Puts the car down parked at a place (local coordinates): kinematic, not yet settled; it settles once the road is there.</summary>
    public void PlaceParked(Vector3 local, Quaternion rotation)
    {
        if (Driving == this) return;
        _rb.isKinematic = true; transform.SetPositionAndRotation(local, rotation); Physics.SyncTransforms();
        Settled = false; _settleFrom = -1f; _nextGroundLook = 0f;
    }

    /// <summary>True while the car is settling (the parked branch does nothing else then).</summary>
    bool SettleParked()
    {
        if (Settled || Wrecked || _rightingT >= 0f) return false;
        if (_settleFrom >= 0f)
        {
            float t = Time.time - _settleFrom; int on = 0; foreach (var w in Wheels) if (w != null && w.isGrounded) on++;
            bool still = _rb.linearVelocity.sqrMagnitude < 0.0025f && _rb.angularVelocity.sqrMagnitude < 0.0025f;
            if ((t > 0.6f && still && on == 4) || t > 3f)
            {
                _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.isKinematic = true; Settled = true; _settleFrom = -1f;
                SettleReport += $"; settled in {t:0.00} s, {on} wheels on the ground{(on < 4 ? " (timed out)" : "")}";
            }
            return true;
        }
        if (!_rb.isKinematic || Time.time < _nextGroundLook) return false;
        _nextGroundLook = Time.time + 0.5f;
        // the road under each wheel, from the loaded colliders (not the terrain height): a wheel with nothing under it waits for its tile
        var pts = new Vector3[4]; float lift = 0f; int n = 0; var cols = Wheels;
        for (int i = 0; i < 4; i++)
        {
            var w = cols[i]; if (w == null) return false;
            Vector3 anchor = w.transform.TransformPoint(w.center); float r = w.radius * Mathf.Abs(w.transform.lossyScale.y);
            if (!RoadBelow(anchor + Vector3.up * 1.2f, 4f, out var road)) { SettleReport = $"waiting for the road under the {(i < 2 ? "front" : "rear")} {(i % 2 == 0 ? "left" : "right")} wheel"; return false; }
            pts[i] = road; float rest = road.y + r + w.suspensionDistance * (1f - w.suspensionSpring.targetPosition);
            lift += rest - anchor.y; n++;
        }
        // the plane of the four road points: the car's up is its normal, its heading kept
        Vector3 up = Vector3.Cross(pts[3] - pts[0], pts[2] - pts[1]).normalized; if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
        if (Vector3.Dot(up, Vector3.up) < 0.85f) up = Vector3.up;     // steeper than about 32 degrees: not a road, stay level and let physics have it
        var fwd = Vector3.ProjectOnPlane(transform.forward, up).normalized;
        float before = transform.position.y;
        transform.SetPositionAndRotation(transform.position + Vector3.up * (lift / n), Quaternion.LookRotation(fwd, up)); Physics.SyncTransforms();
        // a second pass after the tilt, so each anchor meets its own point
        lift = 0f; for (int i = 0; i < 4; i++) { var w = cols[i]; Vector3 anchor = w.transform.TransformPoint(w.center); float r = w.radius * Mathf.Abs(w.transform.lossyScale.y); lift += pts[i].y + r + w.suspensionDistance * (1f - w.suspensionSpring.targetPosition) - anchor.y; }
        transform.position += Vector3.up * (lift / 4f); Physics.SyncTransforms();
        SettleReport = $"placed on the road {transform.position.y - before:+0.00;-0.00} m, tilt {Vector3.Angle(up, Vector3.up):0.0} deg";
        _rb.isKinematic = false; _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _settleFrom = Time.time;
        SetTorque(0f, brakeTorque, brakeTorque);      // parked: the brakes on while it settles
        return true;
    }

    /// <summary>The highest solid, non-person, non-car surface under a point within a reach.</summary>
    bool RoadBelow(Vector3 from, float reach, out Vector3 point)
    {
        point = default; float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(from, Vector3.down, _settleHits, reach, ~0, QueryTriggerInteraction.Ignore);
        int vehicle = LayerMask.NameToLayer("Vehicle"), player = LayerMask.NameToLayer("Player"), enemy = LayerMask.NameToLayer("Enemy"), civ = LayerMask.NameToLayer("Civilian");
        for (int i = 0; i < n; i++)
        {
            var c = _settleHits[i].collider; int l = c.gameObject.layer;
            if (c.attachedRigidbody == _rb || l == vehicle || l == player || l == enemy || l == civ) continue;
            if (_settleHits[i].point.y > best) { best = _settleHits[i].point.y; point = _settleHits[i].point; }
        }
        return n > 0 && !float.IsNegativeInfinity(best);
    }

    bool OnItsWheels()
    {
        int grounded = 0;
        foreach (var w in Wheels) if (w != null && w.isGrounded) grounded++;
        return grounded >= 3;
    }

    void SetGrip(float rear, float front)
    {
        if (Mathf.Abs(rear - _rearGripNow) < 0.005f && Mathf.Abs(front - _frontGripNow) < 0.005f) return;
        if (rearLeft == null || rearRight == null || frontLeft == null || frontRight == null) return;
        _rearGripNow = rear; _frontGripNow = front;
        var s = rearLeft.sidewaysFriction; s.stiffness = rear; rearLeft.sidewaysFriction = s;
        s = rearRight.sidewaysFriction; s.stiffness = rear; rearRight.sidewaysFriction = s;
        s = frontLeft.sidewaysFriction; s.stiffness = front; frontLeft.sidewaysFriction = s;
        s = frontRight.sidewaysFriction; s.stiffness = front; frontRight.sidewaysFriction = s;
    }

    /// <summary>
    /// Never on its roof. Leaning past what any slope in the town asks, it is pulled upright and its roll is calmed; lying over anyway (a ramp, a crash), it is put back on its wheels after a moment. Nobody can get out of a car on its roof, and that
    /// is a death with nothing to do about it.
    /// </summary>
    void StayOnWheels(float dt)
    {
        if (_rightingT >= 0f)
        {
            _rightingT += dt / 0.55f;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_rightingT));
            Quaternion upright = Quaternion.Euler(0f, _rightFrom.eulerAngles.y, 0f);
            _rb.MoveRotation(Quaternion.Slerp(_rightFrom, upright, t));
            _rb.MovePosition(Vector3.Lerp(_rightAt, _rightAt + Vector3.up * 1.1f, Mathf.Sin(t * Mathf.PI * 0.5f)));
            if (_rightingT >= 1f) { _rightingT = -1f; _rb.isKinematic = false; _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; }
            return;
        }
        float lean = Vector3.Angle(transform.up, Vector3.up);
        if (lean > leanFrom)
        {
            Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
            if (axis.sqrMagnitude > 1e-4f) _rb.AddTorque(axis.normalized * (lean - leanFrom) * Mathf.Deg2Rad * leanPull, ForceMode.Acceleration);
            // Its rate of going over, taken away at any lean past the slopes.
            Vector3 w = transform.InverseTransformDirection(_rb.angularVelocity);
            w.x = Mathf.Clamp(w.x, -1.5f, 1.5f); w.z = Mathf.Clamp(w.z, -1.5f, 1.5f);
            _rb.angularVelocity = transform.TransformDirection(w);
        }
        _overTime = lean > 65f ? _overTime + dt : 0f;
        if (_overTime >= rightAfter && _rb.linearVelocity.magnitude < 4f)
        {
            _overTime = 0f;
            _rightFrom = transform.rotation;
            _rightAt = transform.position;
            _rightingT = 0f;
            _rb.isKinematic = true;
        }
    }

    /// <summary>
    /// A wheel's one ray meeting the sharp edge of a kerb or a road's draped mesh hands the spring a step, and the car is flung up off a
    /// bump no bigger than a brick (his "bounces"). With three wheels or more on the ground, the car may not rise faster than a real one
    /// taking a kerb at speed: the rest of the kick is taken away. A jump (wheels in the air) is left alone.
    /// </summary>
    void NoKick()
    {
        if (_rb.isKinematic) return;
        int grounded = 0;
        foreach (var w in Wheels) if (w != null && w.isGrounded) grounded++;
        if (grounded < 3) return;
        Vector3 v = _rb.linearVelocity;
        float up = Vector3.Dot(v, transform.up);
        if (up > MaxRise) _rb.linearVelocity = v - transform.up * (up - MaxRise);
    }

    static readonly Collider[] Ahead = new Collider[16];

    /// <summary>
    /// Loose props (drums, crates, chairs) rest kinematic until struck, and a car meeting one at rest met an immovable body for that
    /// step: it stopped dead, then the prop woke and moved (his "sticks"). Those just ahead of the car's path are woken a moment before it arrives;
    /// a lamp or sign pole only when the car is closing on it at its break speed (LooseProp.StruckBy), or it stands.
    /// </summary>
    void WakeAhead()
    {
        Vector3 v = _rb.linearVelocity;
        float speed = v.magnitude;
        if (speed < 1f) return;
        // A traffic car about to be hit becomes a physics car the step before: hit as it rode its route, it was a wall (TrafficCar.Crash).
        if (_rb.SweepTest(v / speed, out var ahead, speed * Time.fixedDeltaTime * 3f + 0.3f, QueryTriggerInteraction.Ignore)
            && ahead.collider.GetComponentInParent<TrafficCar>() is TrafficCar traffic) traffic.Crash();
        // a parked car about to be hit wakes the same way (2026-12-26, KS-IMPACT): kinematic, it took the blow like a wall and never moved
        if (ahead.collider != null && ahead.collider.attachedRigidbody != _rb && ahead.collider.GetComponentInParent<DrivableCar>() is DrivableCar parked) parked.Wake();
        Vector3 at = _rb.position + transform.up * 0.6f + v / speed * (CarLength * 0.5f + speed * 0.12f);
        int n = Physics.OverlapSphereNonAlloc(at, 1.6f, Ahead, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var prop = Ahead[i] != null ? Ahead[i].GetComponentInParent<LooseProp>() : null;
            if (prop != null) prop.StruckBy(Vector3.Dot(v, (prop.transform.position - _rb.position).normalized));
        }
    }

    /// <summary>A parked car about to be struck becomes a physics car (brakes still on) and parks again once it has stopped.</summary>
    public void Wake()
    {
        if (Driving == this || aiDriver != null || !_rb.isKinematic || !Settled) return;
        _rb.isKinematic = false; _wokenUntil = Time.time + 1f;
    }
    [System.NonSerialized] float _wokenUntil = -1f;

    float CarLength => _look != null && _look.wheelbase > 0.5f ? _look.wheelbase + 1.6f : 4.4f;

    /// <summary>Metres a second the body may rise while on its wheels.</summary>
    const float MaxRise = 1.6f;

    float Wheelbase => _look != null && _look.wheelbase > 0.5f ? _look.wheelbase : 2.7f;

    void SetTorque(float motor, float brake, float handbrake)
    {
        if (rearLeft == null || frontLeft == null) return;
        float rear = driven == Driven.Rear ? motor * 0.5f : driven == Driven.All ? motor * 0.25f : 0f;
        float front = driven == Driven.Front ? motor * 0.5f : driven == Driven.All ? motor * 0.25f : 0f;
        rearLeft.motorTorque = rearRight.motorTorque = rear;
        frontLeft.motorTorque = frontRight.motorTorque = front;
        frontLeft.brakeTorque = frontRight.brakeTorque = brake;
        rearLeft.brakeTorque = rearRight.brakeTorque = Mathf.Max(brake * rearBrakeShare, handbrake);
    }

    void AntiRoll(WheelCollider l, WheelCollider r)
    {
        if (l == null || r == null) return;
        float tl = 1f, tr = 1f;
        bool gl = l.GetGroundHit(out var hl), gr = r.GetGroundHit(out var hr);
        if (gl) tl = (-l.transform.InverseTransformPoint(hl.point).y - l.radius) / l.suspensionDistance;
        if (gr) tr = (-r.transform.InverseTransformPoint(hr.point).y - r.radius) / r.suspensionDistance;
        float f = (tl - tr) * antiRoll;
        if (gl) _rb.AddForceAtPosition(l.transform.up * -f, l.transform.position);
        if (gr) _rb.AddForceAtPosition(r.transform.up * f, r.transform.position);
    }

    /// <summary>
    /// The player's own movement input, keys, pad and touch alike. The Move action could not be read here: its keys are separate buttons
    /// (GameInput.Bind), so reading it as a Vector2 threw on every held key, in FixedUpdate, and the car took no input at all.
    /// </summary>
    Vector2 ReadMove()
    {
        if (Autopilot != null) return Autopilot();
        if (_motor != null) return _motor.ReadMoveInput();
        return MobileInput.Active ? MobileInput.Move : GameInput.PadMove;
    }

    /// <summary>Knocks against anything but the ground (relative speed at least 2.5 m/s, the contact not underneath), counted for every
    /// car, driven or not: the drive proof reports them. The last one says what it was.</summary>
    [System.NonSerialized] public int Knocks; [System.NonSerialized] public string LastKnock = "";
    /// <summary>The last knock's speed (m/s) and point, for the crash checks (a crash that never happened must not pass as one survived).</summary>
    [System.NonSerialized] public float LastKnockSpeed; [System.NonSerialized] public Vector3 LastKnockPoint;
    /// <summary>The chase or seat view, for the checks (the C key's own switch; <see cref="ChaseView"/> reads it).</summary>
    public void SetChaseView(bool chase) { if (_phase == Phase.Seated && chase != _chase) SetView(chase); }

    void OnCollisionEnter(Collision c)
    {
        float hard = c.relativeVelocity.magnitude;
        if (hard >= 2.5f && c.contactCount > 0 && Vector3.Dot(c.GetContact(0).normal, Vector3.up) < 0.6f) { Knocks++; LastKnock = $"{c.collider.transform.root.name}/{c.collider.name} at {hard:0.0} m/s"; LastKnockSpeed = hard; LastKnockPoint = c.GetContact(0).point; }
        if (Driving != this) return;
        if (hard < 2.5f) return;
        if (_audio != null) _audio.Once(hard > 8f ? "CarCrash_1" : "CarCrash_0", Mathf.Clamp01(hard / 14f), !_chase);
        if (_motor != null) _motor.AddShake(Mathf.Clamp01(hard / 18f));
        if (hard > 11f && !TryGetComponent<VehicleDamage>(out _) && TryGetComponent<CarGlass>(out var glass) && c.contactCount > 0) glass.Crash(c.GetContact(0).point, hard);   // with the damage authority the glass is its
    }

    void LateUpdate()
    {
        // Wheel meshes follow their colliders; a parked car's stay as they are.
        if (!_rb.isKinematic)
        {
            var cols = Wheels;
            for (int i = 0; i < 4; i++)
            {
                if (cols[i] == null || wheelVisuals == null || i >= wheelVisuals.Length || wheelVisuals[i] == null) continue;
                cols[i].GetWorldPose(out var pos, out var rot);
                wheelVisuals[i].SetPositionAndRotation(pos, _wheelRest != null ? rot * _wheelRest[i] : rot);
            }
        }
        if (Driving != this || _camera == null) return;
        float dt = Time.deltaTime;

        // ---- the sequence: door open, into the seat, door shut, engine ----------------
        if (_phase == Phase.GettingIn || _phase == Phase.GettingOut) { _phaseT += dt; }
        if (_phase == Phase.GettingIn)
        {
            if (_look != null) _look.Door(0, _phaseT < 0.42f ? _phaseT / 0.3f : 1f - (_phaseT - 0.42f) / 0.3f);
            if (!_engineRunning && _phaseT >= 0.62f)
            {
                _engineRunning = true;
                if (_audio != null) { _audio.Once("CarDoorClose", 0.9f, true); _audio.Once("CarStart", 0.9f, true); _audio.Switch(true); }
            }
            if (_phaseT >= 0.8f) { _phase = Phase.Seated; if (_look != null) _look.Door(0, 0f); }
        }
        else if (_phase == Phase.GettingOut)
        {
            if (_look != null) _look.Door(0, Mathf.Clamp01(_phaseT / 0.28f));
            if (_phaseT >= 0.55f) { FinishOut(); return; }
        }
        _gunHold = Mathf.MoveTowards(_gunHold, _gunWanted ? 0f : 1f, dt / Mathf.Max(0.05f, gunRaise));

        // ---- the sound and the dash, from the physics --------------------------------
        bool inside = !_chase;
        if (_audio != null) _audio.Drive(_rpm, Mathf.Abs(_throttleNow), Mathf.Abs(_speed), _scrub, inside, dt);
        // The wheel in his hands goes the way the key says; only the road wheels swap, backing up.
        float turn = _displaySteer * steerRatio;
        if (_figure != null) _figure.WheelTurn = turn;
        if (_look != null)
        {
            _look.Dash(turn, Kmh, _rpm);
            _look.Lamps(_brakeNow > 0.05f, _gear == 0 && _speed < 0.2f && Mathf.Abs(_throttleNow) > 0.01f, false);
        }
        Exhaust();
        TyreMarks();

        if (_player != null) _player.position = transform.position + Vector3.up * 0.3f;

        // ---- the view --------------------------------------------------------------
        if (_chase && _phase == Phase.Seated) { ChaseCamera(dt); Hands = default; return; }
        SeatCamera(dt, turn);
    }

    void SeatCamera(float dt, float turn)
    {
        // The head: what the look turned it by, recoil and shake from the motor.
        Vector3 kick = Vector3.zero;
        if (_motor != null && Time.timeScale > 0f && !OverlayPanel.AnyOpenThisFrame)
        {
            Vector2 delta = _motor.SeatLook(out kick);
            if (delta.sqrMagnitude > 1e-5f) _lastLookAt = Time.time;
            _lookYawNow = Mathf.Clamp(_lookYawNow + delta.x, -lookYaw, lookYaw);
            _lookPitchNow = Mathf.Clamp(_lookPitchNow - delta.y * (_motor.InvertLook ? -1f : 1f), -lookUp, lookDown);
        }
        // Gun down and moving, the eyes go back to the road.
        if (!_gunWanted && Mathf.Abs(_speed) > 3f && Time.time - _lastLookAt > lookReturnAfter)
        {
            float back = 1f - Mathf.Exp(-3f * dt);
            _lookYawNow = Mathf.Lerp(_lookYawNow, 0f, back);
            _lookPitchNow = Mathf.Lerp(_lookPitchNow, 0f, back);
        }

        // The car's motion reaches the head, softened: its heading whole, a share of its pitch and roll. Whole, every kerb rocked the view.
        Quaternion full = transform.rotation;
        Quaternion level = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Quaternion seat = Quaternion.Slerp(level, full, 0.55f);

        // The head sways against what the car is doing, sits back under power, nods under brakes, leans out of a turn.
        Vector3 velocity = _rb.linearVelocity;
        Vector3 accel = dt > 0f ? (velocity - _lastVelocity) / dt : Vector3.zero;
        _lastVelocity = velocity;
        Vector3 localAccel = transform.InverseTransformDirection(accel);
        Vector3 lagTarget = new Vector3(Mathf.Clamp(-localAccel.x * 0.007f, -0.05f, 0.05f), Mathf.Clamp(-localAccel.y * 0.006f, -0.035f, 0.035f), Mathf.Clamp(-localAccel.z * 0.008f, -0.05f, 0.05f));
        _headLag = Vector3.SmoothDamp(_headLag, lagTarget, ref _headLagVel, 0.12f, 2f, dt);

        Vector3 eyeLocal = _look != null ? _look.seatEye : new Vector3(-0.38f, CarHeight * 0.85f, 0f);
        // Turning the head moves it: looking round the pillar, the eyes lean with it.
        float yawRad = _lookYawNow * Mathf.Deg2Rad;
        eyeLocal += new Vector3(Mathf.Sin(yawRad) * 0.07f, 0f, (1f - Mathf.Cos(yawRad)) * -0.03f);
        eyeLocal += _headLag;

        Vector3 eye = transform.TransformPoint(eyeLocal);
        // Into the turn a little, as anyone looks where the car is going. Not with the gun up: the aim is his.
        float into = _gunWanted ? 0f : _displaySteer * 0.3f;
        Quaternion view = seat * Quaternion.Euler(seatTilt + _lookPitchNow + kick.x, _lookYawNow + into + kick.y, kick.z);

        if (_phase == Phase.GettingIn)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_phaseT / 0.62f));
            _camera.SetPositionAndRotation(Vector3.Lerp(_fromPos, eye, t), Quaternion.Slerp(_fromRot, view, t));
        }
        else if (_phase == Phase.GettingOut)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_phaseT / 0.55f));
            Vector3 stand = _toPos + Vector3.up * (_cc != null ? _cc.height * 0.9f : 1.5f);
            _camera.SetPositionAndRotation(Vector3.Lerp(eye, stand, t), Quaternion.Slerp(view, level, t));
        }
        else
            _camera.SetPositionAndRotation(eye, view);

        Hands = new HandsOnWheel { hold = _phase == Phase.Seated || _phaseT > 0.3f ? _gunHold : 0f, turn = turn, eye = eye, car = full, look = _look };
    }

    void ChaseCamera(float dt)
    {
        // Chase camera: fixed to the car's place, its heading easing after the car's, level whatever the car's roll and pitch.
        _camYaw = Mathf.SmoothDampAngle(_camYaw, transform.eulerAngles.y, ref _camYawVel, cameraTurnTime);
        Quaternion heading = Quaternion.Euler(0f, _camYaw, 0f);
        Vector3 pivot = transform.position + Vector3.up * cameraPivot;
        Vector3 away = heading * cameraOffset + Vector3.up * (-cameraPivot);
        float full = away.magnitude;
        // Never through a wall: in at once when something is in the way, out again slowly.
        int solid = ~LayerMask.GetMask("Vehicle", "Player", "PlayerBounds", "FirstPerson", "Enemy", "Civilian", "Ignore Raycast", "UI");
        float free = Physics.SphereCast(pivot, 0.25f, away / full, out var hit, full, solid, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.5f, hit.distance - 0.2f) : full;
        _camDistance = free < _camDistance ? free : Mathf.MoveTowards(_camDistance, free, full / 0.6f * dt);
        _camera.position = pivot + away / full * _camDistance;
        Vector3 look = pivot + heading * Vector3.forward * 5f;
        _camera.rotation = Quaternion.LookRotation(look - _camera.position);
    }

    /// <summary>A thin smoke at the pipe under throttle, and sand kicked up by the rear tyres. One particle system each, made when first driven.</summary>
    void Exhaust()
    {
        if (_look == null || _phase != Phase.Seated) return;
        if (_smoke == null)
        {
            var mat = Resources.Load<Material>("Car/Dust");
            if (mat == null) return;
            _smoke = MakePuffs("Exhaust", mat, 18, 0.5f, new Color(0.45f, 0.45f, 0.45f, 0.08f), 0.08f, 0.5f);
            _smoke.transform.SetLocalPositionAndRotation(_look.exhaust, Quaternion.LookRotation(Vector3.back));
            _dust = MakePuffs("Dust", mat, 60, 1.5f, new Color(0.72f, 0.6f, 0.44f, 0.16f), 0.5f, 2.2f);
            _dust.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.08f, -_look.wheelbase * 0.5f), Quaternion.LookRotation(Vector3.up));
        }
        var se = _smoke.emission;
        se.rateOverTime = Mathf.Abs(_throttleNow) * 16f + 2f;
        var de = _dust.emission;
        float kick = Mathf.Clamp01(Mathf.Abs(_speed) / 18f) * 6f + _scrub * 34f;
        de.rateOverTime = kick;
    }

    /// <summary>Black lines where the rear tyres are scrubbing: a trail lying on the ground from each. They fade by themselves.</summary>
    void TyreMarks()
    {
        if (_phase != Phase.Seated || rearLeft == null || rearRight == null) return;
        if (_markL == null)
        {
            var mat = Resources.Load<Material>("Car/Skid");
            if (mat == null) return;
            _markL = MakeMark(rearLeft, mat); _markR = MakeMark(rearRight, mat);
        }
        Mark(_markL, rearLeft); Mark(_markR, rearRight);
    }

    TrailRenderer MakeMark(WheelCollider wheel, Material mat)
    {
        var go = new GameObject("TyreMark");
        go.transform.SetParent(transform, false);
        var t = go.AddComponent<TrailRenderer>();
        t.sharedMaterial = mat; t.time = 16f; t.widthMultiplier = 0.2f; t.minVertexDistance = 0.18f; t.alignment = LineAlignment.TransformZ;
        t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.receiveShadows = false; t.emitting = false;
        t.numCapVertices = 0; t.autodestruct = false;
        return t;
    }

    void Mark(TrailRenderer t, WheelCollider wheel)
    {
        bool down = wheel.GetGroundHit(out var hit);
        bool on = down && _scrub > 0.28f && Mathf.Abs(_speed) > 2f;
        if (down)
        {
            t.transform.position = hit.point + hit.normal * 0.025f;
            t.transform.rotation = Quaternion.LookRotation(hit.normal, transform.forward);
        }
        if (t.emitting != on) t.emitting = on;
    }

    ParticleSystem MakePuffs(string name, Material mat, int max, float life, Color colour, float size0, float size1)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max; main.startLifetime = life; main.startSpeed = 0.5f; main.startSize = size0; main.startColor = colour;
        main.playOnAwake = true; main.loop = true;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1.4f, 0.05f, 0.1f);
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(size1 / Mathf.Max(0.01f, size0), AnimationCurve.Linear(0f, 0.25f, 1f, 1f));
        var col = ps.colorOverLifetime; col.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = fade;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }
}
