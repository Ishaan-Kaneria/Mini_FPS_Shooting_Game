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
using D = FPSKit.EditorTools.FPSKitDPilot;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The Kesar scene's building types: for each design, and each set of roof parts the map removes from some copies (WORLD-003), one
    /// prefab the tiles hold copies of, one <see cref="KesarDesign"/> with its near, far and full versions, and one merged
    /// collision mesh. Every asset is rewritten in place, so a stand-in becomes a finished building with no change to a scene:
    /// add the design to <see cref="Finished"/>, optimise it (VerifyFp1Buildings) and run the design step again.
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        /// <summary>Types with a full-detail version now: the D shops and the family home (his Stop A decision, 2026-12-15).</summary>
        internal static bool Finished(string design) => design.StartsWith("design.D.") || design == FamilyHome;
        internal static Material Surface => _mat;

        static readonly Dictionary<string, string[]> RoofWords = new Dictionary<string, string[]>
        {
            ["water tank"] = new[] { "water_tank", "watertank", "tank" },
            ["stair head room"] = new[] { "mumty", "stair_head", "stairhead", "headroom", "head_room" },
        };

        internal static string KesarKey(string design, IEnumerable<string> removed, bool full) => design.Replace("design.", "").Replace('.', '_') + string.Concat(removed.OrderBy(s => s, StringComparer.Ordinal).Select(s => "_no-" + s.Replace(' ', '-'))) + (full == Finished(design) ? "" : full ? "_open" : "_shut");

        internal sealed class KesarMade { public string key, prefab; public KesarDesign design; public int near, far, collision, full, drawsFull, backs, copies; public List<string> left = new List<string>(), missed = new List<string>(), notes = new List<string>(), lost = new List<string>(); public string line = ""; public bool ok; }

        internal static void KesarSurfaces(P.Contracts cs, bool remake) { _remake = remake; _source = null; Surfaces(cs, true); }
        static bool _remake; static string _source;
        static string KesarStamp(P.Contracts cs, string design, bool full)
        {
            string Sha(string p) { p = Path.Combine(WorldGenMap.ProjectRoot, p); return File.Exists(p) ? WorldGen.Sha(File.ReadAllBytes(p)) : "-"; }
            _source ??= string.Concat(Directory.GetFiles(Path.Combine(WorldGenMap.ProjectRoot, "Assets/Scripts/Editor"), "FPSKitFp1*.cs").Append(Path.Combine(WorldGenMap.ProjectRoot, "Assets/Scripts/Editor/FPSKitKesarDesigns.cs")).OrderBy(f => f, StringComparer.Ordinal).Select(Sha)) + Sha(Folder + "/BuildingSurfaces.png") + Sha("Assets/FPSKit_Generated/Inspection/Source/manifest.json") + Sha("Assets/FPSKit_Generated/Inspection/Source/types_extra.json");
            return WorldGen.Sha(System.Text.Encoding.UTF8.GetBytes(_source + Sha(WorldBuildings.PrefabFor(cs, design)) + (full ? Sha($"{Folder}/{design.Replace("design.", "").Replace('.', '_')}.prefab") : "") + cs.ByDesign[design].hash));
        }

        static bool IsLeaf(Transform t, Transform root)
        {
            for (var q = t; q && q != root; q = q.parent)
                if (q.GetComponent<InspectionDoor>() || new[] { "Door_", "Gate_", "Shutter_", "HINGE_", "ROLL_" }.Any(q.name.StartsWith)) return true;
            return false;
        }

        static (Mesh mesh, int tris) Solids(IEnumerable<Collider> cols, Transform root, string name)
        {
            var v = new List<Vector3>(); var t = new List<int>(); int[] box = { 0, 2, 3, 0, 3, 1, 5, 7, 6, 5, 6, 4, 4, 6, 2, 4, 2, 0, 1, 3, 7, 1, 7, 5, 2, 6, 7, 2, 7, 3, 4, 0, 1, 4, 1, 5 };
            foreach (var c in cols)
            {
                var m = root.worldToLocalMatrix * c.transform.localToWorldMatrix; int s = v.Count; bool flip = m.determinant < 0; IList<int> ix; Vector3[] p;
                if (c is MeshCollider mc) { if (!mc.sharedMesh) continue; p = mc.sharedMesh.vertices; ix = mc.sharedMesh.triangles; }
                else
                {
                    Vector3 o, e; if (c is BoxCollider b) { o = b.center; e = b.size / 2; } else { var w = c.bounds; m = root.worldToLocalMatrix; flip = false; o = w.center; e = w.extents; }
                    p = new Vector3[8]; for (int k = 0; k < 8; k++) p[k] = o + Vector3.Scale(e, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)); ix = box;
                }
                foreach (var q in p) v.Add(m.MultiplyPoint3x4(q));
                for (int k = 0; k + 2 < ix.Count; k += 3) { t.Add(s + ix[k]); t.Add(s + ix[flip ? k + 2 : k + 1]); t.Add(s + ix[flip ? k + 1 : k + 2]); }
            }
            var mesh = new Mesh { name = name, indexFormat = v.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); return (mesh, t.Count / 3);
        }

        static Mesh Without(Mesh m, List<Bounds> gone, out int dropped)
        {
            var o = UnityEngine.Object.Instantiate(m); o.name = m.name; var v = m.vertices; dropped = 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s); var k = new List<int>();
                for (int i = 0; i < t.Length; i += 3) if (gone.Any(b => b.Contains(v[t[i]]) && b.Contains(v[t[i + 1]]) && b.Contains(v[t[i + 2]]))) dropped++; else { k.Add(t[i]); k.Add(t[i + 1]); k.Add(t[i + 2]); }
                o.SetTriangles(k, s);
            }
            o.RecalculateBounds(); return o;
        }

        /// <summary>Buildings in a row share their side walls: each model's outer skin stands half a wall past its plot line, exactly on the plaster
        /// inside the house next door, and the two flicker. That skin (at most 20 cm past the plot's sides or back) is drawn back to the plot line, in
        /// Kesar's copies only; the approved model, its collision and the front are as they were.</summary>
        static Mesh Trim(Mesh m, P.Contract c)
        {
            const float Most = 0.2f; float x0 = (float)-c.plotX1, x1 = (float)-c.plotX0, z0 = (float)-c.plotY1; var v = m.vertices;
            for (int i = 0; i < v.Length; i++) { var p = v[i]; if (p.x < x0 && p.x > x0 - Most) p.x = x0; else if (p.x > x1 && p.x < x1 + Most) p.x = x1; if (p.z < z0 && p.z > z0 - Most) p.z = z0; v[i] = p; }
            m.vertices = v; m.RecalculateBounds(); return m;
        }

        /// <summary>Writes one type (or one set of removed roof parts) into <paramref name="folder"/>, keeping every asset's identity.</summary>
        internal static KesarMade MakeKesarDesign(P.Contracts cs, string design, string[] removed, string folder, bool? open = null)
        {
            var c = cs.ByDesign[design]; bool finished = open ?? Finished(design); string key = KesarKey(design, removed, finished), dir = $"{folder}/{key}"; Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            var res = new KesarMade { key = key, prefab = dir + ".prefab" }; bool station = design.Contains("station");
            // unchanged inputs (the model, its optimised version, the surfaces, this code): the type is kept as it is
            string stamp = KesarStamp(cs, design, finished), ap = dir + ".asset"; var kd = AssetDatabase.LoadAssetAtPath<KesarDesign>(ap);
            if (!_remake && kd && kd.madeFrom == stamp && kd.near && kd.far && kd.full == finished && AssetDatabase.LoadAssetAtPath<GameObject>(res.prefab)) { res.design = kd; res.near = D.Tris(kd.near); res.far = D.Tris(kd.far); res.ok = true; return res; }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); _paint.Clear(); kd = AssetDatabase.LoadAssetAtPath<KesarDesign>(ap);
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuildings.PrefabFor(cs, design)); if (!orig) throw new Exception("no prepared model for " + design);
            var words = removed.SelectMany(r => RoofWords.TryGetValue(r, out var w) ? w : new[] { r.Replace(' ', '_') }).ToArray();
            bool Gone(Transform t, Transform root) => words.Length > 0 && t != root && words.Any(w => t.name.ToLowerInvariant().Contains(w));

            // ---- drawn: near and far (the stand-in's facades for every type, so a street looks of one piece)
            var f = Facade(orig, c, StandInNear, StandInFar, station, words.Length > 0 ? words : null); var near = Plain(f.near, "near"); var mats = new List<Material> { _mat }; if (f.label != null) (near, mats) = Lettering(near, f.label, dir);
            near = Keep(Trim(near, c), dir + "/near.asset"); var far = Keep(Trim(Plain(f.far, "far"), c), dir + "/far.asset"); res.near = D.Tris(near); res.far = f.far.Tris; res.left = f.left; res.missed = f.missed;

            // ---- solid: everything that does not open, as one mesh; shut doors as another
            var go = UnityEngine.Object.Instantiate(orig); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var d in go.GetComponentsInChildren<InspectionDoor>(true)) if (d.kind != InspectionDoor.Kind.Seat) d.CloseNow();
            var gone = new List<Bounds>(); var goneRoots = go.GetComponentsInChildren<Transform>(true).Where(t => Gone(t, go.transform)).ToList();
            foreach (var t in goneRoots) { if (!t) continue; foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var b = r.bounds; b.Expand(0.06f); gone.Add(b); } }
            foreach (var t in goneRoots) if (t) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (removed.Length > 0 && gone.Count == 0) res.notes.Add("the model has no part named as: " + string.Join(", ", removed));
            Physics.SyncTransforms(); var all = go.GetComponentsInChildren<Collider>(true).Where(k => k.enabled && !k.isTrigger).ToList();
            var leafCols = all.Where(k => IsLeaf(k.transform, go.transform)).ToList(); var (solid, ct) = Solids(all.Except(leafCols), go.transform, "collision"); res.collision = ct;
            var (shut, st) = Solids(leafCols.Where(k => { var d = k.GetComponentInParent<InspectionDoor>(true); return d ? d.kind != InspectionDoor.Kind.Seat && !d.name.Contains("_cab_") : true; }), go.transform, "doors shut");
            UnityEngine.Object.DestroyImmediate(go); solid = Keep(solid, dir + "/collision.asset"); shut = Keep(shut, dir + "/doors_shut.asset");

            // ---- full detail: the optimised building with its doors; its walls' collision is the mesh above
            GameObject full = null; string fullPath = dir + "_full.prefab";
            if (finished)
            {
                string src = $"{Folder}/{design.Replace("design.", "").Replace('.', '_')}.prefab"; var made = AssetDatabase.LoadAssetAtPath<GameObject>(src); if (!made) throw new Exception(src + " is missing: run VerifyFp1Buildings first");
                var o = (GameObject)PrefabUtility.InstantiatePrefab(made); PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); o.name = key + " (full)";
                foreach (var x in new Component[] { o.GetComponent<LODGroup>(), o.GetComponent<BuildingLodDistances>() }) if (x) UnityEngine.Object.DestroyImmediate(x);
                foreach (var n in new[] { "LOD1", "LOD2", "LOD3_standin" }) { var t = o.transform.Find(n); if (t) UnityEngine.Object.DestroyImmediate(t.gameObject); }
                foreach (var t in o.GetComponentsInChildren<Transform>(true).Where(t => Gone(t, o.transform)).ToList()) if (t) UnityEngine.Object.DestroyImmediate(t.gameObject);
                foreach (var d in o.GetComponentsInChildren<InspectionDoor>(true)) if (gone.Any(b => { var r = d.GetComponentInChildren<Renderer>(true); return r && b.Contains(r.bounds.min) && b.Contains(r.bounds.max); })) UnityEngine.Object.DestroyImmediate(d.gameObject);
                int dropped = 0;
                if (gone.Count > 0) foreach (var n in new[] { "LOD0_exterior", "LOD0_interior" })
                    { var t = o.transform.Find(n); if (!t) continue; var mf = t.GetComponent<MeshFilter>(); var cut = Without(mf.sharedMesh, gone, out int k); dropped += k; mf.sharedMesh = Keep(cut, $"{dir}/{n}.asset"); }
                foreach (var n in new[] { "LOD0_exterior", "LOD0_interior" })
                { var t = o.transform.Find(n); if (!t) continue; var mf = t.GetComponent<MeshFilter>(); var cut = UnityEngine.Object.Instantiate(mf.sharedMesh); cut.name = n; mf.sharedMesh = Keep(Trim(cut, c), $"{dir}/{n}.asset"); }
                if (gone.Count > 0) res.notes.Add($"{string.Join(" and ", removed)} removed from the full version: {dropped} triangles");
                foreach (var k in o.GetComponentsInChildren<Collider>(true)) if (!IsLeaf(k.transform, o.transform)) UnityEngine.Object.DestroyImmediate(k);
                var gate = o.GetComponent<BuildingInteriorGate>(); if (gate) gate.interior = gate.interior.Where(r => r).ToArray();
                foreach (var t in o.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                var rs = o.GetComponentsInChildren<MeshRenderer>(true); res.full = rs.Sum(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh)); res.drawsFull = rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
                full = PrefabUtility.SaveAsPrefabAsset(o, fullPath); UnityEngine.Object.DestroyImmediate(o);
            }

            // ---- the type and the object the tiles copy
            if (!kd) AssetDatabase.CreateAsset(kd = ScriptableObject.CreateInstance<KesarDesign>(), ap);
            kd.design = design; kd.title = string.IsNullOrEmpty(c.name) ? design : c.name; kd.without = removed; kd.near = near; kd.nearMaterials = mats.ToArray(); kd.far = far; kd.full = full;
            kd.plotMin = new Vector2((float)-c.plotX1, (float)-c.plotY1); kd.plotMax = new Vector2((float)-c.plotX0, (float)-c.plotY0); kd.height = near.bounds.max.y;
            kd.entrances = Enumerable.Range(0, c.entrances.Count / 2).Select(i => new Vector3(-(float)c.entrances[2 * i], 0, -(float)c.entrances[2 * i + 1])).ToArray();
            kd.closed = design.Contains(".closed"); kd.trades = design.StartsWith("design.D.") && !kd.closed; EditorUtility.SetDirty(kd);

            var root = new GameObject(key); root.AddComponent<MeshFilter>().sharedMesh = near; root.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray(); var kb = root.AddComponent<KesarBuilding>(); kb.design = kd;
            var cg = new GameObject("collision"); cg.transform.SetParent(root.transform, false); cg.AddComponent<MeshCollider>().sharedMesh = solid;
            if (st > 0) { var dg = new GameObject("Door_leaves (shut)"); dg.transform.SetParent(root.transform, false); var dc = dg.AddComponent<MeshCollider>(); dc.sharedMesh = shut; kb.leaves = dc; }
            PrefabUtility.SaveAsPrefabAsset(root, res.prefab); UnityEngine.Object.DestroyImmediate(root); AssetDatabase.SaveAssets();
            res.design = AssetDatabase.LoadAssetAtPath<KesarDesign>(ap);
            res.ok = res.near <= StandInNear && res.far <= StandInFar && f.missed.Count == 0 && f.streetNear == f.streetOpenings && f.streetFar == f.streetOpenings && ct > 0 && (!finished || full);
            res.design.madeFrom = res.ok ? stamp : ""; EditorUtility.SetDirty(res.design); AssetDatabase.SaveAssets();
            Debug.Log($"[Kesar] design {key}: near {res.near}, far {res.far}, collision {ct} + doors {st}" + (finished ? $", full {res.full} triangles in {res.drawsFull} parts" : ", stand-in") + (res.notes.Count > 0 ? "; " + string.Join("; ", res.notes) : "") + (res.ok ? "" : $"; NOT RIGHT: openings near {f.streetNear}, far {f.streetFar} of {f.streetOpenings}, no wall for {f.missed.Count}"));
            return res;
        }
    }
}
#endif
