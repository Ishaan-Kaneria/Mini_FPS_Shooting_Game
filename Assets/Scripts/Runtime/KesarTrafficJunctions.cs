using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lane F: who goes first at Kesar's 16 junctions (no signals are built; the 19 "signal" crossings are data only, so this is give-way).
/// A car asks at its stop line; it may go when no car on a crossing path holds the junction and no car with the right of way is coming:
/// <list type="number">
/// <item>the bigger street first (rank from the street's WORLD-010 class: main 3, residential 2, old-city lane 1);</item>
/// <item>between equals, give way to the car on your right (left-hand traffic, WORLD-008, as India's road regulations have it);</item>
/// <item>a car kept waiting past <c>patience_s</c> counts one rank higher (a gap is taken in the end), and if every car round a junction waits
/// for another (four equal approaches) the one waiting longest goes after <c>deadlock_s</c>: never a permanent deadlock.</item>
/// </list>
/// Only the first car of each lane's queue may hold a junction (a car behind it holding one made a cycle with a third). Paths that cross or merge
/// within <c>conflict_m</c> conflict; two cars from the same lane do not (they follow each other). Pure logic: no Unity objects, testable headless.
/// </summary>
public sealed class KesarTrafficJunctions
{
    sealed class Entry { public int car; public KesarTrafficRoute.Gate gate; public float dist, speed, since = -1f, grantedAt = -1f, seen; public bool granted, inside; }

    readonly Dictionary<string, HashSet<string>> _conflicts = new Dictionary<string, HashSet<string>>();
    readonly Dictionary<string, Dictionary<int, Entry>> _at = new Dictionary<string, Dictionary<int, Entry>>();
    readonly KesarTrafficData.Junction _s;
    /// <summary>For the checks: grants given while a conflicting car held the junction (must stay 0), and deadlock breaks used.</summary>
    public int Overlaps { get; private set; }
    public int DeadlockBreaks { get; private set; }
    public int Grants { get; private set; }
    public int GaveWay { get; private set; }

    public KesarTrafficJunctions(KesarTrafficData.Graph g, KesarTrafficData.Junction s)
    {
        _s = s ?? new KesarTrafficData.Junction();
        foreach (var kv in g.atNode)
        {
            var list = kv.Value;
            for (int i = 0; i < list.Count; i++) for (int j = i + 1; j < list.Count; j++)
                {
                    var a = list[i]; var b = list[j]; if (a.from == b.from) continue;
                    if (a.to == b.to || Near(g.LineOf(a), g.LineOf(b), _s.conflict_m)) { Add(a.id, b.id); Add(b.id, a.id); }
                }
        }
    }
    void Add(string a, string b) { if (!_conflicts.TryGetValue(a, out var h)) _conflicts[a] = h = new HashSet<string>(); h.Add(b); }
    static bool Near(KesarTrafficData.Line a, KesarTrafficData.Line b, float m)
    {
        float m2 = m * m;
        for (int i = 0; i < a.p.Length; i++) for (int j = 0; j < b.p.Length; j++) if ((a.p[i] - b.p[j]).sqrMagnitude < m2) return true;
        // segments crossing between samples
        for (int i = 0; i + 1 < a.p.Length; i++) for (int j = 0; j + 1 < b.p.Length; j++) if (Cross(a.p[i], a.p[i + 1], b.p[j], b.p[j + 1])) return true;
        return false;
    }
    static bool Cross(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2)
    {
        Vector2 r = p2 - p, s = q2 - q; float d = r.x * s.y - r.y * s.x; if (Mathf.Abs(d) < 1e-6f) return false;
        var o = q - p; float t = (o.x * s.y - o.y * s.x) / d, u = (o.x * r.y - o.y * r.x) / d; return t >= 0 && t <= 1 && u >= 0 && u <= 1;
    }
    public bool Conflict(string a, string b) => a != b && _conflicts.TryGetValue(a, out var h) && h.Contains(b);
    public int ConflictCount { get { int n = 0; foreach (var h in _conflicts.Values) n += h.Count; return n / 2; } }

