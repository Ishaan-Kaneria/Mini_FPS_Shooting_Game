#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using P = FPSKit.EditorTools.WorldGenPlacements;
using D = FPSKit.EditorTools.FPSKitDPilot;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// FP1.1 (plan approved 2026-12-15, Docs/FP1_PLAN.md): the optimised copies of the D Shop-House's 14 variants and, as
    /// Ishaan's one exception, of the family home's design, plus the stand-ins of the other types. Nothing here changes an
    /// approved model or a prepared world building: every output is a new asset in <see cref="Folder"/> (git-ignored).
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        public const string Folder = "Assets/FPSKit_Generated/FP1Buildings";
        public const string Pharmacy = "design.D.pharmacy-a", FamilyHome = "design.F.pol-house2";
        static string ReportDir => Path.Combine(WorldGenMap.ProjectRoot, "Build", "FP1");

        [Serializable] public class MatRow
        {
            public string name, shader, texture, normal, uv; public int texW, texH; public bool readable, transparent, clip, emissive, twoSided;
            public Color tint; public float metallic, smoothness; public int subMeshes, trisExterior, trisInterior, trisInteractive;
        }
        [Serializable] public class ClsRow { public string cls; public int renderers, subMeshes, tris; }
        [Serializable] public class Inv { public string design; public int copies, doors, storage, shelves; public List<ClsRow> classes = new List<ClsRow>(); public List<MatRow> materials = new List<MatRow>(); public List<string> prefixes = new List<string>(), heaviest = new List<string>(); }
        [Serializable] public class InvDoc { public string utc; public List<Inv> designs = new List<Inv>(); }

        static Texture Tex(Material m, string n) => m.HasProperty(n) ? m.GetTexture(n) : null;
        static float F(Material m, string n) => m.HasProperty(n) ? m.GetFloat(n) : 0f;

        public static int Inventory()
        {
            var cs = P.LoadContracts(); var doc = new InvDoc { utc = DateTime.UtcNow.ToString("o") };
            foreach (var design in cs.ByDesign.Keys.Where(k => k.StartsWith("design.D.") || k == FamilyHome).OrderBy(k => k, StringComparer.Ordinal))
            {
                var c = cs.ByDesign[design]; if (!c.hasModel) { Debug.Log($"[FP1B] {design}: no model"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuildings.PrefabFor(cs, design)));
                var shell = D.Shell(go);
                var inv = new Inv { design = design, doors = c.doors.Count, storage = c.storage.Count, shelves = c.shelves.Count };
                var rs = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList();
                var cls = rs.ToDictionary(r => r, r => D.Cls(r.transform, shell));
                foreach (var g in rs.GroupBy(r => cls[r])) inv.classes.Add(new ClsRow { cls = g.Key, renderers = g.Count(), subMeshes = g.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount), tris = g.Sum(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh)) });
                foreach (var g in rs.Where(r => cls[r] == "interactive").GroupBy(r => r.name.Split('_')[0]).OrderByDescending(g => g.Count()))
                    inv.prefixes.Add($"{g.Key}: {g.Count()} renderers, {g.Sum(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh))} tris, {g.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount)} sub-meshes");
                inv.heaviest = rs.OrderByDescending(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh)).Take(30).Select(r => $"{r.name} [{cls[r]}] {D.Tris(r.GetComponent<MeshFilter>().sharedMesh)}").ToList();
                var rows = new Dictionary<Material, MatRow>(); var uvMin = new Dictionary<Material, Vector2>(); var uvMax = new Dictionary<Material, Vector2>();
                foreach (var r in rs)
                {
                    var m = r.GetComponent<MeshFilter>().sharedMesh; var uv = m.uv; var ms = r.sharedMaterials;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        var mat = ms.Length > 0 ? ms[Math.Min(s, ms.Length - 1)] : null; if (!mat) continue;
                        if (!rows.TryGetValue(mat, out var row))
                        {
                            var t = Tex(mat, "_BaseMap"); var nm = Tex(mat, "_BumpMap");
                            row = rows[mat] = new MatRow
                            {
                                name = mat.name, shader = mat.shader.name, texture = t ? AssetDatabase.GetAssetPath(t) : "", texW = t ? t.width : 0, texH = t ? t.height : 0, readable = t && t.isReadable, normal = nm ? AssetDatabase.GetAssetPath(nm) : "",
                                transparent = F(mat, "_Surface") > 0.5f || mat.renderQueue >= 3000, clip = F(mat, "_AlphaClip") > 0.5f, emissive = mat.IsKeywordEnabled("_EMISSION"), twoSided = mat.HasProperty("_Cull") && F(mat, "_Cull") < 0.5f,
                                tint = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white, metallic = F(mat, "_Metallic"), smoothness = F(mat, "_Smoothness"),
                            };
                            uvMin[mat] = Vector2.one * 1e9f; uvMax[mat] = -Vector2.one * 1e9f;
                        }
                        int n = (int)(m.GetIndexCount(s) / 3); row.subMeshes++;
                        if (cls[r] == "exterior") row.trisExterior += n; else if (cls[r] == "interior") row.trisInterior += n; else row.trisInteractive += n;
                        if (uv.Length > 0 && row.texture != "") foreach (int i in m.GetIndices(s).Distinct()) { uvMin[mat] = Vector2.Min(uvMin[mat], uv[i]); uvMax[mat] = Vector2.Max(uvMax[mat], uv[i]); }
                    }
                }
                foreach (var kv in rows) { kv.Value.uv = kv.Value.texture == "" ? "" : $"{uvMin[kv.Key].x:F2},{uvMin[kv.Key].y:F2}..{uvMax[kv.Key].x:F2},{uvMax[kv.Key].y:F2}"; inv.materials.Add(kv.Value); }
                doc.designs.Add(inv);
                Debug.Log($"[FP1B] {design}: " + string.Join("; ", inv.classes.Select(k => $"{k.cls} {k.renderers} r / {k.subMeshes} sub / {k.tris} t")) + $"; materials {rows.Count}, textured {inv.materials.Count(m => m.texture != "")}, transparent {inv.materials.Count(m => m.transparent)}");
                UnityEngine.Object.DestroyImmediate(go);
            }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "fp1-inventory.json"), JsonUtility.ToJson(doc, true));
            return doc.designs.Count > 0 ? 0 : 1;
        }
    }
}
#endif
