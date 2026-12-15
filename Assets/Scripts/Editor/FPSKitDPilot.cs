#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The D Shop-House optimisation pilot (approved 2026-12-13, started 2026-12-14; ASSET_OPTIMIZATION.md "Buildings"): the only
    /// building type optimised until Ishaan has tested the pilot on his phone. From the prepared world asset of one D variant
    /// (chai-a) it makes, beside the original and never overwriting it:
    /// <list type="bullet">
    /// <item>LOD0 Low-phone: the exterior merged by material (budget perf.json low_tier.lod0_exterior), the interior merged
    /// separately (budget interior_max) and drawn only near an entrance (<see cref="BuildingInteriorGate"/>);</item>
    /// <item>LOD1 (shell and window/door cards), LOD2 (massing, street-side window cards) and a stand-in, made once for the
    /// D type and shared by every copy (one vertex-colour material, instancing on);</item>
    /// <item>untouched: every door, shutter, storage part, shelf slot and pickup (by name and contract part), every collider,
    /// so Save v2 ids and the entrance contract stay as they are.</item>
    /// </list>
    /// Then a test scene (a bazaar of copies, original and optimised, with routes), measurements on the Studio's CPU
    /// (geometry, memory, colliders, route estimates), and builds: Linux players with collision prebaking off and on
    /// (build time, size, headless load time, memory, collision probes) and the Android pilot APK (development build).
    /// Output: <c>Assets/FPSKit_Generated/DPilot/</c> (git-ignored) and <c>Build/DPilot/</c>.
    /// </summary>
    public static class FPSKitDPilot
    {
        public const string Folder = "Assets/FPSKit_Generated/DPilot";
        public const string Design = "design.D.chai-a";
        public static string ScenePath => Folder + "/DPilot.unity";
        static string ReportDir => Path.Combine(WorldGenMap.ProjectRoot, "Build", "DPilot");
        internal static readonly string[] Interactive = { "HINGE_", "ROLL_", "TSEAT_", "TLID_", "Door_", "Gate_", "Shutter_", "PICK_", "KIOSK_", "SIGN_", "GARMENT_", "PEG_", "LINESLOT_", "tseat_", "tlid_", "SHELF_" };
        internal static readonly string[] ShellWords = { "_Exterior_Walls", "_Parapets", "_Sunshade", "Foundation", "_Roof", "RF_Roof", "Plinth" };
        /// <summary>Structure and openings: never replaced by a box (a boxed wall would close the windows and the shop front).</summary>
        internal static readonly string[] StructureWords = { "Walls", "Wall_", "Stair", "Nosing", "Floor", "Slab", "Roof", "Parapet", "Column", "Beam", "Window", "Door", "Frame", "Sunshade", "Plinth", "Foundation", "Ceiling", "Railing", "Facade", "Shutter", "Glass" };
        /// <summary>Parts seen from outside: the building's shell and openings, the roof (RF_) and the street side (ST_).</summary>
        internal static readonly string[] OutsideWords = { "_Exterior_Walls", "_Parapets", "_Sunshade", "Foundation", "Plinth", "Facade", "Window", "Railing", "_Roof" };
        internal static readonly string[] OpeningWords = { "Window", "window", "Door", "Shutter", "Gate", "Grille", "WIN_", "Glass", "glass" };

        // ================================================================== report

        [Serializable] public class Rep { public string name; public int renderers, gameObjects, materials, triangles, meshes, colliders, boxColliders, meshColliders, meshColliderTris; public long meshBytes, textureBytes; }
        [Serializable] public class Result { public string id, name, status, detail; public bool pass; }
        [Serializable] public class Report
        {
            public string utc, design;
            public int passed, failed;
            public List<Result> results = new List<Result>();
            public List<Rep> representations = new List<Rep>();
            public List<string> measurements = new List<string>(), compromises = new List<string>(), notes = new List<string>();
        }
        static Report _rep;
        static void Check(string id, string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { id = id, name = name, pass = pass, status = pass ? "PASS" : "FAIL", detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[DPilot] {(pass ? "PASS" : "FAIL")} {id} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
        static void Measure(string s) { _rep.measurements.Add(s); Debug.Log("[DPilot] measured: " + s); }
        static void Compromise(string s) { _rep.compromises.Add(s); Debug.Log("[DPilot] compromise: " + s); }

        // perf.json targets (read, never typed here)
        [Serializable] class PerfDoc { public LodDoc lod; public LowDoc low_tier; }
        [Serializable] class LodDoc { public float[] bands_m; public float interior_load_radius_m; }
        [Serializable] class LowDoc { public int interior_max; }
        internal static (int lod1, int lod2, int lod0ext, int interior, float[] bands, float interiorR) Targets()
        {
            var txt = File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, "WorldPlan", "layers", "perf.json"));
            var d = JsonUtility.FromJson<PerfDoc>(txt);
            int Num(string key, int idx)
            {
                int k = txt.IndexOf("\"" + key + "\"", StringComparison.Ordinal); if (k < 0) return -1;
                int a = txt.IndexOf(':', k) + 1; var tail = txt.Substring(a).TrimStart();
                if (tail.StartsWith("[")) { var arr = tail.Substring(1, tail.IndexOf(']') - 1).Split(','); return int.Parse(arr[idx].Trim()); }
                return int.Parse(new string(tail.TakeWhile(char.IsDigit).ToArray()));
            }
            int lod0 = Num("design.D_ShopHouse", 0);   // first occurrence: lod_targets [LOD1, LOD2]
            int lod2 = Num("design.D_ShopHouse", 1);
            int ext = txt.IndexOf("\"lod0_exterior\"", StringComparison.Ordinal);
            int k2 = txt.IndexOf("\"design.D_ShopHouse\"", ext, StringComparison.Ordinal);
            int a2 = txt.IndexOf(':', k2) + 1; int e0 = int.Parse(new string(txt.Substring(a2).TrimStart().TakeWhile(char.IsDigit).ToArray()));
            return (lod0, lod2, e0, d.low_tier.interior_max, d.lod.bands_m, d.lod.interior_load_radius_m);
        }

        // ================================================================== entry points

        public static int Verify()
        {
            _rep = new Report { utc = DateTime.UtcNow.ToString("o"), design = Design };
            try { Run(); }
            catch (Exception e) { Check("DP-RUN", "pilot ran to the end", false, e.ToString()); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "d-pilot-report.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[DPilot] {_rep.passed} passed, {_rep.failed} failed");
            return _rep.failed == 0 ? 0 : 1;
        }

        static void Run()
        {
            var t = Targets();
            Measure($"targets from perf.json: LOD0 Low exterior {t.lod0ext}, interior {t.interior}, LOD1 {t.lod1}, LOD2 {t.lod2}, stand-in ~60 (his brief), bands {string.Join("/", t.bands)} m, interior radius {t.interiorR} m");
            var cs = P.LoadContracts();
            var c = cs.ByDesign[Design];
            // the prepared world asset G3b placed (never re-prepared here: that would replace the prefabs the G3b/G4 scenes use)
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuildings.PrefabFor(cs, Design));
            AssetDatabase.DeleteAsset(Folder);
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, Folder));
            AssetDatabase.Refresh();
            Inventory(orig);
            var opt = Optimise(orig, c, t);
            var sceneInfo = BuildScene(orig, opt, c);
            Measures(orig, opt, sceneInfo);
            Correctness(orig, opt, c);
        }

        // ================================================================== inventory

        internal static string Cls(Transform t, Bounds shell)
        {
            for (var q = t; q != null; q = q.parent) if (Interactive.Any(p => q.name.StartsWith(p))) return "interactive";
            if (t.name.StartsWith("COL_")) return "collider";
            var r = t.GetComponent<Renderer>(); if (!r) return "none";
            string n = t.name;
            if (n.StartsWith("RF_") || n.StartsWith("ST_") || OutsideWords.Any(w => n.Contains(w))) return "exterior";
            var b = r.bounds;   // anything else wholly outside the shell (a yard or street-side object) is exterior too
            bool outside = b.max.x < shell.min.x + 0.05f || b.min.x > shell.max.x - 0.05f || b.max.z < shell.min.z + 0.05f || b.min.z > shell.max.z - 0.05f || b.min.y > shell.max.y - 0.3f;
            return outside ? "exterior" : "interior";
        }

        internal static Bounds Shell(GameObject go)
        {
            var walls = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.Contains("_Exterior_Walls")).ToList();
            if (walls.Count == 0) walls = go.GetComponentsInChildren<MeshRenderer>(true).ToList();
            var b = walls[0].bounds; foreach (var r in walls) b.Encapsulate(r.bounds); return b;
        }

        internal static int Tris(Mesh m) { if (!m) return 0; long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3; return (int)n; }

        static void Inventory(GameObject orig)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(orig);
            var shell = Shell(go);
            var groups = go.GetComponentsInChildren<MeshRenderer>(true).GroupBy(r => Cls(r.transform, shell))
                           .ToDictionary(g => g.Key, g => (n: g.Count(), tris: g.Sum(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh))));
            Measure($"inventory of {Design}: shell {shell.size.x:F1} x {shell.size.z:F1} m, {shell.size.y:F1} m high; " + string.Join(", ", groups.Select(kv => $"{kv.Key} {kv.Value.n} renderers / {kv.Value.tris} tris")));
            var heavy = go.GetComponentsInChildren<MeshRenderer>(true).Select(r => (r, tris: Tris(r.GetComponent<MeshFilter>()?.sharedMesh))).OrderByDescending(x => x.tris).Take(25);
            Measure("heaviest renderers: " + string.Join(", ", heavy.Select(x => $"{x.r.name} [{Cls(x.r.transform, shell)}] {x.tris}")));
            UnityEngine.Object.DestroyImmediate(go);
        }

        // ================================================================== the optimised asset

        class Built { public GameObject prefab; public int lod0Ext, interior, interactive, lod1, lod2, standin; public int boxedExt, boxedInt; public List<string> boxedNames = new List<string>(); }

        /// <summary>A mesh made of the given renderers, one sub-mesh per material, in the root's space.</summary>
        static (Mesh mesh, Material[] mats) Merge(Transform root, IEnumerable<MeshRenderer> rs, string name)
        {
            var byMat = new Dictionary<Material, (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t)>();
            var order = new List<Material>();
            var w2r = root.worldToLocalMatrix;
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>(); var m = mf ? mf.sharedMesh : null; if (!m) continue;
                var l2r = w2r * r.transform.localToWorldMatrix;
                var pos = m.vertices; var nor = m.normals; var uv = m.uv; var col = m.colors;
                var mats = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var mat = mats.Length > 0 ? mats[Math.Min(s, mats.Length - 1)] : null; if (!mat) continue;
                    if (!byMat.TryGetValue(mat, out var e)) { e = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<Color>(), new List<int>()); byMat[mat] = e; order.Add(mat); }
                    var map = new Dictionary<int, int>();
                    foreach (int i in m.GetTriangles(s))
                    {
                        if (!map.TryGetValue(i, out int j))
                        {
                            j = e.v.Count; map[i] = j;
                            e.v.Add(l2r.MultiplyPoint3x4(pos[i])); e.n.Add(nor.Length == pos.Length ? l2r.MultiplyVector(nor[i]).normalized : Vector3.up);
                            e.uv.Add(uv.Length == pos.Length ? uv[i] : Vector2.zero); e.c.Add(col.Length == pos.Length ? col[i] : Color.white);
                        }
                        e.t.Add(j);
                    }
                }
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var C = new List<Color>();
            var subs = new List<List<int>>();
            foreach (var mat in order)
            {
                var e = byMat[mat]; int b0 = V.Count;
                V.AddRange(e.v); N.AddRange(e.n); UV.AddRange(e.uv); C.AddRange(e.c);
                subs.Add(e.t.Select(i => i + b0).ToList());
            }
            if (V.Count < 65000) mesh.indexFormat = IndexFormat.UInt16;
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetColors(C);
            mesh.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            return (mesh, order.ToArray());
        }

        internal static Color MatColour(Material m)
        {
            if (!m) return Color.gray;
            var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray;
            bool textured = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap");
            if (textured && c.r > 0.95f && c.g > 0.95f && c.b > 0.95f) c = new Color(0.72f, 0.66f, 0.58f);   // a white-tinted texture: plaster average (no GPU to read it here)
            c.a = 1; return c;
        }

        /// <summary>Boxes (five faces, no bottom) in the root's space, coloured per vertex: the massing language of LOD1/LOD2/stand-in.</summary>
        internal class VC
        {
            public List<Vector3> v = new List<Vector3>(); public List<Color> c = new List<Color>(); public List<Vector3> n = new List<Vector3>(); public List<int> t = new List<int>();
            public int Tris => t.Count / 3;
            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col)
            {
                int s = v.Count; var nn = Vector3.Cross(b - a, d - a).normalized;
                v.AddRange(new[] { a, b, cc, d }); for (int k = 0; k < 4; k++) { c.Add(col); n.Add(nn); }
                t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });   // clockwise from outside (until 2026-12-15 the other way round: the pilot's distance versions were inside out)
            }
            public void Box(Bounds b, Color col, bool bottom = false)
            {
                Vector3 lo = b.min, hi = b.max;
                Vector3 p000 = lo, p100 = new Vector3(hi.x, lo.y, lo.z), p110 = new Vector3(hi.x, hi.y, lo.z), p010 = new Vector3(lo.x, hi.y, lo.z);
                Vector3 p001 = new Vector3(lo.x, lo.y, hi.z), p101 = new Vector3(hi.x, lo.y, hi.z), p111 = hi, p011 = new Vector3(lo.x, hi.y, hi.z);
                var roof = col * 0.85f; roof.a = 1;
                Quad(p000, p010, p110, p100, col); Quad(p101, p111, p011, p001, col); Quad(p001, p011, p010, p000, col); Quad(p100, p110, p111, p101, col);
                Quad(p010, p011, p111, p110, roof);
                if (bottom) Quad(p000, p100, p101, p001, col);
            }
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetColors(c); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
            }
        }

        /// <summary>A flat card on the shell face nearest the opening, 2 cm proud: a window or door read at a distance.</summary>
        internal static void Card(VC vc, Bounds o, Bounds shell, Color col)
        {
            float dxMin = Mathf.Abs(o.center.x - shell.min.x), dxMax = Mathf.Abs(o.center.x - shell.max.x), dzMin = Mathf.Abs(o.center.z - shell.min.z), dzMax = Mathf.Abs(o.center.z - shell.max.z);
            float best = Mathf.Min(Mathf.Min(dxMin, dxMax), Mathf.Min(dzMin, dzMax));
            float y0 = o.min.y, y1 = o.max.y; const float e = 0.02f;
            if (best == dzMin) { float z = shell.min.z - e; vc.Quad(new Vector3(o.max.x, y0, z), new Vector3(o.max.x, y1, z), new Vector3(o.min.x, y1, z), new Vector3(o.min.x, y0, z), col); }
            else if (best == dzMax) { float z = shell.max.z + e; vc.Quad(new Vector3(o.min.x, y0, z), new Vector3(o.min.x, y1, z), new Vector3(o.max.x, y1, z), new Vector3(o.max.x, y0, z), col); }
            else if (best == dxMin) { float x = shell.min.x - e; vc.Quad(new Vector3(x, y0, o.min.z), new Vector3(x, y1, o.min.z), new Vector3(x, y1, o.max.z), new Vector3(x, y0, o.max.z), col); }
            else { float x = shell.max.x + e; vc.Quad(new Vector3(x, y0, o.max.z), new Vector3(x, y1, o.max.z), new Vector3(x, y1, o.min.z), new Vector3(x, y0, o.min.z), col); }
        }

        internal static Bounds LocalBounds(Transform root, Renderer r)
        {
            var lb = r.localBounds; var w2r = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var b = new Bounds(w2r.MultiplyPoint3x4(lb.center), Vector3.zero);
            for (int k = 0; k < 8; k++) b.Encapsulate(w2r.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// <summary>Fits a set of renderers into a triangle budget: the heaviest are replaced by their boxes (12 tris) until the
        /// total fits. Returns the renderers kept as they are and the boxes made. Every replacement is a listed compromise.</summary>
        static (List<MeshRenderer> keep, VC boxes, int boxed) FitBudget(Transform root, List<MeshRenderer> rs, int budget, List<string> names)
        {
            int total = rs.Sum(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh));
            var keep = new List<MeshRenderer>(rs); var vc = new VC(); int boxed = 0;
            foreach (var r in rs.Where(r => !StructureWords.Any(w => r.name.Contains(w))).OrderByDescending(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh)))
            {
                if (total + vc.Tris <= budget) break;
                int tr = Tris(r.GetComponent<MeshFilter>()?.sharedMesh); if (tr <= 24) break;
                keep.Remove(r); total -= tr; vc.Box(LocalBounds(root, r), MatColour(r.sharedMaterial)); boxed++;
                if (names.Count < 40) names.Add($"{r.name} ({tr} tris)");
            }
            return (keep, vc, boxed);
        }

        static Built Optimise(GameObject orig, P.Contract c, (int lod1, int lod2, int lod0ext, int interior, float[] bands, float interiorR) tg)
        {
            var b = new Built();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(orig);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = Design + " (optimised)";
            var root = go.transform; var shellW = Shell(go);
            var shell = new Bounds(root.InverseTransformPoint(shellW.center), shellW.size);
            var parts = new HashSet<string>(c.doors.Concat(c.storage).Concat(c.shelves));
            var all = go.GetComponentsInChildren<MeshRenderer>(true).ToList();
            bool IsPart(Transform t) { for (var q = t; q != null && q != root; q = q.parent) if (parts.Contains(q.name)) return true; return false; }
            var inter = all.Where(r => Cls(r.transform, shellW) == "interactive" || IsPart(r.transform)).ToList();
            var ext = all.Except(inter).Where(r => Cls(r.transform, shellW) == "exterior").ToList();
            var intr = all.Except(inter).Where(r => Cls(r.transform, shellW) == "interior").ToList();
            b.interactive = inter.Sum(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh));
            string dir = Folder + "/assets"; Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            var vcMat = FPSKitWorldGenG2.VertexColourMaterial("WorldG2VertexColour");
            var shared = new Material(vcMat) { name = "DPilot_SharedVertexColour", enableInstancing = true };
            AssetDatabase.CreateAsset(shared, dir + "/DPilot_SharedVertexColour.mat");

            // LOD0 Low-phone: exterior and interior merged by material, heaviest parts boxed to the budget
            var budgetExt = Math.Max(0, tg.lod0ext);
            var fe = FitBudget(root, ext, budgetExt, b.boxedNames); b.boxedExt = fe.boxed;
            var (em, emats) = Merge(root, fe.keep, "D_lod0_exterior");
            var exterior = Child(root, "LOD0_exterior", em, emats, dir);
            GameObject exteriorBoxes = fe.boxes.Tris > 0 ? Child(root, "LOD0_exterior_boxes", fe.boxes.ToMesh("D_lod0_exterior_boxes"), new[] { shared }, dir) : null;
            b.lod0Ext = Tris(em) + fe.boxes.Tris;
            if (b.lod0Ext > budgetExt) Compromise($"LOD0 exterior {b.lod0Ext} triangles stays above the {budgetExt} Low budget: what is left is structure and openings, which are never boxed");
            var fi = FitBudget(root, intr, tg.interior, b.boxedNames); b.boxedInt = fi.boxed;
            var (im, imats) = Merge(root, fi.keep, "D_lod0_interior");
            var interior = Child(root, "LOD0_interior", im, imats, dir);
            GameObject interiorBoxes = fi.boxes.Tris > 0 ? Child(root, "LOD0_interior_boxes", fi.boxes.ToMesh("D_lod0_interior_boxes"), new[] { shared }, dir) : null;
            b.interior = Tris(im) + fi.boxes.Tris;
            if (b.interior > tg.interior) Compromise($"interior {b.interior} triangles stays above the {tg.interior} budget: what is left is structure, which is never boxed");
            foreach (var r in ext.Concat(intr)) { var mf = r.GetComponent<MeshFilter>(); UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf); }

            // LOD1: the shell's own parts (walls, parapets, sunshades, roof, plinth) as boxes, openings as cards, fixtures as boxes
            var lod1 = new VC(); var lod2 = new VC(); var stand = new VC();
            var shellParts = orig.GetComponentsInChildren<MeshRenderer>(true).Where(r => ShellWords.Any(w => r.name.Contains(w))).ToList();
            var origRoot = orig.transform;
            var wallCol = shellParts.Where(r => r.name.Contains("_Exterior_Walls")).Select(r => MatColour(r.sharedMaterial)).DefaultIfEmpty(new Color(0.75f, 0.68f, 0.58f)).First();
            foreach (var r in shellParts) lod1.Box(LocalBounds(origRoot, r), MatColour(r.sharedMaterial));
            var openings = orig.GetComponentsInChildren<MeshRenderer>(true).Where(r => OpeningWords.Any(w => r.name.Contains(w))).Select(r => LocalBounds(origRoot, r))
                               .Where(o => o.size.y > 0.5f && o.max.y > shell.min.y).ToList();
            // merge overlapping openings (frame, leaf and glass of one window) into one card each
            var merged = new List<Bounds>();
            foreach (var o in openings.OrderBy(o => o.center.y).ThenBy(o => o.center.x))
            {
                int k = merged.FindIndex(m => m.Intersects(o));
                if (k >= 0) { var m = merged[k]; m.Encapsulate(o); merged[k] = m; } else merged.Add(o);
            }
            var glass = new Color(0.16f, 0.18f, 0.2f); var shutter = new Color(0.42f, 0.4f, 0.37f);
            foreach (var o in merged) Card(lod1, o, shell, o.min.y < shell.min.y + 0.8f ? shutter : glass);
            var fixtures = orig.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.ToLowerInvariant().Contains("tank") || r.name.ToLowerInvariant().Contains("mumty")).Select(r => (LocalBounds(origRoot, r), MatColour(r.sharedMaterial))).ToList();
            foreach (var (fb, fc) in fixtures) lod1.Box(fb, fc);
            if (lod1.Tris > tg.lod1) Compromise($"LOD1 is {lod1.Tris} triangles against the {tg.lod1} target (shell parts {shellParts.Count}, openings {merged.Count})");

            // LOD2: the shell as one block per storey band, street-side openings as cards, fixtures as boxes
            lod2.Box(shell, wallCol);
            foreach (var o in merged.Where(o => Mathf.Abs(o.center.z - shell.min.z) < 0.6f || Mathf.Abs(o.center.z - shell.max.z) < 0.6f)) Card(lod2, o, shell, o.min.y < shell.min.y + 0.8f ? shutter : glass);
            foreach (var (fb, fc) in fixtures) lod2.Box(fb, fc);
            int dropped = 0;
            while (lod2.Tris > tg.lod2 && lod2.t.Count > 30) { lod2.t.RemoveRange(lod2.t.Count - 6, 6); dropped++; }
            if (dropped > 0) Compromise($"LOD2: {dropped} window cards left out to stay within {tg.lod2} triangles");

            // stand-in: the shell block and the fixtures
            stand.Box(shell, wallCol);
            foreach (var (fb, fc) in fixtures.Take(4)) stand.Box(fb, fc);
            b.lod1 = lod1.Tris; b.lod2 = lod2.Tris; b.standin = stand.Tris;
            var l1 = Child(root, "LOD1", lod1.ToMesh("D_type_lod1"), new[] { shared }, dir);
            var l2 = Child(root, "LOD2", lod2.ToMesh("D_type_lod2"), new[] { shared }, dir);
            var l3 = Child(root, "LOD3_standin", stand.ToMesh("D_type_standin"), new[] { shared }, dir);
            foreach (var x in new[] { l1, l2, l3 }) x.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // LODGroup: LOD0 = Low exterior + interior + interactive; then LOD1, LOD2, stand-in; distances in metres
            var lod0 = new List<Renderer> { exterior.GetComponent<Renderer>(), interior.GetComponent<Renderer>() };
            if (exteriorBoxes) lod0.Add(exteriorBoxes.GetComponent<Renderer>()); if (interiorBoxes) lod0.Add(interiorBoxes.GetComponent<Renderer>());
            lod0.AddRange(go.GetComponentsInChildren<MeshRenderer>(true).Where(r => inter.Contains(r)));
            var g = go.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(0.5f, lod0.ToArray()), new LOD(0.1f, new Renderer[] { l1.GetComponent<Renderer>() }), new LOD(0.04f, new Renderer[] { l2.GetComponent<Renderer>() }), new LOD(0.01f, new Renderer[] { l3.GetComponent<Renderer>() }) });
            g.fadeMode = LODFadeMode.CrossFade; g.animateCrossFading = true;
            g.RecalculateBounds();
            var ld = go.AddComponent<BuildingLodDistances>();
            ld.lod0M = tg.bands[0]; ld.lod1M = tg.bands[1]; ld.lod2M = tg.bands[2];
            // interior: drawn only near an entrance
            var gate = go.AddComponent<BuildingInteriorGate>();
            gate.radiusM = tg.interiorR;
            gate.entrances = Enumerable.Range(0, c.entrances.Count / 2).Select(k => new Vector3(-(float)c.entrances[2 * k], 0.5f, -(float)c.entrances[2 * k + 1])).ToArray();
            gate.interior = new[] { interior.GetComponent<Renderer>() }.Concat(interiorBoxes ? new[] { interiorBoxes.GetComponent<Renderer>() } : new Renderer[0])
                            .Concat(go.GetComponentsInChildren<MeshRenderer>(true).Where(r => inter.Contains(r) && Cls(r.transform, shellW) != "exterior" && r.bounds.max.y < shellW.max.y - 0.2f && r.bounds.min.x > shellW.min.x + 0.5f && r.bounds.max.x < shellW.max.x - 0.5f && r.bounds.min.z > shellW.min.z + 0.5f && r.bounds.max.z < shellW.max.z - 0.5f)).ToArray();
            // empty leaves left by the merge (no component, no child, not a named part) are removed: fewer GameObjects
            int removed = 0;
            for (bool again = true; again;)
            {
                again = false;
                foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.childCount == 0 && t.GetComponents<Component>().Length == 1 && !parts.Contains(t.name) && !Interactive.Any(p => t.name.StartsWith(p))).ToList())
                { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; again = true; }
            }
            Measure($"optimised {Design}: LOD0 exterior {b.lod0Ext} tris ({b.boxedExt} parts boxed), interior {b.interior} tris ({b.boxedInt} boxed), interactive (kept) {b.interactive} tris; LOD1 {b.lod1}, LOD2 {b.lod2}, stand-in {b.standin}; empty objects removed {removed}; interior gate {gate.interior.Length} renderers, {gate.entrances.Length} entrances");
            if (b.boxedNames.Count > 0) Compromise("parts drawn as boxes on Low to meet the budgets: " + string.Join(", ", b.boxedNames));
            Compromise("LOD1/LOD2/stand-in colours come from material base colours; textured materials are given a plaster average (no GPU on the Studio to bake a facade texture)");
            b.prefab = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/D_chai_a_optimised.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            _built = b;
            return b;
        }
        static Built _built;

        static GameObject Child(Transform root, string name, Mesh m, Material[] mats, string dir)
        {
            AssetDatabase.CreateAsset(m, $"{dir}/{m.name}.asset");
            var o = new GameObject(name); o.transform.SetParent(root, false); o.isStatic = true;
            o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return o;
        }

        // ================================================================== the test environment

        class SceneInfo { public GameObject origRoot, optRoot, ring, sky; public DPilotBench bench; public List<Vector3> fronts = new List<Vector3>(); public AtmosphericVisibility atm; }

        /// <summary>WORLD-009 prototype candidates his brief names (metres); 250 and 300 for High/PC and major roads.</summary>
        static readonly float[] Radii = { 100f, 156f, 200f };
        static readonly float[] HighRadii = { 250f, 300f };

        /// <summary>The WORLD-009 prototype's part of the pilot scene (his items 9-15), added after the A/B baseline:
        /// a far ring of D copies out to 330 m (the shared LOD chain only: shell, massing, stand-in) so the radii have
        /// something to hide; silhouettes of Kesar Qila, Vara Spire and the horizon's mountains at their true bearings from
        /// the neighbourhood's centre, drawn at 900 m with their true angular size; the atmosphere component with the six
        /// presets; and the bench configurations: baselines A, B, B' first, then for each radius haze + culling, culling
        /// only and haze only (to separate the haze's cost from the culling's saving), then a preset tour.</summary>
        static void AtmosphereSetup(SceneInfo si, DPilotBench bench, float half)
        {
            string dir = Folder + "/assets";
            var shared = AssetDatabase.LoadAssetAtPath<Material>(dir + "/DPilot_SharedVertexColour.mat");
            Mesh L(string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/{n}.asset");
            var lod1 = L("D_type_lod1"); var lod2 = L("D_type_lod2"); var stand = L("D_type_standin");
            // far ring: streets every 24 m, copies along both sides, outside the bazaar, to 330 m
            si.ring = new GameObject("far ring (shared LOD chain)"); int n = 0;
            for (float z = -330; z <= 330; z += 24f)
                for (float x = -330; x <= 330; x += 6.2f)
                {
                    if (Mathf.Abs(x) < half + 6 && Mathf.Abs(z) < 24) continue;
                    if (x * x + z * z > 330f * 330f) continue;
                    var go = new GameObject("far D"); go.transform.SetParent(si.ring.transform, false); go.isStatic = true;
                    go.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, ((int)(z / 24f) & 1) == 0 ? 0f : 180f, 0));
                    Renderer R(string nm, Mesh m) { var o = new GameObject(nm); o.transform.SetParent(go.transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = shared; r.shadowCastingMode = ShadowCastingMode.Off; return r; }
                    var g = go.AddComponent<LODGroup>();
                    g.SetLODs(new[] { new LOD(0.1f, new[] { R("LOD1", lod1) }), new LOD(0.04f, new[] { R("LOD2", lod2) }), new LOD(0.01f, new[] { R("LOD3", stand) }) });
                    g.fadeMode = LODFadeMode.CrossFade; g.RecalculateBounds();
                    var ld = go.AddComponent<BuildingLodDistances>(); ld.lod0M = 60; ld.lod1M = 150; ld.lod2M = 150; ld.cullM = 400;
                    n++;
                }
            si.ring.SetActive(false);
            Measure($"WORLD-009 prototype: far ring of {n} D copies (shared LOD chain, 3 renderers each) from the bazaar out to 330 m");

            // silhouettes at their true bearings from the neighbourhood's centre
            var map = WorldGenMap.Load(); var src = WorldGenTerrain.Source.LoadDefault();
            double cx = map.neighbourhood.x + 384, cz = map.neighbourhood.z + 384; double eyeY = src.HeightAt(cx, cz) + 1.6;
            const float Shell = 900f;
            si.sky = new GameObject("silhouettes (Qila, Spire, mountains)");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material SM(string nm, Color col) { var m = new Material(unlit) { name = nm, renderQueue = 3000 }; m.SetColor("_BaseColor", col); AssetDatabase.CreateAsset(m, $"{dir}/{nm}.mat"); return m; }
            var parts = new List<Renderer>(); var lines = new List<string>();
            foreach (var Lm in src.D.landmarks)
            {
                double dx = Lm.x - cx, dz = Lm.z - cz, dist = Math.Sqrt(dx * dx + dz * dz);
                double baseY = Math.Max(Lm.ground, src.Base(Lm.x, Lm.z));
                float k = (float)(Shell / dist);   // true angular size at the shell
                var dirv = new Vector3((float)(dx / dist), 0, (float)(dz / dist));
                var vc = new VC(); bool tower = Lm.height > 100;
                float w = (tower ? 60f : 140f) * k, dpt = (tower ? 60f : 100f) * k;
                float y0 = (float)((baseY - eyeY) * k) + 1.6f, y1 = (float)((baseY + Lm.height - eyeY) * k) + 1.6f;
                var c0 = dirv * Shell;
                vc.Box(new Bounds(new Vector3(c0.x, (y0 + y1) / 2, c0.z), new Vector3(w, y1 - y0, dpt)), Color.white);
                var go = new GameObject(Lm.name); go.transform.SetParent(si.sky.transform, false);
                var mesh = vc.ToMesh("SIL_" + Lm.key); AssetDatabase.CreateAsset(mesh, $"{dir}/SIL_{Lm.key}.asset");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = SM("SIL_" + Lm.key.Replace('.', '_'), tower ? new Color(0.42f, 0.46f, 0.52f) : new Color(0.52f, 0.43f, 0.34f)); r.shadowCastingMode = ShadowCastingMode.Off;
                parts.Add(r);
                lines.Add($"{Lm.name}: {dist / 1000:F1} km at bearing {Mathf.Atan2((float)dx, (float)dz) * Mathf.Rad2Deg:F0} deg, top {Math.Atan2(baseY + Lm.height - eyeY, dist) * Mathf.Rad2Deg:F2} deg above the eye");
            }
            // the mountains: the horizon's elevation angle every 2 degrees from 1.5 km to 25 km, as a band at the shell
            var hv = new List<Vector3>(); var ht = new List<int>(); float maxAng = -90;
            for (int i = 0; i <= 180; i++)
            {
                float a = i * 2f * Mathf.Deg2Rad; double best = -0.02;
                for (double r = 1500; r <= 25000; r += 250)
                {
                    double x = cx + Math.Sin(a) * r, z = cz + Math.Cos(a) * r;
                    double h; try { h = src.HeightAt(x, z); } catch { continue; }
                    if (double.IsNaN(h)) continue;
                    best = Math.Max(best, (h - eyeY) / r);
                }
                float ang = (float)Math.Atan(best); maxAng = Mathf.Max(maxAng, ang * Mathf.Rad2Deg);
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                hv.Add(d * Shell + Vector3.up * (1.6f - 0.02f * Shell)); hv.Add(d * Shell + Vector3.up * (1.6f + Mathf.Tan(ang) * Shell));
                if (i > 0) { int b0 = hv.Count - 4; ht.AddRange(new[] { b0, b0 + 1, b0 + 3, b0, b0 + 3, b0 + 2 }); }
            }
            var hm = new Mesh { name = "SIL_mountains" }; hm.SetVertices(hv); hm.SetTriangles(ht, 0); hm.RecalculateNormals(); hm.RecalculateBounds();
            AssetDatabase.CreateAsset(hm, $"{dir}/SIL_mountains.asset");
            var mgo = new GameObject("mountains"); mgo.transform.SetParent(si.sky.transform, false);
            mgo.AddComponent<MeshFilter>().sharedMesh = hm; var mr = mgo.AddComponent<MeshRenderer>(); mr.sharedMaterial = SM("SIL_mountains", new Color(0.45f, 0.42f, 0.40f)); mr.shadowCastingMode = ShadowCastingMode.Off;
            parts.Add(mr);
            Measure($"silhouettes from the neighbourhood's centre (drawn at {Shell} m with their true angular size, after the haze, hidden by nearer geometry): " + string.Join("; ", lines) + $"; mountains up to {maxAng:F2} deg");

            // the atmosphere component (off for the baselines)
            var hazeMat = new Material(Shader.Find("Hidden/FPSKit/RadialAtmosphere")) { name = "DPilot_RadialAtmosphere" };
            AssetDatabase.CreateAsset(hazeMat, $"{dir}/DPilot_RadialAtmosphere.mat");
            var atmGo = new GameObject("atmospheric visibility (WORLD-009 prototype)");
            var atm = atmGo.AddComponent<AtmosphericVisibility>();
            atm.presets = AtmosphericVisibility.DefaultPresets(); atm.hazeMaterial = hazeMat; atm.silhouettes = parts.ToArray(); atm.enabled = false;
            si.atm = atm;
            si.sky.SetActive(false);   // the baselines have no silhouettes; the depth texture is asked for only by the haze pass

            // configurations: baselines first (no haze), then the radii, then the preset tour
            var fast = new[] { "street walk (fast)", "distance 0-330 m (fast)" };
            bench.routes.Add(new DPilotBench.Route { name = fast[0], speedMps = 4f, points = new[] { new Vector3(-half, 1.6f, 0), new Vector3(half, 1.6f, 0) } });
            bench.routes.Add(new DPilotBench.Route { name = fast[1], speedMps = 12f, points = new[] { new Vector3(0, 1.6f, 0), new Vector3(330, 1.6f, 0) } });
            bench.routes.Add(new DPilotBench.Route { name = "look down the street", speedMps = 0.2f, points = new[] { new Vector3(-half, 1.6f, 0), new Vector3(-half + 1.6f, 1.6f, 0) } });
            var main = new[] { "street walk", "into a shop", "distance 0-400 m" };
            bench.configs[0].onlyRoutes = main; bench.configs[1].onlyRoutes = main;
            // the short bench (Test Lab scenario 2): A, B, B' and haze + cull at 100/156/200 m
            bench.configs[0].inShort = true; bench.configs[1].inShort = true;
            bench.configs.Add(new DPilotBench.Config { name = "B' optimised + far ring, no haze", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, onlyRoutes = fast, inShort = true });
            foreach (var r in Radii)
            {
                bench.configs.Add(new DPilotBench.Config { name = $"haze + cull {r:F0} m", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, visibilityM = r, haze = true, cull = true, onlyRoutes = fast, inShort = true });
                bench.configs.Add(new DPilotBench.Config { name = $"cull only {r:F0} m", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, visibilityM = r, haze = false, cull = true, onlyRoutes = fast });
                bench.configs.Add(new DPilotBench.Config { name = $"haze only {r:F0} m", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, visibilityM = r, haze = true, cull = false, onlyRoutes = fast });
            }
            foreach (var r in HighRadii)
                bench.configs.Add(new DPilotBench.Config { name = $"haze + cull {r:F0} m (High/PC candidate)", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, visibilityM = r, haze = true, cull = true, onlyRoutes = fast });
            for (int p = 0; p < atm.presets.Count; p++)
                bench.configs.Add(new DPilotBench.Config { name = $"preset {atm.presets[p].name} (156 m)", root = si.optRoot, alsoOn = new[] { si.ring, si.sky }, visibilityM = 156f, haze = true, cull = true, preset = p, onlyRoutes = new[] { "look down the street" } });
        }

        /// <summary>A bazaar: two facing rows of D copies across a 12 m street, original and optimised in the same places
        /// (one root each), routes along the street, into one shop and out to the LOD distances.</summary>
        static SceneInfo BuildScene(GameObject orig, Built opt, P.Contract c)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var si = new SceneInfo();
            const int perRow = 10; const float street = 12f;
            float w = (float)c.width, depth = (float)c.depth;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "ground"; ground.transform.localScale = new Vector3(80, 1, 80); ground.isStatic = true;
            ground.transform.position = new Vector3(0, -0.01f, 0);
            si.origRoot = new GameObject("A original"); si.optRoot = new GameObject("B optimised");
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < perRow; i++)
                {
                    float x = (i - perRow / 2f + 0.5f) * w;
                    float z = side == 0 ? street / 2 : -street / 2;
                    // the design's front faces the street: model -z is away from the street (G3B-11b), so yaw 0 puts the plot at +z
                    var rot = Quaternion.Euler(0, side == 0 ? 180f : 0f, 0);
                    var pos = new Vector3(x, 0, z);
                    foreach (var (root, src) in new[] { (si.origRoot, orig), (si.optRoot, opt.prefab) })
                    {
                        var g = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                        g.transform.SetParent(root.transform, false); g.transform.SetPositionAndRotation(pos, rot);
                    }
                    if (side == 0) si.fronts.Add(pos);
                }
            var cam = Camera.main; cam.farClipPlane = 1000f; cam.fieldOfView = 60f;
            var bench = new GameObject("DPilotBench").AddComponent<DPilotBench>();
            bench.configs.Add(new DPilotBench.Config { name = "A original", root = si.origRoot });
            bench.configs.Add(new DPilotBench.Config { name = "B optimised", root = si.optRoot });
            float half = perRow * w / 2 + 10;
            bench.routes.Add(new DPilotBench.Route { name = "street walk", speedMps = 1.4f, points = new[] { new Vector3(-half, 1.6f, 0), new Vector3(half, 1.6f, 0), new Vector3(half, 1.6f, -1), new Vector3(-half, 1.6f, -1) } });
            // into one shop through its first entrance (the contract's), to the back of the shop and out again
            var shop = si.fronts[perRow / 2];
            var e = new Vector3(shop.x + (float)c.entrances[0], 1.6f, shop.z);
            bench.routes.Add(new DPilotBench.Route { name = "into a shop", speedMps = 1.0f, points = new[] { new Vector3(e.x, 1.6f, 0), e, e + new Vector3(0, 0, 6f), e, new Vector3(e.x, 1.6f, 0) } });
            // the LOD bands: back away down the street axis to 400 m and return
            bench.routes.Add(new DPilotBench.Route { name = "distance 0-400 m", speedMps = 8f, points = new[] { new Vector3(half, 1.6f, 0), new Vector3(half + 400, 1.6f, 0), new Vector3(half, 1.6f, 0) } });
            // probes: the shop floor behind the entrance, the yard, the street
            bench.probes = new[] { new Vector3(e.x, 1.5f, e.z + 1.5f), new Vector3(shop.x, 1.5f, shop.z + depth - 1.5f), new Vector3(0, 1.5f, 0) };   // 1.5 m up: under the first floor
            bench.probeExpectY = new[] { 0f, 0f, 0f };
            si.bench = bench;
            AtmosphereSetup(si, bench, half);
            si.origRoot.SetActive(true); si.optRoot.SetActive(true);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return si;
        }

        // ================================================================== measurements (CPU, the Studio)

        static Rep Count(string name, GameObject root)
        {
            var rep = new Rep { name = name };
            var rs = root.GetComponentsInChildren<MeshRenderer>(true);
            var lodGroups = root.GetComponentsInChildren<LODGroup>(true);
            var lod0Only = new HashSet<Renderer>(lodGroups.SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers)));
            rep.renderers = rs.Length; rep.gameObjects = root.GetComponentsInChildren<Transform>(true).Length;
            var mats = rs.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList(); rep.materials = mats.Count;
            var meshes = rs.Select(r => r.GetComponent<MeshFilter>()?.sharedMesh).Where(m => m).Distinct().ToList(); rep.meshes = meshes.Count;
            rep.triangles = rs.Where(r => !lod0Only.Contains(r)).Sum(r => Tris(r.GetComponent<MeshFilter>()?.sharedMesh));
            rep.meshBytes = meshes.Sum(m => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m));
            var tex = mats.SelectMany(m => m.GetTexturePropertyNameIDs().Select(id => m.GetTexture(id))).Where(t => t).Distinct().ToList();
            rep.textureBytes = tex.Sum(t => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t));
            var cols = root.GetComponentsInChildren<Collider>(true);
            rep.colliders = cols.Length; rep.boxColliders = cols.Count(x => x is BoxCollider);
            var mc = cols.OfType<MeshCollider>().ToList(); rep.meshColliders = mc.Count; rep.meshColliderTris = mc.Sum(x => Tris(x.sharedMesh));
            return rep;
        }

        /// <summary>Visible triangles and draw estimate (one per sub-mesh, before batching) at points along the routes, from the
        /// camera's frustum and each copy's LOD band by distance: a theoretical estimate, not a GPU measurement.</summary>
        static (long tris, int draws, int renderers) Estimate(GameObject root, Vector3 eye, Vector3 fwd, bool lod) => Estimate(root, eye, fwd, lod, -1f);

        /// <summary>The LOD a copy shows at distance d (metres), as BuildingLodDistances sets it, with an optional cull cap; -1 = culled.</summary>
        static int LodAt(BuildingLodDistances ld, int count, float d, float cap)
        {
            float cull = cap > 0 ? Mathf.Min(ld.cullM, cap) : ld.cullM;
            if (d > cull) return -1;
            var at = new[] { ld.lod0M, ld.lod1M, ld.lod2M };
            for (int i = 0; i < count - 1; i++) if (d <= Mathf.Min(at[Math.Min(i, 2)], cull)) return i;
            return count - 1;
        }

        static (long tris, int draws, int renderers) Estimate(GameObject root, Vector3 eye, Vector3 fwd, bool lod, float cap)
        {
            var cam = Camera.main; cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(fwd));
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            long tris = 0; int draws = 0, rn = 0;
            foreach (Transform copy in root.transform)
            {
                var g = copy.GetComponent<LODGroup>();
                IEnumerable<Renderer> rs;
                if (g && lod)
                {
                    var ld = copy.GetComponent<BuildingLodDistances>();
                    float d = Vector3.Distance(eye, g.transform.TransformPoint(g.localReferencePoint));
                    var lods = g.GetLODs();
                    int k = LodAt(ld, g.GetLODs().Length, d, cap);
                    if (k < 0) continue;
                    rs = lods[Math.Min(k, lods.Length - 1)].renderers;
                    var gate = copy.GetComponent<BuildingInteriorGate>();
                    if (k == 0 && gate)
                    {
                        float best = gate.entrances.Select(e => Vector3.Distance(copy.TransformPoint(e), eye)).DefaultIfEmpty(1e9f).Min();
                        if (best > gate.radiusM) rs = rs.Except(gate.interior);
                    }
                }
                else rs = copy.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rs)
                {
                    if (!r || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) continue;
                    rn++; draws += m.subMeshCount; tris += Tris(m);
                }
            }
            return (tris, draws, rn);
        }

        static void Measures(GameObject orig, Built opt, SceneInfo si)
        {
            var o1 = (GameObject)PrefabUtility.InstantiatePrefab(orig); var p1 = (GameObject)PrefabUtility.InstantiatePrefab(opt.prefab);
            var a = Count("original (one copy)", o1); var b = Count("optimised (one copy, LOD0 counted)", p1);
            _rep.representations.Add(a); _rep.representations.Add(b);
            string Pct(double x, double y) => y > 0 ? $"{(x - y) / y * 100:+0;-0} %" : "n/a";
            Measure($"one copy, original -> optimised: renderers {a.renderers} -> {b.renderers} ({Pct(b.renderers, a.renderers)}), GameObjects {a.gameObjects} -> {b.gameObjects} ({Pct(b.gameObjects, a.gameObjects)}), " +
                    $"materials {a.materials} -> {b.materials}, LOD0 triangles {a.triangles} -> {b.triangles} ({Pct(b.triangles, a.triangles)}), meshes {a.meshes} -> {b.meshes}, " +
                    $"mesh memory {a.meshBytes / 1024} -> {b.meshBytes / 1024} KB (the original's meshes live in the FBX), texture memory {a.textureBytes >> 20} -> {b.textureBytes >> 20} MB (editor sizes), " +
                    $"colliders {a.colliders} ({a.boxColliders} box, {a.meshColliders} mesh, {a.meshColliderTris} tris) -> {b.colliders}");
            Measure($"per-type LOD chain (shared by every D copy): LOD1 {opt.lod1} tris, LOD2 {opt.lod2} tris, stand-in {opt.standin} tris, one shared vertex-colour material with instancing on");
            UnityEngine.Object.DestroyImmediate(o1); UnityEngine.Object.DestroyImmediate(p1);
            // the bazaar: route sample estimates
            var lines = new List<string>();
            foreach (var r in si.bench.routes)
            {
                long ta = 0, tb = 0; int da = 0, db = 0, n = 0;
                for (int i = 1; i < r.points.Length; i++)
                    for (float f = 0; f < 1; f += 0.1f)
                    {
                        var p = Vector3.Lerp(r.points[i - 1], r.points[i], f); var fwd = r.points[i] - r.points[i - 1]; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                        var ea = Estimate(si.origRoot, p, fwd, false); var eb = Estimate(si.optRoot, p, fwd, true);
                        ta += ea.tris; tb += eb.tris; da += ea.draws; db += eb.draws; n++;
                    }
                lines.Add($"{r.name}: visible triangles {ta / n / 1000}k -> {tb / n / 1000}k ({Pct(tb, ta)}), draws before batching {da / n} -> {db / n} ({Pct(db, da)})");
            }
            Measure("bazaar (20 copies) route averages, theoretical estimate from frustum and LOD bands (not a GPU measurement): " + string.Join("; ", lines));
            AtmosphereEstimates(si);
            var ca = Count("bazaar original", si.origRoot); var cb = Count("bazaar optimised", si.optRoot);
            _rep.representations.Add(ca); _rep.representations.Add(cb);
            Measure($"bazaar of 20: renderers {ca.renderers} -> {cb.renderers}, GameObjects {ca.gameObjects} -> {cb.gameObjects}, triangles (LOD0) {ca.triangles / 1000}k -> {cb.triangles / 1000}k, mesh colliders {ca.meshColliders} -> {cb.meshColliders}");
        }

        /// <summary>Visible triangles, renderers and draws (before batching) along the fast routes for B' (no haze) and each
        /// radius with culling at the radius: the culling's share of the saving. Haze adds no geometry: its cost is one
        /// full-screen pass (a GPU cost, measured only on the phone). Theoretical (frustum + LOD bands + radius), CPU.</summary>
        static void AtmosphereEstimates(SceneInfo si)
        {
            si.optRoot.SetActive(true); si.ring.SetActive(true);
            var routes = si.bench.routes.Where(r => r.name.EndsWith("(fast)")).ToList();
            var lines = new List<string>();
            (long t, int d, int r) Avg(float cap)
            {
                long t = 0; int d = 0, rr = 0, n = 0;
                foreach (var ro in routes)
                    for (int i = 1; i < ro.points.Length; i++)
                        for (float f = 0; f < 1; f += 0.05f)
                        {
                            var p = Vector3.Lerp(ro.points[i - 1], ro.points[i], f); var fwd = ro.points[i] - ro.points[i - 1]; fwd.y = 0;
                            var a = Estimate(si.optRoot, p, fwd, true, cap); var b = Estimate(si.ring, p, fwd, true, cap);
                            t += a.tris + b.tris; d += a.draws + b.draws; rr += a.renderers + b.renderers; n++;
                        }
                return (t / n, d / n, rr / n);
            }
            var b0 = Avg(-1f);
            lines.Add($"B' (no haze, cull 400 m): {b0.t / 1000.0:F1}k triangles, {b0.r} renderers, {b0.d} draws");
            foreach (var r in Radii.Concat(HighRadii))
            {
                var x = Avg(r);
                string P(double a, double b) => b > 0 ? $"{(a - b) / b * 100:+0;-0} %" : "n/a";
                lines.Add($"{r:F0} m: {x.t / 1000.0:F1}k triangles ({P(x.t, b0.t)}), {x.r} renderers ({P(x.r, b0.r)}), {x.d} draws ({P(x.d, b0.d)})");
            }
            Measure("WORLD-009 culling benefit, CPU estimate along the fast routes (bazaar + far ring, optimised D, frustum + LOD bands + radius; haze adds no geometry, its cost is one full-screen pass measured only on a GPU): " + string.Join("; ", lines));
            si.ring.SetActive(false);
        }

        // ================================================================== correctness

        static void Correctness(GameObject orig, Built opt, P.Contract c)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(opt.prefab);
            var og = (GameObject)PrefabUtility.InstantiatePrefab(orig);
            var names = new HashSet<string>(go.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            var missing = c.doors.Concat(c.storage).Concat(c.shelves).Where(p => !names.Contains(p)).ToList();
            Check("DP-01", "Every contract part (doors, storage, shelf slots) survives the optimisation by name: Save v2 ids and the entrance contract are unchanged",
                  missing.Count == 0, $"{c.doors.Count} doors, {c.storage.Count} storage, {c.shelves.Count} shelf slots; missing {missing.Count} {string.Join(", ", missing.Take(6))}");
            var doors = go.GetComponentsInChildren<InspectionDoor>(true); var odoors = og.GetComponentsInChildren<InspectionDoor>(true);
            int moved = 0;
            foreach (var d in doors.Where(d => !d.locked))
            {
                var before = d.transform.localPosition + d.transform.localEulerAngles;
                d.OpenNow(); var o = d.transform.localPosition + d.transform.localEulerAngles; d.CloseNow(); var s = d.transform.localPosition + d.transform.localEulerAngles;
                if ((o - s).sqrMagnitude > 1e-6f) moved++;
            }
            Check("DP-02", "Interactive doors, shutters and lids work in the optimised copy as in the original (each unlocked mover changes pose between open and shut)",
                  doors.Length == odoors.Length && doors.Length > 0 && moved == doors.Count(d => !d.locked && (d.openPosition != d.closedPosition || d.openRotation != d.closedRotation)),
                  $"{doors.Length} movers (original {odoors.Length}), {moved} change pose, {doors.Count(d => d.locked)} locked");
            var oc = og.GetComponentsInChildren<Collider>(true).Length; var nc = go.GetComponentsInChildren<Collider>(true).Length;
            Check("DP-03", "Collision is unchanged by the rendering optimisation (same colliders as the original)", oc == nc, $"{oc} -> {nc}");
            var lg = go.GetComponent<LODGroup>().GetLODs();
            Check("DP-04", "LOD chain within the per-type targets (LOD1, LOD2, stand-in ~60) and the Low budgets (LOD0 exterior, interior)",
                  opt.lod1 <= Targets().lod1 * 1.05 && opt.lod2 <= Targets().lod2 * 1.05 && opt.standin <= 72 && opt.lod0Ext <= Targets().lod0ext * 1.05 && opt.interior <= Targets().interior * 1.05,
                  $"LOD0 exterior {opt.lod0Ext}/{Targets().lod0ext}, interior {opt.interior}/{Targets().interior}, LOD1 {opt.lod1}/{Targets().lod1}, LOD2 {opt.lod2}/{Targets().lod2}, stand-in {opt.standin}/60; {lg.Length} LODs");
            // Save v2: a door and a storage record on this copy resolve against the optimised asset's parts
            var w = new SaveV2.World { worldId = "W-dpilot" };
            var r = w.RegionFor("R_00_00");
            if (c.doors.Count > 0) r.doors.Add(new SaveV2.Door { slot = "SLT-PILOT", part = c.doors[0], locked = true });
            if (c.storage.Count > 0) r.containers.Add(new SaveV2.Container { slot = "SLT-PILOT", part = c.storage[0] });
            bool resolves = r.doors.All(d => names.Contains(d.part)) && r.containers.All(x => names.Contains(x.part));
            Check("DP-05", "Save-state preservation: Save v2 door and storage records (keyed by placement id and part id) resolve against the optimised copy", resolves, $"{r.doors.Count} door, {r.containers.Count} storage records");
            TestLabChecks();
            UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(og);
        }

        /// <summary>DP-06: the Test Lab intent filter is in the pilot's Test Lab APK and nowhere in the game's manifests (the hook
        /// is inert unless the pilot build switches it on). DP-07: the logcat chunks rebuild the results exactly.</summary>
        static void TestLabChecks()
        {
            const string sample = "<?xml version=\"1.0\" encoding=\"utf-8\"?><manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application><activity android:name=\"Main\"><intent-filter><action android:name=\"android.intent.action.MAIN\" /><category android:name=\"android.intent.category.LAUNCHER\" /></intent-filter></activity><activity android:name=\"Other\" /></application></manifest>";
            bool inertOff = FPSKitDPilotTestLab.AddTestLoop(sample, false) == sample;
            var on = FPSKitDPilotTestLab.AddTestLoop(sample, true);
            bool addsToLauncherOnly = on.Contains(FPSKitDPilotTestLab.Action) && on.Contains(FPSKitDPilotTestLab.Mime)
                                      && System.Text.RegularExpressions.Regex.Matches(on, System.Text.RegularExpressions.Regex.Escape(FPSKitDPilotTestLab.Action)).Count == 1
                                      && on.IndexOf(FPSKitDPilotTestLab.Action, StringComparison.Ordinal) < on.IndexOf("\"Other\"", StringComparison.Ordinal);
            var gameManifests = Directory.GetFiles("Assets", "*.xml", SearchOption.AllDirectories).Where(f => Path.GetFileName(f).IndexOf("AndroidManifest", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            var gameWithLoop = gameManifests.Where(f => File.ReadAllText(f).Contains(FPSKitDPilotTestLab.Action)).ToList();
            bool flagOff = !FPSKitDPilotTestLab.Active;
            string apk = Path.Combine("Build", "DPilot", "DPilot-testlab.apk"), plain = Path.Combine("Build", "DPilot", "DPilot.apk");
            string apkState = "not built yet (pending)"; bool apkOk = true;
            string Dump(string f)
            {
                var bt = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "SDK", "build-tools");
                var aapt = Directory.Exists(bt) ? Directory.GetDirectories(bt).OrderByDescending(d => d, StringComparer.Ordinal).Select(d => Path.Combine(d, "aapt2")).FirstOrDefault(File.Exists) : null;
                if (aapt == null) return null;
                var psi = new System.Diagnostics.ProcessStartInfo(aapt, $"dump xmltree --file AndroidManifest.xml \"{f}\"") { RedirectStandardOutput = true, UseShellExecute = false };
                using var pr = System.Diagnostics.Process.Start(psi); var o = pr.StandardOutput.ReadToEnd(); pr.WaitForExit(); return o;
            }
            if (File.Exists(apk))
            {
                var x = Dump(apk);
                if (x == null) { apkOk = false; apkState = "aapt2 not found (no Android SDK here)"; }
                else { apkOk = x.Contains(FPSKitDPilotTestLab.Action) && x.Contains(FPSKitDPilotTestLab.Mime); apkState = apkOk ? "TEST_LOOP + application/javascript in its manifest" : "TEST_LOOP filter MISSING from its manifest"; }
            }
            string plainState = "not built";
            if (File.Exists(plain)) { var x = Dump(plain); if (x != null) { plainState = x.Contains(FPSKitDPilotTestLab.Action) ? "HAS the filter" : "no filter"; if (x.Contains(FPSKitDPilotTestLab.Action)) apkOk = false; } }
            Check("DP-06", "Firebase Test Lab start: the TEST_LOOP intent filter (application/javascript) is in the pilot's Test Lab APK only; the game's manifests never carry it and the hook is inert unless the pilot build switches it on",
                  inertOff && addsToLauncherOnly && gameWithLoop.Count == 0 && flagOff && apkOk,
                  $"hook inert when off {inertOff}, adds to the launcher activity only {addsToLauncherOnly}, flag off now {flagOff}; project manifests {gameManifests.Count}, with the filter {gameWithLoop.Count}; DPilot-testlab.apk: {apkState}; DPilot.apk (phone build): {plainState}");
            // DP-07: logcat chunks round trip (the same rule as Tools/dpilot-from-logcat.py)
            var text = "{\"a\":\"" + new string('x', 2500) + " end \"}";
            var parts = DPilotBench.Chunks(text, "R1");
            var back = string.Concat(parts.Select(c => { int sp = c.IndexOf(' '), sp2 = c.IndexOf(' ', sp + 1); return c.Substring(sp2 + 1); }));
            Check("DP-07", "Results in logcat: the numbered DPILOT_JSON chunks rebuild the JSON exactly", back == text && parts.Count == 3 && parts[2].StartsWith("R1 3/3 "), $"{parts.Count} chunks");
        }

        // ================================================================== builds (Studio)

        /// <summary>Reads (name null) or sets the Android native debug symbol level by name, through reflection: the Android
        /// editor module exists only where Android support is installed (the Studio), not on every machine that compiles this.</summary>
        static string AndroidSymbols(string name)
        {
            var t = Type.GetType("UnityEditor.Android.UserBuildSettings+DebugSymbols, UnityEditor.Android.Extensions");
            var prop = t?.GetProperty("level", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop == null) { if (name != null) Debug.LogWarning("[DPilot] Android debug-symbol setting not found; left as is"); return null; }
            var old = prop.GetValue(null)?.ToString();
            if (name != null) prop.SetValue(null, Enum.Parse(prop.PropertyType, name));
            return old;
        }

        /// <summary>The pilot's Android APK for his spare phone (development build, so the render counters are readable): the
        /// pilot scene only, its own application id (the game's id + ".dpilot", so it never replaces the game on a phone), the
        /// approved Android settings (IL2CPP, ARMv7 + ARM64, minSdk 26, targetSdk 36), debug-signed by Unity (no release
        /// keys on the Studio). Every Player Setting it changes is restored. Never installed by this tool.</summary>
        // No x86_64 variant: Unity 6000.6 removed x86_64 as an Android target ("Target architecture x86_64 is no longer
        // supported and has been removed"; it built ARM64 only, job 20261214-152043). Waydroid needs ARM translation instead.

        /// <summary>How long the bench runs, from the scene's own configurations and routes (settle + route length / speed).</summary>
        static string BenchTiming()
        {
            var bench = UnityEngine.Object.FindAnyObjectByType<DPilotBench>(FindObjectsInactive.Include);
            if (!bench) return "no bench in the scene";
            float Len(DPilotBench.Route r) { float l = 0; for (int i = 1; i < r.points.Length; i++) l += Vector3.Distance(r.points[i - 1], r.points[i]); return Mathf.Max(1f, l / Mathf.Max(0.1f, r.speedMps)); }
            float Total(int sc) => bench.configs.Where(c => c.root && DPilotBench.Runs(c, sc)).Sum(c => bench.settleS + bench.routes.Where(r => c.onlyRoutes.Length == 0 || Array.IndexOf(c.onlyRoutes, r.name) >= 0).Sum(Len));
            var per = bench.configs.Where(c => c.root).Select(c => (c.name, s: bench.settleS + bench.routes.Where(r => c.onlyRoutes.Length == 0 || Array.IndexOf(c.onlyRoutes, r.name) >= 0).Sum(Len))).ToList();
            return $"scenario 1 (full, also when opened by hand) {Total(1):F0} s, scenario 2 (short) {Total(2):F0} s [{string.Join(", ", bench.configs.Where(c => c.root && c.inShort).Select(c => c.name))}]; {per.Sum(x => x.s):F0} s in all ({per.Count} configurations; routes: {string.Join(", ", bench.routes.Select(r => $"{r.name} {Len(r):F0} s"))}; per configuration: {string.Join(", ", per.Select(x => $"{x.name} {x.s:F0} s"))})";
        }

        public static int BuildAndroid(string outDir) => BuildAndroid(outDir, false);

        /// <summary>The Firebase Test Lab variant (his request 2026-12-14): the same build, written as DPilot-testlab.apk, with
        /// the TEST_LOOP intent filter added to its launcher activity by <see cref="FPSKitDPilotTestLab"/> (on only during
        /// this build). Never uploaded by this tool.</summary>
        public static int BuildAndroidTestLab(string outDir) => BuildAndroid(outDir, true);

        static int BuildAndroid(string outDir, bool testLab)
        {
            var nt = UnityEditor.Build.NamedBuildTarget.Android;
            string id0 = PlayerSettings.GetApplicationIdentifier(nt), name0 = PlayerSettings.productName;
            var backend0 = PlayerSettings.GetScriptingBackend(nt); var arch0 = PlayerSettings.Android.targetArchitectures;
            var min0 = PlayerSettings.Android.minSdkVersion; var target0 = PlayerSettings.Android.targetSdkVersion; bool ks0 = PlayerSettings.Android.useCustomKeystore;
            bool aab0 = EditorUserBuildSettings.buildAppBundle; bool dev0 = EditorUserBuildSettings.development;
            var sym0 = AndroidSymbols(null);
            try
            {
                if (string.IsNullOrWhiteSpace(id0) || !System.Text.RegularExpressions.Regex.IsMatch(id0, @"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$"))
                    throw new Exception($"the game's Android id '{id0}' is not set or not valid");
                string id = id0 + ".dpilot";
                PlayerSettings.SetApplicationIdentifier(nt, id);
                PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26; PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
                // no native debug symbols: a development IL2CPP build for two ABIs wrote 1.99 GB with them (job 20261214-103202)
                AndroidSymbols("None");
                var sw = Stopwatch.StartNew();
                string apk = Path.Combine(outDir, testLab ? "DPilot-testlab.apk" : "DPilot.apk");
                EditorSceneManager.OpenScene(ScenePath);
                Debug.Log($"[DPilot] bench timing: {BenchTiming()}");
                Directory.CreateDirectory(outDir);
                FPSKitDPilotTestLab.Active = testLab;
                UnityEditor.Build.Reporting.BuildReport rep;
                try
                {
                    rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath }, locationPathName = apk, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
                        options = BuildOptions.Development,
                    });
                }
                finally { FPSKitDPilotTestLab.Active = false; }
                var s = rep.summary;
                long apkBytes = File.Exists(apk) ? new FileInfo(apk).Length : 0;
                var info = $"{{\"tag\":\"{(testLab ? "android-testlab" : "android")}\",\"abis\":\"{PlayerSettings.Android.targetArchitectures}\",\"id\":\"{id}\",\"development\":true,\"prebake\":{PlayerSettings.bakeCollisionMeshes.ToString().ToLowerInvariant()},\"result\":\"{s.result}\",\"seconds\":{sw.Elapsed.TotalSeconds:F1},\"bytes\":{s.totalSize},\"apkBytes\":{apkBytes}}}";
                foreach (var pa in rep.packedAssets.SelectMany(x => x.contents).GroupBy(c => c.type?.Name ?? "?").Select(g => (g.Key, b: g.Sum(c => (long)c.packedSize))).OrderByDescending(x => x.b).Take(8))
                    Debug.Log($"[DPilot] android packed {pa.Key}: {pa.b / 1048576.0:F1} MB");
                File.WriteAllText(Path.Combine(outDir, testLab ? "build-android-testlab.json" : "build-android.json"), info);
                Debug.Log($"[DPilot] build android: {info}");
                return s.result == BuildResult.Succeeded ? 0 : 1;
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(nt, id0); PlayerSettings.productName = name0;
                PlayerSettings.SetScriptingBackend(nt, backend0); PlayerSettings.Android.targetArchitectures = arch0;
                PlayerSettings.Android.minSdkVersion = min0; PlayerSettings.Android.targetSdkVersion = target0; PlayerSettings.Android.useCustomKeystore = ks0;
                EditorUserBuildSettings.buildAppBundle = aab0; EditorUserBuildSettings.development = dev0;
                if (sym0 != null) AndroidSymbols(sym0);
            }
        }

        /// <summary>A Linux player of the pilot scene, with collision prebaking as set or forced off/on for the comparison;
        /// restores the project setting afterwards. Writes build time and size to Build/DPilot/build-&lt;tag&gt;.json.</summary>
        public static int BuildLinux(string outDir, string tag, bool? prebake)
        {
            bool before = PlayerSettings.bakeCollisionMeshes;
            try
            {
                if (prebake.HasValue) PlayerSettings.bakeCollisionMeshes = prebake.Value;
                var sw = Stopwatch.StartNew();
                var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath }, locationPathName = Path.Combine(outDir, tag, "DPilot.x86_64"),
                    target = BuildTarget.StandaloneLinux64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None,
                });
                var s = rep.summary;
                var info = $"{{\"tag\":\"{tag}\",\"prebake\":{PlayerSettings.bakeCollisionMeshes.ToString().ToLowerInvariant()},\"result\":\"{s.result}\",\"seconds\":{sw.Elapsed.TotalSeconds:F1},\"bytes\":{s.totalSize}}}";
                Directory.CreateDirectory(Path.Combine(outDir, tag));
                File.WriteAllText(Path.Combine(outDir, $"build-{tag}.json"), info);
                Debug.Log($"[DPilot] build {tag}: {info}");
                return s.result == BuildResult.Succeeded ? 0 : 1;
            }
            finally { PlayerSettings.bakeCollisionMeshes = before; }
        }
    }
}
#endif
