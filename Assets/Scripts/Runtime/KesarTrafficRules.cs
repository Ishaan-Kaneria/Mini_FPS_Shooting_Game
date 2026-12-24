using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lane F: the pure rules traffic and parked cars obey, apart from driving (which is lane A's <c>KesarCarBrain</c>, see
/// Docs/direction/f/INTERFACE_WITH_A.md). How many cars, where a car may appear, when one is taken away, and whether a bay is clear.
/// No Unity objects: the director (after lane A's answer) and the headless check (FPSKitKesarTraffic.Verify) both call these.
/// Every number is data (<c>KesarTraffic.json</c>, <c>KesarParking.json</c>); speed limits are WORLD-010's through KesarRoads.
/// </summary>
public static class KesarTrafficRules
{
    // ------------------------------------------------------------------ density (by time and place)

    /// <summary>How many moving cars to keep: the tier's cap times the hour's share and the district's weight (experimental counts).</summary>
    public static int Target(KesarTrafficData.Settings s, int tier, double hour, float districtWeight) =>
        Mathf.Clamp(Mathf.RoundToInt(s.caps.For(tier) * KesarTrafficData.HourFactor(hour) * Mathf.Max(0f, districtWeight)), 0, s.caps.For(tier));

    /// <summary>How many parked cars to show near the player: the tier's cap, a little fuller at night (people are home).</summary>
    public static int ParkedTarget(KesarTrafficData.Settings s, int tier, double hour)
    {
        double h = ((hour % 24) + 24) % 24; bool night = h >= 21 || h < 6;
        return Mathf.Clamp(Mathf.RoundToInt(s.parked_caps.For(tier) * (night ? 1f + s.parked.night_extra : 1f)), 0, Mathf.RoundToInt(s.parked_caps.For(tier) * (1f + s.parked.night_extra)));
    }

    /// <summary>How likely a new car starts on this lane: its street class's weight (bazaar lanes and pedestrian-only streets 0).</summary>
    public static float LaneWeight(KesarTrafficData.Graph g, KesarTrafficData.Lane l, KesarTrafficData.Settings s) =>
        !g.CarLane(l) ? 0f : Mathf.Max(0f, KesarTrafficData.WeightOf(s.class_weights, g.ClassOf(l), 0.5f));

    // ------------------------------------------------------------------ spawning and recycling (never in view, never in front)

    public struct Viewer { public Vector2 at, forward; }

    /// <summary>
    /// Why a car may not appear at <paramref name="p"/> (null: it may). Refused nearer than min_m or farther than max_m; anywhere in
    /// front of the player (within ahead_deg and ahead_m), hidden or not; in plain sight (not <paramref name="hidden"/>) nearer than
    /// cutoff_m; hidden but nearer than occluded_min_m; within clear_car_m of any car (the player's own included) or clear_person_m
    /// of a person.
    /// </summary>
    public static string RefuseSpawn(Vector2 p, Viewer v, KesarTrafficData.Spawn s, Func<Vector2, bool> hidden, IList<Vector2> cars, IList<Vector2> people)
    {
        var to = p - v.at; float d = to.magnitude;
        if (d < s.min_m) return $"too near the player ({d:0} m < {s.min_m})";
        if (d > s.max_m) return $"too far ({d:0} m > {s.max_m})";
        if (v.forward.sqrMagnitude > 1e-6f && d < s.ahead_m && Vector2.Angle(v.forward, to) < s.ahead_deg * 0.5f) return $"in front of the player ({Vector2.Angle(v.forward, to):0} deg, {d:0} m)";
        bool isHidden = hidden != null && hidden(p);
        if (!isHidden && d < s.cutoff_m) return $"in sight ({d:0} m < {s.cutoff_m})";
        if (isHidden && d < s.occluded_min_m) return $"hidden but near ({d:0} m < {s.occluded_min_m})";
        if (cars != null) foreach (var c in cars) if ((c - p).sqrMagnitude < s.clear_car_m * s.clear_car_m) return $"a car within {s.clear_car_m} m";
        if (people != null) foreach (var q in people) if ((q - p).sqrMagnitude < s.clear_person_m * s.clear_person_m) return $"a person within {s.clear_person_m} m";
        return null;
    }

    /// <summary>Why a traffic car should be taken away now (null: keep it). Never while it can be seen or while the player drives it.</summary>
    public static string Recycle(float distM, bool seen, bool playerDriving, float blockedS, float stuckS, bool deadEnd, KesarTrafficData.Recycle r)
    {
        if (playerDriving || seen) return null;
        if (distM > r.far_m) return "far";
        if (blockedS > r.blocked_s) return "blocked";
        if (stuckS > r.stuck_s) return "stuck";
        if (deadEnd) return "end of the road";
        return null;
    }

    // ------------------------------------------------------------------ parking clearance (the same rules the generator used)

    /// <summary>
    /// Every clearance rule a parked car at <paramref name="b"/> breaks (empty: clear). Zebras and raised lane mouths (all bays); and for
    /// kerb bays junctions, doors and gates, the ITEM-005 home bay's keep-out, and the corridors of the segment's other lanes. Plus every
    /// owned vehicle standing in the world (<paramref name="owned"/>, true x z): no bay within owned_clear_m of one.
    /// </summary>
    public static List<string> BayProblems(KesarTrafficData.Graph g, KesarTrafficData.ParkingDoc doc, KesarTrafficData.Bay b, IList<Vector2> owned)
    {
        var why = new List<string>(); var R = doc.rules; float hl = R.car_half_length_m, hw = R.car_half_width_m;
        float fx = Mathf.Sin(b.yaw * Mathf.Deg2Rad), fz = Mathf.Cos(b.yaw * Mathf.Deg2Rad);
        foreach (var c in g.doc.crossings)
        {
            bool mouth = c.kind != null && c.kind.Contains("lane mouth");
            float lim = (mouth ? R.lane_mouth_clear_m : R.zebra_clear_m) + c.half_depth + hl;
            float along = (c.x - b.x) * fx + (c.z - b.z) * fz, side = (c.x - b.x) * fz - (c.z - b.z) * fx;
            if (Mathf.Abs(along) < lim && Mathf.Abs(side) < c.length * 0.5f + hw + 0.5f) why.Add($"{c.id} ({(mouth ? "lane mouth" : "zebra")})");
        }
        if (b.mode == "kerb")
        {
            foreach (var n in g.doc.nodes)
                if ((n.kind == "junction" || n.kind == "bridge-head" || n.kind == "gate") && Vector2.Distance(new Vector2(n.x, n.z), b.At) < R.junction_clear_m) why.Add($"junction {n.id}");
            foreach (var d in g.doc.doors)
            {
                float along = (d.x - b.x) * fx + (d.z - b.z) * fz, side = (d.x - b.x) * fz - (d.z - b.z) * fx;
                if (Mathf.Abs(along) < hl + R.door_clear_m && Mathf.Abs(side) < R.door_side_reach_m + hw) why.Add($"door {d.refId ?? d.kind}");
            }
            if (doc.home != null && Vector2.Distance(doc.home.At, b.At) < R.home_keep_out_m) why.Add("ITEM-005 home bay keep-out");
            foreach (var l in g.doc.lanes)
            {
                if (l.segment != b.segment || l.id == b.lane) continue;
                g.LineOf(l).Project(b.At, out _, out float dist); float need = 2f * hw + R.lane_corridor_extra_m;
                if (dist < need) why.Add($"lane {l.id} corridor {dist:0.0} m < {need:0.0}");
            }
        }
        if (owned != null) foreach (var o in owned) if (Vector2.Distance(o, b.At) < R.owned_clear_m) why.Add("an owned vehicle stands here");
        if (!string.IsNullOrEmpty(b.road) && g.ClassOf(b.road) == "pedestrian_only") why.Add("pedestrian-only street");
        return why;
    }
}
