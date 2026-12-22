using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Which version of each Kesar building is drawn. Close by (a few at once, by quality tier) the full one with its doors and
/// rooms; then the near version as its own object; far off every building in a 64 m square is one joined mesh. A finished
/// building (the trial of 2026-12-16) has two more: its whole outside before the near version, a simple one after it; and on
/// Medium and High a change fades over half a second instead of jumping.
/// The joined mesh holds far versions only and is put together from the types' assets when a tile arrives, so a type can be
/// swapped without touching a scene. A building that comes near leaves the block by a new index list; its vertices stay.
/// Blocks wholly beyond the haze are not drawn. Drawing only: collision and navigation belong to the tiles.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarBuildings : MonoBehaviour
{
    [Tooltip("The one material every building shares (FPSKit/BuildingArray).")] public Material surface;
    [Tooltip("Full versions kept ready after the player has left them.")] public int keepReady = 8;

    const int VFull = 0, VStreet = 1, VNear = 2, VBeyond = 3, VJoined = 4;
    /// <summary>How far each version reaches on this quality tier, metres from the plot.</summary>
    struct Reach { public int count; public float full, street, near, beyond, fade; public bool nearShadow; }

    sealed class Item
    {
        public KesarBuilding b; public Block block; public int[] farIndices; public GameObject full; public MeshRenderer[] fullParts; public Material[][] fullMaterials;
        public int level = VNear, was = -1; public bool inBlock, seen; public float d, lastFull, fadeFrom, fadeFor; public MeshRenderer ghost, shade;
    }
    sealed class Block { public Mesh mesh; public MeshRenderer renderer; public readonly List<Item> items = new List<Item>(); public bool dirty; }
    sealed class Loaded { public KesarTile tile; public readonly List<Item> items = new List<Item>(); public readonly List<Block> blocks = new List<Block>(); }

    readonly Dictionary<string, Loaded> _tiles = new Dictionary<string, Loaded>();
    readonly List<Item> _close = new List<Item>(), _changing = new List<Item>();
    readonly Stack<MeshRenderer> _spare = new Stack<MeshRenderer>();
    readonly List<int> _indices = new List<int>();
    /// <summary>Doors the player has used, by placement id and part name (WORLD-007: state is the placement's, not the type's).</summary>
    readonly Dictionary<string, KesarSave.DoorState> _doors = new Dictionary<string, KesarSave.DoorState>();
    /// <summary>Goes up with every change to the used doors (the save copies them only then).</summary>
    public int DoorsChanged { get; private set; }
    float _next;

    public static KesarBuildings Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; Trying = null; ShadowTrial = 0; }

    public int FullShown { get; private set; }
    public int NearShown { get; private set; }
    public int StreetShown { get; private set; }
    public int BeyondShown { get; private set; }
    /// <summary>For the comparison pictures: the only placement drawn (null = all), and the version it is drawn in (-1 = by distance).</summary>
    public string Only { get; set; }
    public int OnlyAs { get; set; } = -1;
    /// <summary>For a picture of a change: how far every fade is held (-1 = it runs).</summary>
    public float HoldFade { get; set; } = -1f;
    /// <summary>For measuring: full buildings at once, then the street, near and beyond distances, in place of the settings (null = the settings).</summary>
    public static float[] Trying { get; set; }
    /// <summary>In play the tier's kesar_new.full_shadow_near decides whether a building in full detail casts its near version's shadow, as a street
    /// version does (Ishaan 2026-12-18: on for Medium and High). The tour overrides it to measure or compare: 1 near (-kesarFullShadowNear),
    /// -1 its own whole outside (-kesarFullShadowOwn), 0 the setting.</summary>
    public static int ShadowTrial { get; set; }
    public bool Changing => _changing.Count > 0;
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
        for (int i = _changing.Count - 1; i >= 0; i--) { var it = _changing[i]; if (!it.b) { Drop(it); _changing.RemoveAt(i); continue; } float t = HoldFade >= 0f ? HoldFade : (Time.unscaledTime - it.fadeFrom) / it.fadeFor; if (t >= 1f) { _changing.RemoveAt(i); Settle(it); } else Fade(it, t); }
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.1f;
        Refresh(cam.transform.position);
    }

    /// <summary>Takes on tiles that have arrived and lets go of tiles that have left.</summary>
    void Follow()
    {
        List<string> gone = null;
        foreach (var kv in _tiles) if (!kv.Value.tile) (gone ??= new List<string>()).Add(kv.Key);
        if (gone != null) foreach (var k in gone) { foreach (var it in _tiles[k].items) { _changing.Remove(it); Drop(it); } Free(_tiles[k]); _tiles.Remove(k); }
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
    static readonly List<Vector4> U = new List<Vector4>(), u1 = new List<Vector4>(), P = new List<Vector4>(), p1 = new List<Vector4>();

    void Join(KesarTile tile, Block block, string name)
    {
        V.Clear(); N.Clear(); C.Clear(); U.Clear(); P.Clear();
        foreach (var it in block.items)
        {
            var far = it.b.design.far; if (!far) { it.farIndices = new int[0]; continue; }
            far.GetVertices(v1); far.GetNormals(n1); far.GetColors(c1); far.GetUVs(0, u1); bool split = it.b.design.beyond; if (split) far.GetUVs(1, p1);
            var m = tile.transform.worldToLocalMatrix * it.b.transform.localToWorldMatrix; int from = V.Count; var tint = it.b.tint;
            for (int i = 0; i < v1.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(v1[i])); N.Add(m.MultiplyVector(n1[i])); var c = c1[i];
                if (split) { float slice = p1[i].x * 255f; KesarPaint.Apply(it.b.paint, Mathf.RoundToInt(p1[i].z * 255f), ref c, ref slice); U.Add(new Vector4(u1[i].x, u1[i].y, 0, 0)); P.Add(new Vector4(slice / 255f, p1[i].y, 0, 0)); }
                else U.Add(u1[i]);
                C.Add(new Color32((byte)(c.r * tint.r), (byte)(c.g * tint.g), (byte)(c.b * tint.b), c.a));
            }
            it.farIndices = far.triangles; for (int i = 0; i < it.farIndices.Length; i++) it.farIndices[i] += from;
        }
        if (V.Count == 0) return;
        var mesh = new Mesh { name = name, indexFormat = V.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
        mesh.MarkDynamic(); mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetColors(C); mesh.SetUVs(0, U); if (P.Count == V.Count) mesh.SetUVs(1, P); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(tile.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = surface; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        block.mesh = mesh; block.renderer = r; block.dirty = true;
    }

    static Reach ReachOf(bool finished)
    {
        var k = WorldSettings.Kesar; if (!finished) return new Reach { count = WorldSettings.FullBuildings(QualityTiers.Current), full = k.full_within_m, near = k.near_within_m, beyond = k.near_within_m };
        var n = WorldSettings.KesarNew; int t = QualityTiers.Current == GameSettings.Quality.Low ? 0 : QualityTiers.Current == GameSettings.Quality.Medium ? 1 : 2;
        if (Trying != null) return new Reach { count = (int)Trying[0], full = n.full_within_m[t], street = Trying[1], near = Trying[2], beyond = Trying[3], fade = n.fade_s[t], nearShadow = n.full_shadow_near[t] };
        return new Reach { count = n.full[t], full = n.full_within_m[t], street = n.street_within_m[t], near = n.near_within_m[t], beyond = n.beyond_within_m[t], fade = n.fade_s[t], nearShadow = n.full_shadow_near[t] };
    }

    /// <summary>Chooses every building's version for a viewer at <paramref name="eye"/> (public for the checks and the estimate).</summary>
    public void Refresh(Vector3 eye)
    {
        var k = WorldSettings.Kesar; float radius = BuildingLodDistances.CullCapM > 0 ? BuildingLodDistances.CullCapM : float.MaxValue;
        bool finished = false; foreach (var t in _tiles.Values) if (t.items.Count > 0) { finished = t.items[0].b && t.items[0].b.design.street; break; }
        var reach = ReachOf(finished); int want = Only != null ? 1 : reach.count; const float Hold = 2f;
        _close.Clear(); NearShown = BlocksShown = StreetShown = BeyondShown = 0;
        foreach (var t in _tiles.Values)
            foreach (var it in t.items)
            {
                it.d = it.b.PlotDistance(eye); if (Only != null) { if (it.b.id != Only) continue; if (OnlyAs >= 0) it.d = OnlyAs == VFull ? 0f : reach.full + 9f; }
                // a building already in full keeps its place until clearly passed, so two neighbours never swap back and forth
                if (it.b.design.full && it.d <= reach.full + (it.level == VFull ? Hold : 0f)) _close.Add(it);
            }
        _close.Sort((a, b) => (a.d - (a.level == VFull ? 1f : 0f)).CompareTo(b.d - (b.level == VFull ? 1f : 0f)));
        bool made = false; int full = 0;
        for (int i = 0; i < _close.Count; i++)
        {
            var it = _close[i]; bool on = i < want;
            if (on && !it.full) { if (made) on = false; else { Make(it); made = true; } }   // one new one at a time
            if (on) { Show(it, VFull, reach); full++; it.lastFull = Time.unscaledTime; } else if (it.level == VFull) Show(it, Out(it, reach), reach);
        }
        FullShown = full;
        int ready = 0; Item oldest = null;
        foreach (var t in _tiles.Values)
        {
            foreach (var it in t.items)
            {
                if (Only != null && it.b.id != Only) { Hide(it); continue; }
                if (it.level != VFull || it.d > reach.full + Hold) Show(it, OnlyAs > VFull && Only != null ? OnlyAs : Out(it, reach), reach);
                it.seen = true; if (it.level == VNear) NearShown++; else if (it.level == VStreet) StreetShown++; else if (it.level == VBeyond) BeyondShown++;
                if (it.full && it.level != VFull) { ready++; if (oldest == null || it.lastFull < oldest.lastFull) oldest = it; }
            }
            foreach (var b in t.blocks)
            {
                if (!b.mesh) continue;
                if (b.dirty)
                {
                    b.dirty = false; _indices.Clear();
                    foreach (var it in b.items) if (it.inBlock) _indices.AddRange(it.farIndices);
                    b.mesh.SetTriangles(_indices, 0, false);
                }
                bool show = Only == null && b.mesh.GetIndexCount(0) > 0 && (radius >= 1e6f || b.renderer.bounds.SqrDistance(eye) <= radius * radius);
                if (b.renderer.enabled != show) b.renderer.enabled = show;
                if (show) BlocksShown++;
            }
            if (t.tile) { bool signs = Near(t.tile, eye, k.sign_within_m); foreach (var s in t.tile.signs) if (s && s.enabled != signs) s.enabled = signs; }
        }
        if (ready > keepReady && oldest != null && !_changing.Contains(oldest)) { Destroy(oldest.full); oldest.full = null; }
    }

    /// <summary>The version a building not in full is drawn in at its distance; a version keeps 4 m more than it needs to come, so nothing flips back and forth.</summary>
    static int Out(Item it, in Reach r)
    {
        var d = it.b.design; float more(int level) => it.seen && it.level <= level ? 4f : 0f;
        if (d.street && it.d <= r.street + more(VStreet) && r.street > 0f) return VStreet;
        if (it.d <= r.near + more(VNear)) return VNear;
        return d.beyond && it.d <= r.beyond + more(VBeyond) ? VBeyond : VJoined;
    }

    // ---------------------------------------------------------------- changing from one version to another

    void Show(Item it, int level, in Reach r)
    {
        if (it.level == level && it.seen) return;
        if (it.was >= 0) { _changing.Remove(it); Settle(it); }                     // the last change ends at once
        int old = it.level; it.level = level; var b = it.b; bool fade = it.seen && r.fade > 0f && _changing.Count < 24;
        if (old == VFull && it.full && !fade) it.full.SetActive(false);
        if (level == VFull) it.full.SetActive(true);
        if (b.leaves) b.leaves.enabled = level != VFull;
        if (level == VJoined) InBlock(it, true); else if (!(old == VJoined && fade)) InBlock(it, false);
        bool cheap = level == VFull && (ShadowTrial == 0 ? r.nearShadow : ShadowTrial > 0);
        Draw(b.Renderer, b, level); Shade(it, !b.design.street ? null : level == VStreet || cheap ? b.design.near : level == VNear ? b.design.beyond : null);
        if (level == VFull && it.full) foreach (var part in it.fullParts) if (part && part.name == "outside") part.shadowCastingMode = cheap ? ShadowCastingMode.Off : ShadowCastingMode.On;
        if (!fade) return;
        it.was = old; it.fadeFrom = Time.unscaledTime; it.fadeFor = r.fade; _changing.Add(it);
        if (old > VFull && old < VJoined)
        {
            it.ghost = _spare.Count > 0 ? _spare.Pop() : Spare(); var g = it.ghost.transform; g.SetParent(b.transform, false); g.gameObject.SetActive(true); it.ghost.shadowCastingMode = ShadowCastingMode.Off;
            Draw(it.ghost, b, old); Swap(it.ghost, true);
        }
        if (level > VFull && level < VJoined) Swap(b.Renderer, true);
        if ((old == VFull || level == VFull) && it.full) for (int i = 0; i < it.fullParts.Length; i++) Swap(it.fullParts[i], true);
        Fade(it, 0f);
    }

    /// <summary>One building's mesh and materials for a version between the full one and the blocks; nothing for those two.</summary>
    static void Draw(MeshRenderer r, KesarBuilding b, int level)
    {
        bool on = level > VFull && level < VJoined; if (r.enabled != on) r.enabled = on; if (!on) return; var d = b.design; if (!d.street) return;
        var f = r == b.Renderer ? b.Filter : r.GetComponent<MeshFilter>(); f.sharedMesh = level == VStreet ? d.street : level == VNear ? d.near : d.beyond;
        var ms = level == VStreet ? d.streetMaterials : level == VNear ? d.nearMaterials : d.beyondMaterials;
        if (b.tint != Color.white) { ms = (Material[])ms.Clone(); for (int i = 0; i < ms.Length; i++) ms[i] = KesarPaint.Tinted(ms[i], b.tint); }
        r.sharedMaterials = ms; r.SetShaderUserValue(b.paint); if (r == b.Renderer) r.shadowCastingMode = level == VStreet || level == VNear ? ShadowCastingMode.Off : ShadowCastingMode.On;
    }

    /// <summary>The whole outside casts the near version's shadow, and the near version the simple one's, at a quarter of the cost: every shadow
    /// is drawn up to three times a frame.</summary>
    void Shade(Item it, Mesh shape)
    {
        if (!shape) { if (it.shade) Back(it.shade); it.shade = null; return; }
        var s = it.shade ? it.shade : it.shade = _spare.Count > 0 ? _spare.Pop() : Spare(); s.transform.SetParent(it.b.transform, false); s.gameObject.SetActive(true); s.enabled = true;
        s.GetComponent<MeshFilter>().sharedMesh = shape; s.sharedMaterials = shape == it.b.design.near ? it.b.design.nearMaterials : it.b.design.beyondMaterials; s.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    static MeshRenderer Spare() { var g = new GameObject("version", typeof(MeshFilter), typeof(MeshRenderer)); return g.GetComponent<MeshRenderer>(); }
    void Back(MeshRenderer r) { if (!r) return; r.gameObject.SetActive(false); r.transform.SetParent(transform, false); _spare.Push(r); }

    static void Swap(MeshRenderer r, bool fading)
    {
        if (!r) return; var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (fading) ms[i] = KesarPaint.Fading(ms[i]); r.sharedMaterials = ms;
    }

    static void Fade(Item it, float t)
    {
        var b = it.b; uint coming = KesarPaint.Fade(b.paint, t, false), going = KesarPaint.Fade(b.paint, t, true);
        if (it.ghost) it.ghost.SetShaderUserValue(going);
        if (it.level > VFull && it.level < VJoined) b.Renderer.SetShaderUserValue(coming);
        if ((it.was == VFull || it.level == VFull) && it.full) foreach (var r in it.fullParts) if (r) r.SetShaderUserValue(it.level == VFull ? coming : going);
    }

    /// <summary>A change is over: the old version goes, the new one is drawn plainly.</summary>
    void Settle(Item it)
    {
        int old = it.was; it.was = -1; Back(it.ghost); it.ghost = null; if (!it.b) return;
        if (old == VFull && it.full) it.full.SetActive(false);
        if ((old == VFull || it.level == VFull) && it.full) for (int i = 0; i < it.fullParts.Length; i++) if (it.fullParts[i]) { it.fullParts[i].sharedMaterials = it.fullMaterials[i]; it.fullParts[i].SetShaderUserValue(it.b.paint); }
        if (it.level > VFull && it.level < VJoined) Draw(it.b.Renderer, it.b, it.level);
        if (it.level != VJoined) InBlock(it, false);
    }

    static void InBlock(Item it, bool on) { if (it.inBlock == on) return; it.inBlock = on; it.block.dirty = true; }

    /// <summary>A tile has gone: its buildings' borrowed renderers went with it.</summary>
    static void Drop(Item it) { it.ghost = it.shade = null; it.was = -1; }

    void Hide(Item it)
    {
        if (it.was >= 0) { _changing.Remove(it); Settle(it); }
        if (it.full) it.full.SetActive(false); it.level = VNear; it.seen = false; it.b.Renderer.enabled = false; Shade(it, null); InBlock(it, false);
    }

    static bool Near(KesarTile t, Vector3 eye, float m) { foreach (var p in t.plots) { var d = t.transform.TransformPoint(p.at) - eye; d.y = 0; if (d.sqrMagnitude < m * m) return true; } return false; }

    void Make(Item it)
    {
        var b = it.b; it.full = Instantiate(b.design.full, b.transform.position, b.transform.rotation, b.transform); it.full.name = b.id + " (full)"; bool finished = b.design.street;
        if (finished)
        {
            it.fullParts = it.full.GetComponentsInChildren<MeshRenderer>(true); it.fullMaterials = new Material[it.fullParts.Length][];
            for (int i = 0; i < it.fullParts.Length; i++) { var r = it.fullParts[i]; var ms = r.sharedMaterials; if (b.tint != Color.white) { for (int m = 0; m < ms.Length; m++) ms[m] = KesarPaint.Tinted(ms[m], b.tint); r.sharedMaterials = ms; } it.fullMaterials[i] = ms; r.SetShaderUserValue(b.paint); }
        }
        else if (b.tint != Color.white)
            foreach (var r in it.full.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] == surface) ms[i] = b.Renderer.sharedMaterials[0]; r.sharedMaterials = ms; }
        SetDoors(it, false);
    }

    /// <summary>Every door of a full building as the player left it, or as built.</summary>
    void SetDoors(Item it, bool again)
    {
        var b = it.b; bool shut = b.closed || b.design.closed;
        foreach (var d in it.full.GetComponentsInChildren<InspectionDoor>(true))
        {
            if (shut && Street(b.design, d)) { d.locked = true; d.lockedLabel = b.design.closed ? "Closed shop" : "Closed"; d.CloseNow(); }
            else if (_doors.TryGetValue(b.id + "/" + d.name, out var used)) { if (used.open) d.OpenNow(); else d.CloseNow(); }
            else if (!b.design.street && b.design.trades && d.kind == InspectionDoor.Kind.Roll) d.OpenNow();
            else if (again) { if (d.startsShut) d.CloseNow(); else d.OpenNow(); }
        }
    }

    /// <summary>The used doors from a save (null: none, every door as built).</summary>
    public void TakeDoors(List<KesarSave.DoorState> used)
    {
        _doors.Clear(); if (used != null) foreach (var d in used) _doors[d.slot + "/" + d.part] = d; DoorsChanged++;
        foreach (var t in _tiles.Values) foreach (var it in t.items) if (it.full) SetDoors(it, true);
    }

    /// <summary>A copy of the used doors, for the save.</summary>
    public List<KesarSave.DoorState> UsedDoors() => new List<KesarSave.DoorState>(_doors.Values);

    /// <summary>Is the building nearest to a point, if one is within 3 m, out in full with its doors?</summary>
    public bool ReadyAt(Vector3 at)
    {
        var s = WorldStreamer.Instance; if (s) foreach (var name in s.LoadedTiles) if (!_tiles.ContainsKey(name)) return false;
        Item best = null; float m = 3f; foreach (var t in _tiles.Values) foreach (var it in t.items) { if (!it.b || !it.b.design.full) continue; float d = it.b.PlotDistance(at); if (d < m) { m = d; best = it; } }
        return best == null || best.full && best.level == VFull;
    }

    /// <summary>Whether a door is on the street front: within 2.5 m of the plot's street edge and on the ground floor. The homes above a closed shop are not shut with it.</summary>
    public static bool Street(KesarDesign d, InspectionDoor door) { if (door.kind == InspectionDoor.Kind.Seat || door.name.Contains("_cab_")) return false; var at = Root(door).InverseTransformPoint(door.transform.position); return at.z > d.plotMax.y - 2.5f && at.y < 2.7f; }
    static Transform Root(InspectionDoor d) { var t = d.transform; while (t.parent && !t.parent.TryGetComponent<KesarBuilding>(out _)) t = t.parent; return t; }

    /// <summary>Remembers a door the player has used.</summary>
    public void Remember(InspectionDoor d)
    {
        var b = d.GetComponentInParent<KesarBuilding>(); if (!b) return; var at = WorldStreamer.ToTrue(b.transform.position);
        _doors[b.id + "/" + d.name] = new KesarSave.DoorState { slot = b.id, part = d.name, region = WorldGrid.RegionName(at.x, at.z), open = d.IsOpen }; DoorsChanged++;
    }

    /// <summary>The full version of a placement, if it is out now (checks).</summary>
    public GameObject FullOf(string id) { foreach (var t in _tiles.Values) foreach (var it in t.items) if (it.b.id == id) return it.level == VFull ? it.full : null; return null; }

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