    /// <summary>
    /// The car at <paramref name="dist"/> metres before its stop line (negative once past it) asks to go. True: it may cross the line.
    /// Call every frame while it is within <c>approach_m</c> of the line and until <see cref="Left"/>.
    /// </summary>
    public bool Ask(int car, KesarTrafficRoute.Gate gate, float dist, float speed, float now)
    {
        if (!_at.TryGetValue(gate.node, out var at)) _at[gate.node] = at = new Dictionary<int, Entry>();
        if (!at.TryGetValue(car, out var e)) at[car] = e = new Entry { car = car, gate = gate };
        e.gate = gate; e.dist = dist; e.speed = speed; e.seen = now;
        if (dist <= 0f) e.inside = true;
        if (e.granted) return true;
        if (e.since < 0f && (dist < 6f || speed < 0.5f)) e.since = now;
        // only the first of its lane's queue
        foreach (var o in at.Values) if (o != e && o.gate.fromLane == gate.fromLane && !o.inside && o.dist < dist) return false;
        float waited = e.since < 0f ? 0f : now - e.since; int myRank = gate.rank + (waited > _s.patience_s ? 1 : 0);
        bool deny = false, onlyByWaiters = true;
        foreach (var o in at.Values)
        {
            if (o == e || !Conflict(gate.connector, o.gate.connector)) continue;
            if (o.granted || o.inside) { deny = true; onlyByWaiters = false; break; }
            if (o.dist > _s.yield_look_m) continue;
            float ow = o.since < 0f ? 0f : now - o.since; int oRank = o.gate.rank + (ow > _s.patience_s ? 1 : 0);
            bool theirs = oRank > myRank || (oRank == myRank && FromRight(gate.heading, o.gate.heading) && !(waited > ow + 0.5f && waited > _s.deadlock_s));
            if (theirs) { deny = true; if (o.speed > 0.5f || o.since < 0f) onlyByWaiters = false; }
        }
        if (deny && onlyByWaiters && waited > _s.deadlock_s && Longest(at, e, now)) { deny = false; DeadlockBreaks++; }
        if (deny) { if (dist < 12f) GaveWay++; return false; }
        if (dist > 8f && speed > 0.5f && dist > speed * 3f) return true;      // far yet and nothing in the way: no reservation held for long
        foreach (var o in at.Values) if (o != e && (o.granted || o.inside) && Conflict(gate.connector, o.gate.connector)) Overlaps++;
        e.granted = true; e.grantedAt = now; Grants++; return true;
    }

    bool Longest(Dictionary<int, Entry> at, Entry e, float now)
    {
        float mine = now - e.since;
        foreach (var o in at.Values) if (o != e && !o.granted && o.since >= 0f && now - o.since > mine && Conflict(e.gate.connector, o.gate.connector)) return false;
        return true;
    }

    /// <summary>Left-hand traffic: is the other car (heading <paramref name="theirs"/> into the junction) coming from my right?</summary>
    public static bool FromRight(Vector2 mine, Vector2 theirs)
    {
        // coming from my right means travelling towards my left: its heading points along my left (-x of my right-hand vector)
        var right = new Vector2(mine.y, -mine.x); return Vector2.Dot(theirs, right) < -0.5f;
    }

    /// <summary>The car is past the connector's end (plus clear_after_m): it no longer holds the junction.</summary>
    public void Left(int car, string node) { if (_at.TryGetValue(node, out var at)) at.Remove(car); }
    /// <summary>The car is gone (recycled, taken, wrecked): out of every junction.</summary>
    public void Forget(int car) { foreach (var at in _at.Values) at.Remove(car); }
    /// <summary>Drops entries not asked for a while (a car that stalled away from its line) and a stalled grant before the line.</summary>
    public void Tidy(float now)
    {
        foreach (var at in _at.Values)
        {
            var gone = new List<int>();
            foreach (var e in at.Values)
            {
                if (now - e.seen > 3f) gone.Add(e.car);
                else if (e.granted && !e.inside && now - e.grantedAt > _s.grant_stall_s) e.granted = false;   // safe: it has not crossed its line
            }
            foreach (var c in gone) at.Remove(c);
        }
    }
    public bool Holds(int car, string node) => _at.TryGetValue(node, out var at) && at.TryGetValue(car, out var e) && (e.granted || e.inside);
    /// <summary>Cars holding a node now (granted or inside), for the overlap check.</summary>
    public IEnumerable<(int car, string connector)> Holders(string node) { if (_at.TryGetValue(node, out var at)) foreach (var e in at.Values) if (e.granted || e.inside) yield return (e.car, e.gate.connector); }
}
