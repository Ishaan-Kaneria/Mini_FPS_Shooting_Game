using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// The physics prototype's world manager (BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md, approved 2026-12-08). It enforces
/// the provisional 4 GB phone budgets and keeps every important change of state:
/// - physics is stepped here (Physics.Simulate) so its cost is measured in any build: the target is 2 ms a frame;
/// - at most <see cref="maxAwake"/> props simulate at once (20); only resting props are ever put to sleep, so nothing freezes
///   in the air: a falling prop always lands first, even outside the radius or over the cap;
/// - props simulate only within <see cref="simulationRadius"/> of the player (12 m); a resting prop beyond it sleeps where it is;
/// - at most <see cref="maxDebris"/> loose pieces (48): past it the oldest resting shard disappears (minor debris); torn-off
///   parts and spilled contents are important and never vanish;
/// - state is saved (pose, damage, stage, every torn-off part and shard) and restored on load, on a scene reload that stands in
///   for world streaming, and across quitting.
/// Keys: F5 save, F9 load, U unload and reload the room (streaming), Backspace new world, T stress test (60 props), H hide HUD.
/// With -physTest damage|verify it runs the automated checks and quits. Static lists are cleared on subsystem registration.
/// </summary>
public class PropWorld : MonoBehaviour
{
    [Header("Budgets (provisional, 4 GB Android)")]
    [Tooltip("Props allowed to simulate at once. Only resting ones are put to sleep to keep within it.")]
    public int maxAwake = 20;
    [Tooltip("Props farther than this from the player, in metres, sleep once they are at rest.")]
    public float simulationRadius = 12f;
    [Tooltip("Loose shards allowed at once; past it the oldest resting shard disappears.")]
    public int maxDebris = 48;
    [Tooltip("Physics time per frame the prototype is judged against, in milliseconds.")]
    public float physicsBudgetMs = 2f;
    [Tooltip("Seconds between autosaves.")]
    public float autosaveEvery = 20f;

    static PropWorld _instance;
    static readonly List<PhysicsProp> _props = new List<PhysicsProp>();
    static readonly List<(PhysicsProp owner, Rigidbody body, bool important, float since)> _released = new List<(PhysicsProp, Rigidbody, bool, float)>();
    static readonly List<string> _log = new List<string>();
    static int _overCapEvents, _wakes, _sleeps, _propContacts;
    static float _maxSpeed;
    public static void NoteSleep() => _sleeps++;
    public static void NoteContact(float speed) { _propContacts++; _maxSpeed = Mathf.Max(_maxSpeed, speed); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _instance = null; _props.Clear(); _released.Clear(); _log.Clear(); _overCapEvents = 0; _wakes = 0; _sleeps = 0; _propContacts = 0; _maxSpeed = 0f;
    }

    public static void Register(PhysicsProp p) { if (!_props.Contains(p)) _props.Add(p); }
    public static void Unregister(PhysicsProp p) => _props.Remove(p);
    public static void NoteAwake(PhysicsProp p) => _wakes++;
    public static void NoteReleased(PhysicsProp owner, Rigidbody rb, bool important) => _released.Add((owner, rb, important, Time.time));

    public static void Log(string line)
    {
        _log.Add($"{Time.time,6:0.0}  {line}");
        if (_log.Count > 9) _log.RemoveAt(0);
        Debug.Log("[PhysProto] " + line);
    }

    Transform _player;
    readonly List<AudioSource> _voices = new List<AudioSource>();
    int _voice;
    float _physAvg, _physMax, _physWindowMax, _windowAt, _nextSave;
    readonly List<float> _samples = new List<float>();
    bool _hud = true;
    SimulationMode _oldMode;
    readonly Dictionary<string, GameObject> _templates = new Dictionary<string, GameObject>();
    readonly List<GameObject> _stress = new List<GameObject>();
    string _test;

    static string SavePath => Path.Combine(Application.persistentDataPath, "PhysicsProto", "physproto_save.json");

