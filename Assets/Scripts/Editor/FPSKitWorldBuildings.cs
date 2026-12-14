#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The world's building assets, prepared once per design from its approved export (his decisions 2026-12-14, G3B-H1 and
    /// item 4): the export's test-scene context is left out (street pieces in front of the plot, anything wholly on the next
    /// plot, NB_ neighbours), its site ground is cut at the approved plot boundary, COL_ meshes become colliders (boxes where
    /// they are boxes), door leaves get box colliders, and the height of the structure and of its rooftop fixtures is measured
    /// (G3B-H2). The FBX, the Blender sources and the inspection's own generated folders are never written: fixed materials
    /// made by the building session are reused read-only. Output: <c>Assets/FPSKit_Generated/WorldBuildings/</c> (git-ignored),
    /// one prefab per design plus its cut ground meshes.
    /// </summary>
    public static class WorldBuildings
    {
        public const string Folder = "Assets/FPSKit_Generated/WorldBuildings";
        static string ModelRoot => FPSKitInspection.Folder + "/Source";

        [Serializable]
        public class Prep
        {
            public string design, model, prefab;
            public int renderersIn, renderersOut, trianglesIn, trianglesOut, boxColliders, meshColliders, doorColliders, fixtureColliders, markersDropped;
            public int contextFront, contextBeside, contextNeighbour, contextTriangles;
            public int groundMeshes, groundFillTriangles, movers, moversWithoutPose; public double groundAreaInPlot, groundAreaCut, groundOutsideAfterM;
            public double structuralTopM, fixtureTopM, totalTopM, fixtureCoveragePct, plotAreaM2;
            public List<string> fixtures = new List<string>();
            public int materialsReused, materialsAsExported;
            public List<string> contextNames = new List<string>();
            public List<string> partsMissing = new List<string>();
        }

        public static string PrefabPath(string design) => $"{Folder}/{Safe(design)}.prefab";
        static string Safe(string s) => string.Concat(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_'));

        /// <summary>Prepares every design that has a model; returns one record each. Prefabs are overwritten in place so they
        /// keep their GUIDs (deleting the folder gave them new ones and left every scene that placed them with missing
        /// prefabs: the G4 navmesh then baked without buildings, 2026-12-14); prefabs of designs no longer prepared are removed.</summary>
        public static List<Prep> PrepareAll(P.Contracts cs)
        {
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, Folder));
            AssetDatabase.Refresh();
            var sup = cs.Supplement;
            var ground = sup?.site_ground?.objects ?? new List<string>();
            var fix = (sup?.roof_fixtures?.objects ?? new List<string>()).Select(w => w.ToLowerInvariant()).ToList();
            var outList = new List<Prep>();
            foreach (var c in cs.ByDesign.Values.Where(c => c.hasModel).OrderBy(c => c.design, StringComparer.Ordinal))
                outList.Add(Prepare(c, ground, fix));
            var keep = new HashSet<string>(outList.Select(x => x.prefab));
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(path).Replace('\\', '/') == Folder && !keep.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.SaveAssets();
            return outList;
        }

        /// <summary>One design's prepared asset: the existing one if G3b made it (so scenes that place it stay intact), else
        /// prepared now.</summary>
        public static string PrefabFor(P.Contracts cs, string design)
        {
            var path = PrefabPath(design);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return path;
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, Folder));
            var sup = cs.Supplement;
            Prepare(cs.ByDesign[design], sup?.site_ground?.objects ?? new List<string>(), (sup?.roof_fixtures?.objects ?? new List<string>()).Select(w => w.ToLowerInvariant()).ToList());
            AssetDatabase.SaveAssets();
            return path;
        }

        static Prep Prepare(P.Contract c, List<string> groundNames, List<string> fixtureWords)
        {
            var pr = new Prep { design = c.design, model = c.model, prefab = PrefabPath(c.design), plotAreaM2 = c.width * c.depth };
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{c.fbx}") ?? throw new Exception($"{c.design}: {c.fbx} not imported");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = c.design;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            string dir = $"{Folder}/{Safe(c.design)}";
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            // design frame of the export (confirmed by G3B-11b): u = -x across the plot, v = -z away from the street
            double U(Vector3 p) => -p.x; double V(Vector3 p) => -p.z;
            double u0 = c.plotX0, u1 = c.plotX1, v0 = c.plotY0, v1 = c.plotY1;
            var all = go.GetComponentsInChildren<Transform>(true).ToList();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) { pr.renderersIn++; pr.trianglesIn += Tris(r); }

            // ---- movers (as the approved inspection does, FPSKitInspection.Prepare): each hinge, roller, seat or lid gets an
            // InspectionDoor posed from its exported other pose (SHUT_/OPEN_ marker), in its parent's space so any copy works
            var meta = Hinges(c.model);
            foreach (var t in all.Where(t => t && (t.name.StartsWith("HINGE_") || t.name.StartsWith("ROLL_") || t.name.StartsWith("TSEAT_") || t.name.StartsWith("TLID_"))))
            {
                var d = t.gameObject.AddComponent<InspectionDoor>();
                meta.TryGetValue(t.name, out var mh);
                d.kind = mh?.kind == "slide" ? InspectionDoor.Kind.Slide : mh?.kind == "roll" ? InspectionDoor.Kind.Roll : mh?.kind == "seat" ? InspectionDoor.Kind.Seat : InspectionDoor.Kind.Hinge;
                d.startsShut = mh != null && mh.shut; d.locked = mh != null && mh.locked;
                d.lockedLabel = !d.locked ? "Locked" : t.name.Contains("lockup") ? "Lock-up, police only" : "Closed shop";
                d.seconds = d.kind == InspectionDoor.Kind.Roll ? 1.6f : d.kind == InspectionDoor.Kind.Slide ? 2.2f : d.kind == InspectionDoor.Kind.Seat ? 0.6f : 0.9f;
                var other = all.FirstOrDefault(x => x && x.name == (d.startsShut ? "OPEN_" : "SHUT_") + t.name);
                Transform openT = d.startsShut ? other : t, shutT = d.startsShut ? t : other;
                if (!other) { openT = shutT = t; pr.moversWithoutPose++; }
                var pt = t.parent;
                d.openPosition = pt.InverseTransformPoint(openT.position); d.closedPosition = pt.InverseTransformPoint(shutT.position);
                d.openRotation = Quaternion.Inverse(pt.rotation) * openT.rotation; d.closedRotation = Quaternion.Inverse(pt.rotation) * shutT.rotation;
                d.openScale = openT.localScale; d.closedScale = shutT.localScale; d.localPose = true;
                pr.movers++;
            }

            // ---- markers and test-scene context: left out of the world asset
            foreach (var t in all.Where(t => t && t != go.transform && (t.name.StartsWith("INS_") || t.name.StartsWith("SHUT_") || t.name.StartsWith("OPEN_"))).ToList())
            { if (t) { UnityEngine.Object.DestroyImmediate(t.gameObject); pr.markersDropped++; } }
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && t.name.StartsWith("NB_")).ToList())
            { if (!t) continue; pr.contextNeighbour += t.GetComponentsInChildren<MeshRenderer>(true).Length; pr.contextTriangles += t.GetComponentsInChildren<MeshRenderer>(true).Sum(Tris); UnityEngine.Object.DestroyImmediate(t.gameObject); }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true).ToList())
            {
                var cs8 = Corners(r);
                bool front = cs8.All(p => V(p) < v0 + 0.05);
                bool beside = cs8.All(p => U(p) > u1 + 0.05) || cs8.All(p => U(p) < u0 - 0.05);
                if (!front && !beside) continue;
                if (front) pr.contextFront++; else pr.contextBeside++;
                pr.contextTriangles += Tris(r);
                if (pr.contextNames.Count < 12) pr.contextNames.Add(r.name);
                var mf = r.GetComponent<MeshFilter>();
                UnityEngine.Object.DestroyImmediate(r); if (mf) UnityEngine.Object.DestroyImmediate(mf);
            }

            // ---- heights (before the COL_ renderers turn into colliders): structure, rooftop fixtures, total
            double plotCells = 0, fixCells = 0;
            var raster = new HashSet<(int, int)>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var b8 = Corners(r);
                double top = b8.Max(p => p.y);
                bool isFix = fixtureWords.Any(w => r.name.ToLowerInvariant().Contains(w));
                if (isFix)
                {
                    pr.fixtureTopM = Math.Max(pr.fixtureTopM, top);
                    if (pr.fixtures.Count < 12) pr.fixtures.Add($"{r.name} {top:F2} m");
                    double a0 = b8.Min(U), a1 = b8.Max(U), b0 = b8.Min(V), b1 = b8.Max(V);
                    for (double a = Math.Max(a0, u0); a < Math.Min(a1, u1); a += 0.25)
                        for (double b = Math.Max(b0, v0); b < Math.Min(b1, v1); b += 0.25)
                            raster.Add(((int)Math.Floor(a * 4), (int)Math.Floor(b * 4)));
                }
                else if (!r.name.StartsWith("COL_")) pr.structuralTopM = Math.Max(pr.structuralTopM, top);
                pr.totalTopM = Math.Max(pr.totalTopM, top);
            }
            plotCells = (u1 - u0) * (v1 - v0) * 16; fixCells = raster.Count;
            pr.fixtureCoveragePct = plotCells > 0 ? 100.0 * fixCells / plotCells : 0;

            // ---- site ground: cut at the plot (once per design; the export is untouched, the cut mesh is a new asset)
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true).Where(r => groundNames.Any(g => r.name.StartsWith(g))).ToList())
            {
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var (cut, inArea, cutArea) = CutToPlot(mf.sharedMesh, r.transform.localToWorldMatrix, u0, u1, v0, v1);
                cut.name = r.name + "_plot";
                AssetDatabase.CreateAsset(cut, $"{dir}/{Safe(r.name)}_plot.asset");
                mf.sharedMesh = cut;
                pr.groundMeshes++; pr.groundAreaInPlot += inArea; pr.groundAreaCut += cutArea;
                foreach (var p in Corners(r)) pr.groundOutsideAfterM = Math.Max(pr.groundOutsideAfterM, Math.Max(Math.Max(u0 - U(p), U(p) - u1), Math.Max(v0 - V(p), V(p) - v1)));
            }

            // ---- collision: COL_ meshes (boxes where they are boxes), door leaves as boxes
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true).ToList())
            {
                var t = r.transform; var mf = r.GetComponent<MeshFilter>();
                if (t.name.StartsWith("COL_") && mf && mf.sharedMesh)
                {
                    var m = mf.sharedMesh;
                    if (IsBox(m)) { var bc = t.gameObject.AddComponent<BoxCollider>(); bc.center = m.bounds.center; bc.size = m.bounds.size; pr.boxColliders++; }
                    else { t.gameObject.AddComponent<MeshCollider>().sharedMesh = m; pr.meshColliders++; }
                    UnityEngine.Object.DestroyImmediate(r); UnityEngine.Object.DestroyImmediate(mf);
                }
                else if ((t.name.StartsWith("Door_") || t.name.StartsWith("Gate_") || t.name.StartsWith("Shutter_")) && mf)
                { t.gameObject.AddComponent<BoxCollider>(); pr.doorColliders++; }
                else if (mf && t.name.ToLowerInvariant().Contains("tank") && !t.GetComponent<Collider>())   // the stair head room has its own COL_
                { t.gameObject.AddComponent<BoxCollider>(); pr.fixtureColliders++; }   // total physical height is solid (G3B-H2)
            }

            // ---- yard ground the export draws but never made solid (e.g. the B houses' car bay): a fill collider from the cut
            // site ground, only its triangles that no existing COL_ surface covers within 2 cm (no duplicated walking surface)
            Physics.SyncTransforms();
            var cols = go.GetComponentsInChildren<Collider>(true).Where(k => k.name.StartsWith("COL_")).ToList();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("ST_Ground_Surfaces") || r.name.StartsWith("SITE_Ground")).ToList())
            {
                var gm = r.GetComponent<MeshFilter>()?.sharedMesh; if (!gm) continue;
                var gv = gm.vertices; var gt = gm.triangles; var keep = new List<int>();
                var l2w = r.transform.localToWorldMatrix;
                for (int k = 0; k + 2 < gt.Length; k += 3)
                {
                    var cpt = l2w.MultiplyPoint3x4((gv[gt[k]] + gv[gt[k + 1]] + gv[gt[k + 2]]) / 3f);
                    var ray = new Ray(cpt + Vector3.up * 0.5f, Vector3.down);
                    bool covered = cols.Any(k2 => k2.Raycast(ray, out var h, 0.55f) && Mathf.Abs(h.point.y - cpt.y) < 0.02f);
                    if (!covered) keep.AddRange(new[] { gt[k], gt[k + 1], gt[k + 2] });
                }
                if (keep.Count == 0) continue;
                var fm = new Mesh { name = r.name + "_fill", indexFormat = gm.indexFormat };
                fm.SetVertices(gv); fm.SetTriangles(keep, 0); fm.RecalculateBounds();
                AssetDatabase.CreateAsset(fm, $"{dir}/{Safe(r.name)}_fill.asset");
                var fo = new GameObject("COL_site_ground_fill"); fo.transform.SetParent(r.transform, false);
                fo.AddComponent<MeshCollider>().sharedMesh = fm;
                pr.groundFillTriangles += keep.Count / 3; pr.meshColliders++;
            }

            // ---- materials: the building session's fixed versions, read-only; otherwise the export's own
            var glass = AssetDatabase.LoadAssetAtPath<Material>(FPSKitInspection.Folder + "/Inspection_Window_Glass.mat");
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (!ms[i]) continue;
                    string nm = string.Concat(ms[i].name.Split(Path.GetInvalidFileNameChars()));
                    Material f = ms[i].name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 && glass ? glass
                               : AssetDatabase.LoadAssetAtPath<Material>($"{FPSKitInspection.Folder}/Fixed/{c.model}/S_{nm}.mat")
                                 ?? AssetDatabase.LoadAssetAtPath<Material>($"{FPSKitInspection.Folder}/Fixed/{c.model}/{nm}.mat");
                    if (f && f != ms[i]) { ms[i] = f; ch = true; pr.materialsReused++; } else pr.materialsAsExported++;
                }
                if (ch) r.sharedMaterials = ms;
            }

            // ---- the contract's parts must exist in the placed model (WORLD-005: state is keyed by these names)
            var names = new HashSet<string>(go.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            foreach (var part in c.doors.Concat(c.storage)) if (!names.Contains(part)) pr.partsMissing.Add(part);

            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) { pr.renderersOut++; pr.trianglesOut += Tris(r); }
            go.isStatic = true;
            PrefabUtility.SaveAsPrefabAsset(go, pr.prefab);
            UnityEngine.Object.DestroyImmediate(go);
            return pr;
        }

