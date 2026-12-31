#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Build Settings registration for generated scenes that are not tracked in git, starting with the 2 x 2 desert stream
    /// patch (Docs/WORLD_ARCHITECTURE.md "Scene registration").
    ///
    /// Why: the patch scenes are git-ignored tool output, but the streamer loads tiles by name, which needs them in Build
    /// Settings, a tracked file. Registered once by the slicer and persisted there, they were lost to a `git checkout` of
    /// ProjectSettings (2026-12-06) and the walk then only timed out (2026-12-07).
    ///
    /// The rule, deterministic and independent of any remembered editor state:
    /// <list type="bullet">
    /// <item>The tracked Build Settings never hold a scene under <see cref="FPSKitStreamSlice.OutDir"/>.</item>
    /// <item><see cref="Register"/> appends the five patch scenes (after removing any copies); <see cref="Unregister"/> removes
    /// every scene under OutDir. Since the list held none before, that is the list as it was, whatever happened between.</item>
    /// <item>Leftovers (an editor that crashed mid-walk) are removed when the editor loads, so they can never reach a build or
    /// a commit. Nothing is kept in SessionState or statics.</item>
    /// <item><see cref="CheckStreamPatch"/> says what a stream run is missing before anything expensive starts.</item>
    /// <item><see cref="PreBuildCheck"/>: every player build's own scene list is checked before it starts. Player builds pass
    /// explicit lists and never write Build Settings, so menu, game and stream configurations cannot affect each other.</item>
    /// </list>
    /// Long term the world loads tiles through Addressables from a generated manifest, not Build Settings (see the doc).
    /// </summary>
    public static class FPSKitSceneRegistry
    {
        /// <summary>The stream patch's scenes: the base, then the four tiles.</summary>
        public static string[] StreamPatch() =>
            new[] { FPSKitStreamSlice.BasePath }.Concat(Enumerable.Range(0, 4).Select(k => FPSKitStreamSlice.TilePath(k / 2, k % 2))).ToArray();

        static bool IsGenerated(string path) => path.StartsWith(FPSKitStreamSlice.OutDir + "/");

        /// <summary>
        /// What a stream run needs and does not have (empty = ready). Cheap: files only, no scene is opened. Checked before
        /// a walk starts, so a missing or stale patch fails in seconds, not after a 30 s ground wait or a 35 min walk.
        /// </summary>
        public static List<string> CheckStreamPatch()
        {
            var problems = new List<string>();
            foreach (var p in StreamPatch())
            {
                if (!File.Exists(p)) problems.Add($"{p} is missing");
                else if (!File.Exists(p + ".meta")) problems.Add($"{p}.meta is missing");
            }
            for (int k = 0; k < 4; k++)
            {
                string ground = $"{FPSKitStreamSlice.OutDir}/{FPSKitStreamSlice.TileName(k / 2, k % 2)}_Ground.asset";
                if (!File.Exists(ground)) problems.Add($"{ground} (the tile's terrain) is missing");
            }
            if (problems.Count == 0 && File.Exists(FPSKitStreamSlice.SourceScene)
                && File.GetLastWriteTimeUtc(FPSKitStreamSlice.SourceScene) > File.GetLastWriteTimeUtc(FPSKitStreamSlice.BasePath))
                problems.Add($"the patch is older than {FPSKitStreamSlice.SourceScene}: it no longer matches the desert");
            if (problems.Count > 0) problems.Add("run FPSKitBatch.BuildDesertStreamPatch");
            return problems;
        }

        public static bool StreamPatchOnDisk() => StreamPatch().All(File.Exists);

        /// <summary>The patch scenes missing from Build Settings (or disabled there).</summary>
        public static List<string> MissingFromBuildSettings()
        {
            var listed = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            return StreamPatch().Where(p => !listed.Contains(p)).ToList();
        }

        /// <summary>Registers the stream patch for this run. Throws if it is not ready. Idempotent; returns entries added.</summary>
        public static int Register()
        {
            var problems = CheckStreamPatch();
            if (problems.Count > 0) throw new System.Exception("the stream patch is not ready: " + string.Join("; ", problems));
            int missing = MissingFromBuildSettings().Count;
            if (missing == 0) return 0;
            var list = EditorBuildSettings.scenes.Where(s => !IsGenerated(s.path)).ToList();
            list.AddRange(StreamPatch().Select(p => new EditorBuildSettingsScene(p, true)));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[FPSKit] scene registry: stream patch registered for this run ({missing} entr{(missing == 1 ? "y" : "ies")} added)");
            return missing;
        }

        /// <summary>Removes every generated stream scene from Build Settings. Safe to call any number of times.</summary>
        public static int Unregister(bool save = true)
        {
            var all = EditorBuildSettings.scenes;
            var kept = all.Where(s => !IsGenerated(s.path)).ToArray();
            if (kept.Length == all.Length) return 0;
            EditorBuildSettings.scenes = kept;
            if (save) AssetDatabase.SaveAssets();   // not while scripts load: the next save writes it
            Debug.Log($"[FPSKit] scene registry: {all.Length - kept.Length} generated stream scene(s) removed from Build Settings");
            return all.Length - kept.Length;
        }

        // Leftovers from a run that never ended (crash, killed process) are removed whenever scripts load outside play mode.
        // Play mode on the stream base by hand registers on entering and unregisters on leaving.
        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            // At once, not on a delayCall: a batch walk registers from -executeMethod, which runs after this and before the
            // first editor update, so a deferred cleanup would remove the walk's own registration.
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Unregister(save: false);
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode
                && UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == FPSKitStreamSlice.BasePath && StreamPatchOnDisk())
                Register();
            else if (change == PlayModeStateChange.EnteredEditMode && !Application.isBatchMode)
                Unregister();   // in batch runs the test that registered unregisters itself, at its own end
        }

        /// <summary>
        /// Checked before every player build (Unity calls it with the build's own scene list). A build that would only
        /// fail at run time fails here instead, saying why.
        /// </summary>
        public sealed class PreBuildCheck : BuildPlayerProcessor
        {
            public override int callbackOrder => -100;

            public override void PrepareForBuild(BuildPlayerContext context)
            {
                var scenes = context.BuildPlayerOptions.scenes ?? new string[0];
                var problems = Validate(scenes);
                if (problems.Count > 0) throw new BuildFailedException("[FPSKit] scene check: " + string.Join("; ", problems));
            }
        }

        /// <summary>
        /// FPSKitBatch.VerifySceneRegistry. Proves: the pre-build rule refuses a stream base without its tiles and a missing
        /// scene; the hook is registered with Unity; the tracked file holds no generated scene; the game and menu build lists
        /// hold none either and resolving them changes nothing; Register adds exactly the five and Unregister restores the
        /// list exactly, in memory and on disk; leftovers (a crashed run) are removed by the load-time cleanup; the patch is
        /// ready. Build Settings are put back as found whatever happens.
        /// </summary>
        public static void Verify()
        {
            var before = EditorBuildSettings.scenes;
            var fails = new List<string>();
            string Key(IEnumerable<EditorBuildSettingsScene> l) => string.Join("\n", l.Select(s => s.enabled + "|" + s.path));
            try
            {
                var menuOnly = new[] { "Assets/FPSKit_Generated/Scenes/Menu.unity" };
                if (Validate(menuOnly).Count != 0) fails.Add("a menu-only build was refused: " + string.Join("; ", Validate(menuOnly)));
                if (!Validate(new[] { FPSKitStreamSlice.BasePath }).Any(p => p.Contains("tiles would never load")))
                    fails.Add("a build with the stream base and no tiles was not refused");
                if (!Validate(new[] { "Assets/NoSuchScene.unity" }).Any(p => p.Contains("not on disk")))
                    fails.Add("a build listing a missing scene was not refused");
                if (!TypeCache.GetTypesDerivedFrom<BuildPlayerProcessor>().Contains(typeof(PreBuildCheck)))
                    fails.Add("the pre-build check is not registered with Unity");

                // The tracked file as committed: no generated scene (git's copy, not the editor's memory).
                string disk = File.ReadAllText("ProjectSettings/EditorBuildSettings.asset");
                if (disk.Contains(FPSKitStreamSlice.OutDir)) fails.Add("ProjectSettings/EditorBuildSettings.asset holds stream scenes");

                // The menu and game build lists (FPSKitCloudBuild menu/desert/settings) never include the patch, and resolving
                // them leaves Build Settings untouched.
                string beforeKey = Key(EditorBuildSettings.scenes);
                foreach (var set in new[] { "menu", "desert", "settings" })
                {
                    var listed = FPSKitCloudBuild.ScenesFor(set);
                    if (listed.Any(IsGenerated)) fails.Add($"the '{set}' build list includes stream scenes");
                    if (Validate(listed).Count != 0) fails.Add($"the '{set}' build list is refused: {string.Join("; ", Validate(listed))}");
                }
                if (Key(EditorBuildSettings.scenes) != beforeKey) fails.Add("resolving a build's scene list changed Build Settings");

                var problems = CheckStreamPatch();
                if (problems.Count > 0) fails.Add("stream patch not ready (Register/Unregister not tested): " + string.Join("; ", problems));
                else
                {
                    var clean = before.Where(s => !IsGenerated(s.path)).ToArray();
                    EditorBuildSettings.scenes = clean;
                    int added = Register();
                    var after = EditorBuildSettings.scenes;
                    if (added != 5 || MissingFromBuildSettings().Count != 0) fails.Add($"Register added {added} of 5");
                    if (Key(after.Take(clean.Length)) != Key(clean)) fails.Add("Register changed the entries already there");
                    if (Register() != 0) fails.Add("a second Register changed the list (not idempotent)");
                    Unregister();
                    if (Key(EditorBuildSettings.scenes) != Key(clean)) fails.Add("Unregister did not restore the list exactly");
                    if (File.ReadAllText("ProjectSettings/EditorBuildSettings.asset").Contains(FPSKitStreamSlice.OutDir))
                        fails.Add("stream scenes were left in ProjectSettings/EditorBuildSettings.asset");

                    // A crashed run: entries left behind, in a different order, with a duplicate. The load-time cleanup is
                    // Unregister: it must give the clean list back with nothing remembered.
                    var messy = clean.ToList();
                    messy.Insert(0, new EditorBuildSettingsScene(StreamPatch()[3], true));
                    messy.AddRange(StreamPatch().Select(p => new EditorBuildSettingsScene(p, false)));
                    EditorBuildSettings.scenes = messy.ToArray();
                    Unregister();
                    if (Key(EditorBuildSettings.scenes) != Key(clean)) fails.Add("leftover entries were not all removed");
                }
            }
            finally
            {
                EditorBuildSettings.scenes = before.Where(s => !IsGenerated(s.path)).ToArray();
                AssetDatabase.SaveAssets();
            }
            if (fails.Count > 0) throw new System.Exception("scene registry FAILED:\n  " + string.Join("\n  ", fails));
            Debug.Log("[FPSKitBatch] verify scene registry passed: pre-build rule and hook, tracked file clean, build lists " +
                      "independent, register + unregister exact, leftovers removed, patch ready");
        }

        /// <summary>What is wrong with a build's scene list (empty = fine). Public for checks.</summary>
        public static List<string> Validate(IList<string> scenes)
        {
            var problems = new List<string>();
            foreach (var s in scenes) if (!File.Exists(s)) problems.Add($"{s} is listed but not on disk");
            if (scenes.Contains(FPSKitStreamSlice.BasePath))
            {
                var tiles = StreamPatch().Skip(1).Where(t => !scenes.Contains(t)).ToList();
                if (tiles.Count > 0) problems.Add($"the stream base is in the build without {string.Join(", ", tiles)}: its tiles would never load");
            }
            return problems;
        }
    }
}
#endif
