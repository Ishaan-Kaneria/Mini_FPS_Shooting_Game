using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Who a harmful blow frightens (lane G, M1 reactions). Every deliberate blow that hurt someone frightens the ordinary people
/// within KesarCombat.json fear.radius_m of it, strongest for the victim and fading to fear.edge_strength at the edge. FEAR-003:
/// only ordinary NPCs react with fear; police and players never flee. Fear only says who is frightened, from where and how much
/// (<see cref="Frightened"/>); what a frightened body does (stop, cower, run along the walk graph) is its owner's, lane B's
/// <c>KesarPeople.Struck</c>. Reputation-weighted fear (FEAR-001, 002, 004-006) is milestone "later" and not built here.
/// Contact (NPC-008) never comes through here. Allocates nothing per blow.
/// </summary>
public static class KesarCombatFear
{
    public delegate void FrightenedHandler(KesarHitTarget who, Vector3 from, float strength);

    /// <summary>A civilian was frightened by a blow at <c>from</c>, strength 0..1 (1 the victim).</summary>
    public static event FrightenedHandler Frightened;
    /// <summary>Frights raised since play started (the checks).</summary>
    public static int Count;

    static List<KesarHitTarget> _bodies;
    static List<KesarHitTarget> Bodies => _bodies ??= new List<KesarHitTarget>(64);
    static KesarHits.RaisedHandler _listener;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Frightened = null; Count = 0; _bodies = null; _listener = null; }

    internal static void Register(KesarHitTarget t)
    {
        if (!Bodies.Contains(t)) Bodies.Add(t);
        if (_listener == null) { _listener = OnRaised; KesarHits.Raised += _listener; }
    }

    internal static void Unregister(KesarHitTarget t) { if (_bodies != null) _bodies.Remove(t); }

    /// <summary>Only ordinary people are frightened (FEAR-003).</summary>
    public static bool CanBeFrightened(KesarHitTarget t) => t != null && t.role == KesarBodyRole.Civilian && (t.Health == null || !t.Health.IsDead);

    static void OnRaised(in KesarHitEvent e, in KesarHitResult r)
    {
        if (!r.harmful) return;
        var f = KesarCombatRules.Current.fear;
        Vector3 at = e.point, from = e.instigator != null ? e.instigator.transform.position : at;
        float r2 = f.radius_m * f.radius_m;
        for (int i = Bodies.Count - 1; i >= 0; i--)
        {
            var b = Bodies[i];
            if (b == null) { Bodies.RemoveAt(i); continue; }
            if (!CanBeFrightened(b)) continue;
            float d2 = (b.transform.position - at).sqrMagnitude;
            bool victim = b == e.target;
            if (!victim && d2 > r2) continue;
            float strength = victim ? f.victim_strength : Mathf.Lerp(1f, f.edge_strength, Mathf.Sqrt(d2) / Mathf.Max(0.01f, f.radius_m));
            Count++;
            Frightened?.Invoke(b, from, strength);
        }
    }
}
