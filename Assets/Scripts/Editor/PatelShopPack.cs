#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Building 1's packing (2026-12-16): turns the packed model (Refine/pack.py) into few draws. Every tiling surface and
    /// palette colour goes into one material (texture array + tint in the mesh, <c>FPSKit/BuildingArray</c>), the painted
    /// atlases into a second, the rust, cracks and damp into one sheet; glass stays glass. Doors and goods are drawn joined
    /// while at rest (<see cref="PackedParts"/>); interiors only near an entrance (<see cref="BuildingInteriorGate"/>); two
    /// distance versions beyond that. The arrays hold surfaces, not this house: other designs add to them and share them.
    /// </summary>
    public static class PatelShopPack
    {
        const string F = PatelShopScene.Folder;
        internal const int Tiles = 0, Atlas = 1, GlassA = 2, GlassB = 3, Decal = 4, Classes = 5;
        static readonly string[] TileMats = { "", "Paint_Cream", "Paint_Green", "Paint_Line", "Tile_Cream", "Tile_Green", "Tile_Blue", "Tile_Band", "Cloth_Jute", "Wood_Teak", "Roof_Terracotta", "Band_Red", "Paint_Rose", "Stone_Black", "Yard_Concrete", "Road_Asphalt", "Stone_Kota" };
        static readonly string[] DecalMats = { "Decal_RustRunoff", "Decal_RustFlaking", "Decal_RustFreckles", "Decal_CrackHairline", "Decal_CrackStepped", "Decal_CrackCrazing", "Decal_DampLeak", "Decal_DampRising" };

        // ------------------------------------------------------------------ textures
        static Texture2D Load(Texture t)
        {
            var r = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!r.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(t)))) throw new Exception("cannot read " + t.name);
            return r;
        }
        /// <summary>A picture resampled to w x h (area average; clear pixels do not darken their neighbours).</summary>
        static Color32[] Fit(Texture2D t, int w, int h)
        {
            var src = t.GetPixels32(); int W = t.width, H = t.height; if (W == w && H == h) return src;
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = (x + 0.5f) * W / w - 0.5f, fy = (y + 0.5f) * H / h - 0.5f, r = 0, g = 0, b = 0, a = 0, n = 0;
                    int nx = Mathf.Max(1, Mathf.RoundToInt((float)W / w)), ny = Mathf.Max(1, Mathf.RoundToInt((float)H / h));
                    if (W >= 2 * w || H >= 2 * h) { for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) Take(x * W / w + i, y * H / h + j, 1f); }
                    else { int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy); float tx = fx - x0, ty = fy - y0; Take(x0, y0, (1 - tx) * (1 - ty)); Take(x0 + 1, y0, tx * (1 - ty)); Take(x0, y0 + 1, (1 - tx) * ty); Take(x0 + 1, y0 + 1, tx * ty); }
                    void Take(int i, int j, float k) { var c = src[Mathf.Clamp(j, 0, H - 1) * W + Mathf.Clamp(i, 0, W - 1)]; float q = k * (c.a / 255f + 1e-4f); r += c.r * q; g += c.g * q; b += c.b * q; a += c.a * k; n += q; }
                    o[y * w + x] = new Color32((byte)Mathf.Clamp(r / n, 0, 255), (byte)Mathf.Clamp(g / n, 0, 255), (byte)Mathf.Clamp(b / n, 0, 255), (byte)Mathf.Clamp(a, 0, 255));
                }
            return o;
        }
        static string Sheet(string name, int cell, int cols, List<Color32[]> cells, bool alpha)
        {
            int rows = (cells.Count + cols - 1) / cols; var t = new Texture2D(cell * cols, cell * rows, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            t.SetPixels32(new Color32[t.width * t.height]);
            for (int i = 0; i < cells.Count; i++) t.SetPixels32(i % cols * cell, (rows - 1 - i / cols) * cell, cell, cell, cells[i]);
            string p = F + name + ".png"; var bytes = t.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(t);
            if (!File.Exists(p) || !File.ReadAllBytes(p).SequenceEqual(bytes)) File.WriteAllBytes(p, bytes);
            AssetDatabase.ImportAsset(p); return p;
        }
        static Texture2DArray Array(string name, int cell, int cols, List<Color32[]> cells, int aniso)
        {
            string p = Sheet(name, cell, cols, cells, false); int rows = (cells.Count + cols - 1) / cols; var ti = (TextureImporter)AssetImporter.GetAtPath(p); var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
            st.textureShape = TextureImporterShape.Texture2DArray; st.flipbookColumns = cols; st.flipbookRows = rows; st.npotScale = TextureImporterNPOTScale.None; st.mipmapEnabled = true; st.sRGBTexture = true; st.wrapMode = TextureWrapMode.Repeat; st.filterMode = FilterMode.Trilinear; st.aniso = aniso; st.readable = false;
            ti.SetTextureSettings(st); ti.maxTextureSize = 8192; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            var a = AssetDatabase.LoadAssetAtPath<Texture2DArray>(p); if (!a || a.width != cell || a.depth < cells.Count) throw new Exception($"{p}: {(a ? $"{a.width} x {a.depth}" : "not an array")}");
            return a;
        }

        static Material[] _mats; static Dictionary<string, Material> _src; static Color32[] _pal, _gloss; static int _palW;
        static void Textures(Dictionary<string, Material> mats)
        {
            _src = mats; Color32[] Px(string k, int w, int h) { var t = Load(mats[k].GetTexture("_BaseMap")); var px = Fit(t, w, h); UnityEngine.Object.DestroyImmediate(t); return px; }
            var tiles = TileMats.Select(k => k == "" ? Enumerable.Repeat(new Color32(255, 255, 255, 255), 1024 * 1024).ToArray() : Px(k, 1024, 1024)).ToList();
            var big = new List<Color32[]>(); var st = Px("Patel_Structure", 4096, 4096);                                 // the 4K wall atlas as four quarters: slice = column + 2 x row
            for (int q = 0; q < 4; q++) { var c = new Color32[2048 * 2048]; for (int y = 0; y < 2048; y++) System.Array.Copy(st, (y + q / 2 * 2048) * 4096 + q % 2 * 2048, c, y * 2048, 2048); big.Add(c); }
            big.Add(Px("Patel_Objects", 2048, 2048)); big.Add(Px("Patel_Heritage", 2048, 2048));
            var goods = new Color32[2048 * 2048]; var g0 = Px("Patel_Goods", 2048, 1024); System.Array.Copy(g0, 0, goods, 0, g0.Length); System.Array.Copy(g0, 0, goods, g0.Length, g0.Length); big.Add(goods);
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/World/BuildingArray.shader"); if (!sh || ShaderUtil.ShaderHasError(sh)) throw new Exception("BuildingArray.shader");
            Material Arr(string n, Texture2DArray t)
            {
                string p = F + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
                m.shader = sh; m.enableInstancing = true; m.SetTexture("_Surfaces", t); EditorUtility.SetDirty(m); return m;
            }
            var decals = Sheet("PackDecals", 1024, 4, DecalMats.Select(k => Px(k, 1024, 1024)).ToList(), true);
            var ti = (TextureImporter)AssetImporter.GetAtPath(decals); ti.textureType = TextureImporterType.Default; ti.textureShape = TextureImporterShape.Texture2D; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            var dm = AssetDatabase.LoadAssetAtPath<Material>(F + "PackDecals.mat"); if (!dm) { dm = new Material(mats[DecalMats[0]]); AssetDatabase.CreateAsset(dm, F + "PackDecals.mat"); }
            dm.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(decals)); EditorUtility.SetDirty(dm);
            _mats = new[] { Arr("PackTiles", Array("PackTiles", 1024, 8, tiles, 4)), Arr("PackAtlas", Array("PackAtlas", 2048, 4, big, 4)), mats["Refine_Glass"], mats["Patel_Glass"], dm };
            var pt = Load(mats["Refine_Palette"].GetTexture("_BaseMap")); _pal = pt.GetPixels32(); _palW = pt.width; var gt = Load(mats["Refine_Palette"].GetTexture("_MetallicGlossMap")); _gloss = gt.GetPixels32();
        }

        // ------------------------------------------------------------------ meshes
        internal struct Vx { public Vector3 p, n; public Vector2 uv; }
        internal class Buf
        {
            public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector4> uv = new List<Vector4>(); public List<Color32> c = new List<Color32>(); public List<int>[] t = Enumerable.Range(0, Classes).Select(_ => new List<int>()).ToArray();
            readonly Dictionary<(Vector3, Vector3, Vector4, int, int), int> _at = new Dictionary<(Vector3, Vector3, Vector4, int, int), int>();
            public void Tri(int cls, Vx a, Vx b, Vx d, Func<Vector2, Vector4> map, Color32 tint)
            {
                foreach (var x in new[] { a, b, d })
                {
                    var u = map(x.uv); var key = (x.p, x.n, u, tint.r | tint.g << 8 | tint.b << 16 | tint.a << 24, cls);
                    if (!_at.TryGetValue(key, out int i)) { _at[key] = i = v.Count; v.Add(x.p); n.Add(x.n); uv.Add(u); c.Add(tint); }
                    t[cls].Add(i);
                }
            }
            public Mesh Mesh(string name, bool allClasses, out int[] classes)
            {
                var m = new Mesh { name = name, indexFormat = v.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c);
                classes = Enumerable.Range(0, Classes).Where(k => allClasses || t[k].Count > 0).ToArray(); m.subMeshCount = classes.Length; for (int s = 0; s < classes.Length; s++) m.SetTriangles(t[classes[s]], s);
                m.RecalculateBounds(); return m;
            }
        }

        /// <summary>Adds one renderer's mesh to a buffer, each triangle in its shared material, optionally dropping some.</summary>
        internal static void Add(Buf b, Mesh m, Material[] ms, Matrix4x4 x, Func<Vector3, Vector3, Vector3, Vector3, bool> drop = null, Action<Buf, string, Vx[]> put = null)
        {
            var P = m.vertices; var N = m.normals; var U = m.uv; var nm = x.inverse.transpose; bool flip = x.determinant < 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var mat = ms[Mathf.Min(s, ms.Length - 1)]; string k = mat.name; var T = m.GetTriangles(s);
                for (int i = 0; i < T.Length; i += 3)
                {
                    var q = new Vx[3]; for (int j = 0; j < 3; j++) { int a = T[i + (flip ? 2 - j : j)]; q[j] = new Vx { p = x.MultiplyPoint3x4(P[a]), n = nm.MultiplyVector(N[a]).normalized, uv = U.Length > a ? U[a] : Vector2.zero }; }
                    var face = Vector3.Cross(q[1].p - q[0].p, q[2].p - q[0].p); if (face.sqrMagnitude < 1e-16f) continue;
                    if (drop != null && drop(q[0].p, q[1].p, q[2].p, face.normalized)) continue;
                    if (put != null) put(b, k, q); else Put(b, k, mat, q);
                }
            }
        }
        static Color32 Tint(Material m, float metal) { var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white; return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), metal); }
        static void Put(Buf b, string k, Material mat, Vx[] q)
        {
            float gloss = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.1f;
            if (k == "Refine_Glass" || k == "Patel_Glass") { b.Tri(k == "Refine_Glass" ? GlassA : GlassB, q[0], q[1], q[2], u => new Vector4(u.x, u.y, 0, 0), new Color32(255, 255, 255, 255)); return; }
            if (k == "Refine_Mirror") { b.Tri(Tiles, q[0], q[1], q[2], u => new Vector4(0.5f, 0.5f, 0, gloss), Tint(mat, 0.9f)); return; }
            if (k == "Refine_Palette")
            {
                var u = (q[0].uv + q[1].uv + q[2].uv) / 3f; int at = Mathf.Clamp((int)(u.y * _palW), 0, _palW - 1) * _palW + Mathf.Clamp((int)(u.x * _palW), 0, _palW - 1);
                var c = _pal[at]; var g = _gloss[at]; c.a = g.r; b.Tri(Tiles, q[0], q[1], q[2], _ => new Vector4(0.5f, 0.5f, 0, g.a / 255f), c); return;
            }
            int d = System.Array.IndexOf(DecalMats, k);
            if (d >= 0) { b.Tri(Decal, q[0], q[1], q[2], u => new Vector4((d % 4 + Mathf.Lerp(0.004f, 0.996f, u.x)) / 4f, (1 - d / 4 + Mathf.Lerp(0.004f, 0.996f, u.y)) / 2f, 0, 0), new Color32(255, 255, 255, 255)); return; }
            int tile = System.Array.IndexOf(TileMats, k.StartsWith("Stone_") && k != "Stone_Black" ? "Stone_Kota" : k);
            if (tile > 0) { var mid = (q[0].uv + q[1].uv + q[2].uv) / 3f; var off = new Vector2(Mathf.Floor(mid.x), Mathf.Floor(mid.y)); b.Tri(Tiles, q[0], q[1], q[2], u => new Vector4(u.x - off.x, u.y - off.y, tile, gloss), Tint(mat, 0f)); return; }
            if (k == "Patel_Objects" || k == "Patel_Heritage") { int s = k == "Patel_Objects" ? 4 : 5; b.Tri(Atlas, q[0], q[1], q[2], u => new Vector4(u.x, u.y, s, gloss), Tint(mat, 0f)); return; }
            if (k == "Patel_Goods") { b.Tri(Atlas, q[0], q[1], q[2], u => new Vector4(u.x, u.y * 0.5f, 6, gloss), Tint(mat, 0f)); return; }
            if (k != "Patel_Structure") throw new Exception("no place for material " + k);
            foreach (var (poly, cx, cy) in Quarters(q)) for (int i = 1; i + 1 < poly.Count; i++) b.Tri(Atlas, poly[0], poly[i], poly[i + 1], u => new Vector4(Mathf.Clamp(u.x * 2 - cx, 0.0005f, 0.9995f), Mathf.Clamp(u.y * 2 - cy, 0.0005f, 0.9995f), cx + 2 * cy, gloss), Tint(mat, 0f));
        }
        /// <summary>A triangle cut where it crosses the middle of the wall atlas, so each piece lies in one quarter.</summary>
        static IEnumerable<(List<Vx>, int, int)> Quarters(Vx[] q)
        {
            List<Vx> Half(List<Vx> a, int ax, float sign)
            {
                var o = new List<Vx>(); float D(Vx v) => sign * (v.uv[ax] - 0.5f);
                for (int i = 0; i < a.Count; i++)
                {
                    var p = a[i]; var r = a[(i + 1) % a.Count]; float x = D(p), y = D(r); if (x >= 0) o.Add(p);
                    if (x * y < 0) { float k = x / (x - y); o.Add(new Vx { p = Vector3.Lerp(p.p, r.p, k), n = Vector3.Lerp(p.n, r.n, k).normalized, uv = Vector2.Lerp(p.uv, r.uv, k) }); }
                }
                return o;
            }
            for (int c = 0; c < 4; c++) { var a = Half(Half(q.ToList(), 0, c % 2 == 0 ? -1 : 1), 1, c / 2 == 0 ? -1 : 1); if (a.Count >= 3) yield return (a, c % 2, c / 2); }
        }

        /// <summary>What a whole building costs: triangles and draws (one per sub-mesh) of these renderers.</summary>
        public static (int tris, int draws) Cost(IEnumerable<Renderer> rs)
        {
            int t = 0, d = 0;
            foreach (var r in rs) { var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) continue; for (int s = 0; s < m.subMeshCount; s++) { int n = (int)m.GetIndexCount(s) / 3; if (n > 0) { t += n; d++; } } }
            return (t, d);
        }

        // ------------------------------------------------------------------ the building
        public static void Pack(GameObject root, Dictionary<string, Material> mats, Vector3 origin, Vector3 east, Vector3 north)
        {
            Textures(mats);
            string path = F + "PackMeshes.asset"; AssetDatabase.DeleteAsset(path); var box = new Mesh { name = "PackMeshes" }; AssetDatabase.CreateAsset(box, path);
            void Keep(Mesh m) => AssetDatabase.AddObjectToAsset(m, box);
            var all = root.GetComponentsInChildren<MeshRenderer>(true).ToList(); var by = all.ToDictionary(r => r.name, r => r);
            Vector3 Plan(Vector3 w) { w -= origin; return new Vector3(Vector3.Dot(w, east), Vector3.Dot(w, north), w.y); }
            var w2r = root.transform.worldToLocalMatrix;
            var rest = File.ReadAllLines(F + "PackRest.txt").Where(l => l.Length > 0).Select(l => l.Split('\t')).ToDictionary(a => a[0], a => by[a[1]]);
            var still = all.Where(r => r.name.StartsWith("PACK_") || r.name.StartsWith("Decal_") || r.name.StartsWith("LOD")).ToList();
            var moves = all.Where(r => !still.Contains(r) && !r.name.StartsWith("REST_")).OrderBy(r => r.name, StringComparer.Ordinal).ToList();

            // ---- the joined, unmoving parts
            foreach (var r in still)
            {
                var f = r.GetComponent<MeshFilter>(); var b = new Buf(); Add(b, f.sharedMesh, r.sharedMaterials, Matrix4x4.identity); var m = b.Mesh(r.name, false, out var cls); MeshUtility.Optimize(m); Keep(m);
                f.sharedMesh = m; r.sharedMaterials = cls.Select(c => _mats[c]).ToArray(); var mc = r.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = m;
            }
            // ---- what moves: its own mesh in the shared materials, and its place in a joined one
            foreach (var r in still.Where(r => r.GetComponent<Collider>())) r.gameObject.layer = 31;
            Physics.SyncTransforms();
            bool Buried(Vector3 a, Vector3 b, Vector3 c, Vector3 n)                                   // standing on its shelf or against the wall: that side is never seen
            {
                var t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var t2 = Vector3.Cross(n, t1); var mid = (a + b + c) / 3f;
                foreach (var p in new[] { mid, Vector3.Lerp(mid, a, 0.75f), Vector3.Lerp(mid, b, 0.75f), Vector3.Lerp(mid, c, 0.75f) })
                    for (int k = 0; k < 9; k++)
                    {
                        float f = k * Mathf.PI / 4f; var d = k == 8 ? n : (n * 0.5f + (t1 * Mathf.Cos(f) + t2 * Mathf.Sin(f)) * 0.866f);
                        if (!Physics.Raycast(p + n * 0.0015f, d, 0.02f, 1 << 31, QueryTriggerInteraction.Ignore)) return false;
                    }
                return true;
            }
            var packs = new SortedDictionary<string, (Buf b, List<PackedParts.Part> parts)>(StringComparer.Ordinal); var seen = new Dictionary<(Mesh, string), (Mesh, Material[])>(); int buried = 0;
            foreach (var r in moves)
            {
                var f = r.GetComponent<MeshFilter>(); var mesh = f.sharedMesh; var ms = r.sharedMaterials; var c = Plan(r.bounds.center); bool door = r.GetComponentInParent<InspectionDoor>(true);
                bool outside = c.x < -2.86f || c.x > 2.86f || c.y < 1.95f || c.y > 10.86f || c.z > 9.7f;
                string zone = outside ? "OUT" : c.z < 3.65f ? "GF" : c.z < 6.65f ? "FF" : "SF";
                if (!packs.TryGetValue(zone, out var pk)) packs[zone] = pk = (new Buf(), new List<PackedParts.Part>());
                var start = pk.b.t.Select(l => l.Count).ToArray(); var look = rest.TryGetValue(r.name, out var q) ? q : r; int before = pk.b.t.Sum(l => l.Count);
                Add(pk.b, look.GetComponent<MeshFilter>().sharedMesh, look.sharedMaterials, w2r * r.transform.localToWorldMatrix, door ? null : (Func<Vector3, Vector3, Vector3, Vector3, bool>)((a, b, d, n) =>
                {
                    var R = root.transform.localToWorldMatrix; bool hide = Buried(R.MultiplyPoint3x4(a), R.MultiplyPoint3x4(b), R.MultiplyPoint3x4(d), R.MultiplyVector(n).normalized); if (hide) buried++; return hide;
                }));
                var l2r = w2r * r.transform.localToWorldMatrix;
                pk.parts.Add(new PackedParts.Part { own = r, position = l2r.GetPosition(), rotation = l2r.rotation, scale = l2r.lossyScale, start = start, count = pk.b.t.Select((l, i) => l.Count - start[i]).ToArray() });
                var key = (mesh, string.Join("|", ms.Select(m => m.name)));
                if (!seen.TryGetValue(key, out var own)) { var b = new Buf(); Add(b, mesh, ms, Matrix4x4.identity); var m = b.Mesh(mesh.name, false, out var cls); MeshUtility.Optimize(m); Keep(m); seen[key] = own = (m, cls.Select(x => _mats[x]).ToArray()); }
                f.sharedMesh = own.Item1; r.sharedMaterials = own.Item2; var mc = r.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = own.Item1;
            }
            foreach (var r in still) r.gameObject.layer = 0;
            foreach (var r in all.Where(r => r.name.StartsWith("REST_")).ToList()) UnityEngine.Object.DestroyImmediate(r.gameObject);
            var pp = root.AddComponent<PackedParts>(); var filters = new List<MeshFilter>(); var joined = new List<MeshRenderer>();
            foreach (var kv in packs)
            {
                var go = new GameObject("REST_" + kv.Key); go.transform.SetParent(root.transform, false); var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
                var m = kv.Value.b.Mesh("REST_" + kv.Key, false, out var cls); Keep(m); mf.sharedMesh = m; mr.sharedMaterials = cls.Select(x => _mats[x]).ToArray();
                foreach (var p in kv.Value.parts) { p.pack = filters.Count; p.start = cls.Select(x => p.start[x]).ToArray(); p.count = cls.Select(x => p.count[x]).ToArray(); pp.parts.Add(p); }
                filters.Add(mf); joined.Add(mr);
            }
            pp.packs = filters.ToArray();

            // ---- near, far, farther
            Renderer[] R0(params string[] n) => still.Where(r => n.Any(x => r.name == x)).ToArray<Renderer>();
            var inside = R0("PACK_GF", "PACK_FF", "PACK_SF", "Decal_INT").Concat(joined.Where(r => r.name != "REST_OUT")).ToArray();
            var gate = root.AddComponent<BuildingInteriorGate>(); gate.radiusM = 28f; gate.interior = inside;
            gate.entrances = new[] { (-1.2f, 1.7f, 0.5f), (1.8f, 1.7f, 0.5f), (0f, 11.1f, 0.5f), (0.5f, 2.6f, 9.8f) }.Select(e => root.transform.InverseTransformPoint(origin + east * e.Item1 + north * e.Item2 + Vector3.up * e.Item3)).ToArray();
            var near = still.Where(r => !r.name.StartsWith("LOD")).Concat(joined).Concat(moves.Where(r => r.GetComponentInParent<InspectionDoor>(true))).ToArray<Renderer>();
            var lod = root.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.5f, near), new LOD(0.1f, R0("LOD1_house")), new LOD(0.004f, R0("LOD2_house")) }); lod.RecalculateBounds();
            float size = lod.size * Mathf.Max(root.transform.lossyScale.x, root.transform.lossyScale.y); float At(float metres) => Mathf.Clamp(size / (2f * metres * Mathf.Tan(35f * Mathf.Deg2Rad)), 0.002f, 0.99f);
            lod.SetLODs(new[] { new LOD(At(32f), near), new LOD(At(90f), R0("LOD1_house")), new LOD(At(700f), R0("LOD2_house")) });
            EditorUtility.SetDirty(box); AssetDatabase.SaveAssets();

            var whole = Cost(still.Where(r => !r.name.StartsWith("LOD")).Concat(joined)); var street = Cost(R0("PACK_EXT", "Decal_EXT").Concat(joined.Where(r => r.name == "REST_OUT"))); var l1 = Cost(R0("LOD1_house")); var l2 = Cost(R0("LOD2_house"));
            foreach (var r in still.Concat(joined)) { var c = Cost(new[] { r }); Debug.Log($"[PatelPack]   {r.name}: {c.tris} triangles, {c.draws} draws"); }
            Debug.Log($"[PatelPack] near, everything: {whole.tris} triangles, {whole.draws} draws | beyond 28 m: {street.tris}, {street.draws} | beyond 32 m: {l1.tris}, {l1.draws} | beyond 90 m: {l2.tris}, {l2.draws} | {pp.parts.Count} movable things at rest in {filters.Count} meshes, {buried} triangles standing on something left out; LOD heights {string.Join("/", lod.GetLODs().Select(x => x.screenRelativeTransitionHeight.ToString("0.000")))}");
            if (whole.draws > 60) throw new Exception($"{whole.draws} draws: something was not packed");
        }
    }
}
#endif
