#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Player builds for the cloud build machine (Docs/CLOUD_DEVELOPMENT.md), started by Tools/Cloud/cloud-build.sh.
    /// Works the same locally. Arguments:
    /// <list type="bullet">
    /// <item><c>-fpskitScenes menu|desert|settings|&lt;comma list of scene paths&gt;</c> (default menu): menu = the main menu only (the
    /// smallest build that still pulls the shared dependencies); desert = the menu, Desert Outpost and its rooms; settings = every
    /// enabled scene in the Build Settings.</item>
    /// <item><c>-fpskitOut &lt;folder&gt;</c> (default Build/Cloud/linux), <c>-fpskitReport &lt;file.json&gt;</c> (default beside the build),
    /// <c>-fpskitDev</c> for a development build.</item>
    /// </list>
    /// Leaves PlayerSettings as they are (no API or setting is changed), so the build is what the project's own settings give.
    /// Exits 0 on a succeeded build, 1 otherwise; the JSON report says why.
    /// </summary>
    public static class FPSKitCloudBuild
    {
        const string MenuScene = "Assets/FPSKit_Generated/Scenes/Menu.unity";
        const string DesertScene = "Assets/FPSKit_Generated/Scenes/DesertOutpost.unity";

        public static void Linux() => Build(BuildTarget.StandaloneLinux64, BuildTargetGroup.Standalone, "x86_64");

        public static void Android() => Build(BuildTarget.Android, BuildTargetGroup.Android, "apk");

        static void Build(BuildTarget target, BuildTargetGroup group, string ext)
        {
            string set = Arg("-fpskitScenes") ?? "menu";
            string outDir = Arg("-fpskitOut") ?? $"Build/Cloud/{target}";
            string reportPath = Arg("-fpskitReport") ?? Path.Combine(outDir, "build_report.json");
            bool dev = Environment.GetCommandLineArgs().Contains("-fpskitDev");
            int code = 1;
            var json = new StringBuilder("{");
            try
            {
                if (!BuildPipeline.IsBuildTargetSupported(group, target))
                    throw new Exception($"the {target} build module is not installed for this editor");
                string[] scenes = Scenes(set);
                foreach (var s in scenes) if (!File.Exists(s)) throw new Exception($"scene missing: {s}");
                Directory.CreateDirectory(outDir);
                var opts = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = Path.Combine(outDir, $"FPSKit.{ext}"),
                    target = target,
                    targetGroup = group,
                    options = dev ? BuildOptions.Development : BuildOptions.None,
                };
                var r = BuildPipeline.BuildPlayer(opts);
                var sum = r.summary;
                code = sum.result == BuildResult.Succeeded ? 0 : 1;
                long onDisk = Directory.Exists(outDir) ? new DirectoryInfo(outDir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
                json.Append($"\"result\":\"{sum.result}\",\"target\":\"{target}\",\"development\":{(dev ? "true" : "false")},\"sceneSet\":{Q(set)},");
                json.Append($"\"scenes\":[{string.Join(",", scenes.Select(Q))}],");
                json.Append($"\"seconds\":{sum.totalTime.TotalSeconds:0.0},\"reportedSizeBytes\":{sum.totalSize},\"folderBytes\":{onDisk},");
                json.Append($"\"errors\":{sum.totalErrors},\"warnings\":{sum.totalWarnings},");
                json.Append($"\"graphicsApis\":[{string.Join(",", PlayerSettings.GetGraphicsAPIs(target).Select(a => Q(a.ToString())))}],");
                json.Append("\"slowestSteps\":[" + string.Join(",", r.steps.OrderByDescending(s => s.duration).Take(8)
                    .Select(s => $"{{\"name\":{Q(s.name)},\"seconds\":{s.duration.TotalSeconds:0.0}}}")) + "],");
                json.Append("\"firstErrors\":[" + string.Join(",", r.steps.SelectMany(s => s.messages)
                    .Where(m => m.type == LogType.Error || m.type == LogType.Exception).Take(10).Select(m => Q(m.content))) + "]");
                Debug.Log($"[FPSKit] Cloud build: {sum.result}, {sum.totalSize / 1048576} MB, {sum.totalTime.TotalSeconds:0} s, errors {sum.totalErrors}");
            }
            catch (Exception e)
            {
                json.Append($"\"result\":\"Exception\",\"target\":\"{target}\",\"sceneSet\":{Q(set)},\"firstErrors\":[{Q(e.Message)}]");
                Debug.LogError($"[FPSKitBatch] FAILED: cloud build: {e}");
            }
            json.Append("}");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
            File.WriteAllText(reportPath, json.ToString());
            EditorApplication.Exit(code);
        }

        /// <summary>The scene list a build uses for a set name (read-only; VerifySceneRegistry checks it).</summary>
        public static string[] ScenesFor(string set) => Scenes(set);

        static string[] Scenes(string set)
        {
            switch (set)
            {
                case "menu": return new[] { MenuScene };
                case "desert": return new[] { MenuScene, DesertScene }.Concat(FPSKitTownRoomScenes.ExistingPaths()).ToArray();
                case "settings": return EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                default: return set.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
            }
        }

        static string Arg(string flag)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ") + "\"";
    }
}
#endif
