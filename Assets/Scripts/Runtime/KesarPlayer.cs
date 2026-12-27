using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// What the player can do in Kesar for now, beside walking (<see cref="PlayerMotor"/>): open and close doors, pause, quit. Works with
/// a touchpad alone: the pointer looks, Shift by itself runs forward, a double tap on W keeps walking, and the arrow keys look
/// too. No weapons, people or money yet. Look speed is kept in the Kesar save folder, not in the game's settings.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
[DefaultExecutionOrder(20)]
public sealed class KesarPlayer : MonoBehaviour, KesarInteract.ISource
{
    public Camera eye;
    [Tooltip("Arm's length for a door, metres from the eye.")] public float doorReach = 2.2f;
    [Tooltip("For a wide gate or a shutter.")] public float gateReach = 2.8f;

    [System.Serializable] class Kept { public float look = 1f; }

    PlayerMotor _motor; float _look = 1f, _baseLook, _lastForward = -9f; bool _paused;
    Canvas _canvas; TextMeshProUGUI _saved, _time; RectTransform _menu, _ask, _promptPlate, _dot; TextMeshProUGUI _prompt, _toast; float _toastUntil;
    readonly RaycastHit[] _hits = new RaycastHit[24];
    static string File_ => Path.Combine(KesarWorld.SaveFolder, "kesar_settings.json");

