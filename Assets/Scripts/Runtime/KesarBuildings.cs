using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Which version of each Kesar building is drawn. Close by (a few at once, by quality tier) the full one with its doors and
/// rooms; to about 60 m the near version as its own object; beyond that every building in a 64 m square is one joined mesh.
/// The joined mesh holds far versions only and is put together from the types' assets when a tile arrives, so a type can be
/// swapped without touching a scene. A building that comes near leaves the block by a new index list; its vertices stay.
/// Blocks wholly beyond the haze are not drawn. Drawing only: collision and navigation belong to the tiles.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarBuildings : MonoBehaviour
{
    [Tooltip("The one material every building shares (FPSKit/BuildingArray).")] public Material surface;
    [Tooltip("Full versions kept ready after the player has left them.")] public int keepReady = 8;

    sealed class Item { public KesarBuilding b; public Block block; public int[] farIndices; public GameObject full; public bool near = true, fullOn; public float d, lastFull; }
    sealed class Block { public Mesh mesh; public MeshRenderer renderer; public readonly List<Item> items = new List<Item>(); public bool dirty; }
    sealed class Loaded { public KesarTile tile; public readonly List<Item> items = new List<Item>(); public readonly List<Block> blocks = new List<Block>(); }

    readonly Dictionary<string, Loaded> _tiles = new Dictionary<string, Loaded>();
    readonly List<Item> _close = new List<Item>();
    readonly List<int> _indices = new List<int>();
    /// <summary>Doors the player has used, by placement id and part name (WORLD-007: state is the placement's, not the type's).</summary>
    readonly Dictionary<string, bool> _doors = new Dictionary<string, bool>();
    float _next;

    public static KesarBuildings Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    public int FullShown { get; private set; }
    public int NearShown { get; private set; }
    public int BlocksShown { get; private set; }
    public int Buildings { get { int n = 0; foreach (var t in _tiles.Values) n += t.items.Count; return n; } }
    public IEnumerable<KesarTile> Tiles { get { foreach (var t in _tiles.Values) if (t.tile) yield return t.tile; } }

    void Awake() => Instance = this;

    void OnDestroy() { if (Instance == this) Instance = null; foreach (var t in _tiles.Values) Free(t); _tiles.Clear(); }

    static void Free(Loaded t) { foreach (var b in t.blocks) if (b.mesh) Destroy(b.mesh); t.blocks.Clear(); }

    void LateUpdate()
    {
        var cam = Camera.main; if (!cam) return;
        Follow();
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.1f;
        Refresh(cam.transform.position);
    }

    /// <summary>Takes on tiles that have arrived and lets go of tiles that have left.</summary>
    void Follow()
    {
        List<string> gone = null;
        foreach (var kv in _tiles) if (!kv.Value.tile) (gone ??= new List<string>()).Add(kv.Key);
        if (gone != null) foreach (var k in gone) { Free(_tiles[k]); _tiles.Remove(k); }
        var s = WorldStreamer.Instance; if (!s) return;
        foreach (var name in s.LoadedTiles)
        {
            if (_tiles.ContainsKey(name)) continue;
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(name); if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects()) if (root.TryGetComponent<KesarTile>(out var t)) { Take(name, t); return; }   // one a frame
        }
    }

    void Take(string name, KesarTile tile)
    {
        var l = new Loaded { tile = tile }; _tiles[name] = l;
        float cell = WorldSettings.Kesar.far_block_m;
        var cells = new Dictionary<Vector2Int, Block>();
        foreach (var b in tile.buildings)
        {
            if (!b || !b.design) continue;
            var it = new Item { b = b }; l.items.Add(it);
            var p = tile.transform.InverseTransformPoint(b.transform.TransformPoint(new Vector3((b.design.plotMin.x + b.design.plotMax.x) / 2, 0, (b.design.plotMin.y + b.design.plotMax.y) / 2)));
            var c = new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));
            if (!cells.TryGetValue(c, out var block)) { cells[c] = block = new Block(); l.blocks.Add(block); }
            it.block = block; block.items.Add(it);
        }
        foreach (var kv in cells) Join(tile, kv.Value, $"far buildings {kv.Key.x}_{kv.Key.y}");
    }

    static readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), v1 = new List<Vector3>(), n1 = new List<Vector3>();
    static readonly List<Color32> C = new List<Color32>(), c1 = new List<Color32>();
    static readonly List<Vector4> U = new List<Vector4>(), u1 = new List<Vector4>();

    void Join(KesarTile tile, Block block, string name)
    {
        V.Clear(); N.Clear(); C.Clear(); U.Clear();
        foreach (var it in block.items)
        {
            var far = it.b.design.far; if (!far) { it.farIndices = new int[0]; continue; }
            far.GetVertices(v1); far.GetNormals(n1); far.GetColors(c1); far.GetUVs(0, u1);
            var m = tile.transform.worldToLocalMatrix * it.b.transform.localToWorldMatrix; int from = V.Count; var tint = it.b.tint;
            for (int i = 0; i < v1.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(v1[i])); N.Add(m.MultiplyVector(n1[i])); U.Add(u1[i]);
                var c = c1[i]; C.Add(new Color32((byte)(c.r * tint.r), (byte)(c.g * tint.g), (byte)(c.b * tint.b), c.a));
            }
            it.farIndices = far.triangles; for (int i = 0; i < it.farIndices.Length; i++) it.farIndices[i] += from;
        }
        if (V.Count == 0) return;
        var mesh = new Mesh { name = name, indexFormat = V.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
        mesh.MarkDynamic(); mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetColors(C); mesh.SetUVs(0, U); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(tile.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = surface; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        block.mesh = mesh; block.renderer = r; block.dirty = true;
    }

    /// <summary>Chooses every building's version for a viewer at <paramref name="eye"/> (public for the checks and the estimate).</summary>
    public void Refresh(Vector3 eye)
    {
        var k = WorldSettings.Kesar; float radius = BuildingLodDistances.CullCapM > 0 ? BuildingLodDistances.CullCapM : float.MaxValue;
        int want = WorldSettings.FullBuildings(QualityTiers.Current);
        _close.Clear(); NearShown = BlocksShown = 0;
        foreach (var t in _tiles.Values)
            foreach (var it in t.items)
            {
                it.d = it.b.PlotDistance(eye);
                // a building already in full keeps its place until clearly passed, so two neighbours never swap back and forth
                if (it.b.design.full && it.d <= k.full_within_m + (it.fullOn ? 2f : 0f)) _close.Add(it);
            }
        _close.Sort((a, b) => (a.d - (a.fullOn ? 1f : 0f)).CompareTo(b.d - (b.fullOn ? 1f : 0f)));
        bool made = false; int full = 0;
        for (int i = 0; i < _close.Count; i++)
        {
            var it = _close[i]; bool on = i < want;
            if (on && !it.full) { if (made) on = it.fullOn; else { Make(it); made = true; } }   // one new one at a time
            if (on != it.fullOn) Full(it, on);
            if (it.fullOn) { full++; it.lastFull = Time.unscaledTime; }
        }
        FullShown = full;
        int ready = 0; Item oldest = null;
        foreach (var t in _tiles.Values)
        {
            foreach (var it in t.items)
            {
                if (it.fullOn && it.d > k.full_within_m + 2f) Full(it, false);
                bool near = it.d <= k.near_within_m + (it.near ? 4f : 0f);
                if (near != it.near) { it.near = near; it.block.dirty = true; }
                bool draw = it.near && !it.fullOn; if (it.b.Renderer.enabled != draw) it.b.Renderer.enabled = draw;
                if (draw) NearShown++;
                if (it.full && !it.fullOn) { ready++; if (oldest == null || it.lastFull < oldest.lastFull) oldest = it; }
            }
            foreach (var b in t.blocks)
            {
                if (!b.mesh) continue;
                if (b.dirty)
                {
                    b.dirty = false; _indices.Clear();
                    foreach (var it in b.items) if (!it.near) _indices.AddRange(it.farIndices);
                    b.mesh.SetTriangles(_indices, 0, false);
                }
                bool show = b.mesh.GetIndexCount(0) > 0 && b.renderer.bounds.SqrDistance(eye) <= radius * radius * (radius < 1e6f ? 1f : 0f) || (radius >= 1e6f && b.mesh.GetIndexCount(0) > 0);
                if (b.renderer.enabled != show) b.renderer.enabled = show;
                if (show) BlocksShown++;
            }
            if (t.tile) { bool signs = Near(t.tile, eye, k.sign_within_m); foreach (var s in t.tile.signs) if (s && s.enabled != signs) s.enabled = signs; }
        }
        if (ready > keepReady && oldest != null) { Destroy(oldest.full); oldest.full = null; }
    }

    static bool Near(KesarTile t, Vector3 eye, float m) { foreach (var p in t.plots) { var d = t.transform.TransformPoint(p.at) - eye; d.y = 0; if (d.sqrMagnitude < m * m) return true; } return false; }

    void Make(Item it)
    {
        var b = it.b; it.full = Instantiate(b.design.full, b.transform.position, b.transform.rotation, b.transform); it.full.name = b.id + " (full)";
        if (b.tint != Color.white)
            foreach (var r in it.full.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] == surface) ms[i] = b.Renderer.sharedMaterials[0]; r.sharedMaterials = ms; }
        bool shut = b.closed || b.design.closed;
        foreach (var d in it.full.GetComponentsInChildren<InspectionDoor>(true))
        {
            bool street = Street(b.design, d);
            if (shut && street) { d.locked = true; d.lockedLabel = b.design.closed ? "Closed shop" : "Closed"; d.CloseNow(); }
            else if (_doors.TryGetValue(b.id + "/" + d.name, out bool open)) { if (open) d.OpenNow(); else d.CloseNow(); }
            else if (b.design.trades && d.kind == InspectionDoor.Kind.Roll) d.OpenNow();
        }
    }

    /// <summary>Whether a door is on the street front (within 2.5 m of the plot's street edge).</summary>
    public static bool Street(KesarDesign d, InspectionDoor door) => door.kind != InspectionDoor.Kind.Seat && !door.name.Contains("_cab_") && Root(door).InverseTransformPoint(door.transform.position).z > d.plotMax.y - 2.5f;
    static Transform Root(InspectionDoor d) { var t = d.transform; while (t.parent && !t.parent.TryGetComponent<KesarBuilding>(out _)) t = t.parent; return t; }

    static void Full(Item it, bool on) { it.fullOn = on; if (it.full) it.full.SetActive(on); it.b.Renderer.enabled = it.near && !on; if (it.b.leaves) it.b.leaves.enabled = !on; }

    /// <summary>Remembers a door the player has used.</summary>
    public void Remember(InspectionDoor d)
    {
        var b = d.GetComponentInParent<KesarBuilding>(); if (b) _doors[b.id + "/" + d.name] = d.IsOpen;
    }

    /// <summary>The full version of a placement, if it is out now (checks).</summary>
    public GameObject FullOf(string id) { foreach (var t in _tiles.Values) foreach (var it in t.items) if (it.b.id == id) return it.fullOn ? it.full : null; return null; }

    /// <summary>The placement (building or empty plot) nearest to a point, for reports.</summary>
    public bool Nearest(Vector3 at, out string id, out string what, out float metres)
    {
        id = what = ""; metres = float.MaxValue;
        foreach (var t in _tiles.Values)
        {
            if (!t.tile) continue;
            foreach (var it in t.items) { float d = it.b.PlotDistance(at); if (d < metres) { metres = d; id = it.b.id; what = it.b.design.title; } }
            foreach (var p in t.tile.plots) { var v = t.tile.transform.TransformPoint(p.at) - at; v.y = 0; if (v.magnitude < metres) { metres = v.magnitude; id = p.id; what = p.kind + " (empty plot)"; } }
        }
        return id != "";
    }
}