    void Awake()
    {
        _instance = this;
        _oldMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        for (int i = 0; i < 8; i++)
        {
            var src = new GameObject($"PropVoice{i}").AddComponent<AudioSource>();
            src.transform.SetParent(transform, false);
            src.spatialBlend = 1f; src.minDistance = 1.5f; src.maxDistance = 30f; src.playOnAwake = false;
            _voices.Add(src);
        }
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-physTest") _test = args[i + 1];
    }

    void OnDestroy()
    {
        Physics.simulationMode = _oldMode;
        if (_instance == this) _instance = null;
    }

    IEnumerator Start()
    {
        var wc = FindAnyObjectByType<WalkthroughController>();
        _player = wc ? wc.transform : (Camera.main ? Camera.main.transform : null);
        foreach (var p in FindObjectsByType<PhysicsProp>(FindObjectsInactive.Exclude)) p.Init();
        foreach (var p in _props)                                         // pristine copies for the stress test
        {
            bool was = p.gameObject.activeSelf; p.gameObject.SetActive(false);     // cloned inactive: no Start runs on the copy
            var t = Instantiate(p.gameObject); t.name = p.name + "_template";
            p.gameObject.SetActive(was);
            _templates[p.propId] = t;
        }
        yield return null;
        if (_test != "damage" && File.Exists(SavePath)) Load();
        if (_test == "damage") { if (File.Exists(SavePath)) File.Delete(SavePath); StartCoroutine(TestDamage()); }
        if (_test == "verify") StartCoroutine(TestVerify());
        _nextSave = Time.time + autosaveEvery;
    }

    void OnApplicationQuit() { if (string.IsNullOrEmpty(_test)) Save(); }

    // ------------------------------------------------------------------ physics step, budgets
    void FixedUpdate()
    {
        var sw = Stopwatch.StartNew();
        Physics.Simulate(Time.fixedDeltaTime);
        float ms = (float)sw.Elapsed.TotalMilliseconds;
        _samples.Add(ms); if (_samples.Count > 50) _samples.RemoveAt(0);
        _physWindowMax = Mathf.Max(_physWindowMax, ms);
        _physMax = Mathf.Max(_physMax, ms);
        if (Time.time - _windowAt > 1f) { float s = 0; foreach (var x in _samples) s += x; _physAvg = s / _samples.Count; _windowAt = Time.time; _physWindowMax = 0; }
        Enforce(Time.fixedDeltaTime);
    }

    public int AwakeCount { get { int n = 0; foreach (var p in _props) if (p && p.IsAwake) n++; foreach (var r in _released) if (r.body && !r.body.isKinematic) n++; return n; } }
    public int DebrisCount { get { int n = 0; foreach (var r in _released) if (r.body && r.body.gameObject.activeSelf && !r.important) n++; return n; } }

    void Enforce(float dt)
    {
        Vector3 at = _player ? _player.position : Vector3.zero;
        var resting = new List<(float d, PhysicsProp p)>();
        int awake = 0;
        foreach (var p in _props)
        {
            if (!p || !p.IsAwake) continue;
            awake++;
            bool rest = p.IsResting(dt);
            float d = Vector3.Distance(at, p.transform.position);
            if (rest && (d > simulationRadius || p.RestTime > 1.5f)) { p.Sleep(); awake--; continue; }   // at rest: sleep where it lies
            if (rest) resting.Add((d, p));
        }
        for (int i = _released.Count - 1; i >= 0; i--)                  // torn parts and shards sleep the same way
        {
            var r = _released[i];
            if (!r.body) { _released.RemoveAt(i); continue; }
            if (r.body.isKinematic) continue;
            awake++;
            if (r.body.linearVelocity.sqrMagnitude < 0.0025f && r.body.angularVelocity.sqrMagnitude < 0.02f && Time.time - r.since > 1.5f)
            { r.body.isKinematic = true; awake--; }
        }
        if (++_supportTick % 5 == 0) WakeTouching();                    // whatever rests on or against a moving body wakes with it
        if (awake > maxAwake)                                            // over the cap: sleep the farthest resting props
        {
            _overCapEvents++;
            resting.Sort((a, b) => b.d.CompareTo(a.d));
            foreach (var (d, p) in resting) { if (awake <= maxAwake) break; p.Sleep(); awake--; }
        }
        int debris = 0;                                                  // debris cap: the oldest resting shard goes first
        for (int i = 0; i < _released.Count; i++) if (!_released[i].important && _released[i].body && _released[i].body.gameObject.activeSelf) debris++;
        for (int i = 0; i < _released.Count && debris > maxDebris; i++)
        {
            var r = _released[i];
            if (r.important || !r.body || !r.body.gameObject.activeSelf || !r.body.isKinematic) continue;
            r.body.gameObject.SetActive(false); debris--;
        }
    }

