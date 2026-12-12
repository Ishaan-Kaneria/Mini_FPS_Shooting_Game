using UnityEngine;

/// <summary>
/// Decides, every frame, whether the player can use one <see cref="ShopTarget"/> right now. All of these must hold, or
/// there is no target, no prompt and no action, from the same frame:
/// - standing still: horizontal speed under <see cref="stillSpeed"/> for <see cref="stillSeconds"/> (walking or running
///   down an aisle shows nothing);
/// - facing it: the view ray meets the target's own collider within <see cref="reach"/> metres;
/// - a clear path: nothing solid lies between the eye and the target, along the view ray and along the line to the
///   target's centre (walls, a shutter and the next room's wall all block; the shelf's own collision box, which wraps
///   the goods it holds, is allowed within <see cref="shelfTolerance"/>);
/// - the customer side: the player's feet are inside the target's access box.
/// Pressing Interact (the player's own binding, through <see cref="GameInput"/>) acts only on a target that passed this
/// frame. Holds no static state.
/// </summary>
[DefaultExecutionOrder(-50)]
public class ReachInteractor : MonoBehaviour
{
    [Header("Reach")]
    [Tooltip("Metres from the eye.")]
    public float reach = 1.7f;
    [Tooltip("A solid surface this much in front of the target does not block it (the shelf box around its goods), metres.")]
    public float shelfTolerance = 0.06f;

    [Tooltip("Radius of the forgiving aim when the centre ray misses every product, metres.")]
    public float aimRadius = 0.035f;

    [Header("Standing still")]
    [Tooltip("Below this horizontal speed the player counts as stopped, metres a second.")]
    public float stillSpeed = 0.25f;
    [Tooltip("Seconds stopped before a prompt shows.")]
    public float stillSeconds = 0.15f;

    [Tooltip("The camera (eye).")]
    public Transform eye;

    public ShopTarget Target { get; private set; }
    /// <summary>Why there is no target, for the tests and the debug panel.</summary>
    public string Reason { get; private set; } = "";
    public bool Suspended;

    Vector3 _lastPos;
    float _stillFor;
    bool _first = true;
    readonly RaycastHit[] _hits = new RaycastHit[32];

    void Update() => Evaluate(Time.deltaTime);

    /// <summary>Runs the checks for this frame. Public so the tests drive exactly what a frame does.</summary>
    public void Evaluate(float dt)
    {
        Vector3 p = transform.position;
        if (_first) { _lastPos = p; _first = false; }
        Vector3 d = p - _lastPos; d.y = 0f;
        float speed = dt > 0f ? d.magnitude / dt : 0f;
        _lastPos = p;
        _stillFor = speed < stillSpeed ? _stillFor + dt : 0f;

        Target = null;
        if (Suspended) { Reason = "busy"; return; }
        if (_stillFor < stillSeconds) { Reason = "moving"; return; }
        if (!eye) { Reason = "no eye"; return; }

        var ray = new Ray(eye.position, eye.forward);
        if (!NearestTarget(ray, reach, out var t, out float tDist) && !NearestTargetFat(ray, reach, out t, out tDist)) { Reason = "nothing in reach"; return; }
        if (Blocked(ray.origin, ray.direction, tDist, t)) { Reason = "blocked"; return; }
        Vector3 c = t.Col.ClosestPoint(eye.position);           // the face the player sees, not the middle of the pack
        Vector3 toC = c - eye.position;
        if (Blocked(eye.position, toC.normalized, toC.magnitude, t)) { Reason = "blocked"; return; }
        if (!Inside(t.access, p)) { Reason = "not from here"; return; }
        Target = t;
        Reason = "";
    }

    static bool Inside(Bounds b, Vector3 p) => p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z && p.y >= b.min.y && p.y <= b.max.y;

    bool NearestTarget(Ray ray, float max, out ShopTarget best, out float bestDist)
    {
        best = null; bestDist = float.MaxValue;
        int n = Physics.RaycastNonAlloc(ray, _hits, max, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (!h.collider.isTrigger) continue;
            var t = h.collider.GetComponent<ShopTarget>();
            if (t && h.distance < bestDist) { best = t; bestDist = h.distance; }
        }
        return best;
    }

    /// <summary>A forgiving second look: a thin sphere along the ray, for a small pack just off the centre dot. The same
    /// clear-path and customer-side checks follow, so it never reaches through anything.</summary>
    bool NearestTargetFat(Ray ray, float max, out ShopTarget best, out float bestDist)
    {
        best = null; bestDist = float.MaxValue;
        int n = Physics.SphereCastNonAlloc(ray, aimRadius, _hits, max, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (!h.collider.isTrigger || h.distance <= 0f) continue;
            var t = h.collider.GetComponent<ShopTarget>();
            if (t && h.distance < bestDist) { best = t; bestDist = h.distance; }
        }
        return best;
    }

    /// <summary>Anything solid (not the player, not a trigger) before the target, beyond the shelf tolerance.</summary>
    bool Blocked(Vector3 from, Vector3 dir, float dist, ShopTarget t)
    {
        int n = Physics.RaycastNonAlloc(from, dir, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (t && t.hinge && h.collider.transform.IsChildOf(t.hinge)) continue;   // a door's own leaf never hides its own handle side
            if (h.distance < dist - shelfTolerance) return true;
        }
        return false;
    }

    public void ResetStillness() { _stillFor = 0f; _first = true; }
}
