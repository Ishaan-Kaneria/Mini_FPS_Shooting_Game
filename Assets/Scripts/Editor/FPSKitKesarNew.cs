#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The 22 finished buildings (approved 2026-12-16) as Kesar types, for the trial scene. Everything is copied out of the approved,
    /// tested street scene (StreetSet.unity, with Building 1 in it), which is opened and never saved: geometry, surfaces, doors with
    /// both their poses, goods, distance versions. From one building this makes: the full version (rooms, goods, working doors), its
    /// whole outside with the rooms dark, its two distance versions, and a block version of at most 160 triangles cut from the
    /// farthest one, so shapes and colours stay the same at every distance. Walls, bands and roofs carry a mark so that each copy can
    /// have its own colours (<see cref="KesarPaint"/>). Nothing about a single building is typed in here.
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        const int BlockTris = 160;
        static readonly string[] OpenAir = { "street", "paving", "garden", "covered", "terrace", "court", "void", "loft" };

        // ---------------------------------------------------------------- geometry in the building's own space (street towards +z)

        struct Vtx : IEquatable<Vtx>
        {
            public Vector3 p, n; public Vector2 uv; public Color32 c; public byte slice, shine, part;
            public bool Equals(Vtx o) => p.x == o.p.x && p.y == o.p.y && p.z == o.p.z && n.x == o.n.x && n.y == o.n.y && n.z == o.n.z && uv.x == o.uv.x && uv.y == o.uv.y && c.r == o.c.r && c.g == o.c.g && c.b == o.c.b && c.a == o.c.a && slice == o.slice && shine == o.shine && part == o.part;
            public override bool Equals(object o) => o is Vtx v && Equals(v);
            public override int GetHashCode() { unchecked { int h = p.x.GetHashCode(); h = h * 397 ^ p.y.GetHashCode(); h = h * 397 ^ p.z.GetHashCode(); h = h * 397 ^ n.x.GetHashCode(); h = h * 397 ^ n.y.GetHashCode(); h = h * 397 ^ uv.x.GetHashCode(); return h * 397 ^ uv.y.GetHashCode() ^ slice; } }
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Corner32 { public Vector3 p; public sbyte nx, ny, nz, nw; public Color32 c; public Vector2 uv; public byte slice, shine, part, zero; }
        struct Tri3 { public Vtx a, b, c; public int mat; }
        sealed class Geo : List<Tri3>
        {
            public Geo() { }
            public Geo(IEnumerable<Tri3> from) : base(from) { }
        }
        sealed class LeafSrc { public string name; public int on = -1; public InspectionDoor.Kind kind; public bool startsShut, locked, outside; public string label; public float seconds; public Vector3 shutAt, openAt, openScale; public Quaternion shutRot, openRot; public Geo geo = new Geo(); }
        sealed class Source22
        {
            public string model; public List<Material> mats = new List<Material>(); public Geo outside = new Geo(), things = new Geo(), inside = new Geo(), lod1 = new Geo(), lod2 = new Geo(); public List<LeafSrc> leaves = new List<LeafSrc>();
            public Vector3[] solidV; public int[] solidT; public List<StreetSetScene.Room> rooms; public float[] levels; public bool own; public List<RoomTint> tints; public int panes;   // own = Building 1, with surfaces of its own
        }
        static Dictionary<string, Source22> _sources; static Dictionary<Material, Material> _newMats; static Dictionary<string, Color32[]> _sheets; static Dictionary<string, int> _sheetW;

        /// <summary>The model a design uses in the approved set.</summary>
        static string SetModel(P.Contract c) => c.design == "design.D.kirana-patel" ? "Patel_Refined" : c.model;

        static bool IsArray(Material m) => m.shader.name == "FPSKit/BuildingArray" || m.shader.name == "FPSKit/KesarBuilding";
        static bool IsGlass(Material m) => m.name.Contains("Glass");

        static Material NewMat(Material from, string folder)
        {
            if (!IsArray(from)) return from; if (_newMats.TryGetValue(from, out var m) && m) return m;
            string p = $"{folder}/{from.name.Replace("Pack", "Patel")}_Kesar.mat"; var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/World/KesarBuilding.shader"); if (!sh || ShaderUtil.ShaderHasError(sh)) throw new Exception("KesarBuilding.shader has errors");
            m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) AssetDatabase.CreateAsset(m = new Material(sh), p); m.shader = sh; m.enableInstancing = true; m.SetTexture("_Surfaces", from.GetTexture("_Surfaces")); m.SetColor("_Tint", Color.white); EditorUtility.SetDirty(m); return _newMats[from] = m;
        }
        internal static Material NewSurface => AssetDatabase.LoadAssetAtPath<Material>(_newMatFolder + "/SetTiles_Kesar.mat");
        static string _newMatFolder;

        /// <summary>Opens the approved street once and copies every building out of it.</summary>
        static void ReadStreet(P.Contracts cs)
        {
            if (_sources != null) return;
            _sources = new Dictionary<string, Source22>(); var scene = EditorSceneManager.OpenScene(StreetSetScene.ScenePath, OpenSceneMode.Single); var street = UnityEngine.Object.FindAnyObjectByType<StreetSet>(FindObjectsInactive.Include); if (!street) throw new Exception("no street in " + StreetSetScene.ScenePath);
            Physics.SyncTransforms();
            foreach (var h in street.houses)
            {
                var c = cs.ByDesign.Values.FirstOrDefault(x => SetModel(x) == h.id); if (c == null) throw new Exception("no design uses " + h.id);
                var s = new Source22 { model = h.id, own = h.id == "Patel_Refined" }; var doc = StreetSetScene.Read(s.own ? "D_ShopHouse_kirana_b" : h.id); s.rooms = doc.rooms.ToList(); s.levels = doc.levels.Where(l => l.id != "site").Select(l => l.z).OrderBy(z => z).ToArray();
                bool turned = StreetSetScene.South.Contains(h.id); float[] plot = s.own ? new[] { -3.12f, 0f } : doc.plot; var b = h.plot;
                var origin = turned ? new Vector3(b.min.x - plot[0], 0, b.min.z - plot[1]) : new Vector3(b.max.x + plot[0], 0, b.max.z + plot[1]); var frame = new GameObject("frame").transform; frame.SetPositionAndRotation(origin, Quaternion.Euler(0, turned ? 180 : 0, 0)); var toB = frame.worldToLocalMatrix;
                int Mat(Material m) { int i = s.mats.IndexOf(m); if (i < 0) { i = s.mats.Count; s.mats.Add(m); } return i; }
                Vtx[] Verts(Mesh m, Matrix4x4 x, bool paints)
                {
                    var v = m.vertices; var n = m.normals; var u = new List<Vector4>(); m.GetUVs(0, u); var col = m.colors32; var it = x.inverse.transpose; var o = new Vtx[v.Length];
                    for (int i = 0; i < v.Length; i++)
                    {
                        int slice = u.Count > i ? Mathf.RoundToInt(u[i].z) : 0; int part = !paints || s.own ? 0 : slice == 2 ? KesarPaint.Wall : slice == 3 || slice == 4 ? KesarPaint.Band : slice == 13 || slice == 14 ? KesarPaint.Roof : 0;
                        o[i] = new Vtx { p = x.MultiplyPoint3x4(v[i]), n = it.MultiplyVector(n[i]).normalized, uv = u.Count > i ? new Vector2(u[i].x, u[i].y) : Vector2.zero, c = col.Length > i ? col[i] : new Color32(255, 255, 255, 255), slice = (byte)slice, shine = (byte)Mathf.RoundToInt(Mathf.Clamp01(u.Count > i ? u[i].w : 0) * 255), part = (byte)part };
                    }
                    return o;
                }
                void Take(Geo g, Mesh m, Material[] ms, Matrix4x4 x, bool paints, int[] start = null, int[] count = null)
                {
                    var vs = Verts(m, x, paints); bool flip = x.determinant < 0;
                    for (int q = 0; q < m.subMeshCount; q++)
                    {
                        var mat = ms[Mathf.Min(q, ms.Length - 1)]; bool tiles = IsArray(mat) && mat.name.Contains("Tiles"); int mi = Mat(mat); var t = m.GetTriangles(q); int from = start?[q] ?? 0, to = start == null ? t.Length : from + count[q];
                        for (int i = from; i + 2 < to; i += 3) { var tr = new Tri3 { a = vs[t[i]], b = vs[t[i + (flip ? 2 : 1)]], c = vs[t[i + (flip ? 1 : 2)]], mat = mi }; if (!tiles) tr.a.part = tr.b.part = tr.c.part = 0; g.Add(tr); }
                    }
                }
                var rs = h.root.GetComponentsInChildren<MeshRenderer>(true); int left = 0;
                var pp = h.root.GetComponent<PackedParts>(); var packOf = new Dictionary<MeshRenderer, PackedParts.Part>(); foreach (var p in pp.parts) if (p.own) packOf[p.own] = p; var packs = new HashSet<MeshRenderer>(pp.packs.Select(f => f.GetComponent<MeshRenderer>()));
                foreach (var r in rs)
                {
                    if (packs.Contains(r) || packOf.ContainsKey(r)) continue; var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) continue; string n = r.name;
                    var g = n == "PACK_EXT" || n == "Decal_EXT" ? s.outside : n.StartsWith("PACK_") || n == "Decal_INT" ? s.inside : n == "LOD1_house" ? s.lod1 : n == "LOD2_house" ? s.lod2 : null; if (g == null) { left++; continue; }
                    Take(g, m, r.sharedMaterials, toB * r.transform.localToWorldMatrix, g != s.inside);
                }
                // ---- goods and other things that stand still here: from the joined meshes, where hidden faces are already gone
                var doors = h.root.GetComponentsInChildren<InspectionDoor>(true).ToList(); var leafOf = new Dictionary<InspectionDoor, LeafSrc>();
                foreach (var p in pp.parts) if (p.own && !p.own.GetComponentInParent<InspectionDoor>(true)) { var f = pp.packs[p.pack]; Take(f.name == "REST_OUT" ? s.things : s.inside, f.sharedMesh, f.GetComponent<MeshRenderer>().sharedMaterials, toB * f.transform.localToWorldMatrix, false, p.start, p.count); }
                // ---- doors, in both poses (each one's poses are read with every other door shut)
                foreach (var d in doors) { d.startsShut = d.startsShut || !d.IsOpen && d.locked; }
                foreach (var d in doors) d.CloseNow();
                foreach (var d in doors)
                {
                    var t = d.transform; var up = t.parent ? t.parent.GetComponentInParent<InspectionDoor>(true) : null; Matrix4x4 In() => up ? Matrix4x4.TRS(up.transform.position, up.transform.rotation, Vector3.one).inverse : toB; Quaternion inQ = Quaternion.Inverse(up ? up.transform.rotation : frame.rotation);
                    var l = new LeafSrc { name = d.name, kind = d.kind, startsShut = d.startsShut, locked = d.locked, label = d.lockedLabel, seconds = d.seconds, shutAt = In().MultiplyPoint3x4(t.position), shutRot = inQ * t.rotation }; var s0 = t.lossyScale; var own = Matrix4x4.TRS(t.position, t.rotation, Vector3.one).inverse;
                    foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true)) { if (r.GetComponentInParent<InspectionDoor>(true) != d || !packOf.TryGetValue(r, out var part)) continue; l.outside |= pp.packs[part.pack].name == "REST_OUT"; Take(l.geo, r.GetComponent<MeshFilter>().sharedMesh, r.sharedMaterials, own * r.transform.localToWorldMatrix, false); }
                    bool locked = d.locked; d.locked = false; d.OpenNow(); l.openAt = In().MultiplyPoint3x4(t.position); l.openRot = inQ * t.rotation; var s1 = t.lossyScale; l.openScale = new Vector3(Ratio(s1.x, s0.x), Ratio(s1.y, s0.y), Ratio(s1.z, s0.z)); d.locked = locked; d.CloseNow();
                    leafOf[d] = l; s.leaves.Add(l);
                }
                foreach (var d in doors) { var up = d.transform.parent ? d.transform.parent.GetComponentInParent<InspectionDoor>(true) : null; if (up) leafOf[d].on = s.leaves.IndexOf(leafOf[up]); }
                // ---- solid: all that stands still, but not the goods on the shelves
                var (solid, st) = Solids(h.root.GetComponentsInChildren<Collider>(true).Where(k => k.enabled && !k.isTrigger && !k.GetComponentInParent<InspectionDoor>(true) && !(k.TryGetComponent<ShopTarget>(out var g) && g.kind == ShopTarget.Kind.ShelfSlot)), frame, "collision"); s.solidV = solid.vertices; s.solidT = solid.triangles; UnityEngine.Object.DestroyImmediate(solid);
                UnityEngine.Object.DestroyImmediate(frame.gameObject); _sources[h.id] = s;
                Debug.Log($"[Kesar] read {h.id}: outside {s.outside.Count + s.things.Count}, inside {s.inside.Count}, distance {s.lod1.Count} and {s.lod2.Count} triangles, {s.leaves.Count} doors, solid {st}{(left > 0 ? $"; {left} renderers not used" : "")}");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            static float Ratio(float a, float b) => Mathf.Abs(b) < 1e-6f ? 1f : a / b;
        }

        // ---------------------------------------------------------------- what one copy of the type leaves out, and the dark rooms

        sealed class Cut { public List<Bounds> gone = new List<Bounds>(), tank = new List<Bounds>(); public float lower; public Geo lid = new Geo(); public int dropped, straddle; }

        static bool Inside(Bounds b, in Tri3 t) => b.Contains(t.a.p) && b.Contains(t.b.p) && b.Contains(t.c.p);
        /// <summary>False when the face goes; a tank that stays is set down on the closed stair opening.</summary>
        static bool Cuts(Cut c, ref Tri3 t)
        {
            var q = t; if (c.lower > 0 && c.tank.Any(b => Inside(b, q))) { t.a.p.y -= c.lower; t.b.p.y -= c.lower; t.c.p.y -= c.lower; return true; } return !c.gone.Any(b => Inside(b, q));
        }
        static Geo CutOut(Geo g, Cut c)
        {
            if (c == null) return g; var o = new Geo();
            foreach (var t0 in g)
            {
                var t = t0; if (!Cuts(c, ref t)) { c.dropped++; continue; } var mid = (t0.a.p + t0.b.p + t0.c.p) / 3; if (t.a.p.y == t0.a.p.y && c.gone.Any(b => b.Contains(mid))) c.straddle++;
                o.Add(t);
            }
            return o;
        }

        /// <summary>The same 20 cm rule as <see cref="Trim"/>: the skin past the plot's sides and back is drawn to the plot line, so two neighbours' shared wall never flickers.</summary>
        static Geo Trim(Geo g, P.Contract c)
        {
            const float Most = 0.2f; float x0 = (float)-c.plotX1, x1 = (float)-c.plotX0, z0 = (float)-c.plotY1; var o = new Geo();
            Vector3 F(Vector3 p) { if (p.x < x0 && p.x > x0 - Most) p.x = x0; else if (p.x > x1 && p.x < x1 + Most) p.x = x1; if (p.z < z0 && p.z > z0 - Most) p.z = z0; return p; }
            foreach (var t0 in g) { var t = t0; t.a.p = F(t.a.p); t.b.p = F(t.b.p); t.c.p = F(t.c.p); if (Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).sqrMagnitude > 1e-12f) o.Add(t); }
            return o;
        }

        static void AddBox(Geo g, Bounds b, Color32 c, int mat, byte shine, byte slice = 0, byte part = 0)
        {
            var e = b.extents; foreach (var n in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var u = n.y != 0 ? Vector3.right : Vector3.up; var w = Vector3.Cross(n, u); Vtx V(float i, float j) { var p = b.center + Vector3.Scale(n + u * i + w * j, e); return new Vtx { p = p, n = n, uv = slice == 0 ? new Vector2(0.5f, 0.5f) : new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)) / 3f, c = c, shine = shine, slice = slice, part = part }; }
                foreach (var (i, j, k) in new[] { (V(-1, -1), V(1, -1), V(1, 1)), (V(-1, -1), V(1, 1), V(-1, 1)) }) g.Add(Vector3.Dot(Vector3.Cross(j.p - i.p, k.p - i.p), n) > 0 ? new Tri3 { a = i, b = j, c = k, mat = mat } : new Tri3 { a = i, b = k, c = j, mat = mat });
            }
        }

        sealed class RoomTint { public Bounds b; public Color32 room, pane; }
        /// <summary>The average colour of every room (walls, floor and what stands in it), dimmed: what its openings show from the street
        /// once the room itself is put away. So a shop does not turn black when its goods unload.</summary>
        static List<RoomTint> Tints(Source22 s)
        {
            if (s.tints != null) return s.tints; var l = new List<RoomTint>(); var sum = new List<Vector4>();
            foreach (var r in s.rooms.Where(r => r.level != "site" && !OpenAir.Contains(r.kind))) { var b = new Bounds(); b.SetMinMax(new Vector3(-r.rect[2] - 0.03f, r.z - 0.05f, -r.rect[3] - 0.03f), new Vector3(-r.rect[0] + 0.03f, r.z + 2.9f, -r.rect[1] + 0.03f)); l.Add(new RoomTint { b = b }); sum.Add(Vector4.zero); }
            foreach (var t in s.outside.Concat(s.things).Concat(s.inside))
            {
                var m = s.mats[t.mat]; if (!IsArray(m)) continue; var mid = (t.a.p + t.b.p + t.c.p) / 3; int i = l.FindIndex(x => x.b.Contains(mid)); if (i < 0) continue;
                float area = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).magnitude / 2; var c = (Sheet(m, (t.a.uv + t.b.uv + t.c.uv) / 3, t.a.slice).linear + Sheet(m, t.a.uv * 0.6f + t.b.uv * 0.2f + t.c.uv * 0.2f, t.a.slice).linear) / 2; var w = (Color)t.a.c;
                sum[i] += new Vector4(c.r * w.r, c.g * w.g, c.b * w.b, 1) * area;
            }
            for (int i = 0; i < l.Count; i++)
            {
                var v = sum[i].w > 2 ? sum[i] / sum[i].w : new Vector4(0.45f, 0.4f, 0.32f, 1); Color32 K(float f) => new Color(Mathf.Clamp(v.x * f, 0.09f, 0.6f), Mathf.Clamp(v.y * f, 0.085f, 0.6f), Mathf.Clamp(v.z * f, 0.08f, 0.6f), 0);
                l[i].room = K(0.7f); l[i].pane = K(0.6f);
            }
            return s.tints = l;
        }

        /// <summary>The distance versions' dark panes, and real glass, in the colour of the room behind them.</summary>
        static Geo Panes(Geo g, Source22 s, int tiles)
        {
            var rooms = Tints(s); var o = new Geo();
            foreach (var t0 in g)
            {
                var t = t0; bool glass = IsGlass(s.mats[t.mat]), dark = !glass && t.a.part == 0 && IsArray(s.mats[t.mat]) && Mathf.Abs(t.a.n.y) < 0.3f && Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).magnitude > 0.1f;
                if (dark && !s.own) dark = t.a.slice == 0 && t.a.shine >= 150 && Mathf.Max(t.a.c.r, t.a.c.g, t.a.c.b) < 135;
                if (dark && s.own) { var w = (Color)t.a.c; var c = Sheet(s.mats[t.mat], (t.a.uv + t.b.uv + t.c.uv) / 3, t.a.slice).linear; dark = Mathf.Max(c.r * w.r, c.g * w.g, c.b * w.b) < 0.14f; }
                if (glass || dark)
                {
                    var mid = (t.a.p + t.b.p + t.c.p) / 3; var n = t.a.n; n.y = 0; n.Normalize(); var room = rooms.FirstOrDefault(r => mid.y > r.b.min.y + 0.3f && (r.b.Contains(mid - n * 0.5f) || r.b.Contains(mid - n * 0.8f))) ?? (glass ? rooms.FirstOrDefault(r => r.b.Contains(mid + n * 0.5f)) : null);
                    if (glass || room != null) { var c = room != null ? room.pane : new Color32(48, 54, 58, 0); t.mat = tiles; t.a = Pane(t.a, c); t.b = Pane(t.b, c); t.c = Pane(t.c, c); if (room != null) s.panes++; }
                }
                o.Add(t);
            }
            return o;
            static Vtx Pane(Vtx v, Color32 c) { v.c = c; v.slice = 0; v.part = 0; v.shine = 150; v.uv = new Vector2(0.5f, 0.5f); return v; }
        }

        /// <summary>From outside, at a distance, glass is a pane and an open door shows a dim room in the room's own colour, not the street behind the house.</summary>
        static Geo Darkened(Geo g, Source22 s, int tiles, Cut cut)
        {
            var o = Panes(g, s, tiles); var tints = Tints(s);
            var rooms = new Geo(); for (int i = 0; i < s.levels.Length; i++)
            {
                float z = s.levels[i], top = i + 1 < s.levels.Length ? s.levels[i + 1] - 0.3f : z + 2.2f;
                foreach (var r in s.rooms.Where(r => Mathf.Abs(r.z - z) < 0.06f && r.level != "site" && !OpenAir.Contains(r.kind))) { float w = r.rect[2] - r.rect[0] - 0.8f, d = r.rect[3] - r.rect[1] - 0.8f; if (w < 0.3f || d < 0.3f) continue; var b = new Bounds(); b.SetMinMax(new Vector3(-r.rect[2] + 0.4f, z + 0.03f, -r.rect[3] + 0.4f), new Vector3(-r.rect[0] - 0.4f, top, -r.rect[1] - 0.4f)); AddBox(rooms, b, tints.First(x => x.b.Contains(b.center)).room, tiles, 8); }
            }
            o.AddRange(cut == null ? rooms : CutOut(rooms, cut)); return o;
        }

        // ---------------------------------------------------------------- the block version: the farthest one with its smallest faces left out

        static Color Sheet(Material m, Vector2 uv, int slice)
        {
            string p = AssetDatabase.GetAssetPath(m.GetTexture("_Surfaces")); _sheets ??= new Dictionary<string, Color32[]>(); _sheetW ??= new Dictionary<string, int>();
            if (!_sheets.TryGetValue(p, out var px)) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!t.LoadImage(File.ReadAllBytes(Path.Combine(WorldGenMap.ProjectRoot, p)))) throw new Exception("cannot read " + p); _sheets[p] = px = t.GetPixels32(); _sheetW[p] = t.width; UnityEngine.Object.DestroyImmediate(t); }
            int W = _sheetW[p], H = px.Length / W, cell = ((Texture2DArray)m.GetTexture("_Surfaces")).width, cols = W / cell, rows = H / cell; int x = slice % cols * cell + Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1f) * cell), 0, cell - 1), y = (rows - 1 - slice / cols) * cell + Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1f) * cell), 0, cell - 1); return px[y * W + x];
        }

        static Geo BlockOf(Geo g, Source22 s, int tiles, out float kept)
        {
            // flat pieces: faces joined along an edge, in one plane and one surface
            (int, int, int) K(Vector3 p) => (Mathf.RoundToInt(p.x * 200), Mathf.RoundToInt(p.y * 200), Mathf.RoundToInt(p.z * 200)); int[] up = Enumerable.Range(0, g.Count).ToArray(); int Find(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            var edges = new Dictionary<((int, int, int), (int, int, int)), List<int>>(); var normal = new Vector3[g.Count]; var area = new float[g.Count];
            for (int i = 0; i < g.Count; i++)
            {
                var t = g[i]; var x = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p); area[i] = x.magnitude / 2; normal[i] = x.normalized; var ks = new[] { K(t.a.p), K(t.b.p), K(t.c.p) };
                for (int e = 0; e < 3; e++) { var (a, b) = (ks[e], ks[(e + 1) % 3]); var key = a.CompareTo(b) < 0 ? (a, b) : (b, a); if (!edges.TryGetValue(key, out var l)) edges[key] = l = new List<int>(); foreach (int j in l) { var q = g[j]; if (q.mat == t.mat && q.a.slice == t.a.slice && q.a.part == t.a.part && q.a.c.Equals(t.a.c) && Vector3.Dot(normal[i], normal[j]) > 0.999f) up[Find(i)] = Find(j); } l.Add(i); }
            }
            var pieces = Enumerable.Range(0, g.Count).GroupBy(Find).Select(p => (ids: p.ToList(), area: p.Sum(i => area[i]))).OrderByDescending(p => p.area).ToList(); var o = new Geo(); var g2 = new Geo(); var filled = new Dictionary<int, (int, int)>(); float sum = 0, all = area.Sum(); int n = 0;
            // a flat piece that nearly fills its rectangle (a wall with its window holes) is that rectangle: two triangles instead of up to seventy
            for (int q = 0; q < pieces.Count; q++)
            {
                var p = pieces[q]; if (p.ids.Count < 3) continue; var t = g[p.ids.OrderByDescending(i => area[i]).First()]; var m = normal[p.ids.OrderByDescending(i => area[i]).First()]; var u = Mathf.Abs(m.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, m).normalized; var w = Vector3.Cross(m, u);
                float u0 = float.MaxValue, u1 = float.MinValue, w0 = float.MaxValue, w1 = float.MinValue; foreach (int i in p.ids) foreach (var v in new[] { g[i].a.p, g[i].b.p, g[i].c.p }) { float x = Vector3.Dot(v, u), y = Vector3.Dot(v, w); u0 = Mathf.Min(u0, x); u1 = Mathf.Max(u1, x); w0 = Mathf.Min(w0, y); w1 = Mathf.Max(w1, y); }
                if (p.area < 0.75f * (u1 - u0) * (w1 - w0)) continue; float o0 = Vector3.Dot(t.a.p, m); var e1 = t.b.p - t.a.p; var e2 = t.c.p - t.a.p; float d11 = Vector3.Dot(e1, e1), d12 = Vector3.Dot(e1, e2), d22 = Vector3.Dot(e2, e2), det = d11 * d22 - d12 * d12; if (det < 1e-9f) continue;
                Vtx At(float x, float y) { var v = t.a; v.p = u * x + w * y + m * o0; v.n = m; var r = v.p - t.a.p; float r1 = Vector3.Dot(r, e1), r2 = Vector3.Dot(r, e2), s1 = (d22 * r1 - d12 * r2) / det, s2 = (d11 * r2 - d12 * r1) / det; v.uv = t.a.uv + (t.b.uv - t.a.uv) * s1 + (t.c.uv - t.a.uv) * s2; return v; }
                Vtx a = At(u0, w0), b = At(u1, w0), c = At(u1, w1), d = At(u0, w1); int from = g2.Count; g2.Add(new Tri3 { a = a, b = b, c = c, mat = t.mat }); g2.Add(new Tri3 { a = a, b = c, c = d, mat = t.mat }); filled[q] = (p.ids[0], from);
            }
            for (int at = 0; at < pieces.Count; at++)
            {
                var p = pieces[at]; bool two = filled.TryGetValue(at, out var f2); int cost = two ? 2 : p.ids.Count; if (n + cost > BlockTris) continue; n += cost; sum += p.area; Color32? flat = null; var first = g[p.ids[0]];
                if (first.mat != tiles || s.own)                                                    // a picture (or Building 1's own surfaces): its average colour
                { Color c = Color.clear; int k = 0; var m = s.mats[first.mat]; if (IsArray(m)) foreach (int i in p.ids) for (int a = 0; a <= 12; a++) for (int b = 0; a + b <= 12; b++) { var t = g[i]; float u = a / 12f, v = b / 12f; c += Sheet(m, t.a.uv * (1 - u - v) + t.b.uv * u + t.c.uv * v, t.a.slice); k++; } c = k > 0 ? c / k : new Color(0.5f, 0.45f, 0.4f); var w = (Color)first.a.c; flat = new Color(c.r * w.r, c.g * w.g, c.b * w.b, 0); }
                foreach (var t0 in two ? new Geo { g2[f2.Item2], g2[f2.Item2 + 1] } : new Geo(p.ids.Select(i => g[i]))) { var t = t0; if (flat.HasValue) { Vtx F(Vtx v) { v.c = flat.Value; v.slice = 0; v.part = 0; v.uv = new Vector2(0.5f, 0.5f); return v; } t.a = F(t.a); t.b = F(t.b); t.c = F(t.c); t.mat = tiles; } o.Add(t); }
            }
            kept = all > 0 ? sum / all : 0; return o;
        }

        // ---------------------------------------------------------------- meshes

        /// <summary>One mesh, a sub-mesh per material in use; positions and uv in full, the rest in bytes (32 bytes a corner).</summary>
        static Mesh Build(Geo g, string name, List<Material> all, out List<int> used, bool readable)
        {
            used = g.Select(t => t.mat).Distinct().OrderBy(i => i).ToList(); var at = new Dictionary<Vtx, int>(); var vs = new List<Vtx>(); var ix = used.Select(_ => new List<int>()).ToList(); var slot = used.Select((m, i) => (m, i)).ToDictionary(x => x.m, x => x.i);
            foreach (var t in g) foreach (var v in new[] { t.a, t.b, t.c }) { if (!at.TryGetValue(v, out int i)) { at[v] = i = vs.Count; vs.Add(v); } ix[slot[t.mat]].Add(i); }
            var m = new Mesh { name = name, indexFormat = vs.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            m.SetVertexBufferParams(vs.Count, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4));
            sbyte S(float f) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1, 1) * 127); m.SetVertexBufferData(vs.Select(v => new Corner32 { p = v.p, nx = S(v.n.x), ny = S(v.n.y), nz = S(v.n.z), c = v.c, uv = v.uv, slice = v.slice, shine = v.shine, part = v.part }).ToArray(), 0, 0, vs.Count);
            m.subMeshCount = used.Count; for (int s = 0; s < used.Count; s++) m.SetTriangles(ix[s], s); m.RecalculateBounds(); MeshUtility.Optimize(m);
            if (!readable) { var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            return m;
        }

        // ---------------------------------------------------------------- one type

        internal static void NewSurfaces(string materialFolder, bool remake) { _sources = null; _newMats = new Dictionary<Material, Material>(); _newMatFolder = materialFolder; _sheets = null; _sheetW = null; _remake = remake; _newSource = null; }
        internal static void NewDone() { _sources = null; _sheets = null; }
        static string _newSource;
        static string NewStamp(P.Contracts cs, string design)
        {
            string Sha(string p) { p = Path.Combine(WorldGenMap.ProjectRoot, p); return File.Exists(p) ? WorldGen.Sha(File.ReadAllBytes(p)) : "-"; } var c = cs.ByDesign[design]; string model = SetModel(c);
            _newSource ??= Sha("Assets/Scripts/Editor/FPSKitKesarNew.cs") + Sha(StreetSetScene.ScenePath); return WorldGen.Sha(System.Text.Encoding.UTF8.GetBytes(_newSource + Sha($"{StreetSetScene.Folder}Meshes/{model}.asset") + Sha($"{StreetSetScene.Source}{model}.json") + Sha(WorldBuildings.PrefabFor(cs, design)) + c.hash));
        }
        internal static string NewKey(string design, IEnumerable<string> removed) => design.Replace("design.", "").Replace('.', '_') + string.Concat(removed.OrderBy(s => s, StringComparer.Ordinal).Select(s => "_no-" + s.Replace(' ', '-')));

        internal static KesarMade MakeNewDesign(P.Contracts cs, string design, string[] removed, string folder)
        {
            var c = cs.ByDesign[design]; string key = NewKey(design, removed), dir = $"{folder}/{key}"; Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir)); var res = new KesarMade { key = key, prefab = dir + ".prefab" };
            string stamp = NewStamp(cs, design), ap = dir + ".asset"; var kd = AssetDatabase.LoadAssetAtPath<KesarDesign>(ap);
            if (!_remake && kd && kd.madeFrom == stamp && kd.near && kd.far && kd.full && kd.street && kd.beyond && AssetDatabase.LoadAssetAtPath<GameObject>(res.prefab)) { res.design = kd; res.near = Count(kd.near); res.far = Count(kd.far); res.ok = true; return res; }
            ReadStreet(cs); if (!_sources.TryGetValue(SetModel(c), out var s)) throw new Exception("the approved street has no " + SetModel(c));
            int tiles = s.mats.FindIndex(m => IsArray(m) && m.name.Contains("Tiles")); var problems = new List<string>();

            // ---- roof parts this copy leaves out (WORLD-003). The tank stands on the stair head room: without that, it stands on the closed stair opening
            Cut cut = null;
            if (removed.Length > 0)
            {
                cut = new Cut(); var tank = new List<Bounds>(); float roof = s.levels[s.levels.Length - 1]; var orig = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuildings.PrefabFor(cs, design))); orig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var r in orig.GetComponentsInChildren<Renderer>(true).Where(r => { for (var t = r.transform; t && t != orig.transform; t = t.parent) if (t.name.ToLowerInvariant().Contains("water_tank")) return true; return false; })) { var b = r.bounds; b.Expand(0.5f); b.SetMinMax(new Vector3(b.min.x, b.min.y + 0.22f, b.min.z), b.max); tank.Add(b); }
                UnityEngine.Object.DestroyImmediate(orig); bool noTank = removed.Contains("water tank"), noCabin = removed.Contains("stair head room"); foreach (var x in removed) if (x != "water tank" && x != "stair head room") problems.Add("cannot leave out " + x);
                if (tank.Count == 0) problems.Add("no water tank found in the model"); else if (noTank) cut.gone.AddRange(tank);
                if (noCabin)
                {
                    float seat = tank.Count > 0 ? tank.Min(b => b.min.y) : roof + 2.8f; var cabins = s.rooms.Where(r => r.kind == "stair" && Mathf.Abs(r.z - roof) < 0.06f).ToList(); if (cabins.Count == 0) problems.Add("no stair head room in the plan");
                    foreach (var r in cabins) { var b = new Bounds(); b.SetMinMax(new Vector3(-r.rect[2] - 0.4f, roof + 0.03f, -r.rect[3] - 0.4f), new Vector3(-r.rect[0] + 0.4f, seat + 2.6f, -r.rect[1] + 0.4f)); cut.gone.Add(b); var lid = new Bounds(); lid.SetMinMax(new Vector3(-r.rect[2] - 0.02f, roof - 0.14f, -r.rect[3] - 0.02f), new Vector3(-r.rect[0] + 0.02f, roof + 0.1f, -r.rect[1] + 0.02f)); var under = new Geo(); AddBox(under, lid, new Color32(255, 255, 255, 0), tiles, 15, s.own ? (byte)0 : (byte)14, s.own ? (byte)0 : (byte)KesarPaint.Roof); cut.lid.AddRange(under); foreach (var t in under.Take(2)) cut.lid.Add(Below(t, roof - 0.14f)); }
                    if (!noTank) { cut.tank = tank; cut.lower = seat + 0.03f - (roof + 0.1f); }
                }
                static Tri3 Below(Tri3 t, float y) { Vtx F(Vtx v) { v.p.y = y; v.n = Vector3.down; return v; } return new Tri3 { a = F(t.a), b = F(t.c), c = F(t.b), mat = t.mat }; }
            }
            Geo Ready(Geo g, bool lid = false) { var o = CutOut(g, cut); if (lid && cut != null) o = new Geo(o.Concat(cut.lid)); return Trim(o, c); }
            var leaves = s.leaves.Select((l, i) => (l, i)).Where(x => { if (cut == null) return true; var b = Centre(x.l); return !cut.gone.Any(g => g.Contains(b)); }).ToList(); Vector3 Centre(LeafSrc l) { var m = Pose(s, l, false); var v = Vector3.zero; foreach (var t in l.geo) v += (t.a.p + t.b.p + t.c.p) / 3; return l.geo.Count > 0 ? m.MultiplyPoint3x4(v / l.geo.Count) : m.GetPosition(); }
            Geo outside = Ready(s.outside, true), things = Ready(s.things), inside = Ready(s.inside), lod1 = Ready(s.lod1, true), lod2 = Ready(s.lod2, true); var mats = s.mats.Select(m => NewMat(m, _newMatFolder)).ToList(); Material[] Of(List<int> u) => u.Select(i => mats[i]).ToArray();
            Geo Posed(LeafSrc l) { var m = Pose(s, l, !l.startsShut); var o = new Geo(); bool flip = m.determinant < 0; var nm = m.inverse.transpose; Vtx F(Vtx v) { v.p = m.MultiplyPoint3x4(v.p); v.n = nm.MultiplyVector(v.n).normalized; return v; } foreach (var t in l.geo) o.Add(new Tri3 { a = F(t.a), b = F(flip ? t.c : t.b), c = F(flip ? t.b : t.c), mat = t.mat }); return o; }

            // ---- drawn at a distance
            var whole = new Geo(outside.Concat(things)); foreach (var (l, _) in leaves.Where(x => x.l.outside)) whole.AddRange(Posed(l)); whole = Darkened(whole, s, tiles, cut);
            var street = Keep(Build(whole, "street", s.mats, out var um, false), dir + "/street.asset"); var streetMats = Of(um); var near = Keep(Build(Darkened(lod1, s, tiles, cut), "near", s.mats, out um, false), dir + "/near.asset"); var nearMats = Of(um); lod2 = Panes(lod2, s, tiles); var beyond = Keep(Build(lod2, "beyond", s.mats, out um, false), dir + "/beyond.asset"); var beyondMats = Of(um);
            var block = BlockOf(lod2, s, tiles, out float kept); var far = Keep(Build(block, "far", s.mats, out um, true), dir + "/far.asset"); res.near = Count(near); res.far = block.Count; if (um.Count != 1 || um[0] != tiles) problems.Add("the block version needs more than one material"); if (kept < 0.75f) problems.Add($"the block version keeps only {kept:P0} of the building's surface");

            // ---- solid: what stands still as one mesh; shut doors as another
            // a gateway the model leaves narrower than 0.9 m (0.70 m between the Two-Bed House's gate pillars) is that wide in the collision alone: the walking
            // map's 0.3 m people with its own grain lose anything tighter
            // and a wall that leans a hand over its plot's line (compound walls, 0.12 m) ends at the line there, or it closes the 1 m passages between plots
            bool gates = true; Vector3 Wider(Vector3 v) { for (int i = 0; i + 1 < c.entrances.Count; i += 2) { float ex = -(float)c.entrances[i], ez = -(float)c.entrances[i + 1], off = v.x - ex; if (Mathf.Abs(v.z - ez) < 0.25f && v.y > -0.05f && v.y < 2.2f && Mathf.Abs(off) > 0.25f && Mathf.Abs(off) < 0.45f) v.x = ex + 0.45f * Mathf.Sign(off); } v.x = Within(v.x, -(float)c.plotX1, -(float)c.plotX0); v.z = Within(v.z, -(float)c.plotY1, -(float)c.plotY0); return v; }
            float Within(float at, float lo, float hi) => at < lo && at > lo - 0.2f ? lo : at > hi && at < hi + 0.2f ? hi : at;
            var sv = new List<Vector3>(); var si = new List<int>(); for (int i = 0; i < s.solidT.Length; i += 3) { var t = new Tri3 { a = new Vtx { p = s.solidV[s.solidT[i]] }, b = new Vtx { p = s.solidV[s.solidT[i + 1]] }, c = new Vtx { p = s.solidV[s.solidT[i + 2]] } }; if (cut != null && !Cuts(cut, ref t)) continue; Corner(t); }
            if (cut != null) foreach (var t in cut.lid) Corner(t); void Corner(Tri3 t) { foreach (var v in new[] { t.a, t.b, t.c }) { var at = gates ? Wider(v.p) : v.p; if (!_weld.TryGetValue(at, out int k)) { _weld[at] = k = sv.Count; sv.Add(at); } si.Add(k); } }
            Mesh Solid(string name) { var m = new Mesh { name = name, indexFormat = sv.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; m.SetVertices(sv); m.SetTriangles(si, 0); m.RecalculateBounds(); m = Keep(m, $"{dir}/{name.Replace(' ', '_')}.asset"); _weld.Clear(); sv.Clear(); si.Clear(); return m; }
            res.collision = si.Count / 3; var solid = Solid("collision"); gates = false; foreach (var (l, _) in leaves.Where(x => x.l.kind != InspectionDoor.Kind.Seat && !x.l.name.Contains("_cab_") && !x.l.name.Contains("_drawer_"))) { var m = Pose(s, l, false); foreach (var t0 in l.geo) { var t = t0; t.a.p = m.MultiplyPoint3x4(t.a.p); t.b.p = m.MultiplyPoint3x4(t.b.p); t.c.p = m.MultiplyPoint3x4(t.c.p); Corner(t); } } int st = si.Count / 3; var shut = Solid("doors shut");

            // ---- the full version
            var root = new GameObject(key + " (full)"); MeshRenderer Put(Transform on, string name, Mesh m, Material[] ms, ShadowCastingMode cast) { var o = new GameObject(name); o.transform.SetParent(on, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; r.shadowCastingMode = cast; return r; }
            outside = new Geo(outside.Concat(things)); var mesh = Keep(Build(outside, "outside", s.mats, out um, false), dir + "/outside.asset"); Put(root.transform, "outside", mesh, Of(um), ShadowCastingMode.On); int draws = um.Count; mesh = Keep(Build(inside, "inside", s.mats, out um, false), dir + "/inside.asset"); Put(root.transform, "inside", mesh, Of(um), ShadowCastingMode.Off); draws += um.Count;
            var kl = root.AddComponent<KesarLeaves>(); var made = new Dictionary<int, (GameObject go, int index)>(); string leafBox = dir + "/leaves.asset"; AssetDatabase.DeleteAsset(leafBox); var box = new Mesh { name = "leaves" }; AssetDatabase.CreateAsset(box, leafBox); var packs = new[] { new Geo(), new Geo() }; var ranges = new List<(KesarLeaves.Leaf leaf, int pack, Dictionary<int, (int, int)> at)>(); var counts = new[] { new Dictionary<int, int>(), new Dictionary<int, int>() };
            foreach (var (l, i) in leaves.OrderBy(x => x.l.on < 0 ? 0 : 1))
            {
                if (l.geo.Count == 0) { problems.Add("nothing to see on " + l.name); continue; } if (l.on >= 0 && !made.ContainsKey(l.on)) { problems.Add($"{l.name} hangs on a door that is not there"); continue; }
                var g = new GameObject(l.name); g.transform.SetParent(l.on >= 0 ? made[l.on].go.transform : root.transform, false); g.transform.SetLocalPositionAndRotation(l.startsShut ? l.shutAt : l.openAt, l.startsShut ? l.shutRot : l.openRot); if (!l.startsShut) g.transform.localScale = l.openScale;
                var d = g.AddComponent<InspectionDoor>(); d.kind = l.kind; d.localPose = true; d.closedPosition = l.shutAt; d.closedRotation = l.shutRot; d.openPosition = l.openAt; d.openRotation = l.openRot; d.openScale = l.openScale; d.startsShut = l.startsShut; d.locked = l.locked; d.lockedLabel = l.label; d.seconds = l.seconds;
                var lm = Build(l.geo, l.name, s.mats, out um, true); AssetDatabase.AddObjectToAsset(lm, box); g.AddComponent<MeshFilter>().sharedMesh = lm; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = Of(um); r.shadowCastingMode = l.outside ? ShadowCastingMode.On : ShadowCastingMode.Off; g.AddComponent<MeshCollider>().sharedMesh = lm;
                int pk = l.outside ? 0 : 1; var leaf = new KesarLeaves.Leaf { door = d, own = r, on = l.on >= 0 ? made[l.on].index : -1, restsOpen = !l.startsShut, pack = pk }; made[i] = (g, kl.leaves.Count); kl.leaves.Add(leaf); var posed = Posed(l); var at = new Dictionary<int, (int, int)>(); foreach (var q in posed.GroupBy(t => t.mat)) { counts[pk].TryGetValue(q.Key, out int from); at[q.Key] = (from, q.Count() * 3); counts[pk][q.Key] = from + q.Count() * 3; } packs[pk].AddRange(posed); ranges.Add((leaf, pk, at));
            }
            var filters = new List<MeshFilter>(); for (int pk = 0; pk < 2; pk++)
            {
                if (packs[pk].Count == 0) { packs[pk] = null; continue; } var m = BuildOrdered(packs[pk], pk == 0 ? "doors outside" : "doors inside", out um); m = Keep(m, $"{dir}/{m.name.Replace(' ', '_')}.asset"); var r = Put(root.transform, m.name, m, Of(um), pk == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off); draws += um.Count; int index = filters.Count; filters.Add(r.GetComponent<MeshFilter>()); var u2 = um;
                foreach (var (leaf, p, at) in ranges.Where(x => x.pack == pk)) { leaf.pack = index; leaf.start = u2.Select(k => at.TryGetValue(k, out var a) ? a.Item1 : 0).ToArray(); leaf.count = u2.Select(k => at.TryGetValue(k, out var a) ? a.Item2 : 0).ToArray(); }
            }
            kl.packs = filters.ToArray(); res.full = outside.Count + inside.Count + packs.Where(p => p != null).Sum(p => p.Count); res.drawsFull = draws; var full = PrefabUtility.SaveAsPrefabAsset(root, dir + "_full.prefab"); UnityEngine.Object.DestroyImmediate(root); EditorUtility.SetDirty(box);

            // every door, cupboard and store of the design's contract is there under its own name (WORLD-005, WORLD-007)
            var names = new HashSet<string>(leaves.Select(x => x.l.name)); var lost = c.doors.Concat(c.storage).Distinct().Where(n => !names.Contains(n)).ToList(); res.lost = lost; if (cut == null && lost.Count > 0) (s.own ? res.notes : problems).Add($"{lost.Count} of the contract's parts missing: {string.Join(", ", lost.Take(6))}");

            // ---- the type and the object the tiles copy
            if (!kd) AssetDatabase.CreateAsset(kd = ScriptableObject.CreateInstance<KesarDesign>(), ap);
            kd.design = design; kd.title = string.IsNullOrEmpty(c.name) ? design : c.name; kd.without = removed; kd.street = street; kd.streetMaterials = streetMats; kd.near = near; kd.nearMaterials = nearMats; kd.beyond = beyond; kd.beyondMaterials = beyondMats; kd.far = far; kd.full = full;
            kd.plotMin = new Vector2((float)-c.plotX1, (float)-c.plotY1); kd.plotMax = new Vector2((float)-c.plotX0, (float)-c.plotY0); kd.height = near.bounds.max.y; kd.entrances = Enumerable.Range(0, c.entrances.Count / 2).Select(i => new Vector3(-(float)c.entrances[2 * i], 0, -(float)c.entrances[2 * i + 1])).ToArray();
            kd.closed = design.Contains(".closed"); kd.trades = design.StartsWith("design.D.") && !kd.closed; EditorUtility.SetDirty(kd);
            var tile = new GameObject(key); tile.AddComponent<MeshFilter>().sharedMesh = near; tile.AddComponent<MeshRenderer>().sharedMaterials = nearMats; var kb = tile.AddComponent<KesarBuilding>(); kb.design = kd; var cg = new GameObject("collision"); cg.transform.SetParent(tile.transform, false); cg.AddComponent<MeshCollider>().sharedMesh = solid;
            var dg = new GameObject("Door_leaves (shut)"); dg.transform.SetParent(tile.transform, false); var dc = dg.AddComponent<MeshCollider>(); dc.sharedMesh = shut; kb.leaves = dc; PrefabUtility.SaveAsPrefabAsset(tile, res.prefab); UnityEngine.Object.DestroyImmediate(tile); AssetDatabase.SaveAssets();
            res.design = AssetDatabase.LoadAssetAtPath<KesarDesign>(ap); res.ok = problems.Count == 0; res.missed = problems; res.design.madeFrom = res.ok ? stamp : ""; EditorUtility.SetDirty(res.design); AssetDatabase.SaveAssets();
            res.line = $"{key}\tfull {res.full} triangles, {draws} draws\toutside {whole.Count}, {streetMats.Length}\tnear {res.near}, {nearMats.Length}\tsimple {lod2.Count}, {beyondMats.Length}\tblock {block.Count} ({kept:P0} of the surface)\tpanes {s.panes}\tsolid {res.collision} + doors {st}\t{kl.leaves.Count} doors";
            Debug.Log("[Kesar] new design " + res.line.Replace('\t', ' ') + (cut != null ? $"; left out {string.Join(" and ", removed)}: {cut.dropped} triangles, {cut.straddle} across the edge kept" : "") + (res.notes.Count + problems.Count > 0 ? "; " + string.Join("; ", res.notes.Concat(problems)) : "")); return res;

            // triangles stay in the order given, list by list, so each door knows its stretch
            Mesh BuildOrdered(Geo g, string name, out List<int> used)
            {
                used = g.Select(t => t.mat).Distinct().OrderBy(i => i).ToList(); var vs = new List<Vtx>(); var at = new Dictionary<Vtx, int>(); var ix = used.ToDictionary(k => k, _ => new List<int>()); foreach (var t in g) foreach (var v in new[] { t.a, t.b, t.c }) { if (!at.TryGetValue(v, out int i)) { at[v] = i = vs.Count; vs.Add(v); } ix[t.mat].Add(i); }
                var m = new Mesh { name = name, indexFormat = vs.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; m.SetVertices(vs.Select(v => v.p).ToList()); m.SetNormals(vs.Select(v => v.n).ToList()); m.SetColors(vs.Select(v => v.c).ToList()); m.SetUVs(0, vs.Select(v => v.uv).ToList()); m.SetUVs(1, vs.Select(v => new Vector4(v.slice / 255f, v.shine / 255f, v.part / 255f, 0)).ToList());
                m.subMeshCount = used.Count; for (int k = 0; k < used.Count; k++) m.SetTriangles(ix[used[k]], k); m.RecalculateBounds(); return m;
            }
        }
        static readonly Dictionary<Vector3, int> _weld = new Dictionary<Vector3, int>();
        static int Count(Mesh m) { long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s); return (int)(n / 3); }

        /// <summary>Where a leaf stands in the building, shut or open; what it hangs on is at its own start.</summary>
        static Matrix4x4 Pose(Source22 s, LeafSrc l, bool open)
        {
            var m = Matrix4x4.TRS(open ? l.openAt : l.shutAt, open ? l.openRot : l.shutRot, open ? l.openScale : Vector3.one); if (l.on < 0) return m; var up = s.leaves[l.on]; return Pose(s, up, !up.startsShut) * m;
        }
    }
}
#endif
