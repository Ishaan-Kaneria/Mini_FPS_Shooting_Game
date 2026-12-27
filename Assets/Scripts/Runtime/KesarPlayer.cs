using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the player can do in Kesar for now, beside walking (<see cref="PlayerMotor"/>): open and close doors, pause, quit. Works with
/// a touchpad alone: the pointer looks, Shift by itself runs forward, a double tap on W keeps walking, and the arrow keys look
/// too. It draws nothing: the screens, the prompt and the messages belong to the interface (<see cref="KesarScreens"/>), which listens to
/// <see cref="Started"/>, <see cref="Toasted"/> and <see cref="PromptText"/>, and holds the player still with <see cref="Hold"/> while a screen is open.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
[DefaultExecutionOrder(20)]
public sealed class KesarPlayer : MonoBehaviour, KesarInteract.ISource
{
    public Camera eye;
    [Tooltip("Arm's length for a door, metres from the eye.")] public float doorReach = 2.2f;
    [Tooltip("For a wide gate or a shutter.")] public float gateReach = 2.8f;

    /// <summary>The look-speed file of the builds before 2026-12-27; KesarSettings reads it once and keeps its own.</summary>
    [Serializable] internal class Kept { public float look = 1f; }

    PlayerMotor _motor; float _baseLook, _lastForward = -9f; bool _paused, _inputWas = true;
    readonly RaycastHit[] _hits = new RaycastHit[24];

