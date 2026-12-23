using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// LIFE-008, delivery jobs: the one owner of job progress in the Kesar demo. The jobs are data (Resources/KesarJobs.json, or -kesarJobs for a test),
/// with stable job ids and permanent placement ids, so a new job is configuration, never a change here. Without a design nothing here runs.
///
/// The player collects at the pickup point and hands over at the delivery point with the use key, only at that point: within its reach, on the same
/// floor, facing in, with a clear line to it. Each point is a candidate of the player's resolver (<see cref="KesarInteract"/>), with the reason when it
/// cannot be done; a point that holds outranks a door. Nothing expires and nothing fails.
///
/// Progress and credits are one Save v2 section (<see cref="SaveV2.Jobs"/>, ECON-004 credits inside it): a delivery's payment, the job done and the
/// next stage are one write, and the confirmation shows once that write is on the disk. A payment has the delivery's id, so it is made once.
/// </summary>
[DefaultExecutionOrder(30)]
public sealed class KesarJobs : MonoBehaviour, KesarInteract.ISource
{
    // ---------------------------------------------------------------- the design (the shape of Docs/demo/jobs/jobs.json)
    [Serializable] public class Point { public double[] at; public float floor_y, facing_deg; public string where; }
    [Serializable] public class Place { public string slot, name, street; public Point point; }
    [Serializable] public class Texts { public string offer, collect_prompt, collected, deliver_prompt, delivered; }
    [Serializable] public class Job { public string id, title, hint; public int order, pay; public bool essential; public Place pickup, dropoff; public Texts texts; }
    [Serializable] public class Item { public string id, name, prompt, bought, refused; public int price; public Point point; }
    [Serializable] public class Ending { public string[] available_after; public string go_to; public Point point; public string prompt, text, screen_title, screen_body; }
    [Serializable] public class Intro { public string to, text; }
    [Serializable] public class Rules { public float radius_m = 1f, floor_tolerance_m = 0.3f, facing_within_deg = 75f, clear_line_to_height_m = 1f; }
    [Serializable] public class Design { public int version; public Intro intro; public Job[] jobs; public Item shop_item; public Ending ending; public Rules interaction; public bool optional_jobs = true; }

    public const string ToPickup = "to_pickup", Carrying = "carrying", ToHome = "to_home";
    /// <summary>A hint is said at most this often for one place (the design's wrong-house cooldown).</summary>
    public const float HintEvery = 20f;

    public static KesarJobs Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    public Design D { get; private set; }
    public string Source { get; private set; } = "";
    public Job Current => D?.jobs.FirstOrDefault(j => j.id == J.current);
    public bool EndingShown => _end && _end.gameObject.activeSelf;
    public SaveV2.Jobs State => J;
    /// <summary>The last confirmation shown (tests: never shown again on continue).</summary>
    public string LastConfirmation { get; private set; } = "";
    public int Confirmations { get; private set; }

    SaveV2.Jobs J => KesarSave.Instance ? KesarSave.Instance.Jobs : _spare ??= new SaveV2.Jobs();
    SaveV2.Jobs _spare;
    KesarPlayer _player; CharacterController _cc; Camera _eye;
    (string text, int change) _confirm; bool _confirmDue;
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

    void OnDestroy() { KesarCredits.Changed -= Show; if (_player) _player.Interact.Remove(this); if (Instance == this) Instance = null; }

    void Start() { if (D == null) return; Build(); if (_player) _player.Interact.Add(this); Show(); }

    IEnumerable<Job> Shipped() => D.jobs.Where(j => j.essential || D.optional_jobs);
    public bool EssentialsDone => D.jobs.Where(j => j.essential).All(j => J.done.Contains(j.id));
    /// <summary>The credits the deliveries paid (the ending's "earned"), from the payments themselves.</summary>
    public long Earned => J.money.transactions.Where(t => t.id.StartsWith("pay:")).Sum(t => t.amount);

    /// <summary>A new game (the first start, an FP1.5 save without jobs, or Start from home): the first job, waiting at its shop, and Ba's line.</summary>
    void Begin() { J.current = Shipped().First().id; J.stage = ToPickup; J.parcel = ""; J.destination = Current.pickup.slot; Show(); if (KesarSave.Instance) KesarSave.Instance.MoneyChanged++; /* no write of its own: a first day is always this, so a quit before any save begins it again; the next save carries it */ if (D.intro != null && _player) _player.Toast(D.intro.text, 10f); Snd("job_new"); }

