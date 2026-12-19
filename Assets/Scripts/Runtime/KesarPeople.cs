using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Kesar's passers-by (FP1.4 step 3). Simple walkers first (PROTOTYPE-001): they walk the pavements, cross only at zebra crossings, pause,
/// turn, keep out of each other's way and never walk in step. Temporary people (PROTOTYPE-002 replacement_policy, from rule data): a new one
/// appears only out of the player's view and only one out of view is recycled; nobody has a permanent id or is saved (NPC-006: none of
/// them owns, works, takes part or meets anyone meaningfully). How a walker looks (its <see cref="KesarCitizen"/> body and the clothes its
/// seed picks, NPC-001/002) is separate from who it is (the <see cref="Walker"/>, NPC-003). Only the host spawns and moves them
/// (<see cref="NetSession.IsAuthority"/>). They run only from gunfire they see (FEAR-003): nothing can hurt them, a shot gives an impact.
/// <para>Routes are <see cref="KesarWalkGraph"/>: each walker keeps inside its link's band (on the pavement, on the navmesh, clear of
/// doors), and stands on what the ground colliders say is there (kerbs, ramps, slopes). Counts, detail and distances are WorldSettings
/// people; the levels of detail are <see cref="KesarCitizen.LevelAt"/>, with at most people.full in full detail.</para>
/// <para>NPC-007 is not built: each walker has its slots only (<see cref="Walker.Sees"/>, <see cref="Walker.memory"/>,
/// <see cref="Near"/>); a recycled walker takes nothing with it.</para>
/// </summary>
[DefaultExecutionOrder(40)]
public sealed class KesarPeople : MonoBehaviour
{
    [Tooltip("The walking routes, written by the Kesar builder (KesarWalkGraph as JSON).")] public TextAsset graphFile;

