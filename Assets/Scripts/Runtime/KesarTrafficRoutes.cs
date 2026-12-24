using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One traffic car's way ahead, in true x, z: lanes and connectors chained on G3a's graph, with the junction lines it must ask at.</summary>
public sealed class KesarTrafficRoute
{
    /// <summary>A piece of the way: a lane (from s0 to s1 of it) or a connector, and where it lies along the route.</summary>
    public struct Leg { public string id; public bool connector; public float from, to; public float limit; }
    /// <summary>A junction entry: the stop line (end of the incoming lane) and the end of the connector, as route distances.</summary>
    public struct Gate { public string node, connector, fromLane, toLane, turn; public float line, exit; public int rank; public Vector2 heading; }

    public readonly List<Vector2> pts = new List<Vector2>();
    public readonly List<float> cum = new List<float>();
    public readonly List<Leg> legs = new List<Leg>();
    public readonly List<Gate> gates = new List<Gate>();
    /// <summary>The lane the route ends on, and how far along it (where the next extension starts).</summary>
    public string endLane; public float endS;
    /// <summary>Nowhere further to go (the edge of the graph): the car is recycled once out of view.</summary>
    public bool deadEnd;
    public float Length => cum.Count > 0 ? cum[cum.Count - 1] : 0f;

    public void Add(Vector2 p)
    {
        if (pts.Count > 0 && (p - pts[pts.Count - 1]).sqrMagnitude < 0.09f) return;
        cum.Add(pts.Count == 0 ? 0f : cum[cum.Count - 1] + Vector2.Distance(pts[pts.Count - 1], p)); pts.Add(p);
    }

    /// <summary>The route distance of the point nearest <paramref name="q"/>, searched from <paramref name="hint"/> forward (and a little back).</summary>
    public float Locate(Vector2 q, float hint, out float off)
    {
        off = float.MaxValue; float best = hint; int i0 = Mathf.Max(0, Index(hint - 10f)), i1 = Mathf.Min(pts.Count - 2, Index(hint + 60f) + 1);
        for (int i = i0; i <= i1; i++)
        {
            var a = pts[i]; var d = pts[i + 1] - a; float L = d.magnitude; if (L < 1e-5f) continue; d /= L;
            float t = Mathf.Clamp(Vector2.Dot(q - a, d), 0f, L); float m = (q - (a + d * t)).magnitude;
            if (m < off) { off = m; best = cum[i] + t; }
        }
        return best;
    }
    int Index(float s) { int lo = 0, hi = Mathf.Max(0, pts.Count - 1); while (hi - lo > 1) { int m = (lo + hi) / 2; if (cum[m] <= s) lo = m; else hi = m; } return lo; }
    public Vector2 At(float s) { if (pts.Count == 0) return Vector2.zero; if (pts.Count == 1) return pts[0]; s = Mathf.Clamp(s, 0f, Length); int i = Mathf.Min(Index(s), pts.Count - 2); float L = cum[i + 1] - cum[i]; return L < 1e-5f ? pts[i] : Vector2.Lerp(pts[i], pts[i + 1], (s - cum[i]) / L); }
    public Vector2 Dir(float s) { if (pts.Count < 2) return Vector2.up; int i = Mathf.Min(Index(Mathf.Clamp(s, 0f, Length)), pts.Count - 2); return (pts[i + 1] - pts[i]).normalized; }
    /// <summary>The leg at a route distance (its lane or connector and the WORLD-010 limit there).</summary>
    public Leg LegAt(float s) { for (int i = 0; i < legs.Count; i++) if (s <= legs[i].to || i == legs.Count - 1) return legs[i]; return default; }

    /// <summary>The points from route distance <paramref name="from"/> on, for the brain (true x, z).</summary>
    public List<Vector2> From(float from)
    {
        var o = new List<Vector2> { At(from) }; for (int i = Index(from) + 1; i < pts.Count; i++) o.Add(pts[i]);
        if (o.Count < 2) o.Add(At(from) + Dir(from) * 5f); return o;
    }
}

/// <summary>
/// Lane F: plans traffic routes on G3a's lane graph. Only car lanes and car connectors (Car access, never a pedestrian-only street, WORLD-010);
/// no U-turns; lane choice for the next turn under left-hand traffic (WORLD-008): a left turn from the kerb lane (index 0), a right turn from the
/// outermost lane, and out of a kerb lane that a parked car stands in (a kerb bay's <c>blocks_lane</c>) before reaching it.
/// </summary>
public static class KesarTrafficRoutes
{
    /// <summary>Is a lane blocked between two of its distances (a parked car in a kerb bay)? Null: never.</summary>
    public delegate bool Blocked(string laneId, float s0, float s1);

    public static KesarTrafficRoute Start(KesarTrafficData.Graph g, KesarTrafficData.Lane lane, float s, float metres, System.Random rng, Blocked blocked)
    {
        var r = new KesarTrafficRoute { endLane = lane.id, endS = s };
        Extend(g, r, metres, rng, blocked);
        return r;
    }