    void Changed() { Show(); if (KesarSave.Instance) { KesarSave.Instance.MoneyChanged++; KesarSave.Instance.Soon(); } }

    void Update()
    {
        if (D == null) return;
        if (!KesarSave.Placing && J.current == "" && J.stage == "" && J.done.Count == 0 && !J.finished && J.money.transactions.Count(t => t.id.StartsWith("pay:")) == 0) Begin();
        bool playing = !KesarSave.Placing && !(_player && _player.Paused) && !EndingShown;
        if (playing) J.playedSeconds += Time.unscaledDeltaTime;
        if (EndingShown && (GameInput.KeyPressed(KeyCode.Return) || GameInput.Pressed(GameAction.Interact))) CloseEnding();
        // a payment is confirmed once its write is on the disk
        if (_confirmDue && (!KesarSave.Instance || KesarSave.Instance.SavedChange >= _confirm.change)) { _confirmDue = false; Confirm(_confirm.text); }
        if (_confirmPlate) _confirmPlate.gameObject.SetActive(Time.unscaledTime < _confirmUntil && playing);
        Marker(playing ? Target() : null);
    }

    // ---------------------------------------------------------------- candidates for the resolver

    public void Gather(KesarInteract who, List<KesarInteract.Candidate> into)
    {
        if (D == null || EndingShown) return; var job = Current;
        if (job != null && (J.stage == ToPickup || J.stage == ToHome)) Offer(into, KesarInteract.Kind.Collect, job.pickup.slot, job.pickup.point, job.texts.collect_prompt, () => Collect(job));
        if (job != null && J.stage == Carrying) Offer(into, KesarInteract.Kind.Deliver, job.dropoff.slot, job.dropoff.point, job.texts.deliver_prompt, () => Deliver(job));
        if (EssentialsDone && !J.finished && D.ending?.point != null) Offer(into, KesarInteract.Kind.Finish, D.ending.go_to, D.ending.point, D.ending.prompt, Finish);
        if (D.shop_item?.point != null) Offer(into, KesarInteract.Kind.Buy, D.shop_item.id, D.shop_item.point, D.shop_item.prompt, Buy);
        Hints(into, job);
    }

    void Offer(List<KesarInteract.Candidate> into, KesarInteract.Kind kind, string target, Point p, string prompt, Action act)
    {
        string why = Why(p, out float d, out bool seen, out bool reach);
        into.Add(new KesarInteract.Candidate { kind = kind, target = target, prompt = prompt, distance = d, visible = seen, inReach = reach, reason = why, priority = KesarInteract.JobPriority, act = act });
    }

    /// <summary>Wrong house, or the house before the parcel: one line on a press, at most once a place every 20 s. Below a door, so a door still opens.</summary>
    void Hints(List<KesarInteract.Candidate> into, Job job)
    {
        if (job == null) return;
        foreach (var o in Shipped())
        {
            if (J.stage == Carrying && o != job && Near(o.dropoff.point)) Hint(into, o.dropoff.slot, $"This is not {job.dropoff.name}. Follow the marker.");
            if (J.stage != Carrying && o == job && Near(o.dropoff.point)) Hint(into, o.dropoff.slot, $"Collect the parcel at {job.pickup.name} first.");
        }
        // the right building at the wrong door, floor or side: near the point but not at it
        if (J.stage == Carrying && Near(job.dropoff.point, 4f) && Why(job.dropoff.point, out _, out _, out _) != "") Hint(into, job.dropoff.slot, $"Hand it over at the front: {job.dropoff.point.where}.");
    }

    void Hint(List<KesarInteract.Candidate> into, string target, string line)
    {
        into.Add(new KesarInteract.Candidate { kind = KesarInteract.Kind.Hint, target = target, prompt = "Knock", distance = 0f, visible = true, inReach = true, priority = KesarInteract.HintPriority,
            act = () => { if (_toldAt.TryGetValue(target, out var t) && Time.unscaledTime - t < HintEvery) return; _toldAt[target] = Time.unscaledTime; Snd("door_knock"); Tell(line, 4f); } });
    }