    public static KesarPeople Instance { get; private set; }
    /// <summary>Tests: a count to keep instead of the tier's (-1 = the tier's), a host/client override, a fixed seed base.</summary>
    public static int CountOverride = -1, ShadowLevelsOverride = -1; public static bool? AuthorityOverride; public static uint? SeedBaseOverride;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; CountOverride = -1; ShadowLevelsOverride = -1; AuthorityOverride = null; SeedBaseOverride = null; }

    static readonly string[] Bodies = { "MaleA", "MaleB", "FemaleA", "FemaleB" };

    /// <summary>One passer-by: who it is for now (a seed, a route, a mood), wearing a body (its look). Never saved.</summary>
    public sealed class Walker
    {
        public uint seed; public KesarCitizen body; public int bodyIndex;
        public int link, dir = 1; public float t, side, keep, speed, walkSpeed, fleeSpeed, pause, fear, fleeUntil, y, yaw, nextGuard; public Vector3 fleeFrom, local; public bool grounded, onNavmesh = true;
        /// <summary>Placed for a picture or a check: walks straight on, never pauses, turns or is recycled.</summary>
        public bool hold;
        public int heard; internal uint rng; internal float avoidSide, slow = 1f, blocked; public float distance; public int lost;
        /// <summary>NPC-007's slot (not built): what this passer-by remembers, never saved, gone when it is recycled.</summary>
        public readonly List<string> memory = new List<string>(4);
        internal KesarPeople owner;
        /// <summary>NPC-007's slot, and FEAR-003's test: whether this walker can see a point (in its field of view, within the distance,
        /// with nothing in between).</summary>
        public bool Sees(Vector3 at, GameObject ignore = null, float within = -1f) => owner.CanSee(this, at, ignore, within);
        internal float Next() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
        internal float Range(float[] r) => r == null || r.Length < 2 ? 0f : Mathf.Lerp(r[0], r[1], Next());
    }

    public readonly List<Walker> Walkers = new List<Walker>(32);
    public KesarWalkGraph Graph { get; private set; }
    /// <summary>What the checks count: spawned, recycled, and how many of either were in view (both must stay 0).</summary>
    public int Spawned, Recycled, SpawnedInView, RecycledInView, Frightened, OffNavmesh, FullShownMax;
    /// <summary>Milliseconds this frame spent moving walkers (routes, ground, navmesh guard, detail), and its running mean.</summary>
    public float UpdateMs, UpdateMsMean;
    public event Action<Walker> OnSpawn, OnRecycle;
    public int Tier { get; private set; }
    public int Target => CountOverride >= 0 ? CountOverride : WorldSettings.People.count[Tier];
    public bool Authority => AuthorityOverride ?? NetSession.IsAuthority;
    public float Cutoff { get; private set; } = 100f;

    readonly List<KesarCitizen>[] _pool = { new List<KesarCitizen>(), new List<KesarCitizen>(), new List<KesarCitizen>(), new List<KesarCitizen>() };
    readonly GameObject[] _prefabs = new GameObject[4];
    readonly HashSet<Collider> _ours = new HashSet<Collider>();
    readonly RaycastHit[] _hits = new RaycastHit[16];
    readonly Plane[] _planes = new Plane[6];
    readonly List<(int link, float t)> _spots = new List<(int, float)>(), _near = new List<(int, float)>();
    Dictionary<long, List<int>> _grid;   // 32 m cells of spot indices
    Camera _eye; Collider _playerCol; uint _seedBase; int _made, _shadows = 4; float _nextNear, _meanN;
    void Shadows(KesarCitizen c) { for (int l = 0; l < c.levels.Length; l++) foreach (var r in c.levels[l].renderers) if (r) r.shadowCastingMode = l < _shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
    Action<NoiseSystem.Noise, float> _onNoise; Walker _listening;
    readonly System.Diagnostics.Stopwatch _sw = new System.Diagnostics.Stopwatch();
    WorldSettings.PeopleDoc P => WorldSettings.People;

    void Awake()
    {
        Instance = this; Graph = KesarWalkGraph.From(graphFile);
        _seedBase = SeedBaseOverride ?? (uint)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
        _onNoise = (n, d) => { if (_listening != null && n.kind == NoiseKind.Gunfire && CanSee(_listening, n.position + Vector3.up * 1.4f, n.source, P.fear_sight_m)) Frighten(_listening, n.position); };
        for (int i = 0; i < 4; i++) _prefabs[i] = Resources.Load<GameObject>("KesarPeople/" + Bodies[i]);
        KesarCitizen.SetPalettes(P.shirts, P.trousers);
        if (Graph == null) { Debug.LogWarning("[Kesar] no walking routes: no walkers"); enabled = false; return; }
        if (Array.Exists(_prefabs, p => !p)) { Debug.LogError("[Kesar] a citizen prefab is missing: no walkers"); enabled = false; return; }
        if (RuleParams.Text("PROTOTYPE-002", "replacement_policy") != "recycle_out_of_view") Debug.LogWarning("[Kesar] PROTOTYPE-002's policy is not recycle_out_of_view; walkers keep to it as the only policy built");
        for (int l = 0; l < Graph.links.Length; l++) for (float t = 2f; t < Graph.links[l].length - 1f; t += 4f) _spots.Add((l, t));
        _grid = new Dictionary<long, List<int>>(); for (int i = 0; i < _spots.Count; i++) { var p = Graph.Point(_spots[i].link, _spots[i].t, 0); long k = Cell(p); if (!_grid.TryGetValue(k, out var li)) _grid[k] = li = new List<int>(); li.Add(i); }
        if (WorldStreamer.Instance) { WorldStreamer.Instance.TileChanged += (s, loaded) => _nextNear = 0f; WorldStreamer.Instance.Shifted += by => { foreach (var w in Walkers) w.local -= by; }; }   // the bodies moved with the scene; their places follow
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static long Cell(Vector3 p) => ((long)Mathf.FloorToInt(p.x / 32f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 32f);

    void Update()
    {
        if (!Authority) return;   // a client is shown the host's walkers (co-op is not in FP1); it never makes its own
        _sw.Restart();
        Tier = QualityTiers.Current == GameSettings.Quality.Low ? 0 : QualityTiers.Current == GameSettings.Quality.Medium ? 1 : 2;
        if (!_eye) { var kp = FindAnyObjectByType<KesarPlayer>(); _eye = kp ? kp.eye : Camera.main; if (kp) _playerCol = kp.GetComponent<Collider>(); }
        if (!_eye) return;
        GeometryUtility.CalculateFrustumPlanes(_eye, _planes);
        var atm = AtmosphericVisibility.Active; float vis = Tier == 0 ? WorldSettings.Data.visibility.low_m : Tier == 1 ? WorldSettings.Data.visibility.medium_m : WorldSettings.Data.visibility.high_m;
        Cutoff = Mathf.Min(vis, atm && atm.hazeOn ? atm.EffectiveRadius : vis) - P.gone_before_haze_m;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);

        // fewer wanted (a lower tier, a test): the furthest out of view go first
        for (int i = Walkers.Count - 1; i >= 0 && Walkers.Count > Target; i--) if (!Walkers[i].hold && !InView(Walkers[i])) Recycle(i);
        int shadows = ShadowLevelsOverride >= 0 ? ShadowLevelsOverride : P.shadow_levels != null && P.shadow_levels.Length == 3 ? P.shadow_levels[Tier] : 4;
        if (shadows != _shadows) { _shadows = shadows; foreach (var pool in _pool) foreach (var c in pool) Shadows(c); }
        // more wanted: one a frame, only out of view
        if (Walkers.Count < Target) TrySpawn();

        var eye = _eye.transform.position;
        foreach (var w in Walkers) { Move(w, dt); w.distance = Vector3.Distance(eye, w.local + Vector3.up * 1.5f); }
        Avoid();
        Detail();
        for (int i = Walkers.Count - 1; i >= 0; i--)
        {
            var w = Walkers[i];
            bool gone = w.distance > Cutoff, far = w.distance > P.recycle_beyond_m, lost = !w.grounded || !w.onNavmesh;
            if (!w.hold && (gone || far || lost) && (gone || !InView(w))) Recycle(i);
        }
        _sw.Stop(); UpdateMs = (float)_sw.Elapsed.TotalMilliseconds; _meanN = Mathf.Min(_meanN + 1, 600); UpdateMsMean += (UpdateMs - UpdateMsMean) / _meanN;
    }

    // ------------------------------------------------------------------ appearing and going

    void TrySpawn()
    {
        var eye = _eye.transform.position; var trueEye = WorldStreamer.ToTrue(eye);
        if (Time.time >= _nextNear) { _nextNear = Time.time + 1.5f; Nearby(trueEye); }
        if (_near.Count == 0) return;
        // up to 24 valid places, one chosen by weight: a place with a clear line to the player but outside the view (behind or beside them, in
        // their own street) counts six times, so people come into the street the player is in rather than the ones behind the buildings
        _cands.Clear(); float sum = 0f;
        for (int attempt = 0; attempt < 24 && _cands.Count < 6; attempt++)
        {
            var (link, t) = _near[UnityEngine.Random.Range(0, _near.Count)];
            Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue;
            float side = Mathf.Lerp(lo, hi, UnityEngine.Random.value); var p = Graph.Point(link, t, side); var local = WorldStreamer.ToLocal(p);
            float d = Vector3.Distance(eye, local + Vector3.up * 1.5f); if (d < P.spawn_m[0] || d > Mathf.Min(P.spawn_m[1], Cutoff)) continue;
            if (!TileLoaded(p)) continue;
            bool crowded = false; foreach (var o in Walkers) if ((o.local - local).sqrMagnitude < 16f) { crowded = true; break; } if (crowded) continue;
            if (!Ground(local.x, local.z, p.y + 1.0f, out float gy)) continue;
            if (!NavMesh.SamplePosition(new Vector3(local.x, gy, local.z), out _, 0.6f, NavMesh.AllAreas)) continue;
            var w = new Walker { owner = this, link = link, t = t, side = side, y = gy, local = new Vector3(local.x, gy, local.z), grounded = true };
            if (InView(w)) continue;   // PROTOTYPE-002: never appears in view
            bool street = Clear(eye, w.local + Vector3.up * 1.5f, null); float wt = street ? 6f : 1f; sum += wt; _cands.Add((w, wt, street));
        }
        if (_cands.Count == 0) return;
        float r = UnityEngine.Random.value * sum; var pick = _cands[_cands.Count - 1];
        foreach (var c in _cands) { if ((r -= c.weight) <= 0f) { pick = c; break; } }
        Make(pick.w);
        if (pick.street && UnityEngine.Random.value < 0.7f)
        {   // in the player's street: most set off towards the player, so they are seen walking past
            var toward = eye - pick.w.local; toward.y = 0; int d = Vector3.Dot(Graph.Dir(pick.w.link), toward) >= 0f ? 1 : -1;
            if (d != pick.w.dir) { pick.w.dir = d; pick.w.yaw = Quaternion.LookRotation(Graph.Dir(pick.w.link) * d).eulerAngles.y; pick.w.body.transform.rotation = Quaternion.Euler(0, pick.w.yaw, 0); }
        }
    }
    readonly List<(Walker w, float weight, bool street)> _cands = new List<(Walker, float, bool)>();

    void Nearby(Vector3 trueEye)
    {
        _near.Clear(); float r = Mathf.Min(P.spawn_m[1], Cutoff); int c = Mathf.CeilToInt(r / 32f), cx = Mathf.FloorToInt(trueEye.x / 32f), cz = Mathf.FloorToInt(trueEye.z / 32f);
        for (int i = -c; i <= c; i++) for (int j = -c; j <= c; j++) if (_grid.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var li)) foreach (var k in li) _near.Add(_spots[k]);
    }

    bool TileLoaded(Vector3 truePos) { var s = WorldStreamer.Instance; if (!s) return true; foreach (var t in s.tiles) if (t.Contains(truePos)) return s.IsLoaded(t.scene); return false; }

    void Make(Walker w, bool counted = true)
    {
        uint n = (uint)(_made++); w.seed = Hash(_seedBase ^ (n * 2654435761u)); if (w.seed == 0) w.seed = 1; w.rng = Hash(w.seed ^ 0xA511E9B3u) | 1u;
        w.bodyIndex = (int)(Hash(w.seed ^ 0x51ED27u) >> 7 & 3); w.body = Body(w.bodyIndex); w.body.Dress(w.seed, P.shirts.Length, P.trousers.Length);
        w.walkSpeed = w.Range(P.walk_m_s); w.fleeSpeed = w.Range(P.flee_m_s); w.speed = w.walkSpeed; w.keep = (w.Next() < 0.5f ? -1f : 1f) * w.Next() * 0.6f;
        w.dir = w.Next() < 0.5f ? 1 : -1; w.heard = NoiseSystem.Latest; w.nextGuard = Time.time + w.Next() * 0.5f;
        w.yaw = Quaternion.LookRotation(Graph.Dir(w.link) * w.dir).eulerAngles.y; w.body.transform.SetPositionAndRotation(w.local, Quaternion.Euler(0, w.yaw, 0)); w.body.gameObject.SetActive(true);
        // never a wall for the player: a walker steps aside (Avoid), and its capsule is there only to take a shot's impact. Set on every
        // placing, as switching a body off forgets it (the Kesar walk check found the player held up 0.3-0.6 m short in narrow places)
        if (_playerCol) foreach (var col in w.body.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(_playerCol, col, true);
        // a stride of its own: never two in step
        w.body.animator.Rebind(); w.body.animator.Play(0, 0, w.Next()); w.body.animator.SetFloat(KesarCitizen.SpeedId, 1.4f);
        Walkers.Add(w); if (counted) { Spawned++; if (InView(w)) SpawnedInView++; OnSpawn?.Invoke(w); }
    }

    KesarCitizen Body(int i)
    {
        var pool = _pool[i]; foreach (var c in pool) if (!c.gameObject.activeSelf) return c;
        var b = Instantiate(_prefabs[i]).GetComponent<KesarCitizen>(); b.name = "Walker " + Bodies[i] + " " + pool.Count; pool.Add(b);
        foreach (var col in b.GetComponentsInChildren<Collider>(true)) _ours.Add(col); Shadows(b); b.gameObject.SetActive(false); return b;
    }

    void Recycle(int i, bool counted = true)
    {
        var w = Walkers[i]; if (counted) { if (InView(w) && w.distance <= Cutoff) RecycledInView++; OnRecycle?.Invoke(w); Recycled++; }
        Walkers.RemoveAt(i);
        w.memory.Clear(); w.body.Clear(); w.body.gameObject.SetActive(false); w.body = null;   // a recycled walker is nobody: nothing is kept
    }

    // ------------------------------------------------------------------ walking

    void Move(Walker w, float dt)
    {
        var g = Graph; var p = P;
        // FEAR-003: gunfire this walker sees
        _listening = w; w.heard = NoiseSystem.Listen(w.local + Vector3.up * 1.6f, 1000f, w.heard, _onNoise); _listening = null;
        if (w.fear > 0f && Time.time > w.fleeUntil) w.fear = Mathf.MoveTowards(w.fear, 0f, dt / Mathf.Max(0.5f, p.calm_s));
        bool fleeing = w.fear > 0.5f;
        if (w.pause > 0f && !fleeing) { w.pause -= dt; w.speed = 0f; }
        else
        {
            w.pause = 0f; float goal = (fleeing ? w.fleeSpeed : w.walkSpeed) * w.slow;
            // held up by someone who does not move on (the player in a narrow lane): after a while it turns back
            w.blocked = w.slow <= 0f ? w.blocked + dt : 0f; if (w.blocked > 3f) { w.blocked = 0f; w.dir = -w.dir; }
            w.speed = Mathf.MoveTowards(w.speed, goal, (fleeing ? 6f : 1.6f) * dt);
            w.t += w.dir * w.speed * dt;
            for (int guard = 0; guard < 4 && (w.t < 0f || w.t > g.links[w.link].length); guard++) Junction(w);
        }
        // across the band: keeps its own side, steps aside for others, never off the pavement
        g.Band(w.link, w.t, out float lo, out float hi); if (hi < lo) { float m = (lo + hi) / 2; lo = hi = m; }
        float want = Mathf.Clamp(w.keep * w.dir + w.avoidSide, lo, hi);
        w.side = Mathf.MoveTowards(w.side, want, (Mathf.Abs(w.avoidSide) > 0 ? 0.9f : 0.35f) * dt);
        if (w.side < lo || w.side > hi) w.side = Mathf.MoveTowards(w.side, Mathf.Clamp(w.side, lo, hi), 1.5f * dt);
        var tp = g.Point(w.link, w.t, w.side); var lp = WorldStreamer.ToLocal(tp);
        // the ground: what the colliders say is under the feet (kerb, ramp, slope), followed smoothly, never snapped
        if (Ground(lp.x, lp.z, Mathf.Max(w.y, tp.y) + 0.6f, out float gy)) { w.grounded = true; w.lost = 0; float rate = Mathf.Abs(gy - w.y) > 0.3f ? 20f : 2.2f; w.y = Mathf.MoveTowards(w.y, gy, rate * dt); }
        else if (++w.lost > 10) w.grounded = false;
        var to = new Vector3(lp.x, w.y, lp.z); var step = to - w.local; step.y = 0; w.local = to;
        if (step.sqrMagnitude > 1e-6f) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Quaternion.LookRotation(step).eulerAngles.y, 300f * dt);
        w.body.transform.SetPositionAndRotation(w.local, Quaternion.Euler(0, w.yaw, 0));
        // never off the navmesh (twice a second, staggered)
        if (Time.time >= w.nextGuard) { w.nextGuard = Time.time + 0.5f; w.onNavmesh = NavMesh.SamplePosition(w.local, out _, 0.6f, NavMesh.AllAreas); if (!w.onNavmesh) OffNavmesh++; }
        // the stride matches the pace: the walk or run clip at its own speed, scaled (no blend into idle, so the feet do not slide)
        var an = w.body.animator; bool run = w.speed > 2.8f;
        an.SetFloat(KesarCitizen.SpeedId, w.speed < 0.15f ? 0f : run ? 4.8f : 1.4f); an.speed = w.speed < 0.15f ? 1f : Mathf.Clamp(w.speed / (run ? w.body.runClipSpeed : w.body.walkClipSpeed), 0.5f, 2f);
        an.SetFloat(KesarCitizen.FearId, w.fear);
    }

    /// <summary>At the end of a link: on to another (mostly ahead, sometimes over a zebra), now and then a pause or a turn back; away from
    /// danger when frightened.</summary>
    void Junction(Walker w)
    {
        var g = Graph; var l = g.links[w.link]; bool atB = w.t > l.length; int node = atB ? l.b : l.a; float over = atB ? w.t - l.length : -w.t;
        var pos = g.Point(w.link, Mathf.Clamp(w.t, 0, l.length), w.side); var travel = g.Dir(w.link) * w.dir; bool fleeing = w.fear > 0.5f;
        int pick = -1; float best = float.MinValue, total = 0f; var at = g.at[node];
        if (fleeing)
        {
            var from = WorldStreamer.ToTrue(w.fleeFrom); foreach (var c in at) { float d = (g.nodes[g.Other(c, node)] - from).sqrMagnitude; if (c == w.link) d *= 0.5f; if (d > best) { best = d; pick = c; } }
        }
        else if (w.hold) { foreach (var c in at) { if (c == w.link) continue; var d = g.links[c].a == node ? g.Dir(c) : -g.Dir(c); float dot = Vector3.Dot(d, travel); if (dot > best) { best = dot; pick = c; } } }
        else if (!(w.Next() < P.turn_chance))
        {
            for (int pass = 0; pass < 2 && pick < 0; pass++)
            {
                float r = pass == 1 ? w.Next() * total : 0f;
                foreach (var c in at)
                {
                    if (c == w.link) continue; var d = g.links[c].a == node ? g.Dir(c) : -g.Dir(c); float wt = 0.2f + Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, travel)), 2f); if (g.links[c].kind == KesarWalkGraph.Zebra) wt *= 0.6f;
                    if (pass == 0) total += wt; else if ((r -= wt) <= 0f) { pick = c; break; }
                }
            }
        }
        if (pick < 0) pick = w.link;   // a dead end or a turn: back the way it came
        var nl = g.links[pick]; int nd = nl.a == node ? 1 : -1; var dir = g.Dir(pick);
        // carry on from where it stands (no jump): its place measured along and across the new link
        var off = pos - g.nodes[node]; off.y = 0; float along = Vector3.Dot(off, dir), across = Vector3.Dot(off, new Vector3(-dir.z, 0, dir.x));
        w.link = pick; w.dir = nd; w.side = across;
        w.t = Mathf.Clamp((nd > 0 ? 0f : nl.length) + along + nd * over, 0f, nl.length);
        if (!fleeing && !w.hold && w.Next() < P.pause_chance) w.pause = w.Range(P.pause_s);
    }

    /// <summary>Walkers keep out of each other's way: one coming up behind or meeting another steps to the side the band allows, or
    /// slows to follow when there is no room.</summary>
    void Avoid()
    {
        foreach (var w in Walkers) { w.avoidSide = 0f; w.slow = 1f; }
        bool hasPlayer = _playerCol; var player = hasPlayer ? _playerCol.transform.position : default;
        for (int i = 0; i < Walkers.Count; i++)
        {
            var a = Walkers[i]; var ta = Graph.Dir(a.link) * a.dir;
            for (int j = hasPlayer ? -1 : 0; j < Walkers.Count; j++)
            {
                if (i == j) continue; var bAt = j < 0 ? player : Walkers[j].local;   // -1: the player, kept clear of like anyone else
                var d = bAt - a.local; d.y = 0; float dist = d.magnitude; if (dist > 2.4f || dist < 1e-4f) continue;
                float ahead = Vector3.Dot(d, ta); if (ahead <= 0f) continue;
                float lateral = Vector3.Dot(d, new Vector3(-ta.z, 0, ta.x));   // + : b is to a's left
                if (Mathf.Abs(lateral) > 0.75f) continue;
                Graph.Band(a.link, a.t, out float lo, out float hi);
                float sideNow = a.side * a.dir, push = lateral >= 0f ? -0.8f : 0.8f;   // to the other side, in a's own frame
                float to = (sideNow + push) * a.dir; bool room = to >= lo - 0.01f && to <= hi + 0.01f;
                if (!room) { push = -push; to = (sideNow + push) * a.dir; room = to >= lo - 0.01f && to <= hi + 0.01f; }
                if (room) a.avoidSide = (sideNow + push) * a.dir - a.keep * a.dir;   // Move aims at keep * dir + avoidSide
                else a.slow = Mathf.Min(a.slow, dist < 1.0f ? 0f : 0.6f);
            }
        }
    }

    bool Ground(float x, float z, float fromY, out float y)
    {
        y = 0f; int n = Physics.RaycastNonAlloc(new Vector3(x, fromY, z), Vector3.down, _hits, 4f, ~0, QueryTriggerInteraction.Ignore); float best = float.MinValue;
        for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_ours.Contains(c) || c == _playerCol) continue; if (_hits[i].point.y > best) best = _hits[i].point.y; }
        if (best == float.MinValue) return false; y = best; return true;
    }

    // ------------------------------------------------------------------ seeing and being seen

    /// <summary>In the player's view: inside the camera's frustum, nearer than the haze, and not hidden behind anything.</summary>
    public bool InView(Walker w)
    {
        if (!_eye) return false; var eye = _eye.transform.position; float d = Vector3.Distance(eye, w.local + Vector3.up * 1.5f); if (d > Cutoff) return false;
        if (!GeometryUtility.TestPlanesAABB(_planes, new Bounds(w.local + Vector3.up * 0.9f, new Vector3(0.9f, 2.0f, 0.9f)))) return false;
        foreach (var h in new[] { 1.65f, 1.0f, 0.3f }) if (Clear(eye, w.local + Vector3.up * h, null)) return true;
        return false;
    }

    bool Clear(Vector3 from, Vector3 to, GameObject ignore)
    {
        var d = to - from; float len = d.magnitude; if (len < 1e-3f) return true; int n = Physics.RaycastNonAlloc(from, d / len, _hits, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_ours.Contains(c) || c == _playerCol || ignore && c.transform.root == ignore.transform.root) continue; return false; }
        return true;
    }

    internal bool CanSee(Walker w, Vector3 at, GameObject ignore, float within)
    {
        var eye = w.local + Vector3.up * 1.6f; var d = at - eye; float range = within > 0 ? within : P.fear_sight_m; if (d.magnitude > range) return false;
        var fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward; var flat = new Vector3(d.x, 0, d.z); if (flat.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, flat) > P.fear_view_deg / 2f) return false;
        return Clear(eye, at, ignore);
    }

    void Frighten(Walker w, Vector3 from)
    {
        if (w.fear < 0.5f) Frightened++;
        w.fear = 1f; w.fleeFrom = from; w.fleeUntil = Time.time + w.Range(P.flee_s); w.pause = 0f;
        var away = w.local - from; away.y = 0; if (Vector3.Dot(Graph.Dir(w.link) * w.dir, away) < 0f) w.dir = -w.dir;   // turns from it at once
    }

    /// <summary>A shot struck this walker: an impact only (nobody is harmable in FP1.4); it runs, having seen where it came from.</summary>
    public void Struck(KesarCitizen body, Vector3 from) { foreach (var w in Walkers) if (w.body == body) Frighten(w, from); }

    /// <summary>A walker placed where a picture or a check wants it (it then walks by the same rules, held: straight on, never recycled).
    /// Not used in play.</summary>
    public Walker Place(int body, int link, float t, int dir, float side, bool hold = true)
    {
        var p = WorldStreamer.ToLocal(Graph.Point(link, t, side)); float y = p.y; Ground(p.x, p.z, p.y + 1.0f, out y);
        var w = new Walker { owner = this, link = link, t = t, side = side, y = y, local = new Vector3(p.x, y, p.z), grounded = true, hold = hold };
        Make(w, false); if (body >= 0 && body != w.bodyIndex) { w.body.Clear(); w.body.gameObject.SetActive(false); w.bodyIndex = body; w.body = Body(body); w.body.Dress(w.seed, P.shirts.Length, P.trousers.Length); w.body.gameObject.SetActive(true); }
        w.dir = dir; w.pause = 0f; w.yaw = Quaternion.LookRotation(Graph.Dir(link) * dir).eulerAngles.y; w.body.transform.SetPositionAndRotation(w.local, Quaternion.Euler(0, w.yaw, 0)); return w;
    }

    /// <summary>Starts the seeds again from a fixed base (pictures and measurements that must repeat).</summary>
    public void Reseed(uint seedBase) { _seedBase = seedBase; _made = 0; }

    /// <summary>Recycles every walker (tests and pictures).</summary>
    public void Clear() { for (int i = Walkers.Count - 1; i >= 0; i--) Recycle(i, false); }

    /// <summary>NPC-007's slot (not built): the walkers within <paramref name="radius"/> of a point.</summary>
    public void Near(Vector3 local, float radius, List<Walker> into) { into.Clear(); float r2 = radius * radius; foreach (var w in Walkers) if ((w.local - local).sqrMagnitude <= r2) into.Add(w); }

    // ------------------------------------------------------------------ detail

    readonly List<Walker> _order = new List<Walker>(32);
    void Detail()
    {
        _order.Clear(); _order.AddRange(Walkers); _order.Sort((a, b) => a.distance.CompareTo(b.distance));
        int full = 0, allowed = WorldSettings.People.full[Tier]; float fullR = WorldSettings.People.full_within_m[Tier];
        foreach (var w in _order)
        {
            bool free = full < allowed && w.distance <= fullR && GeometryUtility.TestPlanesAABB(_planes, new Bounds(w.local + Vector3.up * 0.9f, new Vector3(0.9f, 2.0f, 0.9f)));
            int lv = w.distance > Cutoff ? -1 : KesarCitizen.LevelAt(w.distance, Tier, free); if (lv == 0) full++;
            w.body.Show(lv);
        }
        FullShownMax = Mathf.Max(FullShownMax, full);
    }

    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16; return x; }
}
