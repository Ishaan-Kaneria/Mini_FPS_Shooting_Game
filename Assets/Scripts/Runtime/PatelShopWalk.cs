using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Building 1 test scene's hands (Ishaan's brief 2026-12-15: roam, grab and take everything as in the real game), on
/// top of the approved kirana shop. The shop, its basket, till, storage and dashboard are <see cref="KiranaProtoGame"/>
/// unchanged; this adds doors, drawers and lids (E), carrying and throwing real objects (G, F) with the game's own
/// <see cref="PropInteractor"/>, and keeps the physical object and the shop's ledger telling the same story: a unit that
/// was taken has no body left, one put back stands at its shelf place, and goods carried out by hand count as unpaid.
/// Prompts use the approved Kesar UI. Built only by PatelShopScene; holds no static state.
/// </summary>
[DefaultExecutionOrder(-20)]                                        // after the reach checks, before the shop notices an exit
public class PatelShopWalk : MonoBehaviour
{
    public KiranaProtoGame game;
    public PropInteractor hands;
    public CharacterController body;
    public Transform eye;
    [Tooltip("How far E reaches for a door, drawer or lid, in metres from the eye.")]
    public float doorReach = 2.2f;
    [Tooltip("Frames a second asked for while this scene plays (the laptop runs hot).")]
    public int frameRate = 60;

    class Good { public ShopTarget target; public PhysicsProp prop; public Collider[] solid; public Vector3 pos; public Quaternion rot; public bool present = true; }
    readonly List<Good> _goods = new List<Good>();
    readonly Dictionary<PhysicsProp, Good> _byProp = new Dictionary<PhysicsProp, Good>();
    readonly RaycastHit[] _hits = new RaycastHit[32];
    RectTransform _plate; TextMeshProUGUI _text; CanvasGroup _group;
    Vector3 _start; Quaternion _facing;
    float _hintUntil; int _oldRate;

    public string PromptText { get; private set; } = "";
    public InspectionDoor AimedDoor { get; private set; }
    public PhysicsProp AimedProp { get; private set; }

    void OnEnable() { _oldRate = Application.targetFrameRate; Application.targetFrameRate = frameRate; }
    void OnDisable()
    {
        if (hands) hands.ReleaseHeld();
        Application.targetFrameRate = _oldRate;
    }

    void Awake() { hands.externalInput = true; _start = body.transform.position; _facing = body.transform.rotation; }

    void Start()
    {
        foreach (var t in game.Targets)
        {
            if (t.kind != ShopTarget.Kind.ShelfSlot && t.kind != ShopTarget.Kind.Household) continue;
            var g = new Good { target = t, prop = t.GetComponent<PhysicsProp>(), pos = t.transform.position, rot = t.transform.rotation };
            g.solid = System.Array.FindAll(t.GetComponents<Collider>(), c => !c.isTrigger);
            _goods.Add(g);
            if (g.prop) _byProp[g.prop] = g;
        }
        game.Ledger.Changed += OnLedger;
        Sync();
        var root = KesarUI.Canvas(transform, "HandsCanvas", 4);
        var box = KesarUI.Box(root, "Hands");
        _plate = box.rectTransform;
        UIKit.Anchor(_plate, 0.5f, 0f, 0.5f, 0f); _plate.pivot = new Vector2(0.5f, 0f); _plate.anchoredPosition = new Vector2(0f, 168f);
        UIKit.Row(box, 0f, new RectOffset(18, 18, 10, 10), TextAnchor.MiddleCenter);
        var fit = box.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _text = KesarUI.Text(_plate, "Text", "", KesarUI.Role.Body);
        _text.textWrappingMode = TextWrappingModes.NoWrap;
        _plate.gameObject.SetActive(false);
        _hintUntil = Time.unscaledTime + 12f;
    }

    void OnDestroy() { if (game && game.Ledger != null) game.Ledger.Changed -= OnLedger; }
    void OnLedger(string _) => Sync();

    /// <summary>Gives every unit the body its ledger says it has.</summary>
    void Sync()
    {
        foreach (var g in _goods)
        {
            bool present = g.target.kind == ShopTarget.Kind.ShelfSlot ? (game.Ledger.SlotOf(g.target.targetId)?.count ?? 0) >= g.target.capacity        // a column's body is its front unit, the first to go
                                                                      : game.Ledger.FixtureOf(g.target.targetId)?.present ?? false;
            if (present == g.present) continue;
            g.present = present;
            if (g.prop)
            {
                if (hands.HeldProp == g.prop) hands.ReleaseHeld();
                g.prop.Sleep();                                                  // at rest at its own place, for when it is put back
                g.target.transform.SetPositionAndRotation(g.pos, g.rot);
            }
            foreach (var c in g.solid) c.enabled = present;
        }
        Physics.SyncTransforms();
    }

