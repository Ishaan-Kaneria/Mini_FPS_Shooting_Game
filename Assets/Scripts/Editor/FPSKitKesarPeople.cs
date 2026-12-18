#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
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

        static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        /// <summary>
        /// One animator for all four (Humanoid clips play on any of them): a blend on Speed, idle (0), walk (1.4 m/s), run (4.8), flee (6.0, the
        /// run played a quarter faster), and Cower while Fear is up and the walker has stopped. No deaths or hurts: nobody is harmable in FP1.4.
        /// </summary>
        static AnimatorController Controller(StringBuilder log)
        {
            string path = $"{Out}/KesarCitizen.controller"; AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float); c.AddParameter("Fear", AnimatorControllerParameterType.Float);
            const string starter = "Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/";
            var idle = Clip("Assets/Animations/Mixamo/Idle/Idle_Breathing.fbx") ?? Clip(starter + "Stand--Idle.anim.fbx");
            var walk = Clip(starter + "Locomotion--Walk_N.anim.fbx"); var run = Clip(starter + "Locomotion--Run_N.anim.fbx"); var cower = Clip("Assets/Animations/Mixamo/Life/Life_Cower.fbx");
            if (!idle || !walk || !run) throw new Exception("the idle, walk or run clip is missing");
            var sm = c.layers[0].stateMachine; var loco = c.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f); tree.AddChild(walk, 1.4f); tree.AddChild(run, 4.8f); tree.AddChild(run, 6.0f);
            var kids = tree.children; kids[3].timeScale = 1.25f; tree.children = kids;
            sm.defaultState = loco;
            if (cower)
            {
                var st = sm.AddState("Cower"); st.motion = cower;
                var into = loco.AddTransition(st); into.hasExitTime = false; into.duration = 0.25f; into.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Fear"); into.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
                var back = st.AddTransition(loco); back.hasExitTime = false; back.duration = 0.25f; back.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                var calm = st.AddTransition(loco); calm.hasExitTime = false; calm.duration = 0.4f; calm.AddCondition(AnimatorConditionMode.Less, 0.5f, "Fear");
            }
            log.AppendLine($"animator: idle {idle.name}, walk {walk.name}, run {run.name}, flee {run.name} x1.25, cower {(cower ? cower.name : "none")}");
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
            var cit = go.AddComponent<KesarCitizen>(); cit.body = b; cit.male = b.StartsWith("Male"); cit.animator = an;
            var lv = new List<SkinnedMeshRenderer>[4]; for (int i = 0; i < 4; i++) lv[i] = new List<SkinnedMeshRenderer>();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int l = r.name.EndsWith("_LOD0") ? 0 : r.name == b + "_LOD1" ? 1 : r.name == b + "_LOD2" ? 2 : r.name == b + "_LOD3" ? 3 : -1;
                if (l < 0) { log.AppendLine($"{b}: {r.name} is not a detail level, removed"); Object.DestroyImmediate(r.gameObject); continue; }
                r.sharedMaterials = r.sharedMaterials.Select(m => mats[Kind(m, b)]).ToArray(); r.enabled = false;
                r.quality = SkinQuality.Auto;   // the reduced Bone2/Bone1 qualities left the merged levels invisible in the player (2026-12-18)
                r.updateWhenOffscreen = false; r.skinnedMotionVectors = false; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.BlendProbes; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lv[l].Add(r);
            }
            for (int l = 0; l < 4; l++)
            {
                if (lv[l].Count == 0) { log.AppendLine($"FAIL {b}: no level {l}"); Object.DestroyImmediate(go); return null; }
                cit.levels[l] = new KesarCitizen.Level { renderers = lv[l].OrderBy(r => r.name).ToArray(), triangles = lv[l].Sum(r => Tris(r.sharedMesh)), draws = lv[l].Sum(r => r.sharedMesh.subMeshCount) };
            }
            cit.faces = new[] { "Head_LOD0", "Brows_LOD0" }.Select(n => lv[0].FirstOrDefault(r => r.name == n)).Where(r => r).ToArray();
            for (int l = 1; l < 4; l++) foreach (var r in lv[l]) { Reskin(b, l, r, lv[0], log); Keyed(b, l, r, log); }
            var bounds = new Bounds(go.transform.position, Vector3.zero); foreach (var r in lv[0]) bounds.Encapsulate(r.bounds);
            cit.height = bounds.max.y - Mathf.Max(0f, bounds.min.y);
            float radius = global::WorldSettings.PedestrianRadiusM;
            cit.capsule = go.AddComponent<CapsuleCollider>(); cit.capsule.direction = 1; cit.capsule.radius = radius; cit.capsule.height = Mathf.Max(cit.height, 2 * radius); cit.capsule.center = new Vector3(0, cit.capsule.height / 2, 0);
            Links(go, an, cit, json.r, log, b);
            var path = $"{Prefabs}/{b}.prefab"; var saved = PrefabUtility.SaveAsPrefabAsset(go, path); Object.DestroyImmediate(go);
            log.AppendLine($"{b}: {string.Join(", ", Enumerable.Range(0, 4).Select(l => $"level {l} {cit.levels[l].triangles} triangles / {cit.levels[l].draws} draws"))}; height {cit.height:0.000} m; {cit.woundLinks.Length} wound links off");
            return saved;
        }

        /// <summary>Height of what a skinned renderer draws in the pose it is in now (CPU skinning, world metres).</summary>
        public static float Drawn(IEnumerable<SkinnedMeshRenderer> rs)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in rs) { var m = new Mesh(); r.BakeMesh(m, true); foreach (var x in m.vertices) { float y = r.transform.TransformPoint(x).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); } Object.DestroyImmediate(m); }
            return hi > lo ? hi - lo : 0f;
        }

        /// <summary>
        /// A merged level that draws as a point (2026-12-18: the merged levels came through with their skin weights or bind poses broken, and
        /// showed as a dot) is given a skin again from full detail, on a copy in the generated folder (the approved FBX stays as it is): every vertex
        /// takes the weights of the nearest full-detail vertex, and the bind poses are the bones' as they stand in the model's rest pose.
        /// A level that already draws at full height is left alone.
        /// </summary>
        static void Reskin(string b, int level, SkinnedMeshRenderer r, List<SkinnedMeshRenderer> full, StringBuilder log)
        {
            float want = Drawn(full), got = Drawn(new[] { r });
            int unweighted = 0; var src = r.sharedMesh; var per = src.GetBonesPerVertex(); var all = src.GetAllBoneWeights();
            for (int i = 0, k = 0; i < per.Length; k += per[i], i++) { float w = 0; for (int j = 0; j < per[i]; j++) w += all[k + j].weight; if (w < 0.01f) unweighted++; }
            log.AppendLine($"{b}: {r.name} draws {got:0.000} m of {want:0.000} m; {src.bindposes.Length} bind poses, {r.bones.Length} bones, {per.Length} vertices, {unweighted} unweighted");
            if (got > 0.9f * want && unweighted == 0) return;

            // full detail in world space, with each vertex's weights as bone transforms
            var pts = new List<Vector3>(); var ws = new List<(Transform bone, float w)[]>();
            foreach (var f in full)
            {
                var baked = new Mesh(); f.BakeMesh(baked, true); var v = baked.vertices; Object.DestroyImmediate(baked);
                var fp = f.sharedMesh.GetBonesPerVertex(); var fw = f.sharedMesh.GetAllBoneWeights();
                for (int i = 0, k = 0; i < v.Length; k += fp[i], i++)
                {
                    var one = new (Transform, float)[fp[i]]; for (int j = 0; j < fp[i]; j++) one[j] = (f.bones[fw[k + j].boneIndex], fw[k + j].weight);
                    pts.Add(f.transform.TransformPoint(v[i])); ws.Add(one);
                }
            }
            var bones = full.OrderByDescending(f => f.bones.Length).First().bones.ToList();
            var mesh = Object.Instantiate(src); mesh.name = src.name + "_reskinned"; var mv = mesh.vertices;
            var nper = new byte[mv.Length]; var nw = new List<BoneWeight1>();
            for (int i = 0; i < mv.Length; i++)
            {
                var at = r.transform.TransformPoint(mv[i]); int best = 0; float bd = float.MaxValue;
                for (int j = 0; j < pts.Count; j++) { float d = (pts[j] - at).sqrMagnitude; if (d < bd) { bd = d; best = j; } }
                var one = ws[best].Where(x => x.bone && x.w > 0f).OrderByDescending(x => x.w).Take(4).ToArray(); float sum = one.Sum(x => x.w);
                foreach (var (bone, w) in one) { int bi = bones.IndexOf(bone); if (bi < 0) { bones.Add(bone); bi = bones.Count - 1; } nw.Add(new BoneWeight1 { boneIndex = bi, weight = w / sum }); }
                nper[i] = (byte)one.Length;
            }
            using (var a1 = new Unity.Collections.NativeArray<byte>(nper, Unity.Collections.Allocator.Temp))
            using (var a2 = new Unity.Collections.NativeArray<BoneWeight1>(nw.ToArray(), Unity.Collections.Allocator.Temp)) mesh.SetBoneWeights(a1, a2);
            mesh.bindposes = bones.Select(t => t.worldToLocalMatrix * r.transform.localToWorldMatrix).ToArray();
            var path = $"{Out}/{b}_LOD{level}_reskinned.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            r.bones = bones.ToArray(); r.rootBone = full[0].rootBone; r.sharedMesh = mesh;
            log.AppendLine($"{b}: {r.name} given its skin again from full detail; now draws {Drawn(new[] { r }):0.000} m");
        }

        /// <summary>
        /// The merged levels drew nothing in the player while every full-detail piece (all with shape keys) drew (2026-12-18, Vulkan): a merged
        /// level gets one empty shape key, on a copy in the generated folder (the approved FBX stays as it is), so it is skinned the same way.
        /// </summary>
        static void Keyed(string b, int level, SkinnedMeshRenderer r, StringBuilder log)
        {
            if (r.sharedMesh.blendShapeCount > 0) return;
            var mesh = Object.Instantiate(r.sharedMesh); mesh.name = r.sharedMesh.name + "_keyed"; var zero = new Vector3[mesh.vertexCount];
            mesh.AddBlendShapeFrame("Rest", 100f, zero, zero, zero);
            var path = $"{Out}/{b}_LOD{level}_keyed.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path); r.sharedMesh = mesh;
            log.AppendLine($"{b}: {r.name} given one empty shape key");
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
                    if (l < stats.Length && (lv.triangles != stats[l].Item1 || lv.renderers.Length != stats[l].Item2)) Fail($"{b}: level {l} has {lv.triangles} triangles in {lv.renderers.Length} pieces, approved {stats[l].Item1} in {stats[l].Item2}");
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
