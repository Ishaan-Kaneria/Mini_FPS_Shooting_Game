using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws a building's doors, goods and other movable things as a few joined meshes while they stand at their own place,
/// and hands each one back to its own renderer the moment it is moved, opened or carried (Building 1 packing, 2026-12-16).
/// The things themselves, their colliders, ids and saved state are untouched: a thing counts as at rest while its renderer
/// is enabled and it stands where the building put it, so the shop, the hands and the doors need to know nothing of this.
/// The joined mesh is copied only when something first changes, so untouched copies of a building share one.
/// Built by PatelShopPack; holds no static state.
/// </summary>
[DefaultExecutionOrder(500)]                                        // after the hands, the doors and the shop have moved things
public class PackedParts : MonoBehaviour
{
    [System.Serializable] public class Part
    {
        public MeshRenderer own;
        public int pack;
        [Tooltip("Where it stands at rest, in this building's space.")]
        public Vector3 position; public Quaternion rotation; public Vector3 scale;
        [Tooltip("Its stretch of each of the pack's index lists: start and count, list by list.")]
        public int[] start, count;
    }

    public List<Part> parts = new List<Part>();
    public MeshFilter[] packs = new MeshFilter[0];
    [Tooltip("On a street of many buildings: with the eye farther than this from the box below (world space), nothing here can move and nothing is checked. 0 checks always.")]
    public float idleBeyond;
    public Bounds idleBox;
    Transform _eye;

    class Live { public Mesh mesh; public int[][] all; public bool dirty; }
    bool _started; Live[] _live; bool[] _rest; Transform[] _at; bool[] _on;

    public int Count => parts.Count;
    /// <summary>How many things the joined meshes draw now.</summary>
    public int AtRest { get { int n = 0; if (_rest != null) foreach (var r in _rest) if (r) n++; return n; } }

    void Start()
    {
        int n = parts.Count; _rest = new bool[n]; _at = new Transform[n]; _on = new bool[n]; _live = new Live[packs.Length];
        for (int i = 0; i < n; i++) { _at[i] = parts[i].own.transform; _rest[i] = true; _on[i] = true; parts[i].own.forceRenderingOff = true; _at[i].hasChanged = true; }
        LateUpdate();
    }

    void OnDisable()
    {
        if (_rest == null) return;
        for (int i = 0; i < parts.Count; i++) if (parts[i].own) parts[i].own.forceRenderingOff = false;
        foreach (var p in packs) if (p) p.gameObject.SetActive(false);
    }

    void OnDestroy() { if (_live != null) foreach (var l in _live) if (l != null) Destroy(l.mesh); }

    bool Home(Part p, Transform t)
    {
        var m = transform.worldToLocalMatrix * t.localToWorldMatrix;
        return (m.GetPosition() - p.position).sqrMagnitude < 1e-6f && Quaternion.Angle(m.rotation, p.rotation) < 0.25f && (m.lossyScale - p.scale).sqrMagnitude < 1e-4f * p.scale.sqrMagnitude;
    }

    void LateUpdate()
    {
        if (idleBeyond > 0f && _started)
        {
            if (!_eye) { var c = Camera.main; if (c) _eye = c.transform; }
            if (_eye && idleBox.SqrDistance(_eye.position) > idleBeyond * idleBeyond) return;
        }
        _started = true; bool any = false;
        for (int i = 0; i < _at.Length; i++)
        {
            var t = _at[i]; if (!t) { if (_rest[i]) { _rest[i] = false; any = Dirty(parts[i].pack); } continue; }
            bool on = parts[i].own.enabled, moved = t.hasChanged;
            if (!moved && on == _on[i]) continue;
            _on[i] = on; if (moved) t.hasChanged = false;
            bool rest = on && Home(parts[i], t);
            if (rest == _rest[i]) continue;
            _rest[i] = rest; parts[i].own.forceRenderingOff = rest; any = Dirty(parts[i].pack);
        }
        if (any) for (int k = 0; k < _live.Length; k++) if (_live[k] != null && _live[k].dirty) Rebuild(k);
    }

    bool Dirty(int k)
    {
        if (_live[k] == null)
        {
            var m = Instantiate(packs[k].sharedMesh); m.name = packs[k].sharedMesh.name + " (live)"; m.MarkDynamic();
            var all = new int[m.subMeshCount][]; for (int s = 0; s < all.Length; s++) all[s] = m.GetTriangles(s);
            packs[k].sharedMesh = m; _live[k] = new Live { mesh = m, all = all };
        }
        return _live[k].dirty = true;
    }

    readonly List<int> _list = new List<int>();
    void Rebuild(int k)
    {
        var l = _live[k]; l.dirty = false;
        for (int s = 0; s < l.all.Length; s++)
        {
            _list.Clear();
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i]; if (p.pack != k || !_rest[i]) continue;
                for (int j = p.start[s], e = p.start[s] + p.count[s]; j < e; j++) _list.Add(l.all[s][j]);
            }
            l.mesh.SetTriangles(_list, s, false);                         // the bounds stay the whole pack's
        }
    }

    /// <summary>For tests: things drawn twice or not at all although they should show; empty when all is well.</summary>
    public string Faults()
    {
        var bad = new List<string>(); var sum = new int[packs.Length]; 
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i]; if (!p.own) continue;
            bool want = p.own.enabled, home = Home(p, p.own.transform);
            if (want && home != _rest[i] || !want && _rest[i] || p.own.forceRenderingOff != _rest[i]) bad.Add(p.own.name);
            if (_rest[i]) foreach (int c in p.count) sum[p.pack] += c;
        }
        for (int k = 0; k < packs.Length; k++) { long n = 0; var m = packs[k].sharedMesh; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s); if (n != sum[k]) bad.Add($"{packs[k].name} draws {n / 3} triangles, not {sum[k] / 3}"); }
        return string.Join(", ", bad);
    }
}
