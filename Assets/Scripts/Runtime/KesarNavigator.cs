using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the player is going in Kesar (lane D, M2): the destination (a waypoint set on the city map, else the delivery job's
/// target), walking or driving (driving while seated in a car), and the route on the matching network, planned again after a
/// wrong turn (<see cref="KesarRouteTracker"/>). Also where the player is and faces, in true coordinates
/// (<see cref="WorldStreamer.ToTrue"/>, so an origin shift never moves the map), and where the personal vehicle is (ITEM-005).
/// The maps only draw what this says; it draws nothing itself.
/// </summary>
[DefaultExecutionOrder(15)]
public sealed class KesarNavigator : MonoBehaviour
{
    public static KesarNavigator Instance { get; private set; }

    /// <summary>ITEM-005: lane A's vehicle persistence may hand over the personal vehicle here once it has its permanent id;
    /// until then it is found by the configured name tag ("ITEM-005" in the starter car's name).</summary>
    public static Func<Transform> PersonalVehicleProvider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; PersonalVehicleProvider = null; }

    [Tooltip("Seconds between route updates.")] public float updateEvery = 0.2f;

    public readonly KesarRouteTracker tracker = new KesarRouteTracker();
    public enum Source { None, Waypoint, Job, Place }
    public Source DestinationSource { get; private set; }
    public string DestinationName { get; private set; } = "";
    public bool HasWaypoint => DestinationSource == Source.Waypoint || DestinationSource == Source.Place;

    public Vector2 PlayerTrue { get; private set; }
    [Tooltip("Degrees clockwise from north, as Unity's yaw.")] public float heading;
    public KesarRouteGraph.Mode Mode { get; private set; }
    public Transform PersonalVehicle { get; private set; }
    public bool InPersonalVehicle { get; private set; }
    public float SpeedKmh { get; private set; }

    KesarRouteGraph _walk, _drive; Transform _player; Camera _eye; float _next, _nextCarScan; Vector2 _lastAt; float _lastAtTime = -1f; object _jobTarget;

    void Awake()
    {
        Instance = this; tracker.cfg = KesarMapData.Settings.route; tracker.graphFor = GraphFor;
        tracker.parkingFor = d => ParkingFor(d, KesarMapData.Data, KesarMapData.Settings, GraphFor(KesarRouteGraph.Mode.Drive), Bays());
    }

    List<Vector2> _bays;
    [Serializable] class BayDoc { public BayRow[] bays = new BayRow[0]; }
    [Serializable] class BayRow { public float x, z; public string reserved = ""; }
    /// <summary>Lane F's legal bays (Resources/KesarParking.json, read only) when that data is in the build; else none.</summary>
    List<Vector2> Bays()
    {
        if (_bays != null) return _bays; _bays = new List<Vector2>(); var t = Resources.Load<TextAsset>("KesarParking");
        if (t) { var d = JsonUtility.FromJson<BayDoc>(t.text); if (d?.bays != null) foreach (var b in d.bays) if (string.IsNullOrEmpty(b.reserved)) _bays.Add(new Vector2(b.x, b.z)); }
        return _bays;
    }

    /// <summary>
    /// Where to park for a destination a car cannot reach: one inside a pedestrian-only street, or farther than drive_reach_m from the driving
    /// network. The configured spots that serve that street first, then the nearest configured spot or lane F bay within park_search_m of
    /// the destination (by straight distance), else the nearest point of the driving network, named as such. Null: drive to the destination.
    /// </summary>
    public static (Vector2 at, string label)? ParkingFor(Vector2 dest, KesarMapData.Map map, KesarMapData.Config cfg, KesarRouteGraph drive, IList<Vector2> bays)
    {
        if (map == null || drive == null || drive.NodeCount == 0) return null;
        string walkOnly = null;
        foreach (var s in map.streets) if (s.road == "pedestrian_only" && s.poly.Length >= 6 && Inside(dest, s.poly)) { walkOnly = s.key; break; }
        drive.Snap(dest, out _, out var q); float off = Vector2.Distance(dest, q);
        if (walkOnly == null && off <= cfg.route.drive_reach_m) return null;
        (Vector2, string)? best = null; float bd = float.MaxValue;
        if (walkOnly != null) foreach (var p in cfg.parking) if (p.serves != null && Array.IndexOf(p.serves, walkOnly) >= 0) { var at = new Vector2(p.x, p.z); float d = Vector2.Distance(at, dest); if (d < bd) { bd = d; best = (at, p.label); } }
        if (best != null) return best;
        foreach (var p in cfg.parking) { var at = new Vector2(p.x, p.z); float d = Vector2.Distance(at, dest); if (d < bd && d <= cfg.route.park_search_m) { bd = d; best = (at, p.label); } }
        if (bays != null) foreach (var b in bays) { float d = Vector2.Distance(b, dest); if (d < bd && d <= cfg.route.park_search_m) { bd = d; best = (b, "Parking"); } }
        return best ?? (q, "the nearest road");
    }

    static bool Inside(Vector2 p, float[] poly)
    {
        bool inside = false; int n = poly.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++) { float xi = poly[2 * i], zi = poly[2 * i + 1], xj = poly[2 * j], zj = poly[2 * j + 1]; if ((zi > p.y) != (zj > p.y) && p.x < (xj - xi) * (p.y - zi) / (zj - zi + 1e-9f) + xi) inside = !inside; }
        return inside;
    }
    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>The network for a mode, made once (driving from KesarRoads; walking from the citizens' graph, else the map data).</summary>
    public KesarRouteGraph GraphFor(KesarRouteGraph.Mode m)
    {
        if (m == KesarRouteGraph.Mode.Drive) return _drive ??= MakeDriving(KesarMapData.Data, KesarMapData.Settings.route);
        if (_walk == null) { var kp = KesarPeople.Instance; _walk = kp != null && kp.Graph != null && kp.Graph.nodes.Length > 0 ? KesarRouteGraph.Walking(kp.Graph) : KesarMapData.Data != null ? KesarRouteGraph.WalkingFromMap(KesarMapData.Data, KesarMapData.Settings.route.join_m) : null; }
        return _walk;
    }

    /// <summary>The driving network with the configured cost (also used by the headless check).</summary>
    public static KesarRouteGraph MakeDriving(KesarMapData.Map map, KesarMapData.Route cfg)
    {
        var priority = new HashSet<string>(); if (map != null) foreach (var s in map.streets) if (s.pedestrianPriority) priority.Add(s.key);
        return KesarRouteGraph.Driving(KesarRoads.All, KesarRoads.LimitKmh, cfg.drive_cost != "distance", cfg.drive_pedestrian_priority_factor, priority, cfg.join_m);
    }

    /// <summary>ITEM-005's car among <paramref name="cars"/>: the one whose name carries the tag. <paramref name="count"/> tells how many do (one is right).</summary>
    public static DrivableCar FindPersonal(IEnumerable<DrivableCar> cars, string tag, out int count)
    {
        DrivableCar found = null; count = 0; if (cars == null || string.IsNullOrEmpty(tag)) return null;
        foreach (var c in cars) if (c != null && c.name.Contains(tag)) { count++; if (found == null) found = c; }
        return found;
    }

    /// <summary>The same test on names only (the headless check): the index of the first name carrying the tag, -1 if none.</summary>
    public static int PersonalIndex(IList<string> names, string tag, out int count)
    {
        int found = -1; count = 0; if (names == null || string.IsNullOrEmpty(tag)) return -1;
        for (int i = 0; i < names.Count; i++) if (names[i] != null && names[i].Contains(tag)) { count++; if (found < 0) found = i; }
        return found;
    }

    // ------------------------------------------------------------------ destinations

    /// <summary>A waypoint (from the city map). It replaces the job's target until cleared.</summary>
    public void SetWaypoint(Vector2 trueXZ, string name = "Waypoint") { DestinationSource = Source.Waypoint; DestinationName = name; tracker.SetDestination(trueXZ, PlayerTrue, Mode, Time.unscaledTime); }
    public void SetPlace(KesarMapData.Place p) { DestinationSource = Source.Place; DestinationName = p.label; tracker.SetDestination(p.at, PlayerTrue, Mode, Time.unscaledTime); }
    public void ClearWaypoint() { if (!HasWaypoint) return; DestinationSource = Source.None; DestinationName = ""; tracker.Clear(); _jobTarget = null; }

    // ------------------------------------------------------------------ every few frames

    void Update()
    {
        Pose();
        if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + updateEvery;
        if (Time.unscaledTime >= _nextCarScan || (PersonalVehicle == null && PersonalVehicleProvider != null)) { _nextCarScan = Time.unscaledTime + 2f; FindCar(); }
        if (!HasWaypoint) FollowJob();
        tracker.Update(PlayerTrue, Mode, Time.unscaledTime);
    }

    void Pose()
    {
        if (!_player) { var kp = FindAnyObjectByType<KesarPlayer>(); if (kp) { _player = kp.transform; _eye = kp.eye; } }
        if (!_eye) _eye = Camera.main;
        var car = DrivableCar.Driving; bool seated = car != null && car.Seated;
        Mode = seated ? KesarRouteGraph.Mode.Drive : KesarRouteGraph.Mode.Walk;
        var at = seated ? car.transform.position : _player ? _player.position : _eye ? _eye.transform.position : Vector3.zero;
        var t = WorldStreamer.ToTrue(at); PlayerTrue = new Vector2(t.x, t.z);
        var f = seated ? car.transform.forward : _eye ? _eye.transform.forward : _player ? _player.forward : Vector3.forward; f.y = 0f;
        if (f.sqrMagnitude > 1e-4f) heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        InPersonalVehicle = seated && PersonalVehicle != null && car.transform == PersonalVehicle;
        float now = Time.unscaledTime;
        if (_lastAtTime >= 0f && now - _lastAtTime > 0.25f) { SpeedKmh = Vector2.Distance(PlayerTrue, _lastAt) / (now - _lastAtTime) * 3.6f; _lastAt = PlayerTrue; _lastAtTime = now; }
        else if (_lastAtTime < 0f) { _lastAt = PlayerTrue; _lastAtTime = now; }
    }

    void FindCar()
    {
        if (PersonalVehicleProvider != null) { PersonalVehicle = PersonalVehicleProvider(); if (PersonalVehicle) return; }
        var c = FindPersonal(DrivableCar.All, KesarMapData.Settings.vehicle.name_tag, out _); PersonalVehicle = c ? c.transform : null;
    }

    /// <summary>The personal vehicle's true position, if it is known.</summary>
    public bool PersonalVehicleAt(out Vector2 at, out float yaw)
    {
        at = default; yaw = 0f; if (!PersonalVehicle) return false; var t = WorldStreamer.ToTrue(PersonalVehicle.position); at = new Vector2(t.x, t.z);
        var f = PersonalVehicle.forward; yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; return true;
    }

    void FollowJob()
    {
        var jobs = KesarJobs.Instance; var p = jobs != null && KesarMapData.Settings.route.follow_job_target ? jobs.Target() : null;
        if (p?.at == null || p.at.Length < 3) { if (DestinationSource == Source.Job) { DestinationSource = Source.None; DestinationName = ""; tracker.Clear(); } _jobTarget = null; return; }
        if (ReferenceEquals(p, _jobTarget) && DestinationSource == Source.Job) return;
        _jobTarget = p; DestinationSource = Source.Job; var j = jobs.Current; DestinationName = j != null && j.dropoff?.point == p ? j.dropoff.name : j != null && j.pickup?.point == p ? j.pickup.name : "Home";
        tracker.SetDestination(new Vector2((float)p.at[0], (float)p.at[2]), PlayerTrue, Mode, Time.unscaledTime);
    }
}
