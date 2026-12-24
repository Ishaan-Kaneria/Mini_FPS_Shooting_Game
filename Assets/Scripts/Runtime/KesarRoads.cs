using System;
using UnityEngine;

/// <summary>
/// WORLD-010 (proposed 2026-12-23): which road class a point of Kesar is on, and its speed limit. The streets and their class come
/// from Resources/KesarRoads.json (written by FPSKitKesar.ExportRoads from the approved street plan; never edited by hand); the limits
/// are the rule's parameters, read through <see cref="RuleParams"/>, never typed here. AI drivers keep to them (NPC-010); the player may
/// exceed them with no penalty until a rule for one is approved (NPC-012). A pedestrian-only lane is closed to traffic.
/// Coordinates are true (basin) metres, x and z.
/// </summary>
public static class KesarRoads
{
    [Serializable] public class Road { public string key, name, road; public float width; public float[] pts; }
    [Serializable] class Doc { public Road[] roads; }
    static Doc _doc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _doc = null; _warned = false; }
    static bool _warned;


    public static Road[] All { get { if (_doc == null) { var t = Resources.Load<TextAsset>("KesarRoads"); _doc = t ? JsonUtility.FromJson<Doc>(t.text) : new Doc(); _doc.roads ??= new Road[0]; } return _doc.roads; } }

    /// <summary>The road a true point is on: inside its width, the one lined up best with <paramref name="heading"/> at a junction. Null off every road.</summary>
    public static Road At(Vector2 at, Vector2 heading)
    {
        Road best = null; float bestScore = -1f;
        foreach (var r in All)
        {
            if (r.pts == null || r.pts.Length < 4) continue;
            for (int i = 0; i + 3 < r.pts.Length; i += 2)
            {
                var a = new Vector2(r.pts[i], r.pts[i + 1]); var b = new Vector2(r.pts[i + 2], r.pts[i + 3]); var d = b - a; float len = d.magnitude; if (len < 0.01f) continue; d /= len;
                var o = at - a; float along = Vector2.Dot(o, d), side = Mathf.Abs(o.x * d.y - o.y * d.x);
                if (along < -r.width * 0.5f || along > len + r.width * 0.5f || side > r.width * 0.5f) continue;
                float score = heading.sqrMagnitude > 0.01f ? Mathf.Abs(Vector2.Dot(heading.normalized, d)) : 1f;
                if (score > bestScore) { bestScore = score; best = r; }
            }
        }
        return best;
    }

    /// <summary>Whether WORLD-010's limits are in the game's data (approved 2026-12-24). Their absence is a broken build, reported as an
    /// error once (the console checks fail on it); <see cref="LimitKmh"/> then answers NaN and an AI driver crawls, never a number typed here.</summary>
    public static bool LimitsKnown => RuleParams.Has("WORLD-010", "residential_kmh");

    /// <summary>The limit of a road class in km/h (WORLD-010's parameters). Pedestrian-only: 0. An unknown class reads as residential.
    /// NaN only if the rule's data is missing (<see cref="LimitsKnown"/>).</summary>
    public static float LimitKmh(string road)
    {
        if (road == "pedestrian_only") return 0f;
        if (!LimitsKnown) { if (!_warned) { _warned = true; Debug.LogError("[KesarRoads] WORLD-010's road limits are missing from RuleParameters.json"); } return float.NaN; }
        switch (road)
        {
            case "bazaar": return (float)RuleParams.Number("WORLD-010", "bazaar_kmh");
            case "old_city_lane": return (float)RuleParams.Number("WORLD-010", "old_city_lane_kmh");
            case "main_road": return (float)RuleParams.Number("WORLD-010", "main_road_kmh");
            case "industrial": return (float)RuleParams.Number("WORLD-010", "industrial_kmh");
            case "highway": { var h = RuleParams.Numbers("WORLD-010", "highway_kmh"); return h != null && h.Length > 0 ? (float)h[0] : float.NaN; }
            default: return (float)RuleParams.Number("WORLD-010", "residential_kmh");
        }
    }

    /// <summary>The limit where a car is, m/s: the road it is on, or the residential limit off every road (a yard, a junction box).</summary>
    public static float LimitAt(Vector2 at, Vector2 heading) { var r = At(at, heading); return LimitKmh(r != null ? r.road : "residential") / 3.6f; }
}
