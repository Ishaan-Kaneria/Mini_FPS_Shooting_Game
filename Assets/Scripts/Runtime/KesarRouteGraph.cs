using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A planned route: the line to draw (true x z), from where the player stands to the destination.</summary>
public sealed class KesarRoute
{
    public KesarRouteGraph.Mode mode;
    [Tooltip("The whole line: the player, onto the network, along it, off it, the destination.")] public readonly List<Vector2> points = new List<Vector2>();
    [Tooltip("Metres along the line at each point.")] public readonly List<float> along = new List<float>();
    [Tooltip("The edges used, in order (graph edge indices); their tags tell which street or kind of path.")] public readonly List<int> edges = new List<int>();
    public float startLegM, endLegM, cost;
    public Vector2 destination;
    public float Length => along.Count > 0 ? along[along.Count - 1] : 0f;
    /// <summary>The network part of the line: points[1] .. points[Count - 2] (the first and last legs are straight lines off it).</summary>
    public int NetworkFirst => 1;
    public int NetworkLast => points.Count - 2;

    public void Finish() { along.Clear(); float s = 0f; for (int i = 0; i < points.Count; i++) { if (i > 0) s += Vector2.Distance(points[i - 1], points[i]); along.Add(s); } }

    /// <summary>The nearest point of the line to <paramref name="p"/>: its distance and how far along the line it is.</summary>
    public float Nearest(Vector2 p, out float alongM, out int segment)
    {
        float best = float.MaxValue; alongM = 0f; segment = 0;
        for (int i = 0; i + 1 < points.Count; i++)
        {
            var a = points[i]; var d = points[i + 1] - a; float l2 = d.sqrMagnitude; float t = l2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l2) : 0f;
            float dist = Vector2.Distance(p, a + d * t);
            if (dist <= best) { best = dist; alongM = along[i] + t * Mathf.Sqrt(l2); segment = i; }
        }
        return best;
    }
}

/// <summary>
/// A street network to route on (lane D, M2): nodes in true x z, straight edges with a cost per metre and a tag. Two are made:
/// <list type="bullet">
/// <item><b>Driving</b> (<see cref="Driving"/>): Kesar's drivable roads from <see cref="KesarRoads"/> (WORLD-010). A pedestrian-only street
/// (Desai ni Pol) is never added, so a driving route can never use it (WORLD-010: closed to normal vehicle routing). The cost is the time
/// at the road's limit, or the length (data).</item>
/// <item><b>Walking</b> (<see cref="Walking(KesarWalkGraph)"/>): the citizens' walking graph (pavements, zebra crossings, the lanes),
/// the same one the job marker's metres come from; or, when no walking graph is in the scene, every street including the
/// pedestrian-only ones and every lane of the map data (<see cref="WalkingFromMap"/>).</item>
/// </list>
/// Pure data and A*; no scene objects, so it is tested headless (FPSKitKesarMap.Verify).
/// </summary>
public sealed class KesarRouteGraph
{
    public enum Mode { Walk, Drive }
    public struct Edge { public int a, b; public float length, costPerM; public string tag; }

    public readonly List<Vector2> nodes = new List<Vector2>();
    public readonly List<Edge> edges = new List<Edge>();
    public Mode mode;
    [Tooltip("Where it came from, for reports.")] public string source = "";
    List<int>[] _at; float _minCost = float.MaxValue;

    public int NodeCount => nodes.Count;

    // ------------------------------------------------------------------ building

    readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();
    const float Cell = 4f;
    static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

    /// <summary>The node at <paramref name="p"/>, or a new one; nodes closer than <paramref name="merge"/> metres are one.</summary>
    public int Node(Vector2 p, float merge = 0.5f)
    {
        int cx = Mathf.FloorToInt(p.x / Cell), cy = Mathf.FloorToInt(p.y / Cell);
        for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                if (_cells.TryGetValue(Key(cx + dx, cy + dy), out var l)) foreach (var n in l) if ((nodes[n] - p).sqrMagnitude <= merge * merge) return n;
        nodes.Add(p); int id = nodes.Count - 1; var k = Key(cx, cy);
        if (!_cells.TryGetValue(k, out var list)) _cells[k] = list = new List<int>(); list.Add(id); _at = null; return id;
    }