    int _supportTick;
    readonly Collider[] _overlap = new Collider[32];

    /// <summary>Sleeping bodies touching a moving one wake: a book on a toppling cupboard falls with it rather than hanging in
    /// the air, and a stack knocked from below comes down.</summary>
    void WakeTouching()
    {
        void Around(Rigidbody mover)
        {
            if (!mover || mover.isKinematic || mover.linearVelocity.sqrMagnitude < 0.04f && mover.angularVelocity.sqrMagnitude < 0.2f) return;
            foreach (var c in mover.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                int n = Physics.OverlapBoxNonAlloc(c.bounds.center, c.bounds.extents + Vector3.one * 0.04f, _overlap);
                for (int i = 0; i < n; i++)
                {
                    var rb = _overlap[i].attachedRigidbody;
                    if (!rb || rb == mover || !rb.isKinematic) continue;
                    var prop = rb.GetComponent<PhysicsProp>();
                    if (prop) { if (!prop.Mounted && !prop.Broken) prop.Wake(); }
                    else for (int k = 0; k < _released.Count; k++)
                        if (_released[k].body == rb) { rb.isKinematic = false; _released[k] = (_released[k].owner, rb, _released[k].important, Time.time); break; }
                }
            }
        }
        foreach (var p in _props) if (p && p.IsAwake) Around(p.Body);
        for (int i = 0; i < _released.Count; i++) Around(_released[i].body);
    }

    // ------------------------------------------------------------------ sound
    public static void PlayAt(Vector3 pos, string material, float volume, bool heavy)
    {
        if (!_instance || volume < 0.05f) return;
        var src = _instance._voices[_instance._voice++ % _instance._voices.Count];
        src.transform.position = pos;
        src.pitch = Random.Range(0.92f, 1.08f);
        src.PlayOneShot(PropSounds.Get(material, heavy), Mathf.Clamp01(volume));
    }

    // ------------------------------------------------------------------ save and load
    [System.Serializable] class SaveFile { public List<PhysicsProp.Saved> props = new List<PhysicsProp.Saved>(); public string when; }

