using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LIFE-008, delivery jobs: the one owner of job progress in the Kesar demo. The design (which jobs, where, pay, texts) is data, read from
/// Resources/KesarJobs.json or the file given with -kesarJobs; without one there are no jobs and nothing here runs. The player collects at the
/// pickup point and hands over at the delivery point with the use key, only at that point, on the same floor, facing in and with a clear line to it;
/// its prompt takes the place of a door prompt there. Nothing expires and nothing fails. Progress lives in Kesar's save (<see cref="KesarSave.Jobs"/>),
/// the pay in its credits (<see cref="KesarCredits"/>, ECON-004) under the delivery's own id, both in the same save, so quitting at any moment
/// continues the same job and pays it once.
/// </summary>
[DefaultExecutionOrder(30)]
public sealed class KesarJobs : MonoBehaviour
{
    // ---------------------------------------------------------------- the design (same shape as the job design's jobs.json)
    [Serializable] public class Point { public double[] at; public float floor_y, facing_deg; public string where; }
    [Serializable] public class Place { public string slot, name, street; public Point point; }
    [Serializable] public class Texts { public string offer, collect_prompt, collected, deliver_prompt, delivered; }
    [Serializable] public class Job { public string id, title, hint; public int order, pay; public bool essential; public Place pickup, dropoff; public Texts texts; }
    [Serializable] public class Item { public string id, name, prompt, bought, refused; public int price; public Point point; }
    [Serializable] public class Ending { public string[] available_after; public Point point; public string prompt, text, screen_title, screen_body; }
    [Serializable] public class Intro { public string to, text; }
    [Serializable] public class Rules { public float radius_m = 1f, floor_tolerance_m = 0.3f, facing_within_deg = 75f, clear_line_to_height_m = 1f; }
    [Serializable] public class Design { public int version; public Intro intro; public Job[] jobs; public Item shop_item; public Ending ending; public Rules interaction; public bool optional_jobs = true; }

    public const string ToPickup = "to_pickup", Carrying = "carrying", ToHome = "to_home";

    public static KesarJobs Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    public Design D { get; private set; }
    public string Source { get; private set; } = "";
    /// <summary>The prompt of the point in reach, or empty. <see cref="KesarPlayer"/> shows it instead of a door's.</summary>
    public string Prompt { get; private set; } = "";
    public Job Current => D?.jobs.FirstOrDefault(j => j.id == J.current);
    public bool EndingShown => _end && _end.gameObject.activeSelf;

    SaveV2.Jobs J => KesarSave.Instance ? KesarSave.Instance.Jobs : _spare ??= new SaveV2.Jobs();
    SaveV2.Jobs _spare;
    KesarPlayer _player; CharacterController _cc; Camera _eye; Action _use;
    TextMeshProUGUI _cardTitle, _cardBody, _cardCredits, _markerText, _endBody; RectTransform _card, _marker, _end;
    readonly Dictionary<string, float> _toldAt = new Dictionary<string, float>();

    /// <summary>The design: the -kesarJobs file if given, else the one shipped in Resources. Null when there is none.</summary>
    public static Design Load(out string from)
    {
        from = ""; string text = null; var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-kesarJobs"); if (i >= 0 && i + 1 < a.Length && File.Exists(a[i + 1])) { text = File.ReadAllText(a[i + 1]); from = a[i + 1]; }
        if (text == null) { var t = Resources.Load<TextAsset>("KesarJobs"); if (t) { text = t.text; from = "Resources/KesarJobs.json"; } }
        if (text == null) return null;
        var d = JsonUtility.FromJson<Design>(text); if (d?.jobs == null || d.jobs.Length == 0) return null;
        d.interaction ??= new Rules(); d.jobs = d.jobs.OrderBy(j => j.order).ToArray(); return d;
    }

    void Awake()
    {
        D = Load(out var from); Source = from; if (D == null) { enabled = false; return; }
        Instance = this; _player = GetComponent<KesarPlayer>(); _cc = GetComponent<CharacterController>(); _eye = _player ? _player.eye : Camera.main;
    }

