using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The 22 finished Kesar buildings on one street, for Ishaan's single test run (2026-12-16). Keeps the street light while
/// they roam: lamps, price tickets and the joined-parts bookkeeping work only around the player. N and B step to the next
/// or the previous building's door, with its name on the screen. Built only by StreetSetScene; holds no static state.
/// </summary>
public class StreetSet : MonoBehaviour
{
    [System.Serializable] public class House
    {
        public string id, title;
        public Transform root;
        [Tooltip("The whole plot, in the world.")] public Bounds plot;
        [Tooltip("Where N and B put the player, and which way they look.")] public Vector3 door; public float yaw;
        [HideInInspector] public List<GameObject> tickets = new List<GameObject>();
    }
    public List<House> houses = new List<House>();
    public Light[] lamps = new Light[0];
    public CharacterController body;
    public KiranaProtoController controller;
    public PropInteractor hands;
    public KiranaProtoGame game;
    [Tooltip("The nearest lamps that burn at once.")] public int lampsLit = 8;
    [Tooltip("Price tickets show within this distance of a building, in metres.")] public float ticketRange = 12f;

    public int At { get; private set; }
    float _next, _until; bool _found; RectTransform _plate; TextMeshProUGUI _text;
    readonly List<(float d, Light l)> _order = new List<(float, Light)>();

    void Start()
    {
        var root = KesarUI.Canvas(transform, "StreetCanvas", 3); var box = KesarUI.Box(root, "Street"); _plate = box.rectTransform;
        UIKit.Anchor(_plate, 0.5f, 1f, 0.5f, 1f); _plate.pivot = new Vector2(0.5f, 1f); _plate.anchoredPosition = new Vector2(0f, -24f);
        UIKit.Row(box, 0f, new RectOffset(18, 18, 10, 10), TextAnchor.MiddleCenter);
        var fit = box.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        _text = KesarUI.Text(_plate, "Text", "", KesarUI.Role.Body); _text.textWrappingMode = TextWrappingModes.NoWrap;
        At = Nearest(); Say(12f);
    }

    int Nearest()
    {
        int best = 0; float d = float.MaxValue; var p = body.transform.position;
        for (int i = 0; i < houses.Count; i++) { float q = houses[i].plot.SqrDistance(p); if (q < d) { d = q; best = i; } }
        return best;
    }

    void Say(float seconds)
    {
        _text.text = $"{At + 1} / {houses.Count}   {houses[At].title}      <color={KesarUI.Hex(KesarUI.Mint)}>[N]</color> Next      <color={KesarUI.Hex(KesarUI.Mint)}>[B]</color> Back";
        _plate.gameObject.SetActive(true); _until = Time.unscaledTime + seconds;
    }

    public void Go(int i)
    {
        At = (i % houses.Count + houses.Count) % houses.Count; var h = houses[At]; if (hands) hands.ReleaseHeld();
        body.enabled = false; body.transform.position = h.door; if (controller) controller.SetLook(h.yaw, 0f); body.enabled = true; Physics.SyncTransforms(); _next = 0f; Say(6f);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !game.UI.AnyScreenOpen) { if (kb.nKey.wasPressedThisFrame) Go(At + 1); else if (kb.bKey.wasPressedThisFrame) Go(At - 1); }
        if (Time.unscaledTime > _until && _plate.gameObject.activeSelf) _plate.gameObject.SetActive(false);
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.25f;
        if (!_found && Time.frameCount > 2)
        {
            _found = true;                                                        // the tickets are made by the signs at start
            foreach (var h in houses) foreach (var c in h.root.GetComponentsInChildren<Canvas>(true)) if (c.name.StartsWith("Tickets_")) h.tickets.Add(c.gameObject);
        }
        var p = body.transform.position; int now = Nearest();
        if (now != At && houses[now].plot.SqrDistance(p) < 1f) { At = now; Say(4f); }
        foreach (var h in houses) { bool on = h.plot.SqrDistance(p) < ticketRange * ticketRange; foreach (var t in h.tickets) if (t && t.activeSelf != on) t.SetActive(on); }
        _order.Clear();
        foreach (var l in lamps) { var d = l.transform.position - p; d.y = (d.y - 1.9f) * 2.5f; _order.Add((d.sqrMagnitude, l)); }       // the lamps of the player's own storey first
        _order.Sort((a, b) => a.d.CompareTo(b.d));
        for (int i = 0; i < _order.Count; i++) { bool on = i < lampsLit && _order[i].d < 400f; if (_order[i].l.enabled != on) _order[i].l.enabled = on; }
    }
}