    /// <summary>Adds lanes and turns until the route is <paramref name="metres"/> longer (or reaches the graph's edge).</summary>
    public static void Extend(KesarTrafficData.Graph g, KesarTrafficRoute r, float metres, System.Random rng, Blocked blocked)
    {
        var S = KesarTrafficData.S; float goal = r.Length + metres; int guard = 0;
        while (r.Length < goal && !r.deadEnd && guard++ < 64)
        {
            if (!g.lane.TryGetValue(r.endLane, out var lane) || !g.CarLane(lane)) { r.deadEnd = true; break; }
            var line = g.LineOf(lane); float s0 = Mathf.Clamp(r.endS, 0f, line.Length), len = line.Length;
            // ---- the next turn, and the lane it leaves from (this one or one beside it)
            var par = g.Parallel(lane); bool roomToChange = len - s0 >= S.driver.lane_change_m + S.driver.lane_change_start_m + S.driver.end_margin_m;
            var options = new List<(KesarTrafficData.Connector c, float w)>();
            foreach (var p in par)
            {
                if (p.id != lane.id && !roomToChange) continue;
                foreach (var c in g.CarExits(p))
                {
                    var to = g.lane[c.to]; if (to.segment == lane.segment) continue;                         // no U-turns
                    bool onward = false; foreach (var _ in g.CarExits(to)) { onward = true; break; }
                    float w = c.turn == "left" ? S.turn_weights.left : c.turn == "right" ? S.turn_weights.right : S.turn_weights.straight;
                    if (!onward) w *= 0.05f;                                                                     // the edge of the nine tiles: rarely
                    // left-hand traffic: a left turn from the kerb lane, a right turn from the outermost (WORLD-008)
                    if (par.Count > 1 && ((c.turn == "left" && p.index != par[0].index) || (c.turn == "right" && p.index != par[par.Count - 1].index))) w *= 0.02f;
                    if (blocked != null && blocked(p.id, s0, len)) w *= p.id == lane.id && roomToChange ? 0.01f : 0.001f;   // a parked car ahead in that lane
                    if (w > 0f) options.Add((c, w));
                }
            }
            if (options.Count == 0) { AppendLane(g, r, lane, s0, len); r.deadEnd = true; break; }
            float sum = 0f; foreach (var o in options) sum += o.w; double pick = rng.NextDouble() * sum; var chosen = options[options.Count - 1].c;
            foreach (var o in options) { pick -= o.w; if (pick <= 0) { chosen = o.c; break; } }
            var from = g.lane[chosen.from];
            // ---- along this lane, changing to the lane the turn leaves from; a blocked kerb lane is left at once
            if (from.id != lane.id)
            {
                float c0 = s0 + S.driver.lane_change_start_m;
                bool early = blocked != null && blocked(lane.id, s0, len);
                if (!early) c0 = Mathf.Max(c0, len - S.driver.end_margin_m - S.driver.lane_change_m);
                AppendLane(g, r, lane, s0, c0);
                AppendChange(g, r, lane, from, c0, c0 + S.driver.lane_change_m);
                AppendLane(g, r, from, c0 + S.driver.lane_change_m, len);
            }
            else AppendLane(g, r, lane, s0, len);
            // ---- the junction: its line, the turn, its exit
            var conn = g.LineOf(chosen); float line0 = r.Length;
            for (int i = 0; i < conn.p.Length; i++) r.Add(conn.p[i]);
            var head = from.pts.Length >= 6 ? g.LineOf(from).Dir(g.LineOf(from).Length) : Vector2.up;
            int rank = (int)KesarTrafficData.WeightOf(S.junction.class_rank, g.ClassOf(from), 2f);
            r.gates.Add(new KesarTrafficRoute.Gate { node = chosen.node, connector = chosen.id, fromLane = from.id, toLane = chosen.to, turn = chosen.turn, line = line0, exit = r.Length, rank = rank, heading = head });
            var toLane = g.lane[chosen.to];
            r.legs.Add(new KesarTrafficRoute.Leg { id = chosen.id, connector = true, from = line0, to = r.Length, limit = Mathf.Min(g.LimitMs(from), g.LimitMs(toLane)) });
            r.endLane = chosen.to; r.endS = 0f;
        }
    }

    static void AppendLane(KesarTrafficData.Graph g, KesarTrafficRoute r, KesarTrafficData.Lane l, float a, float b)
    {
        if (b <= a) return; var line = g.LineOf(l); float start = r.Length;
        r.Add(line.At(a)); for (int i = 0; i < line.p.Length; i++) if (line.cum[i] > a + 0.3f && line.cum[i] < b - 0.3f) r.Add(line.p[i]); r.Add(line.At(b));
        r.legs.Add(new KesarTrafficRoute.Leg { id = l.id, from = start, to = r.Length, limit = g.LimitMs(l) });
    }

    /// <summary>A smooth move from one lane to the one beside it, sampled every 3 m (both lanes share their segment, so their distances match).</summary>
    static void AppendChange(KesarTrafficData.Graph g, KesarTrafficRoute r, KesarTrafficData.Lane a, KesarTrafficData.Lane b, float s0, float s1)
    {
        var la = g.LineOf(a); var lb = g.LineOf(b); float start = r.Length; float kb = lb.Length / Mathf.Max(1f, la.Length);
        for (float s = s0; s <= s1 + 0.01f; s += 3f) { float t = Mathf.SmoothStep(0f, 1f, (s - s0) / Mathf.Max(0.1f, s1 - s0)); r.Add(Vector2.Lerp(la.At(s), lb.At(s * kb), t)); }
        r.legs.Add(new KesarTrafficRoute.Leg { id = a.id + ">" + b.id, from = start, to = r.Length, limit = Mathf.Min(g.LimitMs(a), g.LimitMs(b)) });
    }
}
