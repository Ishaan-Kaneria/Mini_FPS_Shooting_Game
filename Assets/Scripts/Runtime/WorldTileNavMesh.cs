using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One streaming tile's navigation (G4): the tile's baked NavMeshData is added while the tile is loaded and removed when it
/// is unloaded, so a tile streams its navmesh with its geometry. Tiles are baked separately (256 m each, WORLD_ARCHITECTURE.md
/// "Streaming"); the seam links this tile owns (its east and north edges) join it to its neighbours and are added only while
/// both sides could be present: a link whose far side is not loaded simply leads nowhere until it is.
/// </summary>
public sealed class WorldTileNavMesh : MonoBehaviour
{
    [Header("Tile navigation")]
    [Tooltip("This tile's baked navmesh.")]
    public NavMeshData data;
    [Tooltip("The agent type the navmesh was baked for.")]
    public int agentTypeID;
    [Tooltip("Seam links this tile owns (east and north edges), in world space: start, end, width.")]
    public List<Link> links = new List<Link>();

    [System.Serializable] public struct Link { public Vector3 a, b; public float width; }

    NavMeshDataInstance _inst;
    readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();

    /// <summary>Tiles whose navmesh is loaded now (tests and streaming diagnostics).</summary>
    public static int Loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Loaded = 0;

    void OnEnable() => Add();
    void OnDisable() => Remove();

    public void Add()
    {
        if (data == null || _inst.valid) return;
        _inst = NavMesh.AddNavMeshData(data);
        foreach (var l in links)
        {
            var d = new NavMeshLinkData { startPosition = l.a, endPosition = l.b, width = l.width, bidirectional = true, costModifier = -1, area = 0, agentTypeID = agentTypeID };
            var li = NavMesh.AddLink(d);
            if (NavMesh.IsLinkValid(li)) _links.Add(li);
        }
        Loaded++;
    }

    public void Remove()
    {
        foreach (var li in _links) NavMesh.RemoveLink(li);
        _links.Clear();
        if (_inst.valid) { NavMesh.RemoveNavMeshData(_inst); Loaded--; }
        _inst = default;
    }
}
