#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The M1.25 reversible optimisation pilot (Docs/ASSET_OPTIMIZATION.md "Pilot"). <see cref="Run"/> (FPSKitBatch.OptPilotRun,
    /// needs a graphics device: UNITY_GRAPHICS=1) does, in one process:
    /// <list type="number">
    /// <item>the shared-base breakdown: what every build scene's dependency closure has in common, and through which of the
    /// menu's direct references it comes (Build/AssetOptimization/shared_base.md);</item>
    /// <item>picks the in-scene subjects in Desert Outpost and its rooms (a lighting-heavy building, a building with interior
    /// furniture, a residential street, a repeated identical prop group) and the lighting census before;</item>
    /// <item>"before" shots of every subject, close and at gameplay distance, identical camera, light, resolution, no
    /// post-processing (fixed exposure);</item>
    /// <item>applies the pilot: Android texture overrides to the budgets by kind, the same sizes on Standalone as a
    /// measure-only mirror (so this PC can show and measure them), derived meshes beside their sources (the 416k bottle,
    /// the heaviest boulders), Read/Write off on pilot models no code reads; every change recorded with its previous value
    /// in Docs/optimisation/pilot_manifest.json;</item>
    /// <item>"after" shots (derived meshes and the light budget swapped into the open scene, never saved) and side-by-side
    /// pairs, the lighting census after;</item>
    /// <item>the optimised streamed patch: the stream test bed's copies get the derived meshes and a LightBudget (git-ignored
    /// copies only; DesertOutpost.unity is never saved).</item>
    /// </list>
    /// <see cref="Revert"/> puts every recorded change back; <see cref="RevertMirror"/> only the Standalone mirror. Source
    /// files are never touched. Holds no static state between runs (cleared at the top of <see cref="Run"/>).
    /// </summary>
    public static class FPSKitOptPilot
    {
        const string Out = "Build/AssetOptimization";
        public const string ManifestPath = "Docs/optimisation/pilot_manifest.json";
        const string DerivedDir = "Assets/FPSKit_Generated/Optimised";
        const string DesertScene = "Assets/FPSKit_Generated/Scenes/DesertOutpost.unity";
        const string MenuScene = "Assets/FPSKit_Generated/Scenes/Menu.unity";
        const int ShotW = 1600, ShotH = 720;     // a phone's landscape shape
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ manifest

        [Serializable] public class TexChange
        {
            public string path, kind, platform;
            public bool hadOverride;
            public int oldMax, oldQuality, newMax, srcW, srcH;
            public string oldFormat, newFormat;
            public bool measureOnly;
        }

        [Serializable] public class ModelChange { public string path; public bool oldReadable, newReadable; }

        [Serializable] public class Derived { public string source, sourceMesh, derived, collision; public int sourceTris, derivedTris, collisionTris, lodLevels; public string how; }

        [Serializable] public class Manifest
        {
            public string applied;
            public List<TexChange> textures = new List<TexChange>();
            public List<ModelChange> models = new List<ModelChange>();
            public List<Derived> derived = new List<Derived>();
            public List<string> notes = new List<string>();
        }

        // ------------------------------------------------------------------ the pilot set

        /// <summary>Path fragment, kind, Android largest side, Android format (null = keep the platform's automatic one). First match wins.</summary>
        static readonly (string match, string kind, int max, string format)[] Rules =
        {
            ("RMCar26/Materials/RMCar26BodyEmissive", "vehicle (emissive)", 512, null),
            ("RMCar26/Materials/RMCar26PaintAo", "vehicle (AO)", 512, null),
            ("RMCar26/Materials/", "vehicle", 1024, null),
            ("Survivalist/Texture/Body/T_Military_Hands", "first-person arms", 1024, null),
            ("Survivalist/", "ordinary NPC", 512, null),
            ("ThirdParty/PolyHaven/Textures/asphalt_02/", "road", 512, null),
            ("ThirdParty/PolyHaven/Textures/brick_wall_003/", "building (Poly Haven)", 1024, null),
            ("ThirdParty/PolyHaven/Textures/beige_wall_001/", "building (Poly Haven)", 1024, null),
            ("ThirdParty/PolyHaven/Textures/brown_brick_02/", "building (Poly Haven)", 1024, null),
            ("ThirdParty/PolyHaven/Textures/castle_wall_varriation/", "building (Poly Haven)", 1024, null),
            ("ThirdParty/PolyHaven/HDRI/kloofendal_43d_clear_puresky_4k", "sky", 2048, null),
            ("FPSKit_Generated/Textures/SnowSky.png", "sky", 2048, null),
            ("FPSKit_Generated/Textures/Sky_MarsColony.png", "sky", 2048, null),
            ("Art/Blood/LiquidSplashAtlas.png", "effect (alpha)", 1024, "ASTC_4x4"),
            ("Yughues Free Palm Trees/Textures/", "vegetation", 512, null),
            ("Fairground/ThirdParty/concrete_wall_006/", "building (Fairground)", 1024, null),
            ("Fairground/ThirdParty/Asphalt012/", "road (Fairground)", 512, null),
        };

        /// <summary>Meshes derived beside their sources: path, triangle target of the derived base mesh, collision target (0 = none).</summary>
        static readonly (string path, int tris, int collisionTris)[] MeshRules =
        {
            ("Assets/Art/DesertMixedUse/Unity/Desert_Scan_plastic_bottle_gallon.asset", 2000, 0),
            ("Assets/ThirdParty/PolyHaven/Models/namaqualand_boulder_06/namaqualand_boulder_06.fbx", 8000, 1000),
            ("Assets/ThirdParty/PolyHaven/Models/namaqualand_boulder_02/namaqualand_boulder_02.fbx", 8000, 1000),
            ("Assets/ThirdParty/PolyHaven/Models/concrete_road_barrier/concrete_road_barrier.fbx", 4000, 500),
        };

        // ------------------------------------------------------------------ state of one run

        class Subject
        {
            public string id, title;
            public Vector3 closePos, closeLook, playPos, playLook;
            public HashSet<string> textures = new HashSet<string>();
            public string kind;
            public int budget;
            public string detail = "";
        }

        static readonly List<Subject> _scene = new List<Subject>();
        static readonly StringBuilder _report = new StringBuilder();
        static readonly Dictionary<Mesh, Mesh> _swap = new Dictionary<Mesh, Mesh>();
        static readonly Dictionary<Mesh, Mesh> _swapCollision = new Dictionary<Mesh, Mesh>();

        // ================================================================== entry points

        public static void Run()
        {
            _scene.Clear(); _report.Clear(); _swap.Clear(); _swapCollision.Clear();
            Directory.CreateDirectory(Out);
            if (File.Exists(ManifestPath) && LoadManifest().textures.Count > 0)
                throw new Exception($"{ManifestPath} already records an applied pilot: run FPSKitBatch.OptPilotRevert first");
            var t0 = DateTime.Now;
            _report.AppendLine($"# M1.25 pilot run {DateTime.Now:yyyy-MM-dd HH:mm}\n");

            Step("shared base", SharedBase);
            Step("open desert", OpenDesert);
            Step("pick scene subjects", PickSceneSubjects);
            Step("lighting census before", () => LightCensus("before", budget: false));
            Step("scene shots before", () => SceneShots("before"));
            Step("studio shots before", () => StudioShots("before"));
            Manifest m = null;
            Step("apply", () => m = Apply());
            Step("open desert again", OpenDesert);
            Step("scene shots after", () => { SwapInOpenScenes(); SceneShots("after"); });
            Step("lighting census after", () => LightCensus("after", budget: true));
            Step("studio shots after", () => StudioShots("after"));
            Step("pairs", Pairs);
            Step("optimised stream copies", () => OptimiseStreamCopies(m));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _report.AppendLine($"\nRun took {(DateTime.Now - t0).TotalMinutes:0.0} min.");
            File.WriteAllText($"{Out}/pilot_run.md", _report.ToString());
            Debug.Log("[FPSKitOptPilot] done\n" + _report);
        }

        static void Step(string name, Action a)
        {
            var t = DateTime.Now;
            Debug.Log($"[FPSKitOptPilot] {name}...");
            a();
            _report.AppendLine($"- step `{name}`: {(DateTime.Now - t).TotalSeconds:0} s");
        }

        static Manifest LoadManifest() => File.Exists(ManifestPath) ? JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)) : new Manifest();

        static void SaveManifest(Manifest m)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ManifestPath));
            File.WriteAllText(ManifestPath, JsonUtility.ToJson(m, true));
        }

        // ================================================================== 1. shared base

        static double Bpp(string f)
        {
            if (f.Contains("ASTC_4x4") || f.Contains("ASTC_HDR_4x4")) return 8;
            if (f.Contains("ASTC_5x5")) return 5.12;
            if (f.Contains("ASTC_6x6")) return 3.56;
            if (f.Contains("ASTC_8x8")) return 2;
            if (f.Contains("ASTC_10x10")) return 1.28;
            if (f.Contains("ASTC_12x12")) return 0.89;
            if (f.StartsWith("ETC2_RGBA8") || f.StartsWith("BC7") || f.StartsWith("DXT5") || f.StartsWith("BC5") || f.StartsWith("BC6H")) return 8;
            if (f.StartsWith("ETC") || f.StartsWith("DXT1") || f.StartsWith("BC4") || f.StartsWith("EAC_R")) return 4;
            if (f.Contains("RGBAHalf")) return 64;
            if (f.Contains("RGBAFloat")) return 128;
            if (f.Contains("RGBA32") || f.Contains("ARGB32") || f.Contains("BGRA32")) return 32;
            if (f.Contains("RGB24")) return 24;
            if (f.Contains("R16") || f.Contains("RG16") || f.Contains("RGB565") || f.Contains("RGBA4444")) return 16;
            if (f.Contains("Alpha8") || f.Contains("R8")) return 8;
            return 32;
        }

        /// <summary>Android bytes of a texture as its importer stands now (largest side and format), with mips.</summary>
        public static long AndroidBytes(string path, out int w, out int h, out string format)
        {
            w = h = 0; format = "";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return 0;
            ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);
            var ps = ti.GetPlatformTextureSettings("Android");
            int max = ps.overridden ? ps.maxTextureSize : ti.maxTextureSize;
            float scale = Mathf.Min(1f, max / (float)Mathf.Max(1, Mathf.Max(sw, sh)));
            w = Mathf.Max(1, Mathf.RoundToInt(sw * scale)); h = Mathf.Max(1, Mathf.RoundToInt(sh * scale));
            format = ti.GetAutomaticFormat("Android").ToString();
            if (ps.overridden && ps.format != TextureImporterFormat.Automatic) format = ps.format.ToString();
            double bytes = w * (double)h * Bpp(format) / 8.0 * (ti.mipmapEnabled ? 4.0 / 3.0 : 1.0);
            if (ti.textureShape == TextureImporterShape.TextureCube) bytes *= 6.0 / 8.0;   // a cube from a long-lat image: six faces of a quarter-width square... roughly
            return (long)bytes;
        }

        static void SharedBase()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToList();
            if (!scenes.Contains(MenuScene)) scenes.Insert(0, MenuScene);
            var closures = scenes.ToDictionary(s => s, s => new HashSet<string>(AssetDatabase.GetDependencies(s, true)));
            var shared = new HashSet<string>(closures[MenuScene]);
            foreach (var c in closures.Values) shared.IntersectWith(c);
            var tex = shared.Where(p => AssetImporter.GetAtPath(p) is TextureImporter).ToList();
            long total = 0;
            var rows = new List<(string path, long bytes, string dims)>();
            foreach (var p in tex) { long b = AndroidBytes(p, out int w, out int h, out string f); total += b; rows.Add((p, b, $"{w}x{h} {f}")); }

            // Through which of the menu's own references does each come?
            var direct = AssetDatabase.GetDependencies(MenuScene, false).Where(d => d != MenuScene).ToList();
            var via = new Dictionary<string, long>();
            var viaOf = new Dictionary<string, List<string>>();
            foreach (var d in direct)
            {
                var deps = new HashSet<string>(AssetDatabase.GetDependencies(d, true));
                long sum = rows.Where(r => deps.Contains(r.path)).Sum(r => r.bytes);
                if (sum > 0) via[d] = sum;
                foreach (var r in rows) if (deps.Contains(r.path)) { if (!viaOf.TryGetValue(r.path, out var l)) viaOf[r.path] = l = new List<string>(); l.Add(Path.GetFileName(d)); }
            }
            var resources = rows.Where(r => r.path.Contains("/Resources/")).Sum(r => r.bytes);

            var sb = new StringBuilder();
            sb.AppendLine("# Shared base: textures in every build scene's dependency closure (Android estimate)\n");
            sb.AppendLine($"{scenes.Count} build scenes; {shared.Count} assets common to all; **{tex.Count} textures, {total / 1048576.0:0.0} MB** on Android as imported now ({resources / 1048576.0:0.0} MB of it under a Resources folder).");
            sb.AppendLine("A dependency closure is what a scene *references*; what is *resident* is measured in the player build (ResidentProbe, bench/<tag>/res-*/menu.csv).\n");
            sb.AppendLine("## Through which of the menu's direct references (MB; a texture reached through several counts under each)\n");
            foreach (var kv in via.OrderByDescending(k => k.Value).Take(25)) sb.AppendLine($"- {kv.Value / 1048576.0:0.0} MB via `{kv.Key}`");
            sb.AppendLine("\n## Largest shared textures\n");
            foreach (var r in rows.OrderByDescending(r => r.bytes).Take(60))
                sb.AppendLine($"- {r.bytes / 1048576.0:0.00} MB `{r.path}` {r.dims} via {string.Join(", ", (viaOf.TryGetValue(r.path, out var v) ? v : new List<string>()).Distinct().Take(4))}");
            File.WriteAllText($"{Out}/shared_base.md", sb.ToString());
            File.WriteAllLines($"{Out}/shared_base.csv", new[] { "path,android_bytes,dims" }.Concat(rows.OrderByDescending(r => r.bytes).Select(r => $"\"{r.path}\",{r.bytes},{r.dims}")));
            _report.AppendLine($"- shared base: {tex.Count} textures, {total / 1048576.0:0.0} MB Android estimate (shared_base.md)");
        }

        // ================================================================== 2. scene subjects

        static void OpenDesert()
        {
            EditorSceneManager.OpenScene(DesertScene, OpenSceneMode.Single);
            foreach (var r in FPSKitTownRoomScenes.ExistingPaths()) EditorSceneManager.OpenScene(r, OpenSceneMode.Additive);
            Physics.SyncTransforms();
        }

        static IEnumerable<Renderer> Renderers() =>
            UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer));

        static float Ground(Vector3 at)
        {
            if (Physics.Raycast(new Vector3(at.x, 400f, at.z), Vector3.down, out var hit, 800f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return at.y;
        }

        static void AddTextures(Subject s, IEnumerable<Renderer> rs)
        {
            foreach (var r in rs)
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    foreach (var prop in m.GetTexturePropertyNames())
                    {
                        var t = m.GetTexture(prop);
                        if (t == null) continue;
                        var p = AssetDatabase.GetAssetPath(t);
                        if (string.IsNullOrEmpty(p) || !(AssetImporter.GetAtPath(p) is TextureImporter)) continue;
                        if (p.Contains("Lightmap") || p.Contains("/Probes") || p.EndsWith(".exr") && p.Contains("Reflection")) continue;
                        s.textures.Add(p);
                    }
                }
        }

        static Vector3Int Cell(Vector3 p, float size) => new Vector3Int(Mathf.FloorToInt(p.x / size), 0, Mathf.FloorToInt(p.z / size));

        static void PickSceneSubjects()
        {
            var renderers = Renderers().ToList();

            // --- repeated identical props: the most-placed small mesh, at its densest 20 m cell
            var counts = new Dictionary<Mesh, List<Renderer>>();
            foreach (var r in renderers)
            {
                if (!(r is MeshRenderer)) continue;
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null || r.bounds.size.magnitude > 4f || r.bounds.size.magnitude < 0.2f) continue;
                if (!counts.TryGetValue(mesh, out var l)) counts[mesh] = l = new List<Renderer>();
                l.Add(r);
            }
            var top = counts.OrderByDescending(k => k.Value.Count).First();
            var cell = top.Value.GroupBy(r => Cell(r.bounds.center, 20f)).OrderByDescending(g => g.Count()).First().ToList();
            var c0 = cell[0].bounds.center;
            var centre = new Vector3(cell.Average(r => r.bounds.center.x), cell.Average(r => r.bounds.center.y), cell.Average(r => r.bounds.center.z));
            var props = new Subject
            {
                id = "06_repeated_props", title = $"Repeated identical prop: '{top.Key.name}' placed {top.Value.Count} times ({cell.Count} in one 20 m cell)",
                kind = "repeated prop", budget = 256,
                closeLook = c0, closePos = c0 + new Vector3(1.8f, 0.9f, -1.8f),
                playLook = centre, playPos = new Vector3(centre.x - 12f, Ground(centre + new Vector3(-12f, 0, -12f)) + 1.7f, centre.z - 12f),
                detail = $"{top.Key.name}: {top.Key.vertexCount} vertices, {top.Value.Count} instances, {top.Value.Select(r => r.sharedMaterial).Distinct().Count()} material(s)",
            };
            AddTextures(props, new[] { top.Value[0] });
            _scene.Add(props);

            // --- a lighting-heavy building: the 15 m cell with the most real-time lights
            var lights = RealtimeLocalLights();
            var lcell = lights.GroupBy(l => Cell(l.transform.position, 15f)).OrderByDescending(g => g.Count()).First().ToList();
            var lc = new Vector3(lcell.Average(l => l.transform.position.x), lcell.Min(l => l.transform.position.y), lcell.Average(l => l.transform.position.z));
            float floor = lc.y - 1.2f;
            var far = lcell.OrderByDescending(l => (l.transform.position - lc).sqrMagnitude).First().transform.position;
            var lit = new Subject
            {
                id = "04_lighting_heavy_building", title = $"Lighting-heavy building: {lcell.Count} real-time lights in one 15 m cell ({lcell.Count(l => l.shadows != LightShadows.None)} casting shadows)",
                kind = "building", budget = 1024,
                closePos = new Vector3(lc.x, floor, lc.z), closeLook = new Vector3(far.x, floor - 0.3f, far.z),
                playPos = new Vector3(lc.x - 14f, Ground(lc + new Vector3(-14f, 0, -14f)) + 1.7f, lc.z - 14f), playLook = lc,
                detail = $"lights at ({lc.x:0}, {lc.z:0}) in {string.Join(", ", lcell.Select(l => l.gameObject.scene.name).Distinct())}",
            };
            AddTextures(lit, renderers.Where(r => (r.bounds.center - lc).sqrMagnitude < 15f * 15f));
            _scene.Add(lit);

            // --- a building with interior furniture: the 10 m cell of the room scenes with the most furniture
            var words = new[] { "chair", "table", "bed", "sofa", "shelf", "cupboard", "desk", "cabinet", "wardrobe", "couch", "stool", "bench", "dresser" };
            var furniture = renderers.Where(r => r.gameObject.scene.name.Contains("Rooms") && words.Any(w => (r.name + " " + (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "")).ToLowerInvariant().Contains(w))).ToList();
            if (furniture.Count == 0) furniture = renderers.Where(r => words.Any(w => r.name.ToLowerInvariant().Contains(w))).ToList();
            if (furniture.Count > 0)
            {
                var fcell = furniture.GroupBy(r => Cell(r.bounds.center, 10f)).OrderByDescending(g => g.Count()).First().ToList();
                var fc = new Vector3(fcell.Average(r => r.bounds.center.x), fcell.Min(r => r.bounds.min.y), fcell.Average(r => r.bounds.center.z));
                var near = fcell.OrderBy(r => (r.bounds.center - fc).sqrMagnitude).First().bounds.center;
                var farF = fcell.OrderByDescending(r => (r.bounds.center - fc).sqrMagnitude).First().bounds.center;
                var room = new Subject
                {
                    id = "05_building_with_furniture", title = $"Building with interior furniture: {fcell.Count} furniture pieces in one 10 m cell",
                    kind = "furniture", budget = 256,
                    closeLook = near, closePos = near + (new Vector3(fc.x, fc.y + 1.6f, fc.z) - near).normalized * 1.6f + Vector3.up * 0.4f,
                    playPos = new Vector3(fc.x, fc.y + 1.6f, fc.z) - (farF - fc).normalized * 1.0f, playLook = new Vector3(farF.x, fc.y + 0.8f, farF.z),
                    detail = string.Join(", ", fcell.Select(r => r.name).Distinct().Take(10)),
                };
                AddTextures(room, fcell);
                _scene.Add(room);
            }

            // --- a small residential street: the walk-route point with the most houses within 40 m
            var houses = renderers.Where(r => { var n = (r.transform.root.name + "/" + r.name).ToLowerInvariant(); return n.Contains("house") || n.Contains("home") || n.Contains("resid") || n.Contains("dwelling"); }).ToList();
            Vector2 best = WalkRoute.Desert[0], next = WalkRoute.Desert[1]; int bestN = -1;
            for (int i = 0; i + 1 < WalkRoute.Desert.Length; i++)
            {
                var p = WalkRoute.Desert[i];
                int n = houses.Count(h => (new Vector2(h.bounds.center.x, h.bounds.center.z) - p).sqrMagnitude < 1600f);
                if (n > bestN) { bestN = n; best = p; next = WalkRoute.Desert[i + 1]; }
            }
            var at = new Vector3(best.x, Ground(new Vector3(best.x, 0, best.y)) + 1.7f, best.y);
            var along = new Vector3(next.x, at.y, next.y);
            var wall = houses.OrderBy(h => (h.bounds.center - at).sqrMagnitude).FirstOrDefault();
            var wallAt = wall != null ? wall.bounds.ClosestPoint(at) : at + Vector3.forward * 5f;
            var street = new Subject
            {
                id = "07_residential_street", title = $"Small residential street: walk-route point ({best.x:0}, {best.y:0}), {bestN} house renderers within 40 m",
                kind = "building", budget = 1024,
                closePos = wallAt + (at - wallAt).normalized * 3f, closeLook = wallAt,
                playPos = at, playLook = along,
            };
            AddTextures(street, renderers.Where(r => (r.bounds.center - at).sqrMagnitude < 40f * 40f));
            _scene.Add(street);

            var sb = new StringBuilder("# In-scene pilot subjects (picked by rule, Desert Outpost + its room scenes)\n\n");
            foreach (var s in _scene) sb.AppendLine($"- **{s.id}**: {s.title}. {s.detail} | {s.textures.Count} textures to the {s.kind} budget ({s.budget})");
            File.WriteAllText($"{Out}/subjects.md", sb.ToString());
        }

        static List<Light> RealtimeLocalLights() =>
            UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(l => l.enabled && l.type != LightType.Directional && l.lightmapBakeType != LightmapBakeType.Baked).ToList();

        // ================================================================== lighting census

        static void LightCensus(string tag, bool budget)
        {
            var lights = RealtimeLocalLights();
            var all = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var rs = Renderers().ToArray();
            var rb = rs.Select(r => r.bounds).ToArray();
            var cam = new GameObject("CensusCam").AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.aspect = 16f / 9f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;

            var sb = new StringBuilder();
            sb.AppendLine($"## Lighting census {tag}{(budget ? " (with LightBudget: 16 nearest within 60 m)" : "")}\n");
            sb.AppendLine($"Lights in the loaded scenes: {all.Length} ({all.Count(l => l.type == LightType.Directional)} directional); real-time or mixed point/spot/area, enabled: **{lights.Count}**, " +
                          $"{lights.Count(l => l.shadows != LightShadows.None)} with shadows. By scene: " +
                          string.Join(", ", lights.GroupBy(l => l.gameObject.scene.name).Select(g => $"{g.Key} {g.Count()}")));
            if (GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                sb.AppendLine($"URP asset `{urp.name}`: additional lights {urp.additionalLightsRenderingMode}, per object {urp.maxAdditionalLightsCount}, additional-light shadows {(urp.supportsAdditionalLightShadows ? "on" : "off")}.");
            sb.AppendLine("\nAt eye height along the walk route, looking along it (60 degree view, 500 m). *In view* = the light's range sphere is in the view frustum (walls not counted); " +
                          "*affecting* = it reaches a renderer in view; the last column is the most lights reaching any one renderer in view.\n");
            sb.AppendLine("| point | enabled | within 60 m | in view | affecting | affecting, with shadows | budget: on | budget: affecting | most on one renderer |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");

            var pts = new List<(Vector3 at, Vector3 look)>();
            var w = WalkRoute.Desert;
            for (int i = 0; i + 1 < w.Length; i++)
            {
                var a = new Vector3(w[i].x, 0, w[i].y); var b = new Vector3(w[i + 1].x, 0, w[i + 1].y);
                for (float d = 0; d < Vector3.Distance(a, b); d += 30f)
                {
                    var p = Vector3.MoveTowards(a, b, d);
                    p.y = Ground(p) + 1.7f;
                    pts.Add((p, (b - a).normalized));
                }
            }
            foreach (var s in _scene) pts.Add((s.playPos, (s.playLook - s.playPos).normalized));

            var sums = new double[8];
            foreach (var (at, look) in pts)
            {
                cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look));
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                var visible = new List<int>();
                for (int i = 0; i < rb.Length; i++) if ((rb[i].center - at).sqrMagnitude < 250000f && GeometryUtility.TestPlanesAABB(planes, rb[i])) visible.Add(i);
                int near = lights.Count(l => (l.transform.position - at).sqrMagnitude < 3600f);
                var chosen = Nearest(lights, at, 16, 60f);
                int inView = 0, affecting = 0, shadowed = 0, bOn = chosen.Count, bAffect = 0;
                var perRenderer = new Dictionary<int, int>();
                foreach (var l in lights)
                {
                    var lb = new Bounds(l.transform.position, Vector3.one * l.range * 2f);
                    if (!GeometryUtility.TestPlanesAABB(planes, lb)) continue;
                    inView++;
                    bool hits = false;
                    foreach (int i in visible)
                        if (rb[i].Intersects(lb)) { hits = true; perRenderer.TryGetValue(i, out int n); perRenderer[i] = n + 1; }
                    if (!hits) continue;
                    affecting++;
                    if (l.shadows != LightShadows.None) shadowed++;
                    if (chosen.Contains(l)) bAffect++;
                }
                int most = perRenderer.Count > 0 ? perRenderer.Values.Max() : 0;
                sb.AppendLine($"| ({at.x:0}, {at.z:0}) | {lights.Count} | {near} | {inView} | {affecting} | {shadowed} | {bOn} | {bAffect} | {most} |");
                sums[0] += near; sums[1] += inView; sums[2] += affecting; sums[3] += shadowed; sums[4] += bOn; sums[5] += bAffect; sums[6] = Math.Max(sums[6], most); sums[7] = Math.Max(sums[7], affecting);
            }
            int n2 = Mathf.Max(1, pts.Count);
            sb.AppendLine($"\nAverages over {pts.Count} points: within 60 m {sums[0] / n2:0.0}, in view {sums[1] / n2:0.0}, affecting {sums[2] / n2:0.0} (most {sums[7]:0}), " +
                          $"affecting with shadows {sums[3] / n2:0.0}; under the budget on {sums[4] / n2:0.0}, affecting {sums[5] / n2:0.0}; most lights on one renderer {sums[6]:0}.\n");
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            if (tag == "before") File.WriteAllText($"{Out}/lighting.md", "# Lighting census (M1.25)\n\n" + sb);
            else File.AppendAllText($"{Out}/lighting.md", sb.ToString());
            _report.AppendLine($"- lighting census {tag}: {lights.Count} real-time local lights; in view {sums[1] / n2:0.0}, affecting {sums[2] / n2:0.0} a point on average");
        }

        static HashSet<Light> Nearest(List<Light> lights, Vector3 at, int max, float dist) =>
            new HashSet<Light>(lights.Where(l => (l.transform.position - at).sqrMagnitude <= dist * dist).OrderBy(l => (l.transform.position - at).sqrMagnitude).Take(max));

        // ================================================================== shots

        static Camera ShotCamera()
        {
            var cam = new GameObject("PilotShotCam").AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f;
            cam.allowHDR = true; cam.allowMSAA = false;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            data.renderPostProcessing = false;     // fixed exposure: no eye adaptation, no grading, identical before and after
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            return cam;
        }

        static void Render(Camera cam, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var rt = RenderTexture.GetTemporary(ShotW, ShotH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                cam.aspect = ShotW / (float)ShotH;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                RenderPipeline.SubmitRenderRequest(cam, request);
                RenderPipeline.SubmitRenderRequest(cam, request);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(ShotW, ShotH, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, ShotW, ShotH), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally { RenderTexture.ReleaseTemporary(rt); }
        }

        static void SceneShots(string tag)
        {
            DynamicGI.UpdateEnvironment();
            var cam = ShotCamera();
            List<Light> off = null;
            foreach (var s in _scene)
            {
                foreach (var (which, pos, look) in new[] { ("close", s.closePos, s.closeLook), ("play", s.playPos, s.playLook) })
                {
                    if (tag == "after")
                    {
                        // The light budget as the player would have it standing here; put back after the shot.
                        off = RealtimeLocalLights();
                        LightBudget.Choose(off, pos, 16, 60f, apply: true);
                    }
                    cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation((look - pos).sqrMagnitude > 1e-4f ? look - pos : Vector3.forward));
                    Render(cam, $"{Out}/compare/{s.id}/{tag}_{which}.png");
                    if (off != null) { foreach (var l in off) if (l != null) l.enabled = true; off = null; }
                }
            }
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>One studio set-up: a fixed sun, flat ambient, grey background; the subject framed from its bounds.</summary>
        static void StudioShots(string tag)
        {
            var subjects = new List<(string id, Func<GameObject> make, float playDistance)>
            {
                ("01_bottle_416k", () => MeshObject(MeshRules[0].path, tag), 6f),
                ("02_boulder_109k", () => MeshObject(MeshRules[1].path, tag), 25f),
                ("03_road_barrier_61k", () => MeshObject(MeshRules[3].path, tag), 15f),
                ("08_vehicle_RMCar26", () => PrefabWith("RMCar26", "t:Prefab"), 14f),
                ("09_npc_survivalist_soldier", () => PrefabUsing("Survivalist/Texture/Body/T_Military_Head1_color"), 10f),
                ("10_polyhaven_brick_wall", () => Wall("brick_wall_003"), 10f),
                ("11_polyhaven_asphalt_road", () => Wall("asphalt_02", floor: true), 10f),
                ("12_polyhaven_beige_wall", () => Wall("beige_wall_001"), 10f),
                ("13_vegetation_palm", () => PrefabWith("Yughues Free Palm Trees", "t:Prefab"), 18f),
                ("14_blood_atlas", () => Wall("LiquidSplashAtlas", unlit: true), 3f),
                ("15_fairground_concrete_wall", () => Wall("concrete_wall_006"), 10f),
            };
            foreach (var (id, make, playDistance) in subjects)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.62f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.42f, 0.42f);
                RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f);
                RenderSettings.skybox = null;
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 1.4f; sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                GameObject go = null;
                try { go = make(); }
                catch (Exception e) { _report.AppendLine($"- studio {id}: could not make the subject ({e.Message})"); }
                if (go == null) { _report.AppendLine($"- studio {id}: subject not found, skipped"); continue; }
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var cam = ShotCamera();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.36f, 0.37f, 0.39f);
                var dir = new Vector3(-0.55f, 0.32f, -0.77f).normalized;
                float fit = b.extents.magnitude / Mathf.Tan(30f * Mathf.Deg2Rad) * 0.85f;
                foreach (var (which, dist) in new[] { ("close", fit), ("play", Mathf.Max(fit, playDistance)) })
                {
                    cam.transform.position = b.center + dir * dist;
                    cam.transform.LookAt(b.center);
                    Render(cam, $"{Out}/compare/{id}/{tag}_{which}.png");
                }
                // what was shown, for the record
                if (tag == "after" || tag == "before")
                {
                    var tris = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Sum(f => (long)Tris(f.sharedMesh));
                    File.AppendAllText($"{Out}/compare/{id}/shown.txt", $"{tag}: {tris} triangles, {rs.Length} renderers, {rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count()} materials\n");
                }
            }
        }

        static int Tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i); return (int)(n / 3); }

        static GameObject MeshObject(string path, string tag)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderByDescending(Tris).FirstOrDefault();
            if (mesh == null) return null;
            var shown = mesh;
            if (tag == "after")
            {
                var m = LoadManifest();
                var d = m.derived.FirstOrDefault(x => x.source == path);
                if (d != null) shown = AssetDatabase.LoadAssetAtPath<Mesh>(d.derived) ?? mesh;
            }
            var go = new GameObject(mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh = shown;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = MaterialsFor(mesh);
            return go;
        }

        /// <summary>The materials a mesh is shown with in the game: from the first prefab or model that uses it.</summary>
        static Material[] MaterialsFor(Mesh mesh)
        {
            string meshPath = AssetDatabase.GetAssetPath(mesh);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
            var fromModel = go != null ? go.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f => f.sharedMesh == mesh) : null;
            if (fromModel != null) return fromModel.GetComponent<MeshRenderer>().sharedMaterials;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Path.GetDirectoryName(meshPath).Replace('\\', '/'), "Assets/Art/DesertMixedUse", "Assets/FPSKit_Generated" }))
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var f = p != null ? p.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh == mesh) : null;
                if (f != null) return f.GetComponent<MeshRenderer>().sharedMaterials;
            }
            var mats = AssetDatabase.FindAssets("t:Material", new[] { Path.GetDirectoryName(meshPath).Replace('\\', '/') }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).Where(x => x != null).Take(1).ToArray();
            return mats.Length > 0 ? mats : new[] { new Material(Shader.Find("Universal Render Pipeline/Lit")) };
        }

        static GameObject PrefabWith(string pathPart, string filter)
        {
            var path = AssetDatabase.FindAssets(filter).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.Contains(pathPart)).OrderBy(p => p.Length).FirstOrDefault();
            if (path == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            return go;
        }

        static GameObject PrefabUsing(string texturePart)
        {
            foreach (var p in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/FPSKit_Generated" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p.Contains("Soldier") || p.Contains("Grunt") ? 0 : 1))
            {
                if (!AssetDatabase.GetDependencies(p, true).Any(d => d.Contains(texturePart))) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p));
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                return go;
            }
            return null;
        }

        static GameObject Wall(string texturePart, bool floor = false, bool unlit = false)
        {
            var texPath = AssetDatabase.FindAssets("t:Texture2D").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.Contains(texturePart)).OrderBy(p => p.Length).FirstOrDefault();
            if (texPath == null) return null;
            var mat = AssetDatabase.FindAssets("t:Material").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AssetDatabase.GetDependencies(p, false).Contains(texPath)).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault();
            if (mat == null || unlit)
            {
                mat = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.transform.localScale = new Vector3(4f, 3f, 1f);
            if (floor) go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            else go.transform.rotation = Quaternion.Euler(0f, 145f, 0f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>before | after side by side for each subject and view, for Codex.</summary>
        static void Pairs()
        {
            foreach (var dir in Directory.GetDirectories($"{Out}/compare"))
                foreach (var which in new[] { "close", "play" })
                {
                    string a = $"{dir}/before_{which}.png", b = $"{dir}/after_{which}.png";
                    if (!File.Exists(a) || !File.Exists(b)) continue;
                    var ta = new Texture2D(2, 2); ta.LoadImage(File.ReadAllBytes(a));
                    var tb = new Texture2D(2, 2); tb.LoadImage(File.ReadAllBytes(b));
                    var pair = new Texture2D(ta.width + tb.width + 8, Mathf.Max(ta.height, tb.height), TextureFormat.RGB24, false);
                    var fill = Enumerable.Repeat(new Color32(20, 20, 20, 255), pair.width * pair.height).ToArray();
                    pair.SetPixels32(fill);
                    pair.SetPixels32(0, 0, ta.width, ta.height, ta.GetPixels32());
                    pair.SetPixels32(ta.width + 8, 0, tb.width, tb.height, tb.GetPixels32());
                    pair.Apply();
                    File.WriteAllBytes($"{dir}/pair_{which}.png", pair.EncodeToPNG());
                    // How different, as a number: mean absolute difference per channel, 0-255.
                    var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
                    double diff = 0; int n = Mathf.Min(pa.Length, pb.Length);
                    for (int i = 0; i < n; i++) diff += Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b);
                    File.AppendAllText($"{dir}/shown.txt", $"{which}: mean pixel difference before/after {diff / Mathf.Max(1, n) / 3.0:0.00} of 255\n");
                    UnityEngine.Object.DestroyImmediate(ta); UnityEngine.Object.DestroyImmediate(tb); UnityEngine.Object.DestroyImmediate(pair);
                }
        }

        // ================================================================== apply / revert

        static Manifest Apply()
        {
            var m = new Manifest { applied = DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv) };
            m.notes.Add("Android overrides are the pilot. Standalone entries marked measureOnly mirror the sizes so this PC can show and measure them; FPSKitBatch.OptPilotRevertMirror removes only those.");

            // which textures, at what budget
            var plan = new Dictionary<string, (string kind, int max, string format)>();
            var allTex = AssetDatabase.FindAssets("t:Texture").Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            foreach (var p in allTex)
                foreach (var r in Rules)
                    if (p.Contains(r.match)) { plan[p] = (r.kind, r.max, r.format); break; }
            foreach (var s in _scene)
                foreach (var p in s.textures)
                    if (!plan.ContainsKey(p)) plan[p] = ($"{s.kind} ({s.id})", s.budget, null);

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var kv in plan.OrderBy(k => k.Key))
                {
                    if (!(AssetImporter.GetAtPath(kv.Key) is TextureImporter ti)) continue;
                    if (ti.textureType == TextureImporterType.Lightmap || ti.textureType == TextureImporterType.Sprite && kv.Key.Contains("/UI/")) continue;
                    ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                    foreach (var platform in new[] { "Android", "Standalone" })
                    {
                        var ps = ti.GetPlatformTextureSettings(platform);
                        int current = ps.overridden ? ps.maxTextureSize : ti.maxTextureSize;
                        int effective = Mathf.Min(current, Mathf.NextPowerOfTwo(Mathf.Max(sw, sh)));
                        int target = Mathf.Min(kv.Value.max, effective);
                        bool formatChange = platform == "Android" && kv.Value.format != null;
                        if (target >= effective && !formatChange) continue;
                        var c = new TexChange
                        {
                            path = kv.Key, kind = kv.Value.kind, platform = platform, hadOverride = ps.overridden, oldMax = ps.maxTextureSize,
                            oldFormat = ps.format.ToString(), oldQuality = ps.compressionQuality, newMax = target, srcW = sw, srcH = sh,
                            measureOnly = platform == "Standalone",
                        };
                        ps.overridden = true;
                        ps.maxTextureSize = target;
                        if (!c.hadOverride) ps.format = TextureImporterFormat.Automatic;
                        if (formatChange && Enum.TryParse(kv.Value.format, out TextureImporterFormat f)) ps.format = f;
                        c.newFormat = ps.format.ToString();
                        ti.SetPlatformTextureSettings(ps);
                        m.textures.Add(c);
                    }
                    EditorUtility.SetDirty(ti);
                    ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            SaveManifest(m);   // recorded before anything else can fail

            // derived meshes
            Directory.CreateDirectory(DerivedDir);
            foreach (var (path, tris, colTris) in MeshRules)
            {
                var src = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderByDescending(Tris).FirstOrDefault();
                if (src == null) { m.notes.Add($"{path}: not found, no derived mesh"); continue; }
                try
                {
                    var d = DeriveMesh(src, tris, colTris, out string how, out var col, out int levels);
                    string dp = $"{DerivedDir}/{src.name}_pilot{Tris(d)}.asset";
                    AssetDatabase.CreateAsset(d, dp);
                    string cp = null;
                    if (col != null) { cp = $"{DerivedDir}/{src.name}_pilotCollision{Tris(col)}.asset"; AssetDatabase.CreateAsset(col, cp); }
                    foreach (var p in new[] { dp, cp }.Where(x => x != null))
                    {
                        var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<Mesh>(p));
                        so.FindProperty("m_IsReadable").boolValue = false;   // no CPU copy at runtime
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    m.derived.Add(new Derived { source = path, sourceMesh = src.name, derived = dp, collision = cp, sourceTris = Tris(src), derivedTris = Tris(d), collisionTris = col != null ? Tris(col) : 0, lodLevels = levels, how = how });
                }
                catch (Exception e) { m.notes.Add($"{path}: derivation failed: {e.Message}"); }
            }
            AssetDatabase.SaveAssets();

            // Read/Write off on the pilot's model files (no runtime code reads boulders or the barrier: they are scenery)
            foreach (var (path, _, _) in MeshRules)
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi) || !mi.isReadable) continue;
                m.models.Add(new ModelChange { path = path, oldReadable = true, newReadable = false });
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
            SaveManifest(m);
            _report.AppendLine($"- applied: {m.textures.Count(t => !t.measureOnly)} Android overrides, {m.textures.Count(t => t.measureOnly)} Standalone mirror overrides, {m.derived.Count} derived meshes, {m.models.Count} models made unreadable");
            return m;
        }

        /// <summary>
        /// A reduced copy of a mesh with its own UVs and normals: Unity's Mesh LOD generator (MeshLodUtility) on a copy, then
        /// the level nearest the target taken as a new base mesh with only the vertices it uses, then its own LOD chain.
        /// A second, coarser level becomes the collision mesh.
        /// </summary>
        static Mesh DeriveMesh(Mesh src, int target, int colTarget, out string how, out Mesh collision, out int levels)
        {
            var work = UnityEngine.Object.Instantiate(src);
            MeshLodUtility.GenerateMeshLods(work, (MeshLodUtility.LodGenerationFlags)0, -1);
            int Level(int want)
            {
                int best = 0;
                for (int l = 0; l < work.lodCount; l++)
                {
                    long t = 0; for (int s = 0; s < work.subMeshCount; s++) t += work.GetLod(s, l).indexCount / 3;
                    if (t >= want) best = l; else break;
                }
                return best;
            }
            int lvl = Level(target);
            var d = Extract(work, src, lvl, $"{src.name}_pilot");
            MeshLodUtility.GenerateMeshLods(d, (MeshLodUtility.LodGenerationFlags)0, 4);
            levels = d.lodCount;
            collision = colTarget > 0 ? Extract(work, src, Level(colTarget), $"{src.name}_pilotCollision") : null;
            how = $"Mesh LOD level {lvl} of {work.lodCount} taken as the base, unused vertices dropped; then {levels} LOD levels of its own";
            UnityEngine.Object.DestroyImmediate(work);
            return d;
        }

        static Mesh Extract(Mesh work, Mesh src, int level, string name)
        {
            var map = new Dictionary<int, int>();
            var subs = new List<List<int>>();
            using (var data = Mesh.AcquireReadOnlyMeshData(work))
            {
                var md = data[0];
                bool wide = md.indexFormat == IndexFormat.UInt32;
                var idx32 = wide ? md.GetIndexData<uint>() : default;
                var idx16 = wide ? default : md.GetIndexData<ushort>();
                int length = wide ? idx32.Length : idx16.Length;
                for (int s = 0; s < work.subMeshCount; s++)
                {
                    var r = work.GetLod(s, level);
                    int baseVertex = work.GetSubMesh(s).baseVertex;
                    if (r.indexStart + r.indexCount > length) throw new Exception($"LOD range {r.indexStart}+{r.indexCount} outside the index buffer ({length})");
                    var list = new List<int>((int)r.indexCount);
                    for (long i = r.indexStart; i < r.indexStart + r.indexCount; i++)
                    {
                        int v = (int)(wide ? idx32[(int)i] : idx16[(int)i]) + baseVertex;
                        if (!map.TryGetValue(v, out int nv)) map[v] = nv = map.Count;
                        list.Add(nv);
                    }
                    subs.Add(list);
                }
            }
            var order = map.OrderBy(k => k.Value).Select(k => k.Key).ToArray();
            var m = new Mesh { name = name, indexFormat = order.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var v3 = new List<Vector3>(); src.GetVertices(v3); m.SetVertices(order.Select(i => v3[i]).ToList());
            if (src.HasVertexAttribute(VertexAttribute.Normal)) { var n = new List<Vector3>(); src.GetNormals(n); m.SetNormals(order.Select(i => n[i]).ToList()); }
            if (src.HasVertexAttribute(VertexAttribute.Tangent)) { var t = new List<Vector4>(); src.GetTangents(t); m.SetTangents(order.Select(i => t[i]).ToList()); }
            if (src.HasVertexAttribute(VertexAttribute.Color)) { var c = new List<Color32>(); src.GetColors(c); m.SetColors(order.Select(i => c[i]).ToList()); }
            for (int ch = 0; ch < 4; ch++)
            {
                if (!src.HasVertexAttribute(VertexAttribute.TexCoord0 + ch)) continue;
                var uv = new List<Vector4>(); src.GetUVs(ch, uv); m.SetUVs(ch, order.Select(i => uv[i]).ToList());
            }
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s, false);
            m.RecalculateBounds();
            return m;
        }

        static void SwapInOpenScenes()
        {
            var m = LoadManifest();
            _swap.Clear(); _swapCollision.Clear();
            foreach (var d in m.derived)
            {
                var src = AssetDatabase.LoadAllAssetsAtPath(d.source).OfType<Mesh>().FirstOrDefault(x => x.name == d.sourceMesh);
                var dm = AssetDatabase.LoadAssetAtPath<Mesh>(d.derived);
                if (src == null || dm == null) continue;
                _swap[src] = dm;
                var cm = d.collision != null ? AssetDatabase.LoadAssetAtPath<Mesh>(d.collision) : null;
                if (cm != null) _swapCollision[src] = cm;
            }
            int n = 0, c = 0;
            foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (f.sharedMesh != null && _swap.TryGetValue(f.sharedMesh, out var to)) { f.sharedMesh = to; n++; }
            foreach (var mc in UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mc.sharedMesh != null && (_swapCollision.TryGetValue(mc.sharedMesh, out var to) || _swap.TryGetValue(mc.sharedMesh, out to))) { mc.sharedMesh = to; c++; }
            _report.AppendLine($"- derived meshes swapped into the open (unsaved) scene: {n} renderers, {c} colliders");
        }

        /// <summary>The optimised streamed patch: the git-ignored test-bed copies get the derived meshes and a LightBudget.</summary>
        static void OptimiseStreamCopies(Manifest m)
        {
            if (!File.Exists(FPSKitStreamSlice.BasePath)) { _report.AppendLine("- stream copies: none (run BuildDesertStreamPatch)"); return; }
            var paths = new[] { FPSKitStreamSlice.BasePath }.Concat(Enumerable.Range(0, 4).Select(k => FPSKitStreamSlice.TilePath(k / 2, k % 2))).ToArray();
            var lines = new List<string>();
            for (int i = 0; i < paths.Length; i++)
            {
                var scene = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Single);
                SwapInOpenScenes();
                if (i == 0 && UnityEngine.Object.FindAnyObjectByType<LightBudget>() == null)
                {
                    var go = new GameObject("LightBudget (M1.25 pilot)");
                    go.AddComponent<LightBudget>();
                    SceneManager.MoveGameObjectToScene(go, scene);
                }
                EditorSceneManager.SaveScene(scene);
                lines.Add(Path.GetFileNameWithoutExtension(paths[i]));
            }
            m.notes.Add("The streamed patch's copies (Assets/FPSKit_Generated/Stream, git-ignored) carry the derived meshes and a LightBudget; re-slicing restores them.");
            SaveManifest(m);
            _report.AppendLine($"- optimised stream copies saved: {string.Join(", ", lines)}");
        }

        public static void Revert() => Revert(mirrorOnly: false);
        public static void RevertMirror() => Revert(mirrorOnly: true);

        static void Revert(bool mirrorOnly)
        {
            var m = LoadManifest();
            int n = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var g in m.textures.Where(t => !mirrorOnly || t.measureOnly).GroupBy(t => t.path))
                {
                    if (!(AssetImporter.GetAtPath(g.Key) is TextureImporter ti)) continue;
                    foreach (var c in g)
                    {
                        if (!c.hadOverride) ti.ClearPlatformTextureSettings(c.platform);
                        else
                        {
                            var ps = ti.GetPlatformTextureSettings(c.platform);
                            ps.overridden = true; ps.maxTextureSize = c.oldMax; ps.compressionQuality = c.oldQuality;
                            if (Enum.TryParse(c.oldFormat, out TextureImporterFormat f)) ps.format = f;
                            ti.SetPlatformTextureSettings(ps);
                        }
                        n++;
                    }
                    EditorUtility.SetDirty(ti);
                    ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            m.textures.RemoveAll(t => !mirrorOnly || t.measureOnly);
            if (!mirrorOnly)
            {
                foreach (var c in m.models)
                    if (AssetImporter.GetAtPath(c.path) is ModelImporter mi) { mi.isReadable = c.oldReadable; mi.SaveAndReimport(); n++; }
                m.models.Clear();
                m.notes.Add($"reverted {DateTime.Now:yyyy-MM-dd HH:mm}; derived meshes kept in {DerivedDir} (delete the folder to remove them; nothing outside the stream test bed references them)");
            }
            SaveManifest(m);
            Debug.Log($"[FPSKitOptPilot] reverted {n} settings{(mirrorOnly ? " (Standalone mirror only)" : "")}");
        }
    }
}
#endif