    public bool Paused => _paused;
    public string PromptText { get; private set; } = "";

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
        try { if (File.Exists(File_)) _look = Mathf.Clamp(JsonUtility.FromJson<Kept>(File.ReadAllText(File_)).look, 0.2f, 4f); } catch { _look = 1f; }
        _motor.sensitivity = _baseLook * _look;
        VehicleStrike.LegacyDamage = false;   // in Kesar a car hurts only through lane G's decision (VehicleStrike.LegacyDamage)
        if (KesarCombatRules.Current.active) KesarHitTarget.Attach(gameObject, KesarBodyRole.Player);   // PT-1b: off until approved
        if (!GetComponent<PlayerBody>() && !GetComponent<KesarPlayerBody>()) gameObject.AddComponent<KesarPlayerBody>();   // PT-1b: the player's own body
        KesarVehicle.ClaimStarter();    // the starter car becomes VEH-000001, the player's (2026-12-26); the session's record until ITEM-006 saves it
        if (TryGetComponent<KesarEntity>(out var me) || (me = gameObject.AddComponent<KesarEntity>())) me.Assign(KesarEntity.Player);
        SaloonSkin.Mount(this);     // the Horizon exterior on the starter Saloon, when its files are beside the player (2026-12-26)
        BuildScreen(); Toast("W A S D walk    Shift run    E use    Esc pause    F1 help", 8f);
    }

    void OnDestroy() { Time.timeScale = 1f; PlayerMotor.InputEnabled = true; DrivableCar.ExternalInteract = false; }

    void Update()
    {
        if (GameInput.KeyPressed(KeyCode.Escape) || GameInput.PadPressed(GameAction.Pause)) { if (_ask && _ask.gameObject.activeSelf) Ask(false); else Pause(!_paused); }
        if (_paused && _saved && KesarSave.Instance) _saved.text = KesarSave.Instance.Writing ? "Saving" : KesarSave.Instance.Status;
        if (_paused && _time && KesarClock.Instance) _time.text = $"{KesarClock.Instance.Line}    a day is {KesarClock.Instance.DayMinutes:0} min";
        if (_toast) _toast.gameObject.SetActive(Time.unscaledTime < _toastUntil && !_paused);
        if (_paused) { PromptText = ""; _promptPlate.gameObject.SetActive(false); return; }
        // NPC-012 (proposed): the player's horn, H in a car; people ahead hear it through KesarVehicles.Honked (NPC-011)
        if (DrivableCar.Driving != null && DrivableCar.Driving.Seated && GameInput.Pressed(GameAction.Horn, _motor ? _motor.controls : null)) KesarVehicles.Honk(DrivableCar.Driving);

        if (GameInput.KeyPressed(KeyCode.W)) { bool twice = Time.unscaledTime - _lastForward < 0.35f; _lastForward = Time.unscaledTime; _motor.AutoForward = twice && !_motor.AutoForward; }
        if (GameInput.KeyPressed(KeyCode.S)) _motor.AutoForward = false;

        if (KesarSave.Placing) { PromptText = ""; _promptPlate.gameObject.SetActive(false); return; }
        PromptText = "";
        var jobs = KesarJobs.Instance;
        if (jobs && jobs.EndingShown) { _promptPlate.gameObject.SetActive(false); return; }
        // one resolver for every use (doors, deliveries, the chai, the ending): it shows the best one and one press does that one
        var r = Interact; r.Resolve(); var key = InputPrompts.For(GameAction.Interact); PromptText = r.PromptLine(string.IsNullOrEmpty(key) ? "E" : key);
        if (GameInput.Pressed(GameAction.Interact)) r.Press();
        if (_promptPlate) { _promptPlate.gameObject.SetActive(PromptText.Length > 0); if (PromptText.Length > 0) _prompt.text = PromptText; }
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

    public void Pause(bool on)
    {
        _paused = on; if (KesarClock.Instance) KesarClock.Instance.Paused = on;   // TIME-005
        PlayerMotor.InputEnabled = !on; Time.timeScale = on ? 0f : 1f; _motor.AutoForward = false;
        _motor.SetCursorLocked(!on); if (_menu) _menu.gameObject.SetActive(on); if (_ask) _ask.gameObject.SetActive(false); if (on && KesarSave.Instance) KesarSave.Instance.Save();
        if (!on && KesarAudio.Instance) KesarAudio.Instance.Keep();
        if (!on) try { File.WriteAllText(File_, JsonUtility.ToJson(new Kept { look = _look })); } catch (IOException e) { Debug.LogWarning("[Kesar] look speed not kept: " + e.Message); }
    }

    /// <summary>The question before starting again from home; the pause menu waits behind it.</summary>
    void Ask(bool on) { _ask.gameObject.SetActive(on); _menu.gameObject.SetActive(!on); }

    void FromHome() { Pause(false); if (KesarSave.Instance.StartFromHome()) Toast("You are at home again. Your old save is kept in the backups folder.", 8f); }

    public void Quit()
    {
        Pause(false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>The last line shown (tests).</summary>
    public string LastToast { get; private set; } = "";
    public void Toast(string s, float seconds = 2.5f) { LastToast = s; if (!_toast) return; _toast.text = s; _toastUntil = Time.unscaledTime + seconds; }
    public bool ScreenShown { get => _canvas && _canvas.enabled; set { if (_canvas) _canvas.enabled = value; } }

    void BuildScreen()
    {
        if (!FindAnyObjectByType<EventSystem>()) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform.parent, false);
        var go = new GameObject("Kesar screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _canvas = go.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 40;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)go.transform;

        var dot = UIKit.Panel(root, "Dot", UIKit.PanelTone.Raised); _dot = dot.rectTransform; dot.color = new Color(1, 1, 1, 0.75f);
        UIKit.Anchor(_dot, 0.5f, 0.5f, 0.5f, 0.5f); _dot.sizeDelta = new Vector2(6, 6);

        var pp = UIKit.Panel(root, "Prompt", UIKit.PanelTone.Hud); _promptPlate = pp.rectTransform;
        UIKit.Anchor(_promptPlate, 0.5f, 0.42f, 0.5f, 0.42f); pp.color = new Color(0.06f, 0.06f, 0.07f, 0.82f);
        UIKit.Row(pp, 0f, new RectOffset(18, 18, 8, 8), TextAnchor.MiddleCenter);
        var fit = pp.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _prompt = UIKit.Text(_promptPlate, "Text", "", UIKit.TextRole.Body, null, true); _prompt.color = Color.white; _prompt.textWrappingMode = TextWrappingModes.NoWrap;
        _promptPlate.gameObject.SetActive(false);

        _toast = UIKit.Text(root, "Toast", "", UIKit.TextRole.Body, null, true);
        UIKit.Anchor(_toast.rectTransform, 0.5f, 0.12f, 0.5f, 0.12f); _toast.alignment = TextAlignmentOptions.Center; _toast.rectTransform.sizeDelta = new Vector2(1500, 40);

        var m = UIKit.Panel(root, "Pause", UIKit.PanelTone.Panel); _menu = m.rectTransform;
        UIKit.Anchor(_menu, 0.5f, 0.5f, 0.5f, 0.5f); _menu.sizeDelta = new Vector2(560, (KesarSave.Instance ? 500 : 400) + (KesarAudio.Instance ? 390 : 0) + (KesarClock.Instance ? 170 : 0));
        var col = UIKit.Column(m, 18f, new RectOffset(40, 40, 34, 34)); col.childControlHeight = true; col.childForceExpandHeight = false;
        UIKit.Text(_menu, "Title", "Paused", UIKit.TextRole.Heading);
        UIKit.Button(_menu, "Resume", "Back to Kesar", FlatButton.Variant.Primary).onClick.AddListener(() => Pause(false));
        var clock = KesarClock.Instance;
        if (clock)
        {
            // the world clock (TIME-001): the time, and the host's day length from the rule's presets
            _time = UIKit.Text(_menu, "Time", clock.Line, UIKit.TextRole.Caption);
            if (NetSession.IsAuthority)
            {
                var b = UIKit.Button(_menu, "DayLength", "Day length"); var label = b.GetComponentInChildren<TextMeshProUGUI>();
                void Show() { if (label) label.text = $"Day length: {clock.DayMinutes:0} min"; }
                // the weather (lane B, experimental): "By the hour" or one of the presets
                var wb = UIKit.Button(_menu, "Weather", "Weather"); var wl = wb.GetComponentInChildren<TextMeshProUGUI>();
                if (wl) wl.text = "Weather: " + KesarWeather.DisplayName(KesarWeather.Selected);
                wb.onClick.AddListener(() => { var n = KesarWeather.Cycle(); if (wl) wl.text = "Weather: " + n; });
                Show(); b.onClick.AddListener(() => { var p = KesarClock.Presets; int i = System.Array.FindIndex(p, x => System.Math.Abs(x - clock.DayMinutes) < 0.01); clock.SetDayMinutes(p[(i + 1) % p.Length]); Show(); });
            }
        }
        UIKit.Text(_menu, "LookLabel", "Look speed", UIKit.TextRole.Caption);
        var row = UIKit.Rect(_menu, "Look"); UIKit.Size(row, height: 44f);
        var slider = UIKit.Slider(row, "LookSpeed", 0.2f, 4f, out var value); slider.value = _look; value.text = _look.ToString("0.0");
        slider.onValueChanged.AddListener(v => { _look = v; _motor.sensitivity = _baseLook * v; value.text = v.ToString("0.0"); });
        var au = KesarAudio.Instance;
        if (au)
        {
            // the player's sound levels (M0): kept in the Kesar save folder when the menu closes
            void Level(string label, System.Func<float> get, System.Action<float> set)
            {
                UIKit.Text(_menu, label + "Label", label, UIKit.TextRole.Caption); var r = UIKit.Rect(_menu, label); UIKit.Size(r, height: 36f);
                var sl = UIKit.Slider(r, label + "Level", 0f, 1f, out var shown); sl.value = get(); shown.text = Mathf.RoundToInt(get() * 100) + "%";
                sl.onValueChanged.AddListener(v => { set(v); au.Set(au.L); shown.text = Mathf.RoundToInt(v * 100) + "%"; });
            }
            Level("Sound", () => au.L.master, v => au.L.master = v); Level("Effects", () => au.L.effects, v => au.L.effects = v);
            Level("Ambience", () => au.L.ambience, v => au.L.ambience = v); Level("Music", () => au.L.music, v => au.L.music = v);
            UIKit.Button(_menu, "TestSound", "Test sound").onClick.AddListener(() => au.Cue("pay_coins"));
        }
        if (KesarSave.Instance) UIKit.Button(_menu, "Home", "Start from home").onClick.AddListener(() => Ask(true));
        UIKit.Button(_menu, "Quit", KesarSave.Instance ? "Save and quit" : "Quit").onClick.AddListener(Quit);
        if (KesarSave.Instance) _saved = UIKit.Text(_menu, "Saved", "", UIKit.TextRole.Caption);
        _menu.gameObject.SetActive(false);

        var q = UIKit.Panel(root, "Start from home", UIKit.PanelTone.Panel); _ask = q.rectTransform; UIKit.Anchor(_ask, 0.5f, 0.5f, 0.5f, 0.5f); _ask.sizeDelta = new Vector2(620, 330);
        var qc = UIKit.Column(q, 18f, new RectOffset(40, 40, 34, 34)); qc.childControlHeight = true; qc.childForceExpandHeight = false;
        UIKit.Text(_ask, "Title", "Start again from home?", UIKit.TextRole.Heading);
        var why = UIKit.Text(_ask, "Why", "You go back to the family home, and every door is as it was at the beginning. Your save as it is now is kept as a backup.", UIKit.TextRole.Body); why.textWrappingMode = TextWrappingModes.Normal;
        UIKit.Button(_ask, "Keep", "Keep playing", FlatButton.Variant.Primary).onClick.AddListener(() => Ask(false));
        UIKit.Button(_ask, "Yes", "Start from home").onClick.AddListener(FromHome);
        _ask.gameObject.SetActive(false);
    }
}