    void OnDestroy() { KesarCredits.Changed -= Show; if (Instance == this) Instance = null; }

    void Start()
    {
        if (D == null) return; Build();
        Show();   // a new game begins in Update, once the player is placed
    }

    /// <summary>A new game: the first job, waiting at its shop, and Ba's line.</summary>
    public void Begin() { J.current = Shipped().First().id; J.stage = ToPickup; Show(); if (D.intro != null && _player) _player.Toast(D.intro.text, 10f); Changed(); }

    IEnumerable<Job> Shipped() => D.jobs.Where(j => j.essential || D.optional_jobs);
    bool EssentialsDone => D.jobs.Where(j => j.essential).All(j => J.done.Contains(j.id));

    void Changed() { Show(); if (KesarSave.Instance) { KesarSave.Instance.MoneyChanged++; KesarSave.Instance.Soon(); } }

    void Update()
    {
        Prompt = ""; _use = null;
        // a new game (the first start, or Start from home): the first job again
        if (D != null && J.current == "" && J.stage == "" && J.done.Count == 0 && !J.finished && !KesarSave.Placing) Begin();
        if (D == null || KesarSave.Placing || (_player && _player.Paused)) { Marker(null); return; }
        if (EndingShown) { if (GameInput.Pressed(GameAction.Interact) || GameInput.KeyPressed(KeyCode.Return)) CloseEnding(); Marker(null); return; }
        var job = Current;
        if (job != null && (J.stage == ToPickup || J.stage == ToHome)) Offer(job.pickup.point, job.texts.collect_prompt, () => Collect(job));
        if (job != null && J.stage == Carrying) Offer(job.dropoff.point, job.texts.deliver_prompt, () => Deliver(job));
        if (EssentialsDone && !J.finished && D.ending != null) Offer(D.ending.point, D.ending.prompt, Finish);
        if (D.shop_item != null && D.shop_item.point != null) Offer(D.shop_item.point, D.shop_item.prompt, Buy);
        if (Prompt == "") Elsewhere(job);
        Marker(Target());
    }

    /// <summary>Called by <see cref="KesarPlayer"/> on the use key while <see cref="Prompt"/> is set; the press is used once.</summary>
    public void Press() { var u = _use; _use = null; Prompt = ""; u?.Invoke(); }

    void Offer(Point p, string prompt, Action use) { if (Prompt == "" && At(p)) { Prompt = prompt; _use = use; } }

    /// <summary>LIFE-008: at the point, on the same floor, facing in and with nothing solid between the eye and it.</summary>
    public bool At(Point p) => Why(p) == "";

