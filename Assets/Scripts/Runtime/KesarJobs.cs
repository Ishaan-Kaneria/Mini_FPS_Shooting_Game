using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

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
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; _shipped = null; }

    public Design D { get; private set; }
    public string Source { get; private set; } = "";
    public Job Current => D?.jobs.FirstOrDefault(j => j.id == J.current);
    public bool EndingShown { get; private set; }
    /// <summary>Raised when the shown job, its stage or the money changed.</summary>
    public event Action Updated;
    /// <summary>A confirmed payment line, once its write is on the disk.</summary>
    public event Action<string> Confirmed;
    /// <summary>The first day's closing screen should open (true) or was closed (false).</summary>
    public event Action<bool> EndingChanged;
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

    static Design _shipped;
    /// <summary>The work a save is at, in words for a menu ("" when there is none).</summary>
    public static string Title(SaveV2.Jobs j)
    {
        if (j == null) return ""; if (j.stage == ToHome) return "Go home to Ba"; if (string.IsNullOrEmpty(j.current)) return "";
        _shipped ??= Load(out _); return _shipped?.jobs.FirstOrDefault(x => x.id == j.current)?.title ?? "";
    }

    void Awake()
    {
        D = Load(out var from); Source = from; if (D == null) { enabled = false; return; }
        Instance = this; _player = GetComponent<KesarPlayer>(); _cc = GetComponent<CharacterController>(); _eye = _player ? _player.eye : Camera.main;
    }

    void OnDestroy() { KesarCredits.Changed -= Show; if (_player) _player.Interact.Remove(this); if (Instance == this) Instance = null; }

    void Start() { if (D == null) return; KesarCredits.Changed += Show; if (_player) _player.Interact.Add(this); Show(); }

    public IEnumerable<Job> Shipped() => D.jobs.Where(j => j.essential || D.optional_jobs);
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
        // a payment is confirmed once its write is on the disk
        if (_confirmDue && (!KesarSave.Instance || KesarSave.Instance.SavedChange >= _confirm.change)) { _confirmDue = false; Confirm(_confirm.text); }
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
    public static Vector3 Local(Point p) => WorldStreamer.ToLocal(new Vector3((float)p.at[0], (float)p.at[1], (float)p.at[2]));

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

    // ---------------------------------------------------------------- what the interface shows (it draws; this only says)

    /// <summary>A sound cue (KesarAudio), if there is sound.</summary>
    static void Snd(string name) { var a = KesarAudio.Instance; if (a) a.Cue(name); }

    void Confirm(string line) { LastConfirmation = line; Confirmations++; if (line.StartsWith("Delivered  +")) Snd("pay_coins"); Confirmed?.Invoke(line); }

    void OpenEnding() { EndingShown = true; EndingChanged?.Invoke(true); }
    public void CloseEnding() { if (!EndingShown) return; EndingShown = false; EndingChanged?.Invoke(false); }

    void Show() => Updated?.Invoke();

    /// <summary>The objective in words: its title and its one line. Empty titles: nothing to do, so nothing is shown.</summary>
    public void Objective(out string title, out string line)
    {
        var j = Current; title = line = "";
        if (J.stage == ToHome) { title = "Go home to Ba"; line = "Your first working day is done."; }
        else if (j == null) return;
        else if (J.stage == Carrying) { title = j.title; line = $"Deliver to {j.dropoff.name}. {j.hint}"; }
        else { title = j.title; line = $"Collect at {j.pickup.name}, {j.pickup.street}."; }
    }
}
