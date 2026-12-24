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
public sealed partial class KesarPeople : MonoBehaviour
{
    [Tooltip("The walking routes, written by the Kesar builder (KesarWalkGraph as JSON).")] public TextAsset graphFile;

    public static KesarPeople Instance { get; private set; }
    /// <summary>Tests: a count to keep instead of the tier's (-1 = the tier's), a host/client override, a fixed seed base.</summary>
    public static int CountOverride = -1, ShadowLevelsOverride = -1; public static bool? AuthorityOverride; public static uint? SeedBaseOverride;
    /// <summary>Tests and the benchmark: density by place on or off instead of WorldSettings people.density.on (null = the setting's).</summary>
    public static bool? DensityOverride;
    /// <summary>The hour of day (0-24) the density's hour curves read, when people.density.use_clock is on. Not wired: nothing sets it until
    /// the clock's owner agrees (it would be <c>() =&gt; (float)KesarClock.Instance.HourOfDay</c>, never a second clock, TIME-005).</summary>
    public static Func<float> HourSource;
    /// <summary>NPC-013 (proposed): a count configuration by name instead of people.count_config ("approved" = the tier's 8/16/24, or one of
    /// people.experimental_names, for comparison only). Null = the command line's -kesarPeopleCounts, else the setting's.</summary>
    public static string CountConfigOverride;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; CountOverride = -1; ShadowLevelsOverride = -1; AuthorityOverride = null; SeedBaseOverride = null; DensityOverride = null; HourSource = null; _density = null; _counts = null; CountConfigOverride = null; _configName = null; _configWant = null; _configCount = -2; _arg = null; _argRead = false; ProfileOverride = null; _profile = null; _profileWant = null; _profileResolved = false; _profileArg = null; _profileArgRead = false; ProfileStamp = 0; _densityStamp = -1; _crowd = null; _crowdStamp = -1; }

    static readonly string[] Bodies = { "MaleA", "MaleB", "FemaleA", "FemaleB" };
    public enum Origin : byte { Street, Corner, Door, Haze, Fill }

    /// <summary>One passer-by: who it is for now (a seed, a route, a mood), wearing a body (its look). Never saved.</summary>
    public sealed partial class Walker
    {
        public uint seed; public KesarCitizen body; public int bodyIndex;
        public int link, dir = 1; public float t, side, keep, lane, speed, walkSpeed, fleeSpeed, pause, fear, fleeUntil, y, yaw, nextGuard; public Vector3 fleeFrom, local; public bool grounded, onNavmesh = true;
        /// <summary>Placed for a picture or a check: walks straight on, never pauses, turns or is recycled.</summary>
        public bool hold;
        /// <summary>How it came: a street out of view, round a corner, out of a door, out of the haze at the far end, or the covered fill.</summary>
        public Origin origin;
        /// <summary>Stepping out of a doorway to its route (the route point is link, t, side).</summary>
        public bool entering;
        /// <summary>When the player last had it in view (Time.time; looked at four times a second).</summary>
        public float lastSeen = -999f; internal float nextLook;
        public int heard; internal uint rng; internal float shownPace, avoidSide, slow = 1f, blocked; internal Vector3 carry; public float distance; public int lost;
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
    readonly List<KesarCitizen> _live = new List<KesarCitizen>(32);
    static readonly List<KesarCitizen> NoneLive = new List<KesarCitizen>(0);
    /// <summary>The citizens walking now (read-only; kept as they appear and go, no search). For lane A's KesarCarBrain (NPC-010).</summary>
    public static IReadOnlyList<KesarCitizen> Live => Instance ? Instance._live : (IReadOnlyList<KesarCitizen>)NoneLive;
    public KesarWalkGraph Graph { get; private set; }
    /// <summary>What the checks count: spawned, recycled, and how many of either were in view (both must stay 0).</summary>
    public int Spawned, Recycled, SpawnedInView, RecycledInView, Frightened, OffNavmesh, FullShownMax, Blocked, MadeWay, ToBusy;
    /// <summary>With density on: walkers near the player beyond the place's wanted share who made way to farther out (out of view, not kept).</summary>
    public int MadeRoom;
    float _nextNearRecycle;
    /// <summary>Why street spawn places within near_m were turned down (a diagnostic for the checks): too near, crowded, no ground, off the navmesh, no room, in view; and those taken.</summary>
    public readonly int[] NearRejects = new int[7];
    /// <summary>How the people came: placed under the cover, round a corner, out of a door, out of the haze (counted in Spawned too, except Filled).</summary>
    public int Filled, Fills, LeftBehind, FromCorner, FromDoor, FromHaze;
    /// <summary>Milliseconds this frame spent moving walkers (routes, ground, navmesh guard, detail), and its running mean.</summary>
    public float UpdateMs, UpdateMsMean;
    /// <summary>The benchmark's split of <see cref="UpdateMs"/> this frame, by <see cref="Part"/>: walking (routes, ground rays, navmesh guard,
    /// sweeps), contact (Track, Think, Touch), keeping apart (Avoid), detail, appearing and going (spawn, fill, recycle, busy street), physics sync.</summary>
    public readonly float[] PartMs = new float[6];
    public enum Part { Walk, Contact, Avoid, Detail, Spawn, Sync }
    /// <summary>A walker put into a lane narrower than people.density.narrow_lane_m within narrow_near_m of the player (appearing there or turning
    /// into it at a junction, not fleeing): counted on and off, so both runs show the exposure KC-15 is about. Only once the classes exist.</summary>
    public int NarrowNew;
    public event Action<Walker> OnSpawn, OnRecycle;
    public int Tier { get; private set; }
    /// <summary>How many walkers are wanted: a test's CountOverride, else the chosen count configuration's (NPC-013: experimental ones for
    /// comparison only), else the tier's approved count (8/16/24, the default and the fallback).</summary>
    public int Target => CountOverride >= 0 ? CountOverride : ConfigCount >= 0 ? ConfigCount : ProfileCount(Tier) >= 0 ? ProfileCount(Tier) : WorldSettings.People.count[Tier];
    public bool Authority => AuthorityOverride ?? NetSession.IsAuthority;
    public float Cutoff { get; private set; } = 100f;

    readonly List<KesarCitizen>[] _pool = { new List<KesarCitizen>(), new List<KesarCitizen>(), new List<KesarCitizen>(), new List<KesarCitizen>() };
    readonly GameObject[] _prefabs = new GameObject[4];
    readonly HashSet<Collider> _ours = new HashSet<Collider>();
    readonly RaycastHit[] _hits = new RaycastHit[16];
    readonly Plane[] _planes = new Plane[6];
    readonly List<(int link, float t)> _spots = new List<(int, float)>(), _near = new List<(int, float)>(), _nearClose = new List<(int, float)>();
    Dictionary<long, List<int>> _grid;   // 32 m cells of spot indices
    Camera _eye; Collider _playerCol; uint _seedBase; int _made, _shadows = 4; float _nextNear, _meanN;
    void Shadows(KesarCitizen c) { for (int l = 0; l < c.levels.Length; l++) foreach (var r in c.levels[l].renderers) if (r) r.shadowCastingMode = l < _shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
    Action<NoiseSystem.Noise, float> _onNoise; Walker _listening;
    readonly System.Diagnostics.Stopwatch _sw = new System.Diagnostics.Stopwatch();
    WorldSettings.PeopleDoc P => WorldSettings.People;

    void Awake()
    {
        Instance = this; KesarCitizen.Ignore = _ours; Graph = KesarWalkGraph.From(graphFile);
        _seedBase = SeedBaseOverride ?? (uint)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
        _onNoise = (n, d) => { if (_listening != null && n.kind == NoiseKind.Gunfire && CanSee(_listening, n.position + Vector3.up * 1.4f, n.source, P.fear_sight_m)) Frighten(_listening, n.position); };
        for (int i = 0; i < 4; i++) _prefabs[i] = Resources.Load<GameObject>("KesarPeople/" + Bodies[i]);
        KesarCitizen.SetPalettes(P.shirts, P.trousers);
        if (Graph == null) { Debug.LogWarning("[Kesar] no walking routes: no walkers"); enabled = false; return; }
        if (Array.Exists(_prefabs, p => !p)) { Debug.LogError("[Kesar] a citizen prefab is missing: no walkers"); enabled = false; return; }
        if (RuleParams.Text("PROTOTYPE-002", "replacement_policy") != "recycle_out_of_view") Debug.LogWarning("[Kesar] PROTOTYPE-002's policy is not recycle_out_of_view; walkers keep to it as the only policy built");
        Places(); TestHooks();   // lane A's car cases only (KesarSaveStage.Asked)
        // a busy street's places, about 3 m apart, on its short pieces too (a bazaar's routes come in 2 m pieces, which _spots leaves out)
        for (int l = 0; l < Graph.links.Length; l++) if (Graph.links[l].bazaar) for (float t = Mathf.Min(1.5f, Graph.links[l].length / 2f); t < Graph.links[l].length; t += 3f) { var p = Graph.Point(l, t, 0f); bool there = false; foreach (var (l2, t2) in _busyAll) if ((Graph.Point(l2, t2, 0f) - p).sqrMagnitude < 6f) { there = true; break; } if (!there) _busyAll.Add((l, t)); }
        if (WorldStreamer.Instance) { WorldStreamer.Instance.TileChanged += (s, loaded) => { _nextNear = 0f; _shopsDirty = true; }; WorldStreamer.Instance.Shifted += by => { foreach (var w in Walkers) w.local -= by; }; }   // the bodies moved with the scene; their places follow
    }

    const float PlaceEvery = 4f;
    /// <summary>Where along the routes people may appear, for the checks.</summary>
    public IReadOnlyList<(int link, float t)> AllPlaces => _spots;

    /// <summary>
    /// The places people can appear at: one about every 4 m of route, measured across joined pieces, so a street cut into short pieces has as
    /// many as one drawn in long ones (pieces under 3 m had none: the northern 350 m of the bazaar was empty, its doors too, FP1.4b).
    /// <paramref name="longPiecesOnly"/> is the old way, for the check's before and after.
    /// </summary>
    public void Places(bool longPiecesOnly = false)
    {
        _spots.Clear(); var L = Graph.links;
        if (longPiecesOnly) for (int l = 0; l < L.Length; l++) for (float t = 2f; t < L[l].length - 1f; t += PlaceEvery) _spots.Add((l, t));
        else
        {
            // walked from the ends of the routes inward, junction by junction, carrying the distance since the last place
            var since = new float[Graph.nodes.Length]; for (int i = 0; i < since.Length; i++) since[i] = -1f; var done = new bool[L.Length]; var queue = new Queue<int>();
            var starts = new List<int>(); for (int n = 0; n < since.Length; n++) if (Graph.at[n].Count == 1) starts.Add(n); for (int n = 0; n < since.Length; n++) starts.Add(n);
            foreach (int start in starts)
            {
                if (since[start] >= 0f || Graph.at[start].Count == 0) continue; since[start] = PlaceEvery / 2f; queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int n = queue.Dequeue();
                    foreach (int l in Graph.at[n])
                    {
                        if (done[l]) continue; done[l] = true; bool fromA = L[l].a == n; int other = fromA ? L[l].b : L[l].a; float len = L[l].length, last = -since[n], t = Mathf.Max(0f, PlaceEvery - since[n]);
                        for (; t <= len; t += PlaceEvery) { if (since[other] >= 0f && len - t + since[other] < PlaceEvery / 2f) break; _spots.Add((l, fromA ? t : len - t)); last = t; }
                        float left = len - last; if (since[other] < 0f) { since[other] = left; queue.Enqueue(other); } else since[other] = Mathf.Min(since[other], left);
                    }
                }
            }
        }
        _grid = new Dictionary<long, List<int>>(); for (int i = 0; i < _spots.Count; i++) { var p = Graph.Point(_spots[i].link, _spots[i].t, 0); long k = Cell(p); if (!_grid.TryGetValue(k, out var li)) _grid[k] = li = new List<int>(); li.Add(i); }
        Doors(); _nextNear = 0f;
    }

    /// <summary>For the checks: why nobody can stand at this place, null when somebody can (its tile must be loaded).</summary>
    public string PlaceBlocked(int link, float t)
    {
        Graph.Band(link, t, out float lo, out float hi); if (hi < lo) return "no width"; string why = null;
        for (int i = 0; i <= 8; i++)
        {
            var p = Graph.Point(link, t, Mathf.Lerp(lo, hi, i / 8f)); if (!TileLoaded(p)) return "tile not loaded"; var l = WorldStreamer.ToLocal(p);
            if (!Ground(l.x, l.z, p.y + 1f, out float gy)) { why ??= "no ground"; continue; } l.y = gy;
            if (!NavMesh.SamplePosition(l, out _, 0.6f, NavMesh.AllAreas)) { why = "off the navmesh"; continue; } if (!Room(l)) { why = "something stands there"; continue; }
            return null;
        }
        return why;
    }

    /// <summary>For the checks: whether someone can step out of door <paramref name="i"/> (seen from 40 m off, nobody about); if not, why.</summary>
    public string DoorBlocked(int i)
    {
        if (_doorLink[i] < 0) return "no route within 8 m"; var was = (int[])DoorNo.Clone(); var w = AtDoor(i, WorldStreamer.ToLocal(Graph.doors[i]) + new Vector3(0f, 0f, 40f)); if (w != null) return null;
        var names = new[] { "tile not loaded", "no ground", "no way out", "no floor in front", "no room at the door", "no room on the route", "looked at", "crowded" }; for (int k = 0; k < names.Length; k++) if (DoorNo[k] != was[k]) return names[k]; return "?";
    }

    void OnDestroy() { if (Instance == this) { Instance = null; if (KesarSaveStage.Asked) { KesarSaveStage.PlacePerson = null; KesarSaveStage.ReleasePerson = null; } } if (_cover) Destroy(_cover.gameObject); }

    // ------------------------------------------------------------------ the covered fill

    bool _fillPending = true, _coverFade, _seenEye; Vector3 _lastTrueEye; Canvas _cover; UnityEngine.UI.Image _coverImage;

    /// <summary>After every script has moved the player this frame: a jump of more than 25 m (the start, a map jump, a rescue; an origin shift
    /// is not one, it is measured in true coordinates) puts the cover up before the frame is drawn; the fill waits for the ground under the
    /// player, then the cover fades over half a second.</summary>
    void LateUpdate()
    {
        if (!Authority || !_eye) return;
        var te = WorldStreamer.ToTrue(_eye.transform.position);
        if (!_seenEye || (te - _lastTrueEye).sqrMagnitude > 25f * 25f) { _fillPending = true; _coverFade = false; Cover(1f); }
        _seenEye = true; _lastTrueEye = te;
        if (_coverFade && _coverImage) { var c = _coverImage.color; c.a = Mathf.MoveTowards(c.a, 0f, Time.unscaledDeltaTime / 0.5f); Cover(c.a); if (c.a <= 0f) _coverFade = false; }
    }

    void Cover(float a)
    {
        if (!_cover)
        {
            var go = new GameObject("Arrival cover"); DontDestroyOnLoad(go); _cover = go.AddComponent<Canvas>(); _cover.renderMode = RenderMode.ScreenSpaceOverlay; _cover.sortingOrder = 30000;
            var img = new GameObject("black").AddComponent<UnityEngine.UI.Image>(); img.transform.SetParent(go.transform, false); img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; _coverImage = img;
        }
        _coverImage.color = new Color(0f, 0f, 0f, a); _cover.enabled = a > 0.001f;
    }

    /// <summary>The street filled at once, behind the cover: people placed along the routes around the player, ahead of them too (the
    /// visible street counts four times), 4 m apart at least, on loaded ground and the navmesh.</summary>
    public void Fill()
    {
        // the people left behind go first (the cover is up: nobody sees them go), then the street around the player is filled
        for (int i = Walkers.Count - 1; i >= 0; i--) if (!Walkers[i].hold) { Recycle(i, false); LeftBehind++; }
        Fills++; var eye = _eye.transform.position; var trueEye = WorldStreamer.ToTrue(eye); Nearby(trueEye); GeometryUtility.CalculateFrustumPlanes(_eye, _planes);
        float reach = Mathf.Min(P.spawn_m[1], Cutoff); var picks = new List<(Walker w, float weight)>(); float sum = 0f; bool dens = DensityOn;
        float nearW = 1f; if (dens) { _trueEye = trueEye; _nextShare = 0f; Classes(); var dd = Density; nearW = Mathf.Lerp(1f, dd.fill_near, dd.near_max_share > dd.near_min_share ? Mathf.InverseLerp(dd.near_min_share, dd.near_max_share, NearShare()) : 1f); }   // near counts more where the place wants more near
        for (int i = 0; i < _near.Count; i++)
        {
            var (link, t) = _near[i]; Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue;
            float side = Mathf.Lerp(lo, hi, UnityEngine.Random.value); var p = Graph.Point(link, t, side); var local = WorldStreamer.ToLocal(p); float d = Vector3.Distance(eye, local);
            if (d < 5f || d > reach || !TileLoaded(p)) continue;
            if (dens && NarrowNear(link)) continue;   // no new walker in a lane two people cannot pass in, near the player (KC-15)
            if (!Ground(local.x, local.z, p.y + 1.0f, out float gy) || !NavMesh.SamplePosition(new Vector3(local.x, gy, local.z), out _, 0.6f, NavMesh.AllAreas) || !Room(new Vector3(local.x, gy, local.z))) continue;
            var w = new Walker { owner = this, link = link, t = t, side = side, y = gy, local = new Vector3(local.x, gy, local.z), grounded = true, origin = Origin.Fill };
            float wt = InView(w) ? 4f : 1f;
            if (dens) { wt *= ClassWeight(link); if (d <= P.near_m) wt *= nearW; }   // by place, and nearer the player (the same count)
            else if (Graph.links[link].bazaar && P.busy_bazaar > 0f) wt *= P.busy_bazaar;
            if (wt <= 0f) continue; picks.Add((w, wt)); sum += wt;
        }
        while (Walkers.Count < Target && picks.Count > 0)
        {
            float r = UnityEngine.Random.value * sum; int k = picks.Count - 1; for (int i = 0; i < picks.Count; i++) if ((r -= picks[i].weight) <= 0f) { k = i; break; }
            var w = picks[k].w; sum -= picks[k].weight; picks.RemoveAt(k);
            bool crowded = false; foreach (var o in Walkers) if ((o.local - w.local).sqrMagnitude < 16f) { crowded = true; break; } if (crowded) continue;
            Make(w, false); Filled++;
        }
    }

    // ------------------------------------------------------------------ doors

    int[] _doorLink; float[] _doorT, _doorSide; Dictionary<long, List<int>> _doorGrid;
    /// <summary>Each building door joined to the nearest route point within 8 m (its band's middle), for people stepping out.</summary>
    void Doors()
    {
        var d = Graph.doors ?? new Vector3[0]; _doorLink = new int[d.Length]; _doorT = new float[d.Length]; _doorSide = new float[d.Length]; _doorGrid = new Dictionary<long, List<int>>();
        for (int i = 0; i < d.Length; i++)
        {
            _doorLink[i] = -1; float best = 8f * 8f;
            for (int cx = -1; cx <= 1; cx++) for (int cz = -1; cz <= 1; cz++)
                if (_grid.TryGetValue(((long)(Mathf.FloorToInt(d[i].x / 32f) + cx) << 32) ^ (uint)(Mathf.FloorToInt(d[i].z / 32f) + cz), out var li))
                    foreach (var k in li)
                    {
                        var (link, t0) = _spots[k]; var l = Graph.links[link]; var a = Graph.nodes[l.a]; var dir = Graph.Dir(link); float end = Mathf.Min(0.5f, l.length / 2f), t = Mathf.Clamp(Vector3.Dot(d[i] - a, dir), end, l.length - end);
                        Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue; var q = Graph.Point(link, t, (lo + hi) / 2f); float dd = (q - d[i]).sqrMagnitude;
                        if (dd < best && Mathf.Abs(q.y - d[i].y) < 1.2f) { best = dd; _doorLink[i] = link; _doorT[i] = t; _doorSide[i] = (lo + hi) / 2f; }
                    }
            if (_doorLink[i] < 0) continue; long c = Cell(d[i]); if (!_doorGrid.TryGetValue(c, out var g)) _doorGrid[c] = g = new List<int>(); g.Add(i);
        }
    }

    /// <summary>Someone steps out of a door: a door 8-80 m off with its route point, never one the player is looking at from closer than 30 m.</summary>
    readonly List<(int door, float w)> _doorPick = new List<(int, float)>(12);
    bool FromADoor(Vector3 eye, Vector3 trueEye)
    {
        if (_doorGrid == null || _doorGrid.Count == 0) return false; int c = 3, cx = Mathf.FloorToInt(trueEye.x / 32f), cz = Mathf.FloorToInt(trueEye.z / 32f);
        // a door chosen like a street place: a shop on a bazaar street and a door ahead of the player count more (up to 12 doors looked at)
        _doorPick.Clear(); float dsum = 0f; var fw = _eye.transform.forward; fw.y = 0;
        for (int k = 0; k < 24 && _doorPick.Count < 12; k++)
        {
            if (!_doorGrid.TryGetValue(((long)(cx + UnityEngine.Random.Range(-c, c + 1)) << 32) ^ (uint)(cz + UnityEngine.Random.Range(-c, c + 1)), out var lk)) continue;
            int di = lk[UnityEngine.Random.Range(0, lk.Count)]; var to = WorldStreamer.ToLocal(Graph.doors[di]) - eye; to.y = 0;
            float wt = 1f;
            if (DensityOn) { if (_doorLink[di] < 0 || NarrowNear(_doorLink[di])) continue; wt = ClassWeight(_doorLink[di]); if (wt <= 0f) continue; }   // by place; never into a narrow lane near the player
            else if (_doorLink[di] >= 0 && Graph.links[_doorLink[di]].bazaar && P.busy_bazaar > 0f) wt *= P.busy_bazaar;
            if (to.sqrMagnitude > 1e-4f && fw.sqrMagnitude > 1e-4f) wt *= 1f + 2f * Mathf.Max(0f, Vector3.Dot(to.normalized, fw.normalized));
            _doorPick.Add((di, wt)); dsum += wt;
        }
        for (int attempt = 0; attempt < 6 && _doorPick.Count > 0; attempt++)
        {
            float r = UnityEngine.Random.value * dsum; int pi = _doorPick.Count - 1; for (int q = 0; q < _doorPick.Count; q++) if ((r -= _doorPick[q].w) <= 0f) { pi = q; break; }
            int i = _doorPick[pi].door; dsum -= _doorPick[pi].w; _doorPick.RemoveAt(pi);
            var w = AtDoor(i, eye); if (w == null) continue;
            Make(w); FromDoor++; FaceRoute(w); return true;
        }
        return false;
    }

    /// <summary>Someone about to step out of this door, or null: it is too near or far, looked at from closer than 30 m, has no room, or
    /// somebody stands there.</summary>
    /// <summary>For the checks: why doors were not used (distance or tile, ground, no way out, no floor at the start, no room at the start, none on the route, looked at from close, crowded, used).</summary>
    public readonly int[] DoorNo = new int[9];
    Walker AtDoor(int i, Vector3 eye)
    {
        var door = Graph.doors[i]; var local = WorldStreamer.ToLocal(door); float d = Vector3.Distance(eye, local);
        if (d < 8f || d > 80f || _doorLink[i] < 0 || !TileLoaded(door)) { DoorNo[0]++; return null; }
        if (!Ground(local.x, local.z, door.y + 1.0f, out float gy) || !NavMesh.SamplePosition(new Vector3(local.x, gy, local.z), out _, 0.6f, NavMesh.AllAreas)) { DoorNo[1]++; return null; }
        // out of the doorway, not out of the leaf: the start is 0.5 m from the door towards its route point, and both it and the route
        // point must have room for a person (a shut leaf, a wall); a door without room is not used
        var routeAt = WorldStreamer.ToLocal(Graph.Point(_doorLink[i], _doorT[i], _doorSide[i])); var outward = routeAt - local; outward.y = 0; if (outward.sqrMagnitude < 0.36f) { DoorNo[2]++; return null; }
        var startAt = local + outward.normalized * 0.5f; if (!Ground(startAt.x, startAt.z, gy + 0.6f, out gy)) { DoorNo[3]++; return null; } startAt.y = gy;
        if (!Room(startAt)) { DoorNo[4]++; return null; } if (!Room(new Vector3(routeAt.x, routeAt.y, routeAt.z))) { DoorNo[5]++; return null; }
        var w = new Walker { owner = this, link = _doorLink[i], t = _doorT[i], side = _doorSide[i], y = gy, local = startAt, grounded = true, origin = Origin.Door, entering = true };
        if (d < 30f && InView(w)) { DoorNo[6]++; return null; }   // never out of a door the player is looking at from close by
        foreach (var o in Walkers) if ((o.local - w.local).sqrMagnitude < 9f) { DoorNo[7]++; return null; }
        DoorNo[8]++; return w;
    }

    /// <summary>Out of the haze at the far end of a long street: in view, but 5-25 m inside the cut-off, where the haze still hides them,
    /// walking towards the player; they come clear as they come closer, never popping in near.</summary>
    bool FromTheHaze(Vector3 eye)
    {
        float far = Cutoff - 5f, near = Mathf.Max(P.spawn_m[1], Cutoff - 25f); if (near >= far) return false;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            var (link, t) = _spots[UnityEngine.Random.Range(0, _spots.Count)]; var p0 = WorldStreamer.ToLocal(Graph.Point(link, t, 0)); float d0 = Vector3.Distance(eye, p0);
            if (d0 < near || d0 > far) continue;
            Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue; float side = Mathf.Lerp(lo, hi, UnityEngine.Random.value); var p = Graph.Point(link, t, side); var local = WorldStreamer.ToLocal(p);
            if (DensityOn && NarrowNear(link)) continue;
            if (!TileLoaded(p) || !Ground(local.x, local.z, p.y + 1.0f, out float gy) || !Room(new Vector3(local.x, gy, local.z))) continue;
            var w = new Walker { owner = this, link = link, t = t, side = side, y = gy, local = new Vector3(local.x, gy, local.z), grounded = true, origin = Origin.Haze };
            if (!InView(w)) continue;   // the far end of a street the player looks along: other places are the streets' and corners' job
            Make(w); FromHaze++;
            var toward = eye - w.local; toward.y = 0; int dir = Vector3.Dot(Graph.Dir(link), toward) >= 0f ? 1 : -1;
            if (dir != w.dir) { w.dir = dir; w.yaw = Quaternion.LookRotation(Graph.Dir(link) * dir).eulerAngles.y; w.body.transform.rotation = Quaternion.Euler(0, w.yaw, 0); }
            return true;
        }
        return false;
    }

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
        bool dens = DensityOn; _trueEye = WorldStreamer.ToTrue(_eye.transform.position); if (dens) Classes();
        long t0 = Stamp, walk = 0, contact = 0, sp;

        // fewer wanted (a lower tier, a test): out of view, and not one the player has just seen or has beside them
        for (int i = Walkers.Count - 1; i >= 0 && Walkers.Count > Target; i--) if (!Walkers[i].hold && !Kept(Walkers[i]) && !InView(Walkers[i])) Recycle(i);
        int shadows = ShadowLevelsOverride >= 0 ? ShadowLevelsOverride : P.shadow_levels != null && P.shadow_levels.Length == 3 ? P.shadow_levels[Tier] : 4;
        if (shadows != _shadows) { _shadows = shadows; foreach (var pool in _pool) foreach (var c in pool) Shadows(c); }
        // arriving or moved far (the start, a map jump, a rescue): the street is filled while the cover is up, then the cover fades
        if (_fillPending && !KesarSave.Placing && (!WorldStreamer.Instance || !WorldStreamer.Instance.Holding)) { Fill(); _fillPending = false; _coverFade = true; }
        // more wanted: one a frame, only where the player cannot see it
        else if (Walkers.Count < Target) { if (!BusyStreet()) TrySpawn(); }
        sp = Stamp - t0;

        var eye = _eye.transform.position;
        long s0 = Stamp; Track(dt); foreach (var w in Walkers) Think(w, dt); _touched = false; contact += Stamp - s0;
        foreach (var w in Walkers)
        {
            s0 = Stamp; w.before = WorldStreamer.ToTrue(w.local); Move(w, dt); long s1 = Stamp; Touch(w, dt); long s2 = Stamp; walk += s1 - s0; contact += s2 - s1;
            w.distance = Vector3.Distance(eye, w.local + Vector3.up * 1.5f); if (Time.time >= w.nextLook) { w.nextLook = Time.time + 0.25f; if (InView(w)) w.lastSeen = Time.time; }
        }
        s0 = Stamp; _anyTouch = _touched; Avoid(); Cars(); long s3 = Stamp; PartMs[(int)Part.Avoid] = Ms(s3 - s0);   // cars after Avoid: NPC-011's step aside and pace hold over its reset
        Detail(); s0 = Stamp; PartMs[(int)Part.Detail] = Ms(s0 - s3);
        float beyond = dens ? Density.recycle_beyond_m : P.recycle_beyond_m;
        for (int i = Walkers.Count - 1; i >= 0; i--)
        {
            var w = Walkers[i];
            bool gone = w.distance > Cutoff, far = w.distance > beyond, lost = !w.grounded || !w.onNavmesh;
            if (!w.hold && !Engaged(w) && (gone || far && !Kept(w) || lost) && (gone || !InView(w))) Recycle(i);
        }
        // the people stay where the player is: with too few near, the farthest one out of view makes way (placed again near, out of view).
        // With density on, a larger share is kept near and the one making way may be nearer (the same count, PROTOTYPE-002 unchanged).
        if (Walkers.Count >= Target && Time.time >= _nextNearRecycle && P.near_m > 0f)
        {
            _nextNearRecycle = Time.time + 0.4f; int near = 0, far = -1, outer = -1; float farD = dens ? Mathf.Max(P.near_m, Density.make_way_beyond_m) : P.near_m * 1.4f, outD = 0f; float share = dens ? NearShare() : P.near_share;
            for (int i = 0; i < Walkers.Count; i++)
            {
                var w = Walkers[i]; if (w.distance <= P.near_m) { near++; if (dens && !w.hold && w.distance > outD && !Kept(w) && !OnBusy(w) && !InView(w)) { outD = w.distance; outer = i; } }
                else if (!w.hold && w.distance > farD && !Kept(w) && !OnBusy(w) && !InView(w)) { farD = w.distance; far = i; }
            }
            _nearCount = near;
            if (near < share * Target && far >= 0) { Recycle(far); MadeWay++; }
            // NPC-013: more near than this place wants (a quiet street): the outermost one near, out of view and not kept, goes to farther out
            else if (dens && outer >= 0 && near > share * Target * (1f + Density.near_over) + 1f) { Recycle(outer); MadeRoom++; _nearCount--; }
            else BusyStreet();
        }
        sp += Stamp - s0; s0 = Stamp;
        // the player's own movement next frame meets the bodies where they are now (transforms reach physics only when told to)
        foreach (var w in Walkers) if (w.distance < 15f) { Physics.SyncTransforms(); break; }
        PartMs[(int)Part.Sync] = Ms(Stamp - s0); PartMs[(int)Part.Walk] = Ms(walk); PartMs[(int)Part.Contact] = Ms(contact); PartMs[(int)Part.Spawn] = Ms(sp);
        _sw.Stop(); UpdateMs = (float)_sw.Elapsed.TotalMilliseconds; _meanN = Mathf.Min(_meanN + 1, 600); UpdateMsMean += (UpdateMs - UpdateMsMean) / _meanN;
    }

    // ------------------------------------------------------------------ busy streets

    /// <summary>Beside the player or seen a moment ago: never taken away to be placed elsewhere, not even behind the player's back.</summary>
    bool Kept(Walker w) => Engaged(w) || w.distance < P.keep_within_m || Time.time - w.lastSeen < P.keep_seen_s;

    /// <summary>For the checks: what the busy-street rule last found.</summary>
    public string BusyTrace = "";
    bool _busy; Vector3 _busyDir; readonly List<(int link, float t)> _busyAll = new List<(int, float)>(), _busySpots = new List<(int, float)>();
    /// <summary>On a busy street within reach of the player (who has to be in or near one for it to count).</summary>
    bool OnBusy(Walker w) => _busy && Graph.links[w.link].bazaar && w.distance <= P.busy_street.within_m;

    /// <summary>
    /// A busy street stays busy (WorldSettings people.busy_street; any street with the road data's mark, not one bazaar): while the player is
    /// in or near one, so many people are on it, and so many on each side of the player along it. The sides are the street's, not the
    /// camera's, so turning round changes nothing. If short, one person is placed there by an allowed way (PROTOTYPE-002): somewhere on it
    /// the player cannot see, else out of one of its doors. When everyone is out already, the farthest one in a side street makes way, only
    /// once the new place is found, and never one that is Kept. True: it placed someone.
    /// </summary>
    bool BusyStreet()
    {
        var b = P.busy_street; if (b == null || b.min_on == null || b.min_on.Length != 3 || b.min_each_side == null || b.min_each_side.Length != 3) return false;
        var eye = _eye.transform.position; var trueEye = WorldStreamer.ToTrue(eye); if (Time.time >= _nextNear) { _nextNear = Time.time + 1.5f; Nearby(trueEye); }
        _busySpots.Clear(); float best = float.MaxValue; int at = -1; BusyTrace = $"all {_busyAll.Count}";
        foreach (var (link, t) in _busyAll)
        {
            var p = Graph.Point(link, t, 0f) - trueEye; p.y = 0; float d = p.magnitude;
            if (d < best) { best = d; at = link; } if (d <= b.within_m) _busySpots.Add((link, t));
        }
        _busy = at >= 0 && best <= (_busy ? b.leave_m : b.near_m); if (!_busy) return false;
        var dir = Graph.Dir(at); dir.y = 0; dir.Normalize(); if (Vector3.Dot(dir, _busyDir) < 0f) dir = -dir; _busyDir = dir;   // the same side stays the same side
        int fore = 0, back = 0; foreach (var w in Walkers) if (OnBusy(w)) { if (Vector3.Dot(w.local - eye, dir) >= 0f) fore++; else back++; }
        int side = b.min_each_side[Tier], aim = Mathf.Max(side + b.spare, Mathf.CeilToInt(b.min_on[Tier] / 2f)); aim = Mathf.Min(aim, Target / 2);
        BusyTrace += $" near {best:0} m, spots {_busySpots.Count}, fore {fore} back {back} aim {aim}"; if (fore >= aim && back >= aim) return false;
        int first = fore <= back ? 1 : -1; Walker made = null;
        if ((first > 0 ? fore : back) < aim) made = BusyPlace(eye, dir * first);
        if (made == null && (first > 0 ? back : fore) < aim) { first = -first; made = BusyPlace(eye, dir * first); }
        BusyTrace += made == null ? " no place" : " place"; if (made == null) return false;
        if (Walkers.Count >= Target)
        {   // someone makes way: the farthest in a side street, out of view and not Kept; then the farthest on this street beyond its reach
            int go = -1; float score = -1f;
            for (int i = 0; i < Walkers.Count; i++) { var w = Walkers[i]; if (w.hold || w.entering || Kept(w) || OnBusy(w) || InView(w)) continue; float sc = w.distance + (Graph.links[w.link].bazaar ? 0f : 1000f); if (sc > score) { score = sc; go = i; } }
            if (go < 0) return false; Recycle(go);
        }
        Make(made); ToBusy++; if (made.origin == Origin.Door) FromDoor++;
        if (made.entering) FaceRoute(made);
        else { var toMe = eye - made.local; toMe.y = 0; if (toMe.magnitude > 30f) Face(made, Vector3.Dot(Graph.Dir(made.link), toMe) >= 0f ? 1 : -1); }   // from far off they come this way, and are seen walking past
        return true;
    }

    /// <summary>A place on the busy street on one side of the player: hidden from them, or one of the street's doors.</summary>
    Walker BusyPlace(Vector3 eye, Vector3 way)
    {
        float reach = Mathf.Min(P.busy_street.within_m - 4f, Cutoff);
        for (int attempt = 0; attempt < 16 && _busySpots.Count > 0; attempt++)
        {
            var (link, t) = _busySpots[UnityEngine.Random.Range(0, _busySpots.Count)]; Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue; if (DensityOn && NarrowNear(link)) continue;
            float side = Mathf.Lerp(lo, hi, UnityEngine.Random.value); var p = Graph.Point(link, t, side); var local = WorldStreamer.ToLocal(p); if (Vector3.Dot(local - eye, way) < 6f) continue;
            float d = Vector3.Distance(eye, local + Vector3.up * 1.5f); if (d > reach || d < P.spawn_hidden_min_m || !TileLoaded(p)) continue;
            if (d < P.spawn_m[0] && Clear(eye, local + Vector3.up * 1.5f, null)) continue;
            bool crowded = false; foreach (var o in Walkers) if ((o.local - local).sqrMagnitude < 16f) { crowded = true; break; } if (crowded) continue;
            if (!Ground(local.x, local.z, p.y + 1.0f, out float gy)) continue; local.y = gy;
            if (!NavMesh.SamplePosition(local, out _, 0.6f, NavMesh.AllAreas) || !Room(local)) continue;
            var w = new Walker { owner = this, link = link, t = t, side = side, y = gy, local = local, grounded = true }; if (InView(w)) continue;
            return w;
        }
        if (_doorGrid == null) return null; var te = WorldStreamer.ToTrue(eye); int c = Mathf.CeilToInt(reach / 32f), cx = Mathf.FloorToInt(te.x / 32f), cz = Mathf.FloorToInt(te.z / 32f); _busyDoors.Clear();
        for (int i = -c; i <= c; i++) for (int j = -c; j <= c; j++) if (_doorGrid.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var li))
            foreach (var k in li) if (Graph.links[_doorLink[k]].bazaar && !(DensityOn && NarrowNear(_doorLink[k]))) { var l = WorldStreamer.ToLocal(Graph.doors[k]); if (Vector3.Dot(l - eye, way) > 6f && Vector3.Distance(l, eye) <= reach) _busyDoors.Add(k); }
        BusyTrace += $" doors {(Vector3.Dot(way, _busyDir) > 0 ? "fore" : "back")} {_busyDoors.Count}";
        for (int attempt = 0; attempt < 6 && _busyDoors.Count > 0; attempt++) { int k = UnityEngine.Random.Range(0, _busyDoors.Count); var w = AtDoor(_busyDoors[k], eye); _busyDoors.RemoveAt(k); if (w != null) return w; }
        return null;
    }
    readonly List<int> _busyDoors = new List<int>();

    void Face(Walker w, int dir) { w.dir = dir; w.yaw = Quaternion.LookRotation(Graph.Dir(w.link) * dir).eulerAngles.y; w.body.transform.rotation = Quaternion.Euler(0, w.yaw, 0); }
    void FaceRoute(Walker w) { var route = WorldStreamer.ToLocal(Graph.Point(w.link, w.t, w.side)) - w.local; route.y = 0; if (route.sqrMagnitude > 0.01f) { w.yaw = Quaternion.LookRotation(route).eulerAngles.y; w.body.transform.rotation = Quaternion.Euler(0, w.yaw, 0); } }

    // ------------------------------------------------------------------ appearing and going

    void TrySpawn()
    {
        var eye = _eye.transform.position; var trueEye = WorldStreamer.ToTrue(eye);
        if (Time.time >= _nextNear) { _nextNear = Time.time + 1.5f; Nearby(trueEye); }
        if (_near.Count == 0) return;
        // now and then out of a door, or out of the haze at the far end of the street being looked along; otherwise a street or a corner
        float roll = UnityEngine.Random.value; bool dens = DensityOn;
        if (roll < 0.3f && FromADoor(eye, trueEye)) return;
        if (roll > (dens ? 1f - Density.haze_share : 0.85f) && FromTheHaze(eye)) return;   // with density on fewer start far off in the haze
        // up to 24 valid places, one chosen by weight: a place with a clear line to the player but outside the view (behind or beside them, in
        // their own street) counts six times, so people come into the street the player is in rather than the ones behind the buildings
        _cands.Clear(); float sum = 0f; bool nearFull = dens && _nearCount >= NearShare() * Target;   // this place has its share near: the new one goes farther out
        for (int attempt = 0; attempt < 24 && _cands.Count < 6; attempt++)
        {
            // with density on most tries are drawn from the places within near_m (the same count, nearer the player), while it wants more there
            var (link, t) = dens && !nearFull && _nearClose.Count > 0 && UnityEngine.Random.value < Density.near_pick ? _nearClose[UnityEngine.Random.Range(0, _nearClose.Count)] : _near[UnityEngine.Random.Range(0, _near.Count)];
            if (dens && (NarrowNear(link) || ClassWeight(link) <= 0f)) continue;   // never a new walker in a narrow lane near the player (KC-15)
            Graph.Band(link, t, out float lo, out float hi); if (hi < lo) continue;
            float side = Mathf.Lerp(lo, hi, UnityEngine.Random.value); var p = Graph.Point(link, t, side); var local = WorldStreamer.ToLocal(p);
            float d = Vector3.Distance(eye, local + Vector3.up * 1.5f); bool nearHere = d <= P.near_m; if (d > Mathf.Min(P.spawn_m[1], Cutoff) || nearFull && nearHere) continue;
            if (d < P.spawn_m[0] && (d < P.spawn_hidden_min_m || Clear(eye, local + Vector3.up * 1.5f, null))) { if (nearHere) NearRejects[0]++; continue; }   // nearer only behind a wall
            if (!TileLoaded(p)) continue;
            bool crowded = false; foreach (var o in Walkers) if ((o.local - local).sqrMagnitude < 16f) { crowded = true; break; } if (crowded) { if (nearHere) NearRejects[1]++; continue; }
            if (!Ground(local.x, local.z, p.y + 1.0f, out float gy)) { if (nearHere) NearRejects[2]++; continue; }
            if (!NavMesh.SamplePosition(new Vector3(local.x, gy, local.z), out _, 0.6f, NavMesh.AllAreas)) { if (nearHere) NearRejects[3]++; continue; }
            if (!Room(new Vector3(local.x, gy, local.z))) { if (nearHere) NearRejects[4]++; continue; }
            var w = new Walker { owner = this, link = link, t = t, side = side, y = gy, local = new Vector3(local.x, gy, local.z), grounded = true };
            if (InView(w)) { if (nearHere) NearRejects[5]++; continue; }   // PROTOTYPE-002: never appears in view
            if (nearHere) NearRejects[6]++;
            bool street = Clear(eye, w.local + Vector3.up * 1.5f, null); float wt = street ? 6f : 1f;
            if (!street && d < 60f)
            {   // round a corner: hidden now, but a few metres along its route the player would see it: it walks that way, into view
                foreach (int sgn in new[] { 1, -1 })
                {
                    float t2 = t + sgn * 6f; if (t2 < 0f || t2 > Graph.links[link].length) continue; var q = WorldStreamer.ToLocal(Graph.Point(link, t2, side));
                    if (GeometryUtility.TestPlanesAABB(_planes, new Bounds(q + Vector3.up * 0.9f, new Vector3(0.9f, 2f, 0.9f))) && Clear(eye, q + Vector3.up * 1.5f, null)) { wt = 8f; w.dir = sgn; w.origin = Origin.Corner; break; }
                }
            }
            if (d <= P.near_m) wt *= 3f;   // near the player: the streets round them look lived-in
            if (dens) wt *= ClassWeight(link);   // by place: bazaar and trading streets most, homes moderate, quiet streets least
            else if (Graph.links[link].bazaar && P.busy_bazaar > 0f) wt *= P.busy_bazaar;   // a bazaar is busier than a back lane
            { var to = local - eye; to.y = 0; var f = _eye.transform.forward; f.y = 0; if (to.sqrMagnitude > 1e-4f && f.sqrMagnitude > 1e-4f) wt *= 1f + 2f * Mathf.Max(0f, Vector3.Dot(to.normalized, f.normalized)); }   // ahead, where the player is going
            sum += wt; _cands.Add((w, wt, street));
        }
        if (_cands.Count == 0) return;
        float r = UnityEngine.Random.value * sum; var pick = _cands[_cands.Count - 1];
        foreach (var c in _cands) { if ((r -= c.weight) <= 0f) { pick = c; break; } }
        int keepDir = pick.w.dir; bool corner = pick.w.origin == Origin.Corner; Make(pick.w); if (Vector3.Distance(eye, pick.w.local + Vector3.up * 1.5f) <= P.near_m) _nearCount++; if (corner) { FromCorner++; pick.w.dir = keepDir; pick.w.yaw = Quaternion.LookRotation(Graph.Dir(pick.w.link) * keepDir).eulerAngles.y; pick.w.body.transform.rotation = Quaternion.Euler(0, pick.w.yaw, 0); }
        if (pick.street && UnityEngine.Random.value < 0.7f)
        {   // in the player's street: most set off towards the player, so they are seen walking past
            var toward = eye - pick.w.local; toward.y = 0; int d = Vector3.Dot(Graph.Dir(pick.w.link), toward) >= 0f ? 1 : -1;
            if (d != pick.w.dir) { pick.w.dir = d; pick.w.yaw = Quaternion.LookRotation(Graph.Dir(pick.w.link) * d).eulerAngles.y; pick.w.body.transform.rotation = Quaternion.Euler(0, pick.w.yaw, 0); }
        }
    }
    readonly List<(Walker w, float weight, bool street)> _cands = new List<(Walker, float, bool)>();

    void Nearby(Vector3 trueEye)
    {
        _near.Clear(); _nearClose.Clear(); float r = Mathf.Min(P.spawn_m[1], Cutoff); int c = Mathf.CeilToInt(r / 32f), cx = Mathf.FloorToInt(trueEye.x / 32f), cz = Mathf.FloorToInt(trueEye.z / 32f);
        for (int i = -c; i <= c; i++) for (int j = -c; j <= c; j++) if (_grid.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var li)) foreach (var k in li) _near.Add(_spots[k]);
        if (DensityOn) { float n2 = P.near_m * P.near_m; foreach (var s in _near) { var q = Graph.Point(s.link, s.t, 0f) - trueEye; q.y = 0f; if (q.sqrMagnitude <= n2) _nearClose.Add(s); } }
    }

    bool TileLoaded(Vector3 truePos) { var s = WorldStreamer.Instance; if (!s) return true; foreach (var t in s.tiles) if (t.Contains(truePos)) return s.IsLoaded(t.scene); return false; }

    void Make(Walker w, bool counted = true)
    {
        uint n = (uint)(_made++); w.seed = Hash(_seedBase ^ (n * 2654435761u)); if (w.seed == 0) w.seed = 1; w.rng = Hash(w.seed ^ 0xA511E9B3u) | 1u;
        w.bodyIndex = (int)(Hash(w.seed ^ 0x51ED27u) >> 7 & 3); w.body = Body(w.bodyIndex); w.body.Dress(w.seed, P.shirts.Length, P.trousers.Length);
        w.walkSpeed = w.Range(P.walk_m_s); w.fleeSpeed = w.Range(P.flee_m_s); w.speed = w.walkSpeed; w.lane = (w.Next() < 0.5f ? -1f : 1f) * w.Next(); w.keep = w.lane * 0.6f;
        w.dir = w.Next() < 0.5f ? 1 : -1; w.heard = NoiseSystem.Latest; w.nextGuard = Time.time + w.Next() * 0.5f;
        w.yaw = Quaternion.LookRotation(Graph.Dir(w.link) * w.dir).eulerAngles.y; Put(w); w.body.gameObject.SetActive(true);
        Manners(w);   // solid for the player and for each other (FP1.4b): KesarPeopleContact
        // a stride of its own: never two in step
        w.body.animator.Rebind(); w.body.animator.SetFloat(KesarCitizen.WayId, 1f); w.body.animator.Play(0, 0, w.Next()); w.body.animator.SetFloat(KesarCitizen.SpeedId, 1.4f);
        if (_narrow != null && !w.hold && NarrowNear(w.link)) NarrowNew++;
        Walkers.Add(w); _live.Add(w.body); if (counted) { Spawned++; if (InView(w) && !AllowedInView(w)) SpawnedInView++; OnSpawn?.Invoke(w); }
    }

    /// <summary>The only ways someone may come into sight: out of the far haze, or out of a door seen from 30 m or more.</summary>
    public bool AllowedInView(Walker w)
    {
        if (!_eye) return false; float d = Vector3.Distance(_eye.transform.position, w.local + Vector3.up * 1.5f);
        return w.origin == Origin.Haze && d >= Cutoff - 26f || w.origin == Origin.Door && d >= 30f;
    }

    KesarCitizen Body(int i)
    {
        var pool = _pool[i]; foreach (var c in pool) if (!c.gameObject.activeSelf) return c;
        var b = Instantiate(_prefabs[i]).GetComponent<KesarCitizen>(); b.name = "Walker " + Bodies[i] + " " + pool.Count; pool.Add(b); var rb = b.gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;   // a moving body, not a moving wall, to the physics
        foreach (var col in b.GetComponentsInChildren<Collider>(true)) _ours.Add(col); Shadows(b); b.gameObject.SetActive(false); return b;
    }

    void Recycle(int i, bool counted = true)
    {
        var w = Walkers[i]; if (counted) { if (InView(w) && w.distance <= Cutoff) RecycledInView++; OnRecycle?.Invoke(w); Recycled++; }
        Unclaim(w); Walkers.RemoveAt(i); _live.Remove(w.body);
        w.memory.Clear(); w.body.Clear(); w.body.gameObject.SetActive(false); w.body = null;   // a recycled walker is nobody: nothing is kept
    }

    // ------------------------------------------------------------------ walking

    void Move(Walker w, float dt)
    {
        var g = Graph; var p = P; if (w.pinned) { w.shove = Vector3.zero; Put(w); return; }
        // FEAR-003: gunfire this walker sees
        _listening = w; w.heard = NoiseSystem.Listen(w.local + Vector3.up * 1.6f, 1000f, w.heard, _onNoise); _listening = null;
        if (w.fear > 0f && Time.time > w.fleeUntil) w.fear = Mathf.MoveTowards(w.fear, 0f, dt / Mathf.Max(0.5f, p.calm_s));
        bool fleeing = w.fear > 0.5f;
        if (w.entering)
        {   // out of the doorway to its route point, then on along the route
            var target = WorldStreamer.ToLocal(g.Point(w.link, w.t, w.side)); var flat = target - w.local; flat.y = 0; w.body.running = false;
            bool wait = false; foreach (var o in Walkers) { if (o == w) continue; var d = o.local - w.local; d.y = 0; if (d.sqrMagnitude < 1.44f && Vector3.Dot(d, flat) > 0f) { wait = true; break; } }   // out of a door, it waits for someone passing
            w.speed = Mathf.MoveTowards(w.speed, wait ? 0f : w.walkSpeed, (wait ? 4f : 1.6f) * dt);
            var stepTo = Vector3.MoveTowards(new Vector3(w.local.x, 0, w.local.z), new Vector3(target.x, 0, target.z), w.speed * dt);
            stepTo.y = w.local.y; stepTo = Sweep(w, w.local, stepTo);
            if (Ground(stepTo.x, stepTo.z, w.y + 0.6f, out float ey)) { w.grounded = true; w.lost = 0; w.y = Follow(w, w.y, ey, dt); } else if (++w.lost > 10) w.grounded = false;
            w.local = new Vector3(stepTo.x, w.y, stepTo.z); if (flat.sqrMagnitude > 1e-4f) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Quaternion.LookRotation(flat).eulerAngles.y, 300f * dt);
            Put(w); if (flat.magnitude < 0.25f || fleeing) w.entering = false;
            var ea = w.body.animator; ea.SetFloat(KesarCitizen.SpeedId, 1.4f); ea.speed = Mathf.Clamp(w.speed / w.body.walkClipSpeed, 0.5f, 2f); ea.SetFloat(KesarCitizen.FearId, w.fear);
            return;
        }
        var wasCarry = w.carry; int wasLink = 0, wasDir = 0; float wasT = 0f, wasSide = 0f; bool moved = false, pushed = false;
        bool giving = w.give != Give.None && !fleeing, staggering = Time.time < w.staggerUntil; wasLink = w.link; wasT = w.t; wasSide = w.side; wasDir = w.dir;
        if (staggering) { w.speed = 0f; w.backing = false; }
        else if (w.pause > 0f && !fleeing) { w.pause -= dt; w.speed = 0f; }
        else
        {
            w.pause = 0f; w.edgeHold = false; float goal = (fleeing ? w.fleeSpeed : w.walkSpeed) * w.slow; bool back = false;
            if (giving) { back = w.planAlong < 0f; goal = w.give == Give.LeadOut ? w.leadSpeed : w.planAlong == 1f ? w.walkSpeed * w.slow : Mathf.Abs(w.planAlong) * Mathf.Max(1f, w.walkSpeed); }
            if (back != w.backing) { w.backing = back; w.speed = 0f; }
            // held up by someone who does not move on (the player in a narrow lane): after a while it turns back
            w.blocked = w.slow <= 0f && !giving && w.carMove == CarMove.None ? w.blocked + dt : 0f;   // waiting for a car at a kerb is not being held up
            if (w.blocked > 3f) { w.blocked = 0f; w.dir = -w.dir; }   // (C3f: this turn back had slipped into the comment above at C3)
            w.speed = Mathf.MoveTowards(w.speed, goal, (fleeing || giving ? 6f : 1.6f) * dt);
            moved = true;
            w.t += w.dir * w.speed * dt * (w.backing ? -1f : 1f); if (w.backing) w.t = Mathf.Clamp(w.t, 0f, g.links[w.link].length);
            for (int guard = 0; guard < 4 && (w.t < 0f || w.t > g.links[w.link].length); guard++) Junction(w);
        }
        if (w.shove.sqrMagnitude > 1e-4f)
        {   // a push: along and across its route, never off it
            var sd = g.Dir(w.link); w.t = Mathf.Clamp(w.t + Vector3.Dot(w.shove, sd) * dt, 0f, g.links[w.link].length); w.side += Vector3.Dot(w.shove, new Vector3(-sd.z, 0, sd.x)) * dt; w.sideWhy = SideWhy.Push; w.shove = Vector3.MoveTowards(w.shove, Vector3.zero, 4.5f * dt); moved = pushed = true;
        }
        // across the band: keeps its own side, steps aside for others, never off the pavement
        KeptBand(w, out float lo, out float hi);
        if (pushed) w.side = Mathf.Clamp(w.side, Mathf.Min(lo - 0.1f, wasSide), Mathf.Max(hi + 0.1f, wasSide));   // a push takes nobody more than a hand past the edge
        // its own line, a share of the width there is: on a 7 m bazaar street people use the whole street (kept within 0.6 m of the middle, they
        // walked in single file, queued behind the player and fell in step: FP1.4 step 3)
        float keepWas = w.keep; w.keep = w.lane * Mathf.Max(0.6f, Mathf.Min(3f, (hi - lo) / 2f - 0.3f)); if (w.line.HasValue) w.keep = w.line.Value * w.dir; else if (w.edgePause > 0f || w.edgeHold) w.keep = w.edgeSide * w.dir;   // over to the edge of a shared lane to stop there (C3j)
        if (w.avoidSide != 0f) w.avoidSide += (keepWas - w.keep) * w.dir;   // Avoid worked it out from the line it had
        // stepping aside for another passer-by comes at once and goes slowly (two walking side by side nudged each other to and fro)
        w.avoidShown = Mathf.Lerp(w.avoidShown, w.avoidSide, 1f - Mathf.Exp(-dt / (Mathf.Abs(w.avoidSide) > Mathf.Abs(w.avoidShown) ? 0.1f : 1.2f)));
        float want = Mathf.Clamp(w.keep * w.dir + w.avoidShown, lo, hi);
        if (w.carMove == CarMove.Aside && w.side >= lo && w.side <= hi)
        {   // stepping aside for a car (NPC-011): from where it stands to its clear point and no further, never back towards the path while it
            // lasts (KV-19/20). Pushed past the clear point it holds there rather than going back (C3f: KV-20's middle one went 0.8 m past it)
            float far = w.carSign > 0f ? Mathf.Max(w.carTarget, w.side) : Mathf.Min(w.carTarget, w.side);
            want = w.carSign > 0f ? Mathf.Clamp(want, w.side, far) : Mathf.Clamp(want, far, w.side);
        }
        w.sideRate = Mathf.MoveTowards(w.sideRate, giving ? w.planSide : 0f, 8f * dt);
        float sideIn = w.side;
        if (giving) { if (w.sideRate != 0f) { w.side = w.sideRate > 0f ? Mathf.Max(w.side, Mathf.Min(hi, w.side + w.sideRate * dt)) : Mathf.Min(w.side, Mathf.Max(lo, w.side + w.sideRate * dt)); moved = true; } }   // aside, and holds that line until the player is past
        else if (!staggering && (!w.holdLine || w.carMove == CarMove.Aside) && (w.speed > 0.1f || Mathf.Abs(w.avoidShown) > 0.05f)) w.side = Mathf.MoveTowards(w.side, want, (w.carMove == CarMove.Aside && w.carInside ? CarRules.aside_m_s : Mathf.Abs(w.avoidShown) > 0.05f ? 0.9f : w.edgePause > 0f ? CarRules.edge_step_m_s : 0.35f) * dt);   // out of a car's path quicker (NPC-011)
        if (w.side != sideIn) w.sideWhy = giving ? SideWhy.Give : w.carMove == CarMove.Aside ? SideWhy.Car : Mathf.Abs(w.avoidShown) > 0.05f ? SideWhy.Avoid : SideWhy.Line;
        if (w.side < lo || w.side > hi) if (!(giving && w.side > lo - 0.11f && w.side < hi + 0.11f)) { w.side = Mathf.MoveTowards(w.side, Mathf.Clamp(w.side, lo, hi), 1.5f * dt); w.sideWhy = SideWhy.Band; }
        if (w.edgePause > 0f)
        {   // on its way to stop at a shared lane's edge (C3j): a car to make way for ends it; there, it stops if no car is near
            if (w.carMove != CarMove.None || fleeing || giving) w.edgePause = 0f;
            else if (Mathf.Abs(w.side - w.edgeSide) < 0.1f) { if (!CarNear(w)) { w.pause = w.edgePause; w.edgeHold = true; } w.edgePause = 0f; }
        }
        if (w.speed > 0.3f) w.carry = Vector3.MoveTowards(w.carry, Vector3.zero, 0.8f * dt);
        var tp = g.Point(w.link, w.t, w.side) + w.carry; var lp = WorldStreamer.ToLocal(tp);
        var was = w.local; lp.y = was.y;
        // out of a door leaf that has swung into it
        bool inside = (moved || w.distance < 6f) && !Room(was); if (inside) { w.sideWhy = SideWhy.Wall; var push = OutOf(w, dt); var own = lp - was; own.y = 0f; if (push.sqrMagnitude > 1e-10f) { var pn = push.normalized; own -= pn * Mathf.Min(0f, Vector3.Dot(own, pn)); } else own = Vector3.zero; lp = was + own + push; moved = true; }   // and goes on along it: a shoulder on a wall is no reason to stand wedged there
        lp = Sweep(w, was, lp); lp.y = was.y;
        // room for the body where it steps (the graph's bands are the navmesh and the pavement at the feet; a facade, a sign or a shut leaf
        // can stand over them at body height: FP1.4 step 3, Low): at one, it stays, and turns back unless it is giving way or pushed
        if (moved && !inside && (giving || staggering || w.touching || w.shove != Vector3.zero) && !Room(lp))
        {   // giving way beside a wall: the part of the step along it, or across, that has room
            var dirNow = g.Dir(w.link); var whole = lp - was; whole.y = 0f; var part = dirNow * Vector3.Dot(whole, dirNow); part.y = 0f; var one = Sweep(w, was, was + part); one.y = was.y;
            if (Room(one) && (one - was).sqrMagnitude > 1e-8f) { lp = one; w.sideRate = 0f; } else { one = Sweep(w, was, was + (whole - part)); one.y = was.y; if (Room(one) && (one - was).sqrMagnitude > 1e-8f) lp = one; }
        }
        if (moved && !inside && !Room(lp)) { w.sideWhy = SideWhy.Room; bool own = !giving && !staggering && w.shove == Vector3.zero; w.link = wasLink; w.t = wasT; w.side = wasSide; w.dir = own ? -wasDir : w.dir; w.speed = 0f; w.sideRate = 0f; w.shove = Vector3.zero; if (own) w.lane *= 0.5f; Blocked++; w.carry = wasCarry; lp = was; }
        float sideSet = w.side; if (w.give == Give.None || moved) Settle(w, lp); if (Mathf.Abs(w.side - sideSet) > 1e-4f) w.sideWhy = inside ? SideWhy.Wall : SideWhy.Sweep; tp = g.Point(w.link, w.t, w.side) + w.carry; lp = WorldStreamer.ToLocal(tp);
        // the ground: what the colliders say is under the feet (kerb, ramp, slope), followed smoothly, never snapped
        if (Ground(lp.x, lp.z, Mathf.Max(w.y, tp.y) + 0.6f, out float gy)) { w.grounded = true; w.lost = 0; w.y = Follow(w, w.y, gy, dt); }
        else if (++w.lost > 10) w.grounded = false;
        var to = new Vector3(lp.x, w.y, lp.z); var step = to - w.local; step.y = 0; w.local = to;
        float moving = step.magnitude / Mathf.Max(dt, 1e-4f); bool backwards = w.backing || staggering && Vector3.Dot(step, Quaternion.Euler(0, w.yaw, 0) * Vector3.forward) < 0f;
        if (step.sqrMagnitude > 1e-6f && !staggering && moving > 0.12f) w.yaw = Mathf.MoveTowardsAngle(w.yaw, Quaternion.LookRotation(w.backing ? -step : step).eulerAngles.y, 300f * dt);
        bool carLook = Time.time < w.carLookUntil; w.body.LookAt(carLook ? w.carLook : _eye.transform.position, carLook || Time.time < w.lookUntil);   // at the car it noticed (NPC-011), else the player
        Put(w);
        // never off the navmesh (twice a second, staggered)
        if (Time.time >= w.nextGuard) { w.nextGuard = Time.time + 0.5f; w.onNavmesh = NavMesh.SamplePosition(w.local, out _, 0.6f, NavMesh.AllAreas); if (!w.onNavmesh) OffNavmesh++; }
        // the stride matches the pace: the walk or run clip at its own speed, scaled (no blend into idle, so the feet do not slide)
        // giving way or pushed, the legs go at the body's real pace over the ground, side steps too; held up by someone, they stand
        w.shownPace = giving || staggering || w.touching ? Mathf.MoveTowards(w.shownPace, Mathf.Min(moving, 7f), 12f * dt) : w.speed; float legs = w.shownPace;
        var an = w.body.animator; bool run = legs > 2.8f; w.body.running = run; an.SetFloat(KesarCitizen.WayId, backwards ? -1f : 1f);
        an.SetFloat(KesarCitizen.SpeedId, legs < 0.15f ? 0f : run ? 4.8f : 1.4f); an.speed = legs < 0.15f ? 1f : Mathf.Clamp(legs / (run ? w.body.runClipSpeed : w.body.walkClipSpeed), 0.5f, 2f);
        an.SetFloat(KesarCitizen.FearId, w.fear);
    }

    /// <summary>
    /// The walking point's height over the ground. With the feet on IK (near the player) the body goes no higher than the lower foot's
    /// surface and rises or drops at a person's pace over a kerb (about a quarter of a second for 19 cm), while each foot stands on its own
    /// surface; far away (no IK) it follows the ground closely. A gap over 30 cm (a new place) is closed at once.
    /// </summary>
    static float Follow(Walker w, float y, float ground, float dt)
    {
        var b = w.body; if (b.footIK && !float.IsNaN(b.groundLow)) ground = Mathf.Min(ground, b.groundLow);
        float gap = ground - y; if (Mathf.Abs(gap) > 0.3f) return Mathf.MoveTowards(y, ground, 20f * dt);
        float rate = b.footIK ? (gap > 0f ? 0.8f : 1.5f) : 1.5f; return Mathf.MoveTowards(y, ground, rate * dt);
    }

    /// <summary>At the end of a link: on to another (mostly ahead, sometimes over a zebra), now and then a pause or a turn back; away from
    /// danger when frightened.</summary>
    void Junction(Walker w)
    {
        w.edgePause = 0f; w.edgeHold = false;   // a stop planned on the link it leaves is for that link only
        var g = Graph; var l = g.links[w.link]; bool atB = w.t > l.length; int node = atB ? l.b : l.a; float over = atB ? w.t - l.length : -w.t;
        var pos = g.Point(w.link, Mathf.Clamp(w.t, 0, l.length), w.side); var travel = g.Dir(w.link) * w.dir; bool fleeing = w.fear > 0.5f || w.give == Give.LeadOut; if (w.give == Give.LeadOut) w.fleeFrom = _playerAt;
        int pick = -1; float best = float.MinValue, total = 0f; var at = g.at[node];
        // the chances are per 10 m walked, not per end of a piece (a bazaar's routes come in 2 m pieces: people zig-zagged, FP1.4 step 3)
        float per = Mathf.Clamp01(l.length / 10f); float turnP = 1f - Mathf.Pow(1f - P.turn_chance, per), pauseP = 1f - Mathf.Pow(1f - P.pause_chance, per);
        if (fleeing)
        {
            var from = WorldStreamer.ToTrue(w.fleeFrom); foreach (var c in at) { float d = (g.nodes[g.Other(c, node)] - from).sqrMagnitude; if (c == w.link) d *= 0.5f; if (d > best) { best = d; pick = c; } }
        }
        else if (w.hold) { foreach (var c in at) { if (c == w.link) continue; var d = g.links[c].a == node ? g.Dir(c) : -g.Dir(c); float dot = Vector3.Dot(d, travel); if (dot > best) { best = dot; pick = c; } } }
        else if (!(w.Next() < turnP))
        {
            bool dens = DensityOn;
            for (int pass = 0; pass < 2 && pick < 0 && (pass == 0 || total > 0f || !dens); pass++)
            {
                float r = pass == 1 ? w.Next() * total : 0f;
                foreach (var c in at)
                {
                    if (c == w.link) continue; var d = g.links[c].a == node ? g.Dir(c) : -g.Dir(c); float wt = 0.2f + Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, travel)), 2f); if (g.links[c].kind == KesarWalkGraph.Zebra) wt *= 0.6f; if (l.bazaar && g.links[c].bazaar && P.busy_bazaar > 0f) wt *= P.busy_bazaar;   // in a bazaar people stay in it, browsing
                    if (dens) { if (NarrowNear(c) && !_narrow[w.link]) continue; wt *= Mathf.Pow(Mathf.Max(0f, ClassWeight(c)), Density.junction_pull); if (wt <= 0f) continue; }   // busier places draw walkers on; never into a narrow lane near the player (KC-15), though one already in it walks on through it; with no other way it turns back
                    if (pass == 0) total += wt; else if ((r -= wt) <= 0f) { pick = c; break; }
                }
            }
        }
        if (pick < 0) pick = w.link;   // a dead end or a turn: back the way it came
        if (pick != w.link && !fleeing && !w.hold && _narrow != null && !_narrow[w.link] && NarrowNear(pick)) NarrowNew++;   // on along the same narrow lane is not a new walker in it
        var nl = g.links[pick]; int nd = nl.a == node ? 1 : -1; var dir = g.Dir(pick);
        // carry on from where it stands (no jump): its place measured along and across the new link
        var off = pos - g.nodes[node]; off.y = 0; float along = Vector3.Dot(off, dir), across = Vector3.Dot(off, new Vector3(-dir.z, 0, dir.x));
        w.link = pick; w.dir = nd; w.side = across;
        w.t = Mathf.Clamp((nd > 0 ? 0f : nl.length) + along + nd * over, 0f, nl.length);
        // from the far side of a wide street into a side one its place can lie before the new link's start: it walks that bit, it does not
        // jump there (found by the standing check, 2026-12-21: up to 1.8 m in a frame since people use the whole width)
        var gap = pos - g.Point(w.link, w.t, w.side); gap.y = 0; if (gap.sqrMagnitude > 0.0025f) w.carry += gap;
        if (!fleeing && !w.hold && w.Next() < pauseP) Stop(w, w.Range(P.pause_s));
    }

    /// <summary>
    /// A stop to look about at a junction (pause_chance, pause_s), never in a carriageway (C3h, C3j). On a pavement, or a lane no car may use
    /// (off every road in KesarRoads, or a pedestrian_only one such as Desai ni Pol), it stops where it is, as before C3h. On a crossing it
    /// walks on. On a shared lane cars use it first steps over to the band's edge, at least edge_pause_m from the road's middle (a car's half
    /// width, a body and clear_m), and stops there only if no car is near (CarNear); with no such edge it walks on. A car coming while it
    /// stands there is NPC-011's as ever. C3h had dropped every stop on shared lanes, and KP-08L (Low, job 20261224-100756) saw none.
    /// </summary>
    void Stop(Walker w, float seconds)
    {
        var g = Graph; var L = g.links[w.link];
        if (L.kind == KesarWalkGraph.Footway) { w.pause = seconds; return; }
        if (L.kind == KesarWalkGraph.Zebra) return;
        var at = g.Point(w.link, w.t, w.side); var dir = g.Dir(w.link); var h = new Vector2(dir.x, dir.z);
        if (!Carriageway(new Vector2(at.x, at.z), h, out _)) { w.pause = seconds; return; }
        if (CarNear(w)) return;
        KeptBand(w, out float lo, out float hi); float need = CarRules.edge_pause_m;
        for (int k = 0; k < 2; k++)
        {
            float edge = (k == 0) == (w.side >= 0f) ? hi - 0.05f : lo + 0.05f;   // its own side's edge first
            var p = g.Point(w.link, w.t, edge); if (Carriageway(new Vector2(p.x, p.z), h, out float fromMiddle) && fromMiddle < need) continue;
            w.edgePause = seconds; w.edgeSide = edge; return;
        }
    }

    /// <summary>Whether a true point is on any road cars use (KesarRoads, inside its width, not pedestrian_only; at a junction every road
    /// there counts, so a spot in the bazaar lane's mouth is also judged against Station Road), and how near the middle line of the nearest.</summary>
    static bool Carriageway(Vector2 at, Vector2 heading, out float fromMiddle)
    {
        fromMiddle = float.PositiveInfinity; bool on = false;
        foreach (var r in KesarRoads.All)
        {
            if (r.pts == null || r.pts.Length < 4 || r.road == "pedestrian_only") continue;
            for (int i = 0; i + 3 < r.pts.Length; i += 2)
            {
                var a = new Vector2(r.pts[i], r.pts[i + 1]); var b = new Vector2(r.pts[i + 2], r.pts[i + 3]); var d = b - a; float len = d.magnitude; if (len < 0.01f) continue; d /= len;
                var o = at - a; float along = Vector2.Dot(o, d), side = Mathf.Abs(o.x * d.y - o.y * d.x);
                if (along < -r.width * 0.5f || along > len + r.width * 0.5f || side > r.width * 0.5f) continue;
                on = true; var e = at - (a + d * Mathf.Clamp(along, 0f, len)); fromMiddle = Mathf.Min(fromMiddle, e.magnitude);
            }
        }
        return on;
    }

    /// <summary>A car near enough to matter to someone about to stop: moving and reaching it within danger_s (at the most cautious), or any
    /// car within close_m of its body.</summary>
    bool CarNear(Walker w)
    {
        var r = CarRules;
        foreach (var v in _carNow)
        {
            var d = w.local - v.position; d.y = 0f; if (d.magnitude < v.halfLength + r.close_m) return true;
            if (Mathf.Abs(v.speed) < r.min_m_s) continue; float tt = KesarVehicles.TimeToReach(v, w.local, out float lat);
            if (Mathf.Abs(lat) < v.halfWidth + WorldSettings.PedestrianRadiusM + r.clear_m + 0.5f && tt < r.danger_s * r.caution_range[1]) return true;
        }
        return false;
    }

    /// <summary>Walkers keep out of each other's way: one coming up behind or meeting another steps to the side the band allows, or
    /// slows to follow when there is no room.</summary>
    void Avoid()
    {
        var cw = Crowd; foreach (var w in Walkers) { w.avoidSide = 0f; w.slow = 1f; }
        for (int i = 0; i < Walkers.Count; i++)
        {
            var a = Walkers[i]; var ta = Graph.Dir(a.link) * a.dir; bool forCar = a.carAware || a.carMove != CarMove.None;
            for (int j = 0; j < Walkers.Count; j++)
            {
                if (i == j) continue; var bAt = Walkers[j].local;   // the player is Think's business
                if (a.speed < 0.1f && Walkers[j].speed < 0.1f && a.give == Give.None) continue;   // two standing still never shuffle each other aside (C3i: KV-22's three abreast, 0.7 m apart, stepped to and fro once calm)
                var d = bAt - a.local; d.y = 0; float dist = d.magnitude; if (dist > (Mathf.Abs(a.avoidShown) > 0.05f ? cw.pass_wide_m : cw.pass_m) || dist < 1e-4f) continue;
                float ahead = Vector3.Dot(d, ta); if (ahead <= 0f) continue;
                float lateral = Vector3.Dot(d, new Vector3(-ta.z, 0, ta.x));   // + : b is to a's left
                if (forCar)
                {   // noticed a car (NPC-011): its side is the car's business alone, so a neighbour never moves it across, not back towards the path
                    // nor out past its clear point (C3f, KV-20: a group 2.6 m apart turned back and went 0.8 m too far); someone in its way is
                    // waited for along the band instead
                    if (Mathf.Abs(lateral) <= cw.side_m && a.carMove != CarMove.Hurry && a.carMove != CarMove.Back) a.slow = Mathf.Min(a.slow, dist < cw.stop_m ? 0f : 0.6f); continue;   // one walking out of a car's path is never stopped in it by the one ahead (C3h; Sweep keeps them apart)
                }
                if (Mathf.Abs(lateral) > cw.side_m)
                {   // already clear of them: it keeps this line while its own would take it back into their way (on and off every frame, two side by side shook)
                    float back = a.keep - a.side * a.dir; if (Mathf.Abs(lateral) < cw.side_m + 0.2f && a.avoidSide == 0f && Mathf.Abs(lateral - back) < Mathf.Abs(lateral)) a.avoidSide = a.side - a.keep * a.dir; continue;
                }
                Graph.Band(a.link, a.t, out float lo, out float hi);
                float sideNow = a.side * a.dir, push = lateral >= 0f ? lateral - cw.side_m : lateral + cw.side_m;   // to the other side, in a's own frame
                float to = (sideNow + push) * a.dir; bool room = to >= lo - 0.01f && to <= hi + 0.01f;
                if (!room) { push = lateral >= 0f ? lateral + cw.side_m : lateral - cw.side_m; to = (sideNow + push) * a.dir; room = to >= lo - 0.01f && to <= hi + 0.01f; }
                if (room) a.avoidSide = (sideNow + push) * a.dir - a.keep * a.dir;   // Move aims at keep * dir + avoidSide
                else a.slow = Mathf.Min(a.slow, dist < cw.stop_m ? 0f : 0.6f);
            }
        }
        // personal space: two people never stay nearer than 0.6 m (FP1.4 step 3, High: two face to face on a narrow lane stood 0.45 m apart):
        // each eases back along its own link, away from the other
        for (int i = 0; i < Walkers.Count; i++)
            for (int j = i + 1; j < Walkers.Count; j++)
            {
                var a = Walkers[i]; var b = Walkers[j]; if (a.entering && b.entering) continue; var d = b.local - a.local; d.y = 0; float dist = d.magnitude; if (dist >= cw.space_m || dist < 1e-4f) continue;
                float push = (cw.space_m - dist) * 0.5f; var n = d / dist;
                if (a.entering || b.entering) push *= 2f;   // the one stepping out of a door is not pushed: the other makes the room
                if (!a.entering) Ease(a, -n, push); if (!b.entering) Ease(b, n, push);
            }
        // never in step: of two near each other walking one way with their strides nearly together, the one whose stride is behind takes a
        // slower cadence than the other until they are well apart. (Slowing a fixed one of the two could bring a faster walker down to the
        // other's pace and hold the pair in step: FP1.4 step 3, Medium.)
        for (int i = 0; i < Walkers.Count; i++)
            for (int j = i + 1; j < Walkers.Count; j++)
            {
                var a = Walkers[i]; var b = Walkers[j]; if (a.speed < 0.7f || b.speed < 0.7f || a.speed > 2.5f || b.speed > 2.5f) continue;
                if ((a.local - b.local).sqrMagnitude > 25f || Vector3.Dot(a.body.transform.forward, b.body.transform.forward) < 0.8f) continue;
                float lead = Mathf.Repeat(a.body.animator.GetCurrentAnimatorStateInfo(0).normalizedTime - b.body.animator.GetCurrentAnimatorStateInfo(0).normalizedTime + 0.5f, 1f) - 0.5f;
                if (Mathf.Abs(lead) > 0.15f) continue;
                var first = lead >= 0f ? a : b; var last = lead >= 0f ? b : a; if (last.entering) continue;   // out of a door it keeps its own pace
                float pace = 0.88f * first.speed / first.body.walkClipSpeed * last.body.walkClipSpeed;
                last.slow = Mathf.Min(last.slow, Mathf.Clamp(pace / Mathf.Max(0.1f, last.walkSpeed), 0.6f, 1f));
            }
    }

    /// <summary>The band a walker keeps to where it is: the band there, narrowed to the band 1.2 m on, so that where it narrows (a door's
    /// clearance, a pillar) the walker is over in time (FP1.4 step 3, High: 0.9 m from a door). Watch clamps a car's clear point to the same
    /// band, so Move never pulls someone back from a point it was sent to (C3f).</summary>
    public void KeptBand(Walker w, out float lo, out float hi)
    {
        var g = Graph; g.Band(w.link, w.t, out lo, out hi); if (hi < lo) { float m = (lo + hi) / 2; lo = hi = m; }
        g.Band(w.link, Mathf.Clamp(w.t + w.dir * 1.2f, 0f, g.links[w.link].length), out float lo2, out float hi2);
        if (hi2 >= lo2) { float nlo = Mathf.Max(lo, lo2), nhi = Mathf.Min(hi, hi2); if (nhi >= nlo) { lo = nlo; hi = nhi; } else { lo = lo2; hi = hi2; } }
    }

    /// <summary>Moves a walker by <paramref name="by"/> metres towards <paramref name="towards"/>, along its link and across it within the band.</summary>
    void Ease(Walker w, Vector3 towards, float by)
    {
        var dir = Graph.Dir(w.link); var perp = new Vector3(-dir.z, 0, dir.x); var l = Graph.links[w.link];
        if (w.carAware || w.carMove != CarMove.None) towards = dir * Vector3.Dot(towards, dir);   // making way for a car: room from a neighbour along its route only, never across (NPC-011, C3f)
        w.t = Mathf.Clamp(w.t + Vector3.Dot(towards, dir) * by, 0f, l.length);
        Graph.Band(w.link, w.t, out float lo, out float hi); if (hi >= lo) w.side = Mathf.Clamp(w.side + Vector3.Dot(towards, perp) * by, Mathf.Min(lo, w.side), Mathf.Max(hi, w.side));
    }

    readonly Collider[] _room = new Collider[8];
    /// <summary>Room for a person standing here: nothing but walkers and the player in a capsule from knee to head (a shut door leaf, a wall).</summary>
    bool Room(Vector3 local)
    {
        int n = Physics.OverlapCapsuleNonAlloc(local + Vector3.up * 0.45f, local + Vector3.up * 1.6f, 0.25f, _room, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!_ours.Contains(_room[i]) && _room[i] != _playerCol) return false; return true;
    }

    bool Ground(float x, float z, float fromY, out float y)
    {
        y = 0f; int n = Physics.RaycastNonAlloc(new Vector3(x, fromY, z), Vector3.down, _hits, 4f, ~0, QueryTriggerInteraction.Ignore); float best = float.MinValue;
        for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_ours.Contains(c) || c == _playerCol) continue; if (_hits[i].point.y > best) best = _hits[i].point.y; }
        if (best == float.MinValue) return false; y = best; return true;
    }

    // ------------------------------------------------------------------ seeing and being seen

    /// <summary>In the player's view: inside the camera's frustum, nearer than the haze, and not hidden behind anything.</summary>
    /// <summary>Inside the camera's view cone and nearer than the haze, whether hidden or not (a diagnostic).</summary>
    public bool InFrustum(Walker w) => _eye && Vector3.Distance(_eye.transform.position, w.local) <= Cutoff && GeometryUtility.TestPlanesAABB(_planes, new Bounds(w.local + Vector3.up * 0.9f, new Vector3(0.9f, 2.0f, 0.9f)));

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
        Make(w, false); if (body >= 0 && body != w.bodyIndex) { _live.Remove(w.body); w.body.Clear(); w.body.gameObject.SetActive(false); w.bodyIndex = body; w.body = Body(body); _live.Add(w.body); w.body.Dress(w.seed, P.shirts.Length, P.trousers.Length); w.body.gameObject.SetActive(true); }
        w.dir = dir; w.pause = 0f; w.yaw = Quaternion.LookRotation(Graph.Dir(link) * dir).eulerAngles.y; Put(w); return w;
    }

    /// <summary>How a test's citizen is placed (<see cref="PlaceAt"/>).</summary>
    public enum PlaceMode : byte { Standing, WalkingAlong, Crossing, FacingAway, FacingAwayDeaf }

    /// <summary>
    /// A test's citizen (lane A's drive proof, NPC-010/011): on the route point nearest a true point (flat, within 15 m; for Crossing the
    /// nearest zebra crossing within 15 m, else the nearest route), heading in degrees (0 = +z). Standing: stands still, facing the heading.
    /// WalkingAlong: walks along the route the way nearer the heading. Crossing: walks over the crossing the way nearer the heading.
    /// FacingAway: stands with its back to whatever comes, given that one's travel heading (lane A's contract: it faces the way the car
    /// travels, the car behind it). FacingAwayDeaf: the same, but it hears horns only, never an engine (a test's horn case; real people
    /// hear a slow engine within people.cars.hear_slow_m). Held: never recycled, never pauses or turns of its own accord, still solid; it still
    /// keeps out of a car's way (NPC-011), so a proof that wants a person who does not move sets <see cref="CarsOn"/> false. Null with no
    /// route there. The side across the route is the point's own, kept inside the walking band. Not used in play.
    /// </summary>
    public Walker PlaceAt(Vector3 truePoint, float heading, PlaceMode mode, int body = -1)
    {
        var g = Graph; int best = -1; float bestD = 15f, bestT = 0f; var p = truePoint; p.y = 0f;
        for (int pass = mode == PlaceMode.Crossing ? 0 : 1; pass < 2 && best < 0; pass++)   // a crossing: a zebra first; people cross nowhere else
        for (int l = 0; l < g.links.Length; l++)
        {
            if (pass == 0 && g.links[l].kind != KesarWalkGraph.Zebra) continue;
            var a = g.nodes[g.links[l].a]; var b = g.nodes[g.links[l].b]; a.y = b.y = 0f; var ab = b - a; float u = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            float d = (a + ab * u - p).magnitude; if (d < bestD) { bestD = d; best = l; bestT = u * g.links[l].length; }
        }
        if (best < 0) return null;
        var dir = g.Dir(best); var perp = new Vector3(-dir.z, 0, dir.x); var on = g.Point(best, bestT, 0f); var off = truePoint - on; off.y = 0f;
        g.Band(best, bestT, out float lo, out float hi); float side = hi >= lo ? Mathf.Clamp(Vector3.Dot(off, perp), lo, hi) : (lo + hi) / 2f;
        var hd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward; int way = Vector3.Dot(dir, hd) >= 0f ? 1 : -1;
        var w = Place(body, best, bestT, way, side, true); w.line = null;
        if (mode == PlaceMode.Standing || mode == PlaceMode.FacingAway || mode == PlaceMode.FacingAwayDeaf) { w.pause = float.PositiveInfinity; w.speed = 0f; w.yaw = heading; Put(w); }
        w.deaf = mode == PlaceMode.FacingAwayDeaf; w.stander = mode == PlaceMode.Standing || mode == PlaceMode.FacingAway || mode == PlaceMode.FacingAwayDeaf;   // test only: hears a horn, never an engine (lane A's horn case)
        return w;
    }

    /// <summary>
    /// Lane A's car cases (KesarSaveStage, in the built game's test runs only: <see cref="KesarSaveStage.Asked"/>) place people through
    /// KesarSaveStage.PlacePerson / ReleasePerson; set here, never in a player's session. A person is taken from the live population (one out
    /// of view, not kept, else one out of view; a new one only when there is nobody to take), so the count stays; once placed it lives as
    /// any other, cars and horns included (NPC-011). Modes: "stand", "walk-along", "cross", "face-away".
    /// </summary>
    void TestHooks()
    {
        if (!KesarSaveStage.Asked) return;
        KesarSaveStage.PlacePerson = (at, heading, mode) =>
        {
            PlaceMode pm; switch (mode) { case "stand": pm = PlaceMode.Standing; break; case "walk-along": pm = PlaceMode.WalkingAlong; break; case "cross": pm = PlaceMode.Crossing; break; case "face-away": pm = PlaceMode.FacingAway; break; case "face-away-deaf": pm = PlaceMode.FacingAwayDeaf; break; default: Debug.LogWarning($"[Kesar] PlacePerson: no mode '{mode}'"); return null; }
            int take = -1; float far = -1f;
            for (int pass = 0; pass < 2 && take < 0; pass++) for (int i = 0; i < Walkers.Count; i++) { var o = Walkers[i]; if (o.hold || Engaged(o) || InView(o) || pass == 0 && Kept(o)) continue; if (o.distance > far) { far = o.distance; take = i; } }
            if (take >= 0) Recycle(take, false);   // the person goes from where nobody sees them; the count is the same
            var w = PlaceAt(at, heading, pm); return w != null ? w.body : null;
        };
        KesarSaveStage.ReleasePerson = body => { foreach (var w in Walkers) if (w.body == body) { w.hold = false; w.deaf = false; w.stander = false; if (float.IsInfinity(w.pause)) w.pause = 0f; w.line = null; break; } };   // back to the town's life: free to pause, turn and be recycled
    }

    /// <summary>Several test citizens at once (<see cref="PlaceAt"/> each); a point with no route gives null in its place.</summary>
    public List<Walker> PlaceAll(IReadOnlyList<(Vector3 at, float heading, PlaceMode mode)> places)
    {
        var r = new List<Walker>(places.Count); foreach (var (at, heading, mode) in places) r.Add(PlaceAt(at, heading, mode)); return r;
    }

    /// <summary>Removes the placed (held) citizens only; the passers-by stay.</summary>
    public void ClearPlaced() { for (int i = Walkers.Count - 1; i >= 0; i--) if (Walkers[i].hold) Recycle(i, false); }

    /// <summary>Starts the seeds again from a fixed base (pictures and measurements that must repeat).</summary>
    public void Reseed(uint seedBase) { _seedBase = seedBase; _made = 0; }

    /// <summary>Recycles every walker (tests and pictures).</summary>
    public void Clear() { for (int i = Walkers.Count - 1; i >= 0; i--) Recycle(i, false); }

    /// <summary>NPC-007's slot (not built): the walkers within <paramref name="radius"/> of a point.</summary>
    public void Near(Vector3 local, float radius, List<Walker> into) { into.Clear(); float r2 = radius * radius; foreach (var w in Walkers) if ((w.local - local).sqrMagnitude <= r2) into.Add(w); }

    // ------------------------------------------------------------------ detail

    readonly List<Walker> _order = new List<Walker>(32);
    /// <summary>The body where the walker stands: lifted by its sole height (the clips hold the feet a little under the root), turned its way;
    /// its IK reads the walking point from walkY.</summary>
    void Put(Walker w) { w.body.walkY = w.local.y; w.body.transform.SetPositionAndRotation(w.local + Vector3.up * w.body.soleLift, Quaternion.Euler(0, w.yaw, 0)); }

    void Detail()
    {
        _order.Clear(); _order.AddRange(Walkers); _order.Sort((a, b) => a.distance.CompareTo(b.distance));
        int full = 0, allowed = WorldSettings.People.full[Tier]; float fullR = WorldSettings.People.full_within_m[Tier];
        foreach (var w in _order)
        {
            bool free = full < allowed && w.distance <= fullR && GeometryUtility.TestPlanesAABB(_planes, new Bounds(w.local + Vector3.up * 0.9f, new Vector3(0.9f, 2.0f, 0.9f)));
            int lv = w.distance > Cutoff ? -1 : KesarCitizen.LevelAt(w.distance, Tier, free); if (lv == 0) full++;
            w.body.Show(lv);
            // feet on the real surface for people near enough to be seen in detail; their animation is then always evaluated (IK needs it)
            bool ik = lv >= 0 && w.distance < (Tier == 0 ? 40f : 60f);   // near enough for a kerb under a foot to show
            if (ik != w.body.footIK) { w.body.footIK = ik; w.body.animator.cullingMode = ik ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms; if (!ik) { w.body.groundLow = float.NaN; w.body.soleError = float.NaN; } }
        }
        FullShownMax = Mathf.Max(FullShownMax, full);
    }

    // ------------------------------------------------------------------ density by place (M3 workstream C; off unless people.density.on)

    /// <summary>
    /// WorldSettings people.density, read here from the same file (the people block is this system's; WorldSettings.cs is not changed). The
    /// counts stay the tier's (8/16/24, his 2026-12-18 decision) or a test's CountOverride: this only changes where that number of people is
    /// wanted. Every way of appearing and going keeps PROTOTYPE-002 r3 (out of view only), contact stays on, door rules are unchanged.
    /// Neutral defaults (weights 1, off): the numbers are the JSON's, never typed here.
    /// </summary>
    [Serializable] public sealed class DensityDoc
    {
        [Tooltip("Off: the approved behaviour, unchanged. On: the weights below.")] public bool on;
        [Tooltip("How likely a new walker is on each class of street, and how much a walker at a junction is drawn on to it (bazaar: the road data's pedestrian priority; commercial: within shop_m of an open trading shop; residential: home_doors or more entrances within home_m; quiet: the rest).")]
        public float bazaar = 1f, commercial = 1f, residential = 1f, quiet = 1f;
        [Tooltip("This share of the count is kept within people.near_m (in place of people.near_share), unless the per-100 m shares below are given.")] public float near_share = 0.6f;
        [Tooltip("NPC-013: the share of the count wanted within people.near_m for each 100 m of route there of each class (metres of route measured each second). All 0: near_share alone.")]
        public float near_per_100m_bazaar, near_per_100m_commercial, near_per_100m_residential, near_per_100m_quiet;
        [Tooltip("The per-100 m share is kept between these (the count never changes: the rest walk farther out).")] public float near_min_share = 0.2f, near_max_share = 0.8f;
        [Tooltip("With more near than the wanted share by this fraction (and one more), the outermost one near, out of view and not kept, makes way to farther out.")] public float near_over = 0.25f;
        [Tooltip("Where the eye sees far all round (8 level rays to near_m: 1 = open on every side), the wanted share is cut by up to this fraction: an open street shows more of the same people.")] public float open_view_cut;
        [Tooltip("Openness up to this is an ordinary street (no cut); the cut grows from here to fully open.")] public float open_ref;
        [Tooltip("Open trading shops within shop_m that make a street commercial (1 = a single shop-house was enough, the first benchmark's rule).")] public int shop_count = 1;
        [Tooltip("The share of tries to place a new walker drawn from the places within people.near_m.")] public float near_pick;
        [Tooltip("At the arrival fill, places within people.near_m count this many times more.")] public float fill_near = 1f;
        [Tooltip("With too few near, one out of view beyond this makes way (off: 1.4 x near_m).")] public float make_way_beyond_m = 77f;
        [Tooltip("One out of view, not kept, beyond this is recycled (in place of people.recycle_beyond_m).")] public float recycle_beyond_m = 120f;
        [Tooltip("The share of new walkers that start in the haze at the far end of the street (off: 0.15).")] public float haze_share = 0.15f;
        [Tooltip("At a junction, a street's class weight to this power multiplies the chance to take it (0: no pull).")] public float junction_pull;
        [Tooltip("A street within this of an open trading shop is commercial.")] public float shop_m = 20f;
        [Tooltip("A street with home_doors or more entrances within home_m is residential.")] public float home_m = 25f; public int home_doors = 2;
        [Tooltip("A lane (no pavement) narrower than this for 2 m or more is narrow (two bodies need 1.22 m, KC-15): no new walker goes into one within narrow_near_m of the player.")] public float narrow_lane_m, narrow_near_m;
        [Tooltip("Later (not used now): the class weights follow the world clock's hour through these 24-value curves, only once HourSource is wired.")] public bool use_clock;
        public float[] hour_bazaar = new float[0], hour_commercial = new float[0], hour_residential = new float[0], hour_quiet = new float[0];
        public string status = "";
    }
    [Serializable] sealed class DensityFile { public DensityPeople people; }
    [Serializable] sealed class DensityPeople { public DensityDoc density; public string count_config = ""; public string[] experimental_names = new string[0]; public int[] experimental_counts = new int[0]; public CrowdDoc crowd; public string profile = ""; public ProfileDoc[] profiles = new ProfileDoc[0]; }
    static DensityDoc _density; static DensityPeople _counts; static int _densityStamp = -1;
    /// <summary>people.density, with the experimental profile's overrides when one is chosen (NPC-013; approved: the setting itself).</summary>
    public static DensityDoc Density { get { var p = Profile; if (_density == null || _densityStamp != ProfileStamp) { _density = ReadDensity(); if (p != null) p.ApplyTo(_density); _densityStamp = ProfileStamp; } return _density; } }
    static DensityPeople ReadPeople() { var f = Resources.Load<TextAsset>("WorldSettings"); return (f ? JsonUtility.FromJson<DensityFile>(f.text)?.people : null) ?? new DensityPeople(); }
    static DensityDoc ReadDensity() => ReadPeople().density ?? new DensityDoc();

    /// <summary>How walkers keep out of each other's way (Avoid): the distances that were typed into it before C3l, now data (people.crowd),
    /// the same numbers by default; an experimental profile may change them.</summary>
    [Serializable] public sealed class CrowdDoc
    {
        [Tooltip("Someone ahead within pass_m (pass_wide_m once it is already stepping aside) is passed by stepping to the side, side_m beside them; under stop_m with no room it stops. Two never stay nearer than space_m.")]
        public float pass_m = 2.4f, pass_wide_m = 2.8f, side_m = 0.8f, stop_m = 1f, space_m = 0.6f;
    }
    static CrowdDoc _crowd; static int _crowdStamp = -1;
    public static CrowdDoc Crowd { get { var p = Profile; if (_crowd == null || _crowdStamp != ProfileStamp) { _crowd = Clone(ReadPeople().crowd ?? new CrowdDoc()); if (p != null) p.ApplyTo(_crowd); _crowdStamp = ProfileStamp; } return _crowd; } }
    static T Clone<T>(T doc) => JsonUtility.FromJson<T>(JsonUtility.ToJson(doc));

    // ------------------------------------------------------------------ experimental profiles (C3l, NPC-013: configurations only)
    // A profile is a named set of overrides for comparison runs: counts per tier, density per class and by district, crowd spacing and
    // reactions to cars. people.profile is "approved" (none: every value as approved, counts 8/16/24) and stays so; a profile is used only
    // for one run, by -kesarPeopleProfile NAME (editor or development player) or ProfileOverride in a test, and never saved. Adopting one
    // needs the rendered benchmark and Ishaan's approval (NPC-013). Unset values (-1, empty) keep the approved ones.

    /// <summary>A district: within r metres of the true point (x, z) the near share is multiplied by near_mult (then kept within
    /// near_min_share..near_max_share).</summary>
    [Serializable] public sealed class DistrictDoc { public string name = ""; public float x, z, r, near_mult = 1f; }
    /// <summary>One experimental profile; -1 or empty is "as approved".</summary>
    [Serializable] public sealed class ProfileDoc
    {
        public string name = "", status = "", about = "";
        [Tooltip("People at once per tier (Low, Medium, High).")] public int[] counts = new int[0];
        [Tooltip("Times the approved near_per_100m of each class (bazaar, commercial, residential, quiet).")] public float[] near_mult = new float[0];
        public float near_min_share = -1f, near_max_share = -1f, near_over = -1f;
        public DistrictDoc[] districts = new DistrictDoc[0];
        [Tooltip("Crowd spacing (people.crowd's names).")] public float pass_m = -1f, pass_wide_m = -1f, side_m = -1f, stop_m = -1f, space_m = -1f;
        [Tooltip("Reactions to cars (people.cars' names).")] public float[] react_s = new float[0], react_heard_s = new float[0], react_horn_s = new float[0], caution_range = new float[0];
        public float danger_s = -1f, clear_m = -1f, follow_m = -1f;
        public void ApplyTo(DensityDoc d)
        {
            if (near_mult.Length == 4) { d.near_per_100m_bazaar *= near_mult[0]; d.near_per_100m_commercial *= near_mult[1]; d.near_per_100m_residential *= near_mult[2]; d.near_per_100m_quiet *= near_mult[3]; }
            if (near_min_share >= 0f) d.near_min_share = near_min_share; if (near_max_share >= 0f) d.near_max_share = near_max_share; if (near_over >= 0f) d.near_over = near_over;
        }
        public void ApplyTo(CrowdDoc c) { if (pass_m >= 0f) c.pass_m = pass_m; if (pass_wide_m >= 0f) c.pass_wide_m = pass_wide_m; if (side_m >= 0f) c.side_m = side_m; if (stop_m >= 0f) c.stop_m = stop_m; if (space_m >= 0f) c.space_m = space_m; }
        public void ApplyTo(CarsDoc r)
        {
            if (react_s.Length == 2) r.react_s = react_s; if (react_heard_s.Length == 2) r.react_heard_s = react_heard_s; if (react_horn_s.Length == 2) r.react_horn_s = react_horn_s; if (caution_range.Length == 2) r.caution_range = caution_range;
            if (danger_s >= 0f) r.danger_s = danger_s; if (clear_m >= 0f) r.clear_m = clear_m; if (follow_m >= 0f) r.follow_m = follow_m;
        }
        /// <summary>The district multiplier at a true point (the first district containing it), 1 elsewhere.</summary>
        public float DistrictMult(Vector3 trueAt) { foreach (var d in districts) { if (d.r <= 0f) continue; float dx = trueAt.x - d.x, dz = trueAt.z - d.z; if (dx * dx + dz * dz <= d.r * d.r) return d.near_mult; } return 1f; }
    }
    /// <summary>Tests: the profile to use instead of the setting and the command line (null: those; "approved": none).</summary>
    public static string ProfileOverride;
    /// <summary>Goes up each time the profile in use changes (the cached settings read it).</summary>
    public static int ProfileStamp { get; private set; }
    static ProfileDoc _profile; static string _profileWant, _profileArg; static bool _profileResolved, _profileArgRead;
    /// <summary>The profile in use, null for approved.</summary>
    public static ProfileDoc Profile
    {
        get
        {
            if (!_profileArgRead) { _profileArgRead = true; if (Application.isEditor || Debug.isDebugBuild) { var a = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-kesarPeopleProfile") _profileArg = a[i + 1]; } }
            string want = ProfileOverride ?? _profileArg ?? (_counts ??= ReadPeople()).profile;
            if (_profileResolved && want == _profileWant) return _profile;
            _profileResolved = true; _profileWant = want; _profile = null; ProfileStamp++;
            if (string.IsNullOrEmpty(want) || want == "approved") return null;
            foreach (var p in (_counts ??= ReadPeople()).profiles ?? new ProfileDoc[0]) if (p != null && string.Equals(p.name, want, StringComparison.OrdinalIgnoreCase)) { _profile = p; Debug.Log($"[Kesar] people profile '{p.name}' for this run only (experimental, NPC-013: {p.status})"); return p; }
            Debug.LogWarning($"[Kesar] people profile '{want}' is not in people.profiles: the approved values are used"); return null;
        }
    }
    /// <summary>The profile's name in use ("approved" for none).</summary>
    public static string ProfileName => Profile?.name ?? "approved";
    /// <summary>The experimental profiles in the setting (names), for the benchmark and the check.</summary>
    public static ProfileDoc[] Profiles => (_counts ??= ReadPeople()).profiles ?? new ProfileDoc[0];
    /// <summary>The profile's count for a tier, or -1 (approved).</summary>
    public static int ProfileCount(int tier) { var p = Profile; return p != null && p.counts.Length == 3 && tier >= 0 && tier < 3 ? Mathf.Max(0, p.counts[tier]) : -1; }

    // NPC-013 (proposed): the count configurations. "approved" (the tier's people.count, 8/16/24) is the default and the fallback; the
    // experimental ones (people.experimental_names / experimental_counts: Low 16, Medium 32, High 48, Experimental 64) are for comparison
    // only, chosen by the setting people.count_config, the command line -kesarPeopleCounts NAME, or CountConfigOverride. Never saved.
    static string _configName, _configWant; static int _configCount = -2;
    /// <summary>The count configuration in use ("approved" or an experimental name).</summary>
    public static string CountConfig { get { Resolve(); return _configName; } }
    /// <summary>The experimental count in use, or -1 for the approved tier counts.</summary>
    public static int ConfigCount { get { Resolve(); return _configCount; } }
    /// <summary>The experimental configurations, from the setting (names and counts), for the benchmark's report.</summary>
    public static (string name, int count)[] ExperimentalCounts { get { var c = _counts ??= ReadPeople(); int n = Mathf.Min(c.experimental_names?.Length ?? 0, c.experimental_counts?.Length ?? 0); var r = new (string, int)[n]; for (int i = 0; i < n; i++) r[i] = (c.experimental_names[i], c.experimental_counts[i]); return r; } }
    static void Resolve()
    {
        string want = CountConfigOverride ?? ArgAfter("-kesarPeopleCounts") ?? (_counts ??= ReadPeople()).count_config;
        if (_configCount != -2 && want == _configWant) return; _configWant = want;
        _configName = "approved"; _configCount = -1; if (string.IsNullOrEmpty(want) || want == "approved") return;
        foreach (var (name, count) in ExperimentalCounts) if (string.Equals(name, want, StringComparison.OrdinalIgnoreCase)) { _configName = name; _configCount = Mathf.Max(0, count); return; }
        Debug.LogWarning($"[Kesar] people count configuration '{want}' is not in people.experimental_names: the approved counts are used");
    }
    static string _arg; static bool _argRead;   // the command line, read once (Target is asked every frame)
    static string ArgAfter(string flag) { if (_argRead) return _arg; _argRead = true; var a = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < a.Length; i++) if (a[i] == flag) _arg = a[i + 1]; return _arg; }
    public static bool DensityOn => DensityOverride ?? Density.on;

    public enum StreetClass : byte { Quiet, Residential, Commercial, Bazaar }
    /// <summary>Open trading shops found in the loaded tiles at the last commercial pass (the benchmark reports it).</summary>
    public int ShopsFound { get; private set; }
    byte[] _class, _baseClass; bool[] _narrow; float[] _width; bool _shopsDirty = true; Vector3 _trueEye, _shopsAt;

    /// <summary>A link's class of street (made when first asked; commercial follows the loaded tiles).</summary>
    public StreetClass ClassOf(int link) { Classes(); return (StreetClass)_class[link]; }
    /// <summary>A lane narrower than people.density.narrow_lane_m (for 2 m or more).</summary>
    public bool IsNarrow(int link) { Classes(); return _narrow[link]; }
    /// <summary>A link's narrowest width, metres: its walking band plus the margins the builder kept from the edges.</summary>
    public float WidthM(int link) { Classes(); return _width[link]; }

    void Classes()
    {
        if (_class == null) StaticClasses();
        if ((_trueEye - _shopsAt).sqrMagnitude > 100f * 100f) _shopsDirty = true;
        if (_shopsDirty) Shops();
    }

    void StaticClasses()
    {
        var d = Density; var L = Graph.links; int n = L.Length; _class = new byte[n]; _baseClass = new byte[n]; _narrow = new bool[n]; _width = new float[n];
        float margin = 2f * Mathf.Max(Graph.kerbM, WorldSettings.PedestrianRadiusM);
        for (int l = 0; l < n; l++)
        {
            float min = float.MaxValue; int below = 0;
            for (int i = 0; i < L[l].bands; i++) { float w = Graph.hi[L[l].band + i] - Graph.lo[L[l].band + i]; if (w < min) min = w; if (w + margin < d.narrow_lane_m) below++; }
            _width[l] = min == float.MaxValue ? 0f : Mathf.Max(0f, min) + margin;
            _narrow[l] = d.narrow_lane_m > 0f && L[l].kind == KesarWalkGraph.Lane && L[l].bands > 0 && below >= Mathf.Min(2, L[l].bands);
            if (L[l].bazaar) { _baseClass[l] = (byte)StreetClass.Bazaar; continue; }
            var mid = Graph.Point(l, L[l].length / 2f, 0f); float reach = d.home_m + L[l].length / 2f, r2 = reach * reach; int doors = 0, c = Mathf.CeilToInt(reach / 32f), cx = Mathf.FloorToInt(mid.x / 32f), cz = Mathf.FloorToInt(mid.z / 32f);
            if (_doorGrid != null) for (int i = -c; i <= c && doors < d.home_doors; i++) for (int j = -c; j <= c && doors < d.home_doors; j++) if (_doorGrid.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var li)) foreach (var k in li) { var q = Graph.doors[k] - mid; q.y = 0f; if (q.sqrMagnitude <= r2) doors++; }
            _baseClass[l] = (byte)(d.home_doors > 0 && doors >= d.home_doors ? StreetClass.Residential : StreetClass.Quiet);
        }
        Array.Copy(_baseClass, _class, n);
    }

    /// <summary>Streets beside shop_count or more open trading shops of the loaded tiles (shutters up, KesarDesign.trades, not closed) become commercial; done
    /// again when a tile comes or goes or the player has gone 100 m, for the links within the cut-off and 50 m of the player.</summary>
    void Shops()
    {
        _shopsDirty = false; _shopsAt = _trueEye; if (_class == null) return; Array.Copy(_baseClass, _class, _class.Length);
        ShopsFound = 0; var kb = KesarBuildings.Instance; if (!kb) return; var d = Density; var shops = new Dictionary<long, List<Vector3>>(); int found = 0;
        foreach (var tile in kb.Tiles) foreach (var b in tile.buildings)
        {
            if (!b || b.closed || !b.design || !b.design.trades || b.design.closed) continue;
            var at = WorldStreamer.ToTrue(b.transform.position); long k = Cell(at); if (!shops.TryGetValue(k, out var li)) shops[k] = li = new List<Vector3>(); li.Add(at); found++;
        }
        ShopsFound = found; if (found == 0) return; float within = Cutoff + 50f;
        for (int l = 0; l < _class.Length; l++)
        {
            if (_baseClass[l] == (byte)StreetClass.Bazaar) continue; var L = Graph.links[l]; var mid = Graph.Point(l, L.length / 2f, 0f); var off = mid - _trueEye; off.y = 0f; if (off.sqrMagnitude > within * within) continue;
            float reach = d.shop_m + L.length / 2f, r2 = reach * reach; int c = Mathf.CeilToInt(reach / 32f), cx = Mathf.FloorToInt(mid.x / 32f), cz = Mathf.FloorToInt(mid.z / 32f); bool near = false; int got = 0, need = Mathf.Max(1, d.shop_count);
            for (int i = -c; i <= c && !near; i++) for (int j = -c; j <= c && !near; j++) if (shops.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var li)) foreach (var q in li) { var e = q - mid; e.y = 0f; if (e.sqrMagnitude <= r2 && ++got >= need) { near = true; break; } }   // a row of shops, not one shop-house
            if (near) _class[l] = (byte)StreetClass.Commercial;
        }
    }

    int _nearCount; float _nearShare = -1f, _nextShare;
    /// <summary>The benchmark's view of the wanted share near the player: metres of route within near_m by class (index = StreetClass), how
    /// open the view is (0-1), and the share (the people within near_m wanted, as a share of the count).</summary>
    public readonly float[] NearRouteM = new float[4];
    public float OpennessNow { get; private set; }
    public float NearShareNow => _nearShare;

    /// <summary>
    /// NPC-013, C3: how much of the count this place wants within people.near_m. The C2 benchmark kept the same 80 % near everywhere, so the
    /// bazaar, the homes and the quiet edge differed only by their streets and views (seen within 55 m at 64: 9.7, 9.5, 15.8). Now it is the
    /// route there, by class, times its share per 100 m, cut where the view is open all round, between near_min_share and near_max_share.
    /// Once a second; the count is unchanged and nobody appears or goes in view (PROTOTYPE-002 r3).
    /// </summary>
    float NearShare()
    {
        var d = Density; if (d.near_per_100m_bazaar + d.near_per_100m_commercial + d.near_per_100m_residential + d.near_per_100m_quiet <= 0f) return _nearShare = d.near_share;
        if (_nearShare >= 0f && Time.time < _nextShare) return _nearShare;
        _nextShare = Time.time + 1f; RouteNear(_trueEye, P.near_m, NearRouteM);
        float share = (NearRouteM[(int)StreetClass.Bazaar] * d.near_per_100m_bazaar + NearRouteM[(int)StreetClass.Commercial] * d.near_per_100m_commercial
                     + NearRouteM[(int)StreetClass.Residential] * d.near_per_100m_residential + NearRouteM[(int)StreetClass.Quiet] * d.near_per_100m_quiet) / 100f;
        OpennessNow = _eye ? Openness(_eye.transform.position, P.near_m) : 0f;
        share *= 1f - Mathf.Clamp01(d.open_view_cut) * Mathf.Clamp01((OpennessNow - d.open_ref) / Mathf.Max(0.01f, 1f - d.open_ref));   // only views more open than a town street (job 20261223-155326: bazaar 0.38, homes 0.40, edge 1.00)
        var prof = Profile; if (prof != null) share *= prof.DistrictMult(_trueEye);   // an experimental profile's districts (C3l)
        return _nearShare = Mathf.Clamp(share, d.near_min_share, Mathf.Max(d.near_min_share, d.near_max_share));
    }

    /// <summary>Metres of walking route within <paramref name="r"/> (flat) of a true point, by class (index = StreetClass): each link's line clipped to the circle.</summary>
    public void RouteNear(Vector3 trueAt, float r, float[] byClass)
    {
        Array.Clear(byClass, 0, byClass.Length); Classes(); var L = Graph.links; float r2 = r * r;
        for (int l = 0; l < L.Length; l++)
        {
            var a = Graph.nodes[L[l].a] - trueAt; var b = Graph.nodes[L[l].b] - trueAt; a.y = b.y = 0f; var ab = b - a; float A = ab.sqrMagnitude; if (A < 1e-6f) continue;
            float half = L[l].length / 2f + r; if ((a + ab * 0.5f).sqrMagnitude > half * half) continue;
            float B = 2f * Vector3.Dot(a, ab), Cc = a.sqrMagnitude - r2, disc = B * B - 4f * A * Cc; if (disc <= 0f) continue; float sq = Mathf.Sqrt(disc);
            float u1 = Mathf.Clamp01((-B - sq) / (2f * A)), u2 = Mathf.Clamp01((-B + sq) / (2f * A)); if (u2 > u1) byClass[_class[l]] += (u2 - u1) * L[l].length;
        }
    }

    /// <summary>How far the eye sees all round, 0-1: eight level rays at eye height, each to the first wall or <paramref name="r"/> (walkers and the player ignored).</summary>
    public float Openness(Vector3 eye, float r)
    {
        float sum = 0f;
        for (int k = 0; k < 8; k++)
        {
            var dir = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward; int n = Physics.RaycastNonAlloc(eye, dir, _hits, r, ~0, QueryTriggerInteraction.Ignore); float best = r;
            for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_ours.Contains(c) || c == _playerCol || _hits[i].distance >= best) continue; best = _hits[i].distance; }
            sum += best / r;
        }
        return sum / 8f;
    }

    /// <summary>How much a link is wanted, by its class (and, once wired, the hour).</summary>
    public float ClassWeight(int link)
    {
        Classes(); var d = Density; var c = (StreetClass)_class[link];
        float w = c == StreetClass.Bazaar ? d.bazaar : c == StreetClass.Commercial ? d.commercial : c == StreetClass.Residential ? d.residential : d.quiet;
        return w * HourFactor(c);
    }

    /// <summary>1 now. With use_clock and a wired <see cref="HourSource"/>, the class's 24-value curve at that hour (linear between hours).</summary>
    static float HourFactor(StreetClass c)
    {
        var d = Density; if (!d.use_clock || HourSource == null) return 1f;
        var curve = c == StreetClass.Bazaar ? d.hour_bazaar : c == StreetClass.Commercial ? d.hour_commercial : c == StreetClass.Residential ? d.hour_residential : d.hour_quiet;
        if (curve == null || curve.Length != 24) return 1f; float h = Mathf.Repeat(HourSource(), 24f); int i = Mathf.Min(23, (int)h); return Mathf.Max(0f, Mathf.Lerp(curve[i], curve[(i + 1) % 24], h - i));
    }

    /// <summary>A narrow lane within narrow_near_m of the player (flat distance to the link's line).</summary>
    bool NarrowNear(int link)
    {
        if (_narrow == null || !_narrow[link]) return false; var L = Graph.links[link]; var a = Graph.nodes[L.a]; var b = Graph.nodes[L.b]; a.y = b.y = 0f; var e = _trueEye; e.y = 0f;
        var ab = b - a; float k = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(e - a, ab) / ab.sqrMagnitude) : 0f; return (a + ab * k - e).magnitude < Density.narrow_near_m;
    }

    static long Stamp => System.Diagnostics.Stopwatch.GetTimestamp();
    static float Ms(long ticks) => (float)(ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency);

    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16; return x; }
}