    public void Link(int a, int b, float costPerM, string tag)
    {
        if (a == b) return; float len = Vector2.Distance(nodes[a], nodes[b]); if (len < 1e-3f) return;
        edges.Add(new Edge { a = a, b = b, length = len, costPerM = costPerM, tag = tag }); _minCost = Mathf.Min(_minCost, costPerM); _at = null;
    }

    public List<int> At(int node) { Index(); return _at[node]; }
    void Index()
    {
        if (_at != null && _at.Length == nodes.Count) return;
        _at = new List<int>[nodes.Count]; for (int i = 0; i < _at.Length; i++) _at[i] = new List<int>(4);
        for (int e = 0; e < edges.Count; e++) { _at[edges[e].a].Add(e); _at[edges[e].b].Add(e); }
    }

    /// <summary>A polyline to add: its points, its half width (how far from it another line's end still joins it), its cost and tag.</summary>
    public struct Line { public Vector2[] pts; public float halfWidth, costPerM; public string tag; }

    /// <summary>
    /// Adds polylines and joins them where they meet: where two cross, and where one ends within the other's half width plus
    /// <paramref name="joinM"/> (a lane that stops at a street's kerb joins the street, with a short link to its centre line).
    /// </summary>
    public void AddLines(List<Line> lines, float joinM)
    {
        var segs = new List<(Vector2 a, Vector2 b, int line)>();
        for (int i = 0; i < lines.Count; i++) { var p = lines[i].pts; for (int k = 0; k + 1 < p.Length; k++) if ((p[k + 1] - p[k]).sqrMagnitude > 1e-4f) segs.Add((p[k], p[k + 1], i)); }
        var cuts = new List<float>[segs.Count]; for (int i = 0; i < cuts.Length; i++) cuts[i] = new List<float> { 0f, 1f };
        var joins = new List<(Vector2 end, int seg, float t, int endLine)>();
        // a line's two ends, for joining onto others
        var ends = new List<(Vector2 p, int line)>();
        for (int i = 0; i < lines.Count; i++) { var p = lines[i].pts; if (p.Length < 2) continue; ends.Add((p[0], i)); ends.Add((p[p.Length - 1], i)); }
        for (int i = 0; i < segs.Count; i++)
        {
            var (a, b, li) = segs[i]; var d = b - a; float l2 = d.sqrMagnitude; float reach = lines[li].halfWidth + joinM;
            var lo = Vector2.Min(a, b) - Vector2.one * reach; var hi = Vector2.Max(a, b) + Vector2.one * reach;
            foreach (var (e, el) in ends)
            {
                if (el == li || e.x < lo.x || e.y < lo.y || e.x > hi.x || e.y > hi.y) continue;
                float t = Mathf.Clamp01(Vector2.Dot(e - a, d) / l2); var q = a + d * t;
                if ((e - q).sqrMagnitude > reach * reach) continue;
                cuts[i].Add(t); if ((e - q).sqrMagnitude > 0.25f) joins.Add((e, i, t, el));
            }
            for (int j = 0; j < segs.Count; j++)
            {
                if (segs[j].line == li) continue; var (c, e2, _) = segs[j];
                if (Mathf.Max(c.x, e2.x) < lo.x || Mathf.Min(c.x, e2.x) > hi.x || Mathf.Max(c.y, e2.y) < lo.y || Mathf.Min(c.y, e2.y) > hi.y) continue;
                if (Cross(a, b, c, e2, out float t)) cuts[i].Add(t);
            }
        }
        for (int i = 0; i < segs.Count; i++)
        {
            var (a, b, li) = segs[i]; var ts = cuts[i]; ts.Sort(); int prev = -1;
            foreach (var t in ts) { int n = Node(Vector2.Lerp(a, b, t)); if (prev >= 0 && prev != n) Link(prev, n, lines[li].costPerM, lines[li].tag); prev = n; }
        }
        foreach (var (end, seg, t, endLine) in joins)
        {
            var (a, b, _) = segs[seg]; int n = Node(Vector2.Lerp(a, b, t)); int m = Node(end);
            Link(m, n, lines[endLine].costPerM, lines[endLine].tag);   // the short link onto the street is used like the line that ends there
        }
    }

