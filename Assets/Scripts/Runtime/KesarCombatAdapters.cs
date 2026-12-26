using UnityEngine;

/// <summary>
/// One-line ways into <see cref="KesarHits"/> for each source (lane G): a melee blow cast from the eye (for a caller that does not
/// use the desert <see cref="MeleeStrike"/>, which already reaches a body through <see cref="KesarHitTarget.OnWorldHit"/>), a
/// vehicle meeting a person (lane F, lane A's car), a thrown object (lane E1) and a hard landing. Ordinary contact (NPC-008) is lane B's, not here.
/// None decides damage: <see cref="KesarCombatRules.Decide"/> does. Gun rounds need no adapter: the desert Weapon's damage comes
/// back through the target's Health. Allocates nothing.
/// </summary>
public static class KesarCombatAdapters
{
    static readonly RaycastHit[] _hits = new RaycastHit[8];

    /// <summary>
    /// A punch, kick or melee-weapon blow from <paramref name="eye"/> along <paramref name="forward"/>: the nearest thing within
    /// KesarCombat.json damage.melee_reach_m (a thin sphere cast, the attacker's own colliders skipped) is struck. A body gets the
    /// blow; anything else gets the world's (doors, glass, props). Returns what it came to (reachedBody / reachedWorld false: a miss).
    /// </summary>
    public static KesarHitResult Melee(GameObject attacker, Vector3 eye, Vector3 forward, KesarHitKind kind, int mask = Physics.DefaultRaycastLayers)
    {
        var d = KesarCombatRules.Current.damage;
        int n = Physics.SphereCastNonAlloc(eye, d.melee_radius_m, forward.normalized, _hits, d.melee_reach_m, mask, QueryTriggerInteraction.Ignore);
        int best = -1; float bestD = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i].collider;
            if (c == null || attacker != null && c.transform.IsChildOf(attacker.transform)) continue;
            float dist = _hits[i].distance <= 0f ? 0f : _hits[i].distance;
            if (dist < bestD) { bestD = dist; best = i; }
        }
        if (best < 0) return default;
        var h = _hits[best];
        var e = new KesarHitEvent { kind = kind, instigator = attacker, collider = h.collider, point = h.distance <= 0f ? h.collider.ClosestPoint(eye) : h.point, direction = forward };
        return KesarHits.Raise(ref e);
    }

    /// <summary>A vehicle met a person at <paramref name="closingSpeed"/> m/s (NPC-009: below the data's speed it is contact).</summary>
    public static KesarHitResult Vehicle(Collider person, GameObject vehicleOrDriver, Vector3 point, Vector3 travel, float closingSpeed)
    {
        var e = new KesarHitEvent { kind = KesarHitKind.Vehicle, instigator = vehicleOrDriver, collider = person, point = point, direction = travel, speed = closingSpeed };
        return KesarHits.Raise(ref e);
    }

    /// <summary>A thrown or falling object struck a person (NPC-009: damage only above the data's force threshold).</summary>
    public static KesarHitResult Thrown(Collider person, GameObject thrower, Vector3 point, Vector3 travel, float massKg, float relativeSpeed)
    {
        var e = new KesarHitEvent { kind = KesarHitKind.Thrown, instigator = thrower, collider = person, point = point, direction = travel, mass = massKg, speed = relativeSpeed };
        return KesarHits.Raise(ref e);
    }

    /// <summary>A body landed at <paramref name="speed"/> m/s downwards (thrown by a car, off a ledge).</summary>
    public static KesarHitResult Landed(KesarHitTarget person, float speed)
    {
        var e = new KesarHitEvent { kind = KesarHitKind.Fall, target = person, point = person.transform.position, direction = Vector3.down, speed = speed };
        return KesarHits.Raise(ref e);
    }
}
