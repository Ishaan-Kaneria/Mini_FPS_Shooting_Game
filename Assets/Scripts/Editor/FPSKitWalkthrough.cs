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
    /// The isolated PC building walkthrough, W1 (BuildingApproval/WALKTHROUGH_PROPOSAL.md; Ishaan's go 2026-12-08): one flat
    /// test scene with the furnished Kesar Bungalow v2 and a stand-in first-person controller (<see cref="WalkthroughController"/>),
    /// built as a small Linux player. Everything it makes is tool output in a git-ignored folder, passed to the build directly:
    /// it never enters the tracked Build Settings (FPSKitSceneRegistry rule), and no production scene, prefab, material or
    /// project setting is touched. Input: Assets/FPSKit_Generated/Walkthrough/Source/KesarBungalow_v2.fbx from
    /// Tools/blender/export_walkthrough.py (model, posed door leaves, the plan's collision boxes as COL_ meshes, WT_Spawn,
    /// WT_Route_*). No NavMesh, NPCs, networking or interactive doors in W1.
    /// Batch: -executeMethod FPSKit.EditorTools.FPSKitWalkthrough.BuildBatch [-wtOut path/KesarWalkthrough.x86_64]
    /// </summary>
    public static class FPSKitWalkthrough
    {
        public const string Folder = "Assets/FPSKit_Generated/Walkthrough";
        public const string Fbx = Folder + "/Source/KesarBungalow_v2.fbx";
        public const string ScenePath = Folder + "/KesarWalkthrough.unity";
        const string DefaultOut = "Build/Walkthrough/KesarWalkthrough.x86_64";

        public static void BuildBatch()
        {
            try
            {
                string scene = Generate();
                Build(scene, ReadArg("-wtOut") ?? DefaultOut);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[FPSKitWalkthrough] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("FPSKit/Walkthrough/Generate Kesar Walkthrough Scene")]
        public static void GenerateMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Generate();
        }

        /// <summary>Imports the FBX with fixed settings and makes the scene; returns its path.</summary>
        public static string Generate()
        {
            if (!File.Exists(Fbx)) throw new FileNotFoundException($"{Fbx} missing: run Tools/blender/export_walkthrough.py first");
            AssetDatabase.Refresh();
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.isReadable = true;                      // the MeshColliders cook from it
            mi.addCollider = false;
            mi.SaveAndReimport();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, 140f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;  // no bake in W1: a flat sky, horizon and ground light
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.5f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.29f, 0.25f);

            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.72f, 0.64f, 0.5f) };
            AssetDatabase.CreateAsset(groundMat, Folder + "/Ground.mat");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Flat ground 160 x 160";
            ground.transform.position = new Vector3(0f, -0.52f, 0f);   // top 0.02 under the model's own ground, no z-fight
            ground.transform.localScale = new Vector3(160f, 1f, 160f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.isStatic = true;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "KesarBungalow_v2";
            int cols = 0, leaves = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = true;
                var mf = t.GetComponent<MeshFilter>();
                if (t.name.StartsWith("COL_") && mf)
                {
                    t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    UnityEngine.Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
                    UnityEngine.Object.DestroyImmediate(mf);
                    cols++;
                }
                else if ((t.name.StartsWith("Door_") || t.name.StartsWith("Gate_")) && mf)
                {
                    t.gameObject.AddComponent<BoxCollider>();     // fits the leaf in its own frame, open or bolted
                    leaves++;
                }
            }
            var spawn = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "WT_Spawn");
            var route = model.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("WT_Route_"))
                .OrderBy(t => t.name, StringComparer.Ordinal).Select(t => t.position).ToArray();
            if (cols < 10 || leaves < 10 || route.Length < 10) throw new Exception($"export looks incomplete: {cols} collider meshes, {leaves} leaves, {route.Length} route points");

            // sanity: the plan says the house walls span 11.23 m east-west; a unit-scale slip would show as 1123 or 0.11
            var wall = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "COL_gf_wall").GetComponent<MeshCollider>().sharedMesh.bounds;
            float span = Mathf.Max(wall.size.x, wall.size.z);
            if (span < 13f || span > 15.5f) throw new Exception($"unexpected scale: ground-floor walls span {span:0.00} m (want 14.23 x 11.23)");

            var player = new GameObject("Walkthrough Player");
            var cc = player.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.63f; cc.center = new Vector3(0f, 0.815f, 0f);
            cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            var look = route[10] - spawn.position; look.y = 0f;
            player.transform.SetPositionAndRotation(spawn.position + Vector3.up * 0.05f, Quaternion.LookRotation(look.normalized, Vector3.up));
            var eye = new GameObject("Eye");
            eye.transform.SetParent(player.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            var cam = eye.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.fieldOfView = 70f;
            eye.AddComponent<AudioListener>();
            var wc = player.AddComponent<WalkthroughController>();
            wc.view = eye.transform;
            wc.route = route;

            Directory.CreateDirectory(Folder);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[FPSKitWalkthrough] scene {ScenePath}: {cols} collider meshes, {leaves} door and gate leaves, {route.Length} route points, wall span {span:0.00} m");
            return ScenePath;
        }

        static void Build(string scene, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = output,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[FPSKitWalkthrough] build {s.result}: {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalSeconds:0} s -> {output}");
            if (s.result != BuildResult.Succeeded) throw new Exception($"walkthrough build {s.result} with {s.totalErrors} error(s)");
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
