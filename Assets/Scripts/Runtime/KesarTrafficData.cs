using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lane F (parked cars and civilian traffic, Ishaan 2026-12-24): the data traffic runs on, read once from Resources.
/// <list type="bullet">
/// <item><c>KesarTrafficLanes.json</c>: G3a's lane and junction graph, extracted by Docs/direction/f/make_traffic_data.py (never by hand).</item>
/// <item><c>KesarTraffic.json</c>: counts, curves and timings (lane F's provisional settings; counts experimental).</item>
/// <item><c>KesarParking.json</c>: the bays and their clearance rules.</item>
/// </list>
/// Which lanes cars may use: the Car access bit, and never a street whose WORLD-010 class is pedestrian_only (Desai ni Pol).
/// Speed limits are WORLD-010's, through <see cref="KesarRoads.LimitKmh"/>, never typed here. Left-hand traffic (WORLD-008) is the graph's
/// own: the check compares the graph's side with the rule's parameter. Coordinates are true basin metres (x, z); y is the surface height.
/// </summary>
public static class KesarTrafficData
{
    public const int CarAccess = 1;   // RoadGraph.Access.Car

    // ------------------------------------------------------------------ the files' shapes
    [Serializable] public class Node { public string id, kind; public float x, y, z; public string[] segments = new string[0]; }
    [Serializable] public class Segment { public string id, road, cls, from, to; public float width, carriageway, footway, shoulder; public int access; public bool shared; public float[] pts = new float[0]; }
    [Serializable] public class Lane { public string id, segment, road, from, to; public int dir, index, access; public float width; public float[] pts = new float[0]; }
    [Serializable] public class Connector { public string id, node, from, to, turn; public int permitted; public float radius; public bool encroaches; public float[] pts = new float[0]; }
    [Serializable] public class Crossing { public string id, segment, kind; public float x, z, length, half_depth; public bool signal; }
    [Serializable] public class Door { public float x, z; public string kind, refId, segment; }
    [Serializable] public class LanesDoc { public int version; public string baseline, inputHash, graphSha16, drivingSide; public Node[] nodes = new Node[0]; public Segment[] segments = new Segment[0]; public Lane[] lanes = new Lane[0]; public Connector[] connectors = new Connector[0]; public Crossing[] crossings = new Crossing[0]; public Door[] doors = new Door[0]; }

    [Serializable] public class Tiers { public int low, medium, high; public int For(int tier) => tier <= 0 ? low : tier == 1 ? medium : high; }
    [Serializable] public class Weight { public string cls; public float weight; }
    [Serializable] public class District { public string id, name; public float weight = 1f; }
    [Serializable] public class Turns { public float straight = 0.5f, left = 0.25f, right = 0.25f; }
    [Serializable] public class Spawn { public float min_m = 70, max_m = 260, ahead_deg = 120, ahead_m = 300, occluded_min_m = 90, cutoff_m = 200, clear_car_m = 18, clear_person_m = 5, tick_s = 0.5f, lift_m = 0.5f, ground_reach_m = 8; public int tries = 24, per_tick = 1; }
    [Serializable] public class Recycle { public float far_m = 320, blocked_s = 90, stuck_s = 60; }
    [Serializable] public class Driver { public float limit_scale_min = 0.85f, limit_scale_max = 1f, plan_ahead_m = 400, extend_below_m = 120, stop_decel = 3f, stop_gap_m = 1f, lane_change_m = 24, lane_change_start_m = 3, end_margin_m = 15; }
    [Serializable] public class Junction { public Weight[] class_rank = new Weight[0]; public float approach_m = 35, yield_look_m = 45, clear_after_m = 3, conflict_m = 2.2f, patience_s = 20, deadlock_s = 8, grant_stall_s = 10; public string give_way_to = "right"; }
    [Serializable] public class Parked { public float radius_m = 170, kerb_occupancy = 0.55f, lot_occupancy = 0.6f, night_extra = 0.25f, tick_s = 1f; }
    [Serializable] public class Figure { public float drop_m = 1.6f; }
    [Serializable] public class Settings
    {
        public bool experimental = true; public Tiers caps = new Tiers { low = 4, medium = 8, high = 12 }, parked_caps = new Tiers { low = 8, medium = 14, high = 22 };
        public float[] hour_curve = new float[0]; public Weight[] class_weights = new Weight[0]; public District[] districts = new District[0]; public Turns turn_weights = new Turns();
        public Spawn spawn = new Spawn(); public Recycle recycle = new Recycle(); public Driver driver = new Driver(); public Junction junction = new Junction(); public Parked parked = new Parked(); public Figure figure = new Figure();
    }