    /// <summary>The player is in the world (after its own start): the interface attaches here.</summary>
    public static event Action<KesarPlayer> Started;
    /// <summary>A line to say to the player, and for how many seconds.</summary>
    public event Action<string, float> Toasted;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Started = null; }

    public PlayerMotor Motor => _motor;
    public bool Paused => _paused;
    /// <summary>A screen of the interface is over the world: no key reaches the player.</summary>
    public bool Held { get; private set; }
    public string PromptText { get; private set; } = "";
    /// <summary>The player's look speed (1 = as tuned). KesarSettings keeps it.</summary>
    public float LookSpeed { get => _baseLook > 0f ? _motor.sensitivity / _baseLook : 1f; set => _motor.sensitivity = _baseLook * Mathf.Clamp(value, 0.2f, 4f); }
    /// <summary>Two taps on forward keep walking (the touchpad rule); the player can turn it off.</summary>
    public bool TapToWalkOn { get; set; } = true;

    void Awake()
    {
        DrivableCar.ExternalInteract = true;   // one resolver owns E in Kesar
        _motor = GetComponent<PlayerMotor>(); _baseLook = _motor.sensitivity;
        // its own copy of the keys: the arrows look (W A S D walk), so the keyboard alone can do both
        var c = Instantiate(_motor.controls ? _motor.controls : ControlSettings.CreateDefault());
        c.moveForward = c.moveBack = c.moveLeft = c.moveRight = KeyCode.None;
        c.lookLeft = KeyCode.LeftArrow; c.lookRight = KeyCode.RightArrow; c.lookUp = KeyCode.UpArrow; c.lookDown = KeyCode.DownArrow;
        // Kesar's action profile (M0): G grab, F throw, R put back, only here; the main game keeps G bomb, F item, and its keys are never changed
        c.bomb = c.useItem = c.reload = KeyCode.None; c.grab = KeyCode.G; c.throwKey = KeyCode.F; c.putBack = KeyCode.R; c.horn = KeyCode.H;
        c.altCrouch = KeyCode.None;   // C is the view key on foot as in a car (PT-1b); Left Ctrl still crouches
        c.sprintDrivesForward = true; c.sprintByDoubleTap = false; _motor.controls = c;
        if (KesarCarLocator.Enabled && !GetComponent<KesarCarLocator>()) gameObject.AddComponent<KesarCarLocator>();   // temporary (2026-12-25): -kesarDevTools
        _motor.keyboardYawSpeed = 110f; _motor.keyboardPitchSpeed = 70f;
    }

    void Start()
    {
        VehicleStrike.LegacyDamage = false;   // in Kesar a car hurts only through lane G's decision (VehicleStrike.LegacyDamage)
        if (KesarCombatRules.Current.active) KesarHitTarget.Attach(gameObject, KesarBodyRole.Player);   // PT-1b: off until approved
        if (!GetComponent<PlayerBody>() && !GetComponent<KesarPlayerBody>()) gameObject.AddComponent<KesarPlayerBody>();   // PT-1b: the player's own body
        KesarVehicle.ClaimStarter();    // the starter car becomes VEH-000001, the player's (2026-12-26); the session's record until ITEM-006 saves it
        if (TryGetComponent<KesarEntity>(out var me) || (me = gameObject.AddComponent<KesarEntity>())) me.Assign(KesarEntity.Player);
        SaloonSkin.Mount(this);     // the Horizon exterior on the starter Saloon, when its files are beside the player (2026-12-26)
        Started?.Invoke(this);
    }

    void OnDestroy() { Time.timeScale = 1f; PlayerMotor.InputEnabled = true; DrivableCar.ExternalInteract = false; }

    void Update()
    {
        if (Held || _paused) { PromptText = ""; return; }
        // NPC-012 (proposed): the player's horn, H in a car; people ahead hear it through KesarVehicles.Honked (NPC-011)
        if (DrivableCar.Driving != null && DrivableCar.Driving.Seated && GameInput.Pressed(GameAction.Horn, _motor ? _motor.controls : null)) KesarVehicles.Honk(DrivableCar.Driving);

        var keys = _motor.controls;
        if (TapToWalkOn && ControlSettings.Pressed(keys.altForward)) { bool twice = Time.unscaledTime - _lastForward < 0.35f; _lastForward = Time.unscaledTime; _motor.AutoForward = twice && !_motor.AutoForward; }
        if (ControlSettings.Pressed(keys.altBack)) _motor.AutoForward = false;

        PromptText = ""; if (KesarSave.Placing) return;
        var jobs = KesarJobs.Instance;
        if (jobs && jobs.EndingShown) return;
        // one resolver for every use (doors, deliveries, the chai, the ending): it shows the best one and one press does that one
        var r = Interact; r.Resolve(); var key = InputPrompts.For(GameAction.Interact, keys); PromptText = r.PromptLine(string.IsNullOrEmpty(key) ? "E" : key);
        if (GameInput.Pressed(GameAction.Interact)) r.Press();
    }

    KesarInteract _interact;
    /// <summary>The player's resolver (added with the player; the doors are this component's own candidates).</summary>
    public KesarInteract Interact { get { if (!_interact) { _interact = GetComponent<KesarInteract>() ?? gameObject.AddComponent<KesarInteract>(); _interact.Add(this); } return _interact; } }

    /// <summary>The door, gate, shutter or cupboard in aim, as a candidate: a locked one says so and cannot be used.</summary>
    public void Gather(KesarInteract who, List<KesarInteract.Candidate> into)
    {
        // the car beside you, or the one you sit in (M1): E gets in, E gets out; the car itself leaves E to this resolver
        var car = DrivableCar.Driving ?? DrivableCar.Offered;
        if (car)
        {
            bool inIt = DrivableCar.Driving == car;
            if (!inIt || car.Seated) into.Add(new KesarInteract.Candidate { kind = KesarInteract.Kind.Car, target = "car/" + car.name, prompt = inIt ? "Get out" : "Drive", distance = Vector3.Distance(eye.transform.position, car.transform.position),
                visible = true, inReach = true, priority = inIt ? KesarInteract.JobPriority + 10 : KesarInteract.CarPriority, act = () => { if (inIt) car.Leave(); else car.Enter(); } });
            if (inIt) return;   // in the seat nothing else is in reach
        }
        var door = Aimed(); if (!door) return; var b = door.GetComponentInParent<KesarBuilding>();
        into.Add(new KesarInteract.Candidate { kind = KesarInteract.Kind.Door, target = (b ? b.id : "") + "/" + door.name, prompt = door.Prompt, distance = Vector3.Distance(eye.transform.position, door.transform.position),
            visible = true, inReach = true, priority = KesarInteract.DoorPriority, reason = door.locked ? "locked" : "", showWhenUnavailable = true, act = () => Use(door) });
    }

    public void Use(InspectionDoor door) { var pb = GetComponent<KesarPlayerBody>(); if (pb && pb.Arms) pb.Arms.Hold("door", 0.5f); door.Toggle(); var au = KesarAudio.Instance; if (au) au.Door(door, door.IsOpen); if (KesarBuildings.Instance) KesarBuildings.Instance.Remember(door); if (KesarSave.Instance) KesarSave.Instance.DoorUsed(); }

    /// <summary>The door, gate, shutter or cupboard in view and in reach; the first solid thing in the way blocks it.</summary>
    public InspectionDoor Aimed()
    {
        if (!eye) return null;
        int n = Physics.RaycastNonAlloc(new Ray(eye.transform.position, eye.transform.forward), _hits, gateReach, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; Collider c = null;
        for (int i = 0; i < n; i++) { var h = _hits[i]; if (h.distance >= best || h.collider.transform.IsChildOf(transform)) continue; best = h.distance; c = h.collider; }
        var d = c ? c.GetComponentInParent<InspectionDoor>() : null; if (!d) return null;
        bool wide = d.kind == InspectionDoor.Kind.Roll || d.kind == InspectionDoor.Kind.Slide || c.bounds.size.x > 1.8f || c.bounds.size.z > 1.8f;
        return best <= (wide ? gateReach : doorReach) ? d : null;
    }

    /// <summary>The Esc pause: stops the world clock (TIME-005) and saves.</summary>
    public void Pause(bool on)
    {
        _paused = on; if (KesarClock.Instance) KesarClock.Instance.Paused = on;   // TIME-005
        Hold(on); if (on && KesarSave.Instance) KesarSave.Instance.Save();
    }

    /// <summary>Holds the player while a screen is open: no input, a free pointer, and with one player in the world nothing moves. The world
    /// clock is not touched here: only the Esc pause stops it (TIME-005).</summary>
    public void Hold(bool on)
    {
        if (on != Held)
        {
            Held = on; _motor.AutoForward = false;
            // the seat turns the walker's input off itself: it goes back to what it was, not to on
            if (on) { _inputWas = PlayerMotor.InputEnabled; PlayerMotor.InputEnabled = false; } else PlayerMotor.InputEnabled = _inputWas || DrivableCar.Driving == null;
        }
        Time.timeScale = on && NetSession.PlayerCount <= 1 ? 0f : 1f; _motor.SetCursorLocked(!on);
    }

    public void Quit()
    {
        Pause(false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>The last line said (tests).</summary>
    public string LastToast { get; private set; } = "";
    public void Toast(string s, float seconds = 2.5f) { LastToast = s; Toasted?.Invoke(s, seconds); }
    /// <summary>Whether the interface is drawn (the review pictures hide it).</summary>
    public bool ScreenShown { get => KesarScreens.Shown; set => KesarScreens.Shown = value; }
}