    static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t)
    {
        t = 0f; var r = b - a; var s = d - c; float den = r.x * s.y - r.y * s.x; if (Mathf.Abs(den) < 1e-6f) return false;
        var q = c - a; t = (q.x * s.y - q.y * s.x) / den; float u = (q.x * r.y - q.y * r.x) / den;
        return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
    }

    // ------------------------------------------------------------------ the two networks

    /// <summary>
    /// The driving network: every road of <paramref name="roads"/> except the pedestrian-only class (WORLD-010). Cost per metre: seconds
    /// at the class's limit (<paramref name="limitKmh"/>, WORLD-010's parameters), or 1 with <paramref name="byTime"/> false; a
    /// pedestrian-priority street costs <paramref name="pedestrianPriorityFactor"/> times more. Edge tags are the road keys.
    /// </summary>
    public static KesarRouteGraph Driving(KesarRoads.Road[] roads, Func<string, float> limitKmh, bool byTime, float pedestrianPriorityFactor, ICollection<string> pedestrianPriority, float joinM)
    {
        var g = new KesarRouteGraph { mode = Mode.Drive }; var lines = new List<Line>(); var skipped = new List<string>();
        foreach (var r in roads)
        {
            if (r?.pts == null || r.pts.Length < 4) continue;
            if (r.road == "pedestrian_only") { skipped.Add(r.name); continue; }   // WORLD-010: never in a driving route
            float kmh = limitKmh != null ? limitKmh(r.road) : 25f; if (float.IsNaN(kmh) || kmh <= 0f) kmh = 5f;   // an unknown limit crawls, never a typed number
            float cost = byTime ? 3.6f / kmh : 1f; if (pedestrianPriority != null && pedestrianPriority.Contains(r.key)) cost *= Mathf.Max(1f, pedestrianPriorityFactor);
            lines.Add(new Line { pts = Pts(r.pts), halfWidth = r.width * 0.5f, costPerM = cost, tag = r.key });
        }
        g.AddLines(lines, joinM);
        g.source = $"driving: {lines.Count} roads from KesarRoads ({(byTime ? "fastest by WORLD-010 limits" : "shortest")}), left out (pedestrian only): {(skipped.Count > 0 ? string.Join(", ", skipped) : "none")}";
        return g;
    }

    /// <summary>The walking network from the citizens' walking graph (true coordinates, straight links). Tags: footway, zebra, lane.</summary>
    public static KesarRouteGraph Walking(KesarWalkGraph w)
    {
        var g = new KesarRouteGraph { mode = Mode.Walk };
        var ids = new int[w.nodes.Length]; for (int i = 0; i < ids.Length; i++) ids[i] = g.Node(new Vector2(w.nodes[i].x, w.nodes[i].z), 0.05f);
        foreach (var l in w.links) g.Link(ids[l.a], ids[l.b], 1f, l.kind == KesarWalkGraph.Zebra ? "zebra" : l.kind == KesarWalkGraph.Lane ? "lane" : "footway");
        g.source = $"walking: the citizens' walking graph ({w.nodes.Length} nodes, {w.links.Length} links)";
        return g;
    }

    /// <summary>The walking network when no walking graph is loaded: every street (pedestrian-only ones too) and every lane of the map data.</summary>
    public static KesarRouteGraph WalkingFromMap(KesarMapData.Map map, float joinM)
    {
        var g = new KesarRouteGraph { mode = Mode.Walk }; var lines = new List<Line>();
        foreach (var s in map.streets) if (s.pts.Length >= 4) lines.Add(new Line { pts = Pts(s.pts), halfWidth = s.width * 0.5f + map.SidewalkOf(s.cls), costPerM = 1f, tag = s.key });
        foreach (var l in map.lanes) if (l.pts.Length >= 4) lines.Add(new Line { pts = Pts(l.pts), halfWidth = l.width * 0.5f, costPerM = 1f, tag = "lane" });
        g.AddLines(lines, joinM);
        g.source = $"walking: the map data's {map.streets.Length} streets and {map.lanes.Length} lanes (no walking graph in the scene)";
        return g;
    }

    public static Vector2[] Pts(float[] f) { var p = new Vector2[f.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(f[2 * i], f[2 * i + 1]); return p; }

    // ------------------------------------------------------------------ queries

    /// <summary>The nearest point on any edge: the edge, how far along it (0..1) and the point. -1 for an empty graph.</summary>
    public int Snap(Vector2 p, out float t, out Vector2 q)
    {
        int best = -1; float bd = float.MaxValue; t = 0f; q = p;
        for (int e = 0; e < edges.Count; e++)
        {
            var a = nodes[edges[e].a]; var d = nodes[edges[e].b] - a; float l2 = d.sqrMagnitude; float tt = l2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l2) : 0f; var qq = a + d * tt;
            float dd = (p - qq).sqrMagnitude; if (dd < bd) { bd = dd; best = e; t = tt; q = qq; }
        }
        return best;
    }

    /// <summary>The cheapest route from <paramref name="from"/> to <paramref name="to"/> (A*), with straight legs on and off the network
    /// at the nearest points. Null if the graph is empty or the two are not connected.</summary>
    public KesarRoute Find(Vector2 from, Vector2 to)
    {
        int es = Snap(from, out float ts, out var qs), ee = Snap(to, out float te, out var qe); if (es < 0 || ee < 0) return null;
        var r = new KesarRoute { mode = mode, destination = to, startLegM = Vector2.Distance(from, qs), endLegM = Vector2.Distance(to, qe) };
        r.points.Add(from); r.points.Add(qs);
        if (es == ee)
        {
            r.edges.Add(es); r.cost = edges[es].costPerM * edges[es].length * Mathf.Abs(te - ts);
            r.points.Add(qe); r.points.Add(to); r.Finish(); return r;
        }
        Index(); int n = nodes.Count, S = n, D = n + 1;
        var g = new float[n + 2]; var prev = new int[n + 2]; var via = new int[n + 2]; var done = new bool[n + 2];
        for (int i = 0; i < g.Length; i++) { g[i] = float.MaxValue; prev[i] = -1; via[i] = -1; }
        float h(int v) => Vector2.Distance(v == S ? qs : v == D ? qe : nodes[v], qe) * (_minCost < float.MaxValue ? _minCost : 1f);
        var heap = new List<(float f, int v)>(); g[S] = 0f; Push(heap, (h(S), S));
        var se = edges[es]; var de = edges[ee];
        while (heap.Count > 0)
        {
            var (_, u) = Pop(heap); if (done[u]) continue; done[u] = true; if (u == D) break;
            void Relax(int v, float w, int edge) { if (done[v]) return; float k = g[u] + w; if (k < g[v]) { g[v] = k; prev[v] = u; via[v] = edge; Push(heap, (k + h(v), v)); } }
            if (u == S) { Relax(se.a, se.costPerM * se.length * ts, es); Relax(se.b, se.costPerM * se.length * (1f - ts), es); continue; }
            // reaching the destination's edge from either of its ends
            if (u == de.a) Relax(D, de.costPerM * de.length * te, ee);
            if (u == de.b) Relax(D, de.costPerM * de.length * (1f - te), ee);
            foreach (var e in _at[u]) { var x = edges[e]; Relax(x.a == u ? x.b : x.a, x.costPerM * x.length, e); }
        }
        if (prev[D] < 0) return null;
        var chain = new List<int>(); for (int v = D; v != S; v = prev[v]) chain.Add(v); chain.Reverse();
        foreach (var v in chain) { if (v != D) r.points.Add(nodes[v]); r.edges.Add(via[v]); }
        r.points.Add(qe); r.points.Add(to); r.cost = g[D]; r.Finish(); return r;
    }

    static void Push(List<(float f, int v)> h, (float f, int v) x) { h.Add(x); int i = h.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (h[p].f <= h[i].f) break; (h[p], h[i]) = (h[i], h[p]); i = p; } }
    static (float f, int v) Pop(List<(float f, int v)> h)
    {
        var top = h[0]; h[0] = h[h.Count - 1]; h.RemoveAt(h.Count - 1); int i = 0;
        while (true) { int a = 2 * i + 1, b = a + 1, m = i; if (a < h.Count && h[a].f < h[m].f) m = a; if (b < h.Count && h[b].f < h[m].f) m = b; if (m == i) break; (h[m], h[i]) = (h[i], h[m]); i = m; }
        return top;
    }

    /// <summary>How many separate pieces the network is in (1 = everything reachable from everything).</summary>
    public int Pieces()
    {
        Index(); var seen = new bool[nodes.Count]; int pieces = 0; var stack = new Stack<int>();
        for (int s = 0; s < nodes.Count; s++)
        {
            if (seen[s] || _at[s].Count == 0) continue; pieces++; stack.Push(s); seen[s] = true;
            while (stack.Count > 0) { int u = stack.Pop(); foreach (var e in _at[u]) { int v = edges[e].a == u ? edges[e].b : edges[e].a; if (!seen[v]) { seen[v] = true; stack.Push(v); } } }
        }
        return pieces;
    }
}