    public void Save()
    {
        var f = new SaveFile { when = System.DateTime.Now.ToString("s") };
        foreach (var p in _props) if (p && !p.propId.StartsWith("stress")) f.props.Add(p.Capture());
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        string tmp = SavePath + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(f, true));
        if (File.Exists(SavePath)) File.Delete(SavePath);
        File.Move(tmp, SavePath);
        Log($"saved {f.props.Count} props");
    }

    public void Load()
    {
        var f = JsonUtility.FromJson<SaveFile>(File.ReadAllText(SavePath));
        int n = 0;
        foreach (var s in f.props)
            foreach (var p in _props)
                if (p && p.propId == s.id) { p.Restore(s); n++; }
        Log($"loaded {n} props from {f.when}");
    }

    void Reload() { Save(); SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }

    // ------------------------------------------------------------------ keys, stress, HUD
    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && string.IsNullOrEmpty(_test))
        {
            if (kb.f5Key.wasPressedThisFrame) Save();
            if (kb.f9Key.wasPressedThisFrame && File.Exists(SavePath)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            if (kb.uKey.wasPressedThisFrame) { Log("unloading the room (streaming test)"); Reload(); }
            if (kb.backspaceKey.wasPressedThisFrame) { if (File.Exists(SavePath)) File.Delete(SavePath); SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
            if (kb.tKey.wasPressedThisFrame) Stress();
            if (kb.hKey.wasPressedThisFrame) _hud = !_hud;
        }
        if (string.IsNullOrEmpty(_test) && Time.time > _nextSave) { Save(); _nextSave = Time.time + autosaveEvery; }
    }

    /// <summary>Ten fresh copies of each prop dropped together near the player: the budget under stress.</summary>
    public void Stress()
    {
        Vector3 c = _player ? _player.position + _player.forward * 2.4f : new Vector3(-3.2f, 0.5f, -10f);
        int k = 0;
        int slot = 0;
        foreach (var kv in _templates)
        {
            int count = kv.Key == "cupboard" ? 2 : kv.Key == "tv" ? 4 : 10;
            for (int i = 0; i < count; i++, slot++)
            {
                var go = Instantiate(kv.Value);
                go.name = $"stress_{kv.Key}_{i}";
                // a grid 6 wide, 4 deep, 0.75 m apart (no two start overlapping), in layers under the ceiling; a slot that would
                // start inside a wall, a piece of furniture or another prop is skipped
                Vector3 pos;
                do
                {
                    pos = c + new Vector3((slot % 6 - 2.5f) * 0.75f, 0.8f + (slot / 24 % 3) * 0.7f, ((slot / 6) % 4 - 1.5f) * 0.75f);
                    slot++;
                } while (slot < 400 && Physics.CheckBox(pos, new Vector3(0.34f, 0.3f, 0.34f)));
                slot--;
                go.transform.position = pos;
                go.SetActive(true);
                var p = go.GetComponent<PhysicsProp>(); p.propId = go.name;
                p.spec.cls = "movable";                                   // dropped, not mounted
                p.Init(); p.Wake();
                _stress.Add(go);
            }
            k++;
        }
        Log($"stress: {_stress.Count} props dropped");
    }

    void OnGUI()
    {
        if (!_hud) return;
        var box = new Rect(Screen.width - 410, 8, 400, 330);
        GUI.Box(box, "");
        GUILayout.BeginArea(new Rect(box.x + 8, box.y + 4, box.width - 16, box.height - 8));
        GUILayout.Label($"Physics {_physAvg:0.00} ms avg, {_physMax:0.00} max  (budget {physicsBudgetMs:0.0})");
        GUILayout.Label($"Awake {AwakeCount} / {maxAwake}   debris {DebrisCount} / {maxDebris}   radius {simulationRadius:0} m");
        GUILayout.Label("J or click: punch   K: kick   G: grab / drop   F: throw   E: open doors or lid");
        GUILayout.Label("Walk into things to push   F5 save   F9 load   U reload room   Backspace new   T stress   H hide");
        GUILayout.Space(4);
        foreach (var l in _log) GUILayout.Label(l);
        GUILayout.EndArea();
    }

    // ------------------------------------------------------------------ automated checks (-physTest damage, then verify)
    static string ExpectPath => Path.Combine(Application.persistentDataPath, "PhysicsProto", "physproto_expect.json");

    PhysicsProp Find(string id) { foreach (var p in _props) if (p && p.propId == id) return p; return null; }

    void Hit(PhysicsProp p, WorldHitKind kind, float impulse)
    {
        var col = p.GetComponentInChildren<Collider>();
        var dir = (p.transform.position - (p.transform.position + Vector3.up * 0.5f + Random.onUnitSphere)).normalized;
        WorldHit.Send(col, new WorldHitInfo { kind = kind, point = col.bounds.center, normal = -dir, direction = new Vector3(dir.x, 0.2f, dir.z), impulse = impulse });
    }

    IEnumerator TestDamage()
    {
        var results = new List<string>();
        yield return new WaitForSeconds(0.5f);
        foreach (var (id, kind, imp, times) in new[] { ("vase", WorldHitKind.Punch, 20f, 3), ("book_1", WorldHitKind.Kick, 70f, 1),
                                                       ("laptop", WorldHitKind.Punch, 20f, 2), ("tv", WorldHitKind.Punch, 20f, 4),
                                                       ("chair", WorldHitKind.Kick, 70f, 1), ("cupboard", WorldHitKind.Kick, 70f, 4) })
        {
            var p = Find(id);
            for (int i = 0; i < times; i++) { Hit(p, kind, imp); yield return new WaitForSeconds(0.4f); }
            results.Add($"{id}: hp {p.Hp:0}/{p.spec.hp:0}, stages {p.StagesApplied}/{p.spec.stages.Length}, broken {p.Broken}, screen {p.ScreenState}, released {p.Released.Count}");
        }
        yield return new WaitForSeconds(5f);                             // let everything land and sleep
        int airborne = CountFrozenInAir();
        Save();
        File.WriteAllText(ExpectPath, File.ReadAllText(SavePath));
        foreach (var r in results) Debug.Log("[PhysTest] " + r);
        Debug.Log($"[PhysTest] damage phase done: physics avg {_physAvg:0.000} ms, max {_physMax:0.000} ms, frozen-in-air {airborne}, over-cap events {_overCapEvents}");
        Application.Quit();
    }

    IEnumerator TestVerify()
    {
        yield return new WaitForSeconds(0.5f);
        var expect = JsonUtility.FromJson<SaveFile>(File.ReadAllText(ExpectPath));
        int bad = 0, checkedN = 0;
        foreach (var e in expect.props)
        {
            var p = Find(e.id); if (!p) { bad++; Debug.Log($"[PhysTest] MISSING {e.id}"); continue; }
            var now = p.Capture(); checkedN++;
            bool same = (now.p - e.p).magnitude < 0.01f && Quaternion.Angle(now.r, e.r) < 0.5f && Mathf.Abs(now.hp - e.hp) < 0.01f
                        && now.stages == e.stages && now.broken == e.broken && now.mounted == e.mounted && now.screen == e.screen
                        && now.released.Count == e.released.Count;
            for (int i = 0; same && i < e.released.Count; i++)
                same = (now.released[i].p - e.released[i].p).magnitude < 0.01f;
            if (!same) { bad++; Debug.Log($"[PhysTest] DIFFERS {e.id}: {JsonUtility.ToJson(now)} vs {JsonUtility.ToJson(e)}"); }
        }
        Debug.Log($"[PhysTest] persistence after a full restart: {checkedN - bad}/{checkedN} props identical");
        // streaming radius: walk away, check everything sleeps where it lies, come back
        var home = _player.position;
        Stress();
        float peakMs = 0; int peakAwake = 0, peakDebris = 0, overBudget = 0, steps = 0; float settledAt = -1f;
        var stepMs = new List<float>();
        for (float t = 0; t < 10f; t += Time.fixedDeltaTime)
        {
            yield return new WaitForFixedUpdate();
            float ms = _samples.Count > 0 ? _samples[_samples.Count - 1] : 0; stepMs.Add(ms); steps++;
            if (ms > physicsBudgetMs) overBudget++;
            peakMs = Mathf.Max(peakMs, ms); int aw = AwakeCount; peakAwake = Mathf.Max(peakAwake, aw); peakDebris = Mathf.Max(peakDebris, DebrisCount);
            if (settledAt < 0 && aw <= maxAwake && t > 0.5f) settledAt = t;
        }
        stepMs.Sort();
        Debug.Log($"[PhysTest] stress steps: {steps} physics steps in 10 s; {overBudget} over {physicsBudgetMs} ms; median {stepMs[stepMs.Count / 2]:0.00} ms, p95 {stepMs[(int)(stepMs.Count * 0.95f)]:0.00} ms, max {peakMs:0.00} ms; back under the active cap after {settledAt:0.0} s");
        var cc = _player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        _player.position = home + new Vector3(0, 0, -30f); if (cc) cc.enabled = true;
        yield return new WaitForSeconds(4f);
        int frozen = CountFrozenInAir();
        Debug.Log($"[PhysTest] stress: {_stress.Count} extra props dropped; peak physics {peakMs:0.00} ms (avg now {_physAvg:0.00}), peak awake {peakAwake} (cap {maxAwake}), peak debris {peakDebris} (cap {maxDebris}), over-cap events {_overCapEvents}");
        Debug.Log($"[PhysTest] 30 m away: awake now {AwakeCount}, frozen in the air {frozen}");
        // settling: everything dropped must come to rest and sleep (a body that never sleeps is vibrating)
        _player.position = home; yield return new WaitForSeconds(8f);
        int unsettled = 0; float maxResid = 0f;
        foreach (var p in _props) if (p && !p.Body.isKinematic && !p.Held) { unsettled++; maxResid = Mathf.Max(maxResid, p.Body.linearVelocity.magnitude); }
        foreach (var r in _released) if (r.body && !r.body.isKinematic) { unsettled++; maxResid = Mathf.Max(maxResid, r.body.linearVelocity.magnitude); }
        // penetration: no prop or piece inside a wall, floor or piece of furniture by more than 2 cm, none below the floor
        int deep = 0, below = 0;
        var all = new List<Rigidbody>(); foreach (var p in _props) if (p) all.Add(p.Body); foreach (var r in _released) if (r.body) all.Add(r.body);
        foreach (var rb in all)
        {
            if (!rb.gameObject.activeInHierarchy) continue;
            if (rb.position.y < -0.3f) below++;
            foreach (var c in rb.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                foreach (var o in Physics.OverlapBox(c.bounds.center, c.bounds.extents * 0.98f))
                {
                    if (o.attachedRigidbody || o == c) continue;            // static world only: walls, floors, furniture
                    if (Physics.ComputePenetration(c, c.transform.position, c.transform.rotation, o, o.transform.position, o.transform.rotation, out _, out float dist) && dist > 0.02f)
                    { deep++; Debug.Log($"[PhysTest] penetration {dist:0.000} m: {c.name} into {o.name}"); }
                }
            }
        }
        long mem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), reserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
        Debug.Log($"[PhysTest] settling: unsettled after 8 s {unsettled} (residual max {maxResid:0.000} m/s)");
        Debug.Log($"[PhysTest] penetration: {deep} contacts deeper than 2 cm into the static world, {below} below the floor");
        Debug.Log($"[PhysTest] chain reactions: {_propContacts} prop-to-prop impacts, fastest {_maxSpeed:0.0} m/s; wakes {_wakes}, sleeps {_sleeps}");
        Debug.Log($"[PhysTest] memory: allocated {mem / 1048576f:0.0} MB, reserved {reserved / 1048576f:0.0} MB, mono {System.GC.GetTotalMemory(false) / 1048576f:0.0} MB; props {_props.Count}, pieces {_released.Count}");
        bool pass = bad == 0 && frozen == 0 && unsettled == 0 && deep == 0 && below == 0;
        Debug.Log($"[PhysTest] verify done: {(pass ? "PASS" : "FAIL")}");
        Application.Quit();
    }

    /// <summary>Sleeping (kinematic) bodies with nothing under them: a prop frozen mid-air. Must be zero.</summary>
    int CountFrozenInAir()
    {
        int n = 0;
        void Check(Rigidbody rb, bool mounted)
        {
            if (!rb || !rb.isKinematic || mounted || !rb.gameObject.activeInHierarchy) return;
            var b = new Bounds(rb.position, Vector3.zero); bool any = false;
            foreach (var c in rb.GetComponentsInChildren<Collider>()) if (c.enabled) { if (!any) b = c.bounds; else b.Encapsulate(c.bounds); any = true; }
            if (!any) return;
            var origin = new Vector3(b.center.x, b.min.y + 0.02f, b.center.z);
            bool supported = false;
            foreach (var h in Physics.RaycastAll(origin, Vector3.down, 0.12f))
                if (h.rigidbody != rb) { supported = true; break; }
            if (!supported) foreach (var h in Physics.OverlapBox(new Vector3(b.center.x, b.min.y - 0.02f, b.center.z), new Vector3(b.extents.x * 0.9f, 0.04f, b.extents.z * 0.9f)))
                if (h.attachedRigidbody != rb) { supported = true; break; }
            if (!supported) { n++; Debug.Log($"[PhysTest] frozen in the air: {rb.name} at {rb.position}"); }
        }
        foreach (var p in _props) if (p) Check(p.Body, p.Mounted || p.Broken);
        foreach (var r in _released) Check(r.body, false);
        return n;
    }
}