    bool Near(Point p, float within = 2.5f) => p?.at != null && Vector3.Distance(transform.position, Local(p)) <= within;
    static Vector3 Local(Point p) => WorldStreamer.ToLocal(new Vector3((float)p.at[0], (float)p.at[1], (float)p.at[2]));

    /// <summary>Why a point cannot be used from here ("" when it can): too far, another floor, facing away, or something in the way.</summary>
    public string Why(Point p) => Why(p, out _, out _, out _);

    public string Why(Point p, out float dist, out bool seen, out bool reach)
    {
        dist = 999f; seen = reach = false; if (p?.at == null || p.at.Length < 3 || !_cc) return "no point"; var r = D.interaction;
        Vector3 at = Local(p), feet = transform.position; float floor = Floor(p, at), bottom = _cc.bounds.min.y;
        float flat = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(at.x, at.z)); dist = flat;
        if (flat > r.radius_m) return $"{flat:0.00} m from it";
        // the same floor: any walkable surface within reach of the point (the street before it or the otla it stands on); storeys are 3 m apart
        float near = Mathf.Abs(bottom - floor); for (int i = 0; i < 8 && near > r.floor_tolerance_m; i++) near = Mathf.Min(near, Mathf.Abs(bottom - Floor(p, at, i)));
        if (near > r.floor_tolerance_m) return $"feet {bottom - floor:+0.00;-0.00} m from its floor";
        reach = true;
        float turn = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, p.facing_deg)); if (turn > r.facing_within_deg) return $"facing {turn:0} degrees away";
        Vector3 from = _eye ? _eye.transform.position : feet + Vector3.up * 1.6f, to = new Vector3(at.x, floor + r.clear_line_to_height_m, at.z);
        foreach (var h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(transform) && !h.collider.GetComponentInParent<KesarCitizen>()) return "in the way: " + h.collider.name;
        seen = true; return "";
    }

    readonly Dictionary<Point, float> _floor = new Dictionary<Point, float>();
    readonly Dictionary<(Point, int), float> _ring = new Dictionary<(Point, int), float>();

    /// <summary>The floor at a point as built: the walkable surface under it, found once the building is out (the design's floor_y only as a fallback).</summary>
    float Floor(Point p, Vector3 at)
    {
        if (_floor.TryGetValue(p, out var y)) return y;
        float fallback = WorldStreamer.ToLocal(new Vector3(0f, p.floor_y, 0f)).y; y = Down(at, out bool found, fallback);
        if (found) _floor[p] = y; return y;
    }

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

    // ---------------------------------------------------------------- what the presses do

    void Collect(Job j)
    {
        if (J.current != j.id || J.stage == Carrying) return;   // a second press, or a stale one: nothing
        J.stage = Carrying; J.parcel = j.id; J.destination = j.dropoff.slot; Changed(); Snd("parcel_pickup"); Tell(j.texts.offer + "\n" + j.texts.collected, 9f);
    }

    void Deliver(Job j)
    {
        if (J.current != j.id || J.stage != Carrying || J.done.Contains(j.id)) return;
        // one write: the job done, the parcel handed over, the next stage and the payment (its id refuses a second one), all in the job section
        J.done.Add(j.id); J.parcel = ""; var next = Shipped().FirstOrDefault(x => !J.done.Contains(x.id));
        if (EssentialsDone && !J.finished) { J.stage = ToHome; J.current = next?.id ?? ""; J.destination = D.ending?.go_to ?? ""; }
        else if (next != null) { J.current = next.id; J.stage = ToPickup; J.destination = next.pickup.slot; }
        else { J.current = ""; J.stage = ""; J.destination = ""; }
        bool paid = KesarCredits.Earn("pay:" + j.id, j.pay, "delivery " + j.id);
        Changed(); Snd("parcel_deliver");
        string after = next != null && !EssentialsDone ? "\n" + next.texts.offer : EssentialsDone && !J.finished ? "\nGo home to Ba." : "";
        Await($"{j.texts.delivered}{after}", paid ? $"Delivered  +{j.pay} credits  Balance {KesarCredits.Balance}" : "Delivered");
    }

    void Buy()
    {
        var it = D.shop_item; int n = Count(it.id);
        if (KesarCredits.Balance < it.price) { Tell(it.refused, 4f); return; }   // ECON-004: refused first when short
        SetCount(it.id, n + 1);
        if (!KesarCredits.TrySpend($"buy:{it.id}:{n + 1}", it.price, it.name)) { SetCount(it.id, n); Tell(it.refused, 4f); return; }
        Changed(); Snd("chai_buy"); Await(it.bought, $"{it.name}  -{it.price} credits  Balance {KesarCredits.Balance}");
    }

    void Finish()
    {
        if (J.finished) return; J.finished = true; if (J.stage == ToHome) { J.stage = J.current != "" ? ToPickup : ""; J.destination = Current?.pickup.slot ?? ""; }
        Changed(); Snd("job_complete"); Tell(D.ending.text, 8f); OpenEnding();
    }

    /// <summary>The story line now, the money line once the write holding it is on the disk.</summary>
    void Await(string story, string money) { Tell(story, 9f); _confirm = (money, KesarSave.Instance ? KesarSave.Instance.MoneyChanged : 0); _confirmDue = true; }

    int Count(string id) { var kv = J.counts.FirstOrDefault(c => c.key == id); return kv != null ? Mathf.RoundToInt(kv.value) : 0; }
    void SetCount(string id, int n) { var kv = J.counts.FirstOrDefault(c => c.key == id); if (kv == null) J.counts.Add(kv = new SaveV2.KV { key = id }); kv.value = n; }
    public int Bought => D?.shop_item != null ? Count(D.shop_item.id) : 0;

    void Tell(string s, float sec) { if (_player && !string.IsNullOrEmpty(s)) _player.Toast(s, sec); }

    /// <summary>Where the marker points: the shop, the house or home.</summary>
    public Point Target()
    {
        if (D == null) return null; var j = Current;
        if (J.stage == ToHome && D.ending != null) return D.ending.point;
        if (j == null) return null; return J.stage == Carrying ? j.dropoff.point : j.pickup.point;
    }

    // ---------------------------------------------------------------- walking distance to the target, on the pavement graph

    Point _routeFor; float[] _toTarget; float _nextRoute; float _routeM = -1f;

    /// <summary>Metres to walk to the target: along the pavements and lanes (Dijkstra from the target, once per target), the straight line when near.</summary>
    public float WalkingMetres
    {
        get
        {
            var p = Target(); if (p?.at == null) return -1f; var me = WorldStreamer.ToTrue(transform.position); var at = new Vector3((float)p.at[0], (float)p.at[1], (float)p.at[2]);
            float straight = Vector3.Distance(Flat(me), Flat(at)); var g = KesarPeople.Instance ? KesarPeople.Instance.Graph : null;
            if (g == null || straight < 25f) return straight;
            if (_routeFor != p) { _routeFor = p; _toTarget = FromTarget(g, at); _nextRoute = 0f; }
            if (Time.unscaledTime >= _nextRoute) { _nextRoute = Time.unscaledTime + 0.5f; float best = float.MaxValue; for (int i = 0; i < g.nodes.Length; i++) { float leg = Vector3.Distance(Flat(me), Flat(g.nodes[i])); if (leg < 40f && _toTarget[i] < float.MaxValue) best = Mathf.Min(best, leg + _toTarget[i]); } _routeM = best < float.MaxValue ? Mathf.Max(best, straight) : straight; }
            return _routeM;
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static float[] FromTarget(KesarWalkGraph g, Vector3 at)
    {
        int n = g.nodes.Length; var d = new float[n]; for (int i = 0; i < n; i++) d[i] = float.MaxValue; if (g.at == null) g.Index();
        var heap = new List<(float, int)>();
        for (int i = 0; i < n; i++) { float leg = Vector3.Distance(Flat(at), Flat(g.nodes[i])); if (leg < 40f) { d[i] = leg; Push(heap, (leg, i)); } }
        while (heap.Count > 0)
        {
            var (k, u) = Pop(heap); if (k > d[u]) continue;
            foreach (var l in g.at[u]) { int v = g.Other(l, u); float w = k + g.links[l].length; if (w < d[v]) { d[v] = w; Push(heap, (w, v)); } }
        }
        return d;
    }

    static void Push(List<(float, int)> h, (float, int) x) { h.Add(x); int i = h.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (h[p].Item1 <= h[i].Item1) break; (h[p], h[i]) = (h[i], h[p]); i = p; } }
    static (float, int) Pop(List<(float, int)> h)
    {
        var top = h[0]; h[0] = h[h.Count - 1]; h.RemoveAt(h.Count - 1); int i = 0;
        while (true) { int a = 2 * i + 1, b = a + 1, m = i; if (a < h.Count && h[a].Item1 < h[m].Item1) m = a; if (b < h.Count && h[b].Item1 < h[m].Item1) m = b; if (m == i) break; (h[m], h[i]) = (h[i], h[m]); i = m; }
        return top;
    }

    // ---------------------------------------------------------------- the screen (Kesar pixel UI): job card, marker, confirmation, demo complete

    TextMeshProUGUI _title, _body, _parcel, _credits, _metres, _arrow, _confirmText, _endBody; RectTransform _card, _marker, _confirmPlate, _end; float _confirmUntil;

    void Build()
    {
        var root = KesarUI.Canvas(transform, "Kesar jobs", 41);

        var c = KesarUI.Box(root, "Job card"); _card = c.rectTransform; c.color = new Color(KesarUI.Panel.r, KesarUI.Panel.g, KesarUI.Panel.b, 0.9f);
        _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0f, 1f); _card.anchoredPosition = new Vector2(28f, -28f); _card.sizeDelta = new Vector2(500f, 0f);
        var col = UIKit.Column(c, 4f, new RectOffset(18, 18, 12, 14)); col.childControlHeight = true; col.childForceExpandHeight = false;
        var fit = c.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _title = KesarUI.Text(_card, "Title", "", KesarUI.Role.Head, KesarUI.Mint);
        _body = KesarUI.Text(_card, "Objective", "", KesarUI.Role.Body);
        _parcel = KesarUI.Text(_card, "Parcel", "", KesarUI.Role.Small, KesarUI.Ivory);
        _credits = KesarUI.Text(_card, "Credits", "", KesarUI.Role.Small);

        var m = KesarUI.Box(root, "Marker", KesarUI.Ink, KesarUI.Mint); _marker = m.rectTransform; m.borderPixels = 3f;
        _marker.anchorMin = _marker.anchorMax = _marker.pivot = new Vector2(0.5f, 0.5f); _marker.sizeDelta = new Vector2(20f, 20f); _marker.localRotation = Quaternion.Euler(0, 0, 45f);
        _metres = KesarUI.Text(root, "Metres", "", KesarUI.Role.Small, KesarUI.Ivory); _metres.alignment = TextAlignmentOptions.Center; _metres.rectTransform.sizeDelta = new Vector2(160f, 28f);
        _arrow = KesarUI.Text(root, "Arrow", "", KesarUI.Role.Head, KesarUI.Mint); _arrow.alignment = TextAlignmentOptions.Center; _arrow.rectTransform.sizeDelta = new Vector2(40f, 40f);

        var cp = KesarUI.Box(root, "Paid", KesarUI.Panel, KesarUI.Mint); _confirmPlate = cp.rectTransform; UIKit.Anchor(_confirmPlate, 0.5f, 0.2f, 0.5f, 0.2f);
        UIKit.Row(cp, 0f, new RectOffset(20, 20, 10, 10), TextAnchor.MiddleCenter); var cf = cp.gameObject.AddComponent<ContentSizeFitter>(); cf.horizontalFit = cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _confirmText = KesarUI.Text(_confirmPlate, "Text", "", KesarUI.Role.Body); _confirmText.textWrappingMode = TextWrappingModes.NoWrap; _confirmPlate.gameObject.SetActive(false);

        var e = KesarUI.Box(root, "Demo complete"); _end = e.rectTransform; UIKit.Anchor(_end, 0.5f, 0.5f, 0.5f, 0.5f); _end.sizeDelta = new Vector2(820f, 600f);
        var ec = UIKit.Column(e, 14f, new RectOffset(44, 44, 36, 36)); ec.childControlHeight = true; ec.childForceExpandHeight = false;
        var words = (D.ending?.screen_title ?? "Demo complete").Split(' '); KesarUI.Heading(_end, words[0], string.Join(" ", words.Skip(1)));
        _endBody = KesarUI.Text(_end, "Body", "", KesarUI.Role.Body);
        KesarUI.Button(_end, "Walk", "Keep walking", KesarUI.KeyOf(GameAction.Interact), CloseEnding, true);
        KesarUI.Button(_end, "Quit", "Quit", "", () => { CloseEnding(); if (_player) _player.Quit(); });
        _end.gameObject.SetActive(false);
        KesarCredits.Changed += Show;
    }

    /// <summary>A sound cue (KesarAudio), if there is sound.</summary>
    static void Snd(string name) { var a = KesarAudio.Instance; if (a) a.Cue(name); }

    void Confirm(string line) { LastConfirmation = line; Confirmations++; if (line.StartsWith("Delivered  +")) Snd("pay_coins"); if (!_confirmText) return; _confirmText.text = line; _confirmUntil = Time.unscaledTime + 5f; }

    void OpenEnding()
    {
        if (!_end) return; var t = TimeSpan.FromSeconds(J.playedSeconds);
        _endBody.text = $"{D.ending.screen_body}\n\nDeliveries done: {J.done.Count}\nCredits earned: {Earned}\nBalance: {KesarCredits.Balance} credits\nCutting chai: {Bought}\nTime played: {(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        _end.gameObject.SetActive(true); PlayerMotor.InputEnabled = false; if (_player) _player.GetComponent<PlayerMotor>().SetCursorLocked(false);
    }

    public void CloseEnding() { if (!_end || !_end.gameObject.activeSelf) return; _end.gameObject.SetActive(false); PlayerMotor.InputEnabled = true; if (_player) _player.GetComponent<PlayerMotor>().SetCursorLocked(true); }

    void Show()
    {
        if (!_card) return; var j = Current;
        if (J.stage == ToHome) { _title.text = "Go home to Ba"; _body.text = "Your first working day is done." + (j != null ? $" More work if you like: {j.title} at {j.pickup.name}." : ""); }
        else if (j == null) { _title.text = J.finished ? "Free time" : ""; _body.text = J.finished ? "All deliveries done. Walk around Kesar as long as you like." : ""; }
        else if (J.stage == Carrying) { _title.text = j.title; _body.text = $"Deliver to {j.dropoff.name}. {j.hint}"; }
        else { _title.text = J.done.Count == 0 ? $"Go to {j.pickup.name}" : j.title; _body.text = $"Collect at {j.pickup.name}, {j.pickup.street}."; }
        bool holding = J.parcel != "" && J.stage == Carrying;
        _parcel.gameObject.SetActive(holding); if (holding) _parcel.text = $"Parcel: {j?.texts.collect_prompt.Replace("Take ", "")}  ->  {j?.dropoff.name}";
        _credits.text = $"Credits {KesarCredits.Balance}    Deliveries {J.done.Count} of {Shipped().Count()}";
    }

    void Marker(Point p)
    {
        if (!_marker) return; bool on = p?.at != null && _eye;
        _marker.gameObject.SetActive(on); _metres.gameObject.SetActive(on); _arrow.gameObject.SetActive(false); if (!on) return;
        var at = Local(p) + Vector3.up * 1.2f; var s = _eye.WorldToScreenPoint(at); bool behind = s.z < 0f; if (behind) { s.x = Screen.width - s.x; s.y = Screen.height - s.y; }
        float pad = 48f; var v = new Vector2(s.x, s.y); bool edge = behind || v.x < pad || v.x > Screen.width - pad || v.y < pad || v.y > Screen.height - pad;
        var c = new Vector2(Screen.width, Screen.height) * 0.5f; var d = v - c; if (behind && d.sqrMagnitude < 1f) d = Vector2.down;
        // kept on screen: a target behind or to the side sits at the edge, on its own side, with an arrow that way
        if (edge) { float k = Mathf.Min((c.x - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), (c.y - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.y))); v = c + d * k; }
        var canvas = (RectTransform)_marker.parent; RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, v, null, out var local);
        _marker.anchoredPosition = local; _metres.rectTransform.anchoredPosition = local + new Vector2(0f, -30f);
        _metres.text = $"{Mathf.RoundToInt(WalkingMetres)} m";
        if (edge) { _arrow.gameObject.SetActive(true); _arrow.text = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? ">" : "<") : (d.y > 0 ? "^" : "v"); _arrow.rectTransform.anchoredPosition = local + new Vector2(0f, 28f); }
    }
}
