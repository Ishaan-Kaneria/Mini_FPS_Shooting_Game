#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Project-wide asset audit (M1.25, Docs/ASSET_OPTIMIZATION.md). <b>Read-only</b>: it loads assets and opens scenes to
    /// look at them, and never saves, reimports or changes an import setting.
    ///
    /// Four different sizes are kept apart, because they answer different questions:
    /// - <b>source</b>: the file on disk (what git and the editor carry);
    /// - <b>build estimate</b>: what the imported asset would weigh in a player for a platform, from its import settings
    ///   (format, max size, mipmaps), counted only for assets a build includes;
    /// - <b>runtime estimate per scene</b>: the textures and meshes one scene pulls in (nothing in the project is ever all
    ///   loaded at once);
    /// - <b>editor measured</b>: <see cref="Profiler"/> numbers inside the editor, which carry CPU copies a player drops.
    ///
    /// Output: CSVs and summary.md in Build/AssetAudit (git-ignored Build folder). FPSKit > Optimisation > Audit Assets,
    /// or Tools/unity-batch.sh FPSKitBatch.AuditAssetCost. The unused / generator-only split comes from the older
    /// <see cref="FPSKitAssetAudit"/> (Fairground clean-up), run at the end and quoted in the summary.
    /// </summary>
    public static class FPSKitAssetCostAudit
    {
        const string OutDir = "Build/AssetCost";
        static readonly string[] Platforms = { "Standalone", "Android", "WebGL" };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [MenuItem("FPSKit/Optimisation/Audit Asset Cost (read-only)")]
        public static void RunMenu() => Run();

        // ================================================================== records

        class TexRow
        {
            public string path, guid, group, type, shape, hash;
            public long sourceBytes;
            public int srcW, srcH, faces = 1;
            public bool mips, readable, sRGB, streaming, inBuild;
            public readonly Dictionary<string, (int max, string fmt, int w, int h, long bytes, bool overridden)> plat =
                new Dictionary<string, (int, string, int, int, long, bool)>();
            public int usedByMaterials;
        }

        class MeshRow
        {
            public string path, name, group;
            public int verts, tris, subMeshes, blendShapes;
            public bool readable, inBuild;
            public long bytes;
        }

        static readonly Dictionary<string, TexRow> _tex = new Dictionary<string, TexRow>();
        static readonly List<MeshRow> _meshes = new List<MeshRow>();
        static HashSet<string> _build;
        static readonly StringBuilder _summary = new StringBuilder();

        // ================================================================== entry

        public static void Run()
        {
            var t0 = DateTime.Now;
            Directory.CreateDirectory(OutDir);
            _tex.Clear(); _meshes.Clear(); _summary.Clear();
            long editorBefore = Profiler.GetTotalAllocatedMemoryLong();

            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            _build = BuildSet(buildScenes);

            Step("textures", Textures);
            Step("materials and shaders", Materials);
            Step("meshes", Meshes);
            Step("prefabs (LODs, colliders)", Prefabs);
            Step("audio", Audio);
            Step("animation", Animation);
            Step("lighting data", Lighting);
            Step("scenes", () => Scenes(buildScenes));
            string unused = "";
            Step("unused vs shipped (FPSKitAssetAudit)", () => unused = FPSKitAssetAudit.Audit());
            _summary.AppendLine("## Shipped, generator-only and unused files (by folder; MB on disk)\n\n```\n" + unused + "```\n");

            WriteSummary(buildScenes, (DateTime.Now - t0).TotalSeconds, editorBefore);
            Debug.Log($"[FPSKitBatch] asset cost audit written to {OutDir}/summary.md");
        }

        static void Step(string name, Action a)
        {
            EditorUtility.DisplayProgressBar("Asset audit (read-only)", name, 0f);
            try { a(); }
            catch (Exception e) { _summary.AppendLine($"\n**{name} failed:** {e.GetType().Name}: {e.Message}\n"); Debug.LogException(e); }
            finally { EditorUtility.ClearProgressBar(); EditorUtility.UnloadUnusedAssetsImmediate(); GC.Collect(); }
        }

        /// <summary>Everything a player build would carry: the enabled build scenes, Resources folders and what they reference.</summary>
        static HashSet<string> BuildSet(string[] scenes)
        {
            var roots = new List<string>(scenes);
            roots.AddRange(AssetDatabase.FindAssets("", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("/Resources/") && !AssetDatabase.IsValidFolder(p)));
            return new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));
        }

        static string Group(string path)
        {
            var parts = path.Split('/');
            if (parts.Length < 3) return parts.Length > 1 ? parts[1] : path;
            if (parts[1] == "FPSKit_Generated" || parts[1] == "ThirdParty" || parts[1] == "Art") return parts[1] + "/" + parts[2];
            return parts[1];
        }

        static string Csv(string s) => s == null ? "" : s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        static string MB(long b) => (b / 1048576.0).ToString("0.0", Inv);

        // ================================================================== textures

        static void Textures()
        {
            using var md5 = MD5.Create();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                var row = new TexRow { path = path, guid = guid, group = Group(path), inBuild = _build.Contains(path) };
                var fi = new FileInfo(path);
                row.sourceBytes = fi.Exists ? fi.Length : 0;
                if (fi.Exists && fi.Length < 256L * 1048576L)
                    using (var fs = File.OpenRead(path)) row.hash = BitConverter.ToString(md5.ComputeHash(fs)).Replace("-", "").Substring(0, 16);
                ti.GetSourceTextureWidthAndHeight(out row.srcW, out row.srcH);
                row.type = ti.textureType.ToString();
                row.shape = ti.textureShape.ToString();
                if (ti.textureShape == TextureImporterShape.TextureCube) row.faces = 6;
                row.mips = ti.mipmapEnabled;
                row.readable = ti.isReadable;
                row.sRGB = ti.sRGBTexture;
                row.streaming = ti.streamingMipmaps;

                foreach (var p in Platforms)
                {
                    var s = ti.GetPlatformTextureSettings(p);
                    bool over = s.overridden;
                    int max = over ? s.maxTextureSize : ti.maxTextureSize;
                    TextureImporterFormat fmt = over ? s.format : TextureImporterFormat.Automatic;
                    if (fmt == TextureImporterFormat.Automatic)
                    {
                        try { fmt = ti.GetAutomaticFormat(p); } catch { fmt = TextureImporterFormat.RGBA32; }
                    }
                    float scale = Mathf.Min(1f, max / (float)Mathf.Max(1, Mathf.Max(row.srcW, row.srcH)));
                    int w = Mathf.Max(1, Mathf.RoundToInt(row.srcW * scale)), h = Mathf.Max(1, Mathf.RoundToInt(row.srcH * scale));
                    double bytes = w * (double)h * Bpp(fmt) / 8.0 * row.faces * (row.mips ? 4.0 / 3.0 : 1.0);
                    if (row.readable) bytes *= 2;   // a CPU copy stays in memory beside the GPU one
                    row.plat[p] = (max, fmt.ToString(), w, h, (long)bytes, over);
                }
                _tex[path] = row;
            }
        }

        /// <summary>Bits per pixel of a GPU format (block formats averaged over the block).</summary>
        static double Bpp(TextureImporterFormat f)
        {
            string n = f.ToString();
            if (n.StartsWith("ASTC"))
            {
                var m = System.Text.RegularExpressions.Regex.Match(n, @"(\d+)x(\d+)");
                if (m.Success) return 128.0 / (int.Parse(m.Groups[1].Value) * int.Parse(m.Groups[2].Value));
            }
            // By name, so a format this Unity version lacks cannot break the build.
            switch (n)
            {
                case "DXT1": case "DXT1Crunched": case "BC4": case "ETC_RGB4": case "ETC_RGB4Crunched": case "ETC2_RGB4":
                case "ETC2_RGB4_PUNCHTHROUGH_ALPHA": case "EAC_R": case "EAC_R_SIGNED": case "PVRTC_RGB4": case "PVRTC_RGBA4":
                    return 4;
                case "PVRTC_RGB2": case "PVRTC_RGBA2": return 2;
                case "DXT5": case "DXT5Crunched": case "BC5": case "BC6H": case "BC7": case "ETC2_RGBA8": case "ETC2_RGBA8Crunched":
                case "EAC_RG": case "EAC_RG_SIGNED": case "Alpha8": case "R8":
                    return 8;
                case "RGB16": case "RGBA16": case "ARGB16": case "R16": case "RHalf": case "RG16": return 16;
                case "RGBA64": case "RGBAHalf": case "RGB48": case "RGFloat": return 64;
                case "RGBAFloat": return 128;
                case "RFloat": case "RGHalf": case "RG32": return 32;
                default: return 32;   // RGBA32, ARGB32, RGB24 (stored as 32 on the GPU), anything unknown
            }
        }

        // ================================================================== materials and shaders

        static void Materials()
        {
            var sb = new StringBuilder("path,group,in_build,shader,render_queue,keywords,textures,signature_dupes\n");
            var sigs = new Dictionary<string, List<string>>();
            var shaderUse = new Dictionary<Shader, (int mats, int inBuild, int transparent)>();
            var rows = new List<(string path, string group, bool inBuild, string shader, int queue, int kw, int texs, string sig)>();

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) continue;
                var sh = m.shader;
                var sig = new StringBuilder(sh != null ? sh.name : "null").Append('|').Append(string.Join(",", m.shaderKeywords.OrderBy(k => k)));
                int texCount = 0;
                if (sh != null)
                    for (int i = 0; i < sh.GetPropertyCount(); i++)
                    {
                        string n = sh.GetPropertyName(i);
                        switch (sh.GetPropertyType(i))
                        {
                            case UnityEngine.Rendering.ShaderPropertyType.Texture:
                                var t = m.GetTexture(n);
                                if (t != null)
                                {
                                    texCount++;
                                    string tp = AssetDatabase.GetAssetPath(t);
                                    if (_tex.TryGetValue(tp, out var tr)) tr.usedByMaterials++;
                                    sig.Append('|').Append(n).Append('=').Append(AssetDatabase.AssetPathToGUID(tp)).Append(m.GetTextureScale(n)).Append(m.GetTextureOffset(n));
                                }
                                break;
                            case UnityEngine.Rendering.ShaderPropertyType.Color: sig.Append('|').Append(n).Append(m.GetColor(n).ToString("F3")); break;
                            case UnityEngine.Rendering.ShaderPropertyType.Vector: sig.Append('|').Append(n).Append(m.GetVector(n).ToString("F3")); break;
                            case UnityEngine.Rendering.ShaderPropertyType.Float:
                            case UnityEngine.Rendering.ShaderPropertyType.Range: sig.Append('|').Append(n).Append(m.GetFloat(n).ToString("F3", Inv)); break;
                        }
                    }
                string s = sig.ToString();
                if (!sigs.TryGetValue(s, out var list)) sigs[s] = list = new List<string>();
                list.Add(path);
                bool inBuild = _build.Contains(path);
                if (sh != null)
                {
                    shaderUse.TryGetValue(sh, out var u);
                    shaderUse[sh] = (u.mats + 1, u.inBuild + (inBuild ? 1 : 0), u.transparent + (m.renderQueue >= 2450 ? 1 : 0));
                }
                rows.Add((path, Group(path), inBuild, sh != null ? sh.name : "null", m.renderQueue, m.shaderKeywords.Length, texCount, s));
            }
            foreach (var r in rows.OrderBy(r => r.path))
                sb.Append($"{Csv(r.path)},{Csv(r.group)},{r.inBuild},{Csv(r.shader)},{r.queue},{r.kw},{r.texs},{sigs[r.sig].Count - 1}\n");
            File.WriteAllText($"{OutDir}/materials.csv", sb.ToString());

            var dupGroups = sigs.Values.Where(l => l.Count > 1).OrderByDescending(l => l.Count).ToList();
            var dup = new StringBuilder("copies,materials\n");
            foreach (var l in dupGroups) dup.Append($"{l.Count},{Csv(string.Join(" ; ", l))}\n");
            File.WriteAllText($"{OutDir}/materials_duplicates.csv", dup.ToString());

            var shs = new StringBuilder("shader,materials,in_build,transparent,passes,keywords,urp_builtin\n");
            foreach (var kv in shaderUse.OrderByDescending(k => k.Value.mats))
            {
                var sh = kv.Key;
                bool urp = sh.name.StartsWith("Universal Render Pipeline/");
                shs.Append($"{Csv(sh.name)},{kv.Value.mats},{kv.Value.inBuild},{kv.Value.transparent},{sh.passCount},{sh.keywordSpace.keywordCount},{urp}\n");
            }
            File.WriteAllText($"{OutDir}/shaders.csv", shs.ToString());

            _summary.AppendLine("## Materials and shaders\n");
            _summary.AppendLine($"- {rows.Count} materials ({rows.Count(r => r.inBuild)} in a build); **{dupGroups.Sum(l => l.Count - 1)} exact duplicates** in {dupGroups.Count} groups (same shader, keywords, textures and values).");
            _summary.AppendLine($"- {shaderUse.Count} shaders in use; {shaderUse.Count(k => !k.Key.name.StartsWith("Universal Render Pipeline/"))} are not URP's own; transparent materials: {shaderUse.Sum(k => k.Value.transparent)}.");
            _summary.AppendLine("- Most used shaders: " + string.Join(", ", shaderUse.OrderByDescending(k => k.Value.mats).Take(8).Select(k => $"{k.Key.name} ({k.Value.mats})")));
            _summary.AppendLine("- Largest duplicate groups: " + string.Join("; ", dupGroups.Take(5).Select(l => $"{l.Count} x {Path.GetFileNameWithoutExtension(l[0])}")) + "\n");
        }

        // ================================================================== meshes

        static long MeshBytes(Mesh m)
        {
            long stride = 0;
            for (int s = 0; s < m.vertexBufferCount; s++) stride += m.GetVertexBufferStride(s);
            long idx = 0;
            for (int i = 0; i < m.subMeshCount; i++) idx += (long)m.GetIndexCount(i);
            return m.vertexCount * stride + idx * (m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2);
        }

        static int Tris(Mesh m)
        {
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) if (m.GetTopology(i) == MeshTopology.Triangles) n += (long)m.GetIndexCount(i) / 3;
            return (int)n;
        }

        static void Meshes()
        {
            var paths = AssetDatabase.FindAssets("t:Mesh", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            int n = 0;
            foreach (var path in paths)
            {
                if (path.EndsWith(".unity")) continue;
                bool inBuild = _build.Contains(path);
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                    _meshes.Add(new MeshRow
                    {
                        path = path, name = m.name, group = Group(path), verts = m.vertexCount, tris = Tris(m), subMeshes = m.subMeshCount,
                        blendShapes = m.blendShapeCount, readable = m.isReadable, inBuild = inBuild, bytes = MeshBytes(m)
                    });
                if (++n % 50 == 0) EditorUtility.UnloadUnusedAssetsImmediate();
            }
            var sb = new StringBuilder("path,mesh,group,in_build,vertices,triangles,submeshes,blendshapes,readable,est_bytes\n");
            foreach (var r in _meshes.OrderByDescending(r => r.tris))
                sb.Append($"{Csv(r.path)},{Csv(r.name)},{Csv(r.group)},{r.inBuild},{r.verts},{r.tris},{r.subMeshes},{r.blendShapes},{r.readable},{r.bytes}\n");
            File.WriteAllText($"{OutDir}/meshes.csv", sb.ToString());

            var b = _meshes.Where(r => r.inBuild).ToList();
            _summary.AppendLine("## Meshes (assets; meshes generated inside scenes are counted under Scenes)\n");
            _summary.AppendLine($"- {_meshes.Count} meshes in {paths.Count} files; in a build: {b.Count} meshes, {b.Sum(r => (long)r.tris):N0} triangles, about {MB(b.Sum(r => r.bytes))} MB of vertex/index data (x2 where Read/Write keeps a CPU copy: {b.Count(r => r.readable)} readable).");
            _summary.AppendLine($"- Over 50k triangles: {_meshes.Count(r => r.tris > 50000)} ({b.Count(r => r.tris > 50000)} in a build). Over 200k: {_meshes.Count(r => r.tris > 200000)}.");
            _summary.AppendLine("- Heaviest in a build: " + string.Join("; ", b.OrderByDescending(r => r.tris).Take(8).Select(r => $"{r.name} {r.tris:N0} tris ({r.group})")) + "\n");
        }

        // ================================================================== prefabs: LODs and colliders

        static void Prefabs()
        {
            var noLod = new List<(string path, int tris, bool inBuild)>();
            var hardColliders = new List<(string path, string mesh, int tris, bool inBuild)>();
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                count++;
                bool inBuild = _build.Contains(path);
                bool hasLod = go.GetComponentInChildren<LODGroup>(true) != null;
                int tris = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => Tris(f.sharedMesh))
                         + go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null).Sum(s => Tris(s.sharedMesh));
                if (!hasLod && tris > 5000) noLod.Add((path, tris, inBuild));
                foreach (var mc in go.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh != null && !mc.convex && Tris(mc.sharedMesh) > 2000) hardColliders.Add((path, mc.sharedMesh.name, Tris(mc.sharedMesh), inBuild));
                if (count % 50 == 0) EditorUtility.UnloadUnusedAssetsImmediate();
            }
            var sb = new StringBuilder("kind,path,detail,triangles,in_build\n");
            foreach (var r in noLod.OrderByDescending(r => r.tris)) sb.Append($"no_lod,{Csv(r.path)},,{r.tris},{r.inBuild}\n");
            foreach (var r in hardColliders.OrderByDescending(r => r.tris)) sb.Append($"mesh_collider,{Csv(r.path)},{Csv(r.mesh)},{r.tris},{r.inBuild}\n");
            File.WriteAllText($"{OutDir}/prefabs.csv", sb.ToString());
            _summary.AppendLine("## Prefabs\n");
            _summary.AppendLine($"- {count} prefabs. Over 5k triangles with no LOD group: {noLod.Count} ({noLod.Count(r => r.inBuild)} in a build). Non-convex mesh colliders over 2k triangles: {hardColliders.Count} ({hardColliders.Count(r => r.inBuild)} in a build).");
            _summary.AppendLine("- Heaviest without LODs: " + string.Join("; ", noLod.OrderByDescending(r => r.tris).Take(6).Select(r => $"{Path.GetFileNameWithoutExtension(r.path)} {r.tris:N0}")) + "\n");
        }

        // ================================================================== audio

        static void Audio()
        {
            var sb = new StringBuilder("path,group,in_build,length_s,channels,frequency,load_type,android_load_type,format,android_format,quality,mono,preload,decompressed_bytes,source_bytes\n");
            long decompOnLoad = 0; int count = 0, longDecomp = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter ai)) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                count++;
                var d = ai.defaultSampleSettings;
                var a = ai.ContainsSampleSettingsOverride("Android") ? ai.GetOverrideSampleSettings("Android") : d;
                long decomp = (long)clip.samples * clip.channels * 2;
                bool inBuild = _build.Contains(path);
                if (inBuild && a.loadType == AudioClipLoadType.DecompressOnLoad) { decompOnLoad += decomp; if (clip.length > 10f) longDecomp++; }
                sb.Append($"{Csv(path)},{Csv(Group(path))},{inBuild},{clip.length.ToString("0.0", Inv)},{clip.channels},{clip.frequency},{d.loadType},{a.loadType},{d.compressionFormat},{a.compressionFormat},{a.quality.ToString("0.00", Inv)},{ai.forceToMono},{d.preloadAudioData},{decomp},{new FileInfo(path).Length}\n");
            }
            File.WriteAllText($"{OutDir}/audio.csv", sb.ToString());
            _summary.AppendLine("## Audio\n");
            _summary.AppendLine($"- {count} clips. In a build and decompressed on load (Android settings): about {MB(decompOnLoad)} MB as 16-bit PCM in memory; {longDecomp} of them are longer than 10 s (candidates for Compressed In Memory or Streaming).\n");
        }

        // ================================================================== animation

        static void Animation()
        {
            var sb = new StringBuilder("path,clip,group,in_build,length_s,curves,editor_bytes,compression\n");
            int n = 0; long total = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string comp = AssetImporter.GetAtPath(path) is ModelImporter mi ? mi.animationCompression.ToString() : "anim";
                bool inBuild = _build.Contains(path);
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                {
                    if (c.name.StartsWith("__preview__")) continue;
                    long bytes = Profiler.GetRuntimeMemorySizeLong(c);
                    if (inBuild) total += bytes;
                    int curves = AnimationUtility.GetCurveBindings(c).Length;
                    sb.Append($"{Csv(path)},{Csv(c.name)},{Csv(Group(path))},{inBuild},{c.length.ToString("0.00", Inv)},{curves},{bytes},{comp}\n");
                    n++;
                }
                if (n % 100 == 0) EditorUtility.UnloadUnusedAssetsImmediate();
            }
            File.WriteAllText($"{OutDir}/animation.csv", sb.ToString());
            _summary.AppendLine("## Animation\n");
            _summary.AppendLine($"- {n} clips; those in a build measure about {MB(total)} MB in the editor (editor sizes run above a player's).\n");
        }

        // ================================================================== lighting

        static void Lighting()
        {
            var files = Directory.GetFiles("Assets", "*", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith(".meta"))
                .Select(f => f.Replace('\\', '/'))
                .Where(f => f.Contains("LightingData") || Path.GetFileName(f).StartsWith("Lightmap-") || Path.GetFileName(f).StartsWith("ReflectionProbe-")
                            || f.Contains("ProbeVolume") || f.EndsWith(".bytes") && f.Contains("APV"))
                .ToList();
            var sb = new StringBuilder("path,bytes,in_build\n");
            long total = 0, inBuild = 0;
            foreach (var f in files.OrderByDescending(f => new FileInfo(f).Length))
            {
                long l = new FileInfo(f).Length; total += l;
                bool b = _build.Contains(f); if (b) inBuild += l;
                sb.Append($"{Csv(f)},{l},{b}\n");
            }
            File.WriteAllText($"{OutDir}/lighting.csv", sb.ToString());
            _summary.AppendLine("## Lighting data\n");
            _summary.AppendLine($"- {files.Count} files (lighting data, lightmaps, reflection probes, probe volumes): {MB(total)} MB on disk, {MB(inBuild)} MB referenced by a build (probe-volume data is referenced through the scene's baking set, so it may read as not referenced).\n");
        }

        // ================================================================== scenes

        static void Scenes(string[] scenes)
        {
            var sb = new StringBuilder("scene,gameobjects,renderers,mesh_renderers,skinned,lod_groups,colliders,mesh_colliders_nonconvex,lights,realtime_lights,shadow_lights,reflection_probes,particle_systems,unique_materials,unique_meshes,scene_tris_total,embedded_mesh_mb,tex_android_mb,tex_standalone_mb,asset_mesh_mb,editor_alloc_delta_mb\n");
            var lines = new List<string>();
            foreach (var path in scenes)
            {
                EditorUtility.UnloadUnusedAssetsImmediate(); GC.Collect();
                long before = Profiler.GetTotalAllocatedMemoryLong();
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();
                var renderers = all.SelectMany(g => g.GetComponents<Renderer>()).ToList();
                var mfs = all.SelectMany(g => g.GetComponents<MeshFilter>()).Where(f => f.sharedMesh != null).ToList();
                var meshes = new HashSet<Mesh>(mfs.Select(f => f.sharedMesh));
                foreach (var s in all.SelectMany(g => g.GetComponents<SkinnedMeshRenderer>())) if (s.sharedMesh != null) meshes.Add(s.sharedMesh);
                long embedded = meshes.Where(m => string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m)) || AssetDatabase.GetAssetPath(m) == path).Sum(MeshBytes);
                long sceneTris = mfs.Sum(f => (long)Tris(f.sharedMesh));
                var lights = all.SelectMany(g => g.GetComponents<Light>()).ToList();
                var cols = all.SelectMany(g => g.GetComponents<Collider>()).ToList();
                var mats = new HashSet<Material>(renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null));

                // What the scene pulls in: its dependency closure's textures and asset meshes.
                var deps = AssetDatabase.GetDependencies(path, true);
                long texA = 0, texS = 0;
                foreach (var d in deps)
                    if (_tex.TryGetValue(d, out var t)) { texA += t.plat["Android"].bytes; texS += t.plat["Standalone"].bytes; }
                var depSet = new HashSet<string>(deps);
                long assetMesh = _meshes.Where(m => depSet.Contains(m.path)).Sum(m => m.bytes);
                long delta = Profiler.GetTotalAllocatedMemoryLong() - before;

                string line = $"{Csv(Path.GetFileNameWithoutExtension(path))},{all.Count},{renderers.Count},{renderers.Count(r => r is MeshRenderer)},{renderers.Count(r => r is SkinnedMeshRenderer)}," +
                              $"{all.Count(g => g.GetComponent<LODGroup>())},{cols.Count},{cols.OfType<MeshCollider>().Count(c => !c.convex)},{lights.Count}," +
                              $"{lights.Count(l => l.lightmapBakeType == LightmapBakeType.Realtime)},{lights.Count(l => l.shadows != LightShadows.None)}," +
                              $"{all.Count(g => g.GetComponent<ReflectionProbe>())},{all.Count(g => g.GetComponent<ParticleSystem>())},{mats.Count},{meshes.Count},{sceneTris}," +
                              $"{MB(embedded)},{MB(texA)},{MB(texS)},{MB(assetMesh)},{MB(delta)}";
                sb.Append(line).Append('\n');
                lines.Add(line);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.WriteAllText($"{OutDir}/scenes.csv", sb.ToString());

            _summary.AppendLine("## Scenes (each alone, as a player would load it; texture memory = its dependencies at that platform's import settings)\n");
            _summary.AppendLine("| Scene | GameObjects | Renderers | Mesh colliders (non-convex) | Lights (realtime / shadows) | Materials | Triangles placed | Textures Android MB | Textures PC MB | Meshes MB (embedded + assets) |");
            _summary.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var l in lines)
            {
                var c = l.Split(',');
                _summary.AppendLine($"| {c[0]} | {c[1]} | {c[2]} | {c[7]} | {c[8]} ({c[9]} / {c[10]}) | {c[13]} | {long.Parse(c[15]):N0} | {c[17]} | {c[18]} | {c[16]} + {c[19]} |");
            }
            _summary.AppendLine();
        }

        // ================================================================== summary

        static void WriteSummary(string[] buildScenes, double seconds, long editorBefore)
        {
            // Textures CSV.
            var sb = new StringBuilder("path,group,in_build,type,shape,src_w,src_h,source_bytes,mips,readable,srgb,mip_streaming,used_by_materials,hash");
            foreach (var p in Platforms) sb.Append($",{p}_max,{p}_format,{p}_overridden,{p}_w,{p}_h,{p}_bytes");
            sb.Append('\n');
            foreach (var r in _tex.Values.OrderByDescending(r => r.plat["Android"].bytes))
            {
                sb.Append($"{Csv(r.path)},{Csv(r.group)},{r.inBuild},{r.type},{r.shape},{r.srcW},{r.srcH},{r.sourceBytes},{r.mips},{r.readable},{r.sRGB},{r.streaming},{r.usedByMaterials},{r.hash}");
                foreach (var p in Platforms) { var x = r.plat[p]; sb.Append($",{x.max},{x.fmt},{x.overridden},{x.w},{x.h},{x.bytes}"); }
                sb.Append('\n');
            }
            File.WriteAllText($"{OutDir}/textures.csv", sb.ToString());

            var dups = _tex.Values.Where(r => r.hash != null).GroupBy(r => r.hash).Where(g => g.Count() > 1).ToList();
            var dsb = new StringBuilder("copies,wasted_source_bytes,wasted_android_bytes_in_build,paths\n");
            foreach (var g in dups.OrderByDescending(g => g.Sum(r => r.sourceBytes) - g.First().sourceBytes))
                dsb.Append($"{g.Count()},{g.Sum(r => r.sourceBytes) - g.First().sourceBytes},{Math.Max(0, g.Where(r => r.inBuild).Sum(r => r.plat["Android"].bytes) - g.Where(r => r.inBuild).Select(r => r.plat["Android"].bytes).DefaultIfEmpty(0).Max())},{Csv(string.Join(" ; ", g.Select(r => r.path)))}\n");
            File.WriteAllText($"{OutDir}/textures_duplicates.csv", dsb.ToString());

            var all = _tex.Values.ToList();
            var built = all.Where(r => r.inBuild).ToList();
            var head = new StringBuilder();
            head.AppendLine("# Asset audit (read-only)\n");
            head.AppendLine($"Run {DateTime.Now:yyyy-MM-dd HH:mm}, {seconds:0} s. Build set = the {buildScenes.Length} enabled scenes in Build Settings + Resources folders and everything they reference " +
                            "(phones and the web ship reduced copies of some arenas, so their real sets are a little smaller). Estimates come from each asset's import settings; " +
                            "nothing was changed. CSVs beside this file hold every row.\n");
            head.AppendLine("## Textures\n");
            head.AppendLine($"- {all.Count} textures, {MB(all.Sum(r => r.sourceBytes))} MB of source files; **{built.Count} in a build**, {all.Count - built.Count} not referenced by any build (source only).");
            head.AppendLine($"- Exact duplicates (same file bytes): {dups.Sum(g => g.Count() - 1)} extra copies in {dups.Count} groups, {MB(dups.Sum(g => g.Sum(r => r.sourceBytes) - g.First().sourceBytes))} MB of source.");
            foreach (var p in Platforms)
                head.AppendLine($"- {p}: textures in a build would weigh about **{MB(built.Sum(r => r.plat[p].bytes))} MB** compressed as imported (all of them; one scene loads only its own share, see Scenes).");
            head.AppendLine($"- In a build: {built.Count(r => r.readable)} have Read/Write on (memory doubled), {built.Count(r => !r.mips && r.type == "Default")} default textures without mipmaps, {built.Count(r => r.streaming)} with mip streaming, " +
                            $"{built.Count(r => r.plat["Android"].overridden)} with an Android override, {built.Count(r => r.plat["Android"].fmt.StartsWith("RGBA32") || r.plat["Android"].fmt.StartsWith("ARGB32") || r.plat["Android"].fmt.StartsWith("RGB24"))} uncompressed on Android.");
            int[] sizes = { 4096, 2048, 1024, 512 };
            head.AppendLine("- Imported size on Android (largest side), in a build: " + string.Join(", ", sizes.Select(s => $">= {s}: {built.Count(r => Mathf.Max(r.plat["Android"].w, r.plat["Android"].h) >= s)}")) + ".");
            head.AppendLine("\nTexture memory in a build, Android, by source:\n");
            head.AppendLine("| Source | Textures | Android MB | PC MB | Source MB |");
            head.AppendLine("|---|---|---|---|---|");
            foreach (var g in built.GroupBy(r => r.group).OrderByDescending(g => g.Sum(r => r.plat["Android"].bytes)).Take(15))
                head.AppendLine($"| {g.Key} | {g.Count()} | {MB(g.Sum(r => r.plat["Android"].bytes))} | {MB(g.Sum(r => r.plat["Standalone"].bytes))} | {MB(g.Sum(r => r.sourceBytes))} |");
            head.AppendLine("\nHeaviest textures in a build (Android, as imported):\n");
            foreach (var r in built.OrderByDescending(r => r.plat["Android"].bytes).Take(15))
            {
                var a = r.plat["Android"];
                head.AppendLine($"- {MB(a.bytes)} MB  {r.path} ({r.srcW}x{r.srcH} -> {a.w}x{a.h} {a.fmt}{(r.readable ? ", Read/Write" : "")})");
            }
            head.AppendLine();

            long editorAfter = Profiler.GetTotalAllocatedMemoryLong();
            _summary.AppendLine($"Editor allocation before the audit {MB(editorBefore)} MB, after {MB(editorAfter)} MB (the editor's own numbers; not a player's).");
            File.WriteAllText($"{OutDir}/summary.md", head.ToString() + _summary);
        }
    }
}
#endif