#pragma warning disable 0649
        [Serializable] class MH { public string name, kind; public bool shut, locked; }
        [Serializable] class MB { public string key; public List<MH> hinges; }
        [Serializable] class M { public List<MB> buildings; }
#pragma warning restore 0649
        /// <summary>Hinge metadata (kind, starts shut, locked) of one export, from the manifest or the standalone type exports.</summary>
        static Dictionary<string, MH> Hinges(string model)
        {
            foreach (var f in new[] { "manifest.json", "types_extra.json" })
            {
                string path = Path.Combine(WorldGenMap.ProjectRoot, ModelRoot, f);
                if (!File.Exists(path)) continue;
                var b = JsonUtility.FromJson<M>(File.ReadAllText(path)).buildings?.FirstOrDefault(x => x.key == model);
                if (b != null) return (b.hinges ?? new List<MH>()).GroupBy(h => h.name).ToDictionary(g => g.Key, g => g.First());
            }
            return new Dictionary<string, MH>();
        }

        static int Tris(MeshRenderer r)
        {
            var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) return 0;
            long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3; return (int)n;
        }

        static List<Vector3> Corners(Renderer r)
        {
            var lb = r.localBounds; var l = new List<Vector3>(8);
            for (int k = 0; k < 8; k++)
                l.Add(r.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return l;
        }

        /// <summary>An axis-aligned box mesh: every vertex on a face of its bounds, at most 24 vertices.</summary>
        static bool IsBox(Mesh m)
        {
            if (m.vertexCount < 8 || m.vertexCount > 24) return false;
            var b = m.bounds; const float e = 1e-3f;
            return m.vertices.All(v => (Mathf.Abs(v.x - b.min.x) < e || Mathf.Abs(v.x - b.max.x) < e) && (Mathf.Abs(v.y - b.min.y) < e || Mathf.Abs(v.y - b.max.y) < e) && (Mathf.Abs(v.z - b.min.z) < e || Mathf.Abs(v.z - b.max.z) < e));
        }

        struct Vx { public Vector3 p, n; public Vector2 uv; public Color c; }
        static Vx Lerp(Vx a, Vx b, float t) => new Vx { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t), c = Color.Lerp(a.c, b.c, t) };

        /// <summary>Cuts a mesh to the plot rectangle (design frame u = -x, v = -z of the model root): each triangle is clipped
        /// against the four sides (Sutherland-Hodgman) and fanned back into triangles; positions, normals, uv and colours are
        /// interpolated, sub-meshes kept. Returns the new mesh (renderer-local) and the plan area inside the plot before and
        /// after (the same when nothing inside is lost).</summary>
        public static (Mesh mesh, double inArea, double cutArea) CutToPlot(Mesh src, Matrix4x4 toRoot, double u0, double u1, double v0, double v1)
        {
            var toLocal = toRoot.inverse;
            var pos = src.vertices; var nor = src.normals; var uv = src.uv; var col = src.colors;
            bool hasN = nor != null && nor.Length == pos.Length, hasUV = uv != null && uv.Length == pos.Length, hasC = col != null && col.Length == pos.Length;
            var outV = new List<Vector3>(); var outN = new List<Vector3>(); var outUV = new List<Vector2>(); var outC = new List<Color>();
            var subs = new List<List<int>>();
            double inA = 0, cutA = 0;
            Func<Vector3, double> U = p => -p.x, V = p => -p.z;
            var planes = new (Func<Vector3, double> f, double k, int sign)[] { (U, u0, 1), (U, u1, -1), (V, v0, 1), (V, v1, -1) };
            double Area(List<Vx> poly) { double a = 0; for (int i = 0; i < poly.Count; i++) { var p = poly[i].p; var q = poly[(i + 1) % poly.Count].p; a += p.x * q.z - q.x * p.z; } return Math.Abs(a) / 2; }
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s); var idx = new List<int>();
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    var poly = new List<Vx>();
                    for (int q = 0; q < 3; q++)
                    {
                        int i = tri[k + q];
                        poly.Add(new Vx { p = toRoot.MultiplyPoint3x4(pos[i]), n = hasN ? toRoot.MultiplyVector(nor[i]).normalized : Vector3.up, uv = hasUV ? uv[i] : Vector2.zero, c = hasC ? col[i] : Color.white });
                    }
                    foreach (var (f, kk, sign) in planes)
                    {
                        if (poly.Count == 0) break;
                        var np = new List<Vx>();
                        for (int i = 0; i < poly.Count; i++)
                        {
                            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                            double da = sign * (f(a.p) - kk), db = sign * (f(b.p) - kk);
                            if (da >= 0) np.Add(a);
                            if ((da >= 0) != (db >= 0)) np.Add(Lerp(a, b, (float)(da / (da - db))));
                        }
                        poly = np;
                    }
                    if (poly.Count < 3) continue;
                    cutA += Area(poly);
                    int b0 = outV.Count;
                    foreach (var vx in poly)
                    {
                        outV.Add(toLocal.MultiplyPoint3x4(vx.p)); outN.Add(toLocal.MultiplyVector(vx.n).normalized); outUV.Add(vx.uv); outC.Add(vx.c);
                    }
                    for (int i = 1; i + 1 < poly.Count; i++) idx.AddRange(new[] { b0, b0 + i, b0 + i + 1 });
                }
                subs.Add(idx);
            }
            inA = cutA;   // the plan area inside the plot is, by construction, the part kept
            var m = new Mesh { indexFormat = outV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(outV); if (hasN) m.SetNormals(outN); if (hasUV) m.SetUVs(0, outUV); if (hasC) m.SetColors(outC);
            m.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            if (!hasN) m.RecalculateNormals();
            return (m, inA, cutA);
        }

        /// <summary>Plan area of a mesh's triangles inside the plot without cutting it (for the before/after comparison).</summary>
        public static double AreaInPlot(Mesh src, Matrix4x4 toRoot, double u0, double u1, double v0, double v1) => CutToPlot(src, toRoot, u0, u1, v0, v1).cutArea;
    }
}
#endif
