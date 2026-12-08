#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The M1.5 two-process test build (Docs/MULTIPLAYER.md "M1.5"): a small Linux player run several times by
    /// Tools/net-test.sh (hosts and clients as separate processes, on the loopback) with <see cref="NetProbe"/> driving each.
    /// Its scenes are tool output in a git-ignored folder: an empty start scene and a 2 x 2 patch of flat 256 m tiles
    /// (NetTile_00/10/01/11, one ground slab each), so each process streams and shifts its origin for itself without the
    /// 160 MB desert patch. They are passed to the build directly and never enter the tracked Build Settings
    /// (FPSKitSceneRegistry). Output: Build/NetTest/FPSKitNetTest.x86_64.
    /// </summary>
    public static class FPSKitNetTest
    {
        public const string Folder = "Assets/FPSKit_Generated/NetTest";
        public const string StartScene = Folder + "/NetTest.unity";
        public const string Output = "Build/NetTest/FPSKitNetTest.x86_64";

        static string TilePath(string name) => $"{Folder}/{name}.unity";

        /// <summary>Makes the start scene and the four tiles (always rebuilt: they are tiny).</summary>
        public static string[] Generate()
        {
            Directory.CreateDirectory(Folder);
            var start = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("NetTest (NetProbe builds everything at run time)");
            EditorSceneManager.SaveScene(start, StartScene);

            foreach (string name in NetProbe.TileNames)
            {
                int i = name[name.Length - 2] - '0', j = name[name.Length - 1] - '0';
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject(name);
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "Ground";
                ground.transform.SetParent(root.transform, false);
                ground.transform.position = new Vector3(i * 256f + 128f, -0.5f, j * 256f + 128f);
                ground.transform.localScale = new Vector3(256f, 1f, 256f);
                var marker = new GameObject($"Marker {name}");
                marker.transform.SetParent(root.transform, false);
                marker.transform.position = new Vector3(i * 256f + 128f, 0f, j * 256f + 128f);
                EditorSceneManager.SaveScene(scene, TilePath(name));
            }
            AssetDatabase.Refresh();
            return new[] { StartScene }.Concat(NetProbe.TileNames.Select(TilePath)).ToArray();
        }

        public static void Build()
        {
            var scenes = Generate();
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Output,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[FPSKitNetTest] build {s.result}: {scenes.Length} scenes, {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalSeconds:0} s -> {Output}");
            if (s.result != BuildResult.Succeeded) throw new Exception($"net test build {s.result} with {s.totalErrors} error(s)");
        }
    }
}
#endif
