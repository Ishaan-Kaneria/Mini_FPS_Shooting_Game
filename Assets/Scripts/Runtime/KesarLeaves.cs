using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A building's doors, shutters, cupboards and drawers drawn as one joined mesh while they stand as the building left them, and each
/// by itself from the moment it moves. The doors, their ids and colliders are untouched. A joined mesh is copied only when
/// something first moves, so untouched copies of a building share one.
/// </summary>
[DefaultExecutionOrder(500)]
public sealed class KesarLeaves : MonoBehaviour
{
    [Serializable] public class Leaf
    {
        public InspectionDoor door; public MeshRenderer own;
        [Tooltip("The leaf this one hangs on (a seat under a lid), or -1.")] public int on = -1;
        [Tooltip("How it stands in the joined mesh.")] public bool restsOpen;
        public int pack; [Tooltip("Its stretch of each of the pack's index lists.")] public int[] start, count;
    }
    public List<Leaf> leaves = new List<Leaf>();
    public MeshFilter[] packs = new MeshFilter[0];

    bool[] _rest; Mesh[] _live; int[][][] _all; bool[] _dirty; readonly List<int> _list = new List<int>();

    /// <summary>How many leaves the joined meshes draw now.</summary>
    public int AtRest { get { int n = 0; if (_rest != null) foreach (var r in _rest) if (r) n++; return n; } }

    void Awake()
    {
        _rest = new bool[leaves.Count]; _live = new Mesh[packs.Length]; _all = new int[packs.Length][][]; _dirty = new bool[packs.Length];
        for (int i = 0; i < _rest.Length; i++) { _rest[i] = true; leaves[i].own.forceRenderingOff = true; }
    }

    void OnDestroy() { if (_live != null) foreach (var m in _live) if (m) Destroy(m); }

    bool Still(int i) { var l = leaves[i]; return !l.door.enabled && l.door.IsOpen == l.restsOpen && (l.on < 0 || Still(l.on)); }

    void LateUpdate()
    {
        bool any = false;
        for (int i = 0; i < _rest.Length; i++)
        {
            bool r = Still(i); if (r == _rest[i]) continue;
            _rest[i] = r; leaves[i].own.forceRenderingOff = r; _dirty[leaves[i].pack] = any = true;
        }
        if (any) for (int k = 0; k < packs.Length; k++) if (_dirty[k]) { _dirty[k] = false; Rebuild(k); }
    }

    void Rebuild(int k)
    {
        if (!_live[k])
        {
            var from = packs[k].sharedMesh; var m = Instantiate(from); m.name = from.name + " (live)"; m.MarkDynamic(); _all[k] = new int[m.subMeshCount][];
            for (int s = 0; s < m.subMeshCount; s++) _all[k][s] = m.GetTriangles(s);
            packs[k].sharedMesh = _live[k] = m;
        }
        for (int s = 0; s < _all[k].Length; s++)
        {
            _list.Clear();
            for (int i = 0; i < leaves.Count; i++) { var l = leaves[i]; if (l.pack != k || !_rest[i]) continue; for (int j = l.start[s], e = j + l.count[s]; j < e; j++) _list.Add(_all[k][s][j]); }
            _live[k].SetTriangles(_list, s, false);
        }
    }
}