    static string Key(string k) => $"<color={KesarUI.Hex(KesarUI.Mint)}>[{k}]</color>";
    string Name(PhysicsProp p) => _byProp.TryGetValue(p, out var g) ? g.target.label.StartsWith("your ") ? g.target.label.Substring(5) : g.target.label : p.spec.id;

    void Update()
    {
        var held = hands.HeldProp;
        if (held && _byProp.TryGetValue(held, out var good) && good.target.kind == ShopTarget.Kind.ShelfSlot && !game.InsideShop(body.transform.position))
            CarriedOut(good);
        if (body.transform.position.y < -4f) Return();

        AimedDoor = null; AimedProp = null;
        if (game.UI.AnyScreenOpen) { Show(""); return; }
        Aim();
        held = hands.HeldProp;
        string shop = game.interactor.Target ? game.PromptFor(game.interactor.Target, out _) : "";
        var door = shop.Length == 0 && !held ? AimedDoor : null;
        var prop = held ? null : AimedProp;

        string line = "";
        if (held) line = $"{Key("G")} Put down {Name(held)}      {Key("F")} Throw";
        else if (door) line = door.locked ? door.Prompt : $"{Key(E)} {DoorWords(door)}";
        else if (prop) line = prop.spec.mass <= hands.carryMax ? $"{Key("G")} Hold {Name(prop)}" : $"{Name(prop)}: too heavy to lift";
        if (line.Length > 0) _hintUntil = Mathf.Min(_hintUntil, Time.unscaledTime + 4f);
        else if (Time.unscaledTime < _hintUntil)
            line = $"{Key(E)} Open, take      {Key("G")} Hold      {Key("F")} Throw      {Key("Tab")} Dashboard      {Key("H")} Help";
        Show(line);

        var kb = Keyboard.current;
        if (door && GameInput.Pressed(GameAction.Interact)) door.Toggle();
        if (kb == null) return;
        if (kb.gKey.wasPressedThisFrame && (held || (prop && prop.spec.mass <= hands.carryMax))) hands.ToggleCarry();
        else if (kb.fKey.wasPressedThisFrame && held) hands.ReleaseHeld(true);
    }

    static string E { get { var k = InputPrompts.For(GameAction.Interact); return string.IsNullOrEmpty(k) ? "E" : k; } }
    public static string DoorWords(InspectionDoor d) => d.name.Contains("_drawer_") ? (d.IsOpen ? "Close drawer" : "Open drawer") : d.Prompt;

    void Show(string line)
    {
        PromptText = line;
        if (!_plate) return;
        if (_plate.gameObject.activeSelf != line.Length > 0) _plate.gameObject.SetActive(line.Length > 0);
        if (line.Length > 0 && _text.text != line) _text.text = line;
    }

    /// <summary>The first solid thing the eye meets that is neither the player nor what they hold.</summary>
    void Aim()
    {
        int n = Physics.RaycastNonAlloc(eye.position, eye.forward, _hits, doorReach, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; Collider hit = null;
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            if (_hits[i].distance >= best || c.transform.IsChildOf(body.transform)) continue;
            if (hands.HeldProp && c.transform.IsChildOf(hands.HeldProp.transform)) continue;
            best = _hits[i].distance; hit = c;
        }
        if (!hit) return;
        AimedProp = hit.GetComponentInParent<PhysicsProp>();
        if (!AimedProp) AimedDoor = hit.GetComponentInParent<InspectionDoor>();
    }

    /// <summary>Walking out with goods in the hands is the same as walking out with them in the bag: they join the bill
    /// as unpaid, and the shop's own exit rule (which runs right after this) marks them as taken out.</summary>
    void CarriedOut(Good g)
    {
        bool wasInside = game.PlayerInside;
        string r = game.Ledger.TakeFromSlot(System.Guid.NewGuid().ToString("N"), g.target.targetId);
        if (!r.StartsWith("ok")) return;
        if (!wasInside) game.Ledger.ExitShop(g.target.shopId);                 // picked up outside: there is no exit left to notice it
    }

    void Return()
    {
        hands.ReleaseHeld();
        body.enabled = false; body.transform.SetPositionAndRotation(_start, _facing); body.enabled = true;
        Physics.SyncTransforms();
    }
}