    /// <summary>Why a point gives no prompt here ("" when it does): too far, another floor, facing away, or something in the way.</summary>
    public string Why(Point p)
    {
        if (p?.at == null || p.at.Length < 3 || !_cc) return "no point"; var r = D.interaction;
        Vector3 at = WorldStreamer.ToLocal(new Vector3((float)p.at[0], (float)p.at[1], (float)p.at[2])), feet = transform.position;
        float floor = Floor(p, at), flat = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(at.x, at.z));
        float bottom = _cc.bounds.min.y;
        if (flat > r.radius_m) return $"{flat:0.00} m from it";
        // the same floor: any walkable surface within reach of the point (the street before it or the otla it stands on); storeys are 3 m apart
        float near = Mathf.Abs(bottom - floor); for (int i = 0; i < 8 && near > r.floor_tolerance_m; i++) near = Mathf.Min(near, Mathf.Abs(bottom - Floor(p, at, i)));
        if (near > r.floor_tolerance_m) return $"feet {bottom - floor:+0.00;-0.00} m from its floor (feet at {WorldStreamer.ToTrue(new Vector3(0, bottom, 0)).y:0.00}, under the point {WorldStreamer.ToTrue(new Vector3(0, floor, 0)).y:0.00}, around it {string.Join(" ", Enumerable.Range(0, 8).Select(k => { float f = Floor(p, at, k); return f > 1e6f ? "none" : WorldStreamer.ToTrue(new Vector3(0, f, 0)).y.ToString("0.00"); }))}, design {p.floor_y:0.00})";
        float turn = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, p.facing_deg)); if (turn > r.facing_within_deg) return $"facing {turn:0} degrees away";
        Vector3 from = _eye ? _eye.transform.position : feet + Vector3.up * 1.6f, to = new Vector3(at.x, floor + r.clear_line_to_height_m, at.z);
        foreach (var h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && !h.collider.GetComponentInParent<KesarCitizen>()) return "in the way: " + h.collider.name;
        return "";
    }

    readonly Dictionary<Point, float> _floor = new Dictionary<Point, float>();

    /// <summary>The floor at a point as built: the walkable surface under it (the otla, the step, the room), found once the building is out.
    /// The design's floor_y is only a fallback, so the "same floor" rule follows the real building, not a number typed from a drawing.</summary>
    readonly Dictionary<(Point, int), float> _ring = new Dictionary<(Point, int), float>();

    /// <summary>The floor at one of eight places on the edge of the point's reach.</summary>
    float Floor(Point p, Vector3 at, int i)
    {
        if (_ring.TryGetValue((p, i), out var y)) return y;
        var q = at + Quaternion.Euler(0, 45 * i, 0) * Vector3.forward * D.interaction.radius_m * 0.9f; y = Down(q, out bool found, WorldStreamer.ToLocal(new Vector3(0f, p.floor_y, 0f)).y);
        if (found) _ring[(p, i)] = y; return found ? y : float.MaxValue;
    }

    float Down(Vector3 at, out bool found, float fallback)
    {
        var hits = Physics.RaycastAll(new Vector3(at.x, Mathf.Max(at.y, fallback) + 1.2f, at.z), Vector3.down, 3.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = fallback; found = false;
        foreach (var h in hits) { if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<KesarCitizen>() || h.normal.y < 0.6f) continue; if (h.distance < best) { best = h.distance; y = h.point.y; found = true; } }
        return y;
    }

    float Floor(Point p, Vector3 at)
    {
        if (_floor.TryGetValue(p, out var y)) return y;
        float fallback = WorldStreamer.ToLocal(new Vector3(0f, p.floor_y, 0f)).y;
        var hits = Physics.RaycastAll(new Vector3(at.x, Mathf.Max(at.y, fallback) + 1.2f, at.z), Vector3.down, 3.5f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; bool found = false;
        foreach (var h in hits) { if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<KesarCitizen>() || h.normal.y < 0.6f) continue; if (h.distance < best) { best = h.distance; y = h.point.y; found = true; } }
        if (!found) return fallback;   // not loaded yet: asked again next time
        _floor[p] = y; return y;
    }

    void Collect(Job j) { J.stage = Carrying; Tell(j.texts.offer + "\n" + j.texts.collected, 9f); Changed(); }

    void Deliver(Job j)
    {
        // job and pay in one save: the job moves on first, then the pay (its id refuses a second payment), then one save holds both
        J.done.Add(j.id); var next = Shipped().FirstOrDefault(x => !J.done.Contains(x.id));
        if (EssentialsDone && !J.finished) { J.stage = ToHome; J.current = next?.id ?? ""; }
        else if (next != null) { J.current = next.id; J.stage = ToPickup; }
        else { J.current = ""; J.stage = ""; }
        KesarCredits.Earn("pay:" + j.id, j.pay, "delivery " + j.id);
        Tell(j.texts.delivered + (next != null && !EssentialsDone ? "\n" + next.texts.offer : EssentialsDone && !J.finished ? "\nGo home to Ba." : ""), 9f); Changed();
    }

    void Buy()
    {
        var it = D.shop_item; int n = Count(it.id);
        if (KesarCredits.Balance < it.price) { Tell(it.refused, 4f); return; }
        // the count first, so the save that the charge starts carries both
        SetCount(it.id, n + 1); if (KesarSave.Instance) KesarSave.Instance.MoneyChanged++;
        if (!KesarCredits.TrySpend($"buy:{it.id}:{n + 1}", it.price, it.name)) { SetCount(it.id, n); Tell(it.refused, 4f); return; }
        Tell(it.bought, 4f); Show();
    }

    void Finish() { J.finished = true; if (J.stage == ToHome) J.stage = J.current != "" ? ToPickup : ""; Tell(D.ending.text, 8f); Changed(); OpenEnding(); }

    /// <summary>Wrong house or no parcel yet: said at most once a building every 20 s, and nothing is lost.</summary>
    void Elsewhere(Job job)
    {
        if (job == null || !GameInput.Pressed(GameAction.Interact)) return;
        foreach (var o in D.jobs)
        {
            if (J.stage == Carrying && o != job && At(o.dropoff.point)) { Once(o.id, $"This is not {job.dropoff.name}. Follow the marker."); return; }
            if (J.stage == ToPickup && o == job && At(o.dropoff.point)) { Once(o.id, $"Collect the parcel at {job.pickup.name} first."); return; }
        }
    }

    void Once(string key, string s) { if (_toldAt.TryGetValue(key, out var t) && Time.unscaledTime - t < 20f) return; _toldAt[key] = Time.unscaledTime; Tell(s, 4f); }

    int Count(string id) { var kv = J.counts.FirstOrDefault(c => c.key == id); return kv != null ? Mathf.RoundToInt(kv.value) : 0; }
    void SetCount(string id, int n) { var kv = J.counts.FirstOrDefault(c => c.key == id); if (kv == null) J.counts.Add(kv = new SaveV2.KV { key = id }); kv.value = n; }
    public int Bought => D?.shop_item != null ? Count(D.shop_item.id) : 0;

    void Tell(string s, float sec) { if (_player && !string.IsNullOrEmpty(s)) _player.Toast(s, sec); }

    /// <summary>Where the marker points: the shop, the house or home.</summary>
    public Point Target()
    {
        var j = Current;
        if (J.stage == ToHome && D.ending != null) return D.ending.point; // the optional job is on the card; the marker points home
        if (j == null) return null; return J.stage == Carrying ? j.dropoff.point : j.pickup.point;
    }

    // ---------------------------------------------------------------- the screen: job card, marker, demo complete

    void Build()
    {
        var go = new GameObject("Kesar jobs", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); go.transform.SetParent(transform, false);
        var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 41;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)go.transform;

        var c = UIKit.Panel(root, "Job card", UIKit.PanelTone.Hud); _card = c.rectTransform; c.color = new Color(0.06f, 0.06f, 0.07f, 0.78f);
        _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0f, 1f); _card.anchoredPosition = new Vector2(28f, -28f); _card.sizeDelta = new Vector2(560f, 190f);
        var col = UIKit.Column(c, 6f, new RectOffset(22, 22, 16, 16)); col.childControlHeight = true; col.childForceExpandHeight = false;
        _cardTitle = UIKit.Text(_card, "Title", "", UIKit.TextRole.Heading); _cardBody = UIKit.Text(_card, "Body", "", UIKit.TextRole.Body);
        _cardCredits = UIKit.Text(_card, "Credits", "", UIKit.TextRole.Caption);

        var m = UIKit.Panel(root, "Marker", UIKit.PanelTone.Hud); _marker = m.rectTransform; m.color = UITheme.Active ? UITheme.Active.accent : new Color(1f, 0.7f, 0.2f);
        _marker.anchorMin = _marker.anchorMax = _marker.pivot = new Vector2(0.5f, 0.5f); _marker.sizeDelta = new Vector2(18f, 18f); _marker.localRotation = Quaternion.Euler(0, 0, 45f);
        _markerText = UIKit.Text(root, "Metres", "", UIKit.TextRole.Caption); _markerText.alignment = TextAlignmentOptions.Center; _markerText.rectTransform.sizeDelta = new Vector2(160f, 30f);

        var e = UIKit.Panel(root, "Demo complete", UIKit.PanelTone.Panel); _end = e.rectTransform; UIKit.Anchor(_end, 0.5f, 0.5f, 0.5f, 0.5f); _end.sizeDelta = new Vector2(760f, 520f);
        var ec = UIKit.Column(e, 18f, new RectOffset(44, 44, 36, 36)); ec.childControlHeight = true; ec.childForceExpandHeight = false;
        UIKit.Text(_end, "Title", D.ending?.screen_title ?? "Demo complete", UIKit.TextRole.Heading); _endBody = UIKit.Text(_end, "Body", "", UIKit.TextRole.Body);
        UIKit.Button(_end, "Walk", "Keep walking", FlatButton.Variant.Primary).onClick.AddListener(CloseEnding);
        UIKit.Button(_end, "Quit", "Quit").onClick.AddListener(() => { CloseEnding(); if (_player) _player.Quit(); });
        _end.gameObject.SetActive(false);
        KesarCredits.Changed += Show;
    }

    void OpenEnding()
    {
        if (!_end) return; long credits = KesarCredits.Balance;
        _endBody.text = $"{D.ending.screen_body}\n\nCredits earned: {J.done.Sum(id => D.jobs.FirstOrDefault(j => j.id == id)?.pay ?? 0)}    Credits now: {credits}    Chai: {Bought}\nDeliveries: {J.done.Count}    Time played: {Mathf.FloorToInt(Time.realtimeSinceStartup / 60f)} min this session";
        _end.gameObject.SetActive(true); PlayerMotor.InputEnabled = false; if (_player) _player.GetComponent<PlayerMotor>().SetCursorLocked(false);
    }

    void CloseEnding() { if (!_end) return; _end.gameObject.SetActive(false); PlayerMotor.InputEnabled = true; if (_player) _player.GetComponent<PlayerMotor>().SetCursorLocked(true); }

    void Show()
    {
        if (!_card) return; var j = Current;
        if (J.stage == ToHome) { _cardTitle.text = "Go home to Ba"; _cardBody.text = "Your first working day is done." + (j != null ? $"\nMore work if you like: {j.title} at {j.pickup.name}." : ""); }
        else if (j == null) { _cardTitle.text = J.finished ? "Free time" : ""; _cardBody.text = J.finished ? "All deliveries done. Walk around Kesar as long as you like." : ""; }
        else if (J.stage == Carrying) { _cardTitle.text = j.title; _cardBody.text = $"Parcel: {j.texts.collected}\n{j.hint}"; }
        else { _cardTitle.text = j.title; _cardBody.text = $"Collect at {j.pickup.name}, {j.pickup.street}."; }
        _cardCredits.text = $"{KesarCredits.Balance} credits    {J.done.Count} of {Shipped().Count()} deliveries";
    }

    void Marker(Point p)
    {
        if (!_marker) return; bool on = p?.at != null && _eye && !EndingShown && !(_player && _player.Paused);
        _marker.gameObject.SetActive(on); _markerText.gameObject.SetActive(on); if (!on) return;
        var at = WorldStreamer.ToLocal(new Vector3((float)p.at[0], (float)p.at[1] + 1.2f, (float)p.at[2]));
        var s = _eye.WorldToScreenPoint(at); bool behind = s.z < 0f; if (behind) { s.x = Screen.width - s.x; s.y = Screen.height - s.y; }
        // kept on screen: a target behind or to the side sits at the edge, on its own side
        float pad = 40f; var v = new Vector2(s.x, s.y);
        if (behind || v.x < pad || v.x > Screen.width - pad || v.y < pad || v.y > Screen.height - pad)
        {
            var c = new Vector2(Screen.width, Screen.height) * 0.5f; var d = (v - c); if (behind && d.sqrMagnitude < 1f) d = Vector2.down;
            float k = Mathf.Min((c.x - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), (c.y - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.y))); v = c + d * k;
        }
        var canvas = (RectTransform)_marker.parent; RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, v, null, out var local);
        _marker.anchoredPosition = local; _markerText.rectTransform.anchoredPosition = local + new Vector2(0f, -28f);
        _markerText.text = $"{Mathf.RoundToInt(Vector3.Distance(transform.position, at))} m";
    }
}