    [Serializable] public class ParkRules
    {
        public float bay_length_m = 5.2f, bay_width_m = 2.6f, car_half_width_m = 0.95f, car_half_length_m = 2.35f, kerb_gap_m = 0.15f, kerb_pitch_m = 6f,
            zebra_clear_m = 6f, lane_mouth_clear_m = 4f, junction_clear_m = 45f, door_clear_m = 1.5f, door_side_reach_m = 6f, gate_clear_m = 6f, home_keep_out_m = 15f,
            lane_corridor_extra_m = 0.4f, lot_margin_m = 1f, lot_aisle_m = 6f, lot_entrance_clear_m = 3.5f, drive_out_reach_m = 10f, owned_clear_m = 6f, park_lift_m = 0.4f;
    }
    [Serializable] public class Bay { public string id, mode, segment, road, lane, blocks_lane, slot, reserved; public float x, z, yaw, along; public bool drive_out; public string[] keep_clear = new string[0]; public Vector2 At => new Vector2(x, z); }
    [Serializable] public class ParkingDoc { public int version; public string graphSha16; public ParkRules rules = new ParkRules(); public Bay home; public Bay[] bays = new Bay[0]; }

    // ------------------------------------------------------------------ a polyline in true x, z
    public sealed class Line
    {
        public readonly Vector2[] p; public readonly float[] cum; public readonly float[] y;
        public float Length => cum[cum.Length - 1];
        public Line(float[] xyz, bool hasY)
        {
            int step = hasY ? 3 : 2, n = xyz.Length / step; p = new Vector2[n]; y = new float[n]; cum = new float[Math.Max(1, n)];
            for (int i = 0; i < n; i++) { p[i] = new Vector2(xyz[i * step], xyz[i * step + (hasY ? 2 : 1)]); y[i] = hasY ? xyz[i * step + 1] : 0f; if (i > 0) cum[i] = cum[i - 1] + Vector2.Distance(p[i - 1], p[i]); }
        }
        int Seg(float s) { int lo = 0, hi = p.Length - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (cum[m] <= s) lo = m; else hi = m; } return lo; }
        public Vector2 At(float s) { if (p.Length == 1) return p[0]; s = Mathf.Clamp(s, 0f, Length); int i = Seg(s); float L = cum[i + 1] - cum[i]; return L < 1e-5f ? p[i] : Vector2.Lerp(p[i], p[i + 1], (s - cum[i]) / L); }
        public float HeightAt(float s) { if (p.Length == 1) return y[0]; s = Mathf.Clamp(s, 0f, Length); int i = Seg(s); float L = cum[i + 1] - cum[i]; return L < 1e-5f ? y[i] : Mathf.Lerp(y[i], y[i + 1], (s - cum[i]) / L); }
        public Vector2 Dir(float s) { if (p.Length < 2) return Vector2.up; int i = Mathf.Min(Seg(Mathf.Clamp(s, 0f, Length)), p.Length - 2); return (p[i + 1] - p[i]).normalized; }
        /// <summary>Distance along the line of the nearest point to <paramref name="q"/>; <paramref name="lateral"/> is its side (+ right of travel).</summary>
        public float Project(Vector2 q, out float lateral, out float dist)
        {
            float best = float.MaxValue, bs = 0f; lateral = 0f;
            for (int i = 0; i + 1 < p.Length; i++)
            {
                var a = p[i]; var d = p[i + 1] - a; float L = d.magnitude; if (L < 1e-5f) continue; d /= L;
                float t = Mathf.Clamp(Vector2.Dot(q - a, d), 0f, L); var c = a + d * t; float m = (q - c).sqrMagnitude;
                if (m < best) { best = m; bs = cum[i] + t; var o = q - a; lateral = o.x * d.y - o.y * d.x; }
            }
            dist = Mathf.Sqrt(best); return bs;
        }
    }

    // ------------------------------------------------------------------ the graph, indexed
    public sealed class Graph
    {
        public readonly LanesDoc doc;
        public readonly Dictionary<string, Lane> lane = new Dictionary<string, Lane>();
        public readonly Dictionary<string, Segment> seg = new Dictionary<string, Segment>();
        public readonly Dictionary<string, Node> node = new Dictionary<string, Node>();
        public readonly Dictionary<string, Connector> conn = new Dictionary<string, Connector>();
        public readonly Dictionary<string, List<Connector>> outOf = new Dictionary<string, List<Connector>>();
        public readonly Dictionary<string, List<Connector>> atNode = new Dictionary<string, List<Connector>>();
        readonly Dictionary<string, Line> _lines = new Dictionary<string, Line>();
        readonly Dictionary<string, string> _cls = new Dictionary<string, string>();

        public Graph(LanesDoc d)
        {
            doc = d ?? new LanesDoc();
            foreach (var s in doc.segments) seg[s.id] = s;
            foreach (var n in doc.nodes) node[n.id] = n;
            foreach (var l in doc.lanes) lane[l.id] = l;
            foreach (var c in doc.connectors)
            {
                conn[c.id] = c;
                if (!outOf.TryGetValue(c.from, out var a)) outOf[c.from] = a = new List<Connector>(); a.Add(c);
                if (!atNode.TryGetValue(c.node, out var b)) atNode[c.node] = b = new List<Connector>(); b.Add(c);
            }
            foreach (var r in KesarRoads.All) if (r != null && !string.IsNullOrEmpty(r.key)) _cls[r.key] = r.road;
        }

        public Line LineOf(Lane l) { if (!_lines.TryGetValue(l.id, out var x)) _lines[l.id] = x = new Line(l.pts, true); return x; }
        public Line LineOf(Connector c) { if (!_lines.TryGetValue(c.id, out var x)) _lines[c.id] = x = new Line(c.pts, true); return x; }
        public Line LineOf(Segment s) { if (!_lines.TryGetValue(s.id, out var x)) _lines[s.id] = x = new Line(s.pts, false); return x; }

        /// <summary>WORLD-010's class of a street key (KesarRoads.json); unknown keys read as residential, as KesarRoads does.</summary>
        public string ClassOf(string roadKey) => roadKey != null && _cls.TryGetValue(roadKey, out var c) ? c : "residential";
        public string ClassOf(Lane l) => ClassOf(l.road);
        /// <summary>WORLD-010: this lane's limit, m/s (NaN when the rule's data is missing; 0 on a pedestrian-only street).</summary>
        public float LimitMs(Lane l) => KesarRoads.LimitKmh(ClassOf(l)) / 3.6f;

        /// <summary>A lane normal traffic may use: the Car access bit, and never a pedestrian-only street (WORLD-010).</summary>
        public bool CarLane(Lane l) => l != null && (l.access & CarAccess) != 0 && ClassOf(l) != "pedestrian_only" && !(LimitMs(l) <= 0f);
        public bool CarConnector(Connector c) => c != null && (c.permitted & CarAccess) != 0 && lane.TryGetValue(c.from, out var a) && lane.TryGetValue(c.to, out var b) && CarLane(a) && CarLane(b);

        /// <summary>Lanes beside this one going the same way on the same segment, this one included, kerb lane (index 0) first.</summary>
        public List<Lane> Parallel(Lane l)
        {
            var o = new List<Lane>();
            foreach (var x in doc.lanes) if (x.segment == l.segment && x.dir == l.dir && CarLane(x)) o.Add(x);
            o.Sort((a, b) => a.index.CompareTo(b.index)); return o;
        }

        /// <summary>Car connectors out of a lane.</summary>
        public IEnumerable<Connector> CarExits(Lane l) { if (outOf.TryGetValue(l.id, out var a)) foreach (var c in a) if (CarConnector(c)) yield return c; }

        /// <summary>The lane's side of its segment: + right of the lane's own travel, - left. Left-hand traffic puts every car lane on the left (negative).</summary>
        public float SideOf(Lane l)
        {
            if (!seg.TryGetValue(l.segment, out var s)) return 0f; var sl = LineOf(s); var ll = LineOf(l); var mid = ll.At(ll.Length * 0.5f);
            sl.Project(mid, out float lat, out _); var segDir = sl.Dir(sl.Project(mid, out _, out _)); var laneDir = ll.Dir(ll.Length * 0.5f);
            return Vector2.Dot(segDir, laneDir) >= 0f ? lat : -lat;
        }
    }

    // ------------------------------------------------------------------ loading (once; tests may hand in their own text)
    static Graph _graph; static Settings _settings; static ParkingDoc _parking;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _graph = null; _settings = null; _parking = null; }

    public static Graph G { get { if (_graph == null) { var t = Resources.Load<TextAsset>("KesarTrafficLanes"); _graph = new Graph(t ? JsonUtility.FromJson<LanesDoc>(t.text) : new LanesDoc()); } return _graph; } }
    public static Settings S { get { if (_settings == null) { var t = Resources.Load<TextAsset>("KesarTraffic"); _settings = t ? JsonUtility.FromJson<Settings>(t.text) : new Settings(); } return _settings; } }
    public static ParkingDoc P { get { if (_parking == null) { var t = Resources.Load<TextAsset>("KesarParking"); _parking = t ? JsonUtility.FromJson<ParkingDoc>(t.text) : new ParkingDoc(); } return _parking; } }

    /// <summary>Tests: use these texts instead of the Resources files (null keeps the file).</summary>
    public static void Use(string lanes, string settings, string parking)
    {
        if (lanes != null) _graph = new Graph(JsonUtility.FromJson<LanesDoc>(lanes));
        if (settings != null) _settings = JsonUtility.FromJson<Settings>(settings);
        if (parking != null) _parking = JsonUtility.FromJson<ParkingDoc>(parking);
    }

    // ------------------------------------------------------------------ small lookups
    public static float WeightOf(Weight[] table, string cls, float fallback) { if (table != null) foreach (var w in table) if (w.cls == cls) return w.weight; return fallback; }

    /// <summary>The hour curve at a fractional hour, interpolated (1 when the curve is missing).</summary>
    public static float HourFactor(double hour)
    {
        var c = S.hour_curve; if (c == null || c.Length == 0) return 1f;
        double h = ((hour % 24) + 24) % 24; int i = (int)Math.Floor(h * c.Length / 24.0) % c.Length; float f = (float)(h * c.Length / 24.0 - Math.Floor(h * c.Length / 24.0));
        return Mathf.Clamp01(Mathf.Lerp(c[i], c[(i + 1) % c.Length], f));
    }

    /// <summary>A number from 0 to 1 that depends only on the text (the same bay gets the same car on the same day).</summary>
    public static double Chance(string key) { uint h = 2166136261; foreach (char ch in key) h = (h ^ ch) * 16777619; h ^= h >> 15; h *= 2246822519; h ^= h >> 13; h *= 3266489917; h ^= h >> 16; return h / 4294967296.0; }
}
