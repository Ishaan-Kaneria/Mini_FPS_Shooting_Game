#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The isolated six-prop physics prototype (BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md section 7; Ishaan's go 2026-12-08):
    /// the approved v7 bungalow as the room, a vase, three books, a laptop, a television, a dining chair and a wooden cupboard as
    /// <see cref="PhysicsProp"/>s, the stand-in player with <see cref="PropInteractor"/>, and a <see cref="PropWorld"/> enforcing the
    /// provisional phone budgets. Built as a small Linux player. Everything it makes is git-ignored tool output passed to the build
    /// directly: no production scene, prefab, material, project setting or Build Settings entry is touched.
    /// Input: Assets/FPSKit_Generated/PhysicsProto/Source from Tools/blender/export_physics_proto.py.
    /// Batch: -executeMethod FPSKit.EditorTools.FPSKitPhysicsProto.BuildBatch [-ppOut path/KesarPhysicsProto.x86_64]
    /// </summary>
    public static class FPSKitPhysicsProto
    {
        public const string Folder = "Assets/FPSKit_Generated/PhysicsProto";
        const string Src = Folder + "/Source";
        public const string ScenePath = Folder + "/KesarPhysicsProto.unity";
        const string DefaultOut = "Build/PhysicsProto/KesarPhysicsProto.x86_64";

        public static void BuildBatch()
        {
            try
            {
                string scene = Generate();
                Build(scene, ReadArg("-ppOut") ?? DefaultOut);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[FPSKitPhysicsProto] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("FPSKit/Walkthrough/Generate Physics Prototype Scene")]
        public static void GenerateMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Generate();
        }

        static void SetupModel(string path)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            mi.globalScale = 1f; mi.useFileScale = true; mi.importCameras = false; mi.importLights = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.isReadable = true; mi.addCollider = false;
            mi.SaveAndReimport();
        }

        static Material Lit(string name, string png, float emission = 0f)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Src}/{png}");
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.35f); m.SetFloat("_Metallic", 0f);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", Color.white * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            AssetDatabase.CreateAsset(m, $"{Folder}/{name}.mat");
            return m;
        }

        public static string Generate()
        {
            foreach (var f in new[] { "Bungalow.fbx", "Props.fbx", "props.json", "Screen_On.png" })
                if (!File.Exists($"{Src}/{f}")) throw new FileNotFoundException($"{Src}/{f} missing: run Tools/blender/export_physics_proto.py first");
            AssetDatabase.Refresh();
            SetupModel($"{Src}/Bungalow.fbx");
            SetupModel($"{Src}/Props.fbx");
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))          // the palette is point-sampled, terrazzo mirrors
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                string n = Path.GetFileName(p).ToLowerInvariant();
                bool changed = false;
                if (n.Contains("palette") && ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; changed = true; }
                if (n.Contains("terrazzo") && ti.wrapMode != TextureWrapMode.Mirror) { ti.wrapMode = TextureWrapMode.Mirror; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
            var spec = JsonUtility.FromJson<PropSpecFile>(File.ReadAllText($"{Src}/props.json"));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.color = new Color(1f, 0.95f, 0.86f);
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(52f, 140f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.55f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.3f);

            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.72f, 0.64f, 0.5f) };
            AssetDatabase.CreateAsset(groundMat, Folder + "/Ground.mat");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Flat ground"; ground.transform.position = new Vector3(0f, -0.52f, 0f); ground.transform.localScale = new Vector3(160f, 1f, 160f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat; ground.isStatic = true;

            // the room: v7 as reviewed; collision from the plan's boxes
            var room = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/Bungalow.fbx"));
            PrefabUtility.UnpackPrefabInstance(room, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            room.name = "KesarBungalow_v7";
            int cols = 0;
            foreach (var t in room.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = true;
                var mf = t.GetComponent<MeshFilter>();
                if (t.name.StartsWith("COL_") && mf)
                {
                    t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    UnityEngine.Object.DestroyImmediate(t.GetComponent<MeshRenderer>()); UnityEngine.Object.DestroyImmediate(mf); cols++;
                }
                else if ((t.name.StartsWith("Door_") || t.name.StartsWith("Gate_")) && mf) t.gameObject.AddComponent<BoxCollider>();
            }

            // the props
            var screens = new[] { Lit("Screen_On", "Screen_On.png", 0.6f), Lit("Screen_Distorted", "Screen_Distorted.png", 0.5f),
                                  Lit("Screen_Cracked", "Screen_Cracked.png", 0.15f), Lit("Screen_Dead", "Screen_Dead.png") };
            var cracked = Lit("Vase_Cracked", "VaseCracked.png");
            var propsRoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/Props.fbx"));
            PrefabUtility.UnpackPrefabInstance(propsRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            propsRoot.name = "Props";
            int nProps = 0;
            foreach (var root in propsRoot.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PROP_")).ToList())
            {
                string id = root.name.Substring(5);
                var entry = spec.props.FirstOrDefault(e => e.id == id) ?? throw new Exception($"no spec for {id}");
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.GetComponent<MeshFilter>()) continue;
                    if (id == "vase" && t.name.EndsWith("_body"))
                    {
                        var b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
                        var cap = t.gameObject.AddComponent<CapsuleCollider>();
                        cap.center = b.center; cap.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.95f; cap.height = b.size.y; cap.direction = 1;
                    }
                    else if (t.name.Contains("screen")) continue;          // the screen rides on its panel's collider
                    else t.gameObject.AddComponent<BoxCollider>();
                }
                var p = root.gameObject.AddComponent<PhysicsProp>();
                p.propId = id; p.spec = entry;
                if (!string.IsNullOrEmpty(entry.screen)) p.screenStates = screens;
                if (id == "vase") p.crackedMaterial = cracked;
                nProps++;
            }
            if (nProps < 8) throw new Exception($"only {nProps} props found");

            // world manager and player
            new GameObject("PropWorld").AddComponent<PropWorld>();
            var spawn = room.GetComponentsInChildren<Transform>(true).First(t => t.name == "WT_Spawn");
            var vase = propsRoot.GetComponentsInChildren<Transform>(true).First(t => t.name == "PROP_vase");
            var player = new GameObject("Player");
            var cc = player.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.63f; cc.center = new Vector3(0f, 0.815f, 0f); cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            var look = vase.position - spawn.position; look.y = 0f;
            player.transform.SetPositionAndRotation(spawn.position + Vector3.up * 0.05f, Quaternion.LookRotation(look.normalized, Vector3.up));
            var eye = new GameObject("Eye"); eye.transform.SetParent(player.transform, false); eye.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            var cam = eye.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f; cam.fieldOfView = 70f; cam.tag = "MainCamera";
            eye.AddComponent<AudioListener>();
            var wc = player.AddComponent<WalkthroughController>(); wc.view = eye.transform; wc.route = new Vector3[0];
            var pi = player.AddComponent<PropInteractor>(); pi.eye = eye.transform;

            Directory.CreateDirectory(Folder);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[FPSKitPhysicsProto] scene {ScenePath}: {cols} room collider meshes, {nProps} props");
            return ScenePath;
        }

        static void Build(string scene, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene }, locationPathName = output,
                target = BuildTarget.StandaloneLinux64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[FPSKitPhysicsProto] build {s.result}: {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalSeconds:0} s -> {output}");
            if (s.result != BuildResult.Succeeded) throw new Exception($"physics prototype build {s.result} with {s.totalErrors} error(s)");
        }

        static string ReadArg(string flag)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}
#endif
