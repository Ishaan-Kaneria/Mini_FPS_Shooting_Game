#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using P = FPSKit.EditorTools.WorldGenPlacements;
using D = FPSKit.EditorTools.FPSKitDPilot;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The optimiser (FP1.1). Order of work, so the look is kept as long as possible:
    /// 1. every opaque material becomes a slice, a tint and a gloss in the mesh (one shared material, <c>FPSKit/BuildingArray</c>);
    ///    the shop label atlas keeps its own material so the labels stay sharp, and glass stays glass;
    /// 2. what does not open is merged (exterior, interior); what opens keeps its own object, mesh by mesh;
    /// 3. triangles no one can see from any standing place, the street or the neighbours' roofs are dropped;
    /// 4. only if still over budget: loose objects lose their least visible detail first (<see cref="FPSKitFp1Simplify"/>), each
    ///    listed with how far its surface moved; nothing is replaced by a box, and structure is never simplified.
    /// Named parts (WORLD-005/007), colliders and movers stay exactly as they were.
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        const int Slice = 512, Columns = 16, ViewLayer = 31;
        /// <summary>Draws one building at full detail may cost in its worst single view (provisional): the Low phone's 110 for
        /// buildings less the 55 of a typical street view (wm_fp1_frame.py).</summary>
        const int DrawBudget = 55;

        [Serializable] public class Result { public string id, name, status, detail; }
        [Serializable] public class Row
        {
            public string design, prefab; public int copies;
            public int extBefore, intBefore, moverBefore, extAfter, intAfter, moverAfter, extBudget, intBudget;
            public int renderersBefore, renderersAfter, drawsBefore, drawsAfter, streetBefore, streetAfter, insideBefore, insideAfter, materialsBefore, materialsAfter;
            public int neverSeen, rearStock, stacksJoined, simplified, lod1, lod2, standin, objectsBefore, objectsAfter, viewpoints; public float largestMoveMm, pictureDifferencePct, worstPictureDifferencePct;
            public bool ok, standInOnly; public List<string> changes = new List<string>();
        }
        [Serializable] public class Report { public string utc, set; public int passed, failed; public List<Result> results = new List<Result>(); public List<Row> rows = new List<Row>(); public List<string> notes = new List<string>(); }
        static Report _r;
        static void Check(string id, string name, bool pass, string detail)
        {
            _r.results.Add(new Result { id = id, name = name, status = pass ? "PASS" : "FAIL", detail = detail }); if (pass) _r.passed++; else _r.failed++;
            Debug.Log($"[FP1B] {(pass ? "PASS" : "FAIL")} {id} {name} ({detail})");
        }
        static void Note(string s) { _r.notes.Add(s); Debug.Log("[FP1B] " + s); }

        public static int Verify(string set, params string[] designs)
        {
            _r = new Report { utc = DateTime.UtcNow.ToString("o"), set = set };
            try
            {
                var cs = P.LoadContracts();
                Surfaces(cs);
                if (designs.Length == 0) designs = cs.ByDesign.Values.Where(c => c.hasModel).Select(c => c.design).OrderBy(d => d == Pharmacy ? 0 : d == FamilyHome ? 1 : d.StartsWith("design.D.") ? 2 : 3).ThenBy(d => d, StringComparer.Ordinal).ToArray();
                foreach (var d in designs)
                {
                    try { if (d.StartsWith("design.D.") || d == FamilyHome) One(cs, cs.ByDesign[d]); else StandIn(cs, cs.ByDesign[d]); }
                    catch (Exception e) { Check("FB-RUN " + d, "ran to the end", false, e.ToString()); }
                    if (d == Pharmacy && !(_r.rows.Count > 0 && _r.rows[0].ok)) { Note("the pharmacy misses its budget: stopped before the other variants (his rule, 2026-12-15)"); break; }
                }
            }
            catch (Exception e) { Check("FB-RUN", "ran to the end", false, e.ToString()); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, $"fp1-buildings-{set}.json"), JsonUtility.ToJson(_r, true));
            Debug.Log($"[FP1B] {_r.passed} passed, {_r.failed} failed");
            return _r.failed == 0 ? 0 : 1;
        }

        // ================================================================== the shared surface

        class Surf { public int slice; public Color avg = Color.white; public Color32[] px; }
        static Dictionary<string, Surf> _surf;       // texture asset path -> slice
        static Material _mat;
        static bool KeepsOwn(Material m) => Tex(m, "_BaseMap") is Texture t && t && Path.GetFileName(AssetDatabase.GetAssetPath(t)).StartsWith("ShopAtlas");
        static bool Clear(Material m) => F(m, "_Surface") > 0.5f || m.renderQueue >= 3000;

        /// <summary>One texture array for every design in use: each distinct picture once (same bytes, same slice), slice 0 white.</summary>
        static void Surfaces(P.Contracts cs, bool keep = false)
        {
            if (!keep) AssetDatabase.DeleteAsset(Folder); Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, Folder)); AssetDatabase.Refresh();
            _surf = new Dictionary<string, Surf>(); var byHash = new Dictionary<string, Surf>(); var sheet = new List<Color32[]>();
            sheet.Add(Enumerable.Repeat(new Color32(255, 255, 255, 255), Slice * Slice).ToArray());
            var paths = cs.ByDesign.Values.Where(c => c.hasModel).Select(c => WorldBuildings.PrefabFor(cs, c.design))
                .SelectMany(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials)
                .Where(m => m && !KeepsOwn(m) && Tex(m, "_BaseMap")).Select(m => AssetDatabase.GetAssetPath(Tex(m, "_BaseMap"))).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            foreach (var p in paths)
            {
                var bytes = File.ReadAllBytes(Path.Combine(WorldGenMap.ProjectRoot, p)); string h = WorldGen.Sha(bytes);
                if (!byHash.TryGetValue(h, out var s))
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!t.LoadImage(bytes)) throw new Exception("cannot read " + p);
                    var px = Fit(t.GetPixels32(), t.width, t.height, Slice); UnityEngine.Object.DestroyImmediate(t);
                    long r = 0, g = 0, b = 0; foreach (var c in px) { r += c.r; g += c.g; b += c.b; }
                    s = byHash[h] = new Surf { slice = sheet.Count, px = px, avg = new Color(r / 255f / px.Length, g / 255f / px.Length, b / 255f / px.Length) }; sheet.Add(px);
                }
                _surf[p] = s;
            }
            if (keep) { _mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/BuildingSurface.mat"); if (!_mat) throw new Exception("no BuildingSurface.mat: run VerifyFp1Buildings first"); return; }
            int rows = (sheet.Count + Columns - 1) / Columns;
            if (sheet.Count > 256) throw new Exception($"{sheet.Count} surfaces: more than the 256 layers every phone supports");
            var tex = new Texture2D(Slice * Columns, Slice * rows, TextureFormat.RGB24, false);
            for (int i = 0; i < sheet.Count; i++) tex.SetPixels32((i % Columns) * Slice, (rows - 1 - i / Columns) * Slice, Slice, Slice, sheet[i]);
            string png = Folder + "/BuildingSurfaces.png"; File.WriteAllBytes(Path.Combine(WorldGenMap.ProjectRoot, png), tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
            st.textureShape = TextureImporterShape.Texture2DArray; st.flipbookColumns = Columns; st.flipbookRows = rows; st.npotScale = TextureImporterNPOTScale.None; st.mipmapEnabled = true; st.sRGBTexture = true; st.wrapMode = TextureWrapMode.Repeat; st.aniso = 2; st.readable = false;
            ti.SetTextureSettings(st); ti.maxTextureSize = Slice * Columns; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = Slice * Columns / 2, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
            var arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(png);
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/World/BuildingArray.shader");
            _mat = new Material(sh) { name = "BuildingSurface", enableInstancing = true }; _mat.SetTexture("_Surfaces", arr); AssetDatabase.CreateAsset(_mat, Folder + "/BuildingSurface.mat");
            Check("FB-01", "One shared surface array: every distinct texture once, slices in order, the shader compiles", arr && arr.depth >= sheet.Count && arr.width == Slice && !ShaderUtil.ShaderHasError(sh),
                  $"{paths.Count} texture files are {sheet.Count - 1} distinct pictures; array {(arr ? $"{arr.width} x {arr.height} x {arr.depth}" : "missing")}, {(arr ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(arr) >> 20 : 0)} MB here; shader messages {ShaderUtil.GetShaderMessageCount(sh)}");
        }

        static Color32[] Fit(Color32[] src, int w, int h, int n)
        {
            if (w == n && h == n) return src;
            var o = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int x0 = x * w / n, x1 = Math.Max(x0 + 1, (x + 1) * w / n), y0 = y * h / n, y1 = Math.Max(y0 + 1, (y + 1) * h / n), r = 0, g = 0, b = 0, k = 0;
                    for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { var c = src[j * w + i]; r += c.r; g += c.g; b += c.b; k++; }
                    o[y * n + x] = new Color32((byte)(r / k), (byte)(g / k), (byte)(b / k), 255);
                }
            return o;
        }

        static Color Avg(Material m)
        {
            var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.gray; var t = Tex(m, "_BaseMap");
            if (t && _surf.TryGetValue(AssetDatabase.GetAssetPath(t), out var s)) c *= s.avg; c.a = 1; return c;
        }

        // ================================================================== geometry

        class Piece { public Material mat; public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public int Tris => t.Count / 3; }
        class Obj { public string name; public bool outside, structure; public List<Piece> pieces = new List<Piece>(); public int Tris => pieces.Sum(p => p.Tris); }

        /// <summary>A renderer's mesh in another space, one piece per material; mirrored parts keep facing outwards.</summary>
        static Obj Read(MeshRenderer r, Matrix4x4 w2space)
        {
            var o = new Obj { name = r.name }; var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) return o;
            var l2s = w2space * r.transform.localToWorldMatrix; var nm = l2s.inverse.transpose; bool flip = l2s.determinant < 0;
            var pos = m.vertices; var nor = m.normals; var uv = m.uv; var ms = r.sharedMaterials;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var mat = ms.Length > 0 ? ms[Math.Min(s, ms.Length - 1)] : null; if (!mat || m.GetTopology(s) != MeshTopology.Triangles) continue;
                var p = o.pieces.FirstOrDefault(x => x.mat == mat); if (p == null) o.pieces.Add(p = new Piece { mat = mat });
                var sc = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one; var of = mat.HasProperty("_BaseMap") ? mat.GetTextureOffset("_BaseMap") : Vector2.zero;
                var map = new Dictionary<int, int>(); var tri = m.GetTriangles(s);
                for (int k = 0; k + 2 < tri.Length; k += 3)
                    for (int q = 0; q < 3; q++)
                    {
                        int i = tri[k + (flip ? 2 - q : q)];
                        if (!map.TryGetValue(i, out int j))
                        {
                            map[i] = j = p.v.Count; p.v.Add(l2s.MultiplyPoint3x4(pos[i])); p.n.Add(nor.Length == pos.Length ? nm.MultiplyVector(nor[i]).normalized : Vector3.up);
                            p.uv.Add(uv.Length == pos.Length ? Vector2.Scale(uv[i], sc) + of : Vector2.zero);
                        }
                        p.t.Add(j);
                    }
            }
            return o;
        }

        /// <summary>Pieces to one mesh: the shared surface, then the label atlas, then glass, each only if present.</summary>
        static (Mesh mesh, Material[] mats) Build(IEnumerable<Obj> objs, string name)
        {
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector4>(); var C = new List<Color32>(); var subs = new List<(Material m, List<int> t)>();
            foreach (var g in objs.SelectMany(o => o.pieces).Where(p => p.t.Count > 0).GroupBy(p => Clear(p.mat) ? 2 : KeepsOwn(p.mat) ? 1 : 0).OrderBy(g => g.Key))
                foreach (var h in g.GroupBy(p => g.Key == 0 ? _mat : g.Key == 1 ? Atlas(p.mat) : p.mat))
                {
                    var t = new List<int>();
                    foreach (var p in h)
                    {
                        float smooth = F(p.mat, "_Smoothness"), metal = F(p.mat, "_Metallic"); int slice = 0; var c = p.mat.HasProperty("_BaseColor") ? p.mat.GetColor("_BaseColor") : Color.gray;
                        if (g.Key == 0 && Tex(p.mat, "_BaseMap")) slice = _surf[AssetDatabase.GetAssetPath(Tex(p.mat, "_BaseMap"))].slice;
                        var col = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), metal);
                        var map = new Dictionary<int, int>();
                        foreach (int i in p.t)
                        {
                            if (!map.TryGetValue(i, out int j)) { map[i] = j = V.Count; V.Add(p.v[i]); N.Add(p.n[i]); U.Add(new Vector4(p.uv[i].x, p.uv[i].y, slice, smooth)); C.Add(col); }
                            t.Add(j);
                        }
                    }
                    subs.Add((h.Key, t));
                }
            var m = new Mesh { name = name, indexFormat = V.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetColors(C); m.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s].t, s);
            m.RecalculateBounds(); MeshUtility.Optimize(m);
            return (m, subs.Select(s => s.m).ToArray());
        }

        static readonly Dictionary<string, Material> _atlases = new Dictionary<string, Material>();
        /// <summary>The shop label atlas: one material per distinct picture, shared by every design that uses it.</summary>
        static Material Atlas(Material m)
        {
            string h = WorldGen.Sha(File.ReadAllBytes(Path.Combine(WorldGenMap.ProjectRoot, AssetDatabase.GetAssetPath(Tex(m, "_BaseMap"))))).Substring(0, 8);
            if (_atlases.TryGetValue(h, out var a) && a) return a;
            _atlases[h] = a = new Material(m) { name = "ShopLabels_" + h }; AssetDatabase.CreateAsset(a, $"{Folder}/{a.name}.mat"); return a;
        }

        // ================================================================== what can be seen

        static List<Vector3> Standing(GameObject go, P.Contract c)
        {
            foreach (var d in go.GetComponentsInChildren<InspectionDoor>(true)) foreach (var k in d.GetComponentsInChildren<Collider>(true)) k.enabled = false;   // doors may stand open
            Physics.SyncTransforms();
            var l = new List<Vector3>(); float x0 = (float)-c.plotX1, x1 = (float)-c.plotX0, z0 = (float)-c.plotY1, z1 = (float)-c.plotY0;
            for (float x = x0 + 0.2f; x < x1; x += 0.5f)
                for (float z = z0 + 0.2f; z < z1; z += 0.5f)
                    for (float y = 20f; y > -1f;)
                    {
                        if (!Physics.Raycast(new Vector3(x, y, z), Vector3.down, out var h, y + 1f, ~0, QueryTriggerInteraction.Ignore)) break;
                        y = h.point.y - 0.05f;
                        if (h.normal.y > 0.7f && !Physics.CheckCapsule(h.point + Vector3.up * 0.4f, h.point + Vector3.up * 1.45f, 0.15f, ~0, QueryTriggerInteraction.Ignore)) l.Add(h.point);
                    }
            return l;
        }

        static List<Vector3> Eyes(List<Vector3> stand, P.Contract c)
        {
            var l = new List<Vector3>(); foreach (var s in stand) { l.Add(s + Vector3.up * 1.65f); l.Add(s + Vector3.up * 1.0f); l.Add(s + Vector3.up * 0.45f); }
            float x0 = (float)-c.plotX1, x1 = (float)-c.plotX0, z0 = (float)-c.plotY1, z1 = (float)-c.plotY0;
            foreach (float d in new[] { 0.6f, 1.5f, 3.5f, 8f, 16f })
                foreach (float y in new[] { 0.6f, 1.65f, 5f, 9.5f })
                {
                    for (float x = x0 - d; x <= x1 + d; x += 1.5f) { l.Add(new Vector3(x, y, z0 - d)); l.Add(new Vector3(x, y, z1 + d)); }
                    for (float z = z0 - d; z <= z1 + d; z += 1.5f) { l.Add(new Vector3(x0 - d, y, z)); l.Add(new Vector3(x1 + d, y, z)); }
                }
            return l;
        }

        static GameObject Solid(List<Obj> objs, out List<(Piece p, int k)> index)
        {
            index = new List<(Piece, int)>(); var v = new List<Vector3>(); var t = new List<int>();
            foreach (var p in objs.SelectMany(o => o.pieces).Where(p => !Clear(p.mat)))
                for (int k = 0; k + 2 < p.t.Count; k += 3) { for (int q = 0; q < 3; q++) { t.Add(v.Count); v.Add(p.v[p.t[k + q]]); } index.Add((p, k)); }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0);
            var g = new GameObject("view solid") { layer = ViewLayer }; var mc = g.AddComponent<MeshCollider>(); mc.cookingOptions = MeshColliderCookingOptions.UseFastMidphase; mc.sharedMesh = m;
            Physics.SyncTransforms(); return g;
        }

        static RaycastHit[] Cast(List<RaycastCommand> cmds)
        {
            using var a = new NativeArray<RaycastCommand>(cmds.ToArray(), Allocator.TempJob); using var h = new NativeArray<RaycastHit>(cmds.Count, Allocator.TempJob);
            RaycastCommand.ScheduleBatch(a, h, 256, 1).Complete(); return h.ToArray();
        }

        /// <summary>Drops triangles that no eye point sees on any of seven points. Faces over 0.15 m2 always stay.</summary>
        static int DropUnseen(List<Obj> objs, List<Vector3> eyes)
        {
            var solid = Solid(objs, out _); var qp = new QueryParameters(1 << ViewLayer, false, QueryTriggerInteraction.Ignore, false);
            var tris = new List<(Piece p, int k, Vector3 n, Vector3[] s)>(); var seen = new HashSet<(Piece, int)>(); int all = 0;
            foreach (var p in objs.SelectMany(o => o.pieces))
                for (int k = 0; k + 2 < p.t.Count; k += 3)
                {
                    all++; Vector3 a = p.v[p.t[k]], b = p.v[p.t[k + 1]], c = p.v[p.t[k + 2]]; var cr = Vector3.Cross(b - a, c - a);
                    if (cr.magnitude * 0.5f > 0.15f || cr.sqrMagnitude < 1e-14f) { if (cr.sqrMagnitude >= 1e-14f) seen.Add((p, k)); continue; }
                    var m = (a + b + c) / 3f; var n = cr.normalized; var off = n * 0.004f;
                    tris.Add((p, k, n, new[] { m, Vector3.Lerp(m, a, 0.85f), Vector3.Lerp(m, b, 0.85f), Vector3.Lerp(m, c, 0.85f), Vector3.Lerp(m, (a + b) / 2, 0.85f), Vector3.Lerp(m, (b + c) / 2, 0.85f), Vector3.Lerp(m, (c + a) / 2, 0.85f) }.Select(x => x + off).ToArray()));
                }
            var rnd = new System.Random(7); var order = eyes.OrderBy(_ => rnd.Next()).ToList(); var left = tris;
            for (int e = 0; e < order.Count && left.Count > 0;)
            {
                var cmds = new List<RaycastCommand>(); var who = new List<int>(); int e0 = e;
                for (; e < order.Count && (e == e0 || cmds.Count < 1500000); e++)
                    for (int i = 0; i < left.Count; i++)
                    {
                        var d0 = left[i].s[0] - order[e]; if (Vector3.Dot(d0, left[i].n) >= -0.01f * d0.magnitude) continue;
                        foreach (var s in left[i].s) { var d = s - order[e]; float l = d.magnitude; if (l < 0.05f) continue; cmds.Add(new RaycastCommand(order[e], d / l, qp, l - 0.002f)); who.Add(i); }
                    }
                if (cmds.Count == 0) continue;
                var hits = Cast(cmds); var vis = new HashSet<int>();
                for (int i = 0; i < hits.Length; i++) if (hits[i].distance == 0f && hits[i].colliderEntityId == default) vis.Add(who[i]);
                foreach (int i in vis) seen.Add((left[i].p, left[i].k));
                left = left.Where((_, i) => !vis.Contains(i)).ToList();
            }
            foreach (var p in objs.SelectMany(o => o.pieces))
            { var t = new List<int>(); for (int k = 0; k + 2 < p.t.Count; k += 3) if (seen.Contains((p, k))) { t.Add(p.t[k]); t.Add(p.t[k + 1]); t.Add(p.t[k + 2]); } p.t = t; }
            UnityEngine.Object.DestroyImmediate(solid); return all - seen.Count;
        }

        // ================================================================== into the budget

        static float Area(Piece p) { float a = 0; for (int k = 0; k + 2 < p.t.Count; k += 3) a += Vector3.Cross(p.v[p.t[k + 1]] - p.v[p.t[k]], p.v[p.t[k + 2]] - p.v[p.t[k]]).magnitude * 0.5f; return a; }
        static Bounds Box(Piece p) { var b = new Bounds(p.v[p.t[0]], Vector3.zero); foreach (int i in p.t) b.Encapsulate(p.v[i]); return b; }

        /// <summary>The surface may move this far (metres) in each round: every loose object loses its least visible detail first.</summary>
        static readonly float[] Rounds = { 0.001f, 0.002f, 0.004f, 0.006f, 0.009f, 0.013f, 0.018f, 0.025f, 0.035f };

        static float Simplify(Obj o, float limit, int keep)
        {
            var pts = new List<Vector3>(); var id = new Dictionary<Vector3Int, int>(); var tris = new List<FPSKitFp1Simplify.Tri>();
            int Point(Vector3 p) { var k = Vector3Int.RoundToInt(p * 5000f); if (!id.TryGetValue(k, out int i)) { id[k] = i = pts.Count; pts.Add(p); } return i; }
            for (int n = 0; n < o.pieces.Count; n++)
                for (int k = 0; k + 2 < o.pieces[n].t.Count; k += 3) { var p = o.pieces[n]; tris.Add(new FPSKitFp1Simplify.Tri { a = Point(p.v[p.t[k]]), b = Point(p.v[p.t[k + 1]]), c = Point(p.v[p.t[k + 2]]), piece = n, src = k }); }
            var (left, moved) = FPSKitFp1Simplify.Run(pts, tris, limit, keep); if (left.Count >= tris.Count) return 0;
            var made = o.pieces.Select(p => new Piece { mat = p.mat }).ToList();
            foreach (var t in left)
            {
                var p = o.pieces[t.piece]; var d = made[t.piece]; int i0 = p.t[t.src], i1 = p.t[t.src + 1], i2 = p.t[t.src + 2]; Vector3 a = p.v[i0], e1 = p.v[i1] - a, e2 = p.v[i2] - a; var fn = Vector3.Cross(pts[t.b] - pts[t.a], pts[t.c] - pts[t.a]).normalized;
                float d11 = Vector3.Dot(e1, e1), d12 = Vector3.Dot(e1, e2), d22 = Vector3.Dot(e2, e2), den = d11 * d22 - d12 * d12;
                for (int k = 0; k < 3; k++)
                {
                    var q = pts[t[k]]; int src = k == 0 ? i0 : k == 1 ? i1 : i2; bool same = (q - p.v[src]).sqrMagnitude < 1e-7f; var uv = p.uv[src];
                    if (!same && den > 1e-14f) { float g = Vector3.Dot(q - a, e1), h = Vector3.Dot(q - a, e2); uv = p.uv[i0] + (p.uv[i1] - p.uv[i0]) * ((g * d22 - h * d12) / den) + (p.uv[i2] - p.uv[i0]) * ((h * d11 - g * d12) / den); }   // the triangle's own flat mapping
                    var nn = p.n[src]; if (Vector3.Dot(nn, fn) < 0.3f) nn = fn; d.t.Add(d.v.Count); d.v.Add(q); d.n.Add(nn); d.uv.Add(uv);
                }
            }
            o.pieces = made.Where(p => p.t.Count > 0).ToList(); return moved;
        }

        /// <summary>Shelf stock, only as far as the budget needs: a front item and the ones behind or under it (its "_b1.." rows) become
        /// one item as deep or as tall as the whole row. Loose shapes (bottles) keep the front one and lose the rows behind it.
        /// The slot's named object, its id and its place stay (WORLD-007).</summary>
        static bool JoinStacks(List<Obj> inn, List<MeshRenderer> rs, int budget, Row row)
        {
            var group = inn.Where(o => o.name.StartsWith("PICK_")).GroupBy(o => Regex.Replace(o.name, "_b\\d+$", "")).Where(g => g.Count() > 1).ToList(); if (group.Count == 0) return false; var by = rs.Where(r => r.name.StartsWith("PICK_")).GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());
            var plan = new List<(int save, bool flat, List<Obj> old, Obj made)>();
            foreach (var g in group)
            {
                if (!by.TryGetValue(g.Key, out var fr)) continue; var front = Read(fr, Matrix4x4.identity); var b0 = fr.bounds; var all = b0; float vol = 0; foreach (var o in g) { var b = by[o.name].bounds; all.Encapsulate(b); vol += b.size.x * b.size.y * b.size.z; }
                bool flat = all.size.y < b0.size.y + 0.02f, solid = front.Tris <= 24 && vol > 0.7f * all.size.x * all.size.y * all.size.z;
                if (solid) foreach (var p in front.pieces) for (int i = 0; i < p.v.Count; i++) { var v = p.v[i]; for (int k = 0; k < 3; k++) v[k] = b0.size[k] > 1e-4f ? all.min[k] + (v[k] - b0.min[k]) / b0.size[k] * all.size[k] : v[k]; p.v[i] = v; }
                else if (!flat) continue;
                int now = g.Sum(o => o.Tris); if (now > front.Tris) plan.Add((now - front.Tris, flat, g.ToList(), front));
            }
            int n = 0; foreach (var x in plan.OrderByDescending(x => x.flat).ThenByDescending(x => x.save)) { if (inn.Sum(o => o.Tris) <= budget) break; foreach (var o in x.old) inn.Remove(o); inn.Add(x.made); row.rearStock += x.save; n++; }
            row.stacksJoined = n; if (n > 0) row.changes.Add($"stock: {n} of {group.Count} stacks joined into one item each"); return n > 0;
        }

        static void Fit(List<Obj> objs, int budget, Row row, string where, int from, int to)
        {
            var start = objs.ToDictionary(o => o, o => o.Tris); var worst = new Dictionary<Obj, float>(); int Over() => objs.Sum(o => o.Tris) - budget;
            foreach (float limit in Rounds.Skip(from).Take(to - from))
            {
                if (Over() <= 0) break;
                foreach (var o in objs.Where(o => !o.structure && o.Tris > 12).OrderByDescending(o => o.Tris).ToList())
                { int over = Over(); if (over <= 0) break; float m = Simplify(o, limit, Math.Max(8, o.Tris - over)); if (m > 0) worst[o] = Mathf.Max(m, worst.TryGetValue(o, out var w) ? w : 0); }
            }
            foreach (var o in objs.Where(o => o.Tris < start[o]).OrderByDescending(o => start[o] - o.Tris)) { row.simplified++; float mm = 1000f * (worst.TryGetValue(o, out var w) ? w : 0); row.largestMoveMm = Mathf.Max(row.largestMoveMm, mm); row.changes.Add($"simplified {where} {o.name}: {start[o]} -> {o.Tris}, surface moved at most {mm:F1} mm"); }
            if (Over() <= 0 || to < Rounds.Length) return;
            row.changes.Add($"{where} still {Over()} triangles over the budget: what is left is structure or at the 35 mm limit");
        }

        // ================================================================== the optimised copy of one design

        static (int lod1, int lod2, int ext, int interior, float[] bands, float gate) Budget(string type)
        {
            var txt = File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, "WorldPlan", "layers", "perf.json"));
            var pair = Regex.Match(txt, "\"" + Regex.Escape(type) + "\":\\s*\\[(\\d+),\\s*(\\d+)\\]"); var ext = Regex.Match(txt, "\"" + Regex.Escape(type) + "\":\\s*(\\d+)"); var i = Regex.Match(txt, "\"interior_max\":\\s*(\\d+)");
            var b = Regex.Match(txt, "\"bands_m\":\\s*\\[(\\d+),\\s*(\\d+),\\s*(\\d+)\\]"); var g = Regex.Match(txt, "\"interior_load_radius_m\":\\s*(\\d+)");
            int I(Group x) => int.Parse(x.Value);
            return (I(pair.Groups[1]), I(pair.Groups[2]), I(ext.Groups[1]), I(i.Groups[1]), new float[] { I(b.Groups[1]), I(b.Groups[2]), I(b.Groups[3]) }, I(g.Groups[1]));
        }

        static bool Outside(MeshRenderer r, Bounds shell)
        {
            if (r.name.StartsWith("RF_") || r.name.StartsWith("ST_") || D.OutsideWords.Any(w => r.name.Contains(w))) return true;
            var b = r.bounds; return b.max.x < shell.min.x + 0.05f || b.min.x > shell.max.x - 0.05f || b.max.z < shell.min.z + 0.05f || b.min.z > shell.max.z - 0.05f || b.min.y > shell.max.y - 0.3f;
        }

        static void One(P.Contracts cs, P.Contract c)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string path = WorldBuildings.PrefabFor(cs, c.design), dir = $"{Folder}/{c.design.Replace("design.", "").Replace('.', '_')}", full = Path.Combine(WorldGenMap.ProjectRoot, path);
            string before = WorldGen.Sha(File.ReadAllBytes(full)); Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            var tg = Budget(c.type); var row = new Row { design = c.design, extBudget = tg.ext, intBudget = tg.interior }; _r.rows.Add(row);
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            // standing places and eye points, from a throw-away copy
            var tmp = (GameObject)UnityEngine.Object.Instantiate(orig); tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var stand = Standing(tmp, c); var eyes = Eyes(stand, c); row.viewpoints = eyes.Count; UnityEngine.Object.DestroyImmediate(tmp);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(orig); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = c.design + " (FP1)"; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var root = go.transform; var shell = D.Shell(go);
            var drawsFull = Draws(go, stand, shell, c); row.streetBefore = drawsFull.street; row.insideBefore = drawsFull.inside;
            var rs = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList();
            row.renderersBefore = rs.Count; row.drawsBefore = rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount); row.materialsBefore = rs.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Count(); row.objectsBefore = go.GetComponentsInChildren<Transform>(true).Length;

            var still = new List<Obj>(); var pictureA = new List<Obj>(); var leaves = new Dictionary<InspectionDoor, List<Obj>>(); var at = new Dictionary<InspectionDoor, Matrix4x4>();
            foreach (var r in rs)
            {
                var door = r.GetComponentInParent<InspectionDoor>(true); var w = Read(r, Matrix4x4.identity); pictureA.Add(w);
                if (door) { if (!leaves.TryGetValue(door, out var l)) leaves[door] = l = new List<Obj>(); l.Add(Read(r, door.transform.worldToLocalMatrix)); at[door] = door.transform.localToWorldMatrix; row.moverBefore += w.Tris; continue; }
                w.outside = Outside(r, shell); w.structure = D.StructureWords.Any(x => r.name.Contains(x));
                if (w.outside) row.extBefore += w.Tris; else row.intBefore += w.Tris;
                still.Add(Read(r, Matrix4x4.identity)); var s = still[still.Count - 1]; s.outside = w.outside; s.structure = w.structure;
            }
            row.neverSeen = DropUnseen(still, eyes);
            var ext = still.Where(o => o.outside).ToList(); var inn = still.Where(o => !o.outside).ToList();
            Note($"{c.design}: {stand.Count} standing places, {eyes.Count} eye points; never seen {row.neverSeen} triangles; left outside {ext.Sum(o => o.Tris)}, inside {inn.Sum(o => o.Tris)}; heaviest left: " + string.Join(", ", still.OrderByDescending(o => o.Tris).Take(15).Select(o => $"{o.name} {o.Tris}")));
            Fit(ext, tg.ext, row, "outside", 0, Rounds.Length);
            // inside: hardly visible detail first (2 mm), then stock joined stack by stack, then the rest
            Fit(inn, tg.interior, row, "inside", 0, 2);
            if (inn.Sum(o => o.Tris) > tg.interior && JoinStacks(inn, rs, tg.interior, row)) { DropUnseen(ext.Concat(inn).ToList(), eyes); inn.RemoveAll(o => o.Tris == 0); }
            Fit(inn, tg.interior, row, "inside", 2, Rounds.Length); row.extAfter = ext.Sum(o => o.Tris); row.intAfter = inn.Sum(o => o.Tris);

            foreach (var r in rs) { var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); UnityEngine.Object.DestroyImmediate(mf); }
            MeshRenderer Put(Transform at, string name, Mesh m, Material[] mats)
            {
                AssetDatabase.CreateAsset(m, $"{dir}/{string.Concat(m.name.Split(Path.GetInvalidFileNameChars()))}.asset"); var g = new GameObject(name); g.transform.SetParent(at, false);
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; return r;
            }
            var (em, ea) = Build(ext, "exterior"); var (im, ia) = Build(inn, "interior");
            var lod0 = new List<Renderer>(); var gated = new List<Renderer>();
            lod0.Add(Put(root, "LOD0_exterior", em, ea)); if (im.vertexCount > 0) { var r = Put(root, "LOD0_interior", im, ia); r.shadowCastingMode = ShadowCastingMode.Off; lod0.Add(r); gated.Add(r); }
            int li = 0; foreach (var kv in leaves)
            {
                var (m, a) = Build(kv.Value, $"leaf_{li++:D2}_{kv.Key.name}"); if (m.vertexCount == 0) continue; row.moverAfter += D.Tris(m); var r = Put(kv.Key.transform, "LEAF", m, a); lod0.Add(r);
                var b = r.bounds; if (b.min.x > shell.min.x + 0.4f && b.max.x < shell.max.x - 0.4f && b.min.z > shell.min.z + 0.4f && b.max.z < shell.max.z - 0.4f && b.max.y < shell.max.y) { r.shadowCastingMode = ShadowCastingMode.Off; gated.Add(r); }
            }
            var fc = Facade(orig, c, Math.Min(tg.lod1, StandInNear), Math.Min(tg.lod2, StandInFar), false); var ch = (near: fc.near, far: fc.far, block: Massing(orig, c, 60, 60, 60).block); row.lod1 = ch.near.Tris; row.lod2 = ch.far.Tris; row.standin = ch.block.Tris;
            var far = new[] { Put(root, "LOD1", Plain(ch.near, "lod1"), new[] { _mat }), Put(root, "LOD2", Plain(ch.far, "lod2"), new[] { _mat }), Put(root, "LOD3_standin", Plain(ch.block, "standin"), new[] { _mat }) };
            foreach (var f in far) f.shadowCastingMode = ShadowCastingMode.Off;
            var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.5f, lod0.ToArray()), new LOD(0.1f, new Renderer[] { far[0] }), new LOD(0.04f, new Renderer[] { far[1] }), new LOD(0.01f, new Renderer[] { far[2] }) });
            lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
            var ld = go.AddComponent<BuildingLodDistances>(); ld.lod0M = tg.bands[0]; ld.lod1M = tg.bands[1]; ld.lod2M = tg.bands[2];
            var gate = go.AddComponent<BuildingInteriorGate>(); gate.radiusM = tg.gate; gate.interior = gated.ToArray();
            gate.entrances = Enumerable.Range(0, c.entrances.Count / 2).Select(k => new Vector3(-(float)c.entrances[2 * k], 0.5f, -(float)c.entrances[2 * k + 1])).ToArray();
            var parts = new HashSet<string>(c.Parts);
            for (bool again = true; again;)
            { again = false; foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.childCount == 0 && t.GetComponents<Component>().Length == 1 && !parts.Contains(t.name)).ToList()) { UnityEngine.Object.DestroyImmediate(t.gameObject); again = true; } }
            row.prefab = dir + ".prefab"; var made = PrefabUtility.SaveAsPrefabAsset(go, row.prefab); UnityEngine.Object.DestroyImmediate(go); AssetDatabase.SaveAssets();

            // ---- measured on the saved copy
            var o2 = (GameObject)PrefabUtility.InstantiatePrefab(made); var og = (GameObject)PrefabUtility.InstantiatePrefab(orig);
            foreach (var t in new[] { "LOD1", "LOD2", "LOD3_standin" }) o2.transform.Find(t).gameObject.SetActive(false);
            var near = o2.GetComponentsInChildren<MeshRenderer>(false); row.renderersAfter = near.Length; row.drawsAfter = near.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount); row.materialsAfter = near.SelectMany(r => r.sharedMaterials).Distinct().Count(); row.objectsAfter = o2.GetComponentsInChildren<Transform>(true).Length;
            var dr = Draws(o2, stand, shell, c); row.streetAfter = dr.street; row.insideAfter = dr.inside;
            string id = c.design.Replace("design.", "");
            var names = new HashSet<string>(o2.GetComponentsInChildren<Transform>(true).Select(t => t.name)); var had = new HashSet<string>(og.GetComponentsInChildren<Transform>(true).Select(t => t.name)); var lost = c.Parts.Where(p => had.Contains(p) && !names.Contains(p)).ToList();
            Check("FB-02 " + id, "WORLD-005/007: every door, storage part and shelf slot keeps its name, so saved ids resolve", lost.Count == 0, $"{c.doors.Count} doors, {c.storage.Count} storage, {c.shelves.Count} slots; lost {lost.Count}");
            string Cols(GameObject g) => string.Join("|", g.GetComponentsInChildren<Collider>(true).Select(k => $"{k.name}:{k.GetType().Name}:{k.bounds.center.ToString("F2")}{k.bounds.size.ToString("F2")}").OrderBy(s => s, StringComparer.Ordinal));
            Physics.SyncTransforms(); int nc = og.GetComponentsInChildren<Collider>(true).Length; Check("FB-03 " + id, "Collision is the same, collider by collider", Cols(og) == Cols(o2), $"{nc} colliders");
            var da = og.GetComponentsInChildren<InspectionDoor>(true); var db = o2.GetComponentsInChildren<InspectionDoor>(true);
            string Pose(InspectionDoor d) => $"{d.name}{d.kind}{d.locked}{d.startsShut}{d.openPosition:F3}{d.closedPosition:F3}{d.openRotation:F3}{d.closedRotation:F3}";
            Check("FB-04 " + id, "Everything that opened still opens, to the same poses", da.Length == db.Length && da.Select(Pose).OrderBy(s => s, StringComparer.Ordinal).SequenceEqual(db.Select(Pose).OrderBy(s => s, StringComparer.Ordinal)), $"{db.Length} doors, shutters and lids");
            row.ok = row.extAfter <= tg.ext && row.intAfter <= tg.interior && Math.Max(row.streetAfter, row.insideAfter) <= DrawBudget;
            Check("FB-05 " + id, $"Budget: outside {tg.ext} and inside {tg.interior} triangles, at most {DrawBudget} draws in the worst single view", row.ok,
                  $"outside {row.extBefore} -> {row.extAfter}, inside {row.intBefore} -> {row.intAfter}, opening parts {row.moverBefore} -> {row.moverAfter}; draws, whole copy {row.drawsBefore} -> {row.drawsAfter}, worst street view {row.streetBefore} -> {row.streetAfter}, worst inside view {row.insideBefore} -> {row.insideAfter}; materials {row.materialsBefore} -> {row.materialsAfter}; stock stacks joined {row.stacksJoined}; simplified {row.simplified} objects, surface moved at most {row.largestMoveMm:F1} mm, none drawn as a box");
            UnityEngine.Object.DestroyImmediate(og); UnityEngine.Object.DestroyImmediate(o2);

            // ---- pictures, original against optimised, ray by ray on the CPU (doors as exported)
            var pictureB = ext.Concat(inn).ToList(); foreach (var kv in leaves) foreach (var o in kv.Value) pictureB.Add(Moved(o, at[kv.Key]));
            Pictures(id, pictureA, pictureB, stand, shell, c, row);
            Check("FB-06 " + id, "The look is kept: the CPU pictures of original and optimised differ in at most 3 % of pixels on average", row.pictureDifferencePct <= 3f, $"average {row.pictureDifferencePct:F2} %, worst view {row.worstPictureDifferencePct:F2} %; Build/FP1/views/{id}_*.png");
            Check("FB-07 " + id, "The approved building asset is untouched", WorldGen.Sha(File.ReadAllBytes(full)) == before, path);
            foreach (var s in row.changes.Take(60)) Debug.Log("[FP1B] change: " + s);
        }

        static Obj Moved(Obj o, Matrix4x4 m)
        {
            var nm = m.inverse.transpose; var r = new Obj { name = o.name };
            foreach (var p in o.pieces) r.pieces.Add(new Piece { mat = p.mat, uv = p.uv, t = m.determinant < 0 ? Flip(p.t) : p.t, v = p.v.Select(m.MultiplyPoint3x4).ToList(), n = p.n.Select(x => nm.MultiplyVector(x).normalized).ToList() });
            return r;
        }
        static List<int> Flip(List<int> t) { var l = new List<int>(t); for (int k = 0; k + 2 < l.Count; k += 3) (l[k], l[k + 2]) = (l[k + 2], l[k]); return l; }

        // ================================================================== distance versions (shapes: FPSKitFp1Massing.cs)

        static Mesh Plain(D.VC vc, string name) { var m = vc.ToMesh(name); m.SetColors(vc.c.Select(c => new Color(c.r, c.g, c.b, 0f)).ToList()); m.SetUVs(0, vc.v.Select(_ => new Vector4(0.5f, 0.5f, 0f, 0.15f)).ToList()); return m; }

        // ================================================================== draws in a view

        /// <summary>Worst number of draws (one per sub-mesh in the camera's frustum, nothing hidden behind anything) from the street
        /// and from inside, 12 directions, 60 degrees high, 16:9.</summary>
        static (int street, int inside) Draws(GameObject go, List<Vector3> stand, Bounds shell, P.Contract c)
        {
            var rs = go.GetComponentsInChildren<MeshRenderer>(false).Select(r => (r.bounds, r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount ?? 0)).Where(x => x.Item2 > 0).ToList();
            var cam = new GameObject("count cam").AddComponent<Camera>(); cam.fieldOfView = 60; cam.aspect = 16f / 9f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            int Worst(IEnumerable<Vector3> eyes)
            {
                int w = 0; foreach (var e in eyes) for (int h = 0; h < 12; h++) { cam.transform.SetPositionAndRotation(e, Quaternion.Euler(0, h * 30, 0)); var pl = GeometryUtility.CalculateFrustumPlanes(cam); w = Math.Max(w, rs.Where(x => GeometryUtility.TestPlanesAABB(pl, x.bounds)).Sum(x => x.Item2)); }
                return w;
            }
            float z1 = (float)-c.plotY0; var street = new List<Vector3>(); foreach (float d in new[] { 1.5f, 4f, 8f, 12f }) for (float x = (float)-c.plotX1 - 6; x <= -c.plotX0 + 6; x += 1.5f) street.Add(new Vector3(x, 1.65f, z1 + d));
            var inside = stand.Where(s => shell.Contains(s + Vector3.up)).Where((_, i) => i % 5 == 0).Select(s => s + Vector3.up * 1.65f);
            var res = (Worst(street), Worst(inside)); UnityEngine.Object.DestroyImmediate(cam.gameObject); return res;
        }

        // ================================================================== pictures

        static Color32[] Picture(List<Obj> objs, Vector3 eye, Vector3 fwd, int w, int h)
        {
            var g = Solid(objs, out var ix); var qp = new QueryParameters(1 << ViewLayer, false, QueryTriggerInteraction.Ignore, false); var rot = Quaternion.LookRotation(fwd); float th = Mathf.Tan(32f * Mathf.Deg2Rad); var cmds = new List<RaycastCommand>(w * h);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) cmds.Add(new RaycastCommand(eye, (rot * new Vector3((2f * (x + 0.5f) / w - 1) * th * w / h, (2f * (y + 0.5f) / h - 1) * th, 1)).normalized, qp, 100f));
            var hits = Cast(cmds); var o = new Color32[w * h]; var sun = new Vector3(0.45f, 0.75f, 0.48f).normalized; var plain = new Dictionary<Material, (Color c, Surf s)>();
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].colliderEntityId == default) { o[i] = new Color32(200, 205, 210, 255); continue; }
                var (p, k) = ix[hits[i].triangleIndex]; Vector3 a = p.v[p.t[k]], b = p.v[p.t[k + 1]], c = p.v[p.t[k + 2]], q = hits[i].point; var n = Vector3.Cross(b - a, c - a); float d = n.sqrMagnitude; if (d < 1e-16f) { o[i] = new Color32(128, 128, 128, 255); continue; }
                float wa = Vector3.Dot(Vector3.Cross(b - q, c - q), n) / d, wb = Vector3.Dot(Vector3.Cross(c - q, a - q), n) / d, wc = 1 - wa - wb;
                if (!plain.TryGetValue(p.mat, out var m)) { var t = Tex(p.mat, "_BaseMap"); Surf s = null; if (t) _surf.TryGetValue(AssetDatabase.GetAssetPath(t), out s); plain[p.mat] = m = (p.mat.HasProperty("_BaseColor") ? p.mat.GetColor("_BaseColor") : Color.gray, s); }
                var col = m.c; if (m.s != null) { var uv = p.uv[p.t[k]] * wa + p.uv[p.t[k + 1]] * wb + p.uv[p.t[k + 2]] * wc; col *= (Color)m.s.px[Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * Slice) % Slice * Slice + Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * Slice) % Slice]; }
                float l = 0.45f + 0.55f * Mathf.Max(0, Vector3.Dot(n.normalized, sun)) + 0.1f * Mathf.Abs(n.normalized.x); o[i] = new Color(Mathf.Clamp01(col.r * l), Mathf.Clamp01(col.g * l), Mathf.Clamp01(col.b * l), 1);
            }
            UnityEngine.Object.DestroyImmediate(g); return o;
        }

        static void Pictures(string id, List<Obj> a, List<Obj> b, List<Vector3> stand, Bounds shell, P.Contract c, Row row)
        {
            float cx = -(float)(c.plotX0 + c.plotX1) / 2, z1 = (float)-c.plotY0; var views = new List<(string n, Vector3 e, Vector3 f)>();
            void Look(string n, Vector3 e, Vector3 at) => views.Add((n, e, (at - e).normalized));
            Look("street", new Vector3(cx, 1.65f, z1 + 9), new Vector3(cx, 3.6f, shell.center.z)); Look("pavement", new Vector3(cx + 0.3f * (float)c.width, 1.65f, z1 + 3f), new Vector3(cx - 0.12f * (float)c.width, 2.8f, Mathf.Min(z1, shell.max.z))); Look("front", new Vector3(cx + 1, 1.65f, z1 + 2.5f), new Vector3(cx, 1.5f, shell.center.z)); Look("corner", new Vector3(cx + 8, 1.65f, z1 + 7), new Vector3(cx, 3.5f, shell.center.z)); Look("roof", new Vector3(cx + 7, 13f, z1 + 6), shell.center + Vector3.up * shell.extents.y);
            var inside = stand.Where(s => shell.Contains(s + Vector3.up)).ToList();
            foreach (var f in inside.GroupBy(s => Mathf.RoundToInt(s.y / 3f)).OrderBy(g => g.Key).Take(4))
            {
                float level = f.GroupBy(s => Mathf.RoundToInt(s.y * 10)).OrderByDescending(x => x.Count()).First().Average(s => s.y); var l = f.Where(s => Mathf.Abs(s.y - level) < 0.1f).OrderBy(s => (new Vector2(s.x, s.z) - new Vector2(shell.center.x, shell.center.z)).sqrMagnitude).ToList();
                foreach (var (s, tag) in new[] { (l[0], "a"), (l[l.Count / 2], "b") }) { var to = l.OrderByDescending(q => (q - s).sqrMagnitude).First(); var d = to - s; d.y = 0; if (d.sqrMagnitude < 0.01f) d = Vector3.forward; views.Add(($"floor{f.Key}{tag}", s + Vector3.up * 1.6f, d.normalized)); }
            }
            string dir = Path.Combine(ReportDir, "views"); Directory.CreateDirectory(dir); const int w = 480, h = 270; float sum = 0;
            foreach (var (n, e, f) in views)
            {
                var pa = Picture(a, e, f, w, h); var pb = Picture(b, e, f, w, h); int diff = 0; var t = new Texture2D(w * 2 + 4, h, TextureFormat.RGB24, false);
                for (int i = 0; i < pa.Length; i++) if (Math.Abs(pa[i].r - pb[i].r) + Math.Abs(pa[i].g - pb[i].g) + Math.Abs(pa[i].b - pb[i].b) > 45) diff++;
                t.SetPixels32(0, 0, w, h, pa); t.SetPixels32(w + 4, 0, w, h, pb); File.WriteAllBytes(Path.Combine(dir, $"{id}_{n}.png"), t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                float pc = 100f * diff / pa.Length; sum += pc; row.worstPictureDifferencePct = Mathf.Max(row.worstPictureDifferencePct, pc); Debug.Log($"[FP1B] picture {id} {n}: {pc:F2} % of pixels differ");
            }
            row.pictureDifferencePct = sum / views.Count;
        }
    }
}
#endif
