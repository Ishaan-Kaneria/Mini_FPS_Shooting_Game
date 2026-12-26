using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A car's body dented where it is hit hard (his note 2026-11-09, crashes "same as in GTA"): the panels round the point of impact are
/// pushed in, deepest at the point and fading out over a radius that grows with the blow. The first dent gives the car its own copy of
/// its body mesh (the shared one is every car of that kind); the far levels of detail are left as they are. Costs nothing until hit.
/// </summary>
[DisallowMultipleComponent]
public class CarDents : MonoBehaviour
{
    [Tooltip("Speed of impact, metres a second, under which nothing dents.")]
    [Min(0f)] public float from = 4f;
    [Tooltip("Deepest a dent goes, metres.")]
    [Min(0f)] public float maxDepth = 0.16f;
    [Tooltip("Furthest any point of the body may ever be pushed from where it was made, metres, however many crashes add up.")]
    [Min(0f)] public float maxTotal = 0.25f;

    readonly Dictionary<MeshFilter, Vector3[]> _own = new Dictionary<MeshFilter, Vector3[]>();
    readonly Dictionary<MeshFilter, Vector3[]> _orig = new Dictionary<MeshFilter, Vector3[]>();
    MeshFilter[] _bodies;

    void OnCollisionEnter(Collision c)
    {
        if (TryGetComponent<VehicleDamage>(out _)) return;     // the damage authority dents this car (2026-12-26): one reading of each collision
        float hard = c.relativeVelocity.magnitude;
        if (hard < from || c.contactCount == 0) return;
        Dent(c.GetContact(0).point, c.relativeVelocity, hard);
    }

