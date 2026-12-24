using System;
using UnityEngine;

/// <summary>
/// Follows the player along a planned route (lane D, M2) and plans it again after a wrong turn: farther from the line than the
/// mode's off-route distance for off_route_s seconds (both data, <c>KesarMapConfig.json</c> route), never sooner than min_replan_s
/// after the last plan. A change between walking and driving plans again at once, on the other network. Plain C#: the clock is
/// passed in, so the headless check drives it with made-up positions and times.
/// </summary>
public sealed class KesarRouteTracker
{
    public Func<KesarRouteGraph.Mode, KesarRouteGraph> graphFor;
    public KesarMapData.Route cfg = new KesarMapData.Route();

    public KesarRoute Route { get; private set; }
    public bool HasDestination { get; private set; }
    public Vector2 Destination { get; private set; }
    public KesarRouteGraph.Mode Mode { get; private set; }
    public bool Arrived { get; private set; }
    /// <summary>Plans made after the first one for this destination: wrong turns and mode changes.</summary>
    public int Replans { get; private set; }
    public int WrongTurns { get; private set; }
    public float OffRouteM { get; private set; }
    public float AlongM { get; private set; }
    public float RemainingM => Route == null ? 0f : Mathf.Max(0f, Route.Length - AlongM);
    public string LastReason { get; private set; } = "";
    /// <summary>Raised whenever the route changes (a new plan, cleared).</summary>
    public event Action Changed;

    float _offSince = -1f, _planned = -999f;

    public void SetDestination(Vector2 to, Vector2 from, KesarRouteGraph.Mode mode, float now)
    {
        HasDestination = true; Destination = to; Replans = 0; WrongTurns = 0; Arrived = false; Plan(from, mode, now, "new destination");
    }

    public void Clear() { HasDestination = false; Route = null; Arrived = false; OffRouteM = 0f; AlongM = 0f; Changed?.Invoke(); }

    /// <summary>Call often (a few times a second) with where the player is. True when the route was planned again.</summary>
    public bool Update(Vector2 at, KesarRouteGraph.Mode mode, float now)
    {
        if (!HasDestination) return false;
        if (mode != Mode) { Replans++; Plan(at, mode, now, mode == KesarRouteGraph.Mode.Drive ? "now driving" : "now walking"); return true; }
        float arrive = mode == KesarRouteGraph.Mode.Drive ? cfg.arrive_drive_m : cfg.arrive_walk_m;
        if (Vector2.Distance(at, Destination) <= arrive) { if (!Arrived) { Arrived = true; Changed?.Invoke(); } OffRouteM = 0f; return false; }
        Arrived = false;
        if (Route == null) { if (now - _planned >= cfg.min_replan_s) { Replans++; Plan(at, mode, now, "no route yet"); return true; } return false; }
        OffRouteM = Route.Nearest(at, out float along, out _); AlongM = along;
        float limit = mode == KesarRouteGraph.Mode.Drive ? cfg.drive_off_route_m : cfg.walk_off_route_m;
        if (OffRouteM <= limit) { _offSince = -1f; return false; }
        if (_offSince < 0f) _offSince = now;
        if (now - _offSince < cfg.off_route_s || now - _planned < cfg.min_replan_s) return false;
        Replans++; WrongTurns++; Plan(at, mode, now, $"off the route by {OffRouteM:0} m"); return true;
    }

    void Plan(Vector2 from, KesarRouteGraph.Mode mode, float now, string why)
    {
        Mode = mode; _planned = now; _offSince = -1f; LastReason = why;
        var g = graphFor?.Invoke(mode); Route = g?.Find(from, Destination); AlongM = 0f; OffRouteM = Route != null ? Route.Nearest(from, out _, out _) : 0f;
        Changed?.Invoke();
    }
}
