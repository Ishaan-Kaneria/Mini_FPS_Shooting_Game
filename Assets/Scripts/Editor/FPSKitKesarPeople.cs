#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Kesar's citizens into the game (FP1.4 step 2, 2026-12-18): the four approved MakeHuman bodies (NPC-001; Codex's KesarCitizens_v1,
    /// approved by Ishaan) as Humanoid prefabs. Only the FBX and the 512 maps were copied, to Assets/Characters/KesarCitizens; the approval
    /// folder and its .blend files are never touched. Made here, all regenerable: the import settings (Humanoid from the model, no clips,
    /// face keys kept, compressed maps with mips), each wear map with its alpha marking shirt and trousers (so a walker's seed recolours
    /// them, NPC-002), three materials per body on FPSKit/KesarCitizen, one animator (idle, walk, run, flee, cower), and a prefab per body
    /// in Resources/KesarPeople with its four detail levels, a body capsule for impacts and the sixteen wound regions switched off
    /// (nobody is harmable in FP1.4). Run with FPSKitBatch.BuildKesarPeople; check with VerifyKesarPeople.
    /// </summary>
    public static class FPSKitKesarPeople
    {
        public const string Source = "Assets/Characters/KesarCitizens", Out = "Assets/FPSKit_Generated/KesarPeople", Prefabs = "Assets/Resources/KesarPeople", Approval = "Assets/Characters/KesarCitizens/Approval~";
        public static readonly string[] Bodies = { "MaleA", "MaleB", "FemaleA", "FemaleB" };
        const string Report = "Build/KesarPeople/people.txt";

        [Serializable] class Region { public string bone, BodyPart; public float[] start, end; public float radius; }

        // ------------------------------------------------------------------ build

        [MenuItem("FPSKit/Kesar/Build Citizens")]
        public static void BuildMenu() => Build();

        public static int Build()
        {
            var log = new StringBuilder(); int bad = 0;
            try
            {
                Folder(Out); Folder(Prefabs);
                var ctrl = Controller(log);
                foreach (var b in Bodies)
                {
                    foreach (var m in new[] { "Skin", "Trim", "Wear" }) Map($"{Source}/{b}_{m}.png");   // the source wear map too (it only feeds the derived one)
                    Model($"{Source}/{b}.fbx", true);
                    var (shirtGrey, trouserGrey) = WearMap(b, log);
                    Map($"{Out}/{b}_Wear.png");
                    var mats = new Dictionary<string, Material>
                    {
                        ["Skin"] = Mat(b, "Skin", $"{Source}/{b}_Skin.png", 0.3f, false, false, 0, 0),
                        ["Trim"] = Mat(b, "Trim", $"{Source}/{b}_Trim.png", 0.15f, true, false, 0, 0),
                        ["Wear"] = Mat(b, "Wear", $"{Out}/{b}_Wear.png", 0.12f, false, true, shirtGrey, trouserGrey),
                    };
                    var p = Prefab(b, mats, ctrl, log); if (p == null) bad++;
                    Model($"{Source}/{b}.fbx", false);
                }
                AssetDatabase.SaveAssets();
            }
            catch (Exception e) { log.AppendLine("FAIL " + e); bad++; }
            Write(log); Debug.Log($"[FPSKit] Kesar citizens built: {(bad == 0 ? "PASS" : "FAIL")} (report {Report})\n{log}");
            return bad == 0 ? 0 : 1;
        }

        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; var parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
        static void Write(StringBuilder log) { Directory.CreateDirectory(Path.GetDirectoryName(Report)); File.WriteAllText(Report, log.ToString()); }

        /// <summary>A map as an ordinary NPC's (ASSET_OPTIMIZATION.md: 512, compressed, mips, no CPU copy; ASTC 6x6 on Android).</summary>
        static void Map(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) throw new Exception("no map at " + path);
            bool change = t.textureShape != TextureImporterShape.Texture2D || t.textureType != TextureImporterType.Default || t.maxTextureSize != 512 || !t.mipmapEnabled || t.isReadable || t.textureCompression != TextureImporterCompression.Compressed || !t.sRGBTexture || t.alphaSource != TextureImporterAlphaSource.FromInput || t.alphaIsTransparency;
            var a = t.GetPlatformTextureSettings("Android");
            if (!a.overridden || a.format != TextureImporterFormat.ASTC_6x6 || a.maxTextureSize != 512) { a.overridden = true; a.format = TextureImporterFormat.ASTC_6x6; a.maxTextureSize = 512; t.SetPlatformTextureSettings(a); change = true; }
            if (!change) return;
            t.textureType = TextureImporterType.Default; t.textureShape = TextureImporterShape.Texture2D; t.maxTextureSize = 512; t.mipmapEnabled = true; t.isReadable = false; t.sRGBTexture = true;
            t.textureCompression = TextureImporterCompression.Compressed; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false;
            t.SaveAndReimport();
        }

        /// <summary>Humanoid from the model, no clips, face keys kept, materials named as in the FBX (only their names are used: each slot's
        /// map), readable only while this builder reads the uvs.</summary>
        static void Model(string path, bool readable)
        {
            AssetDatabase.ImportAsset(path);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) throw new Exception("no model at " + path);
            if (mi.animationType == ModelImporterAnimationType.Human && mi.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel && !mi.importAnimation && mi.importBlendShapes && mi.isReadable == readable
                && mi.materialImportMode == ModelImporterMaterialImportMode.ImportStandard && mi.materialLocation == ModelImporterMaterialLocation.InPrefab && mi.meshCompression == ModelImporterMeshCompression.Off && !mi.optimizeGameObjects && !mi.importCameras && !mi.importLights) return;
            mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; mi.importAnimation = false;
            mi.importBlendShapes = true; mi.isReadable = readable; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.meshCompression = ModelImporterMeshCompression.Off; mi.optimizeGameObjects = false; mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.SaveAndReimport();
        }

        /// <summary>What a slot's map is (Skin, Trim or Wear), from the FBX's material name (MaleA_Wear...).</summary>
        static string Kind(Material m, string b)
        {
            var n = m ? m.name : ""; foreach (var k in new[] { "Skin", "Trim", "Wear" }) if (n == b + "_" + k) return k;
            throw new Exception($"{b}: a slot's material is '{n}', expected {b}_Skin, {b}_Trim or {b}_Wear");
        }

        /// <summary>
        /// The wear map with its alpha marking what each pixel is: the shirt where Top_LOD0's faces lie on the map, the trousers where
        /// Trousers_LOD0's do, every other pixel taking its nearest garment (so mip levels never blend a garment with "neither"). Returns the
        /// garments' average brightness (linear), which the shader divides by so the cloth keeps its weave in any colour.
        /// </summary>
        static (float shirt, float trousers) WearMap(string b, StringBuilder log)
        {
            string fbx = $"{Source}/{b}.fbx", dst = $"{Out}/{b}_Wear.png";
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false); src.LoadImage(File.ReadAllBytes($"{Source}/{b}_Wear.png"));
            int w = src.width, h = src.height; var px = src.GetPixels32(); var label = new byte[w * h];   // 0 none, 1 shirt, 2 trousers
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            foreach (var (mesh, lab) in new[] { ("Top_LOD0", (byte)1), ("Trousers_LOD0", (byte)2) })
            {
                var r = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.name == mesh) ?? throw new Exception($"{b}: no {mesh}");
                var m = r.sharedMesh; var uv = m.uv; var tri = m.triangles;
                for (int i = 0; i < tri.Length; i += 3) Raster(uv[tri[i]], uv[tri[i + 1]], uv[tri[i + 2]], w, h, label, lab);
            }
            double[] sum = new double[3]; int[] n = new int[3];
            for (int i = 0; i < px.Length; i++) if (label[i] != 0) { var c = ((Color)px[i]).linear; sum[label[i]] += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b; n[label[i]]++; }
            if (n[1] < 500 || n[2] < 500) throw new Exception($"{b}: shirt {n[1]} and trousers {n[2]} pixels on the wear map; expected thousands");
            Fill(label, w, h);
            for (int i = 0; i < px.Length; i++) px[i].a = label[i] == 1 ? (byte)153 : (byte)51;
            var o = new Texture2D(w, h, TextureFormat.RGBA32, false, false); o.SetPixels32(px); File.WriteAllBytes(dst, o.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(o);
            float gs = (float)(sum[1] / n[1]), gt = (float)(sum[2] / n[2]);
            log.AppendLine($"{b}: wear map {w}x{h}, shirt {n[1]} px (average {gs:0.000}), trousers {n[2]} px (average {gt:0.000})");
            return (gs, gt);
        }

        static void Raster(Vector2 a, Vector2 b, Vector2 c, int w, int h, byte[] label, byte lab)
        {
            a = new Vector2(a.x * w, a.y * h); b = new Vector2(b.x * w, b.y * h); c = new Vector2(c.x * w, c.y * h);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1);
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(area) < 1e-6f) return;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float u = ((b.x - p.x) * (c.y - p.y) - (c.x - p.x) * (b.y - p.y)) / area, v = ((c.x - p.x) * (a.y - p.y) - (a.x - p.x) * (c.y - p.y)) / area, t = 1 - u - v;
                const float e = -0.02f; if (u >= e && v >= e && t >= e) label[y * w + x] = lab;   // a little over the edge: no gaps at seams
            }
        }

        /// <summary>Every unmarked pixel takes the nearest garment (breadth first from all marked ones).</summary>
        static void Fill(byte[] label, int w, int h)
        {
            var q = new Queue<int>(); for (int i = 0; i < label.Length; i++) if (label[i] != 0) q.Enqueue(i);
            while (q.Count > 0) { int i = q.Dequeue(), x = i % w, y = i / w; foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue; int j = ny * w + nx; if (label[j] == 0) { label[j] = label[i]; q.Enqueue(j); } } }
        }

        static Material Mat(string b, string kind, string map, float smooth, bool cut, bool wear, float shirtGrey, float trouserGrey)
        {
            string path = $"{Out}/{b}_{kind}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); bool create = m == null;
            var sh = Shader.Find("FPSKit/KesarCitizen") ?? throw new Exception("shader FPSKit/KesarCitizen missing");
            if (create) m = new Material(sh); else m.shader = sh;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(map);
            if (!tex) { AssetDatabase.ImportAsset(map, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport); tex = AssetDatabase.LoadAssetAtPath<Texture2D>(map); }   // a first import of a new map
            m.SetTexture("_BaseMap", tex ? tex : throw new Exception("no map " + map));
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Cutoff", 0.35f); m.SetFloat("_Cull", cut ? (float)CullMode.Off : (float)CullMode.Back);
            m.SetFloat("_AlphaTest", cut ? 1 : 0); if (cut) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Wear", wear ? 1 : 0); if (wear) m.EnableKeyword("_CITIZEN_WEAR"); else m.DisableKeyword("_CITIZEN_WEAR");
            m.SetFloat("_ShirtGrey", shirtGrey); m.SetFloat("_TrouserGrey", trouserGrey);
            m.renderQueue = cut ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry; m.enableInstancing = false;
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The citizens' clips: idle, walk, run (flee is the run played faster) and cower.</summary>
        static (AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip cower) Clips()
        {
            const string starter = "Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/";
            var idle = Clip("Assets/Animations/Mixamo/Idle/Idle_Breathing.fbx") ?? Clip(starter + "Stand--Idle.anim.fbx");
            var walk = Clip(starter + "Locomotion--Walk_N.anim.fbx"); var run = Clip(starter + "Locomotion--Run_N.anim.fbx"); var cower = Clip("Assets/Animations/Mixamo/Life/Life_Cower.fbx");
            if (!idle || !walk || !run) throw new Exception("the idle, walk or run clip is missing");
            return (idle, walk, run, cower);
        }

        static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        /// <summary>
        /// One animator for all four (Humanoid clips play on any of them): a blend on Speed, idle (0), walk (1.4 m/s), run (4.8), flee (6.0, the
        /// run played a quarter faster), and Cower while Fear is up and the walker has stopped. No deaths or hurts: nobody is harmable in FP1.4.
        /// </summary>
        static AnimatorController Controller(StringBuilder log)
        {
            string path = $"{Out}/KesarCitizen.controller"; AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float); c.AddParameter("Fear", AnimatorControllerParameterType.Float); c.AddParameter(new AnimatorControllerParameter { name = "Way", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var (idle, walk, run, cower) = Clips();
            var sm = c.layers[0].stateMachine; var loco = c.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, 1.4f); tree.AddChild(run, 4.8f); tree.AddChild(run, 6.0f);
            var kids = tree.children; kids[3].timeScale = 1.25f; tree.children = kids;
            sm.defaultState = loco;
            // Foot IK on: the clips are retargeted from another skeleton, and without it the MPFB bodies' soles drift 7 cm up and down over a
            // step (FP1.4 step 3: -65 to +4 mm from the root); with it each foot goes where the clip put it, planted at the root
            loco.iKOnFeet = true; loco.speedParameter = "Way"; loco.speedParameterActive = true;   // -1: the same steps backwards (stepping back from someone, FP1.4b)
            if (cower)
            {
                var st = sm.AddState("Cower"); st.motion = cower; st.iKOnFeet = true;
                var into = loco.AddTransition(st); into.hasExitTime = false; into.duration = 0.25f; into.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Fear"); into.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
                var back = st.AddTransition(loco); back.hasExitTime = false; back.duration = 0.25f; back.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                var calm = st.AddTransition(loco); calm.hasExitTime = false; calm.duration = 0.4f; calm.AddCondition(AnimatorConditionMode.Less, 0.5f, "Fear");
            }
            log.AppendLine($"animator: idle {idle.name}, walk {walk.name}, run {run.name}, flee {run.name} x1.25, cower {(cower ? cower.name : "none")}");
            // the feet go onto the real surface near the player (KesarCitizen.OnAnimatorIK): the base layer runs the IK pass
            var layers = c.layers; layers[0].iKPass = true; c.layers = layers;
            EditorUtility.SetDirty(c); return c;
        }

        static GameObject Prefab(string b, Dictionary<string, Material> mats, AnimatorController ctrl, StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Source}/{b}.fbx");
            var json = JsonUtility.FromJson<Wrap>("{\"r\":" + RegionsJson(b) + "}");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Citizen_" + b; go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var an = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!an.avatar || !an.avatar.isHuman || !an.avatar.isValid) { log.AppendLine($"FAIL {b}: the avatar is not a valid Humanoid"); Object.DestroyImmediate(go); return null; }
            // the importer makes a LODGroup from the _LOD0.._LOD3 names; it hid the merged levels whenever the body was near (2026-12-18).
            // KesarCitizen.Show alone picks the level, so the group goes
            foreach (var g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
            var cit = go.AddComponent<KesarCitizen>(); cit.body = b; cit.male = b.StartsWith("Male"); cit.animator = an;
            var lv = new List<SkinnedMeshRenderer>[4]; for (int i = 0; i < 4; i++) lv[i] = new List<SkinnedMeshRenderer>();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int l = r.name.EndsWith("_LOD0") ? 0 : r.name == b + "_LOD1" ? 1 : r.name == b + "_LOD2" ? 2 : r.name == b + "_LOD3" ? 3 : -1;
                if (l < 0) { log.AppendLine($"{b}: {r.name} is not a detail level, removed"); Object.DestroyImmediate(r.gameObject); continue; }
                r.sharedMaterials = r.sharedMaterials.Select(m => mats[Kind(m, b)]).ToArray(); r.enabled = false;
                r.quality = l == 0 ? SkinQuality.Bone4 : l == 3 ? SkinQuality.Bone1 : SkinQuality.Bone2;
                r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.BlendProbes; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lv[l].Add(r);
            }
            if (lv.Any(x => x.Count == 0)) { log.AppendLine($"FAIL {b}: a level is missing"); Object.DestroyImmediate(go); return null; }
            if (!Trim(b, go, an, lv, log)) { Object.DestroyImmediate(go); return null; }
            {   // the ground speed of the walk and the run: a walker's stride rate is its pace over these, so its feet do not slide
                var (_, walkClip, runClip, _) = Clips(); var cit0 = go.GetComponent<KesarCitizen>();
                cit0.walkClipSpeed = PlantedSpeed(an, walkClip); cit0.runClipSpeed = PlantedSpeed(an, runClip); an.Rebind();
                log.AppendLine($"{b}: the walk clip covers {cit0.walkClipSpeed:0.00} m/s on the ground, the run {cit0.runClipSpeed:0.00} m/s");
                if (cit0.walkClipSpeed < 0.6f || cit0.walkClipSpeed > 2.5f || cit0.runClipSpeed < 2.5f || cit0.runClipSpeed > 8f) { log.AppendLine($"FAIL {b}: the clip speeds are not a walk and a run"); Object.DestroyImmediate(go); return null; }
                // the sole: the lowest point of the shoes over the walk, from the root (the clips hold the planted foot a little under it);
                // the body stands that much higher so the planted sole meets the ground (step 3: the feet sank 1-3 cm)
                var shoes = lv[0].FirstOrDefault(r => r.name == "Shoes_LOD0"); if (!shoes) { log.AppendLine($"FAIL {b}: no Shoes_LOD0 to measure the sole"); Object.DestroyImmediate(go); return null; }
                float lowest = float.MaxValue; var lows = new List<float>();
                for (int i = 0; i < 16; i++)
                {
                    Pose(an, walkClip, walkClip.length * i / 16f); var m = Baked(shoes); float low = float.MaxValue; foreach (var v in m.vertices) low = Mathf.Min(low, v.y - go.transform.position.y); Object.DestroyImmediate(m);
                    lows.Add(low); lowest = Mathf.Min(lowest, low);
                }
                cit0.soleLift = -lows.Average(); an.Rebind();   // far away (no foot IK) the soles go as much up as down; near, the IK plants them
                log.AppendLine($"{b}: the planted sole is {lowest * 1000:0} mm from the root over the walk (frames {string.Join(" ", lows.Select(x => (x * 1000).ToString("0")))} mm): the body stands {cit0.soleLift * 1000:0} mm up (the step's average)");
                if (lows.Max() - lows.Min() > 0.02f) log.AppendLine($"{b}: the clip's lower sole moves {(lows.Max() - lows.Min()) * 1000:0} mm over a step even on its own foot goals: the walkers' foot IK moves the body to plant it");
                if (Mathf.Abs(cit0.soleLift) > 0.08f) { log.AppendLine($"FAIL {b}: a sole lift of {cit0.soleLift:0.000} m is not a small correction"); Object.DestroyImmediate(go); return null; }
            }
            for (int l = 0; l < 4; l++)
            {
                cit.levels[l] = new KesarCitizen.Level { renderers = lv[l].OrderBy(r => r.name).ToArray(), triangles = lv[l].Sum(r => Tris(r.sharedMesh)), draws = lv[l].Sum(r => r.sharedMesh.subMeshCount) };
            }
            cit.faces = new[] { "Head_LOD0", "Brows_LOD0" }.Select(n => lv[0].FirstOrDefault(r => r.name == n)).Where(r => r).ToArray();
            var bounds = new Bounds(go.transform.position, Vector3.zero); foreach (var r in lv[0]) bounds.Encapsulate(r.bounds);
            cit.height = bounds.max.y - Mathf.Max(0f, bounds.min.y);
            float radius = global::WorldSettings.PedestrianRadiusM;
            cit.capsule = go.AddComponent<CapsuleCollider>(); cit.capsule.direction = 1; cit.capsule.radius = radius; cit.capsule.height = Mathf.Max(cit.height, 2 * radius); cit.capsule.center = new Vector3(0, cit.capsule.height / 2, 0);
            Links(go, an, cit, json.r, log, b);
            var path = $"{Prefabs}/{b}.prefab"; var saved = PrefabUtility.SaveAsPrefabAsset(go, path); Object.DestroyImmediate(go);
            log.AppendLine($"{b}: {string.Join(", ", Enumerable.Range(0, 4).Select(l => $"level {l} {cit.levels[l].triangles} triangles / {cit.levels[l].draws} draws"))}; height {cit.height:0.000} m; {cit.woundLinks.Length} wound links off");
            return saved;
        }

        // ------------------------------------------------------------------ the merged levels' hidden skin (FP1.4 step 3, Ishaan 2026-12-19)

        /// <summary>Sampled poses: idle, walk and run (flee is the run, faster) through their cycles, and cower.</summary>
        static List<(string name, AnimationClip clip, float t)> Poses()
        {
            var (idle, walk, run, cower) = Clips(); var res = new List<(string, AnimationClip, float)>();
            foreach (var (n, c, k) in new[] { ("idle", idle, 4), ("walk", walk, 8), ("run", run, 8), ("cower", cower, 4) }) if (c) for (int i = 0; i < k; i++) res.Add((n, c, c.length * i / k));
            return res;
        }

        /// <summary>Puts a Humanoid body in a clip's pose at a time (edit mode).</summary>
        static bool _sampleDirect;
        static void Pose(Animator an, AnimationClip clip, float t)
        {
            if (_sampleDirect) { var c0 = an.cullingMode; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; try { clip.SampleAnimation(an.gameObject, t); } finally { an.cullingMode = c0; } return; }
            // the body's renderers are off while it is built, and an Animator that culls by renderer then moves no bone (FP1.4 step 3, first
            // Studio run: the hand stood still): sample with it always animating, then put its mode back
            var cull = an.cullingMode; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var graph = UnityEngine.Playables.PlayableGraph.Create("kesar pose"); graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
            try
            {
                var cp = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip); cp.SetApplyFootIK(false);   // with true a bare clip playable moves no bone (2026-12-20: the hand check fell back to SampleAnimation); the game's foot IK is in the states and the walkers var o = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "pose", an); o.SetSourcePlayable(cp);
                cp.SetTime(t); graph.Evaluate();
            }
            finally { graph.Destroy(); an.cullingMode = cull; }
        }

        /// <summary>How fast a clip carries the body over the ground with the root held still: the planted (lower) foot slides back at that
        /// speed. The median over a cycle of the lower foot's backward speed.</summary>
        static float PlantedSpeed(Animator an, AnimationClip clip)
        {
            var l = an.GetBoneTransform(HumanBodyBones.LeftToes) ?? an.GetBoneTransform(HumanBodyBones.LeftFoot); var r = an.GetBoneTransform(HumanBodyBones.RightToes) ?? an.GetBoneTransform(HumanBodyBones.RightFoot);
            const int N = 80; var speeds = new List<float>(); float dt = clip.length / N; Vector3 pl = default, pr = default;
            for (int i = 0; i <= N; i++)
            {
                Pose(an, clip, i * dt); var fl = an.transform.InverseTransformPoint(l.position); var fr = an.transform.InverseTransformPoint(r.position);
                if (i > 0) { var low = fl.y < fr.y ? (fl, pl) : (fr, pr); speeds.Add(-(low.Item1.z - low.Item2.z) / dt); }
                pl = fl; pr = fr;
            }
            speeds.Sort(); return speeds.Count == 0 ? 0f : speeds[speeds.Count / 2];
        }

        /// <summary>A skinned piece as drawn in the pose it is in now, in world space.</summary>
        static Mesh Baked(SkinnedMeshRenderer r)
        {
            var m = new Mesh(); r.BakeMesh(m, false); var w = r.transform.localToWorldMatrix; var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = w.MultiplyPoint3x4(v[i]); m.vertices = v; m.RecalculateBounds(); return m;
        }

        /// <summary>
        /// The merged levels (1-3) lose only the skin the clothes always hide: a skin triangle goes when that level's own clothes lie over it, seen
        /// straight from outside (30 cm out to 6 cm in, at its middle and near each corner), in every sampled frame of idle, walk, run and cower.
        /// The trimmed copies are this builder's (Out/*_LOD*_Trimmed.asset); the model and its complete bodies are untouched. Then, from 30 cm
        /// out, each removed place must meet the trimmed level's own surface from the outside in every pose (no hole into the body).
        /// </summary>
        static bool Trim(string b, GameObject go, Animator an, List<SkinnedMeshRenderer>[] lv, StringBuilder log)
        {
            var covers = lv[0].Where(r => r.name == "Top_LOD0" || r.name == "Trousers_LOD0" || r.name == "Shoes_LOD0").ToList();
            if (covers.Count != 3) { log.AppendLine($"FAIL {b}: expected Top, Trousers and Shoes at full detail, found {string.Join(", ", covers.Select(c => c.name))}"); return false; }
            var poses = Poses(); an.Rebind();
            {   // the poses must really move the body (a pose sampler that did nothing would pass everything)
                var hand = an.GetBoneTransform(HumanBodyBones.RightHand); var walkPoses = poses.Where(x => x.name == "walk").ToList(); // the widest the hand travels between any two of the walk's frames (two frames half a cycle apart can hold the arm in the same place)
                var arm = an.GetBoneTransform(HumanBodyBones.RightUpperArm); float turn = 0f;
                float Travel() { var at = new List<Vector3>(); var rot = new List<Quaternion>(); foreach (var w in walkPoses) { Pose(an, w.clip, w.t); at.Add(hand.position); rot.Add(arm.localRotation); } float m = 0f; turn = 0f; for (int i = 0; i < at.Count; i++) for (int j = 0; j < at.Count; j++) { m = Mathf.Max(m, (at[i] - at[j]).magnitude); turn = Mathf.Max(turn, Quaternion.Angle(rot[i], rot[j])); } return m; }
                _sampleDirect = false; float graphM = Travel(), graphTurn = turn; _sampleDirect = true; float directM = Travel(), directTurn = turn; _sampleDirect = directM > graphM * 1.5f && graphM < 0.05f;
                var h0 = Vector3.zero; var h1 = Vector3.right * (_sampleDirect ? directM : graphM);
                log.AppendLine($"{b}: right hand over the walk: {graphM:0.000} m (upper arm turns {graphTurn:0} deg) by a playable graph, {directM:0.000} m ({directTurn:0} deg) by AnimationClip.SampleAnimation; walk clip {walkPoses[0].clip.name}, {walkPoses[0].clip.length:0.00} s, humanoid {walkPoses[0].clip.isHumanMotion}; animator initialised {an.isInitialized}, active {an.isActiveAndEnabled}; poses sampled by {(_sampleDirect ? "SampleAnimation" : "the playable graph")}");
                if ((h1 - h0).magnitude < 0.05f) { log.AppendLine($"FAIL {b}: sampling the walk did not move the hand ({(h1 - h0).magnitude:0.000} m)"); return false; }
                log.AppendLine($"{b}: {poses.Count} poses sampled (the right hand travels {(h1 - h0).magnitude:0.00} m between two walk frames)");
            }
            bool backs = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; var temp = new List<Object>(); bool ok = true;
            try
            {
                var levels = new[] { 1, 2, 3 }.Select(l => lv[l][0]).ToArray(); var source = levels.Select(r => r.sharedMesh).ToArray();
                var skinSub = levels.Select(r => Array.FindIndex(r.sharedMaterials, m => m && m.name == $"{b}_Skin")).ToArray();
                if (skinSub.Any(x => x < 0)) { log.AppendLine($"FAIL {b}: a merged level has no skin part"); return false; }
                Tuck(b, levels[2], ref source[2], skinSub[2], an, temp, log);
                var hidden = levels.Select((r, i) => Enumerable.Repeat(true, (int)(source[i].GetIndexCount(skinSub[i]) / 3)).ToArray()).ToArray();
                // what may cover skin: the shirt and trousers (the wear part) and the shoes (of the trim part, what hangs on the feet). Not the
                // eyes, brows, teeth or hair, which share the trim part: counted as clothes, they took the eyelids, ears and nostrils away
                // (found in the pose pictures, 2026-12-21). And skin that hangs on the head is never removed at all.
                var headT = an.GetBoneTransform(HumanBodyBones.Head); var feet = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.Select(an.GetBoneTransform).ToArray();
                var clothTris = new int[3][]; int headKept = 0, coverTris = 0, notClothes = 0;
                for (int i = 0; i < 3; i++)
                {
                    var bones = levels[i].bones; var bw = source[i].boneWeights; bool On(int vert, Transform root) { var w = bw[vert]; float x = 0f; if (w.weight0 > 0 && bones[w.boneIndex0].IsChildOf(root)) x += w.weight0; if (w.weight1 > 0 && bones[w.boneIndex1].IsChildOf(root)) x += w.weight1; if (w.weight2 > 0 && bones[w.boneIndex2].IsChildOf(root)) x += w.weight2; if (w.weight3 > 0 && bones[w.boneIndex3].IsChildOf(root)) x += w.weight3; return x > 0.3f; }
                    var sk = source[i].GetTriangles(skinSub[i]); for (int k = 0; k < hidden[i].Length; k++) if (On(sk[3 * k], headT) || On(sk[3 * k + 1], headT) || On(sk[3 * k + 2], headT)) { hidden[i][k] = false; headKept++; }
                    var ct = new List<int>();
                    for (int sm = 0; sm < source[i].subMeshCount; sm++)
                    {
                        if (sm == skinSub[i]) continue; var st = source[i].GetTriangles(sm); bool wear = levels[i].sharedMaterials[sm].name == $"{b}_Wear";
                        for (int k = 0; k < st.Length; k += 3) if (wear || feet.Any(f => On(st[k], f) && On(st[k + 1], f) && On(st[k + 2], f))) { ct.Add(st[k]); ct.Add(st[k + 1]); ct.Add(st[k + 2]); coverTris++; } else notClothes++;
                    }
                    clothTris[i] = ct.ToArray();
                }
                log.AppendLine($"{b}: covers are {coverTris} clothes and shoe triangles over the three levels; {notClothes} eye, brow, teeth and hair triangles are no cover; {headKept} head skin triangles are never removed");
                var holder = new GameObject("kesar trim covers"); temp.Add(holder); var cols = new HashSet<Collider>();
                // a skin triangle goes only where this level's own clothes lie over it, seen straight from outside (from 30 cm out to 6 cm
                // inside), at its middle and near each corner, in every pose: what the level draws, not the full-detail clothes (first Studio
                // run: tested against those, 1-6% of the removed places showed through the simpler clothes of the cheaper levels)
                foreach (var (name, clip, t) in poses)
                {
                    Pose(an, clip, t);
                    for (int i = 0; i < levels.Length; i++)
                    {
                        var m = Baked(levels[i]); temp.Add(m); var v = m.vertices; var tri = source[i].GetTriangles(skinSub[i]);
                        var cloth = new Mesh { indexFormat = m.indexFormat }; temp.Add(cloth); cloth.vertices = v; cloth.triangles = clothTris[i]; cloth.RecalculateBounds();
                        foreach (Transform c in holder.transform) Object.DestroyImmediate(c.gameObject); var o = new GameObject("clothes"); o.transform.SetParent(holder.transform, false); var mc = o.AddComponent<MeshCollider>(); mc.sharedMesh = cloth; Physics.SyncTransforms();
                        for (int k = 0; k < hidden[i].Length; k++)
                        {
                            if (!hidden[i][k]) continue; Vector3 a = v[tri[3 * k]], bb = v[tri[3 * k + 1]], c = v[tri[3 * k + 2]], mid = (a + bb + c) / 3f, n = Vector3.Cross(bb - a, c - a);
                            if (n.sqrMagnitude < 1e-12f) continue; n.Normalize();
                            foreach (var p in new[] { mid, Vector3.Lerp(mid, a, 0.75f), Vector3.Lerp(mid, bb, 0.75f), Vector3.Lerp(mid, c, 0.75f) })
                                if (!mc.Raycast(new Ray(p + n * 0.3f, -n), out var h, 0.36f) || Vector3.Dot(h.normal, n) <= 0f) { hidden[i][k] = false; break; }
                        }
                    }
                }
                // the trimmed copies, then the hole check on each in every pose. A removed place the check finds open (an arm hanging against the
                // body can stand between, which the clothes-only test above does not see) is put back and the copies made again, until none is
                // open; the last round's count is reported and must be 0
                var trimmed = new Mesh[3]; var holes = new int[3]; var worst = new string[3]; var restored = new int[3]; int round = 0;
                while (true)
                {
                for (int i = 0; i < 3; i++)
                {
                    var src = source[i]; var copy = Object.Instantiate(src); copy.name = src.name + "_Trimmed"; var tri = src.GetTriangles(skinSub[i]); var keep = new List<int>(tri.Length);
                    for (int k = 0; k < hidden[i].Length; k++) if (!hidden[i][k]) { keep.Add(tri[3 * k]); keep.Add(tri[3 * k + 1]); keep.Add(tri[3 * k + 2]); }
                    copy.SetTriangles(keep, skinSub[i], true); string path = $"{Out}/{b}_LOD{i + 1}_Trimmed.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (old) { EditorUtility.CopySerialized(copy, old); Object.DestroyImmediate(copy); trimmed[i] = old; } else { AssetDatabase.CreateAsset(copy, path); trimmed[i] = copy; }
                    levels[i].sharedMesh = trimmed[i];
                }
                var open = new[] { new HashSet<int>(), new HashSet<int>(), new HashSet<int>() }; holes = new int[3]; worst = new string[3];
                foreach (var (name, clip, t) in poses)
                {
                    Pose(an, clip, t);
                    for (int i = 0; i < 3; i++)
                    {
                        var after = Baked(levels[i]); temp.Add(after); var before = after;   // the trimmed copy keeps every vertex: only its skin triangles are fewer
                        foreach (Transform c in holder.transform) Object.DestroyImmediate(c.gameObject); var o = new GameObject("trimmed"); o.transform.SetParent(holder.transform, false); var mc = o.AddComponent<MeshCollider>(); mc.sharedMesh = after; Physics.SyncTransforms();
                        var v = before.vertices; var tri = source[i].GetTriangles(skinSub[i]); int here = 0;
                        for (int k = 0; k < hidden[i].Length; k++)
                        {
                            if (!hidden[i][k]) continue; Vector3 a = v[tri[3 * k]], bb = v[tri[3 * k + 1]], c = v[tri[3 * k + 2]], mid = (a + bb + c) / 3f, n = Vector3.Cross(bb - a, c - a); if (n.sqrMagnitude < 1e-12f) continue; n.Normalize();
                            // from outside in: the first thing met must be a surface facing out, at most 6 cm inside where the skin was
                            if (!mc.Raycast(new Ray(mid + n * 0.3f, -n), out var h, 0.36f) || Vector3.Dot(h.normal, n) < 0f) { here++; open[i].Add(k); }
                        }
                        if (here > holes[i]) { holes[i] = here; worst[i] = $"{name} at {t:0.00} s"; }
                    }
                }
                if (open.All(x => x.Count == 0) || round == 6) break;
                for (int i = 0; i < 3; i++) foreach (var k in open[i]) { hidden[i][k] = false; restored[i]++; }
                round++;
                }
                {   // measured by height, not by bones: standing, no removed skin lies above the head's joint
                    var idle = poses.First(x => x.name == "idle"); Pose(an, idle.clip, idle.t); float neckY = headT.position.y;
                    for (int i = 0; i < 3; i++)
                    {
                        var m = Baked(levels[i]); temp.Add(m); var v = m.vertices; var tri = source[i].GetTriangles(skinSub[i]); int up = 0; for (int k = 0; k < hidden[i].Length; k++) if (hidden[i][k] && (v[tri[3 * k]].y + v[tri[3 * k + 1]].y + v[tri[3 * k + 2]].y) / 3f > neckY) up++;
                        log.AppendLine($"{(up == 0 ? "" : "FAIL ")}{b}: level {i + 1}: skin removed above the head's joint: {up} (must be 0)"); if (up > 0) ok = false;
                    }
                }
                for (int i = 0; i < 3; i++)
                {
                    int removed = hidden[i].Count(x => x), all = hidden[i].Length; float share = removed == 0 ? 0 : holes[i] / (float)removed;
                    log.AppendLine($"{b}: level {i + 1} skin {all} triangles, {removed} always under the clothes removed ({Tris(source[i])} -> {Tris(trimmed[i])} triangles); {restored[i]} put back after the hole check ({round} rounds); places seen into from outside, worst pose: {holes[i]}{(holes[i] > 0 ? $" ({worst[i]})" : "")}");
                    if (holes[i] > 0) { log.AppendLine($"FAIL {b}: level {i + 1} has {holes[i]} of {removed} removed places open to the outside ({worst[i]})"); ok = false; }
                    // no CPU copy in the game (ASSET_OPTIMIZATION.md), as the model's own meshes
                    var so = new SerializedObject(trimmed[i]); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(trimmed[i]);
                }
            }
            finally { Physics.queriesHitBackfaces = backs; foreach (var o in temp) if (o) Object.DestroyImmediate(o); an.Rebind(); }
            return ok;
        }

        /// <summary>
        /// The cheapest level's skin runs in long triangles from the bare neck to under the shirt, and its simple shirt lies lower than the
        /// body in places: skin showed through at the collar and shoulder, and leaving those triangles out would open the neck. So in this
        /// builder's copy only, a skin corner the clothes lie over (or that stands out of them by up to 6 cm) is moved in until it is 2 cm under
        /// the cloth. Corners on the head and corners no cloth covers stay where they are.
        /// </summary>
        static void Tuck(string b, SkinnedMeshRenderer r, ref Mesh source, int skinSub, Animator an, List<Object> temp, StringBuilder log)
        {
            var head = an.GetBoneTransform(HumanBodyBones.Head); var bones = r.bones; var bw = source.boneWeights; var v = source.vertices; var nor = source.normals;
            float unit = 1.7f / Mathf.Max(source.bounds.size.x, Mathf.Max(source.bounds.size.y, source.bounds.size.z)) ; unit = unit > 0.3f && unit < 3f ? 1f : 1f / unit;   // mesh units a metre
            bool Head(int i) { var w = bw[i]; float x = 0f; if (bones[w.boneIndex0].IsChildOf(head)) x += w.weight0; if (bones[w.boneIndex1].IsChildOf(head)) x += w.weight1; if (bones[w.boneIndex2].IsChildOf(head)) x += w.weight2; if (bones[w.boneIndex3].IsChildOf(head)) x += w.weight3; return x > 0.05f; }
            var ct = new List<int>(); for (int s = 0; s < source.subMeshCount; s++) if (r.sharedMaterials[s].name == $"{b}_Wear") ct.AddRange(source.GetTriangles(s));
            var cloth = new Mesh { indexFormat = source.indexFormat }; temp.Add(cloth); cloth.vertices = v; cloth.triangles = ct.ToArray(); cloth.RecalculateBounds();
            var o = new GameObject("tuck cloth"); temp.Add(o); var mc = o.AddComponent<MeshCollider>(); mc.sharedMesh = cloth; Physics.SyncTransforms();
            var skin = new HashSet<int>(source.GetTriangles(skinSub)); var place = new Dictionary<Vector3, Vector3>(); var sum = new Dictionary<Vector3, Vector3>(); var bare = new HashSet<Vector3>();
            foreach (int i in skin) { sum.TryGetValue(v[i], out var n0); sum[v[i]] = n0 + nor[i]; if (Head(i)) bare.Add(v[i]); }   // corners that share a place move as one
            int moved = 0; float most = 0f;
            foreach (var kv in sum)
            {
                if (bare.Contains(kv.Key) || kv.Value.sqrMagnitude < 1e-8f) continue; var n = kv.Value.normalized;
                if (!mc.Raycast(new Ray(kv.Key + n * 0.10f * unit, -n), out var h, 0.16f * unit) || Vector3.Dot(h.normal, n) <= 0f) continue;
                float under = 0.10f - h.distance / unit, by = 0.02f - under; if (by <= 0f) continue;   // under: how far the cloth lies over the skin (less than 0: the skin stands out of it)
                place[kv.Key] = kv.Key - n * by * unit; moved++; most = Mathf.Max(most, by);
            }
            foreach (int i in skin) if (place.TryGetValue(v[i], out var to)) v[i] = to;
            // then in the poses themselves (the shirt slides over the shoulder as the arm drops): wherever a skin triangle still stands out of
            // the cloth under it, its covered corners go in a centimetre at a time, 12 cm at most, until none does
            var orig = source.vertices; var work = Object.Instantiate(source); temp.Add(work); work.vertices = v; var keepMesh = r.sharedMesh; r.sharedMesh = work;
            var tri = source.GetTriangles(skinSub); var binds = source.bindposes; var clav = new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }.Select(an.GetBoneTransform).Where(x => x).ToArray();
            float Clav(int i) { var w = bw[i]; float x = 0f; if (clav.Contains(bones[w.boneIndex0])) x += w.weight0; if (clav.Contains(bones[w.boneIndex1])) x += w.weight1; if (clav.Contains(bones[w.boneIndex2])) x += w.weight2; if (clav.Contains(bones[w.boneIndex3])) x += w.weight3; return x; }
            var covered = new HashSet<Vector3>(); foreach (int i in skin) if (!bare.Contains(orig[i])) { var n = sum[orig[i]]; if (n.sqrMagnitude < 1e-8f) continue; n.Normalize(); if (Clav(i) > 0.2f || mc.Raycast(new Ray(orig[i] + n * 0.10f * unit, -n), out var h, 0.20f * unit) && Vector3.Dot(h.normal, n) > 0f) covered.Add(orig[i]); }
            var all = Poses(); var poses = new[] { "idle", "walk", "run", "cower" }.SelectMany(name => { var of = all.Where(x => x.name == name).ToList(); return name == "idle" ? of.Take(1) : of.Where((x, k) => k % Mathf.Max(1, of.Count / 3) == 0); }).ToList();
            int first = -1, left = 0, round = 0; float deepest = 0f;
            // the men only: their long sleeves hide the arm; on the women, clean after the first pass, it bent the bare arm under the short sleeve
            // (seen in a render of the mesh, 2026-12-21)
            for (; b.StartsWith("Male") && round <= 12; round++)
            {
                var push = new Dictionary<Vector3, Vector3>(); left = 0;
                foreach (var (name, clip, t) in poses)
                {
                    Pose(an, clip, t); var m = Baked(r); var wv = m.vertices; var cm = new Mesh { indexFormat = m.indexFormat }; cm.vertices = wv; cm.triangles = ct.ToArray(); cm.RecalculateBounds(); mc.sharedMesh = null; mc.sharedMesh = cm; Physics.SyncTransforms();
                    for (int k = 0; k < tri.Length; k += 3)
                    {
                        Vector3 a = wv[tri[k]], bb = wv[tri[k + 1]], c = wv[tri[k + 2]], n = Vector3.Cross(bb - a, c - a); if (n.sqrMagnitude < 1e-12f) continue; n.Normalize(); bool any = false;
                        for (int u = 0; u <= 5; u++) for (int q = 0; q <= 5 - u; q++)
                        {
                            float fa = u / 5f, fb = q / 5f, fc = 1f - fa - fb; var at = a * fa + bb * fb + c * fc;
                            if (!mc.Raycast(new Ray(at + n * 0.002f, -n), out var h, 0.10f) || Vector3.Dot(h.normal, n) < 0.3f) continue;   // cloth right under the skin, facing the same way: the skin stands out of it
                            any = true; for (int e = 0; e < 3; e++) { int i = tri[k + e]; if ((e == 0 ? fa : e == 1 ? fb : fc) < 0.15f || !covered.Contains(orig[i])) continue; push[orig[i]] = -n; }
                            if (push.Count > 0) foreach (int e in new[] { 0, 1, 2 }) { int i = tri[k + e]; if (!push.TryGetValue(orig[i], out var by) || by != -n) continue; var w = bw[i]; var M = Matrix4x4.zero; void Add(int bi, float x) { if (x <= 0f) return; var bm = bones[bi].localToWorldMatrix * binds[bi]; for (int z = 0; z < 16; z++) M[z] += bm[z] * x; } Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3); push[orig[i]] = M.inverse.MultiplyVector(-n).normalized; }
                        }
                        if (any) left++;
                    }
                    Object.DestroyImmediate(cm); Object.DestroyImmediate(m);
                }
                if (first < 0) first = left; if (left == 0 || push.Count == 0 || round == 12) break;
                foreach (int i in skin) if (push.TryGetValue(orig[i], out var d)) { v[i] += d * 0.01f * unit; deepest = Mathf.Max(deepest, (v[i] - orig[i]).magnitude / unit); }
                work.vertices = v;
            }
            r.sharedMesh = keepMesh; an.Rebind();
            log.AppendLine($"{b}: level 3 in {poses.Count} poses: skin triangles standing out of the clothes {first}, after {round} rounds of moving covered corners in {left} (deepest corner {deepest * 100f:0.0} cm)");
            int headMoved = 0; var was = source.vertices; for (int i = 0; i < v.Length; i++) if (v[i] != was[i] && Head(i)) headMoved++;
            var copy = Object.Instantiate(source); copy.name = source.name; copy.vertices = v; temp.Add(copy); source = copy; r.sharedMesh = copy;
            log.AppendLine($"{(headMoved == 0 ? "" : "FAIL ")}{b}: level 3: {moved} of {sum.Count} skin corners tucked 2 cm under the cloth over them (the most {most * 100f:0.0} cm); corners on the head moved: {headMoved} (must be 0)");
        }

        /// <summary>Height of what a skinned renderer draws in the pose it is in now (CPU skinning, world metres).</summary>
        public static float Drawn(IEnumerable<SkinnedMeshRenderer> rs)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in rs) { var m = new Mesh(); r.BakeMesh(m, true); foreach (var x in m.vertices) { float y = r.transform.TransformPoint(x).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); } Object.DestroyImmediate(m); }
            return hi > lo ? hi - lo : 0f;
        }

        [Serializable] class Wrap { public Region[] r; }
        /// <summary>The model's regions (bone, ends, radius, body part) from its approval JSON, as a list (JsonUtility reads no dictionaries).</summary>
        static string RegionsJson(string b)
        {
            string text = File.ReadAllText($"{Approval}/{b}.json"); int i = text.IndexOf("\"regions\"", StringComparison.Ordinal); int s = text.IndexOf('{', i), depth = 0, e = s;
            for (; e < text.Length; e++) { if (text[e] == '{') depth++; else if (text[e] == '}' && --depth == 0) break; }
            var body = text.Substring(s + 1, e - s - 1); var parts = new List<string>(); depth = 0; int start = -1;
            for (int k = 0; k < body.Length; k++) { if (body[k] == '{') { if (depth++ == 0) start = k; } else if (body[k] == '}' && --depth == 0) parts.Add(body.Substring(start, k - start + 1)); }
            return "[" + string.Join(",", parts) + "]";
        }

        static int Tris(Mesh m) { long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3; return (int)n; }

        /// <summary>
        /// The sixteen wound regions as capsules on their bones, switched off (links kept for when people can be hurt). A region runs from its
        /// bone to the bone whose head is the region's end in the approval data; where none is (hand, foot, top of the head) it runs on the
        /// bone's own direction for the region's length.
        /// </summary>
        static void Links(GameObject go, Animator an, KesarCitizen cit, Region[] regions, StringBuilder log, string b)
        {
            var bones = new Dictionary<string, Transform>(StringComparer.Ordinal); foreach (var t in go.GetComponentsInChildren<Transform>(true)) bones[t.name.Replace("mixamorig:", "")] = t;
            var heads = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText($"{Approval}/{b}.json"), "\"mixamorig:([A-Za-z0-9]+)\": \\[(?:null|\"[^\"]*\"), \\[([-0-9.e]+), ([-0-9.e]+), ([-0-9.e]+)\\]")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => (name: m.Groups[1].Value, p: new Vector3(F(m.Groups[2].Value), F(m.Groups[3].Value), F(m.Groups[4].Value)))).ToList();
            var links = new List<Collider>(); var parts = new List<string>();
            foreach (var reg in regions)
            {
                if (!bones.TryGetValue(reg.bone, out var bone)) { log.AppendLine($"{b}: no bone {reg.bone} for a wound region"); continue; }
                var end = new Vector3(reg.end[0], reg.end[1], reg.end[2]); float len = (end - new Vector3(reg.start[0], reg.start[1], reg.start[2])).magnitude;
                var at = heads.Where(x => (x.p - end).magnitude < 0.002f && bones.ContainsKey(x.name)).Select(x => bones[x.name]).FirstOrDefault();
                Vector3 dir = at ? (at.position - bone.position).normalized : reg.bone == "Head" ? Vector3.up : bone.parent ? (bone.position - bone.parent.position).normalized : Vector3.up;
                if (!at && reg.bone.EndsWith("Foot") && bones.TryGetValue(reg.bone.Replace("Foot", "ToeBase"), out var toe)) dir = (toe.position - bone.position).normalized;
                var link = new GameObject("Link_" + reg.BodyPart + "_" + reg.bone); link.transform.SetParent(bone, false);
                var cap = link.AddComponent<CapsuleCollider>(); cap.radius = reg.radius; cap.height = len + 2 * reg.radius;
                var local = bone.InverseTransformDirection(dir); var ax = new[] { Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z) }; cap.direction = Array.IndexOf(ax, ax.Max());
                cap.center = bone.InverseTransformVector(dir * len / 2); cap.enabled = false; links.Add(cap); parts.Add(reg.BodyPart);
            }
            cit.woundLinks = links.ToArray(); cit.woundParts = parts.ToArray();
        }
        static float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ check

        public static int Verify()
        {
            var log = new StringBuilder(); int bad = 0; void Fail(string m) { bad++; log.AppendLine("FAIL " + m); }
            foreach (var b in Bodies)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/{b}.prefab"); if (!p) { Fail($"{b}: no prefab"); continue; }
                var c = p.GetComponent<KesarCitizen>(); var an = p.GetComponent<Animator>();
                if (!an || !an.avatar || !an.avatar.isHuman || !an.avatar.isValid) Fail($"{b}: not a valid Humanoid");
                var human = an.avatar.humanDescription.human; if (human.Length < 15) Fail($"{b}: only {human.Length} bones mapped");
                var text = File.ReadAllText($"{Approval}/{b}.json"); var want = System.Text.RegularExpressions.Regex.Matches(text, "\"mixamorig:([A-Za-z0-9]+)\": \\[").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
                var have = new HashSet<string>(p.GetComponentsInChildren<Transform>(true).Select(t => t.name.Replace("mixamorig:", "")));
                var missing = want.Where(x => !have.Contains(x)).ToList(); if (want.Count != 64 || missing.Count > 0) Fail($"{b}: {want.Count} bones in the approval data, missing in Unity: {string.Join(", ", missing)}");
                var stats = System.Text.RegularExpressions.Regex.Matches(text.Substring(text.IndexOf("\"stats\"", StringComparison.Ordinal)), "\"(\\d)\": \\[(\\d+), (\\d+)").Cast<System.Text.RegularExpressions.Match>().Take(4).Select(m => (int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))).ToArray();
                for (int l = 0; l < 4; l++)
                {
                    var lv = c.levels[l]; if (lv == null || lv.renderers.Length == 0) { Fail($"{b}: level {l} empty"); continue; }
                    // the approved model's own levels; a merged level drawn is its trimmed copy, which may only have less skin (FP1.4 step 3)
                    int whole = lv.triangles;
                    if (l > 0)
                    {
                        var r = lv.renderers[0]; var src = AssetDatabase.LoadAllAssetsAtPath($"{Source}/{b}.fbx").OfType<Mesh>().FirstOrDefault(m => m.name == $"{b}_LOD{l}");
                        if (!src) { Fail($"{b}: the model has no {b}_LOD{l}"); continue; }
                        whole = Tris(src); var mine = r.sharedMesh; int skin = Array.FindIndex(r.sharedMaterials, m => m && m.name == $"{b}_Skin");
                        if (AssetDatabase.GetAssetPath(mine) != $"{Out}/{b}_LOD{l}_Trimmed.asset") Fail($"{b}: level {l} does not draw its trimmed copy ({AssetDatabase.GetAssetPath(mine)})");
                        else if (mine.vertexCount != src.vertexCount || mine.subMeshCount != src.subMeshCount || Enumerable.Range(0, src.subMeshCount).Any(k => k != skin && mine.GetIndexCount(k) != src.GetIndexCount(k)) || mine.GetIndexCount(skin) > src.GetIndexCount(skin)) Fail($"{b}: level {l}'s trimmed copy differs from the model in more than its skin");
                        else log.AppendLine($"{b}: level {l} draws {lv.triangles} of the model's {whole} triangles ({(whole - lv.triangles)} hidden skin left out)");
                    }
                    if (l < stats.Length && (whole != stats[l].Item1 || lv.renderers.Length != stats[l].Item2)) Fail($"{b}: level {l} of the model has {whole} triangles in {lv.renderers.Length} pieces, approved {stats[l].Item1} in {stats[l].Item2}");
                    foreach (var r in lv.renderers) foreach (var m in r.sharedMaterials) if (!m || m.shader.name != "FPSKit/KesarCitizen" || !m.GetTexture("_BaseMap")) Fail($"{b}: {r.name} has a material without its map");
                }
                var faces = c.faces.Where(f => f && f.sharedMesh.GetBlendShapeIndex("Blink") >= 0).Count(); if (faces < 1) Fail($"{b}: no face with a Blink key in full detail");
                {   // every level must draw the whole body (the merged levels once drew a dot)
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(p); var ic = inst.GetComponent<KesarCitizen>(); var full0 = Drawn(ic.levels[0].renderers);
                    for (int l = 0; l < 4; l++) { float d = Drawn(ic.levels[l].renderers); if (d < 0.9f * full0 || d < 1.4f) Fail($"{b}: level {l} draws {d:0.000} m of the body's {full0:0.000} m"); }
                    Object.DestroyImmediate(inst);
                }
                if (c.levels.Skip(1).Any(lv => lv.renderers.Any(r => r.sharedMesh.blendShapeCount > 0))) log.AppendLine($"{b}: note, a merged level carries face keys");
                float h = float.Parse(System.Text.RegularExpressions.Regex.Match(File.ReadAllText($"{Approval}/roundtrip.json"), $"\"{b}\".*?\"height\": ([0-9.]+)", System.Text.RegularExpressions.RegexOptions.Singleline).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (Mathf.Abs(c.height - h) > 0.04f) Fail($"{b}: {c.height:0.000} m tall in Unity, {h:0.000} m approved (hair adds 1-2 cm)");
                if (c.woundLinks.Length != 16 || c.woundLinks.Any(w => !w || w.enabled)) Fail($"{b}: {c.woundLinks.Length} wound links, all must be there and off");
                if (p.GetComponentInChildren<LODGroup>(true)) Fail($"{b}: has a LODGroup; it would hide levels KesarCitizen shows");
                if (p.GetComponentInChildren<Health>(true)) Fail($"{b}: has Health; nobody is harmable in FP1.4");
                foreach (var m in new[] { $"{Source}/{b}_Skin.png", $"{Source}/{b}_Trim.png", $"{Out}/{b}_Wear.png" })
                {
                    var t = (TextureImporter)AssetImporter.GetAtPath(m); var a = t.GetPlatformTextureSettings("Android");
                    if (t.maxTextureSize > 512 || !t.mipmapEnabled || t.isReadable || t.textureCompression == TextureImporterCompression.Uncompressed || !a.overridden || a.format != TextureImporterFormat.ASTC_6x6) Fail($"{m}: not 512 compressed with mips (ASTC 6x6 on Android)");
                }
                log.AppendLine($"{b}: Humanoid, 64 bones, {string.Join(" / ", c.levels.Select(lv => $"{lv.triangles} tris {lv.draws} draws"))}, {c.height:0.000} m, faces {faces}, 16 links off");
            }
            // the Studio copy has no LICENSES.md (sync sends Assets, Packages, ProjectSettings, Tools, WorldPlan): checked where it exists
            if (!File.Exists("LICENSES.md")) log.AppendLine("LICENSES.md not in this copy of the project; checked on the laptop");
            else if (!File.ReadAllText("LICENSES.md").Contains("KesarCitizens")) Fail("LICENSES.md has no line for the Kesar citizens");
            log.Insert(0, $"Kesar citizens check {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC: {(bad == 0 ? "PASS" : $"FAIL ({bad})")}\n");
            Directory.CreateDirectory("Build/KesarPeople"); File.WriteAllText("Build/KesarPeople/verify.txt", log.ToString());
            Debug.Log($"[FPSKit] {(bad == 0 ? "PASS" : "FAIL")} VerifyKesarPeople\n{log}");
            return bad == 0 ? 0 : 1;
        }
    }
}
#endif