    /// <summary>Pushes the body in at <paramref name="point"/>, along the blow, as deep as <paramref name="speed"/> makes it.</summary>
    public void Dent(Vector3 point, Vector3 blow, float speed)
    {
        _bodies ??= Bodies();
        float depth = Mathf.Clamp((speed - from) * 0.012f + 0.02f, 0.02f, maxDepth);
        float radius = Mathf.Clamp(0.25f + speed * 0.025f, 0.25f, 0.7f);
        // Into the car: from the point towards its middle, leaning along the blow.
        Vector3 into = ((transform.position + Vector3.up * 0.7f - point).normalized + blow.normalized * 0.5f).normalized;
        if (!IsFinite(point) || !IsFinite(into)) return;
        LastPoint = point; Dents++;
        // The blow lands on the collision box, which stands off the visible panels; a panel with few vertices (the Saloon's sides) had
        // none near the point, so a 30 km/h side crash moved it 3 mm (2026-12-25, KS-CRASH-side). The dent is measured from the nearest
        // point of the visible body instead, at most NearCap away; the 25 cm cap and the passenger cell rule are unchanged.
        float near = NearestBody(point, radius + NearCap);
        foreach (var mf in _bodies)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            var r = mf.GetComponent<Renderer>();
            if (r == null || !r.bounds.Intersects(new Bounds(point, Vector3.one * (radius + near) * 2f))) continue;
            if (!_own.TryGetValue(mf, out var verts))
            {
                if (!mf.sharedMesh.isReadable) continue;
                var whole = mf.sharedMesh;
                var copy = Instantiate(whole);      // this car's own copy: the shared mesh of every other car of its kind is never touched
                copy.name = whole.name + " (dented)";
                mf.sharedMesh = copy;
                // A collider that drew the same mesh follows it. (This compared the collider's mesh with the copy, which it never is.)
                if (mf.TryGetComponent<MeshCollider>(out var mc) && mc.sharedMesh == whole) mc.sharedMesh = copy;
                verts = copy.vertices;
                _own[mf] = verts; _orig[mf] = (Vector3[])verts.Clone();
            }
            var t = mf.transform;
            if (Push(verts, _orig[mf], t.localToWorldMatrix, t.worldToLocalMatrix, point, into, radius, depth, maxTotal, near) == 0) continue;
            var mesh = mf.sharedMesh;
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (mf.TryGetComponent<MeshCollider>(out var col) && col.sharedMesh == mesh) { col.sharedMesh = null; col.sharedMesh = mesh; }   // the collider re-reads the dent
        }
    }

    /// <summary>
    /// The dent itself, all in world space (Ishaan's play-test 2026-12-25: a crash threw the body and interior metres off the chassis).
    /// The right-hand-drive mirror gives the model a negative x scale, and the old code divided the dent's radius and depth by
    /// Max(0.01, lossyScale.x) = 0.01: a 0.7 m dent became 70 m wide and 16 m deep. Here each vertex is taken to the world, measured and
    /// pushed there in metres, held within <paramref name="maxTotal"/> of where it was made, and brought back through the inverse matrix,
    /// so mirroring, rotation and uneven scale all come out right. Returns how many vertices moved. Pure: a Level 1 test calls it.
    /// </summary>
    /// <summary>Furthest the visible body may lie from the point of a blow and still take its full depth, metres.</summary>
    public const float NearCap = 0.5f;

    /// <summary>The distance from a point to the nearest vertex of the body meshes within reach (capped at <see cref="NearCap"/>).</summary>
    float NearestBody(Vector3 point, float reach)
    {
        float best = NearCap * NearCap;
        foreach (var mf in _bodies)
        {
            if (mf == null || mf.sharedMesh == null) continue; var r = mf.GetComponent<Renderer>();
            if (r == null || !r.bounds.Intersects(new Bounds(point, Vector3.one * reach * 2f)) || !mf.sharedMesh.isReadable) continue;
            var v = _own.TryGetValue(mf, out var mine) ? mine : mf.sharedMesh.vertices; var m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) { float d2 = (m.MultiplyPoint3x4(v[i]) - point).sqrMagnitude; if (d2 < best) best = d2; }
        }
        return NearestOf(best);
    }
    public static float NearestOf(float bestSqr) => Mathf.Min(NearCap, Mathf.Sqrt(Mathf.Max(0f, bestSqr)));

    public static int Push(Vector3[] verts, Vector3[] orig, Matrix4x4 localToWorld, Matrix4x4 worldToLocal, Vector3 point, Vector3 into,
                           float radius, float depth, float maxTotal, float near = 0f)
    {
        if (verts == null || orig == null || verts.Length != orig.Length || radius <= 0f || depth <= 0f) return 0;
        int moved = 0; float r2 = radius * radius;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 w = localToWorld.MultiplyPoint3x4(verts[i]);
            float d2 = (w - point).sqrMagnitude; float dd = Mathf.Max(0f, Mathf.Sqrt(d2) - Mathf.Max(0f, near));
            if (dd >= radius) continue;
            float k = 1f - dd / radius;
            Vector3 w0 = localToWorld.MultiplyPoint3x4(orig[i]);
            Vector3 off = w + into * (depth * k * k) - w0;
            if (off.sqrMagnitude > maxTotal * maxTotal) off = off.normalized * maxTotal;   // the body never goes further than this, crash after crash
            Vector3 v = worldToLocal.MultiplyPoint3x4(w0 + off);
            if (!IsFinite(v)) continue;
            verts[i] = v; moved++;
        }
        return moved;
    }

    /// <summary>For the crash checks: the most any dented vertex now sits from where it was made, metres, in the world; false when any
    /// vertex is not a finite number. <paramref name="meshes"/>: how many of this car's meshes have their own dented copy.</summary>
    public float MostDisplaced(out bool finite, out int meshes)
    {
        float most = 0f; finite = true; meshes = 0;
        foreach (var kv in _own)
        {
            if (kv.Key == null) continue; meshes++; var m = kv.Key.transform.localToWorldMatrix; var o = _orig[kv.Key]; var v = kv.Value;
            for (int i = 0; i < v.Length; i++) { if (!IsFinite(v[i])) { finite = false; continue; } most = Mathf.Max(most, (m.MultiplyPoint3x4(v[i]) - m.MultiplyPoint3x4(o[i])).magnitude); }
        }
        return most;
    }

    /// <summary>For the crash checks: the most any dented vertex moved (world metres) among those whose original place lies between
    /// <paramref name="from"/> and <paramref name="to"/> metres of a world point: near the blow, or far from it on the other panels.</summary>
    /// <summary>The most any vertex has moved among those at least <paramref name="from"/> metres from every one of the points (world).</summary>
    public float MostDisplacedAway(IList<Vector3> points, float from)
    {
        float most = 0f, f2 = from * from;
        foreach (var kv in _own)
        {
            if (kv.Key == null) continue; var m = kv.Key.transform.localToWorldMatrix; var o = _orig[kv.Key]; var v = kv.Value;
            for (int i = 0; i < v.Length; i++)
            {
                var w0 = m.MultiplyPoint3x4(o[i]); bool away = true;
                for (int k = 0; k < points.Count && away; k++) if ((w0 - points[k]).sqrMagnitude < f2) away = false;
                if (away) most = Mathf.Max(most, (m.MultiplyPoint3x4(v[i]) - w0).magnitude);
            }
        }
        return most;
    }

    public float MostDisplacedAround(Vector3 point, float from, float to)
    {
        float most = 0f, f2 = from * from, t2 = to * to;
        foreach (var kv in _own)
        {
            if (kv.Key == null) continue; var m = kv.Key.transform.localToWorldMatrix; var o = _orig[kv.Key]; var v = kv.Value;
            for (int i = 0; i < v.Length; i++) { var w0 = m.MultiplyPoint3x4(o[i]); float d2 = (w0 - point).sqrMagnitude; if (d2 < f2 || d2 > t2) continue; most = Mathf.Max(most, (m.MultiplyPoint3x4(v[i]) - w0).magnitude); }
        }
        return most;
    }
    /// <summary>The last dent's point (world, at the time of the blow) and how many dents this car has taken.</summary>
    [System.NonSerialized] public Vector3 LastPoint; [System.NonSerialized] public int Dents;

    /// <summary>The names of this car's meshes that carry a dent (the crash checks: the passenger cell must never be among them).</summary>
    /// <summary>Every dent taken out: the panels back as they were made (a repair, and the checks between crashes). Keeps this car's own mesh copies.</summary>
    public void Restore()
    {
        foreach (var kv in _own)
        {
            if (kv.Key == null || kv.Key.sharedMesh == null || !_orig.TryGetValue(kv.Key, out var o)) continue;
            System.Array.Copy(o, kv.Value, o.Length); kv.Key.sharedMesh.vertices = kv.Value; kv.Key.sharedMesh.RecalculateNormals(); kv.Key.sharedMesh.RecalculateBounds();
            if (kv.Key.TryGetComponent<MeshCollider>(out var mc) && mc.sharedMesh == kv.Key.sharedMesh) { mc.sharedMesh = null; mc.sharedMesh = kv.Key.sharedMesh; }
        }
    }

    public IEnumerable<string> DentedNames() { foreach (var mf in _own.Keys) if (mf != null) yield return mf.name; }

    static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

    /// <summary>The dented copies go with the car: each crashed car that was put away left its meshes behind until the level ended.</summary>
    void OnDestroy()
    {
        foreach (var mf in _own.Keys) if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
        _own.Clear(); _orig.Clear();
    }

    /// <summary>The body's meshes: every readable mesh of the car but its wheels and the first level of detail only.</summary>
    MeshFilter[] Bodies()
    {
        var list = new List<MeshFilter>();
        var lodGroup = GetComponentInChildren<LODGroup>();
        var far = new HashSet<Renderer>();
        if (lodGroup != null)
        {
            var lods = lodGroup.GetLODs();
            for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) far.Add(r);
        }
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            string n = mf.name.ToLowerInvariant();
            if (n.Contains("wheel") || n.Contains("tyre") || n.Contains("tire")) continue;
            // the passenger cell stays as it is: the interior, seats and wheel are inside the body and are never pushed (they were thrown
            // with the body in the play-test); glass breaks rather than dents
            if (n.Contains("interior") || n.Contains("seat") || n.Contains("steer") || n.Contains("dash") || n.Contains("glass")) continue;
            var r = mf.GetComponent<Renderer>();
            // Not the person at the wheel (the car itself may carry a Health of its own: it is still its body).
            if (r == null || far.Contains(r) || r.GetComponentInParent<VehicleDriver>() != null) continue;
            list.Add(mf);
        }
        return list.ToArray();
    }
}
